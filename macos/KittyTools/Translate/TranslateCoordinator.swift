// 翻译会话：一段原文 → 预处理 → 检测语种、解析源 / 目标 → 所有启用的服务并行翻译（大模型逐字流式）。
// 新会话取消旧会话的全部请求；单张卡片可单独重试。按列表顺序第一个翻成功的服务（primaryResult，第三轮体检 U1：
// 排在前面的失败了就往后取）定下来时写历史、按设置自动复制一次（复制即译带来、还没改过的原文不自动复制，体检 A19）。
// 截断的结果（B19）不算完成。被取消的任务一个字都不再写回卡片（B1：取消后流缓冲里的增量照样会交出来）。
// 服务分发在 TranslateService.translate 的一个 switch 里。浮窗的收藏（⌘D，体检 A31）、复制第 N 张卡（⌘1–9）、
// 替换原文（划词来的会话）都以这里的状态为准；静默替换走 translateOnce（按顺序用启用的服务、失败换下一个，不开浮窗）。
// 原文改过还没重译（needsTranslate）时浮窗才出「翻译 ↩」胶囊（N5）；翻译历史的列表状态在 historyList，
// 它的搜索框命令和 ⌘ 键（N7）也从这里分发。
// 折叠着的服务不自动翻译（2026-11-15，有用户问折叠了还耗不耗 token）：开会话时它们是「没翻」的卡（.idle）、不发请求，
// 点开（expand）才翻当前原文；点开后才翻的卡不当主结果（不写历史、不自动复制），静默替换和截图盖回先用没折叠的服务。
// 流式的字一帧最多写一次进 cards、几张卡一起写（美化与提速 P5，stage / flushStaged）：完成、出错、重跑、取消都把攒着的扔掉。
// 短时缓存（issue #70，TranslateCache）：同一个服务、同一次请求 5 分钟内再翻直接给上次完整的结果；卡片「重新翻译」、⌘R 绕过。
// 增量翻译（2026-12-28，规则在 TranslateAppend）：incremental 亮着时各个入口带来的新文字接在原文后面（append），每张卡只翻还没翻的那一截
// （covered 往后），译文接在自己翻好的（settled）后面；写历史、自动复制、收藏都认整篇。平时一张卡就是「从 0 翻到底」的一截，走的是同一条路（run）。

import AppKit
import Carbon.HIToolbox
import Observation

@Observable final class TranslateCoordinator {
  enum CardState: Equatable {
    /// 没翻：服务折叠着，这次会话不自动翻译，点开才翻（expand）
    case idle
    case waiting
    /// 生成中：到目前为止的译文；空串 = 模型在思考、还没有正文（卡片显示「思考中」，mac-whisker S3）
    case running(String)
    case done(String)
    /// 没翻完：输出到服务的单次上限（体检 B19），或者服务中途停下了（reason 是 .stopped）。已出来的部分照常显示 + 一行
    /// 说明；不算完成（不写历史、不自动复制、primaryResult 不认它，不给收藏和替换原文）
    case truncated(String, reason: TranslateError = .truncated)
    case failed(TranslateError)

    var text: String? {
      switch self {
      case .running(let text), .done(let text), .truncated(let text, _): text
      default: nil
      }
    }

    var isThinking: Bool { self == .running("") }
  }

  struct Card: Identifiable {
    /// 开跑时的那一份配置；重试 / 重跑时换成设置里现在的（E20）
    var service: TranslateService
    var state: CardState
    /// 折叠着、点开后才翻的：不当主结果（点开一张卡不该换掉剪贴板、再写一条历史）
    var opened = false
    /// 翻好的那几截译文（增量翻译）；正在翻的那一截不在里面
    var settled = ""
    /// 翻到了这次原文（request.text）的第几个字；往后的是还没翻的那一截
    var covered = 0
    /// 有一截没翻完（截断、中途停下，半截照样留着）：全翻完时整张卡是 .truncated
    var cut: TranslateError?
    /// 译文是几截接起来的
    var isJoined = false
    /// 最近翻好的那一截（读屏只读新的）
    var newest = ""
    var id: String { service.id }

    /// 卡片上现在有的译文：没翻成的（出错、中断）是前面几截翻好的，没有就是 nil
    var text: String? {
      if case .failed = state { return settled.isEmpty ? nil : settled }
      return state.text
    }

    /// 还要翻时的样子：前面有翻好的就让它一直摆着、新的接在后面出，没有才是骨架
    var pendingState: CardState { settled.isEmpty ? .waiting : .running(settled) }

    /// 从头翻：翻好的都不要了
    mutating func restart() {
      settled = ""
      covered = 0
      cut = nil
      isJoined = false
    }

    /// 翻好一截：接在前面的后面，记下翻到哪了
    mutating func settle(_ piece: String, through end: Int) {
      isJoined = isJoined || !settled.isEmpty
      settled = TranslateAppend.join(settled, piece)
      covered = end
      newest = piece
    }
  }

  /// 「增量翻译」亮着：只在内存里，特意关掉浮窗（Esc、⌘W、再按一次输入翻译的快捷键）就灭（AppDelegate 的 onHide），重启后是关的
  var incremental = false
  /// 每接上一段加一：原文框滚到最后（SourceTextView.endRequest）
  private(set) var appends = 0

