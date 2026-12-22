// 晾衣绳（第十族，2026-10-26 拍板；SPEC 和拍板页在 macos/build/research/clothesline-2026-10-26/，规矩在
// mac-overlay-panel §14、长相在 mac-whisker/capture.md「晾衣绳」）：截完图挂到屏幕顶上一根绳子上，
// 手边常备一排——它和右下角的常驻缩略图二选一（设置 › 截图「截完图放哪」，拍板 B1）。
// 挂的就是截图历史里的那几条（拍板 B2：挂着的在这里记一笔，取下只是把这一笔去掉，历史不动；历史里删掉的跟着取下，forget），
// 不另存一份数据；挂着的、固定的编号记在这台 Mac 的偏好里，重新安装、更新、重启后照旧挂着（2026-12-11 用户「全部保留」，
// 推翻 B3 的「退出即清」；memory）。最多 8 张、屏幕窄时按宽度减，超了最旧的自动取下（还在历史里）。
// 什么时候出来（C1 D3；2026-12-14 用户「整条菜单栏都是触发器」，拍板 D1 D2）：指针在菜单栏刘海左边那一整段上**停住** 0.3 秒
// （那一段、停多久在设置里能改，可以不用悬停），绳子受重力从菜单栏后面掉下来，离开 0.4 秒整块滑回去。在菜单栏里按一下鼠标
// （去点菜单、点图标）这一趟就不出、出着的收起，菜单开着时不出，岛占着的那一块（刘海、耳朵）归岛；
// 只在鼠标所在的那块屏上，换屏跟过去；另有一个可设的全局快捷键（HotKeyAction.clothesline，默认不占键）。收不收按鼠标位置算，
// 不用追踪区的进出（面板改尺寸会重建追踪区、淡出时进来的事件会丢，同程序坞预览 mac-dock-preview §5）。
// 动作（2026-12-09 重做，拍板页 https://claude.ai/artifact/3XbxGtxoRiK412iwTMkm5U）：绳子是静止的弧线，动全在几根弹簧上
// （ClotheslineMotion）；截图飞过来沿弹道正好落在卡片静止的位置（FlyCard.Toss），落到那一帧带着速度交给这里（catchCard），
// 历史还没记好就先挂这个编号的占位图（编号在截图那一刻就定好了，ShotHistory.record 的 id）。
// 面板和常驻缩略图同是 HoverKeyPanel（第五轮体检 A3）：无边框、不激活本 App、状态栏层级（截图的冻结帧和录屏的白名单按
// 层级都不收它）、所有桌面上都在；指针在一张卡片上停够、最近没在别处打字时临时当 key 接 ⌘C 拷贝、⌘S 存储、Esc 收起
// 绳子，移开就还键盘。
// **不加 fullScreenAuxiliary**，所以别的 App 全屏占着那块屏时它不出来（拍板 D3，同便签屏幕边缘的药丸）。整块透明、
// 没有毛玻璃底：透明的地方系统自己点穿，只有卡片接鼠标。收起前先还键盘，所以收起直接把内容滑走、再藏窗口（OverlayPanel
// 要替身是因为淡出时它还当着 key）。
// 内容在 ClotheslineView.swift，几何和时机在 ClotheslineLayout.swift（纯函数），弹簧在 ClotheslineMotion.swift（纯值）。

import AppKit
import SwiftUI

/// 绳子上要画的东西（Clothesline 填，视图只读）
@Observable final class ClotheslineModel {
  /// 挂着的历史编号，挂上的先后（先挂上的靠外）。**它就是「挂着」那个标记**（拍板 B2）：不进库，记在这台 Mac 的偏好里
  /// 跨重启（Clothesline.memory，2026-12-11）
  private(set) var pegged: [UUID] = []
  /// 这块屏上排好的样子（面板内坐标）
  var plan = ClotheslineLayout.Plan()
  /// 鼠标停在哪一张上（压一层蒙层、右上角出 ✕）；截图自检直接摆它
  var hovered: UUID? { didSet { if hovered != oldValue { onHover(hovered) } } }
  /// 停到一张上 / 离开（Clothesline 接：拿键盘、还键盘，A3）
  @ObservationIgnored var onHover: (UUID?) -> Void = { _ in }
  /// 这一帧每张卡挂在哪、歪多少（动起来时每帧换一份；减弱动态效果时就是 plan 里静止的样子）
  var hangs: [Hang] = []
  /// 两段绳子这一帧的点（画线用）
  var ropes: [[CGPoint]] = []
  /// 刚飞到绳子上、历史还没记好的那几张：先画飞过来的那张图（占位），历史记好、缩略图读进缓存了再换（2026-12-09）
  private(set) var provided: [UUID: Placeholder] = [:]
  /// 飞过来那张的角标（复制 / 保存成功了才弹，FlyCard.Landing）：交给绳子上的这张卡弹，弹完一会儿收掉
  private(set) var badges: [UUID: FlyCard.Landing] = [:]
  /// 固定住的那几张，按固定的先后（2026-12-09 第 3 批）：排在最左、夹子深灰，新截图挤不掉；同 pegged，跨重启
  private(set) var kept: [UUID] = []
  /// 空格正在看大图的那一张和它的文件（ClotheslinePreview 读）
  var previewing: UUID?
  var previewURL: URL?

  /// 挂着的一张：面板内的框 + 绕挂点转的角度（弧度）
  struct Hang: Identifiable, Equatable {
    let id: UUID
    var rect: CGRect
    var angle: Double
  }

  /// 占位：飞过来的那张图（落地尺寸的缩略图）、原图的像素尺寸（排法要它）、是哪一种（不是截图的画角标）
  struct Placeholder {
    let image: NSImage
    let pixels: CGSize
    let kind: ShotHistory.Kind
  }

  /// 改完标注、缩略图重做好了要重画（ShotThumbnails 不是 @Observable，视图读它来建立依赖）
  private(set) var redraws = 0
  /// 卡片上的动作（Clothesline 接）
  @ObservationIgnored var onCommand: (ShelfCard.Command, ShotHistory.Item) -> Void = { _, _ in }
  /// 挂着的、固定的那两串变了（Clothesline 接：记进偏好，重启后挂回去）
  @ObservationIgnored var onListChange: () -> Void = {}
  /// 截图历史：绳子只是它的一个视图（B2）。这次用不了（功能关着、历史关着）时是 nil，什么都挂不上
  @ObservationIgnored let history: ShotHistory?

  init(history: ShotHistory?) { self.history = history }

  func touch() { redraws += 1 }

  /// 右键菜单和旁白动作（一节一组，节间分隔线）：截图「改标注 / 拷贝 / 存储 / 共享… / 上传并拷贝链接 / 钉图 /（存过的）在访达中显示 /
  /// 在历史里看 ｜ 固定（固定着的是「取消固定」）/ 取下 ｜ 从历史里删掉」——同常驻缩略图那一整套（拍板 C3），多了「改标注」和末尾两节；
  /// 录制的那几条没有图，只有「拷贝 / 共享… / 打开 / 在访达中显示 / 在历史里看」，录屏另有「转成 GIF / 压缩」（同视频卡，
  /// 第四轮体检 U1；压缩出来的那段没有「压缩」）和「修剪…」（第七轮体检 N5）。纯函数，配单测
  static func menu(
    for item: ShotHistory.Item, kept: Bool = false, screenshotOn: Bool = Feature.screenshot.isOn,
    transcribeOn: Bool = Feature.transcribe.isOn
  )
    -> [[ShelfCard.Command]]
  {
    let line: [ShelfCard.Command] = [kept ? .unkeep : .keep, .unpeg]
    guard item.filePath == nil else {
      let convert = VideoJob.available(
        for: item.kind, file: item.filePath.map { URL(filePath: $0) })
      let trim: [ShelfCard.Command] = ShotHistory.canTrim(item) ? [.trim] : []
      let transcribe: [ShelfCard.Command] =
        ShotHistory.canTranscribe(item, pluginOn: transcribeOn) ? [.transcribe] : []
      return [
        [.copy, .share] + convert.map(\.command) + transcribe + [.open] + trim + [
          .reveal, .history,
        ],
        line, [.forget],
      ]
    }
    let saved: [ShelfCard.Command] = item.savedPath == nil ? [] : [.reveal]
    // 截图这个功能关掉时绳子整个就没了，这里仍按开关给（同常驻缩略图）
    let pin: [ShelfCard.Command] = screenshotOn ? [.upload, .pin] : []
    return [[.edit, .copy, .save, .share] + pin + saved + [.history], line, [.forget]]
  }