  var sourceText = "" {
    didSet { if !sourceText.isEmpty { missedSelection = false } }
  }
  /// 划词没取到文字、当输入翻译打开的（体检 A16）：原文框占位换成「没取到选中的文字…」，开始输入就恢复
  private(set) var missedSelection = false
  /// 这次呼出后用户在原文框里点过、改过字（SourceTextView 的 onUserEdit 置上）：原文框据此才画强调色焦点环（美化 V7，
  /// TranslatePanelView.showsSourceFocus）。呼出、重翻（start / beginInput / resumeInput）和原文框丢焦点时清零——
  /// 呼出时带进来的原文、按 ↩ 重翻都不算在改
  var sourceTouched = false
  /// 历史的「清空历史…」确认框（「⋯」菜单和历史 ⌘K 都开它，确认框挂在浮窗根视图上）
  var confirmsClearHistory = false
  /// 翻译历史盖在结果区上（⌘Y、「⋯」菜单）；开 / 关都让列表复位（搜索词、范围、选中、撤销）。
  /// 关上时焦点立刻还给原文框：不等历史区淡出，不然淡出期间按的键落进看不见、已复位的搜索框
  var showsHistory = false {
    didSet {
      guard showsHistory != oldValue else { return }
      historyList.reset()
      if !showsHistory { focusSource() }
    }
  }
  /// 翻译历史的键盘列表（N7）
  let historyList: HistoryList
  /// 最近一次翻译的原文（去首尾空白）。setter 不设 private 只为截图自检
  var translatedSource: String?
  /// 浮窗收着时换了源 / 目标语言（同步来、导入设置；浮窗不在后台重译）：卡片还是旧语言的，下次 resumeInput 照新语言重译
  @ObservationIgnored var languageChanged = false
  // 以下几项只由会话自己改；setter 不设 private 只为截图自检能直接摆出各种状态
  /// 本地检测出的原文语种（偏向第一 / 第二语言；纯数字等认不出时为 nil）
  var detected: Lang?
  /// 实际译成的语言
  var target: Lang?
  /// 这次用的固定源语言（nil = 自动检测）；方向标签按这次的值显示，不看浮窗上此刻的选择
  var fixedSource: Lang?
  /// 选的固定目标正好是原文语言、这次改按「自动」译了：记下原来选的目标，标签写「原文已是 X」
  var abandonedTarget: Lang?
  var cards: [Card] = []
  /// 这次原文来自划词：原文、取词时的前台 App（便签里划的词没有 pid），或者便签里那一段的替换闭包。
  /// 浮窗里显示「替换原文」；替换时照原选区补回首尾的空白和换行
  struct ReplaceSource {
    var text: String
    /// 前台 App（划词来的）；便签里划的词是 nil
    var pid: pid_t?
    /// 便签：直接换回那个文本视图。返回 false = 便签关了、或那段字已经改了（只复制）
    var note: ((String) -> Bool)?
  }
  var replaceSource: ReplaceSource?
  /// 这次原文来自截图翻译、知道选区在哪（⌥S、截图工具栏的「翻译」）：原文那一排多一颗「盖回原图」，点了把译文盖回这张图、
  /// 钉在框选的原处（2026-12-08 可发现性 H1）。别的来源开始翻译、清空、浮窗收起时清掉（整块选区的图，不一直留着）
  struct OverlayShot {
    let image: CGImage
    /// 选区（点，AppKit 全局坐标）
    let frame: CGRect
  }
  var overlayShot: OverlayShot?
  /// 点了「盖回原图」（AppDelegate.overlayInPlace 接：识字、逐段翻、合成、钉在原处）
  @ObservationIgnored var overlayOnShot: (OverlayShot) -> Void = { _ in }
  /// 刚被复制的卡片（⌘1–9 或卡片上的复制按钮），卡片上短暂显示对勾
  private(set) var copiedCard: String?
  /// 每复制一次加一：同一张卡对勾还在（Style.copiedHold）时再复制也要再闪一次，对勾计时也从头算
  private(set) var copyTick = 0
  /// 原文区的提示（划词缺「辅助功能」授权、原文过长等）；截图识字失败这类走刘海岛，不走这里
  private(set) var notice: String?
  /// 提示要引导去授权的那一项；nil 就不显示授权按钮
  private(set) var noticePermission: Permissions.Kind?
  /// 这次的原文不是单词、启用的服务却都只能查词（有道词典这类）：一张卡都没开，结果区说「启用的服务只能查单词」、
  /// 带「打开翻译设置」，不当成还没开始翻译（第五轮体检 U8）。setter 不设 private 只为截图自检
  var onlyDictionaries = false

  /// 查单个词时系统词典的释义（不是单个词、查不到、设置关掉时为 nil）；setter 不设 private 只为截图自检
  var dictionary: DictionaryEntry?
  /// 这次原文是单个词、大模型按词典格式回答（结果是释义不是译文：不自动复制、不给「替换原文」）
  /// setter 不设 private 只为截图自检（单词卡的读音行）
  var isWordLookup = false

  let services: TranslateServiceStore
  let history: HistoryStore
  @ObservationIgnored private var request: TranslateRequest?
  /// 复制即译带来的原文（去首尾空白）：没改过就不自动复制（免得盖掉刚复制的原文，体检 A19）；别的入口开会话时清掉
  @ObservationIgnored private var copiedSource: String?
  @ObservationIgnored private var dictionaryTask: Task<Void, Never>?
  @ObservationIgnored private var tasks: [String: (run: Int, task: Task<Void, Never>)] = [:]
  /// 每次 run 加一：旧任务拿着旧号，写不进同一个服务的新卡（B1，和 Task.isCancelled 两道保险）
  @ObservationIgnored private var runs = 0
  /// 流式攒着、还没写进 cards 的字（服务 id → 到目前为止的整段）和合帧的记账（stage）
  @ObservationIgnored private var staged: [String: String] = [:]
  @ObservationIgnored private var flushScheduled = false
  @ObservationIgnored private var lastFlush: CFTimeInterval = 0
  /// 合帧的一帧多长（单测换成长的：全量并行跑时主线程挤，按真时间数不准）
  @ObservationIgnored var flushFrame: CFTimeInterval = 1.0 / 60
  /// 这次会话已经按哪个服务写过历史 / 自动复制过（U1：第一个翻成功的服务定下来时只做一次）
  @ObservationIgnored private var recordedPrimary: String?
  /// 这次会话自己写进翻译历史的那一条：接上新的一段后换成整篇、不另记一条（会话之前就有的不动，是 nil）
  @ObservationIgnored private var entry: UUID?
  /// 正在带文字进来 / 再打开（同一拍里浮窗马上露出来）：短时缓存当场给出结果的，照露着算
  @ObservationIgnored private var isBringing = false
  /// 短时缓存（issue #70）和它是在第几次清空翻译历史之后存的：历史清空过就整个作废（清空历史也要清掉这里）
  @ObservationIgnored private var cache = TranslateCache()
  @ObservationIgnored private var cacheClears = 0
  /// 翻译用的流（单测换成假的；默认就是 TranslateService.translate 的那个 switch）
  @ObservationIgnored
  var stream: (TranslateService, TranslateRequest) -> AsyncThrowingStream<String, Error> = {
    $0.translate($1)
  }
  /// 折叠着的服务 id（浮窗按服务记住，和 TranslatePanelView 读写同一个偏好；单测换成固定的，不读用户偏好）
  @ObservationIgnored
  var collapsed: () -> Set<String> = {
    TranslateCoordinator.collapsedIDs(
      UserDefaults.standard.string(forKey: Prefs.translateCollapsedServices) ?? "")
  }

  /// 偏好里存的是换行分隔的 id。纯函数，浮窗视图也用它
  static func collapsedIDs(_ stored: String) -> Set<String> {
    Set(stored.split(separator: "\n").map(String.init))
  }

  /// 不开浮窗的两条路（静默替换、截图翻译盖回）按这个顺序试服务：没折叠的在前、折叠的垫底，各自保持列表顺序。
  /// 纯函数，配单测
  static func ordered(_ services: [TranslateService], collapsed: Set<String>) -> [TranslateService]
  {
    services.filter { !collapsed.contains($0.id) } + services.filter { collapsed.contains($0.id) }
  }

  /// 启用的服务，没折叠的在前（静默替换、截图翻译盖回用）
  var orderedServices: [TranslateService] {
    Self.ordered(services.enabled, collapsed: collapsed())
  }

  /// 原文上限（字节）：再长的文本请求和渲染都不划算
  static let maxSourceBytes = 32 * 1024

  init(services: TranslateServiceStore, history: HistoryStore) {
    self.services = services
    self.history = history
    historyList = HistoryList(store: history)
    historyList.retranslate = { [unowned self] in translate($0.source, appends: false) }
    historyList.confirmClear = { [unowned self] in confirmsClearHistory = true }
  }

  /// 原文改过、还没重新翻译：原文框右下角弹出「翻译 ↩」（N5），开始翻译就收回
  var needsTranslate: Bool { Self.isEdited(sourceText, since: translatedSource) }

  /// 原文非空、且和最近一次翻译的原文（去首尾空白后）不同。纯函数，配单测
  static func isEdited(_ source: String, since translated: String?) -> Bool {
    let text = source.trimmingCharacters(in: .whitespacesAndNewlines)
    return !text.isEmpty && text != translated
  }

  var isRunning: Bool {
    cards.contains {
      switch $0.state {
      case .waiting, .running: true
      default: false
      }
    }
  }

  /// 有卡正在出字（生成中、已经有字）：浮窗这时跟着行数直接长高、不带动画（TranslatePanelView.animatesResize）
  var isStreamingText: Bool {
    cards.contains {
      if case .running(let text) = $0.state { !text.isEmpty } else { false }
    }
  }

  /// 主结果：按列表顺序第一个翻成功的服务（写历史、自动复制、收藏、替换原文都认它）。排在它前面的都得已经没成
  /// （出错、截断、中断）才轮到它——前面的还在跑就先等，免得先认了第二个、第一个出来又换（U1）。
  /// 没翻的折叠卡不挡着等，点开后才翻的也不认（不然点开一张卡剪贴板就被换掉）
  var primaryResult: (service: TranslateService, text: String)? {
    Self.primary(of: cards)
  }

  /// 纯函数，配单测
  static func primary(of cards: [Card]) -> (service: TranslateService, text: String)? {
    for card in cards {
      // 词典类服务给的是释义，不是译文（S2）
      if card.service.kind.isDictionary || card.opened { continue }
      switch card.state {
      case .done(let text) where !text.isEmpty: return (card.service, text)
      case .waiting, .running: return nil
      case .idle, .done, .truncated, .failed: continue
      }
    }
    return nil
  }

  /// 这次翻译收藏了没有（星标）；读 history.revision 让收藏变化时刷新。
  /// 记下来的那一份（第五轮体检 P3）：流式时每来一段字浮窗都重算，原来每次都对库查一次「原文 + 目标语言」
  /// （4 张生成中的卡、32 KB 原文时浮窗更新一遍中位 4.1 ms，记下来以后 3.6 ms，TranslateFavoriteProbeTests）。
  /// 原文、目标语言、历史的修订号都没变就用它；
  /// 收藏、取消收藏、定稿写历史、别处删改历史都会让修订号变，下一次读就重查
  var isFavorite: Bool {
    let revision = history.revision
    guard let request, let target else { return false }
    if let cached = favoriteCache, cached.revision == revision, cached.target == target,
      cached.text == request.text
    {
      return cached.value
    }
    let value =
      history.isFavorite(source: request.text, target: target)
      // 收藏过、又接上了一段还没翻完：历史里那条还是上一次的样子
      || (incremental && entry.map(history.isFavorite) == true)
    favoriteCache = (request.text, target, revision, value)
    return value
  }
  @ObservationIgnored private var favoriteCache:
    (text: String, target: Lang, revision: Int, value: Bool)?

  /// ⌘D / 星标：收藏或取消这次翻译（主结果定下来后才能收藏）；返回是否做了。
  /// 关着历史时取消收藏就把这条删掉（收藏时才记进去的，留着就成了「关了历史却有历史」）。
  /// 焦点一直在原文框，星标变了读屏看不到：播报（同历史 ⌘C、启动器 ⌘D）
  @discardableResult
  func toggleFavorite() -> Bool {
    guard let request, let primary = primaryResult else { return false }
    let favorite = !isFavorite
    if !favorite, !UserDefaults.standard.bool(forKey: Prefs.translateHistoryEnabled) {
      history.remove(source: request.text, target: request.to)
    } else {
      entry =
        history.setFavorite(
          source: request.text, target: request.to, result: primary.text,
          service: primary.service.name, favorite) ?? entry
    }
    Island.announce(favorite ? "已收藏" : "已取消收藏")
    return true
  }

  /// 替换原文用：译文去掉首尾空白后，套上原选区的首尾空白（三击选中的整行带着换行，替换后段落不能被接起来）。
  /// 纯函数，配单测
  static func rewrap(_ translation: String, like original: String) -> String {
    let leading = String(original.prefix { $0.isWhitespace || $0.isNewline })
    let trailing = String(original.reversed().prefix { $0.isWhitespace || $0.isNewline }.reversed())
    guard leading.count < original.count else { return translation }  // 原文全是空白
    return leading + translation.trimmingCharacters(in: .whitespacesAndNewlines) + trailing
  }

  /// ⌘1–9 / 卡片上的复制：复制这张卡当前的译文（流式中也可以复制已出来的部分）；返回是否复制了。
  /// announces：播报「已复制译文」（焦点在原文框，对勾读屏看不到）；自动复制不播，免得打断朗读译文
  @discardableResult
  func copyCard(_ id: String, announces: Bool = true) -> Bool {
    guard let text = cards.first(where: { $0.id == id })?.text, !text.isEmpty else {
      return false
    }
    // 译文 / 单词释义是本 App 给出的新文字：同时记进剪贴板历史（mac-native §5）
    Paster.write(string: text, record: true)
    copiedCard = id
    if announces { Island.announce("已复制译文") }
    copyTick += 1
    let tick = copyTick
    Task {
      try? await Task.sleep(for: Style.copiedHold)
      if copyTick == tick { copiedCard = nil }
    }
    return true
  }

  /// 清空上一次的内容，等用户输入（浮窗「清空」、划词没取到文字、提示）。missedSelection：划词没取到文字，
  /// 占位换成「没取到选中的文字，可以直接输入或粘贴」。输入翻译热键不走这里（保留上次的，见 resumeInput）
  func beginInput(missedSelection: Bool = false) {
    cancel()
    sourceTouched = false
    sourceText = ""
    self.missedSelection = missedSelection
    translatedSource = nil
    replaceSource = nil
    overlayShot = nil
    copiedSource = nil
    entry = nil
    cards = []
    dictionary = nil
    isWordLookup = false
    detected = nil
    target = nil
    fixedSource = nil
    abandonedTarget = nil
    notice = nil
    noticePermission = nil
    onlyDictionaries = false
    showsHistory = false
  }

  /// 增量翻译亮着、已经有原文：没取到新的一段时别把前面接好的清掉
  var keepsSource: Bool {
    incremental && !sourceText.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty
  }

  func showNotice(_ text: String, permission: Permissions.Kind? = nil) {
    if !keepsSource { beginInput() }
    notice = text
    noticePermission = permission
  }

  /// 输入翻译热键 / 菜单再打开浮窗（体检 A14）：保留上次的原文和结果（调用方把原文全选，打字即替换），
  /// 收起提示、关上历史；上次收起时被中断的卡片重新跑——折叠着的不跑、回到「没翻」，点开再翻。收着时换过语言的整个重译
  func resumeInput() {
    sourceTouched = false
    notice = nil
    noticePermission = nil
    missedSelection = false
    showsHistory = false
    if languageChanged, !sourceText.isEmpty { return start() }
    isBringing = true
    defer { isBringing = false }
    let collapsed = collapsed()
    // 按一份拷贝走：retry 会把删掉 / 关掉的服务的卡收掉
    for card in cards where card.state == .failed(.interrupted) {
      if collapsed.contains(card.id) {
        update(card.id, .idle)
      } else {
        retry(card.id, fresh: false)
      }
    }
  }