  /// 挂着、而且历史里还在的那几条（历史里删掉的跟着没，B2；按编号找，P2）
  var items: [ShotHistory.Item] {
    guard let history else { return [] }
    return pegged.compactMap(history.item)
  }

  /// 挂着、排得上的那几张和它们原图的像素尺寸：历史里的，加上刚接住、历史还没记好的占位。
  /// 固定的排在最前（按固定的先后，挂在最左），其余按挂上的先后
  var hangable: [(id: UUID, pixels: CGSize)] {
    let loose = pegged.filter { !kept.contains($0) }
    return (kept.filter(pegged.contains) + loose).compactMap { id in
      size(of: id).map { (id, $0) }
    }
  }

  func isKept(_ id: UUID) -> Bool { kept.contains(id) }

  /// 固定 / 取消固定；at：排在固定的里第几（⌘Z 挂回去时回到原来那儿），默认排最后
  func setKept(_ id: UUID, _ on: Bool, at index: Int? = nil) {
    kept.removeAll { $0 == id }
    if on, pegged.contains(id) { kept.insert(id, at: min(index ?? kept.count, kept.count)) }
    onListChange()
  }

  /// 一张的原图像素尺寸：历史里的，或者占位那张
  func size(of id: UUID) -> CGSize? {
    history?.item(id)?.pixelSize ?? provided[id]?.pixels
  }

  var isEmpty: Bool { hangable.isEmpty }

  /// 拖的那一下要的文件（ShotHistory.dragFileNow，挂上来时就备好了）。还没有（刚改完标注、改了存成的格式，产品体检 C6）
  /// 就现在去做一份、同一张只做一次，做好了接着拖就有了
  func dragFile(for item: ShotHistory.Item) -> URL? {
    guard let history else { return nil }
    if let file = history.dragFileNow(for: item) {
      // 截图的那份几次拖共用，拖进文件夹又是移动（第 3 批）：每次交出去一份自己的克隆（APFS 上常数时间），
      // 访达挪走的只是这一次的——不然先拖进聊天、上传框（发送时才读文件）再拖进文件夹，那边引用的就没了
      guard item.filePath == nil else { return file }
      return ShotHistory.clone(
        file, to: ShotHistory.freshFolder().appending(path: file.lastPathComponent)) ?? file
    }
    guard preparing.insert(item.id).inserted else { return nil }
    Task {
      _ = await history.dragFile(for: item)
      preparing.remove(item.id)
    }
    return nil
  }

  /// 正在做拖出文件的那几张
  @ObservationIgnored private var preparing: Set<UUID> = []
  /// 角标已经弹过的那几张
  @ObservationIgnored private var badgesShown: Set<UUID> = []

  /// 挂着的这一条（每帧每张卡都要找：按编号，不在整个历史里线性找，P2）
  func item(_ id: UUID) -> ShotHistory.Item? {
    pegged.contains(id) ? history?.item(id) : nil
  }

  /// 换一批（Clothesline 算好容量之后给）；拿下去的那几张的占位和角标一起清掉
  func setPegged(_ ids: [UUID]) {
    pegged = ids
    let still = Set(ids)
    if provided.keys.contains(where: { !still.contains($0) }) {
      provided = provided.filter { still.contains($0.key) }
    }
    if badges.keys.contains(where: { !still.contains($0) }) {
      badges = badges.filter { still.contains($0.key) }
    }
    if kept.contains(where: { !still.contains($0) }) {
      kept.removeAll { !still.contains($0) }
    }
    badgesShown.formIntersection(still)
    onListChange()
  }

  /// 先挂占位（历史还没记好）
  func provide(_ id: UUID, image: CGImage, pixels: CGSize, kind: ShotHistory.Kind) {
    provided[id] = Placeholder(
      image: NSImage(cgImage: image, size: .zero), pixels: pixels, kind: kind)
  }

  /// 历史记好了、缩略图读进缓存了：不用占位了
  func confirm(_ id: UUID) {
    provided[id] = nil
  }

  /// 这张卡带着飞过来那张的角标
  func attach(_ landing: FlyCard.Landing, to id: UUID) {
    badges[id] = landing
  }

  /// 角标弹出来了（视图告诉的）：菜单栏图标跟着弹一下，停一会儿收掉。占位换成正式那张时视图会再说一次，只认第一次
  func badgeShown(_ id: UUID) {
    guard badgesShown.insert(id).inserted else { return }
    badges[id]?.onShow?()
    Task { [weak self] in
      try? await Task.sleep(for: ClotheslineLayout.badgeHold)
      guard let self else { return }
      withAnimation(.easeOut(duration: Style.fadeIn)) { self.badges[id] = nil }
    }
  }
}

/// NSObject：display link 要一个 @objc 的靶子（同钉图的 popIn、OverlayPanel 的挤压入场）
@MainActor final class Clothesline: NSObject {
  let model: ClotheslineModel
  /// 别的功能占着屏幕时不出来（AppDelegate 给：框选遮罩 / 长截图面板 / 长图标注遮罩在屏幕上——isCovered，不看
  /// 「截图还没完」那个标记——、状态屏、启动台开着）
  var isSuppressed: () -> Bool = { false }
  /// 收起了（AppDelegate 拿它排空闲回收）
  var onHide: () -> Void = {}
  /// 这块屏上刘海那一块（中间给刘海岛让位，拍板 C2；刘海岛显示在主显示器时画出来的那个也算，AppDelegate 给
  /// `Island.notchZone(on:)`）；单测和截图自检注入
  var notch: (NSScreen) -> CGRect? = { Island.notchRect(of: $0) }
  /// 这块屏上岛占着的那一块（刘海，加上挂着活动时的耳朵、提示）：停在上面不叫绳子（AppDelegate 给
  /// `Island.occupiedZone(on:)`；排法照旧只让出 notch，耳朵出来时照片不挪）
  var island: (NSScreen) -> CGRect? = { Island.notchRect(of: $0) }
  /// 从菜单栏哪一段叫出来、停多久（设置 › 截图，拍板 D1 D2；单测注入）
  var reveal: () -> Prefs.ClotheslineReveal = { Prefs.ClotheslineReveal.current() }
  var revealDelay: () -> Duration = { Prefs.clotheslineRevealDelay() }
  /// 此刻有没有菜单开着（App 的菜单、菜单栏图标的菜单、控制中心、通知中心）：开着时不出来（单测注入）
  var menuIsOpen: () -> Bool = { MenuBarItems.menuIsOpen() }
  /// 一条历史的那几样操作（AppDelegate 给，和截图历史窗口共用一份）
  var actions = ShotActions()
  /// 减弱动态效果（不动：卡片直接在静止位置上，绳子是静止的，出来收起只淡入淡出）；截图自检注入
  var reducesMotion: () -> Bool = { Style.reduceMotion }
  /// 「截完图放哪」现在选的是哪个（单测注入）：不是晾衣绳的话这根绳子整个不开——见 start()
  var placement: () -> Prefs.ShotPlacement = { Prefs.ShotPlacement.current() }
  /// 挂着的、固定的那几张记在哪（Prefs.clotheslinePegged / clotheslineKept；AppDelegate 给 .standard）：重新安装、更新、
  /// 重启后照旧挂着（2026-12-11 用户「全部保留」）。没给（单测、探针）就不记、也不挂回——测试不写用户的偏好
  var memory: UserDefaults?