  /// 点开一张没翻的折叠卡：现在才翻当前原文（这张卡记成「点开后才翻的」，不当主结果）；已经翻过 / 在翻的不动
  func expand(_ id: String) {
    guard let index = cards.firstIndex(where: { $0.id == id }), cards[index].state == .idle
    else { return }
    cards[index].opened = true
    retry(id, fresh: false)
  }

  /// selectedIn：原文是从这个 App 划词取来的（浮窗里给「替换原文」）；fromCopy：复制即译带来的（不自动复制）。
  /// 带文字进来的入口都走这里：平时整个换掉，增量翻译亮着时接在后面；appends = false 一律整个换掉（从历史里点一条）
  func translate(
    _ text: String, selectedIn app: pid_t? = nil, fromCopy: Bool = false, appends: Bool = true
  ) {
    isBringing = true
    defer { isBringing = false }
    if incremental, appends { return append(text, fromCopy: fromCopy) }
    sourceText = text
    replaceSource = app.map { ReplaceSource(text: text, pid: $0) }
    // 截图翻译在这之后另设（AppDelegate.translateInPanel）
    overlayShot = nil
    copiedSource = fromCopy ? text.trimmingCharacters(in: .whitespacesAndNewlines) : nil
    entry = nil
    start()
  }

  // MARK: 增量翻译

  /// 浮窗上那颗按钮：只改以后新来的文字怎么放，眼下的原文和译文不动
  func toggleIncremental() {
    incremental.toggle()
    Log.translate.info("增量翻译 \(incremental ? "开" : "关")")
    Island.announce(incremental ? "增量翻译已打开" : "增量翻译已关闭")
  }

  /// 复制即译拿它去重：最近一次翻译的原文；增量翻译亮着时原文是好几段，比的是最后接上的那一段
  func lastSource(for text: String) -> String? {
    guard incremental else { return translatedSource }
    return TranslateAppend.repeats(sourceText, text)
      ? text.trimmingCharacters(in: .whitespacesAndNewlines) : nil
  }

  /// 新来的一段接在原文后面、只翻新的；接不上去只翻新的那几种（原文框空着、改过没翻、前面是查词或讲解）整篇重翻；
  /// 同一段连着来两次、接上就太长的什么都不动
  private func append(_ text: String, fromCopy: Bool) {
    let step = TranslateAppend.step(
      sourceText, adding: text, translated: translatedSource, continues: continues,
      maxBytes: Self.maxSourceBytes)
    // 日志可记：只有字数
    Log.translate.info("增量翻译：接 \(text.count) 字 · \(step.rawValue) · \(cards.count) 张卡")
    notice = nil
    noticePermission = nil
    missedSelection = false
    showsHistory = false
    switch step {
    case .repeats: return
    case .tooLong:
      historyList.island?.show(
        "这一段没接上", detail: "接上就超过 32 KB 上限了；先清空，再从头接", tone: .warning)
      return
    case .append, .restart: break
    }
    sourceText = TranslateAppend.source(sourceText, adding: text)
    appends += 1
    // 替换、盖回只管得了一段原文：接过以后都不给
    replaceSource = nil
    overlayShot = nil
    copiedSource = fromCopy ? sourceText : nil
    guard step == .append, let request else { return start() }
    sourceTouched = false
    translatedSource = sourceText
    // 目标语言沿用第一段定下来的；接上来的单个词、一句外文都照译文翻（词典格式、讲解接不起来）
    self.request = TranslateRequest(
      text: TranslateAppend.join(request.text, Self.preprocess(text)), from: request.from,
      to: request.to, inPanel: true)
    recordedPrimary = nil
    dictionaryTask?.cancel()
    dictionary = nil
    for service in alignCards() { run(service) }
  }

  /// 前面那次翻的能接着用：出的是译文（不是查词、讲解、词典的释义），语言没在收着时换过
  private var continues: Bool {
    request != nil && !isWordLookup && !languageChanged && !cards.isEmpty
      && cards.allSatisfy { !$0.service.kind.isDictionary && !explains($0.service) }
  }

  /// 接上一段之后，卡片照设置里现在的服务对一遍：关掉的收走、新开的补上（从头翻整篇）、折叠着的停下来记着、换过配置的换成新的那份。
  /// 返回要跑的；正在翻的不用动，翻完手头这一截自己接着翻后面的（run）
  private func alignCards() -> [TranslateService] {
    let collapsed = collapsed()
    var waiting: [TranslateService] = []
    let aligned = services.enabled.filter { !$0.kind.isDictionary }.map { service in
      let old = cards.first { $0.id == service.id }
      var card = old ?? Card(service: service, state: .waiting)
      card.service = service
      if collapsed.contains(service.id) {
        stop(service.id)
        card.state = .idle
        card.opened = false
      } else if old?.service != service || tasks[service.id] == nil {
        // 先都标成在翻：不然排在前面的一出错，后面还没开跑的那张拿着上一段的「完成」当了主结果
        card.state = card.pendingState
        card.opened = false
        waiting.append(service)
      }
      return card
    }
    for card in cards where !aligned.contains(where: { $0.id == card.id }) { stop(card.id) }
    cards = aligned
    return waiting
  }

  /// 停掉这个服务正在跑的那次（没有就不管）；卡片的状态由调用方改
  private func stop(_ id: String) {
    tasks[id]?.task.cancel()
    tasks[id] = nil
    staged[id] = nil
  }

  /// 用当前原文开新会话（语言设置变了也调它重译）。fresh：绕过短时缓存、用新结果覆盖（⌘R；issue #70）
  func start(fresh: Bool = false) {
    languageChanged = false
    sourceTouched = false
    cancel()
    if !incremental { entry = nil }
    showsHistory = false
    notice = nil
    noticePermission = nil
    onlyDictionaries = false
    missedSelection = false
    translatedSource = sourceText.trimmingCharacters(in: .whitespacesAndNewlines)
    let text = Self.preprocess(sourceText)
    guard !text.isEmpty else { return }
    guard text.utf8.count <= Self.maxSourceBytes else {
      notice = String(localized: "原文太长（上限 32 KB），请分段翻译")
      cards = []
      return
    }
    var plan = Self.plan(for: text)
    // 增量翻译亮着时单个词、一句外文也照译文翻：后面还要接，词典格式的释义、讲解接不起来
    if incremental {
      plan.request.isWord = false
      plan.request.explainable = false
    }
    detected = plan.detected
    fixedSource = plan.fixedSource
    target = plan.request.to
    abandonedTarget = plan.abandonedTarget
    request = plan.request
    isWordLookup = plan.request.isWord
    recordedPrimary = nil
    // 词典类服务只查单词和短语（S2）；折叠着的不自动翻译，点开再翻
    let lookup = !incremental && (WordLookup.isWord(text) || WordLookup.isPhrase(text))
    let collapsed = collapsed()
    cards = services.enabled.filter { lookup || !$0.kind.isDictionary }.map {
      Card(service: $0, state: collapsed.contains($0.id) ? .idle : .waiting)
    }
    onlyDictionaries = cards.isEmpty && !services.enabled.isEmpty
    // 日志可记：只有字数
    Log.translate.info(
      "翻译：\(text.count) 字 · \(detected.map { "\($0)" } ?? "?") → \(target.map { "\($0)" } ?? "?") · \(cards.count) 个服务（折叠 \(collapsed.count)）\(lookup ? " · 查词" : "")\(fresh ? " · 不用缓存" : "")"
    )
    runAll(text, fresh: fresh)
  }