  private var panel: HoverKeyPanel?
  private var host: ClotheslineHost?
  /// 挂在哪块屏上（nil = 收着）
  private var shown: NSScreen?
  /// 等着滑下来的那一下（鼠标离开那一段、挪远了就作废）
  private var pendingShow: Task<Void, Never>?
  /// 指针从哪一点开始停的（挪出 stillness 就换成新的一点、重新计时）
  private var restingAt: CGPoint?
  /// 在菜单栏里按过鼠标（去点菜单、点图标）：指针离开菜单栏之前都不出来
  private var clickedMenuBar = false
  /// 刚挂上去：先亮着不收（看得见它落在哪）
  private var holdUntil: ContinuousClock.Instant?
  /// 出来之后看鼠标在哪的定时器（收着时不跑）
  private var watch: Timer?
  private var linger = ClotheslineLayout.Linger()
  /// 挂着东西时才装的鼠标监听（绳子上空着时一点开销都不要）
  private var monitors: [Any] = []
  /// 有一张正在飞过来（截图刚出图、飞行卡片在路上）：绳子先摆出来等着它，别等卡片到了才滑下来
  private var awaitingCard = false
  private var started = false
  /// 绳子和卡片的弹簧（ClotheslineMotion）
  private var motion = ClotheslineMotion()
  /// 这块屏上挂得下的那几张和它们静止时的框（排法里放不下的不在里面：窄屏上按下标配对，不按先后硬配，B9）
  private var hung: [(id: UUID, card: CGRect)] = []
  /// 正在飞过来的那几张，按起飞的先后（expect 记下、catchCard 拿掉）：排的时候算进去、只占位置不画
  /// （评审：原来不占位，两张同时飞会落到同一个位置）
  private var incoming: [(id: UUID, pixels: CGSize)] = []
  /// 飞到之前历史就记好了的那几张：接住时直接挂历史里那条，不用占位
  private var confirmed: Set<UUID> = []
  /// 飞着飞着不挂了的那几张（编码 / 存储失败，abandon）：落到时不接
  private var dropped: Set<UUID> = []
  /// 每张卡挂在哪一边（0 左、1 右）：第一次排上时定下，之后照它排，取下一张别的不换边（评审：原来按单双定，全换边、横穿）
  private var sides: [UUID: Int] = [:]
  /// 飞过来那张的角标还没弹 / 正弹着时绳子先不收，最晚到这个时候（复制、存到慢的文件夹要一会儿）
  private var badgeDeadline: ContinuousClock.Instant?
  /// 拷贝时往哪边晃（每次换一边）
  private var nudgeLeft = false
  /// 刚取下的那一张（⌘Z 挂回去）：原来排在第几、挂在哪一边、在固定的里排第几（没固定是 nil）
  private var takenDown: (id: UUID, index: Int, side: Int?, keptAt: Int?)?
  /// 空格要看的那张文件还在备（长截图要现合成，几百毫秒）：再按一下、按别的那张、收起都作废它（评审 5）
  private var previewLoading: Task<Void, Never>?
  /// 空格看大图的那块面板：用时再建、收起后放掉（同剪贴板、启动器的 ⌘Y 大卡）
  private lazy var preview = TransientPanel { [unowned self] in
    let panel = OverlayPanel(
      size: ClotheslineLayout.previewMinimum, autoHide: .clickOutside, isPinned: { false },
      content: ClotheslinePreview(model: model))
    // 不抢键盘：空格、Esc 照旧由指针停着的那张卡收（点它里面才当 key）
    panel.becomesKeyOnlyIfNeeded = true
    panel.onHide = { [unowned self] in
      model.previewing = nil
      model.previewURL = nil
    }
    return panel
  }
  /// 每帧走一步的表；全停了就停表（Whisker §8：不能有常驻的循环动画）
  private var link: CADisplayLink?
  /// 等表停了再备的拖出文件（prepareDragFile）
  private var dragFilesWhenStill: Set<UUID> = []
  /// 上一帧的时刻：弹簧按真过去的时间走
  private var lastTick: CFTimeInterval?

  init(history: ShotHistory?) {
    model = ClotheslineModel(history: history)
    super.init()
    model.onCommand = { [unowned self] command, item in perform(command, on: item) }
    model.onListChange = { [unowned self] in remember() }
    model.onHover = { [unowned self] id in panel?.pointer(inside: id != nil) }
  }

  /// 指针停在一张卡片上时的按键（第五轮体检 A3）：⌘C 拷贝、⌘S 存储（截图才有）这一张，Esc 收起绳子；别的键不认
  private func key(_ event: NSEvent) -> Bool {
    // 晾衣绳多认的三个键（第 3 批）：空格看大图、⌫ 取下、⌘Z 挂回刚取下的
    let line = HoverKeyPanel.lineKey(for: event)
    let command = HoverKeyPanel.command(for: event)
    // ⌘Z 不用停在哪张卡上（取下之后指针下面常常是空绳子，评审 1）
    if line == .undo { return undoTakeDown() }
    // 按住不放的自动重复：空格、⌫ 只认第一下（按住 ⌫ 不一路取下去，也不漏到前台 App）
    if event.isARepeat, line == .preview || line == .takeDown { return true }
    // 大图开着（或者还在备）：空格、Esc 先收它，指针在大图上、不在哪张卡上也认
    if model.previewing != nil || previewLoading != nil, line == .preview || command == .close {
      closePreview(animated: true)
      return true
    }
    guard let id = model.hovered ?? cardUnderPointer(), let item = model.item(id) else {
      return false
    }
    switch line {
    case .preview:
      openPreview(item)
      return true
    case .takeDown:
      unpeg(id, undoable: true)
      return true
    case .undo, nil: break
    }
    guard let command else { return false }
    switch command {
    case .close: hide(animated: true)
    case .save where !ClotheslineModel.menu(for: item).joined().contains(.save): return false
    default: perform(command, on: item)
    }
    return true
  }

  var isEmpty: Bool { model.isEmpty }

  /// 卡片上的一个动作（单击、双击、✕、拖到废纸篓、右键菜单、旁白动作都走它）
  func perform(_ command: ShelfCard.Command, on item: ShotHistory.Item) {
    switch command {
    case .copy:
      actions.copy(item)
      nudge(item.id)
    case .save: actions.save(item)
    case .pin: actions.pin(item)
    case .edit: actions.edit(item)
    case .forget: actions.forget(item)
    case .history: actions.openHistory()
    case .reveal: ShotHistory.reveal(item, notice: actions.notice)
    case .open: ShotHistory.open(item, notice: actions.notice)
    case .share: actions.share(item)
    case .upload: actions.upload(item)
    case .trim: ShotHistory.trim(item, actions: actions, onLine: true)
    case .unpeg: unpeg(item.id, undoable: true)
    case .keep: keep(item.id, true)
    case .unkeep: keep(item.id, false)
    case .gif: actions.convert(item, .gif, true)
    case .compress: actions.convert(item, .compress, true)
    case .transcribe: actions.transcribe(item)
    // 绳子上没有这几样（menu 里不给）
    case .trash, .close: break
    }
  }

  /// 拷贝时那张卡轻晃一下（左右轮着来）
  private func nudge(_ id: UUID) {
    guard shown != nil, !reducesMotion() else { return }
    nudgeLeft.toggle()
    motion.nudge(id, by: (nudgeLeft ? 1 : -1) * ClotheslineMotion.copyNudge)
    startTicking()
  }

  /// 改完标注、缩略图重做好了（AppDelegate 转过来）：重画那张卡、拖出去的那份重做（旧的那份历史在改标注那一刻
  /// 就不给了，dragFileNow）
  func thumbnailChanged(_ id: UUID) {
    guard model.pegged.contains(id) else { return }
    model.confirm(id)
    model.touch()
    guard let item = model.item(id) else { return }
    prepareDragFile(item)
  }

  // MARK: 起停

  /// 起（截图这个功能开着、而且「截完图放哪」选的就是晾衣绳时）：挂着东西才真去听鼠标。
  /// 选的是别的落点就当场停掉——不光是截完图不往上挂，**之前挂着的那几张也取下**
  /// （2026-10-27 用户手测：换成「角落的缩略图」之后，鼠标停到菜单栏绳子照样滑下来）。
  /// 偏好一变 AppDelegate.applyFeatures 就再调一次这里
  func start() {
    guard placement() == .clothesline else { return stop() }
    if !started { restore() }
    started = true
    updateWatching()
  }

  /// 上次挂着的那几张挂回去（启动、打开截图、换回晾衣绳时；历史里已经没有的不挂）：先后和固定照旧。不出来、不摇，
  /// 鼠标停到菜单栏那一条才滑下来；拖出去那份先备上（表没走，当场做）
  private func restore() {
    guard let memory, let history = model.history, model.pegged.isEmpty else { return }
    let saved = { (key: String) in
      (memory.stringArray(forKey: key) ?? []).compactMap(UUID.init(uuidString:)).filter {
        history.item($0) != nil
      }
    }
    // 两串先都读出来：setPegged 一调就把偏好里的那串固定的写成空的
    let pegged = saved(Prefs.clotheslinePegged)
    let kept = saved(Prefs.clotheslineKept)
    model.setPegged(pegged)
    for id in kept { model.setKept(id, true) }
    for item in model.items { prepareDragFile(item) }
  }

  /// 挂着的、固定的记进偏好（每次变了都写：截图历史还没记好的占位也记，挂回去时历史里没有的就不挂）
  private func remember() {
    memory?.set(model.pegged.map(\.uuidString), forKey: Prefs.clotheslinePegged)
    memory?.set(model.kept.map(\.uuidString), forKey: Prefs.clotheslineKept)
  }