  /// 开跑、查系统词典（首查要加载词典，最多约 0.3 s）：单个词先开跑、后台查，查到就在结果区最上面出词典卡片；
  /// 2–3 个词的先查词典，查到同一个词头才算查词（词典卡 + 大模型单词模式，第四轮体检 U2），定了再开跑
  private func runAll(_ text: String, fresh: Bool) {
    dictionaryTask?.cancel()
    dictionary = nil
    let defaults = UserDefaults.standard
    let showsDictionary =
      !incremental && defaults.bool(forKey: Prefs.translateSystemDictionary)
    let wordMode = !incremental && defaults.bool(forKey: Prefs.translateWordMode)
    guard WordLookup.isPhrase(text), showsDictionary || wordMode else {
      for card in cards where card.state != .idle { run(card.service, fresh: fresh) }
      guard WordLookup.isWord(text), showsDictionary else { return }
      dictionaryTask = Task {
        let entry = await WordLookup.systemDictionary(text)
        guard !Task.isCancelled else { return }
        dictionary = entry
      }
      return
    }
    dictionaryTask = Task {
      let entry = await WordLookup.systemDictionary(text)
      // 查的时候被取消（新会话、收起）：卡片已标成中断，再打开时 resumeInput 照普通翻译重跑
      guard !Task.isCancelled else { return }
      if let entry, WordLookup.sameHeadword(entry, text) {
        if showsDictionary { dictionary = entry }
        if wordMode {
          request?.isWord = true
          isWordLookup = true
        }
      }
      for card in cards where card.state != .idle { run(card.service, fresh: fresh) }
    }
  }

  /// 去首尾空白；设置里开了就把同一段里的换行接起来（PDF 复制出来的段落）：OCR.joiningLines，段内接行规则和识字同一个 OCR.joinLine
  /// （中日文直接连、其它加空格、行尾连字符接回；空行是段落分隔，保留成一个空行，体检 A32）
  private static func preprocess(_ source: String) -> String {
    let text = source.trimmingCharacters(in: .whitespacesAndNewlines)
    guard UserDefaults.standard.bool(forKey: Prefs.translateRemoveNewlines) else { return text }
    return OCR.joiningLines(text, paragraphSeparator: "\n\n")
  }

  /// 复制即译要不要翻这段（体检 A12，纯函数配单测）：网址、路径、纯数字 / 符号、超长的都静默跳过（不弹浮窗）；
  /// 第一语言的文字照翻成第二语言（2026-10-29 用户反馈复制中文不弹，以前目标「自动」时一律跳过）。
  /// translated：最近一次翻译的原文，同一段再复制一次不重翻（B20）
  static func worthTranslating(
    copied text: String, translated: String?, first: Lang, second: Lang
  ) -> Bool {
    let trimmed = text.trimmingCharacters(in: .whitespacesAndNewlines)
    guard !trimmed.isEmpty, trimmed != translated, trimmed.utf8.count <= maxSourceBytes else {
      return false
    }
    let oneLine = !trimmed.contains(where: \.isNewline)
    if !trimmed.contains(where: \.isWhitespace),
      ["http://", "https://", "file://"].contains(where: { trimmed.lowercased().hasPrefix($0) })
    {
      return false
    }
    if oneLine, trimmed.hasPrefix("/") || trimmed.hasPrefix("~/") { return false }
    return Lang.detect(trimmed, preferring: [first, second]) != nil
  }

  /// 按浮窗上选的源 / 目标（全局记住的）和检测结果定这次的请求。inPanel：翻译浮窗里的请求——单个词时让大模型按词典格式回答、
  /// 一句外文时打开了讲解的服务讲解、服务的附加要求接上（issue #35）；静默替换和截图翻译的原位覆盖传 false，只要干净的译文。
  /// 截图翻译的原位覆盖按整图文字定一次方向，各段共用（TranslateSegments）
  static func plan(for text: String, inPanel: Bool = true) -> (
    request: TranslateRequest, detected: Lang?, fixedSource: Lang?, abandonedTarget: Lang?
  ) {
    let defaults = UserDefaults.standard
    let (first, second) = Lang.preferredPair
    let detected = Lang.detect(text, preferring: [first, second])
    let chosenTarget = defaults.string(forKey: Prefs.translateTarget).flatMap(Lang.init(rawValue:))
    let fixedSource = defaults.string(forKey: Prefs.translateSource).flatMap(Lang.init(rawValue:))
    let plan = Lang.resolve(
      source: fixedSource, target: chosenTarget, detected: detected, first: first, second: second)
    let isWord =
      inPanel && defaults.bool(forKey: Prefs.translateWordMode) && WordLookup.isWord(text)
    let explainable =
      inPanel && !WordLookup.isWord(text)
      && SentenceExplain.applies(text, source: plan.from ?? detected, target: plan.to, first: first)
    return (
      TranslateRequest(
        text: text, from: plan.from, to: plan.to, isWord: isWord, inPanel: inPanel,
        explainable: explainable),
      detected, fixedSource, plan.fellBack ? chosenTarget : nil
    )
  }

  /// 这个服务这次是在讲解（结果是讲解不是译文：同单词卡，不自动复制、不给「替换原文」，喇叭只读第一段）
  func explains(_ service: TranslateService) -> Bool {
    request.map(service.explains) ?? false
  }

  /// 主结果是讲解卡（不给「替换原文」）
  var primaryExplains: Bool {
    primaryResult.map { explains($0.service) } ?? false
  }

  /// 静默替换：不开浮窗、不动当前会话，按列表顺序用启用的服务（没折叠的先试）、等完整结果；记历史（开着的话）。
  /// 一个服务失败就试下一个（第四轮体检 U14），都失败才抛最后一个的错误；被取消、输出被截断的不往下试（截断换一家多半也一样长；中途停下的往下试，换一家审核、负载都不一样）。
  /// 不套「把换行合成一段」：要替换回去的文字，段落得保住；也不用单词模式（替换回去的要是译文，不是释义）
  func translateOnce(_ source: String) async throws -> String {
    let text = source.trimmingCharacters(in: .whitespacesAndNewlines)
    guard !text.isEmpty, text.utf8.count <= Self.maxSourceBytes else {
      throw TranslateError(message: String(localized: "原文为空或太长"))
    }
    let request = Self.plan(for: text, inPanel: false).request
    let services = orderedServices
    // 只启用了词典类服务（有道词典）：它们只查单词，替换不了一段话（第五轮体检 U8，原来报「没有启用的翻译服务」）
    var failure: Error = TranslateError.config(
      services.isEmpty
        ? String(localized: "没有启用的翻译服务") : String(localized: "启用的服务只能查单词，翻译句子要再启用一个翻译服务"))
    for service in services where !service.kind.isDictionary {
      do {
        var latest = ""
        for try await partial in stream(service, request) { latest = partial }
        try Task.checkCancellation()
        guard !latest.isEmpty else { throw TranslateError.emptyResult }
        let defaults = UserDefaults.standard
        if defaults.bool(forKey: Prefs.translateHistoryEnabled) {
          history.add(
            source: text, target: request.to, result: latest, service: service.name,
            limit: defaults.integer(forKey: Prefs.translateHistoryLimit))
        }
        return latest
      } catch {
        if error is CancellationError || Task.isCancelled
          || (error as? TranslateError) == .truncated
        {
          throw error
        }
        failure = error
      }
    }
    throw failure
  }