  /// 停（关掉截图功能、「截完图放哪」换成别的）：收起、取下全部（偏好里记着的跟着清掉，再开时是空的；退出 App 不走这里，
  /// 挂着的照旧记着），面板当场放掉（R10：原来一直留着，空闲回收又只在截图开着时才放它）
  func stop() {
    started = false
    awaitingCard = false
    incoming = []
    confirmed = []
    dropped = []
    sides = [:]
    badgeDeadline = nil
    takenDown = nil
    closePreview(animated: false)
    model.setPegged([])
    model.hovered = nil
    motion = ClotheslineMotion()
    hide(animated: false)
    updateWatching()
    reclaim()
  }

  /// 鼠标监听装着没有（单测看：挂着的全没了就该拆掉）
  var isWatchingMouse: Bool { !monitors.isEmpty }

  /// 截图框选的遮罩、长截图的面板、长图标注的遮罩还在屏幕上（AppDelegate 的 isSuppressed 用；第三轮体检 R4）。
  /// **只看这两样窗口，不看「这次截图还没完」那个标记**：框选一收起就要能出来——截完图绳子先滑下来等卡片（prepare）、
  /// 减弱动态效果时当场挂上（peg），那时这次截图还在编码、拷贝、记历史，标记一直是真的，原来就被它挡着：
  /// 绳子不先下来、挂上了也不出来
  /// 长图标注的遮罩也算：开着时绳子盖上去，双击卡片会换掉遮罩、画了一半的标注不问就没了
  static func isCovered(by windows: [NSWindow]) -> Bool {
    windows.contains {
      ($0 is SelectionOverlay || $0 is ScrollCapturePanel || $0 is AnnotatePanel) && $0.isVisible
    }
  }

  /// 这台电脑上提过晾衣绳没有：没提过就记成提过、返回 true（只这一次）。自己选过「截完图放哪」的人知道有它，不提
  static func takesHint(_ defaults: UserDefaults, domain: String?) -> Bool {
    let stored = domain.flatMap(defaults.persistentDomain(forName:)) ?? [:]
    guard stored[Prefs.screenshotPlacement] == nil, stored[Prefs.clotheslineHintShown] == nil else {
      return false
    }
    defaults.set(true, forKey: Prefs.clotheslineHintShown)
    return true
  }

  /// 落到绳子上要历史那一条的编号，它在出图之后才并行记（R6：记历史不挡出图）。返回落地时调的那一下：
  /// 记好了当场挂、没记好就等记完再挂；没记上（历史关着、写盘失败）就不挂。
  /// 飞过来的那一路（2026-12-09）卡片落到时已经先挂了占位，这里的 peg 只是把占位换成历史里那条。
  /// 拿到编号先 warm（把缩略图读进缓存）才算记好：换的那一帧卡片上就有图
  static func pegWhenRecorded(
    _ remembered: Task<UUID?, Never>, warm: @escaping (UUID) async -> Void = { _ in },
    peg: @escaping (UUID) -> Void
  ) -> () -> Void {
    var id: UUID?
    var recorded = false
    var due = false
    Task {
      id = await remembered.value
      if let id { await warm(id) }
      recorded = true
      if due, let id { peg(id) }
    }
    return {
      guard recorded else {
        due = true
        return
      }
      if let id { peg(id) }
    }
  }

  /// 历史里删掉了（历史窗口、按天数 / 总量清理、「现在清空」）：挂着的跟着取下（R10：原来只是画的时候跳过，
  /// 编号留在 pegged 里——删光了鼠标监听也一直装着，显示着时绳子上还给它留着位置）
  func forget(_ ids: [UUID]) {
    for id in ids where model.pegged.contains(id) { unpeg(id) }
  }

  /// 空闲回收：收着时把整块面板放掉（下次再建）
  func reclaim() {
    guard shown == nil, let old = panel else { return }
    panel = nil
    host = nil
    old.orderOut(nil)
    old.contentView = nil
    old.close()
  }

  // MARK: 挂上、取下

  /// 挂一张上去（截图 / 长截图 / 录制刚进历史的那一条）：挂满了最旧的自动取下（还在历史里，拍板 B3），
  /// 出来摇一下、先亮 2.5 秒。screen：飞行卡片落在哪块屏上（slot 照它排的；B9）。
  /// 飞过来的那一张（expect 过）：还在路上就只记一笔「记好了」，落到时直接挂；已经接住了（占位挂着）就把占位换掉
  func peg(_ id: UUID, on screen: NSScreen? = nil) {
    guard started, model.history != nil else { return }
    if incoming.contains(where: { $0.id == id }) {
      confirmed.insert(id)
      return
    }
    if model.pegged.contains(id), model.provided[id] != nil {
      model.confirm(id)
      if let item = model.item(id) { prepareDragFile(item) }
      return
    }
    let screen = screen ?? screenForMouse()
    var ids = model.pegged.filter { $0 != id }
    ids.append(id)
    ids = trimmed(ids, on: screen)
    model.setPegged(ids)
    awaitingCard = false
    holdUntil = .now.advanced(by: ClotheslineLayout.pegHold)
    updateWatching()
    if let screen { present(on: screen) }
    // 不是飞过来的（减弱动态效果、没有封面的录制、GIF）：在静止位置上摆一下出现（减弱动态效果时不摆）
    if shown != nil, !reducesMotion(), let card = hung.first(where: { $0.id == id })?.card {
      let pin = Self.pin(of: id, in: card)
      motion.catchCard(
        id, at: pin, target: pin, tilt: ClotheslineLayout.tilt(for: id), velocity: .zero,
        segment: segment(of: pin))
      startTicking()
    }
    if let item = model.item(id) {
      prepareDragFile(item)
    }
  }

  /// 取下（只去掉「挂着」这一笔，历史不动，拍板 B2 D2）：那儿的绳子往上一弹；
  /// 卡片往下坠一截、淡出（SwiftUI 的离场过渡），别的沿绳子滑过去补位。
  /// undoable：用户自己取下的（✕、⌫、右键、拖到废纸篓 / 文件夹）记下来，⌘Z 能挂回去
  func unpeg(_ id: UUID, undoable: Bool = false) {
    guard let index = model.pegged.firstIndex(of: id) else { return }
    takenDown = undoable ? (id, index, sides[id], model.kept.firstIndex(of: id)) : takenDown
    if model.previewing == id { closePreview(animated: false) }
    // 用户在这张卡上取下的：键盘先拿着，紧跟着的 ⌘Z、第二下 ⌫ 不落进前台 App（评审 1；指针离开绳子才还，check）
    if undoable { panel?.hold() }
    if model.hovered == id { model.hovered = nil }
    confirmed.remove(id)
    sides[id] = nil
    // 收着时不弹：看不见，下次出来也不该重放（出来之前会 settle）
    if shown != nil, let x = motion.x(of: id) {
      motion.release(at: x, segment: segment(of: CGFloat(x)))
    }
    model.setPegged(model.pegged.filter { $0 != id })
    replan()
    withAnimation(.easeIn(duration: ClotheslineLayout.leaveDuration)) { publish() }
    if model.isEmpty { hide(animated: true) }
    updateWatching()
  }

  /// ⌘Z：把刚取下的那张挂回原来的位置（原来那一边、固定的照旧固定）；历史里已经删了、已经挂回去了就不做。
  /// 返回认没认这一下（没有能撤销的就不吞，键盘照常还回去）
  @discardableResult func undoTakeDown() -> Bool {
    guard let last = takenDown, started, model.history?.item(last.id) != nil,
      !model.pegged.contains(last.id)
    else { return false }
    takenDown = nil
    var ids = model.pegged
    ids.insert(last.id, at: min(last.index, ids.count))
    sides[last.id] = last.side
    model.setPegged(ids)
    if let at = last.keptAt { model.setKept(last.id, true, at: at) }
    model.setPegged(trimmed(model.pegged, keeping: last.id, on: shown))
    replan()
    // 挂不回去了（这期间别的都固定上、挂满了）：响一声，别装作挂回去了
    guard model.pegged.contains(last.id) else {
      NSSound.beep()
      return true
    }
    if shown != nil, !reducesMotion(), let card = hung.first(where: { $0.id == last.id })?.card {
      let pin = Self.pin(of: last.id, in: card)
      motion.catchCard(
        last.id, at: pin, target: pin, tilt: ClotheslineLayout.tilt(for: last.id),
        velocity: .zero, segment: segment(of: pin))
      startTicking()
    }
    // 拖进文件夹取下的那份被挪走了：拖出去的那份先备好，挂回来第一次拖不用等
    if let item = model.item(last.id) { prepareDragFile(item) }
    updateWatching()
    return true
  }

  /// 固定 / 取消固定（第 3 批）：固定的挪到最左（换了一边的直接摆过去，不横穿整块屏），夹子换深灰；取消固定照挂上的先后排回去
  /// 绳子上要给新截图留一个位置（评审 3）：固定了这张之后新截图就挂不上了，就不固定、说一声。
  /// ponytail: 只按这块屏算；在宽屏上固定满了再到窄屏上，挂不下的那几张不画（同没固定的，换回宽屏又出来），
  /// 要处理就在换屏时也查一遍
  func keep(_ id: UUID, _ on: Bool) {
    guard model.pegged.contains(id), model.isKept(id) != on else { return }
    let side = sides[id]
    model.setKept(id, on)
    if on { sides[id] = 0 }
    if on, let screen = shown, model.history?.isOn == true {
      guard nextSlot(for: model.size(of: id) ?? .zero, on: screen) != nil else {
        model.setKept(id, false)
        sides[id] = side
        return actions.notice(String(localized: "绳子挂满了固定的，先取消固定一张"), false)
      }
      // 挪到左边、右边腾不出那张的位置时，挤掉最旧的没固定的（同挂上一张新的）
      model.setPegged(trimmed(model.pegged, keeping: id, on: screen))
    }
    replan()
    // 换到了另一边的直接摆过去（不横穿整块屏）
    if side == 1, sides[id] == 0 { motion.snap(id) }
    publish()
    // 它要从指针下面挪走了：钮跟着它走一路不对，停下来再按指针认（减弱动态效果时没有表、当场认）
    if model.hovered == id { model.hovered = nil }
    if link == nil { syncHover() }
  }

  /// 空格：看大图（同剪贴板、启动器的 ⌘Y 大卡：从这张卡长出来，不抢键盘，点外面、再按空格、Esc 收起）。
  /// 截图给拖出去的那份（现合成的成品），录制的给文件本身：Quick Look 能放
  private func openPreview(_ item: ShotHistory.Item) {
    previewLoading?.cancel()
    previewLoading = Task {
      let url = await previewFile(for: item)
      guard !Task.isCancelled else { return }
      previewLoading = nil
      // 这期间绳子收了、这张取下了：不出来，也不响
      guard let screen = shown, model.pegged.contains(item.id) else { return }
      guard let url else { return NSSound.beep() }
      model.previewing = item.id
      model.previewURL = url
      // 摆在绳子下面：挂着的卡在更高的层级上，会压住大图的上沿（评审 2）
      var visible = screen.visibleFrame
      visible.size.height = max(
        0, min(visible.maxY, Self.panelFrame(for: screen).minY) - visible.minY)
      let target = ClotheslineLayout.previewFrame(
        pixels: item.pixelSize, scale: screen.backingScaleFactor, visible: visible)
      preview.open().zoom(from: cardFrame(item.id) ?? target, to: target)
      // 指针挪到大图上（点播放、拖进度条）时键盘还拿着，空格 / Esc 照样收它
      panel?.hold()
    }
  }

  private func previewFile(for item: ShotHistory.Item) async -> URL? {
    if let path = item.filePath { return URL(filePath: path) }
    return await model.history?.dragFile(for: item)
  }

  private func closePreview(animated: Bool) {
    previewLoading?.cancel()
    previewLoading = nil
    guard let panel = preview.panel, panel.isVisible else {
      model.previewing = nil
      return
    }
    guard animated else { return panel.hide() }
    panel.unzoom(to: model.previewing.flatMap(cardFrame))
  }

  /// 指针下面那张卡（hovered 要动一下鼠标才有：取下一张后补位滑过来的那张停在不动的光标下，收不到进入）
  private func cardUnderPointer() -> UUID? {
    let mouse = NSEvent.mouseLocation
    return model.hangs.first { cardFrame($0.id).map { NSMouseInRect(mouse, $0, false) } ?? false }?
      .id
  }

  /// 一张卡这一帧在屏幕上的框（大图从它长出来、缩回它）
  private func cardFrame(_ id: UUID) -> CGRect? {
    guard let screen = shown, let hang = model.hangs.first(where: { $0.id == id }) else {
      return nil
    }
    return Self.screenRect(hang.rect, in: Self.panelFrame(for: screen))
  }

  /// 一张要飞过来了（截图刚出图，AppDelegate 在起飞时调）：给飞行卡片的那份「落到绳子上」——
  /// 最后一段跟着绳子此刻的起伏（offset），落到那一帧交给 catchCard。id 是截图历史那一条先定好的编号
  func expect(
    _ id: UUID, pixels: CGSize, kind: ShotHistory.Kind = .shot, on screen: NSScreen
  ) -> FlyCard.Catch {
    // 它在绳子上的 x（面板内坐标）和挂在哪一边：按起飞这一刻算的落点认（和 slot 同一份），之后排的时候它占着这个位置
    let next = nextSlot(for: pixels, id: id, on: screen)
    if let next { sides[id] = next.side }
    incoming.append((id, pixels))
    let x = next.map { Self.pin(of: id, in: $0.rect) - Self.panelFrame(for: screen).minX }
    return FlyCard.Catch(
      offset: { [weak self] in x.flatMap { self?.liveOffset(at: $0, on: screen) } ?? .zero },
      onCatch: { [weak self] image, top, velocity, landing in
        self?.catchCard(
          id, image: image, pixels: pixels, kind: kind, top: top, velocity: velocity,
          landing: landing, on: screen)
      })
  }

  /// 那一张不挂了（截图编码 / 存储失败：原来失败时绳子上什么都不挂）。还在飞就落到时不接；已经接住了（占位）就取下
  func abandon(_ id: UUID) {
    if incoming.contains(where: { $0.id == id }) {
      dropped.insert(id)
    } else if model.provided[id] != nil {
      unpeg(id)
    }
  }

  /// 落到了：这一张从这一帧起挂在绳子上——位置就是飞行卡片最后一帧那儿、正着，带着它的速度（横向起摆、往下砸绳子）。
  /// 历史还没记好就先挂占位（飞过来的那张图），记好了 peg 换掉；一直记不上（写盘失败、复制没成）过一会儿取下
  private func catchCard(
    _ id: UUID, image: CGImage, pixels: CGSize, kind: ShotHistory.Kind, top: CGPoint,
    velocity: CGVector, landing: FlyCard.Landing, on screen: NSScreen
  ) {
    incoming.removeAll { $0.id == id }
    guard started, model.history != nil, dropped.remove(id) == nil else {
      confirmed.remove(id)
      sides[id] = nil
      return
    }
    let ready = confirmed.remove(id) != nil
    if !ready {
      model.provide(id, image: image, pixels: pixels, kind: kind)
      Task { [weak self] in
        try? await Task.sleep(for: ClotheslineLayout.placeholderLimit)
        guard let self, self.model.provided[id] != nil else { return }
        self.unpeg(id)
      }
    }
    model.attach(landing, to: id)
    // 角标还没弹（复制 / 存储还没完）、正在弹：绳子先不收（最多等 badgeWait）
    badgeDeadline = .now.advanced(by: ClotheslineLayout.badgeWait)
    var ids = model.pegged.filter { $0 != id }
    ids.append(id)
    model.setPegged(trimmed(ids, on: screen))
    awaitingCard = false
    holdUntil = .now.advanced(by: ClotheslineLayout.pegHold)
    updateWatching()
    // 绳子这会儿收着（飞的时候按了 Esc / 快捷键、被别的功能挡过）：直接摆出来，不再掉一次——卡片已经在这个位置了
    present(on: screen, falls: shown != nil)
    if !reducesMotion(), let card = hung.first(where: { $0.id == id })?.card {
      // 飞行卡片给的是它上沿的中点：夹子在离中点 clip × 宽 的地方
      let x = Double(
        top.x - Self.panelFrame(for: screen).minX + CGFloat(ClotheslineLayout.clip(for: id))
          * card.width)
      motion.catchCard(
        id, at: x, target: Self.pin(of: id, in: card), tilt: ClotheslineLayout.tilt(for: id),
        // 屏幕坐标 y 向上，面板里 y 向下
        velocity: CGVector(dx: velocity.dx, dy: -velocity.dy), segment: segment(of: CGFloat(x)))
      publish()
      startTicking()
    }
    if ready, let item = model.item(id) {
      prepareDragFile(item)
    }
  }

  /// 绳子此刻在 x（面板内坐标）那儿的起伏和整块的位移（屏幕坐标，点，y 向上）：飞行卡片最后一段跟上它，
  /// 落到那一帧对得上
  private func liveOffset(at x: CGFloat, on screen: NSScreen) -> CGVector {
    // 绳子正挂在落点那块屏上才跟（挂在别的屏上时它的起伏和这一张无关）
    guard shown === screen, !reducesMotion() else { return .zero }
    let side = segment(of: x)
    guard model.plan.ropes.indices.contains(side) else { return CGVector(dx: 0, dy: motion.lifted) }
    let rope = model.plan.ropes[side]
    let sag = motion.ropeOffset(
      at: Double(x), segment: side, span: Double(rope.from.x)...Double(rope.to.x))
    return CGVector(dx: 0, dy: motion.lifted - sag)
  }