  /// 重试 / 重跑一张卡：用设置里现在的那一份（第四轮体检 E20：改了 Key、地址、模型再点重试，以前还拿着开跑时的旧配置）；
  /// 这个服务已经删掉或关掉了就把卡收掉、不跑。fresh：卡片上的「重新翻译」绕过短时缓存（issue #70）；
  /// 点开折叠卡、重跑被中断的卡传 false。翻完了的从头翻；没翻完的（增量翻译断在某一段）只接着翻后面的，前面翻好的不动
  func retry(_ id: String, fresh: Bool = true) {
    guard let index = cards.firstIndex(where: { $0.id == id }) else { return }
    guard let service = services.enabled.first(where: { $0.id == id }) else {
      stop(id)
      cards.remove(at: index)
      // 收掉的那张排在前面、后面的已经翻好了：主结果轮到后面那张
      return settlePrimary()
    }
    cards[index].service = service
    if let request, TranslateAppend.retriesWhole(request.text, covered: cards[index].covered) {
      cards[index].restart()
    }
    run(service, fresh: fresh)
  }

  /// 错误卡上的「换一个免费服务」换成哪一家（产品体检 D2）：只有一家启用、就是出错的这家、错的是限流 / 额度 / 服务出错 /
  /// 连不上那家这一类时才有（密钥不对、地址没填这种配置类，断网、被中断的不给：换一家也没用）
  func freeFallback(for card: Card) -> TranslateService.Kind? {
    guard case .failed(let error) = card.state else { return nil }
    return Self.freeFallback(
      failing: card.service, error: error, services: services.services,
      ownsKey: { $0.secret("subscriptionKey") != nil })
  }

  /// freeFallback 的纯函数（单测）：候选是微软（没填 Key 走 Edge 接口）、哔哩哔哩 Index——不用密钥、整句能翻的两家，
  /// 微软在前（成熟的机器翻译；Index 官方标着预览版）。系统翻译要先下载语言、有道词典只查单词，不算。已经在列表里关着的
  /// 也算（打开它），微软填了自己的 Key 不算免费；挑不出来是 nil（不出这个按钮）。
  /// ponytail: 不分地区——代码里翻译服务没有按地区的口径，这两家也没实测过哪里连不上（微软是 Edge 浏览器自带翻译用的接口，
  /// Index 是哔哩哔哩的公网接口）；哪天有一家在某地连不上，在这里按 Locale.current.region 筛
  static func freeFallback(
    failing: TranslateService, error: TranslateError, services: [TranslateService],
    ownsKey: (TranslateService) -> Bool
  ) -> TranslateService.Kind? {
    let enabled = services.filter(\.isEnabled)
    guard enabled.count == 1, enabled[0].id == failing.id, error.kind != .config,
      error != .offline, error != .interrupted
    else { return nil }
    return [TranslateService.Kind.microsoft, .bilibili].first { kind in
      guard kind != failing.kind else { return false }
      guard let existing = services.first(where: { $0.id == kind.rawValue }) else { return true }
      return kind != .microsoft || !ownsKey(existing)
    }
  }

  /// 点了「换一个免费服务」：加上这一家（排在列表末尾；已在列表里就原地打开）、当场翻这次的原文（只开它这一张新卡）；
  /// 出错的那家照旧启用（不替用户关）
  func useFreeService(_ kind: TranslateService.Kind) {
    let service: TranslateService
    if let index = services.services.firstIndex(where: { $0.id == kind.rawValue }) {
      services.services[index].isEnabled = true
      service = services.services[index]
    } else {
      var added = TranslateService.builtin(kind)
      added.isEnabled = true
      services.services.append(added)
      service = added
    }
    guard request != nil, !cards.contains(where: { $0.id == service.id }) else { return }
    cards.append(Card(service: service, state: .waiting))
    run(service)
  }

  /// 停掉还在跑的服务，没出完的卡片标成中断（不然卡片一直是「生成中」，隐藏的浮窗里骨架、彗星、光标动画停不下来）
  func cancel() {
    dictionaryTask?.cancel()
    for entry in tasks.values { entry.task.cancel() }
    tasks = [:]
    staged = [:]
    for index in cards.indices {
      switch cards[index].state {
      case .waiting, .running: cards[index].state = .failed(.interrupted)
      default: break
      }
    }
  }

  /// 锁屏时清空短时缓存（AppDelegate；退出时内存自然没了，清空翻译历史在 run 里认出来）
  func forgetCache() { cache.removeAll() }

  /// 这张卡还没翻的那一截（平时就是整篇）和翻完它就翻到了第几个字；都翻完了是 nil
  private func pending(_ id: String) -> (request: TranslateRequest, end: Int)? {
    guard var request, let card = cards.first(where: { $0.id == id }) else { return nil }
    let end = request.text.count
    guard card.covered < end else { return nil }
    if card.covered > 0 {
      request = TranslateRequest(
        text: TranslateAppend.pending(request.text, covered: card.covered), from: request.from,
        to: request.to, inPanel: true)
    }
    return (request, end)
  }