  /// 截图拖出去的那个文件（现合成的成品，和历史窗口同一份，见 ShotHistory.dragFile）：挂上来就先备好，
  /// 拖的那一下不用等（卡片拖的时候找历史要：ShotHistory.dragFileNow）。录制的不先备：拖的那一下才克隆。
  /// **绳子还在动时先不做、表停了再做**（stopTicking）：有标注的要在主线程上把整张原图合成一遍（5K 约 12 ms、
  /// 长截图约 50 ms，2026-12-10 量的），接住后摆着的时候做就掉帧；表停之前就拖的，model.dragFile 当场去做
  private func prepareDragFile(_ item: ShotHistory.Item) {
    guard item.filePath == nil else { return }
    guard link == nil else {
      dragFilesWhenStill.insert(item.id)
      return
    }
    Task { _ = await model.history?.dragFile(for: item) }
  }

  /// 挂上去之前把它的缩略图读进缓存（第三轮体检：卡片的图原来要等它自己读，和飞行卡片交接那一刻先露一下深色底）
  func warm(_ id: UUID) async {
    guard let history = model.history, let item = history.item(id) else { return }
    _ = await ShotThumbnails.shared.image(for: item, in: history)
  }

  /// 下一张挂在哪（屏幕坐标）：截图的飞行卡片照它落地（拍板 B1），就是这张卡在绳子上静止时的框。
  /// pixels 是原图的像素尺寸；挂不上（历史关着——「保留截图历史」关了也算，记不下就没有编号——、绳子一张都放不下）时 nil
  /// id：飞过来那张历史里的编号（截图、录屏都先定好了）：夹子不在正中，静止的高度跟着夹子那一点（没给按正中算）
  func slot(for pixels: CGSize, id: UUID? = nil, on screen: NSScreen) -> CGRect? {
    nextSlot(for: pixels, id: id, on: screen)?.rect
  }

  /// 同 slot，另带它挂在哪一边。挂着的、正在飞的都算进去（飞着的占着位置），挂不下的从最旧的那张起不算
  private func nextSlot(for pixels: CGSize, id: UUID? = nil, on screen: NSScreen) -> (
    rect: CGRect, side: Int
  )? {
    guard started, model.history?.isOn == true else { return nil }
    var items = planned
    items.append((id ?? UUID(), pixels))
    let width = screen.frame.width
    let gap = ClotheslineLayout.gap(notch: notch(screen))
    while items.count > 1, fits(items, width: width, gap: gap) < items.count {
      // 从最旧的没固定的那张起不算；全是固定的就挂不上了（当「都不要」）
      guard let oldest = items.dropLast().firstIndex(where: { !model.isKept($0.id) }) else {
        return nil
      }
      items.remove(at: oldest)
    }
    let plan = layoutPlan(items, width: width, gap: gap)
    // 新的那一张排在最后（挂上的先后）
    guard let card = plan.cards.last, let side = plan.sides.last, plan.cards.count == items.count
    else { return nil }
    return (Self.screenRect(card, in: Self.panelFrame(for: screen)), side)
  }

  /// 挂不下的先从最旧的取下来（还在历史里）；还在飞的那几张也占着位置。**固定的不取**（第 3 批）；
  /// 只剩固定的还挂不下，就不挂新来的那张（keeping，默认是最后那张）
  private func trimmed(_ ids: [UUID], keeping new: UUID? = nil, on screen: NSScreen?) -> [UUID] {
    guard let screen else { return ids }
    var ids = ids
    let newest = new ?? ids.last
    let gap = ClotheslineLayout.gap(notch: notch(screen))
    while ids.count > 1 {
      let ordered =
        model.hangable.map(\.id).filter(ids.contains)
        + ids.filter { id in !model.hangable.contains { $0.id == id } }
      let items =
        ordered.compactMap { id in model.size(of: id).map { (id: id, pixels: $0) } }
        + incoming.filter { flying in !ids.contains(flying.id) }
      guard fits(items, width: screen.frame.width, gap: gap) < items.count else { break }
      if let oldest = ids.first(where: { $0 != newest && !model.isKept($0) }) {
        ids.removeAll { $0 == oldest }
      } else {
        ids.removeAll { $0 == newest }
        break
      }
    }
    return ids
  }

  /// 排的时候算进去的：挂着的（历史里的和占位）+ 正在飞过来的（只占位置、不画），按挂上 / 起飞的先后
  private var planned: [(id: UUID, pixels: CGSize)] {
    let hanging = model.hangable
    return hanging + incoming.filter { flying in !hanging.contains { $0.id == flying.id } }
  }

  /// 照每张记下的那一边排
  private func layoutPlan(_ items: [(id: UUID, pixels: CGSize)], width: CGFloat, gap: CGFloat)
    -> ClotheslineLayout.Plan
  {
    ClotheslineLayout.plan(
      items.map(\.pixels), width: width, gap: gap, sides: items.map { sides[$0.id] },
      clips: items.map { ClotheslineLayout.clip(for: $0.id) },
      hangs: items.map { ClotheslineLayout.hang(for: $0.id) })
  }

  private func fits(_ items: [(id: UUID, pixels: CGSize)], width: CGFloat, gap: CGFloat) -> Int {
    layoutPlan(items, width: width, gap: gap).cards.count
  }

  // MARK: 出来、收起

  /// 有一张正在飞过来：绳子先掉下来等着（2026-10-26 用户手测反馈——原来空绳时卡片先停在那儿、
  /// 过一会儿绳子才滑下来，看着像「飞到一半又回来」）。等不来（截图取消了、没拷成）就按 pegHold 自己收
  /// 返回绳子等不等（单测看：历史关着时不等）
  @discardableResult func prepare(on screen: NSScreen) -> Bool {
    guard started, model.history?.isOn == true else { return false }
    awaitingCard = true
    holdUntil = .now.advanced(by: ClotheslineLayout.pegHold)
    present(on: screen)
    return true
  }

  /// 全局快捷键（C1）：出来 / 收起
  func toggle() {
    guard started, !model.isEmpty else { return }
    if shown != nil { return hide(animated: true) }
    guard let screen = screenForMouse() else { return }
    holdUntil = .now.advanced(by: ClotheslineLayout.pegHold)
    present(on: screen)
  }

  /// falls：从菜单栏后面掉下来（平常）；接住一张时绳子正收着就直接摆出来（那张已经在位置上了）
  private func present(on screen: NSScreen, falls: Bool = true) {
    cancelPending()
    guard started, !model.isEmpty || awaitingCard || !incoming.isEmpty, !isSuppressed() else {
      return
    }
    let panel = self.panel ?? makePanel()
    let frame = Self.panelFrame(for: screen)
    let moving = shown != nil && panel.isVisible
    // 先记下挂在哪块屏：replan 要起表，起表得先认准面板是露着的
    shown = screen
    replan(for: screen)
    linger = ClotheslineLayout.Linger()
    if moving {
      // 换屏跟过去（D3）：直接挪，不再掉一次
      panel.setFrame(frame, display: true)
    } else {
      panel.setFrame(frame, display: false)
      host?.layer?.removeAnimation(forKey: "tuck")
      // 收着时取下 / 换了位置的不在出来时重放：先都静在排好的位置上
      motion.settle()
      publish()
      if reducesMotion() {
        // 减弱动态效果：不掉、不晃，只淡入（拍板 D1）
        setLift(0)
        panel.alphaValue = 0
        panel.orderFrontRegardless()
        NSAnimationContext.runAnimationGroup { context in
          context.duration = Style.fadeIn
          context.timingFunction = CAMediaTimingFunction(name: .easeOut)
          panel.animator().alphaValue = 1
        }
      } else {
        // 受重力从菜单栏后面掉下来，到位那一下整根绳子一沉、卡片晃一下（ClotheslineMotion）
        panel.alphaValue = 1
        if falls { motion.startFalling(from: Double(frame.height + 12)) }
        setLift(CGFloat(motion.lifted))
        panel.orderFrontRegardless()
        startTicking()
      }
    }
    startWatching()
  }

  func hide(animated: Bool) {
    closePreview(animated: false)
    // 收起前先还键盘；停着的那张也清掉（收着时指针离开收不到，再出来停回同一张要能再接键盘）
    model.hovered = nil
    panel?.releaseKeyboard()
    cancelPending()
    holdUntil = nil
    awaitingCard = false
    stopWatching()
    stopTicking()  // 收起了一定停表（看不见的东西不许还在动）
    guard shown != nil else { return }
    shown = nil
    badgeDeadline = nil
    // 还在往下掉时收起：从此刻的高度滑回去（不先跳到底）
    let lifted = CGFloat(motion.lifted)
    // 再出来时卡片都在静止的位置上（摆到一半收起的不接着摆）
    motion.settle()
    guard let panel, panel.isVisible else { return }
    onHide()
    guard animated, !reducesMotion(), let layer = host?.layer else {
      panel.orderOut(nil)
      setLift(0)
      return
    }
    // 整块往上滑回菜单栏后面（0.2 s 缓入），滑完才藏窗口，不变半透明（拍板 D5）。AppKit 图层 y 向上
    let height = panel.frame.height + 12
    let tuck = CABasicAnimation(keyPath: "transform.translation.y")
    tuck.fromValue = lifted
    tuck.toValue = height
    tuck.duration = ClotheslineLayout.tuckDuration
    tuck.timingFunction = CAMediaTimingFunction(name: .easeIn)
    CATransaction.begin()
    CATransaction.setCompletionBlock { [weak self] in
      MainActor.assumeIsolated {
        // 滑的时候又出来了就别收
        guard let self, self.shown == nil else { return }
        panel.orderOut(nil)
        self.setLift(0)
      }
    }
    setLift(height)
    layer.add(tuck, forKey: "tuck")
    CATransaction.commit()
  }

  /// 整块内容往上提多少（点；掉下来、滑回去都动它）。只改图层的变换、不重排
  private func setLift(_ lift: CGFloat) {
    guard let layer = host?.layer else { return }
    CATransaction.begin()
    CATransaction.setDisableActions(true)
    layer.transform = CATransform3DMakeTranslation(0, lift, 0)
    CATransaction.commit()
  }

  // MARK: 排版和动作

  /// 重排：算静止时的样子（plan），每张卡沿绳子滑到自己的位置（新的直接在那儿）
  private func replan(for screen: NSScreen? = nil) {
    guard let screen = screen ?? shown else { return }
    layout(width: screen.frame.width, gap: ClotheslineLayout.gap(notch: notch(screen)))
    startTicking()
  }

  /// 按这块宽度重排、把这一帧交给视图（截图自检和单测直接调它，不用真屏幕）
  func layout(width: CGFloat, gap: CGFloat) {
    let items = planned
    model.plan = layoutPlan(items, width: width, gap: gap)
    for (index, side) in zip(model.plan.indices, model.plan.sides) {
      sides[items[index].id] = side
    }
    // 飞着的只占位置、不画
    let pegged = Set(model.pegged)
    hung = zip(model.plan.indices, model.plan.cards).compactMap { index, card in
      pegged.contains(items[index].id) ? (items[index].id, card) : nil
    }
    for (id, card) in hung {
      motion.place(id, at: Self.pin(of: id, in: card), tilt: ClotheslineLayout.tilt(for: id))
    }
    motion.keep(only: Set(hung.map(\.id)))
    // 正在看大图的那张被挤下去了（挂新的、⌘Z 挂回别的）：大图跟着收（评审 7）
    if let open = model.previewing, !pegged.contains(open) { closePreview(animated: false) }
    publish()
  }

  /// 跑到静止再出图（截图自检；真用的时候是 display link 一帧帧走）
  func settleNow() {
    motion.settle()
    publish()
  }

  /// 卡片挂在绳子的哪一段（中间断开，左右两段）
  private func segment(of x: CGFloat) -> Int {
    guard let left = model.plan.ropes.first else { return 0 }
    return x < left.to.x ? 0 : 1
  }

  /// 绳子在 x 处这一帧的高度（面板内坐标）：静止的弧线 + 弹簧的起伏（减弱动态效果时只有弧线）
  private func ropeY(at x: CGFloat, still: Bool) -> CGFloat {
    let side = segment(of: x)
    guard model.plan.ropes.indices.contains(side) else { return ClotheslineLayout.ropeTop }
    let rope = model.plan.ropes[side]
    let resting = rope.from.y + ClotheslineLayout.drop(x: x, from: rope.from.x, to: rope.to.x)
    guard !still else { return resting }
    return resting
      + CGFloat(
        motion.ropeOffset(
          at: Double(x), segment: side, span: Double(rope.from.x)...Double(rope.to.x)))
  }

  /// 把这一帧的样子交给视图：卡片挂在绳子上那一点下面、绕夹子转；减弱动态效果时就是 plan 里静止的样子
  private func publish() {
    let still = reducesMotion()
    model.ropes = model.plan.ropes.map { rope in
      (0..<Self.ropePoints).map { index in
        let t = CGFloat(index) / CGFloat(Self.ropePoints - 1)
        let x = rope.from.x + (rope.to.x - rope.from.x) * t
        return CGPoint(x: x, y: ropeY(at: x, still: still))
      }
    }
    model.hangs = hung.map { id, card in
      let tilt = ClotheslineLayout.tilt(for: id)
      // 弹簧管的是夹子那一点在绳子上的位置：卡片挂在那一点的绳子下面
      let rest = CGFloat(Self.pin(of: id, in: card))
      let pin = still ? rest : motion.x(of: id).map { CGFloat($0) } ?? rest
      let rect = CGRect(
        x: pin - CGFloat(ClotheslineLayout.clip(for: id)) * card.width - card.width / 2,
        y: ropeY(at: pin, still: still) + ClotheslineLayout.hang(for: id),
        width: card.width, height: card.height)
      return Hang(id: id, rect: rect, angle: still ? tilt : motion.angle(of: id) ?? tilt)
    }
  }

  private typealias Hang = ClotheslineModel.Hang

  /// 一张卡的夹子在面板里的 x（card 是它静止时的框）
  private static func pin(of id: UUID, in card: CGRect) -> Double {
    Double(card.midX) + ClotheslineLayout.clip(for: id) * Double(card.width)
  }

  /// 画一段绳子取多少个点（中间用二次曲线连，拐角圆滑）
  private static let ropePoints = 34

  // MARK: 表