  /// 翻这张卡还没翻的：翻着的时候又接上来的（增量翻译），翻完这一截接着翻后面的，全翻完才算完成
  private func run(_ service: TranslateService, fresh: Bool = false) {
    stop(service.id)
    guard request != nil else { return }
    // 重跑的正是记过历史的那个：出来了照常再记一次、再复制一次（和以前重试第一个服务一样）
    if recordedPrimary == service.id { recordedPrimary = nil }
    if history.clears != cacheClears {
      cache.removeAll()
      cacheClears = history.clears
    }
    // 5 分钟内同一个服务、同一次请求翻完过：直接给那一份（不模拟逐字出、不加标记），写历史、自动复制照旧
    let settlesCached = { [self] in
      guard !fresh, let next = pending(service.id),
        let text = cache.text(for: .init(service: service, request: next.request), now: .now)
      else { return false }
      Log.translate.info("\(service.kind)：用缓存")
      settle(service.id, text, through: next.end)
      return true
    }
    while settlesCached() {}
    guard pending(service.id) != nil else { return finish(service.id) }
    runs += 1
    let run = runs
    let task = Task {
      // 取消后流缓冲里的增量照样会交出来（AsyncThrowingStream 先交完缓冲再结束）：每一段都先看还是不是自己的，
      // 不然收起时标成「已中断」的卡被改回「生成中」，流结束后又不收尾，卡就一直转（B1）
      let current = { !Task.isCancelled && self.tasks[service.id]?.run == run }
      while current(), let next = pending(service.id) {
        if settlesCached() { continue }
        let head = cards.first { $0.id == service.id }?.settled ?? ""
        let started = ContinuousClock.now
        var latest = ""
        do {
          for try await text in stream(service, next.request) {
            guard current() else { return }
            latest = text
            stage(service.id, TranslateAppend.join(head, text))
          }
          // 取消时流会正常结束而不是抛错：这里不能把半截结果当成完成
          guard current() else { return }
          // 前面有译文时，这一段一个字没出不能悄悄当成翻完了
          if latest.isEmpty, !head.isEmpty { throw TranslateError.emptyResult }
          Log.translate.info(
            "\(service.kind)：好了 \(Int((ContinuousClock.now - started) / .milliseconds(1))) ms · \(latest.count) 字"
          )
          if !latest.isEmpty {
            cache.store(latest, for: .init(service: service, request: next.request), now: .now)
          }
          settle(service.id, latest, through: next.end)
        } catch {
          guard current(), !(error is CancellationError) else { return }
          let failure = error as? TranslateError
          if failure?.kind == .notFound {
            Log.translate.info("\(service.kind)：没有这个词")
          } else {
            Log.translate.warning(
              "\(service.kind)：没成 \(failure.map { "\($0.kind) \($0.status.map { "\($0)" } ?? "-")\($0 == .truncated ? " 截断" : $0 == .stopped ? " 中途停下" : "")" } ?? Log.reason(error))"
            )
          }
          // 截断、中途停下：半截照常显示、另写一行说明；不写历史、不自动复制（primaryResult 不认它）。后面接上来的照翻
          let state = Self.state(after: error, latest: latest)
          if case .truncated(_, let reason) = state {
            settle(service.id, latest, through: next.end, cut: reason)
          } else {
            update(service.id, state)
            break
          }
        }
      }
      guard current() else { return }
      tasks[service.id] = nil
      if pending(service.id) == nil { return finish(service.id) }
      // 没成：让后面已经出来的那张轮上
      settlePrimary()
    }
    tasks[service.id] = (run, task)
    // 在这之后才标成在翻：正在翻的卡都有任务（alignCards 靠它认）
    if let card = cards.first(where: { $0.id == service.id }) {
      update(service.id, card.pendingState)
    }
  }

  /// 翻好一截，后面还有的先照「在翻」摆着
  private func settle(
    _ id: String, _ piece: String, through end: Int, cut: TranslateError? = nil
  ) {
    guard let index = cards.firstIndex(where: { $0.id == id }) else { return }
    cards[index].settle(piece, through: end)
    if let cut { cards[index].cut = cut }
    if pending(id) != nil { update(id, cards[index].pendingState) }
  }

  /// 全翻完了：定下这张卡的样子和主结果
  private func finish(_ id: String) {
    guard let card = cards.first(where: { $0.id == id }) else { return }
    update(id, card.cut.map { .truncated(card.settled, reason: $0) } ?? .done(card.settled))
    settlePrimary()
  }

  /// 流抛错后卡片的状态（纯函数，配单测）：输出到上限被截断、服务中途停下，且已经出来了字的是 .truncated（半截照常显示），
  /// 其余是 .failed（不是 TranslateError 的包成服务类错误）
  static func state(after error: Error, latest: String) -> CardState {
    let error = error as? TranslateError ?? TranslateError(message: error.localizedDescription)
    return [.truncated, .stopped].contains(error) && !latest.isEmpty
      ? .truncated(latest, reason: error) : .failed(error)
  }

  private func update(_ id: String, _ state: CardState) {
    // 完成 / 出错 / 重跑带着这张卡最新的样子：攒着没写进去的那段作废，别在之后把它改回「生成中」
    staged[id] = nil
    guard let index = cards.firstIndex(where: { $0.id == id }) else { return }
    cards[index].state = state
  }

  /// 流式的字先攒着，一帧最多写一次进 cards、几张卡一起写（美化与提速 P5）：每个服务的每段增量都是主线程上单独的一次
  /// job，段段都改模型的话浮窗整块跟着重算、重排一遍（三张卡一起出字时一秒上百次）。离上次写进去不到一帧就等满一帧，
  /// 闲着之后的第一段马上写。完成 / 出错 / 重跑经 update 把攒着的那段扔掉（它们带着完整的字），取消时整个清空
  private func stage(_ id: String, _ text: String) {
    staged[id] = text
    guard !flushScheduled else { return }
    flushScheduled = true
    let delay = Self.flushDelay(now: CACurrentMediaTime(), last: lastFlush, frame: flushFrame)
    Task {
      if delay > 0 { try? await Task.sleep(for: .seconds(delay)) }
      flushStaged()
    }
  }

  /// 把攒着的字写进还在生成的卡（一次改 cards）；卡已经完成、出错、被取消的不动（B1：不把它改回「生成中」）
  private func flushStaged() {
    flushScheduled = false
    lastFlush = CACurrentMediaTime()
    guard !staged.isEmpty else { return }
    var next = cards
    var changed = false
    for (id, text) in staged {
      guard let index = next.firstIndex(where: { $0.id == id }) else { continue }
      switch next[index].state {
      case .waiting, .running:
        if next[index].state != .running(text) {
          next[index].state = .running(text)
          changed = true
        }
      default: break
      }
    }
    staged = [:]
    if changed { cards = next }
  }

  /// 攒着的字还要等多久才写进模型（纯函数，配单测）：离上次写进去满一帧（frame，按 60 Hz：120 Hz 的屏也不必
  /// 一秒改 120 次模型）就马上写，不满就等到满
  static func flushDelay(now: CFTimeInterval, last: CFTimeInterval, frame: CFTimeInterval)
    -> CFTimeInterval
  {
    max(0, last + frame - now)
  }

  /// 主结果定下来（或换成了另一个服务的）时写历史、自动复制，同一个服务只做一次：后面的服务再出来不各复制一次（U1）。
  /// 复制即译带来、还没改过的原文不复制：免得盖掉用户刚复制的原文，体检 A19；
  /// 本 App 写剪贴板都经 Paster.write，watcher 按 ownChangeCount 跳过，不会自己触发自己
  private func settlePrimary() {
    guard let request, let primary = primaryResult, primary.service.id != recordedPrimary else {
      return
    }
    let (service, text) = primary
    recordedPrimary = service.id
    // 焦点在原文框，结果出来了读屏不知道（第四轮体检 U12）：浮窗是 key 时把译文开头读出来（自动复制不另播）
    if isPanelKey() {
      Island.announce(
        "\(Self.announcement(service: service.shortName, text: cards.first { $0.id == service.id }?.newest ?? text))"
      )
    }
    // 增量翻译：收着时翻完的只写历史，用户在别处干活、或正要划下一段（取词要借剪贴板），不能这时候换掉剪贴板
    let hidden = incremental && !isBringing && !isPanelShown()
    let defaults = UserDefaults.standard
    // 接过几段的只留整篇那一条（entry）；关着历史、但收藏过的也跟到整篇
    if defaults.bool(forKey: Prefs.translateHistoryEnabled)
      || entry.map(history.isFavorite) == true
    {
      entry = history.add(
        source: request.text, target: request.to, result: text, service: service.name,
        limit: defaults.integer(forKey: Prefs.translateHistoryLimit), continues: entry)
    }
    // 单词模式的结果是一段释义、讲解卡是一段讲解（issue #35），都不自动复制（划个词查一下，剪贴板不该被换掉）
    // 和 ⌘1–9 一样对勾 + 整卡闪一下：剪贴板被换掉了要看得出来
    if Self.autoCopies(
      enabled: defaults.bool(forKey: Prefs.translateAutoCopy),
      isWord: request.isWord || service.explains(request),
      copied: copiedSource, translated: translatedSource, hidden: hidden)
    {
      copyCard(service.id, announces: false)
    }
  }