  /// 起表（减弱动态效果时不动）。挂上、取下、换屏、拷贝之后都调一次；全停了自己停表
  private func startTicking() {
    guard !reducesMotion(), link == nil, shown != nil, let view = panel?.contentView
    else { return }
    let link = view.displayLink(target: self, selector: #selector(advance))
    // 跟着屏幕刷新走（120 Hz 的屏上也逐帧算：弹簧按真过去的时间积分）
    link.add(to: .main, forMode: .common)
    self.link = link
  }

  /// 表还在走没有（屏上实录自检看：静下来以后不该再有东西在动，Whisker §8）
  var isTicking: Bool { link != nil }
  /// 绳子正露着没有（屏上实录自检看：量到一半自己收了，后面量的就不是要量的）
  var isShown: Bool { shown != nil }

  private func stopTicking() {
    link?.invalidate()
    link = nil
    lastTick = nil
    let waiting = dragFilesWhenStill
    dragFilesWhenStill = []
    for id in waiting { model.item(id).map(prepareDragFile) }
  }

  /// 一帧：弹簧按真过去的时间走，整块的位移交给图层，这一帧交给视图；全停了就停表
  @objc private func advance(_ link: CADisplayLink) {
    let elapsed = lastTick.map { link.targetTimestamp - $0 } ?? 1.0 / 60
    lastTick = link.targetTimestamp
    motion.advance(by: elapsed)
    setLift(CGFloat(motion.lifted))
    publish()
    guard motion.isAtRest else { return }
    stopTicking()
    syncHover()
  }

  /// 卡片停下来以后按指针实际在哪张上重认一遍悬停：卡片在静止的光标下滑走 / 滑过来时追踪区不报进出——
  /// 固定的那张挪到最前之后 ✕ 和图钉还挂在它身上、指针下面补位过来的那张不出（2026-12-11 用户）
  private func syncHover() {
    guard shown != nil else { return }
    let under = cardUnderPointer()
    if model.hovered != under { model.hovered = under }
  }

  /// 面板：贴在菜单栏下沿、铺满这块屏的宽度
  static func panelFrame(for screen: NSScreen) -> CGRect {
    let top = ClotheslineLayout.top(
      screen: screen.frame, visible: screen.visibleFrame, menuBar: NSStatusBar.system.thickness)
    let height = ClotheslineLayout.panelHeight(width: screen.frame.width)
    return CGRect(
      x: screen.frame.minX, y: top - height, width: screen.frame.width, height: height)
  }

  /// 这块屏上菜单栏那一条（停上去就滑下来、停在上面不收）
  static func strip(for screen: NSScreen) -> CGRect {
    ClotheslineLayout.strip(
      screen: screen.frame, visible: screen.visibleFrame, menuBar: NSStatusBar.system.thickness)
  }

  /// 面板内坐标（原点左上）→ 屏幕坐标
  static func screenRect(_ rect: CGRect, in panel: CGRect) -> CGRect {
    CGRect(
      x: panel.minX + rect.minX, y: panel.maxY - rect.maxY, width: rect.width, height: rect.height)
  }

  // MARK: 鼠标

  /// 挂着东西、而且起着，才去听鼠标
  private func updateWatching() {
    guard started, !model.isEmpty else { return unwatchMouse() }
    watchMouse()
  }

  /// 只看位置、不吞事件；鼠标移动和按下都不要辅助功能授权（同刘海岛、程序坞预览）
  private func watchMouse() {
    guard monitors.isEmpty else { return }
    let events: NSEvent.EventTypeMask = [.mouseMoved, .leftMouseDown, .rightMouseDown]
    let local = NSEvent.addLocalMonitorForEvents(matching: events) { [weak self] event in
      let moved = event.type == .mouseMoved
      MainActor.assumeIsolated { moved ? self?.moved() : self?.pressed() }
      return event
    }
    let global = NSEvent.addGlobalMonitorForEvents(matching: events) { [weak self] event in
      let moved = event.type == .mouseMoved
      MainActor.assumeIsolated { moved ? self?.moved() : self?.pressed() }
    }
    monitors = [local, global].compactMap { $0 }
  }

  private func unwatchMouse() {
    monitors.forEach(NSEvent.removeMonitor)
    monitors = []
    cancelPending()
    clickedMenuBar = false
    if shown != nil, incoming.isEmpty, !awaitingCard { hide(animated: false) }
  }

  private func cancelPending() {
    pendingShow?.cancel()
    pendingShow = nil
    restingAt = nil
  }

  /// 收着时：指针在那一段上停住 revealDelay 就掉下来（出来之后交给定时器）。挪出 stillness 重新计时；
  /// 在菜单栏里按过鼠标，指针离开菜单栏之前不算
  private func moved() {
    let mouse = NSEvent.mouseLocation
    if clickedMenuBar, !onMenuBar(mouse) { clickedMenuBar = false }
    // 每次挪鼠标都来：先看几何（绝大多数时候不在菜单栏那一条上），最后才看 isSuppressed（要过一遍 NSApp.windows）
    guard shown == nil, !clickedMenuBar, let screen = screenForMouse(), wantsShow(on: screen),
      !isSuppressed()
    else { return cancelPending() }
    if let restingAt, ClotheslineLayout.isResting(at: mouse, since: restingAt) { return }
    pendingShow?.cancel()
    restingAt = mouse
    let delay = revealDelay()
    pendingShow = Task { [weak self] in
      try? await Task.sleep(for: delay)
      guard !Task.isCancelled, let self else { return }
      let anchor = self.restingAt
      self.pendingShow = nil
      self.restingAt = nil
      // 这段时间里可能挪到别的屏上去了：现取；菜单开着（点开之后挪回菜单栏上、用键盘打开的）不出
      guard let anchor, ClotheslineLayout.isResting(at: NSEvent.mouseLocation, since: anchor),
        !self.clickedMenuBar, let screen = self.screenForMouse(), self.wantsShow(on: screen),
        !self.menuIsOpen()
      else { return }
      self.present(on: screen)
    }
  }

  /// 按下鼠标：落在菜单栏上（去点菜单、点图标）就这一趟不出，绳子出着就收起——它会垫在刚打开的菜单后面、盖住窗口顶部
  private func pressed() {
    guard onMenuBar(NSEvent.mouseLocation) else { return }
    clickedMenuBar = true
    cancelPending()
    // 截图刚出图、卡片还在飞的时候不收（它落下来要接住）
    if shown != nil, incoming.isEmpty, !awaitingCard { hide(animated: true) }
  }

  /// 指针在不在某块屏的菜单栏那一条上（整条，不看设的是哪一段）
  private func onMenuBar(_ mouse: CGPoint) -> Bool {
    NSScreen.screens.contains { NSMouseInRect(mouse, Self.strip(for: $0), false) }
  }

  private func wantsShow(on screen: NSScreen) -> Bool {
    ClotheslineLayout.wantsShow(
      mouse: NSEvent.mouseLocation, strip: Self.strip(for: screen), notch: notch(screen),
      island: island(screen), reveal: reveal())
  }

  private func screenForMouse() -> NSScreen? { NSScreen.underMouse }

  private func startWatching() {
    guard watch == nil else { return }
    let timer = Timer(timeInterval: ClotheslineLayout.watchInterval, repeats: true) {
      [weak self] _ in
      MainActor.assumeIsolated { self?.check() }
    }
    RunLoop.main.add(timer, forMode: .common)
    watch = timer
  }

  private func stopWatching() {
    watch?.invalidate()
    watch = nil
    linger = ClotheslineLayout.Linger()
  }

  /// 出来之后每 0.1 秒：别的功能来了、挂着的没了就收；换屏跟过去；鼠标离开满 0.4 秒收起
  private func check() {
    guard let screen = shown, let panel else { return stopWatching() }
    if isSuppressed() { return hide(animated: false) }
    // 亮够了：等不来的那张就不等了（截图取消了、没拷成）
    if let deadline = holdUntil, .now >= deadline {
      holdUntil = nil
      awaitingCard = false
    }
    if model.isEmpty, !awaitingCard, incoming.isEmpty { return hide(animated: false) }
    guard let under = screenForMouse() else { return }
    if under !== screen, wantsShow(on: under) { return present(on: under) }
    // 飞过来那张的角标还没弹完：最多等到 badgeDeadline
    if let deadline = badgeDeadline, .now >= deadline || model.badges.isEmpty {
      badgeDeadline = nil
    }
    let mouse = NSEvent.mouseLocation
    // 大图开着时指针在大图上也算还在（评审 2：去点播放、拖进度条时绳子不收、大图不跟着收）
    let onPreview =
      model.previewing != nil
      && (preview.panel.map {
        $0.isVisible && NSMouseInRect(mouse, $0.frame.insetBy(dx: -4, dy: -4), false)
      } ?? false)
    let inside =
      onPreview
      || ClotheslineLayout.keepsOpen(
        mouse: mouse, panel: panel.frame, strip: Self.strip(for: screen))
    // 先拿着的键盘（取下一张、开着大图）：指针离开绳子和大图就还
    if !inside { panel.endHold() }
    // 还亮着、还有一张在路上、角标还没弹完：离开的倒计时等它们完了再算
    guard holdUntil == nil, incoming.isEmpty, badgeDeadline == nil else {
      linger = ClotheslineLayout.Linger()
      return
    }
    if linger.update(inside: inside, now: CACurrentMediaTime()) { hide(animated: true) }
  }

  // MARK: 窗口

  /// 建面板（单测在屏外直接建：PanelHostingTests）
  func makePanel() -> NSPanel {
    // styleMask 在 init 里一次写全（.nonactivatingPanel 之后再加不生效）
    let panel = HoverKeyPanel(
      contentRect: CGRect(origin: .zero, size: CGSize(width: 100, height: 100)),
      styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: true)
    panel.onKey = { [unowned self] in key($0) }
    // 收着、正在滑走（shown 已经是 nil）时不拿键盘（A3 评审 6）
    panel.allowsKeyboard = { [unowned self] in shown != nil }
    // 本 App 失活时不收（NSPanel 默认收）
    panel.hidesOnDeactivate = false
    panel.isOpaque = false
    panel.backgroundColor = .clear
    // 卡片自己带阴影（Style.shotCard），窗口不要系统阴影：整块透明的窗口会画出一圈方的影子
    panel.hasShadow = false
    panel.level = .statusBar
    // 所有桌面上都在；**不加 fullScreenAuxiliary**：别的 App 全屏占着那块屏时不出来（拍板 D3）
    panel.collectionBehavior = [.canJoinAllSpaces, .stationary, .ignoresCycle]
    panel.animationBehavior = .none
    panel.isReleasedWhenClosed = false
    panel.becomesKeyOnlyIfNeeded = true
    let host = ClotheslineHost(rootView: ClotheslineView(model: model))
    host.sizingOptions = []
    host.wantsLayer = true  // 掉下来、滑回去的位移动在它的图层上
    panel.setHostedContent(host)
    self.panel = panel
    self.host = host
    return panel
  }
}

/// 面板的宿主：第一下点击就给卡片（本 App 不激活，面板只在指针停在卡片上时当 key）
private final class ClotheslineHost: NSHostingView<ClotheslineView> {
  override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
}