  /// 主结果的播报（纯函数，配单测）：「服务名：译文开头一两句」，太长截到 80 个字
  static func announcement(service: String, text: String) -> String {
    var end = text.endIndex
    var count = 0
    text.enumerateSubstrings(
      in: text.startIndex..., options: [.bySentences, .substringNotRequired]
    ) { _, range, _, stop in
      count += 1
      if count == 2 {
        end = range.upperBound
        stop = true
      }
    }
    let head = text[..<end].trimmingCharacters(in: .whitespacesAndNewlines)
    let shown = head.count > 80 ? String(head.prefix(80)) + "…" : head
    return String(localized: "\(service)：\(shown)")
  }

  /// 这次的结果自动复制吗（纯函数，配单测）：设置开着、不是查词（释义不该换掉剪贴板）、原文不是复制即译带来又没改过的，
  /// 也不是增量翻译收着时翻完的（hidden）
  static func autoCopies(
    enabled: Bool, isWord: Bool, copied: String?, translated: String?, hidden: Bool = false
  ) -> Bool {
    enabled && !isWord && !hidden && (copied == nil || copied != translated)
  }

  // MARK: 浮窗快捷键（对标 Bob）

  /// 打开设置 › 翻译（⌘,、「⋯」菜单、空状态的按钮传 nil）；错误卡传服务 id，直达那个服务的详情页（体检 C5）。
  /// 由 AppDelegate 接上
  @ObservationIgnored var openSettings: (_ service: String?) -> Void = { _ in }
  /// 把焦点还给原文框（关历史时），由 AppDelegate 接上
  @ObservationIgnored var focusSource: () -> Void = {}
  /// 浮窗是不是 key（主结果出来时播报，U12），由 AppDelegate 接上
  @ObservationIgnored var isPanelKey: () -> Bool = { false }
  /// 浮窗露着、又没有在读别的 App 的选区（增量翻译翻完能不能自动复制），由 AppDelegate 接上
  @ObservationIgnored var isPanelShown: () -> Bool = { true }
  /// 把原文记成一条新便签（原文那一排的「记成便签」，产品体检 C7），由 AppDelegate 接上
  @ObservationIgnored var recordNote: (String) -> Void = { _ in }

  static let fontScales = 0.8...1.6

  /// ⌘R 重新翻译、⌘D 收藏（全 App 收藏都是 ⌘D，⌘S 只表示存储，体检 A31）、⌘P 固定、⌘Y 历史、⌘, 设置（和「⋯」菜单的键位一致）、
  /// ⌘+ / ⌘- / ⌘0 字号、⌘1–9 复制第 N 张卡；历史开着时先给列表（⌘K ⌘⌫ ⌘Z ⌘C ⇧⌘C ⌘D，见 HistoryList）。
  /// ⌘C / ⌘V / ⌘A 等编辑键不在这里（交给输入框），⌘W 在 OverlayPanel。返回 true 表示处理了
  func handleKeyEquivalent(_ event: NSEvent) -> Bool {
    if showsHistory, historyList.handleKeyEquivalent(event) { return true }
    let flags = event.modifierFlags.intersection([.command, .control, .option, .shift])
    // 字母、标点按打出来的字认（E2）；数字照旧按键位
    let code = event.typedKeyCode
    // ⌘+ 在多数键盘上要按 ⇧（⌘⇧=），两种都认
    guard flags == .command || (flags == [.command, .shift] && code == kVK_ANSI_Equal) else {
      return false
    }
    let defaults = UserDefaults.standard
    let scale = defaults.double(forKey: Prefs.translateFontScale)
    switch code {
    case kVK_ANSI_Y:
      showsHistory.toggle()
    case kVK_ANSI_Comma:
      openSettings(nil)
    case kVK_ANSI_R:
      if sourceText.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty {
        NSSound.beep()
      } else {
        start(fresh: true)
      }
    case kVK_ANSI_D:
      if !toggleFavorite() { NSSound.beep() }
    // ⌘W 在 OverlayPanel 里统一处理（各浮层都认，固定着也关）
    case kVK_ANSI_P:
      defaults.set(!defaults.bool(forKey: Prefs.floatingPinned), forKey: Prefs.floatingPinned)
    case kVK_ANSI_Equal, kVK_ANSI_KeypadPlus:
      defaults.set(min(scale + 0.1, Self.fontScales.upperBound), forKey: Prefs.translateFontScale)
    case kVK_ANSI_Minus, kVK_ANSI_KeypadMinus:
      defaults.set(max(scale - 0.1, Self.fontScales.lowerBound), forKey: Prefs.translateFontScale)
    case kVK_ANSI_0:
      defaults.set(1.0, forKey: Prefs.translateFontScale)
    default:
      guard let digit = HotKey.digitKeys.firstIndex(of: code) else { return false }
      if !(cards.indices.contains(digit) && copyCard(cards[digit].id)) { NSSound.beep() }
    }
    return true
  }

  /// 历史搜索框的编辑命令（doCommandBy，输入法组字时不会来）：↑↓ 选、↩ 重新翻译这条、⇧Tab 换范围、
  /// → 在搜索词末尾时打开动作菜单（同剪贴板 / 启动器）、Esc 先清搜索词再关历史（回到浮窗）；
  /// ⌘K 菜单开着时先给它（HistoryList.handleMenuCommand）。
  /// 返回 false 交还字段编辑器；历史已关（搜索框还在淡出）时一律交还。
  /// event：判断「光标在搜索词末尾」时要看的那一下按键事件，默认就是正在派发的这一下；单测传 nil，
  /// 不去读 NSApp.currentEvent（并行时别的测试留下的事件会让判断落到它们身上）
  func handleHistoryCommand(_ selector: Selector, event: NSEvent? = NSApp.currentEvent) -> Bool {
    guard showsHistory else { return false }
    if historyList.showsActions { return historyList.handleMenuCommand(selector) }
    switch selector {
    case #selector(NSResponder.moveUp(_:)): historyList.move(by: -1)
    case #selector(NSResponder.moveDown(_:)): historyList.move(by: 1)
    case #selector(NSResponder.insertNewline(_:)):
      guard let entry = historyList.selected else {
        NSSound.beep()
        return true
      }
      translate(entry.source, appends: false)
    case #selector(NSResponder.insertBacktab(_:)): historyList.favoritesOnly.toggle()
    case #selector(NSResponder.moveRight(_:))
    where historyList.selected != nil
      && HistoryList.caretAtEnd(of: historyList.query, event: event):
      historyList.showsActions = true
    case #selector(NSResponder.cancelOperation(_:)):
      if historyList.query.isEmpty { showsHistory = false } else { historyList.query = "" }
    default: return false
    }
    return true
  }
}
