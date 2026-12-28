// 菜单栏收纳（插件，2026-12-09 立项，PLAN §10「菜单栏收纳」）的执行层：收起 / 展开、菜单栏上的小箭头、自动收回、
// 新出现的 App 归哪段，跟着 App 起停、醒来、系统菜单栏进程重启重新上。
// - 名单和「这一刻放行哪些」在 MenuBarSections（纯函数）；27 上的收起办法在 MenuBarAllowList（私有接口），15–26 上是
//   MenuBarDividers（两条分隔线，公开接口；第 2 批）；谁在菜单栏上有图标在 MenuBarItems（辅助功能，主线程外）；麦克风 / 摄像头在
//   CaptureActivity。15–26 上名单不起作用（图标归哪段看它在哪条线左边），白名单、麦克风那一套都不碰。
// - 没什么要藏时不开白名单（开着会连带藏掉正在播放、麦克风提示这些系统图标）：展开时只要没有「始终隐藏」的，白名单就整个撤掉。
// - 换一份名单先开新的、开成了再撤旧的（不闪）；正在开的回话之前不撤，回话了过时的当场撤掉（generation，评审 2）。
// - 收不起的四种情况（block）：这台系统没有这套接口、Kitty 不在「应用程序」文件夹里（系统不认它的放行，会把它自己的图标和小箭头
//   一起藏掉，D4）、另一个收纳工具在跑（两边互相顶掉，D17）、系统连着几次拒了白名单（27.4 测试版起报 VisibilityRestrictionError，
//   别家收纳工具同样全挂；原来只记日志、每 10 秒空试，小箭头还画着「收着」）。这时一律展开着，点小箭头在岛上说为什么；被拒那种
//   第一次碰上时岛上主动说一声，醒来、换屏、插件重开时再试。
// - 停（插件移除、退出）= 撤掉白名单、拿掉小箭头。崩溃时系统 1.5 s 内自己收回（27.0.1 实测）。
// - 照 Ice（2026-12-12 用户「尽量保持和 ice 的操作一样」）：小箭头画在 Kitty 自己的图标左边、同一格里（StatusItem.arrow；27 上新建的
//   状态栏项一律排在已有图标的最左，单独一项摆不到 Kitty 旁边、图标一多就被刘海挡住；Kitty 的图标藏着时退回单独一项），Kitty 图标就是界线：15–26 第一次添加时竖线
//   摆到它紧左边，27 第一次添加时它左边的 App 记成收起；按住 ⌘ 在菜单栏上按下先全部露出来，27 上拖过 Kitty 图标就换段；「始终隐藏」
//   默认关；点空白处露着再点连始终隐藏一起露，跟着「点小箭头」有刘海时开面板（照 Thaw，2026-12-18）；悬停多久能调。

import AppKit
import os

@MainActor @Observable final class MenuBarTidy {
  /// 为什么现在收不起来
  enum Block: Equatable {
    case unavailable, outsideApplications, rival
    /// 白名单连着三次回话说不行（27.4 起）；没回话凑满三次（系统菜单栏进程卡着，不能说成被拒）
    case refused, unanswered
    /// 白名单被拒过、换到系统开关以后：开关读不了 / 写不进；开关拨了、菜单栏不认（两种都收不了）
    case switchFailed, ignored
  }

  private(set) var state: MenuBarSections.State = .collapsed
  /// nil = 能收
  /// 截图自检直接摆（正常由 apply 算）
  var block: Block?
  /// 设置页列的：在菜单栏上有图标的 App（scan 读的，按名字排好）
  var apps: [MenuBarItems.App] = []
  private(set) var isScanning = false
  /// 三段名单（偏好里那份读出来的；截图自检直接摆）
  var sections: [String: MenuBarSections.Section] = [:]

  /// 岛上说一声（AppDelegate 接；单测里是 nil）
  @ObservationIgnored weak var island: Island?
  /// 小箭头右键菜单里的「设置…」（AppDelegate 接）
  @ObservationIgnored var openSettings: () -> Void = {}
  /// Kitty 图标上的小箭头（AppDelegate 接到 StatusItem）：画哪个方向 / 不画、在屏幕上哪、从它下面弹菜单
  @ObservationIgnored var setArrow: (StatusItem.Arrow?) -> Void = { _ in }
  /// 自己打开了演示模式：Kitty 图标上画个记号（AppDelegate 接 StatusItem.presenting）
  @ObservationIgnored var setPresentingMark: (Bool) -> Void = { _ in }
  @ObservationIgnored var arrowFrame: () -> NSRect? = { nil }
  @ObservationIgnored var popArrowMenu: (NSMenu) -> Void = { _ in }
  /// Kitty 图标在屏幕上的位置（藏着时 nil）、系统给它记位置用的名字（15–26 读它的位置摆竖线）
  @ObservationIgnored var kittyFrame: () -> NSRect? = { nil }
  @ObservationIgnored var kittyAutosaveName: () -> String? = { nil }

  @ObservationIgnored private let defaults: UserDefaults
  @ObservationIgnored private var assertion: NSObject?
  /// 正在开、还没回话的那几份（按 generation）：回话之前不撤（框架没说回话前撤了算不算），回话了再看——最新的换上，
  /// 过时的、没开成的当场撤掉；5 秒没回话的也撤。不然一份晚到、开成了的白名单就没人拿着、撤不掉，图标一直藏到 Kitty 退出（评审 2）
  @ObservationIgnored private var inFlight: [Int: NSObject] = [:]
  /// 最近一次要的名单（一样就不重开）
  @ObservationIgnored private var wanted = MenuBarSections.Plan.none
  /// 上一次没开成：下一次 apply 不按「名单一样就跳过」算，watch 每 10 秒重试一次（评审 3）
  @ObservationIgnored private var needsRetry = false
  /// 白名单连着没开成几次：到 refusalLimit 就算系统不让收（failure 分是哪一种），不再每 10 秒空试；开成了、醒来、系统菜单栏进程重启过、
  /// 插件重开时清零
  @ObservationIgnored private var refusals = 0
  /// 其中最近连着几次是系统回话说不行的：没回话的不算（系统菜单栏进程卡着，它被重启的那一下也会回一个错），满 refusalLimit 才算拒绝
  @ObservationIgnored private var answeredRefusals = 0
  private static let refusalLimit = 3
  /// 上一次算进 refusals / switchMisses 的时刻：一下子连着被拒几回（偏好、在跑的 App 接连变）只算一次
  @ObservationIgnored private var refusedAt = Date.distantPast
  /// 这次运行里系统连着拒过白名单（27.4 起）：系统开关出了岔子也不换回去——换回去一个都收不了
  @ObservationIgnored private var allowListRefused = false
  /// 「系统不让收」岛上主动说过了：每次醒来都会再试一轮，不能每次都说
  @ObservationIgnored private var refusalAnnounced = false
  /// 系统开关连着读不了、没写成几次；最后一次是没写进去的，光读得到不算又通了
  @ObservationIgnored private var switchMisses = 0
  @ObservationIgnored private var writeMissed = false
  /// 关掉了、菜单栏认没认还没看过的那几个；没认，打开再关过一次了（正开着的那两秒 reopening）；还是没认、白名单又被拒过
  /// （两种都收不了）
  @ObservationIgnored private var unverified: Set<String> = []
  @ObservationIgnored private var reflipped = false
  @ObservationIgnored private var reopening = false
  @ObservationIgnored private var switchIgnored = false
  /// 这次醒来 / 解锁后单独再拨过一次的；菜单栏一格都没读到、过会儿再看过几次（scheduleRecheck）
  @ObservationIgnored private var nudged: Set<String> = []
  @ObservationIgnored private var blindLooks = 0
  /// 第一次添加排好了、「收起来了」还没说：真的收下去了才说（introduceLater）
  @ObservationIgnored private var introDue = false
  @ObservationIgnored private var generation = 0
  /// 开白名单时的系统菜单栏进程：它换了（重启过），白名单跟着没了，要重新开
  @ObservationIgnored private var agentPID: pid_t?
  /// Kitty 的图标藏着时退回单独的小箭头（用户 2026-12-12 拍板；27 上新建的状态栏项排在最左，图标多时可能被挤到刘海后面）
  @ObservationIgnored private var chevron: NSStatusItem?
  /// 防重入：建 / 拿掉状态栏项、设 autosaveName 时系统同步写自己的偏好键、发 didChangeNotification，回到 prefsChanged 又进来
  /// （Kitty 自己的图标 2026-09-29 就这样递归到栈溢出，StatusItem.applyPrefs）
  @ObservationIgnored private var isApplyingChevron = false
  /// 按住 ⌘ 拖的那个 App，和按下时它在不在 Kitty 图标左边（27：松手后看它越过去没有）
  @ObservationIgnored private var dragged: (bundle: String, wasLeft: Bool)?
  @ObservationIgnored private var dragEndTask: Task<Void, Never>?
  @ObservationIgnored private var revealWait: Task<Void, Never>?
  @ObservationIgnored private var dragTask: Task<Void, Never>?
  /// 15–26：分隔线跑到自家图标右边时重摆 / 帮着挪的那一轮（repairDividers / dragDividersBack），和上一次重摆的时刻（一分钟最多一次）
  @ObservationIgnored private var repairTask: Task<Void, Never>?
  @ObservationIgnored private var repairedAt = Date.distantPast
  /// 连着几秒看到自家图标在线左边（watchTick）
  @ObservationIgnored private var behindTicks = 0
  /// 连着几秒看到两条线左右反了（watchTick）
  @ObservationIgnored private var crossedTicks = 0
  /// 这次运行里「竖线跑到了小箭头右边」说过没有（重摆一分钟一次，岛上只说一次）
  @ObservationIgnored private var repairAnnounced = false
  /// 自动重摆试过一次没成：不再自动重摆，等用户自己 ⌘ 拖过、换屏、醒来（layoutChanged / commandDragEnded 清掉）
  @ObservationIgnored private var reseatFailed = false
  @ObservationIgnored private var rehide: Task<Void, Never>?
  /// 露着的这一步是照「展开后自动收回」的几秒排的（0 = 不收）；nil：不看设置、到点就收（切换 App、条件不满足了、刚打开的 App）
  @ObservationIgnored private var rehideSetting: Int?
  /// 换过几次状态（Kitty 临时露出来的不算）：挪图标、点开图标的那一两秒里用户自己换过的，完了就不回到原来那一步
  @ObservationIgnored private var changes = 0
  @ObservationIgnored private var watch: Task<Void, Never>?
  @ObservationIgnored private var scanTask: Task<Void, Never>?
  @ObservationIgnored private var processes = MenuBarItems.Processes()
  @ObservationIgnored private var launchTasks: [pid_t: Task<Void, Never>] = [:]
  @ObservationIgnored private var layoutTask: Task<Void, Never>?
  @ObservationIgnored private var observers: [(NotificationCenter, NSObjectProtocol)] = []
  /// 在跑的 App 的列表（KVO）：只住在菜单栏里的 App（LSUIElement）系统不发「启动 / 退出」的通知，菜单栏 App 大多是这种（评审 1）
  @ObservationIgnored private var runningObservation: NSKeyValueObservation?
  /// 上一次看时麦克风 / 摄像头在不在用（开始用的那一下才展开）；不管开没开白名单每秒都看，免得拿着过时的值
  @ObservationIgnored private var captureWasOn = false
  /// 这一阵子在用着麦克风 / 摄像头时用户自己收过了：不再撑着、不再说（captureHolds）
  @ObservationIgnored private var captureDismissed = false
  /// 用系统开关收、系统设置里却没有它的开关的 App：收不掉（设置页那一格说一声）
  private(set) var unswitchable: Set<String> = []
  /// 每个用麦克风的 App（摄像头一个键）最后一次被看到在用的时刻：10 分钟内用过的再开不再全部展开（2026-12-20 用户「老是自动
  /// 出现隐藏的内容，我也没动它」：日志里三分钟展开了四次，都是同一阵子开开关关麦克风）
  @ObservationIgnored private var captureSeen: [String: Date] = [:]
  private static let captureQuiet: TimeInterval = 600
  /// 上一次看到本 App 还在录屏 / 录音的时刻：录完了 replayd 的输入还要几百毫秒才关（收尾不等停流回来），这几秒照样算自己的
  @ObservationIgnored private var recordedAt = Date.distantPast
  /// 开着输入的进程（CoreAudio 的进程对象）：InputWatch 报有进程开 / 关了输入、进程列表变了才重读（nil = 下次要重读）。
  /// 原来每秒全读一遍，几十个进程对象实测约 10 ms（2026-12-20 正式版 sample）
  @ObservationIgnored private var inputUsers: [InputDevice.User]?
  @ObservationIgnored private var inputWatch: InputWatch?
  /// 偏好里和这个插件有关的那几样上一次的样子（别的偏好变了不动）；上一次用的是不是系统开关
  @ObservationIgnored private var lastPrefs: [String] = []
  @ObservationIgnored private var lastSwitch = false
  /// 这次运行里问过「收不收」的 App（不反复问）
  @ObservationIgnored private var asked: Set<String> = []
  @ObservationIgnored private var isApplyingPrefs = false
  @ObservationIgnored private(set) var isRunning = false

  /// 15–26 用两条分隔线（MenuBarDividers），27 起用白名单（MenuBarAllowList：27 上撑宽的分隔线会被系统踢出菜单栏）
  nonisolated static var usesDividers: Bool {
    if #available(macOS 27, *) { return false }
    return true
  }

  /// 这台系统上能用：15–26 的分隔线一直能用；27 起看两种方式的私有接口还在不在
  nonisolated static var isAvailable: Bool {
    usesDividers || MenuBarAllowList.isAvailable || MenuBarSystemSwitch.isAvailable
  }

  /// 27 上用「系统开关」收（D2，设置里选的、接口还在）；别的时候用白名单
  var usesSystemSwitch: Bool {
    !Self.usesDividers && MenuBarSystemSwitch.isAvailable
      && defaults.string(forKey: Prefs.menuBarTidyEngine) == "systemSwitch"
  }

  /// 「始终隐藏」那一段开着（照 Ice 默认关）
  var alwaysHiddenOn: Bool { defaults.bool(forKey: Prefs.menuBarTidyAlwaysHidden) }

  /// 算放行、填面板用的名单：「始终隐藏」关着时名单里的始终隐藏算收起
  private var effectiveSections: [String: MenuBarSections.Section] {
    MenuBarSections.effective(sections, always: alwaysHiddenOn)
  }

  /// 15–26 的两条分隔线（27 上不建）
  @ObservationIgnored private let dividers = MenuBarDividers()
  /// 换排时盖住菜单栏的静止图（只在 15–26；installDividers 里先建好，录屏才认得它）
  @ObservationIgnored private lazy var curtain = MenuBarCurtain()
  /// 收起图标的面板（用时建、收起后放掉）
  @ObservationIgnored private lazy var panel = TransientPanel { [unowned self] in makePanel() }
  @ObservationIgnored private let panelModel = MenuBarPanelModel()
  /// #97 不再从有无弹窗猜激活方式。兼容名单只能由用户在设置里勾选。
  func activation(for bundle: String) -> MenuBarSections.Activation {
    MenuBarSections.activation(
      for: bundle, overrides: defaults.stringArray(forKey: Prefs.menuBarTidyAXApps) ?? [])
  }

  func useAccessibility(_ on: Bool, for bundle: String) {
    var overrides = Set(defaults.stringArray(forKey: Prefs.menuBarTidyAXApps) ?? [])
    if on { overrides.insert(bundle) } else { overrides.remove(bundle) }
    defaults.set(overrides.sorted(), forKey: Prefs.menuBarTidyAXApps)
  }

  /// 15–26：从面板点开时临时挪出来的图标，菜单关了挪回它原来的邻居旁边，一次只有一个。借不出来、改成露出它那一段在原处点的
  /// 也记在这里（neighbor 是 nil，不用挪回去）
  private struct Lent {
    let key: String
    /// 图标自己的 App：26 上窗口归控制中心，弹窗要按它认
    let pid: pid_t
    let window: MenuBarSections.StatusWindow
    let neighbor: MenuBarSections.StatusWindow?
    let strip: CGRect
    let side: MenuBarSections.Side
    let name: String
    /// 它本来在哪段
    let section: MenuBarSections.Section
    /// 为了点它从 to 展开成了 from：还回去以后回到 to（中间用户自己换过就不管）
    var undo: (from: MenuBarSections.State, to: Step)?
  }
  @ObservationIgnored private var lent: Lent?
  /// 借出来的图标正被用户自己 ⌘ 拖：按下那一刻它的框。拖走了就是用户摆的，不再还回原处
  @ObservationIgnored private var draggedLoan: CGRect?
  /// 从面板点开的那一个：它的弹窗开着时不收、不还
  private struct Press {
    let at = ContinuousClock.now
    let pid: pid_t
    let icon: CGRect
    let strip: CGRect
    /// 点下去之前它就有的窗口
    let before: Set<CGWindowID>
  }
  @ObservationIgnored private var lastPress: Press?
  /// 收着变露着的那一刻，菜单栏 App 已经有的窗口；之后新出来的弹窗第一次看到的时刻（iconPopupOpen）
  @ObservationIgnored private var windowsBefore: Set<CGWindowID> = []
  /// 悬停刚把图标露出来的时刻；点小箭头的时刻（都是 CACurrentMediaTime）
  @ObservationIgnored private var hoveredAt: CFTimeInterval = 0
  @ObservationIgnored private var arrowAt: CFTimeInterval = 0
  /// 15–26：最近一次有 App 退出的时刻（注销时一个个退，图标跟着挪）；用户正 ⌘ 拖着、或刚松手还没重读；Kitty 图标实际在哪
  /// （同 MenuBarDividers.spots）
  @ObservationIgnored private var exitedAt = ContinuousClock.now - .seconds(60)
  @ObservationIgnored private var dragging = false
  @ObservationIgnored private var kittySpot: Double?
  @ObservationIgnored private var popupsSeen: [CGWindowID: Date] = [:]
  /// 露到哪一步；held：条件满足撑着的
  private struct Step {
    let state: MenuBarSections.State
    let held: Bool
  }
  private var step: Step { Step(state: state, held: conditionHeld) }
  /// Kitty 自己全部露出来的（麦克风开始用、按住 ⌘ 拖）：用完回到哪一步
  @ObservationIgnored private var returnsTo: Step?
  /// 只借一个没借成、露出那一段才点开的：下次直接露出来点，不再先白等一两秒
  @ObservationIgnored private var borrowing = MenuBarSections.Borrowing()
  /// 正在开的那一个（哪一趟、开的是什么）：图标还没出来又点了同一个，接着等那一趟
  @ObservationIgnored private var opening: (id: Int, request: String)?
  /// 这一趟没点开是因为没读到它在哪（App 忙着、图标换过），不是放不下
  @ObservationIgnored private var unread = false
  @ObservationIgnored private var lentWait: Task<Void, Never>?
  /// 正在挪回去的那一趟（另起的 Task：叫它的那个被取消了也照样挪完；同时又要挪回去的等它）
  @ObservationIgnored private var returning: Task<Bool, Never>?
  @ObservationIgnored private var operation: Task<Void, Never>?
  @ObservationIgnored private var operationID = 0
  @ObservationIgnored private var movingIcon = false
  /// 从面板点开、临时放出来的 App（27：菜单关了再收回去）
  @ObservationIgnored private var revealing: Set<String> = []
  /// 放行了它也不出来（不在「应用程序」里的、收着时重开过的）：这一下先整个放开白名单
  @ObservationIgnored private var releasedForClick = false
  /// 替用户点开的系统「«」在哪条菜单栏上：用完点回去
  @ObservationIgnored private var overflowOpened: CGRect?
  /// 面板刚被收起的时刻：点小箭头时按下那一下先被当成点了外面收起面板、松开时又来开（27 上系统不把这一下交给我们），
  /// 刚收的不再开
  @ObservationIgnored private var panelClosedAt: CFTimeInterval = 0
  /// 悬停 / 滚动开的面板等指针离开（closePanelWhenLeft）
  @ObservationIgnored private var panelLeave: Task<Void, Never>?
  /// 记下来的图标菜单（第 4 批 D9）：「bundle id#第几个」→ 菜单里各条路径（Prefs.menuBarTidyMenus，这台 Mac 自己的）
  @ObservationIgnored private(set) var menus: [String: [[String]]] = [:]
  /// 只在菜单记录策略改变时作废正在读取的菜单。
  @ObservationIgnored private var menuPolicyRevision = 0
  @ObservationIgnored private var menuExclusions: Set<String>?
  /// 这次运行里每个图标上一次读到的菜单（只在内存）：和下一次比，两次都一样的项才记
  @ObservationIgnored private var menuSeen: [String: [[String]]] = [:]
  /// 搜索的行（apps、menus 没变就不重建）
  @ObservationIgnored private var searchCache:
    (
      scope: MenuBarSections.Scope, icons: [Icon], menus: [String: [[String]]],
      rows: [MenuBarSearch.Row]
    )?
  /// 悬停、点空白处、滚动、系统图标那一段（第 4 批）
  @ObservationIgnored private let reveal = MenuBarReveal()
  /// 按条件露出（第 5 批 D10）：哪个 App 带着哪几条（Prefs.menuBarTidyConditions）
  private(set) var conditions: [String: [MenuBarSections.Condition]] = [:]
  /// 配置档（第 5 批，27）：全部几套（默认那套名字是空的、总在第一个）和此刻用的那套
  private(set) var profiles: [MenuBarSections.Profile] = []
  private(set) var profile = ""
  /// 演示模式（第 5 批 D11）：手动开着的；isPresenting = 手动或者自动（Kitty 截图 / 录屏、投屏）
  private(set) var presenting = false { didSet { setPresentingMark(presenting) } }
  private(set) var isPresenting = false
  /// 演示模式时藏起来的敏感 App（Prefs.menuBarTidySensitive）
  private(set) var sensitive: Set<String> = []
  /// 此刻是不是在录屏（AppDelegate 接）
  @ObservationIgnored var isRecordingScreen: () -> Bool = { false }
  /// 此刻是不是在录屏或录音（AppDelegate 接）：这时 replayd 开着的输入是本 App 的（CaptureActivity）
  @ObservationIgnored var isRecording: () -> Bool = { false }
  @ObservationIgnored let signals = MenuBarSignals()
  /// 27：条件满足、此刻露出来的 App；刚打开、先露几秒的 App 到什么时候
  @ObservationIgnored private var conditional: Set<String> = []
  @ObservationIgnored private var briefly: [String: Date] = [:]
  /// 15–26：因为条件满足展开着（条件不满足了再收）；上一秒满足的（只在新满足时展开）
  @ObservationIgnored private var conditionHeld = false
  @ObservationIgnored private var lastMet: Set<String> = []
  /// 露着的那一段是 Kitty 自己展开的（条件满足、刚打开的 App），或用户展开过、按设置早该收了：条件不满足了马上收，中间临时露出来
  /// 过（⌘ 拖、挪图标）的用完也直接收。用户自己展开的照他设的自动收回
  @ObservationIgnored private var conditionOpened = false
  /// 全部露着，条件也还要撑着「展开」：收的时候回到那一步
  @ObservationIgnored private var heldBelow = false
  /// 「接着外接屏时不收起」：开着它、接着外接屏（上一次看到的）；此刻由它撑着露出来（自己点了收起就放手，到下次接上为止）
  @ObservationIgnored private var external = false
  @ObservationIgnored private var staysOpen = false
  /// 「点别处时」收回：露着时才挂的鼠标监听
  @ObservationIgnored private var clickMonitors: [Any] = []
  /// 每个 App 最近一分钟里哪几次打开的：反复重启的小助手不为它露、不替它挪
  @ObservationIgnored private var launches: [String: [Date]] = [:]
  /// 15–26：每个图标原来在哪段（iconKey → 段，Prefs.menuBarTidyPlaces）。只在第一次见到、用户自己换了段时记，别的扫描不改它：
  /// 重开后跑了位的照它挪回去（returnStrays）
  @ObservationIgnored private var places: [String: MenuBarSections.Section] = [:]
  /// 下一次扫描读到的都记进 places（刚启动、刚摆好线、用户刚 ⌘ 拖过、挪过）
  @ObservationIgnored private var learnsPlaces = true
  /// 跑了位、等着挪回去的图标此刻落在哪段（returnStrays）：这时用户拖了别的图标、全部重记，也不把它落在这儿当真（Thaw #997）
  @ObservationIgnored private var straying: [String: MenuBarSections.Section] = [:]
  /// 同一个进程的同一个图标替它挪过几次：总在拆了重建的，挪三次就算了
  @ObservationIgnored private var strayTries: [String: Int] = [:]
  /// 上一次看到的图标窗口；这之后新出现的（App 拆了重建的，watchTick 记，noticeStrays 用）
  @ObservationIgnored private var statusSeen: Set<CGWindowID>?
  @ObservationIgnored private var freshWindows: Set<CGWindowID> = []
  /// 开机头十分钟里起来的，头两分钟：比 Kitty 先起来、图标跑到左边的也算跑了位，不当成用户拖的（15–26）；还没露过面的也替它放开一下
  /// （27，letBuild）。ponytail: 注销再登录不算（看的是开机多久），要认它得另记登录时刻
  @ObservationIgnored private var atLogin = false
  /// 27：正整个放开着，让系统把它的图标建出来的进程（letBuild）
  @ObservationIgnored private var building: Set<pid_t> = []
  /// 为它放开过了的（MenuBarSections.buildAttempt）
  @ObservationIgnored private var buildTried: Set<String> = []
  /// 一键还原过（15–26 是全部露出来）：点别处、切换 App 时不收回，直到用户自己再点收起、展开
  @ObservationIgnored private var restored = false
  /// 刚给了 / 收回了「辅助功能」：重读一遍
  @ObservationIgnored private var trust: DistributedObserver?
  /// 27：菜单栏放不下、被系统收进「«」的 App（设置页说一声）
  private(set) var overflowed: Set<String> = []
  /// Kitty 正在截图 / 录屏框选的有几次（prepareForCapture 到 captureEnded；两次截图会叠着：出图在框选标记外面做）
  @ObservationIgnored private var capturing = 0
  /// 上一次自动挑的配置档（只在它变了时换：手动换过的不被每秒拉回去）
  @ObservationIgnored private var lastAutoProfile: String?
  @ObservationIgnored private var startedAt = Date.distantPast
  /// 系统开关方式上一次拨成的「该藏哪些」（一样就不再读写 cfprefsd）；写完过一会儿复查
  @ObservationIgnored private var switchedTo: Set<String>?
  /// 最近一次要它藏的那几个（有系统还没给开关的时 switchedTo 不记）
  @ObservationIgnored private var hiding: Set<String> = []
  /// 旧版可能改过、现在无法自动核实的开关（#101）。
  var pendingSwitchReview: [String] = []
  @ObservationIgnored private var recheck: Task<Void, Never>?
  /// D5：指针在系统图标那一段上，白名单先放开（apply 照「不藏」算）；离开、系统的面板收了再收回
  @ObservationIgnored private var suspended = false
  @ObservationIgnored private var resumeTask: Task<Void, Never>?

  init(defaults: UserDefaults = .standard) { self.defaults = defaults }

  private var ownBundle: String { Bundle.main.bundleIdentifier ?? "" }

  // MARK: - 起停

  func start() {
    guard !isRunning else { return }
    isRunning = true
    state = .collapsed
    sections = MenuBarSections.decode(defaults.string(forKey: Prefs.menuBarTidySections) ?? "")
    menus = MenuBarSections.decodeMenus(defaults.string(forKey: Prefs.menuBarTidyMenus) ?? "")
    places = (defaults.dictionary(forKey: Prefs.menuBarTidyPlaces) as? [String: String] ?? [:])
      .compactMapValues(MenuBarSections.Section.init(rawValue:))
    learnsPlaces = true
    atLogin = ProcessInfo.processInfo.systemUptime < 600
    // 从 15–26 升上来的，名单是空的：照那边记的位置写一份（MenuBarSections.list）；那边没记过（0.12 以前）的照 Kitty 图标左右
    // 再排一次（layOutFirstTime）——不然原来收起的全露出来
    if !Self.usesDividers {
      if sections.isEmpty {
        sections = MenuBarSections.list(from: places)
        if sections.isEmpty {
          defaults.removeObject(forKey: Prefs.menuBarTidyLaidOut)
        } else {
          defaults.set(MenuBarSections.encode(sections), forKey: Prefs.menuBarTidySections)
        }
      }
      // 只用这一次：留着的话，以后恢复默认了，下次启动又照它写回老样子
      if !places.isEmpty { defaults.removeObject(forKey: Prefs.menuBarTidyPlaces) }
      places = [:]
    }
    applyMenuPrivacy(force: true)
    loadRules()
    // 在监听偏好前迁移，避免触发第二轮 apply。不能验证旧账时只提示核对，不尝试改写。
    let fellBack = MenuBarSystemSwitch.fallBackIfUnavailable(defaults)
    if !MenuBarSystemSwitch.isAvailable {
      pendingSwitchReview = MenuBarSystemSwitch.ledger(defaults).sorted()
      if fellBack {
        announceFallback(pendingSwitchReview)
      } else if !pendingSwitchReview.isEmpty {
        Self.announceStillOff(pendingSwitchReview, island: island)
      }
    } else if !usesSystemSwitch {
      restoreSwitchedOff()
    }
    switchedTo = nil
    startedAt = .now
    introDue = defaults.object(forKey: Prefs.menuBarTidyIntroduced) as? Bool == false
    lastPrefs = prefsSnapshot()
    lastSwitch = usesSystemSwitch
    // 接着上次退出时的：自动换上去的那套，条件不满足了要换回默认；用户自己挑的不动
    lastAutoProfile = defaults.string(forKey: Prefs.menuBarTidyAutoProfile)
    captureWasOn = !Self.usesDividers && !usesSystemSwitch && captureInUse() != nil
    MenuBarItems.background = Set(sections.keys)
    _ = processes.update(MenuBarItems.candidates())
    runningObservation = NSWorkspace.shared.observe(\.runningApplications) {
      @Sendable [weak self] _, _ in
      Task { @MainActor in self?.applicationsChanged() }
    }
    let workspace = NSWorkspace.shared.notificationCenter
    observe(workspace, NSWorkspace.didWakeNotification) { [weak self] in
      self?.layoutChanged(force: true)
    }
    // 锁屏、熄屏回来：系统会把开关关着的图标摆回来，开关读着还是关的，要重拨（别家在 27.3、27.4 上见过）。等解了锁：
    // 锁着时读不到菜单栏，看不出谁回来了
    observe(NotificationCenter.default, ScreenWake.changed) { [weak self] in
      guard let self, usesSystemSwitch, ScreenWake.shared.isAwake else { return }
      apply(force: true)
    }
    observe(NotificationCenter.default, NSApplication.didChangeScreenParametersNotification) {
      [weak self] in
      self?.layoutChanged(force: false)
    }
    observe(workspace, NSWorkspace.didActivateApplicationNotification) { [weak self] in
      guard let self, defaults.bool(forKey: Prefs.menuBarTidyCollapseOnSwitch) else { return }
      collapseSoon()
    }
    observe(NotificationCenter.default, UserDefaults.didChangeNotification) { [weak self] in
      self?.prefsChanged()
    }
    // 「始终隐藏」照 Ice 默认关；这台从测试包升上来、名单里已经有始终隐藏的，替他打开（不然那几个点小箭头就露出来了）
    if defaults.object(forKey: Prefs.menuBarTidyAlwaysHidden) == nil,
      sections.values.contains(.alwaysHidden)
    {
      defaults.set(true, forKey: Prefs.menuBarTidyAlwaysHidden)
    }
    applyChevron()
    if Self.usesDividers {
      // 撑开的那条线（收着时是 |，展开着、开着始终隐藏时是 ‖）占着菜单栏左边一大片空白：点它只在开了「点菜单栏空白处展开」时算、
      // 同点空白处；细的那条照常点（收起 / 展开）
      dividers.clicked = { [weak self] always in
        guard let self else { return }
        guard MenuBarSections.dividerIsWide(state, always: always) else { return toggle() }
        guard defaults.bool(forKey: Prefs.menuBarTidyClickEmpty) else { return }
        emptyClicked(at: NSEvent.mouseLocation, moment: CACurrentMediaTime())
      }
      installDividers()
      if atLogin, !places.isEmpty { learnsPlaces = false }
    }
    trust = DistributedObserver(Notification.Name("com.apple.accessibility.api")) { [weak self] in
      Task { @MainActor [weak self] in
        // 授权状态晚一点才变（同 AppDelegate.applyCommandTab）
        try? await Task.sleep(for: .milliseconds(500))
        self?.scan()
      }
    }
    // 悬停、往下拉：同点小箭头，该用面板时开面板（照 Ice / Thaw，2026-12-19 用户「都按推荐」）——不抢键盘，指针离开就收
    reveal.onExpand = { [weak self] hovering in
      guard let self, isRunning, block == nil, state == .collapsed, panel.panel?.isVisible != true
      else { return }
      let location = NSEvent.mouseLocation
      guard !clickShowsPanel(at: location) else { return openPanel(at: location, makingKey: false) }
      // 悬停露出来的：指针离开菜单栏满 1 秒就收，不等「展开后自动收回」那么久（同面板；选了不自动收回的照旧一直露着）
      guard move(to: .expanded, announce: false), hovering else { return }
      hoveredAt = CACurrentMediaTime()
      if defaults.integer(forKey: Prefs.menuBarTidyRehide) != 0 {
        collapseWhenIdle(after: 0, settling: 4)
      }
    }
    reveal.onCollapse = { [weak self] in
      guard let self, isRunning else { return }
      if let open = panel.panel, open.isVisible { return open.dismiss() }
      guard state != .collapsed else { return }
      move(to: .collapsed)
    }
    reveal.onEmptyClick = { [weak self] location, moment in
      self?.emptyClicked(at: location, moment: moment)
    }
    reveal.island = { [weak self] in self?.island }
    reveal.onCommandDown = { [weak self] point in self?.commandDragBegan(at: point) }
    reveal.onCommandUp = { [weak self] in self?.commandDragEnded() }
    reveal.onSystemZone = { [weak self] inside in self?.systemZone(inside) }
    reveal.isCollapsed = { [weak self] in
      guard let self else { return false }
      return state == .collapsed && !movingIcon && lent == nil && returning == nil
        && !isRevealing && panel.panel?.isVisible != true
    }
    configureReveal()
    evaluate()
    apply()
    scan()
    // 第一次添加：Kitty 的图标刚建好时可能还没摆上菜单栏、量不到位置，过一会儿再读一遍
    if !defaults.bool(forKey: Prefs.menuBarTidyLaidOut) {
      Task { [weak self] in
        try? await Task.sleep(for: .seconds(3))
        guard let self, isRunning else { return }
        if Self.usesDividers, !defaults.bool(forKey: Prefs.menuBarTidyLaidOut) { installDividers() }
        scan()
      }
    }
    watch = Task { [weak self] in
      var tick = 0
      while !Task.isCancelled {
        // 常驻每秒一轮：给容差，让系统能和别的唤醒合在一起（Apple 的节能建议至少 10%）
        try? await Task.sleep(for: .seconds(1), tolerance: .milliseconds(200))
        guard !Task.isCancelled else { return }
        tick += 1
        self?.watchTick(tick)
      }
    }
  }

  func stop() {
    guard isRunning else { return }
    measureSpots()
    if Self.usesDividers { dividers.logSpots(kitty: kittySpot) }
    isRunning = false
    operationID += 1
    operation?.cancel()
    // 临时挪出来、还没挪回去的就留在原地（见 returnLentWhenIdle 的 ponytail）
    lentWait?.cancel()
    lentWait = nil
    lent = nil
    draggedLoan = nil
    lastPress = nil
    windowsBefore = []
    popupsSeen = [:]
    returnsTo = nil
    clearReveal()
    for (center, token) in observers { center.removeObserver(token) }
    observers = []
    runningObservation?.invalidate()
    runningObservation = nil
    watch?.cancel()
    stopInputWatch()
    repairTask?.cancel()
    repairTask = nil
    repairAnnounced = false
    reseatFailed = false
    behindTicks = 0
    crossedTicks = 0
    rehide?.cancel()
    scanTask?.cancel()
    layoutTask?.cancel()
    for task in launchTasks.values { task.cancel() }
    launchTasks = [:]
    processes = MenuBarItems.Processes()
    isScanning = false
    scannedSections = [:]
    tileSections = [:]
    placing = [:]
    iconless = []
    straying = [:]
    strayTries = [:]
    statusSeen = nil
    freshWindows = []
    atLogin = false
    building = []
    buildTried = []
    restored = false
    trust = nil
    asked = []
    menuSeen = [:]
    menuExclusions = nil
    menus = [:]
    searchCache = nil
    reveal.stop()
    panelLeave?.cancel()
    resumeTask?.cancel()
    suspended = false
    signals.stop()
    conditional = []
    briefly = [:]
    conditionHeld = false
    conditionOpened = false
    capturing = 0
    heldBelow = false
    external = false
    staysOpen = false
    watchClicks(false)
    launches = [:]
    overflowed = []
    lastMet = []
    presenting = false
    isPresenting = false
    lastAutoProfile = nil
    generation += 1  // 还在开的那几份回话时一律当过时的撤掉
    release()
    // 系统开关方式：Kitty 关掉的全部打开回来
    recheck?.cancel()
    restoreSwitchedOff()
    switchedTo = nil
    wanted = .none
    needsRetry = false
    refusals = 0
    answeredRefusals = 0
    refusedAt = .distantPast
    allowListRefused = false
    refusalAnnounced = false
    retrySwitch()
    unverified = []
    introDue = false
    captureSeen = [:]
    setArrow(nil)
    // 单独的小箭头，用户拖过的位置也留着（系统拿掉时会删）；它在线左边的不留，下次还摆最右
    if let chevron {
      let spot = Self.usesDividers ? chevron.placedFrame.flatMap(Self.spot) : nil
      NSStatusBar.system.removeStatusItem(chevron)
      if let spot, let line = dividers.spots?.hidden, spot < line {
        UserDefaults.standard.set(spot, forKey: Self.positionKey(Self.chevronName))
      }
    }
    chevron = nil
    dragTask?.cancel()
    dragEndTask?.cancel()
    dragged = nil
    dragging = false
    dividers.remove()
    // Kitty 图标也照实际的写：线换成了新位置，它还是旧的话，下次两样的先后可能反过来
    if let kittySpot, let name = kittyAutosaveName() {
      UserDefaults.standard.set(kittySpot, forKey: Self.positionKey(name))
    }
    kittySpot = nil
    panel.panel?.hide()
    apps = []
    block = nil
    state = .collapsed
  }

  /// 15–26：记下两条线和 Kitty 图标实际在哪，退出时照它写回（MenuBarSections.linePositions）。每次重读、每半分钟、退出时各量一次；
  /// 刚有 App 退出的十秒里不量——注销时它们一个个退，图标都在往右挪，用退之前量的。借着、挪着图标，线跑到了自家图标右边时不量
  private func measureSpots() {
    guard Self.usesDividers, lent == nil, returning == nil, !movingIcon, !dragging, !controlBehind,
      // 按在自家的线上拖着时 dragging 要到松手才有
      NSEvent.pressedMouseButtons == 0, exitedAt.duration(to: .now) > .seconds(10),
      // 退出的通知可能还没到
      apps.allSatisfy({ NSRunningApplication(processIdentifier: $0.pid) != nil })
    else { return }
    dividers.measure()
    guard let line = dividers.spots?.hidden, let spot = kittyFrame().flatMap(Self.spot) else {
      return
    }
    // 故意把 Kitty 图标拖进收起那段的（小箭头关着）：此刻在屏幕外，不记
    kittySpot = spot < line ? spot : nil
  }

  /// 自家的状态栏项此刻实际在系统记位置那根轴上的哪儿（同 MenuBarSections.linePositions）；不在屏上 nil
  static func spot(of frame: NSRect) -> Double? {
    NSScreen.containing(NSPoint(x: frame.midX, y: frame.midY)).map {
      Double($0.frame.maxX - frame.maxX) + 1
    }
  }

  private func observe(
    _ center: NotificationCenter, _ name: Notification.Name,
    _ handler: @escaping @MainActor () -> Void
  ) {
    let token = center.addObserver(forName: name, object: nil, queue: .main) { _ in
      MainActor.assumeIsolated { handler() }
    }
    observers.append((center, token))
  }

  /// 用当前进程表核对退出和重新打开。已经分过区的 App 重开也得更新 PID。
  private func applicationsChanged() {
    guard isRunning else { return }
    let candidates = MenuBarItems.candidates()
    let launched = processes.update(candidates)
    let current = processes.current(apps)
    let exited = Set(apps.map(\.bundleID)).subtracting(current.map(\.bundleID))
    if !exited.isEmpty {
      exitedAt = .now
      apps = current
      for bundle in exited {
        briefly[bundle] = nil
        revealing.remove(bundle)
      }
      refreshPanel()
      // 多开时原先那份退出了，接手的进程可能早就在跑。
      if candidates.contains(where: { exited.contains($0.bundleID) }) { scan() }
    }
    apply()
    // 重新打开的 App，系统过几秒会把它的开关又记成开着（CapyBar #23）：再看一遍
    // （单独排：共用复查那一个的话，会把刚拨完、2 秒后要看的那次往后推）
    if usesSystemSwitch, launched.contains(where: { effectiveSections[$0.bundleID] != .shown }) {
      Task { [weak self] in
        try? await Task.sleep(for: .seconds(5))
        guard let self, isRunning, usesSystemSwitch, !reopening else { return }
        switchedTo = nil
        apply()
      }
    }
    for app in launched {
      // 隔几秒就重启一次的小助手（一分钟里第四次起）、已经开着又多起一个进程的：不为它露，不然收起的图标一直在菜单栏上进进出出
      let recent = launches[app.bundleID, default: []].filter {
        Date.now.timeIntervalSince($0) < 60
      }
      launches[app.bundleID] = recent + [.now]
      let again =
        recent.count >= 3
        || candidates.contains { $0.bundleID == app.bundleID && $0.pid != app.pid }
      noticeLaunch(of: app, again: again)
      if !again { revealBriefly(app.bundleID, known: true) }
    }
  }

  /// 唤醒、接拔显示器会改变分隔线宽度、刘海和系统图标的位置。等系统排好再扫一次。
  private func layoutChanged(force: Bool) {
    guard isRunning else { return }
    reseatFailed = false
    dragTask?.cancel()
    dragEndTask?.cancel()
    dragged = nil
    dragging = false
    // 换了屏，图标的窗口编号可能整批换过：别当成都是刚重建的
    statusSeen = nil
    freshWindows = []
    dividers.restoreRemoved()
    applyChevron()
    reveal.invalidateLayout()
    apply(force: force)
    layoutTask?.cancel()
    layoutTask = Task { [weak self] in
      try? await Task.sleep(for: .milliseconds(400))
      guard let self, !Task.isCancelled, isRunning else { return }
      if let open = panel.panel, open.isVisible {
        panelModel.availableWidth = (open.screen?.visibleFrame.width ?? 640) - 16
      }
      scan()
      // 换了屏，系统有时过一两秒才把图标全挪完（Thaw #1389）
      try? await Task.sleep(for: .seconds(4))
      guard !Task.isCancelled, isRunning else { return }
      statusSeen = nil
      freshWindows = []
      scan()
    }
  }

  // MARK: - 收起 / 展开

  /// 点小箭头、快捷键「显示收起的图标」：收着就展开，露着就收起；all = 连「始终隐藏」的一起（⌥ 点、「全部展开」）
  func toggle(all: Bool = false) {
    guard isRunning, explainBlock() else { return }
    move(to: MenuBarSections.toggled(state, all: all))
    openPanelIfNoRoom(all: all)
  }

  func expand(all: Bool = false) {
    guard isRunning else { return }
    guard explainBlock() else { return Log.menuBarTidy.warning("展开不了（被挡着）") }
    Log.menuBarTidy.info(all ? "展开全部" : "展开")
    // 从全部露着退回这一步：条件撑着的接着撑，不然过几秒就收了，条件还满足着却不再展开
    let holds = !all && heldBelow
    guard move(to: all ? .expandedAll : .expanded) else { return }
    openPanelIfNoRoom(all: all)
    guard holds else { return }
    conditionHeld = true
    rehide?.cancel()
  }

  func collapse() {
    guard isRunning, block == nil else { return }
    Log.menuBarTidy.info("收起")
    move(to: .collapsed)
  }

  /// 换到 next；15–26 演示模式拦住了返回 false。announce：被拦时岛上说不说（用户自己点的才说；悬停、条件、刚打开这些不说）。
  /// temporary：Kitty 临时露的、用完要回去（back）：原来那一步是不是早该收了（conditionOpened）留着
  @discardableResult private func move(
    to next: MenuBarSections.State, announce: Bool = true, temporary: Bool = false
  ) -> Bool {
    // 15–26 演示模式开着：要露出的那段里有敏感 App 就不展开（这里只能整段露）
    if Self.usesDividers, isPresenting, next != .collapsed, exposesSensitive(next) {
      if announce { sayPresenting() }
      return false
    }
    // 从面板点开、临时放出来的：换了状态就不再单独放（不然收着时它一直露着）
    clearReveal()
    // 借着图标时又换了状态：听这一次的，还图标时不再收回点开时露出来的那一段
    lent?.undo = nil
    if !temporary { changes += 1 }
    heldBelow = next == .expandedAll && (conditionHeld || heldBelow)
    if !heldBelow, !temporary { conditionOpened = false }
    conditionHeld = false
    returnsTo = nil
    if next != .collapsed { noteWindows() }
    if next == .collapsed, state != .collapsed, captureHolds {
      island?.show(
        "麦克风、摄像头的提示也一起藏起来了", detail: "还有 App 在用，点小箭头再露出来", tone: .info,
        symbol: "mic.slash.fill")
      captureDismissed = true
    }
    if next == .collapsed, !temporary, !isPresenting { staysOpen = false }
    restored = false
    state = next
    apply()
    applyChevron()
    if state == .collapsed {
      rehide?.cancel()
      watchClicks(false)
    } else {
      scheduleRehide()
    }
    // 15–26：图标都挪了地方，重读一遍（面板、条件、演示模式按位置认哪段；scan 自己等它们停稳）
    if Self.usesDividers { scan() }
    return true
  }

  private func sayPresenting() {
    island?.show(
      "演示模式开着", detail: "收起的图标里有要藏的 App，先不展开", tone: .info, symbol: Self.presentSymbol)
  }

  /// Kitty 自己全部露出来（麦克风开始用、按住 ⌘ 拖）：用完回到原来那一步。原来一律收到底，「不自动收回」时又一直露着
  private func expandForNow() {
    guard state != .expandedAll else { return }
    let previous = lent?.undo?.to ?? step
    guard move(to: .expandedAll, announce: false, temporary: true) else { return }
    returnsTo = previous
    scheduleRehide()
  }

  /// 回到原来那一步；条件撑着的，条件这时还满足才接着撑。早该收了的，没有条件撑着就直接收；接着外接屏的留在「展开」
  private func back(to step: Step) {
    let holds = step.held && !lastMet.isEmpty
    let opened = conditionOpened
    var next = opened && !holds ? .collapsed : step.state
    if staysOpen, next == .collapsed { next = .expanded }
    guard move(to: next, announce: false), holds else { return }
    conditionHeld = true
    conditionOpened = opened
    rehide?.cancel()
  }

  /// 露着时按设置排上自动收回。Kitty 自己露出来的，选了「不自动收回」也要回去：用户没让它一直露着
  private func scheduleRehide() {
    let seconds = defaults.integer(forKey: Prefs.menuBarTidyRehide)
    if seconds > 0 || returnsTo != nil {
      collapseWhenIdle(after: seconds > 0 ? seconds : 10)
    } else {
      rehide?.cancel()
    }
    watchClicks(seconds == MenuBarSections.rehideOnClick)
    rehideSetting = seconds
  }

  /// 「点别处时」收回：露着时听鼠标松开（只听、不拦），松在菜单栏外面就收。点在图标的弹窗里的，等弹窗关了再收（canCollapse）
  private func watchClicks(_ on: Bool) {
    guard on == clickMonitors.isEmpty else { return }
    for monitor in clickMonitors { NSEvent.removeMonitor(monitor) }
    clickMonitors = []
    guard on else { return }
    let clicked: @MainActor () -> Void = { [weak self] in
      guard let self, isRunning, !Self.pointerInMenuBar() else { return }
      collapseSoon()
    }
    let mask: NSEvent.EventTypeMask = [.leftMouseUp, .rightMouseUp]
    clickMonitors = [
      NSEvent.addGlobalMonitorForEvents(matching: mask) { _ in MainActor.assumeIsolated(clicked) },
      // 点 Kitty 自己的窗口
      NSEvent.addLocalMonitorForEvents(matching: mask) { event in
        MainActor.assumeIsolated(clicked)
        return event
      },
    ].compactMap(\.self)
  }

  /// 「接着外接屏时不收起」：接上（或刚打开开关）就露出来、不自动收，拔掉收回；自己收起的照收，到下次接上为止。每秒看一次
  private func holdForDisplay() {
    let wants =
      defaults.bool(forKey: Prefs.menuBarTidyStaysOpen) && MenuBarSignals.hasExternalDisplay()
    if wants != external {
      external = wants
      staysOpen = wants
      if !wants { collapseSoon() }
    }
    guard staysOpen, state == .collapsed, block == nil, !movingIcon, lent == nil, returning == nil,
      panel.panel?.isVisible != true
    else { return }
    if move(to: .expanded, announce: false) { conditionOpened = true }
  }

  /// 点了菜单栏空白处（location 屏幕坐标，moment 点下去的时刻）：跟着「点小箭头」那一项，有刘海的屏上开面板（开在哪照
  /// 「面板位置」），别的在菜单栏上露出来 / 收起
  private func emptyClicked(at location: NSPoint, moment: CFTimeInterval) {
    guard isRunning, block == nil else { return }
    // 悬停刚露出来，紧接着这一下多半是本来就要点开的：别又收回去
    if state != .collapsed, moment - hoveredAt < 0.4 { return }
    // 面板点外面就收（onHide 记下时刻）：这一下先关了它、监听后到，也算「面板开着」，不再开回来
    let panelOpen = panel.panel?.isVisible == true || panelClosedAt > moment - 0.3
    switch MenuBarSections.emptyClick(
      state, always: alwaysHiddenOn, panel: clickShowsPanel(at: location), panelOpen: panelOpen)
    {
    case .none: break
    case .panel: openPanel(at: location)
    case .move(let next):
      if move(to: next, announce: false) { openPanelIfNoRoom(all: next == .expandedAll) }
    }
  }

  /// 点空白处、悬停、往下拉开的面板。makingKey false（悬停、滚动）：不抢正在打字的 App 的键盘，指针离开菜单栏和面板就收
  private func openPanel(at location: NSPoint, makingKey: Bool = true) {
    togglePanel(by: .menuBar, pointer: location, makingKey: makingKey)
    if !makingKey { closePanelWhenLeft() }
  }

  /// 悬停 / 滚动开的面板：指针在菜单栏和面板（外扩 15 点）外面满 1 秒、又没有菜单开着就收（照 Thaw 3），正往面板移过去的不算；
  /// 点进面板（它当了 key）就不管了，照常点外面收
  private func closePanelWhenLeft() {
    panelLeave?.cancel()
    panelLeave = Task { [weak self] in
      var away = 0
      var last = NSEvent.mouseLocation
      while !Task.isCancelled {
        try? await Task.sleep(for: .milliseconds(250))
        guard !Task.isCancelled, let self, let open = panel.panel, open.isVisible, !open.isKeyWindow
        else { return }
        let pointer = NSEvent.mouseLocation
        let inside =
          Self.pointerInMenuBar()
          || open.frame.insetBy(dx: -15, dy: -15).contains(pointer)
          || MenuBarSections.approaches(open.frame, from: last, to: pointer)
        last = pointer
        away = inside || MenuBarItems.menuIsOpen() ? 0 : away + 1
        if away >= 4 { return open.dismiss() }
      }
    }
  }

  /// 别的 App 正用着麦克风 / 摄像头、开着「开始用时展开」（27 白名单方式）：不自动收回，系统的隐私提示一直看得见；
  /// 自己点收起照收，岛上说一声（2026-12-19 用户「都按推荐」）。captureWasOn 由 watchTick 每秒更新。
  /// 说过、收过一次就不再撑（captureDismissed，到没有 App 在用为止）：听写、降噪这类整天占着麦克风的，不然再也不自动收回、
  /// 每收一次说一遍（Hidden Bar #477、#523）
  private var captureHolds: Bool {
    captureWasOn && !captureDismissed && !Self.usesDividers && !usesSystemSwitch
      && defaults.bool(forKey: Prefs.menuBarTidyCaptureExpands)
  }

  /// 收不起来时在岛上说为什么、手上的白名单撤掉；能收 true
  @discardableResult private func explainBlock() -> Bool {
    if currentBlock() != block { apply() }
    guard let block else { return true }
    switch block {
    case .unavailable:
      island?.show("这台 Mac 上收不了菜单栏图标", tone: .warning, symbol: Self.symbol)
    case .outsideApplications:
      island?.show(
        "把 Kitty Tools 挪进「应用程序」文件夹才能收起",
        detail: "放在别处时，系统也会把 Kitty Tools 自己的图标藏起来",
        tone: .warning, symbol: Self.symbol)
    case .rival:
      island?.show(
        "另一个收纳菜单栏图标的 App 正在运行", detail: "两个一起用会互相顶掉，先不收起", tone: .warning,
        symbol: Self.symbol)
    case .refused where MenuBarSystemSwitch.isAvailable:
      announceFailure(block, "系统不让收起菜单栏图标", detail: "图标先都露着，可以改用系统开关")
    case .refused:
      announceFailure(block, "系统不让收起菜单栏图标", detail: "图标先都露着，醒来或重开插件时再试")
    case .unanswered:
      announceFailure(block, "系统的菜单栏没有回应", detail: "图标先都露着，每分钟会再试一次")
    case .switchFailed:
      announceFailure(block, "读不了或改不了系统开关", detail: "图标先都露着，可以再试一次")
    case .ignored:
      announceFailure(block, "这台 Mac 上收不了菜单栏图标", detail: "图标先都露着，醒来或重开插件时再试")
    }
    return false
  }

  /// 收不成时岛上那一句，带设置页上同一个按钮（换到系统开关；要用户在打开面板里选文件，不替用户弹）
  private func announceFailure(
    _ block: Block, _ title: LocalizedStringResource, detail: LocalizedStringResource
  ) {
    var actions: [Island.Action] = []
    if let button = MenuBarTidyTab.blockButton(block) {
      actions = [Island.Action(button, opens: true) { [weak self] in self?.useSystemSwitch() }]
    }
    // 读不了系统开关了：Kitty 关掉的还藏着，不能说「都露着」，说是哪几个、去哪开
    let off = MenuBarSystemSwitch.isAvailable ? MenuBarSystemSwitch.stillOff(defaults) : []
    if !off.isEmpty {
      Self.announceStillOff(off.sorted(), island: island, actions: actions)
    } else {
      island?.show(title, detail: detail, tone: .warning, symbol: Self.symbol, actions: actions)
    }
  }

  /// 切换 App、点了别处、拔掉外接屏：收到底。条件撑着的那一步还得留着，等条件不满足了再收
  private func collapseSoon() {
    guard state != .collapsed, !restored else { return }
    conditionOpened = true
    guard !conditionHeld else { return }
    if returnsTo?.held != true { returnsTo = nil }
    collapseWhenIdle(after: 0)
  }

  /// 过一会儿收起；指针还在菜单栏上、有菜单开着（多半是刚露出来的那个图标的菜单、弹窗）时再等一秒。
  /// 自动收回和「切换 App 时收回」都走这里：点开一个图标的弹窗常会把它的 App 切到前台，不能当场收（评审 4）
  /// settling：连着这么多次（隔 0.25 秒）都收得了才收，0 = 当场收（悬停露出来的：指针在菜单栏边上晃一下不算离开）
  private func collapseWhenIdle(after seconds: Int, settling: Int = 0) {
    rehide?.cancel()
    rehideSetting = nil
    rehide = Task { [weak self] in
      if seconds > 0 { try? await Task.sleep(for: .seconds(seconds)) }
      var quiet = 0
      // 到了时间还在用菜单栏的：用完（菜单关了、指针离开）再留三秒。原来一离开就整排收走，想接着点旁边那个已经没了
      // （别家的反馈，Ice #39）
      var used = false
      while !Task.isCancelled {
        guard let self, state != .collapsed else { return }
        let calm = canCollapse
        quiet = calm ? quiet + 1 : 0
        used = used || !calm
        if quiet > (used && seconds > 0 ? 3 : settling) {
          if heldBelow || (staysOpen && state == .expandedAll) {
            return back(to: Step(state: .expanded, held: true))
          }
          if let returnsTo { return back(to: returnsTo) }
          // 接着外接屏：留在「展开」
          if !staysOpen { collapse() }
          return
        }
        try? await Task.sleep(for: settling > 0 ? .milliseconds(250) : .seconds(1))
      }
    }
  }

  /// 这时收不打断什么：没人在用菜单栏，自家没在借 / 还 / 挪图标（合成的 ⌘ 拖到一半，两条线一撑开就拖丢了）
  private var canCollapse: Bool {
    block == nil && !captureHolds && lent == nil && returning == nil && !movingIcon && !isBarInUse
  }

  /// 指针在菜单栏上、按着鼠标、有菜单或图标的弹窗开着：这时把图标收走，弹窗跟着关、点也点偏了
  private var isBarInUse: Bool {
    Self.pointerInMenuBar() || NSEvent.pressedMouseButtons != 0 || popupOpen() || iconPopupOpen()
  }

  /// 记下图标露出来之前就开着的窗口（iconPopupOpen：那些不是点图标开出来的）。已经露着一部分的，照露出来之前记的
  private func noteWindows() {
    guard state == .collapsed, !suspended, !isRevealing, building.isEmpty, briefly.isEmpty else {
      return
    }
    windowsBefore = Set(MenuBarItems.windows(of: iconOwners).keys)
  }

  /// 27 从面板临时放行一个 App，收回时保留用户原有的展开状态和自动收起倒计时。
  private func endRevealWhenIdle() {
    revealWait?.cancel()
    revealWait = Task { [weak self] in
      while true {
        try? await Task.sleep(for: .seconds(1))
        guard !Task.isCancelled, let self, isRunning, isRevealing else { return }
        if !Self.pointerInMenuBar(), !popupOpen() {
          clearReveal()
          return apply()
        }
      }
    }
  }

  private var isRevealing: Bool { !revealing.isEmpty || releasedForClick || overflowOpened != nil }

  /// 从面板点开时临时放出来的都不算了（白名单由调用方 apply）；替用户点开的「«」点回去
  private func clearReveal() {
    revealWait?.cancel()
    revealing = []
    releasedForClick = false
    guard let strip = overflowOpened else { return }
    overflowOpened = nil
    Task { await MenuBarItems.pressOverflow(agent: Self.agentPID(), on: strip, opening: false) }
  }

  /// 指针在哪块屏的菜单栏那一条上（刘海屏的菜单栏比别的高）。顶上那一排像素 y == maxY，frame.contains 不算它（评审 6）
  private static func pointerInMenuBar() -> Bool {
    let point = NSEvent.mouseLocation
    guard let screen = NSScreen.screens.first(where: { NSMouseInRect(point, $0.frame, false) })
    else {
      return false
    }
    // 自动隐藏、全屏时量不出来，按 30 算（原来按状态栏的 22 算，比真的菜单栏矮，指针在下半条上不算在）
    let height = max(
      30, screen.safeAreaInsets.top, screen.frame.maxY - screen.visibleFrame.maxY)
    return point.y >= screen.frame.maxY - height - 2
  }

  // MARK: - 白名单

  /// 按现在的名单、状态算该放行哪些，变了就换一份。force：名单没变也重开（醒来、系统菜单栏进程重启过）
  func apply(force: Bool = false) {
    guard isRunning else { return }
    // 醒来、系统菜单栏进程重启过：被拒过的再试一轮
    if force {
      if refusals >= Self.refusalLimit { refusals = 0 }
      retrySwitch()
      // 系统开关关着的也全部重新看一遍：开关还是关的，图标不一定没回来。先记下，这一轮读不到开关时重试还在
      unverified.formUnion(MenuBarSystemSwitch.ledger(defaults))
    }
    let blocked = currentBlock()
    if blocked != block {
      block = blocked
      applyChevron()
    }
    // 15–26：只管两条线多宽；收不起来时（别的收纳工具在跑）两条都露着
    if Self.usesDividers { return applyDividers() }
    let running = MenuBarItems.runningBundles()
    if usesSystemSwitch {
      // 拨系统设置的开关：不开白名单（没有它的副作用，D5 的放开也用不着）
      if assertion != nil || !inFlight.isEmpty || wanted != .none {
        generation += 1
        wanted = .none
        release()
      }
      suspended = false
      // 打开再关的那两秒里不关：关早了系统又漏看（到点 scheduleRecheck 再关）
      if reopening { return }
      let plan =
        block == nil
        ? MenuBarSections.plan(
          running: running, sections: effectiveSections, state: state, own: ownBundle,
          revealing: revealing.union(
            MenuBarSections.automatic(conditional.union(briefly.keys), in: effectiveSections)),
          hiding: concealed(apps.map(\.bundleID)))
        : .none
      // Kitty 自己的两个版本（正式版、Dev 版）都不碰
      let hide: Set<String> =
        plan.holds
        ? Set(running).subtracting(plan.allowed).filter { !$0.hasPrefix("com.yy.kitty-tools") }
        : []
      return switchSystem(hide, force: force)
    }
    // 单独收的系统图标（Wi‑Fi、电池……）也当一个在跑的 App 算：收着时白名单不放行它的编号
    let present =
      running + listed.map(\.bundleID).filter { MenuBarSections.systemNumber(bundle: $0) != nil }
    // D5 放开着时只藏演示模式要藏的那几个（不然指针一挪到时钟上，录屏里就有它们，评审）
    let presentingOnly =
      isPresenting
      ? MenuBarSections.plan(
        running: present, sections: [:], state: .expandedAll, own: ownBundle,
        hiding: concealed(present))
      : .none
    var plan =
      block != nil
      ? .none
      : suspended || releasedForClick || !building.isEmpty
        ? presentingOnly
        : MenuBarSections.plan(
          running: present, sections: effectiveSections, state: state, own: ownBundle,
          revealing: revealing.union(
            MenuBarSections.automatic(conditional.union(briefly.keys), in: effectiveSections)),
          hiding: concealed(present),
          // 演示模式开着时不先放行：要藏的那几个一打开就会露一下
          ahead: isPresenting ? [] : Set(effectiveSections.filter { $0.value == .shown }.keys))
    // 要藏东西了、指针却已经停在系统图标那一段上（停在时钟上时用滚动 / 快捷键收起、插件刚开）：先放开，离开了再收（D5）
    if !suspended, !isRevealing, plan.holds, reveal.inSystemZone,
      defaults.bool(forKey: Prefs.menuBarTidySystemRelease)
    {
      noteWindows()
      suspended = true
      plan = presentingOnly
    }
    guard force || needsRetry || plan != wanted else { return }
    // 该收着的退了也当在跑：还放行着它的话，它再打开会先闪一下
    let concealable = effectiveSections.filter {
      $0.value == .alwaysHidden || $0.value == .hidden && state == .collapsed
    }.keys
    if !force, !needsRetry, !isPresenting,
      MenuBarSections.covers(wanted, plan, running: present + concealable)
    {
      return
    }
    wanted = plan
    needsRetry = false
    generation += 1
    guard plan.holds else { return release() }
    let current = generation
    guard
      let next = MenuBarAllowList.activate(
        allowing: plan.allowed.filter { MenuBarSections.systemNumber(bundle: $0) == nil },
        systemItems: MenuBarSections.allowedSystemItems(running: present, allowed: plan.allowed),
        done: { [weak self] failure in self?.activated(failure, generation: current) })
    else {
      return refused(nil)
    }
    inFlight[current] = next
    // 一直不回话的（同类工具遇到过）：撤掉，当没开成
    Task { [weak self] in
      try? await Task.sleep(for: .seconds(5))
      guard let self, let dud = inFlight.removeValue(forKey: current) else { return }
      MenuBarAllowList.invalidate(dud)
      if current == generation, isRunning { refused("no answer in 5 s", answered: false) }
    }
  }

  /// failure：nil = 开成了，否则是系统报的错（Log.reason）
  private func activated(_ failure: String?, generation current: Int) {
    guard let next = inFlight.removeValue(forKey: current) else { return }
    // 过时的（后来又要了别的、或者已经停了）：开成了也撤掉
    guard current == generation, isRunning else { return MenuBarAllowList.invalidate(next) }
    guard failure == nil else {
      MenuBarAllowList.invalidate(next)
      return refused(failure)
    }
    refusals = 0
    answeredRefusals = 0
    allowListRefused = false
    refusalAnnounced = false
    if let assertion { MenuBarAllowList.invalidate(assertion) }
    assertion = next
    agentPID = Self.agentPID()
    introduce()
  }

  /// 系统开关方式：按「此刻该藏哪些」拨系统设置的开关（MenuBarSystemSwitch.plan：只关开着的、只开账上的）。先记账（当场落盘）
  /// 再写；打开的那几个**先不从账上去掉**，过 2 秒复查读回来确认开着了才去（写完被系统菜单栏进程整段盖回去的，复查时再打开）。
  private func switchSystem(_ hide: Set<String>, force: Bool) {
    hiding = hide
    guard force || needsRetry || hide != switchedTo else { return }
    needsRetry = false
    let ledger = MenuBarSystemSwitch.ledger(defaults)
    guard let data = MenuBarSystemSwitch.read(), let allowed = MenuBarSystemSwitch.allowed(in: data)
    else { return switchMissed("read") }
    // 还没读到谁有图标（刚启动）：不去动外层 App 的，读到了再算（adopt）
    let targets =
      apps.isEmpty
      ? hide
      : MenuBarSystemSwitch.switches(
        for: hide, shown: Set(apps.map(\.bundleID)).subtracting(hide), in: data)
    let plan = MenuBarSystemSwitch.plan(
      hide: targets, switchedOff: ledger, allowed: allowed, open: MenuBarSystemSwitch.open(in: data)
    )
    let before = ledger.union(plan.switchedOff)
    if !plan.changes.isEmpty {
      guard let next = MenuBarSystemSwitch.setting(plan.changes, in: data) else {
        return switchMissed("decode")
      }
      let result = MenuBarSystemSwitch.write(next, over: data, expecting: plan.changes) {
        if before != ledger { MenuBarSystemSwitch.saveLedger(before, defaults) }
      }
      switch result {
      case .written: break
      case .stale:
        // 读和写之间系统刚改过：马上重读重算
        switchedTo = nil
        scheduleRecheck(after: .milliseconds(300))
        return
      case .failed: return switchMissed("write")
      }
    } else if plan.switchedOff != before {
      // 这一轮没有要拨的：账上已经确认开着的去掉
      MenuBarSystemSwitch.saveLedger(plan.switchedOff, defaults)
    }
    // 过 2 秒看一眼刚关的下去没有
    unverified.formUnion(plan.changes.filter { !$0.value }.map(\.key))
    if !plan.changes.isEmpty || !unverified.isEmpty { scheduleRecheck(after: .seconds(2)) }
    // 只记第一次的：它重启过由 watchTick 认（和这里记的不一样），这里跟着换掉就认不出来了
    if agentPID == nil { agentPID = Self.agentPID() }
    // 前几次没成、说过「系统不让收」的：又通了，下一轮照常收。写不进去的要真的又写成了一次才算：光读得到就算的话，会一轮轮地
    // 「收不了 → 又能收了」没完
    if switchMisses > 0, !writeMissed || (block == nil && !plan.changes.isEmpty) {
      switchMisses = 0
      needsRetry = true
    }
    // 该藏的里有系统还没记过的 App：先不记「拨好了」；刚打开的（一分钟内，系统过几秒才记它）10 秒后再看
    let unknown = targets.filter { allowed[$0] == nil }
    switchedTo = unknown.isEmpty ? hide : nil
    let young = unknown.filter {
      NSRunningApplication.runningApplications(withBundleIdentifier: $0)
        .contains { $0.launchDate.map { Date.now.timeIntervalSince($0) < 60 } == true }
    }
    if !young.isEmpty { needsRetry = true }
    // 开了一阵子系统还没给它开关的（Zoom、Espanso 这类，Thaw #1947）：收不掉，设置页那一格说一声
    let stuck = unswitchable.subtracting(allowed.keys).union(unknown.subtracting(young))
    if stuck != unswitchable { unswitchable = stuck }
  }

  /// 系统开关读不了、没写成：正好和系统菜单栏进程撞上时会有一次，过 10 秒再试；连着三次才算用不了，换回白名单——白名单被系统
  /// 拒过的（27.4）换回去也收不了，照「系统不让收」说
  /// what（只进日志）：read 读不了、decode 解不开、write 没写成
  private func switchMissed(_ what: String) {
    needsRetry = true
    guard Date.now.timeIntervalSince(refusedAt) > 5 else { return }
    refusedAt = .now
    switchMisses += 1
    writeMissed = what == "write"
    Log.menuBarTidy.error("menubar-tidy: 系统开关用不成 \(what)（连着第 \(switchMisses) 次）")
    guard switchMisses >= Self.refusalLimit else { return }
    if allowListRefused { announceRefusal() } else { fallBackToAllowList() }
  }

  /// 系统开关从头试起：醒来、名单和设置改过
  private func retrySwitch() {
    switchMisses = 0
    writeMissed = false
    reflipped = false
    reopening = false
    switchIgnored = false
    nudged = []
    blindLooks = 0
  }

  /// 刚关掉过的（unverified）：到点用辅助功能看菜单栏上还画不画着它们（#101：回读一致、菜单栏却没变）——关掉的一个都没下去，就是系统
  /// 没认：打开再关一次（刚登录那阵子系统会漏看，同类工具的记录），还不行就换回白名单、岛上说（刚登录的两分钟里先不换，过 30 秒再试）。
  /// 只要有一个下去了就是认的：赖着不走的那几个（解锁后系统自己又摆回来的，27.3 的「系统与 App 保护覆盖」；它只认一次「开 → 关」）
  /// 单独给它们打开再关一次，还不下去的随它去，不能为了一个图标把整排都放出来。菜单栏一格都没读到（系统菜单栏进程正忙）过 15 秒再看，
  /// 最多三次；没辅助功能授权时读不到，不动
  private func scheduleRecheck(after delay: Duration) {
    recheck?.cancel()
    recheck = Task { [weak self] in
      try? await Task.sleep(for: delay)
      guard let self, !Task.isCancelled, isRunning, usesSystemSwitch else { return }
      reopening = false
      // 系统菜单栏进程忙时慢一点：还画着的、看不出来的再等 2 秒看一次，两次都在才算没认
      var ignored: Bool? = unverified.isEmpty ? false : nil
      var stuck: Set<pid_t> = []
      var blind = false
      for attempt in 0..<2 where ignored != false || !stuck.isEmpty {
        if attempt > 0 { try? await Task.sleep(for: .seconds(2)) }
        let drawn = Set(await MenuBarItems.drawnItems(agent: Self.agentPID()).map(\.pid))
        guard !Task.isCancelled, isRunning, usesSystemSwitch else { return }
        // 只看 Kitty 关的：用户自己早就关掉的不在菜单栏上，说明不了这次认没认
        let off = MenuBarSystemSwitch.read().map {
          MenuBarSystemSwitch.closed(
            apps.map { ($0.bundleID, $0.pid) }, ledger: MenuBarSystemSwitch.ledger(defaults), in: $0
          )
        }
        ignored = MenuBarSystemSwitch.isIgnored(off ?? [], fresh: unverified, drawn: drawn)
        stuck = ignored == false ? drawn.intersection((off ?? []).map(\.pid)) : []
        blind = drawn.isEmpty
      }
      if !blind { blindLooks = 0 }
      if ignored == nil, blind, blindLooks < 3, Permissions.isAccessibilityTrusted {
        blindLooks += 1
        return scheduleRecheck(after: .seconds(15))
      }
      let checked = unverified
      unverified = []
      if ignored == true {
        Log.menuBarTidy.error("menubar-tidy: 系统开关拨了、菜单栏没变（第 \(reflipped ? 2 : 1) 次）")
        guard reflipped else {
          switchSystem([], force: true)
          // 没写进去的不算开过：过会儿再看、再来
          reflipped = switchedTo?.isEmpty == true
          reopening = reflipped
          if reflipped { scheduleRecheck(after: .seconds(2)) } else { unverified = checked }
          return
        }
        // 刚登录那两分钟系统可能一直不认（别家的用户等过约 2 分钟）：不急着换方式
        if atLogin {
          reflipped = false
          unverified = checked
          return scheduleRecheck(after: .seconds(30))
        }
        guard allowListRefused else { return fallBackToAllowList() }
        // 白名单也被拒过（27.4）：两种都收不了，图标放出来，照「系统不让收」说
        switchIgnored = true
        return announceRefusal()
      }
      if ignored == false, !checked.isEmpty {
        // 真的收下去了：以后再收不了是新的一回，还要说
        reflipped = false
        refusalAnnounced = false
        introduce()
      }
      let again = Set(apps.filter { stuck.contains($0.pid) }.map(\.bundleID)).subtracting(nudged)
      if !again.isEmpty {
        Log.menuBarTidy.info("开关关着、图标还在：单独再拨一次 \(again.sorted().joined(separator: "、"))")
        nudged.formUnion(again)
        switchSystem(hiding.subtracting(again), force: true)
        reopening = true
        return scheduleRecheck(after: .seconds(2))
      }
      switchedTo = nil
      apply()
    }
  }

  /// 按账打开回来；还有打不开的，岛上说是哪几个、去哪开
  private func restoreSwitchedOff() {
    guard MenuBarSystemSwitch.isAvailable else { return }
    if let left = MenuBarSystemSwitch.restore(defaults) {
      Self.announceStillOff(left, island: island)
    }
  }

  /// 回读不了时不能断言 App 现在是关着的。保留账本，指到系统设置让用户核对。
  static func announceStillOff(
    _ bundles: [String], island: Island?, fellBack: Bool = false, actions: [Island.Action] = []
  ) {
    let title: LocalizedStringResource =
      fellBack ? "系统开关未生效，已换回白名单" : "请核对菜单栏图标的开关"
    island?.show(
      title, detail: "请在「系统设置 › 菜单栏」里核对：\(MenuBarSystemSwitch.names(bundles))",
      tone: .warning, symbol: symbol,
      actions: actions + [
        Island.Action("打开系统设置", opens: true) { MenuBarTidyTab.openSystemSettings() }
      ])
  }

  func confirmSwitchReview() {
    guard !MenuBarSystemSwitch.isAvailable, !pendingSwitchReview.isEmpty else { return }
    MenuBarSystemSwitch.saveLedger([], defaults)
    pendingSwitchReview = []
  }

  private func announceFallback(_ pending: [String]) {
    if pending.isEmpty {
      island?.show(
        "系统开关未生效，已换回白名单", detail: "无法确认系统是否应用了菜单栏图标的更改",
        tone: .warning, symbol: Self.symbol)
    } else {
      Self.announceStillOff(pending, island: island, fellBack: true)
    }
  }

  private func fallBackToAllowList() {
    Log.menuBarTidy.error("menubar-tidy: 系统开关用不了，换回白名单")
    recheck?.cancel()
    switchedTo = nil
    defaults.removeObject(forKey: Prefs.menuBarTidyEngine)
    // 可能正在处理选择「系统开关」本身的偏好通知。等防重入解除，再按新方式挂监听、应用名单。
    Task { [weak self] in
      guard let self, isRunning, !usesSystemSwitch else { return }
      prefsChanged()
      announceFallback(MenuBarSystemSwitch.ledger(defaults).sorted())
    }
  }

  /// 选对文件也不代表系统允许访问。确认能同步、能解出开关才切换。
  func useSystemSwitch() {
    MenuBarSystemSwitch.requestAccess { [weak self] in self?.switchAnswered($0) }
  }

  private func switchAnswered(_ access: MenuBarSystemSwitch.Access) {
    Log.menuBarTidy.info("menubar-tidy: 要改用系统开关：\(access)")
    switch access {
    case .granted:
      defaults.set("systemSwitch", forKey: Prefs.menuBarTidyEngine)
      // 本来就用着、中间读不到了的：重新选过文件，马上再试
      apply(force: true)
    case .cancelled:
      island?.show(
        "没换成系统开关", detail: "要在打开面板里选中「group.com.apple.controlcenter.plist」", tone: .warning,
        symbol: Self.symbol)
    case .denied:
      // 选对了文件系统还是不让读（27.4 上同类工具遇到过，给了完全磁盘访问、重开才行）：再选一次也没用
      island?.show(
        "系统没让读菜单栏的开关",
        detail: "系统设置 › \(Permissions.privacyPane) › 完全磁盘访问权限，点 +，选中 Kitty Tools",
        tone: .warning, symbol: Self.symbol,
        actions: [
          Island.Action("去授权", opens: true) { Permissions.Kind.fullDiskAccess.openSettings() }
        ])
    case .unsupported:
      island?.show(
        "没换成系统开关", detail: "Kitty Tools 还认不出这一版 macOS 的菜单栏开关", tone: .warning,
        symbol: Self.symbol)
    }
  }

  /// 白名单没开成：前两次过 10 秒再试（系统菜单栏进程刚重启这类一时的），连着第三次就当系统不让收——撤掉、展开着、岛上说。
  /// 中间有没回话的（answered false，多半是系统菜单栏进程卡着）不换方式，每分钟再试（watchTick），直到连着三次都回话说不行
  private func refused(_ failure: String?, answered: Bool = true) {
    guard Date.now.timeIntervalSince(refusedAt) > 5 else {
      needsRetry = true
      return
    }
    refusedAt = .now
    refusals += 1
    answeredRefusals = answered ? answeredRefusals + 1 : 0
    if let failure {
      Log.menuBarTidy.error("menubar-tidy: 白名单没开成：\(failure)（连着第 \(refusals) 次）")
    } else {
      Log.menuBarTidy.error("menubar-tidy: 开不了白名单（连着第 \(refusals) 次）")
    }
    guard refusals >= Self.refusalLimit else {
      needsRetry = true
      return
    }
    needsRetry = false
    guard answeredRefusals >= Self.refusalLimit else { return announceRefusal() }
    allowListRefused = true
    // 白名单被拒、系统开关能用又读得到（不用用户选文件）：自动换过去（2026-12-21 用户「改吧」）。可能正在 prefsChanged 里
    // （防重入挡着偏好通知），等这一轮走完再按新方式挂监听、应用名单，同 fallBackToAllowList。换过去就不再换回来（allowListRefused）
    if MenuBarSystemSwitch.isAvailable,
      MenuBarSystemSwitch.read().flatMap(MenuBarSystemSwitch.allowed(in:)) != nil
    {
      Log.menuBarTidy.warning("menubar-tidy: 白名单被拒，改用系统开关")
      refusals = 0
      defaults.set("systemSwitch", forKey: Prefs.menuBarTidyEngine)
      island?.show(
        "系统不让用白名单，改用系统开关收起", detail: "Kitty 只拨自己关掉的，退出时打开回来", tone: .info,
        symbol: Self.symbol)
      Task { [weak self] in
        guard let self, isRunning, usesSystemSwitch else { return }
        prefsChanged()
      }
      return
    }
    announceRefusal()
  }

  /// 系统不让收：图标都放出来，岛上主动说一次；用户自己去点收起的照样每次说（explainBlock）
  private func announceRefusal() {
    if refusalAnnounced {
      if currentBlock() != block { apply() }
    } else {
      refusalAnnounced = true
      explainBlock()
    }
  }

  /// 撤掉手上的白名单（全部图标回来）；还在开的那几份回话时按过时的撤（调用前 generation 已经变过）
  private func release() {
    if let assertion { MenuBarAllowList.invalidate(assertion) }
    assertion = nil
    agentPID = nil
  }

  private func currentBlock() -> Block? {
    if !Self.usesDividers, !usesSystemSwitch, !MenuBarAllowList.isAvailable { return .unavailable }
    if !Self.usesDividers,
      let failure = Self.failure(
        usesSwitch: usesSystemSwitch, refusals: refusals, answered: answeredRefusals,
        allowListRefused: allowListRefused, misses: switchMisses, ignored: switchIgnored)
    {
      return failure
    }
    // 不在「应用程序」里只碍着 27 的白名单（系统不认放行）；15–26 的分隔线不管 App 在哪
    if !Self.usesDividers, !usesSystemSwitch,
      !MenuBarSections.isInApplications(Bundle.main.bundlePath)
    {
      return .outsideApplications
    }
    let running = NSWorkspace.shared.runningApplications.compactMap(\.bundleIdentifier)
    if running.contains(where: MenuBarSections.isRival) { return .rival }
    return nil
  }

  /// 连着没收成时算哪一种（纯函数）；还没凑满三次、系统开关不行但白名单还能换回去的 nil
  static func failure(
    usesSwitch: Bool, refusals: Int, answered: Int, allowListRefused: Bool, misses: Int,
    ignored: Bool
  ) -> Block? {
    guard usesSwitch else {
      guard refusals >= refusalLimit else { return nil }
      return answered >= refusalLimit ? .refused : .unanswered
    }
    guard allowListRefused else { return nil }
    if ignored { return .ignored }
    return misses >= refusalLimit ? .switchFailed : nil
  }

  private static func agentPID() -> pid_t? {
    NSRunningApplication.runningApplications(withBundleIdentifier: "com.apple.MenuBarAgent").first?
      .processIdentifier
  }

  /// 每秒一次：麦克风 / 摄像头开始用了、白名单正开着就全部展开一次；开着白名单时每 30 秒看系统菜单栏进程换没换；
  /// 上次没开成的每 10 秒重试一次
  private func watchTick(_ tick: Int) {
    evaluate()
    // 15–26：自家图标被挤到了线左边（系统挪的、别的工具挪的）：先全露出来再摆回去（A1）。只认这里连着两秒看到的（线刚改宽度、
    // 刚建好还没摆上的那一下位置没跟上，别处当场判会闪一下）；没挡住时照现在的状态再套一遍（宽度没变什么都不做）
    if Self.usesDividers, repairTask == nil {
      // 两条线左右反了：同样连着两秒看到才算，用户正拖着、自家正在挪时不动
      crossedTicks = dividers.isCrossed ? crossedTicks + 1 : 0
      if crossedTicks >= 2, !movingIcon, lent == nil, returning == nil,
        NSEvent.pressedMouseButtons == 0
      {
        settleDividers()
      }
      behindTicks = MenuBarSections.behindTicks(
        behindTicks, behind: controlBehind, elsewhere: controlElsewhere)
      applyDividers()
      if readEarly, dividers.isPlaced {
        readEarly = false
        scan()
      }
    }
    // 登录时一堆 App 一起起来，比 Kitty 先起来、图标却晚出来的没有「刚启动」的通知（Thaw #1531）
    if [15, 45, 120].contains(tick) { scan() }
    if tick == 130 { atLogin = false }
    // 15–26：App 没重开、只把图标拆了重建也会排到最左：看到新的图标窗口就重读一遍（noticeStrays）
    if Self.usesDividers, tick % 10 == 0, repairTask == nil, !movingIcon, lent == nil,
      returning == nil, let strip = MenuBarItems.strip(at: anchorPoint)
    {
      let seen = Set(windows(strip, all: true).map(\.id)).subtracting(dividers.ids)
      if let fresh = statusSeen.map({ seen.subtracting($0) }), !fresh.isEmpty {
        freshWindows.formUnion(fresh)
        scan()
      }
      statusSeen = seen.union(statusSeen ?? [])
    }
    if needsRetry, tick % 10 == 0 { apply() }
    // 白名单不是被拒、是中间没回话才停的：每分钟再试一次
    if block == .unanswered, tick % 60 == 0 {
      refusals = Self.refusalLimit - 1
      apply()
    }
    if tick % 30 == 0 { measureSpots() }
    // 一直挂着的菜单层窗口从第一次看到算起（freshPopUps）：平时也记着，不然展开那一刻才开始数
    if tick % 60 == 0 { _ = MenuBarItems.menuIsOpen() }
    // 不用系统开关了、账上还有没打开回来的（上一次读不了）：每 10 秒再试，不出声
    if tick % 10 == 5, MenuBarSystemSwitch.isAvailable, !usesSystemSwitch,
      !MenuBarSystemSwitch.ledger(defaults).isEmpty
    {
      MenuBarSystemSwitch.restore(defaults)
    }
    if assertion != nil || (usesSystemSwitch && agentPID != nil), tick % 30 == 0,
      let agent = Self.agentPID(), agent != agentPID
    {
      agentPID = agent
      apply(force: true)
    }
    // 15–26 的分隔线不藏系统的麦克风提示：不用看
    // 系统开关方式也不藏系统的提示
    guard !Self.usesDividers, !usesSystemSwitch,
      defaults.bool(forKey: Prefs.menuBarTidyCaptureExpands)
    else { return stopInputWatch() }
    let user = captureInUse()
    defer { captureWasOn = user != nil }
    if user == nil { captureDismissed = false }
    guard let user else { return }
    // 同一个 App 10 分钟内用过麦克风（摄像头同理）：用户已经知道了，开开关关不再每次全部展开
    let key = user.key
    let quiet = captureSeen[key].map { Date.now.timeIntervalSince($0) < Self.captureQuiet } ?? false
    captureSeen[key] = .now
    // 指针在系统图标那一段上、点开图标时整个放开着的也算：放开结束后照样会把提示藏起来
    guard !captureWasOn, !quiet,
      assertion != nil || suspended || releasedForClick || !building.isEmpty
    else { return }
    Log.menuBarTidy.info("开始用\(key == CaptureUser.cameraKey ? "摄像头" : "麦克风：\(key)")，全部展开")
    expandForNow()
    switch user {
    case .camera:
      island?.show(
        "摄像头开始用了", detail: "收起的图标先露出来，让系统的提示看得见", tone: .info, symbol: "video.fill")
    case .microphone(let name, _):
      island?.show(
        "「\(name)」在用麦克风", detail: "收起的图标先露出来，让系统的提示看得见", tone: .info, symbol: "mic.fill")
    }
  }

  private func stopInputWatch() {
    inputWatch?.stop()
    inputWatch = nil
    inputUsers = nil
  }

  private enum CaptureUser {
    /// 名字（岛上说）、bundle id（没有就是 pid；记「最近用过」、写日志）
    case microphone(String, key: String)
    case camera

    static let cameraKey = "camera"

    var key: String {
      switch self {
      case .microphone(_, let key): key
      case .camera: Self.cameraKey
      }
    }
  }

  private func captureInUse() -> CaptureUser? {
    if isRecording() { recordedAt = .now }
    let ownCapture = Date.now.timeIntervalSince(recordedAt) < 3
    if inputWatch == nil { inputWatch = InputWatch { [weak self] in self?.inputUsers = nil } }
    let users = inputUsers ?? InputDevice.users()
    inputUsers = users
    if let pid = CaptureActivity.microphoneUsers(users, ownCapture: ownCapture).first {
      let app = NSRunningApplication(processIdentifier: pid)
      return .microphone(
        app?.localizedName ?? String(localized: "一个 App"), key: app?.bundleIdentifier ?? "\(pid)")
    }
    return CaptureActivity.cameraInUse() ? .camera : nil
  }

  // MARK: - 名单

  /// 设置页改一个 App 的段
  func setSection(_ section: MenuBarSections.Section, for bundle: String) {
    revealing.remove(bundle)
    briefly[bundle] = nil
    var next = sections
    next[bundle] = section
    save(next)
  }

  private func showManagement(for item: MenuBarPanelModel.Item, at point: NSPoint) {
    guard let icon = icons().first(where: { $0.id == item.id }), icon.extra == item.extra else {
      return
    }
    let menu = NSMenu()
    menu.autoenablesItems = false
    if !Self.usesDividers && icon.count > 1 {
      let label = NSMenuItem(
        title: String(localized: "应用到这个 App 的所有图标"), action: nil, keyEquivalent: "")
      label.isEnabled = false
      menu.addItem(label)
    }
    // 系统不让挪的（时钟、控制中心）：只说为什么
    let pinned =
      Self.usesDividers
      && apps.first { $0.bundleID == item.bundleID }
        .map { MenuBarSections.pinned($0).contains(item.index) } == true
    if pinned {
      let label = NSMenuItem(
        title: String(localized: "系统固定的，挪不了"), action: nil, keyEquivalent: "")
      label.isEnabled = false
      menu.addItem(label)
    }
    for section in MenuBarSections.Section.allCases where !pinned {
      let title = MenuBarSections.moveTitle(section, always: alwaysHiddenOn)
      let entry = NSMenuItem(
        title: String(localized: title), action: #selector(ClosureMenuTarget.fire),
        keyEquivalent: "")
      let target = ClosureMenuTarget { [weak self] in
        guard let self, icons().contains(icon) else { return }
        classify(section, bundle: item.bundleID, index: item.index)
      }
      entry.target = target
      entry.representedObject = target
      entry.state = section == icon.section ? .on : .off
      menu.addItem(entry)
    }
    menu.popUp(positioning: nil, at: point, in: nil)
  }

  /// 27 按 App 改名单，系统开关仍由 apply 按账本处理。15–26 只挪用户点的那一个。
  func classify(_ section: MenuBarSections.Section, bundle: String, index: Int) {
    guard isRunning else { return }
    if !Self.usesDividers {
      if section == .alwaysHidden && !alwaysHiddenOn {
        defaults.set(true, forKey: Prefs.menuBarTidyAlwaysHidden)
      }
      setSection(section, for: bundle)
      return
    }
    guard explainBlock(), let app = apps.first(where: { $0.bundleID == bundle }),
      !MenuBarSections.pinned(app).contains(index)
    else { return }
    panel.panel?.hide()
    let key = MenuBarSections.iconKey(bundle, index)
    // 挪过一个以后同 App 的序号会变：只有一个图标的、有名字的（系统菜单）还认得出是哪个，接连拖几个都做完；别的只认最后拖的
    let keeps = app.count == 1 || app.extras[index] != nil
    let before = tileSections[key]
    if keeps {
      placing[key] = section
      tileSections[key] = section
    }
    enqueue(keeps: keeps) { [weak self] id in
      guard let self else { return }
      let valid = { [self] in keeps ? isRunning && !Task.isCancelled : current(id) }
      // 正拖着下一格：等他放手再动
      while valid(), NSEvent.pressedMouseButtons != 0 {
        try? await Task.sleep(for: .milliseconds(100))
      }
      // 菜单栏没画着（自动隐藏、全屏）时拖不动：先放下来
      let bar = await MenuBarItems.showBar(at: anchorPoint)
      // 放不下来就不动：借着的也先留着，等它出来再还
      let success =
        bar.shown ? await moveIcon(app, index: index, to: section, valid: valid) : false
      // 挪到一半指针移开、它又缩回去了，也照没出来说
      let gone = !bar.shown || MenuBarItems.strip(at: anchorPoint) == nil
      await curtain.uncover()
      MenuBarItems.putBack(bar.nudge)
      if placing[key] == section { placing[key] = nil }
      if success != true && valid() {
        // 没挪成：只有这一格回原来那一排（前面刚挪成的还没重读到，整个照扫描的摆会消失一下）
        tileSections[key] = placing[key] ?? scannedSections[key] ?? before
        guard success != nil else { return }
        guard !gone else {
          island?.show(
            "菜单栏没出来，挪不动它", detail: "把指针移到屏幕顶上，菜单栏出来了再挪", tone: .warning,
            symbol: Self.symbol)
          return
        }
        let name = app.extras[index]?.name ?? MenuBarTidyTab.displayName(app)
        island?.show(
          "挪不动「\(name)」的图标", detail: "按住 ⌘ 把它拖到目标分隔线旁边", tone: .warning, symbol: Self.symbol)
      }
    }
  }

  /// 挪图标认哪块屏的菜单栏：小箭头那块，没有就指针那块
  private var anchorPoint: NSPoint {
    chevronFrame().map {
      MenuBarSections.inScreen(
        NSPoint(x: $0.midX, y: $0.midY), screens: NSScreen.screens.map(\.frame))
    } ?? NSEvent.mouseLocation
  }

  /// 挪成了没有；nil = 没法挪，为什么岛上已经说过（演示模式不让全露出来、菜单栏放不下）
  /// quietly：Kitty 自己要挪的（returnStrays）——不为它把整段露出来，挪不成也不说
  private func moveIcon(
    _ app: MenuBarItems.App, index: Int, to section: MenuBarSections.Section,
    quietly: Bool = false, valid: () -> Bool
  ) async -> Bool? {
    let key = MenuBarSections.iconKey(app.bundleID, index)
    let loan: Lent?
    switch MenuBarSections.loanAction(borrowed: lent?.key, moving: key) {
    case .reclassify:
      lentWait?.cancel()
      lentWait = nil
      loan = lent
      lent = nil
    case .none, .restore:
      await finishPrevious()
      loan = nil
    }
    movingIcon = true
    let original =
      loan?.undo?.to
      ?? returnsTo.map { heldBelow ? Step(state: .expanded, held: true) : $0 } ?? step
    // 一直露着的（不自动收回、一键还原过）挪完还是一直露着；早该收了的（due）挪完就收
    let resumes = rehide?.isCancelled == false
    let due = resumes && rehideSetting == nil
    let mark = changes
    var success = false
    defer {
      movingIcon = false
      if isRunning {
        if let loan, !success {
          lent = loan
          if changes != mark { lent?.undo = nil }
          returnLentWhenIdle()
        } else {
          draggedLoan = nil
        }
        // 为了挪它收起的（两条线在刘海后面），再露出来
        if state == .collapsed, original.state != .collapsed, changes == mark { back(to: original) }
        // 为了挪它全露出来的，回到原来那一步；原来就全露着的，挪的时候停下的自动收回接着走（中间又排上了的听新的）
        if state == .expandedAll, changes == mark {
          if original.state != .expandedAll {
            back(to: original)
          } else if due {
            collapseWhenIdle(after: 0)
          } else if resumes, rehide?.isCancelled != false {
            scheduleRehide()
          }
        }
        if success {
          // 下一次扫描结束前先撤下旧序号，不能让刚移入始终隐藏的图标继续出现在启动器。
          for i in 0..<app.count { scannedSections[MenuBarSections.iconKey(app.bundleID, i)] = nil }
          if !quietly {
            learnsPlaces = true
            straying[placeKey(app, index)] = nil
          }
        }
        scan()
      }
    }
    guard valid(),
      let candidate = MenuBarItems.candidates().first(where: {
        $0.pid == app.pid && $0.bundleID == app.bundleID
      }),
      let strip = loan?.strip ?? MenuBarItems.strip(at: anchorPoint)
    else {
      Log.menuBarTidy.warning("挪不动 \(key)：找不到它的进程或菜单栏")
      return false
    }
    // 先就着现在的样子挪。收着时两条线、藏着的图标都在屏幕外，直接在那边拖过去，菜单栏上只有它一个动（同借出来的还回去，
    // moveBack；2026-12-24 用户两段录屏：原来先整段露出来再挪，菜单栏跟着闪；刘海屏图标一多，露出来以后两条线挤到刘海后面，
    // 落点系统不认，指针一次次伸进刘海、音乐岛跟着弹，最后报「挪不动」）。露着、线又在刘海后面的先收起
    // （整个挤过了刘海的也算：那里是 App 的菜单，系统一样不认）
    func isBehindNotch(_ x: CGFloat) -> Bool {
      MenuBarItems.notchesInAXSpace(toEdge: true).contains {
        $0.intersects(strip) && $0.minX <= x && x <= $0.maxX
      }
    }
    // 「始终隐藏」还没开过：先把双线装上，照样先在屏幕外挪。菜单栏满时全露出来的话，双线没地方摆（Thaw #1943）
    if section == .alwaysHidden, !alwaysHiddenOn, !quietly {
      defaults.set(true, forKey: Prefs.menuBarTidyAlwaysHidden)
      if !dividers.hasAlways { installDividers() }
    }
    var place = Place.unknown
    let isReady = (section != .alwaysHidden || dividers.hasAlways) && !dividers.isCrossed
    if isReady {
      if state != .collapsed, dividers.lineFrames.contains(where: { isBehindNotch($0.maxX) }) {
        move(to: .collapsed, announce: false, temporary: true)
      }
      place = await relocate(
        app, index: index, to: section, loan: loan, candidate: candidate, strip: strip,
        isBehindNotch: isBehindNotch, valid: valid)
      if place != .done { guard !quietly, changes == mark, valid() else { return false } }
    }
    if place == .missed || place == .unknown, !isReady || state != .expandedAll {
      guard !quietly else { return false }
      // 没挪成：整段露出来再挪。菜单栏先盖住，只看得见挪好的样子；已经全露着的只有旁边的让位，不用盖
      if state != .expandedAll {
        await curtain.cover { [island] in island?.occupiedZone(on: $0) }
      }
      guard move(to: .expandedAll, temporary: true) else { return nil }
      rehide?.cancel()
      place = await relocate(
        app, index: index, to: section, loan: loan, candidate: candidate, strip: strip,
        isBehindNotch: isBehindNotch, valid: valid)
    }
    switch place {
    case .done:
      success = true
      // 菜单项按从左到右的序号记。永久换序后不能让旧菜单项跑到同 App 的另一个图标下面。
      if app.count > 1 {
        for i in 0..<app.count {
          let old = MenuBarSections.iconKey(app.bundleID, i)
          menus[old] = nil
          menuSeen[old] = nil
        }
        defaults.set(MenuBarSections.encodeMenus(menus), forKey: Prefs.menuBarTidyMenus)
      }
      return true
    case .missed: return false
    case .unknown:
      let line = section == .alwaysHidden ? dividers.alwaysFrame : dividers.hiddenFrame
      let placed = NSScreen.screens.contains { line.map($0.frame.intersects) ?? false }
      Log.menuBarTidy.warning(
        "挪不动 \(key)：展开后 1 秒内没找到稳定的图标窗口或分隔线\(placed ? "" : "（线没摆上菜单栏）")")
      // 菜单栏整条缩回去了（自动隐藏）：不是放不下，classify 会说
      guard !placed, MenuBarItems.strip(at: anchorPoint) != nil else { return false }
    case .noRoom: Log.menuBarTidy.warning("挪不动 \(key) 到 \(section)：刘海右边放不下")
    }
    // 双线排在最左：图标太多时第一个被挤出去的就是它
    island?.show(
      "菜单栏放不下了，挪不动「\(app.extras[index]?.name ?? MenuBarTidyTab.displayName(app))」",
      detail: "先退出几个菜单栏上的 App 再挪",
      tone: .warning, symbol: Self.symbol)
    return nil
  }

  /// relocate 的结果：挪过去了 / 没挪成 / 1 秒内没找到稳定的图标窗口或分隔线 / 落点在刘海后面，没试
  private enum Place { case done, missed, unknown, noRoom }

  /// 就着现在这一步（收着：在屏幕外挪；露着：在菜单栏上挪）把它拖到 section 那段
  private func relocate(
    _ app: MenuBarItems.App, index: Int, to section: MenuBarSections.Section, loan: Lent?,
    candidate: MenuBarItems.Candidate, strip: CGRect, isBehindNotch: (CGFloat) -> Bool,
    valid: () -> Bool
  ) async -> Place {
    let key = MenuBarSections.iconKey(app.bundleID, index)
    let stage = state
    // 等两条线缩回、摆上（26 上刚建好的要一两秒，图标还要滑半秒：没动身之前连着读两次也一样，会按老地方认错段）
    await settled()
    // 再核对窗口和序号。借位后序号可能变，只认原来那一扇。
    var last: Window?
    var crossed = false
    for _ in 0..<20 {
      try? await Task.sleep(for: .milliseconds(50))
      guard valid(), state == stage, block == nil else { return .missed }
      // 忙着、没答上来：再问一次
      guard let fresh = await MenuBarItems.scan([candidate]).first else {
        last = nil
        continue
      }
      // 前面刚挪过同 App 的另一个，序号就变了：有名字的照名字重新找
      let same = fresh.extras.filter { $0.value == app.extras[index] }.keys
      let place = same.count == 1 ? same.first ?? index : index
      guard fresh.count == app.count,
        loan != nil || fresh.extras[place] == app.extras[index],
        let frame = fresh.frames[safe: place]
      else {
        Log.menuBarTidy.warning("挪不动 \(key)：它的图标个数或名字变了")
        return .missed
      }
      // 两条线反着时没有「收起」那一段，挪到哪都不对：先对调再读。刚缩回的那一下位置没跟上，连着两轮看到才算
      if dividers.isCrossed {
        if crossed { settleDividers() }
        crossed.toggle()
        last = nil
        continue
      }
      crossed = false
      let all = windows(strip, all: true)
      let targetID = section == .alwaysHidden ? dividers.alwaysID : dividers.hiddenID
      // 借出来的认原来那一扇；只是露出来、没挪过的（没有邻居）没记窗口，照位置找
      let borrowed = loan.flatMap { $0.neighbor == nil ? nil : $0.window }
      let source =
        borrowed.map { window in all.first { $0.matches(window) } }
        ?? MenuBarSections.statusWindow(of: app.pid, near: frame, in: all)
      let targetFrame = section == .alwaysHidden ? dividers.alwaysFrame : dividers.hiddenFrame
      // 全露着时线要已经缩回去了
      guard let source, let target = ownWindow(id: targetID, frame: targetFrame, in: all),
        stage != .expandedAll || target.frame.width < 80, valid(), state == stage
      else { continue }
      guard last == source else {
        last = source
        continue
      }
      let from = dividers.section(of: source.frame)
      if from == section { return .done }
      for (line, side) in MenuBarSections.boundaries(to: section, from: from) {
        guard valid(), state == stage,
          let edge = ownWindow(
            id: line == .always ? dividers.alwaysID : dividers.hiddenID,
            frame: line == .always ? dividers.alwaysFrame : dividers.hiddenFrame,
            in: windows(strip, all: true))
        else { continue }
        var (neighbor, side) = (edge, side)
        if isBehindNotch(MenuBarSections.dropX(side, of: edge.frame, inset: 0)) {
          // 一直显示的排满了、竖线挤到刘海后面：落在刘海右边放得下的第一个图标左边。别的段在刘海后面没有地方可落
          guard section == .shown,
            let room = MenuBarSections.dropTarget(
              width: source.frame.width, in: windows(strip), rightOf: edge.frame.maxX,
              clearOf: MenuBarItems.notchesInAXSpace().filter { $0.intersects(strip) }
                .map(\.maxX).max() ?? strip.minX, excluding: source.id)
          else { return .noRoom }
          (neighbor, side) = (room, .leftOf)
        }
        // 算不算成看它落在哪一段，不看贴没贴着线
        let moved = await MenuBarMover.move(source, to: side, of: neighbor) {
          isPut(MenuBarMover.frame(of: source.id), in: section)
        }
        let frame = MenuBarMover.frame(of: source.id)
        if isPut(frame, in: section) {
          // 系统还没报它在哪的，紧接着的扫描量不出来、会照记着的：记着的先换成新的，不然又记回老的那一段，App 重开后被挪回去
          if tellable(app).contains(index) {
            places[placeKey(app, index)] = section
            defaults.set(places.mapValues(\.rawValue), forKey: Prefs.menuBarTidyPlaces)
          }
          return .done
        }
        Log.menuBarTidy.warning(
          "挪不动 \(key) 到 \(section)（\(stage)）：\(line) 线的 \(side) 没落对（\(moved ? "贴着" : "没贴着")），图标 \(frame ?? .null)，邻居 \(MenuBarMover.frame(of: neighbor.id) ?? .null)，两条线 \(dividers.lineFrames)"
        )
        // 线还在、它一步都没动过：换一条线也一样
        if let frame, MenuBarMover.frame(of: neighbor.id) != nil,
          abs(frame.midX - source.frame.midX) <= 1
        {
          break
        }
      }
      return .missed
    }
    return .unknown
  }

  /// 一键还原（用户 2026-12-10「防止用户误操作」）：这个插件对菜单栏和系统改过的全部撤回——系统开关里 Kitty 关掉的按账打开、
  /// 收起方式换回白名单、图标间距改回系统默认、名单全部改回常显（先换回默认那套配置档）、关掉演示模式，图标当场全部露出来。
  /// Kitty 自己的分组、配置档里存的名单、记下的菜单项不动。15–26 上图标归哪段看位置，只能全部展开（不自动收回）
  func restoreEverything() {
    guard isRunning else { return }
    presenting = false
    _ = setPresenting(isAutoPresenting(), announce: false)
    if !profile.isEmpty { switchProfile(to: "", announce: false) }
    let left = MenuBarSystemSwitch.restore(defaults)
    defaults.removeObject(forKey: Prefs.menuBarTidyEngine)
    // 只退 Kitty 自己的那几档；别处改成别的数的（nil）是用户自己的，不碰
    let spacingChanged = MenuBarSpacing.current().map { $0 != .standard } ?? false
    if spacingChanged { MenuBarSpacing.set(.standard) }
    if Self.usesDividers {
      move(to: .expandedAll)
      rehide?.cancel()
      restored = true
    } else {
      save(sections.mapValues { _ in .shown })
      move(to: .collapsed)
    }
    if let left { return Self.announceStillOff(left, island: island) }
    let detail: LocalizedStringResource =
      Self.usesDividers
      ? "要一直露着，按住 ⌘ 把图标拖到竖线（|）右边" : "菜单栏上的图标全部露出来了"
    island?.show(
      spacingChanged ? "都还原了，图标间距要各 App 重新打开才变回去" : "都还原了", detail: detail,
      tone: .success, symbol: Self.symbol)
  }

  private func save(_ map: [String: MenuBarSections.Section]) {
    sections = map
    defaults.set(MenuBarSections.encode(map), forKey: Prefs.menuBarTidySections)
    apply()
    refreshPanel()
  }

  /// 偏好变了：只在和这个插件有关的那几样变了时动（别的偏好一天写很多次）
  private func prefsChanged() {
    guard isRunning, !isApplyingPrefs else { return }
    // 「展开后自动收回」换了：正露着的也照新的来。不进 snapshot：改它不该让收不起来的从头试起
    if let rehideSetting, rehideSetting != defaults.integer(forKey: Prefs.menuBarTidyRehide),
      state != .collapsed, !conditionHeld
    {
      scheduleRehide()
    }
    let snapshot = prefsSnapshot()
    guard snapshot != lastPrefs else { return }
    lastPrefs = snapshot
    isApplyingPrefs = true
    defer { isApplyingPrefs = false }
    let stored = MenuBarSections.decode(defaults.string(forKey: Prefs.menuBarTidySections) ?? "")
    if stored != sections {
      sections = stored
      clearReveal()
    }
    applyMenuPrivacy()
    if !defaults.bool(forKey: Prefs.menuBarTidyShowNewApps) { briefly = [:] }
    // 收起方式换了：换回白名单的，系统开关里 Kitty 关掉的打开回来（换成系统开关时 apply 自己撤白名单）；新的这种从头试起
    if usesSystemSwitch != lastSwitch {
      lastSwitch = usesSystemSwitch
      if !usesSystemSwitch { restoreSwitchedOff() }
      refusals = 0
      refusedAt = .distantPast
    }
    retrySwitch()
    switchedTo = nil
    // 配置档的自动条件改了（导入、同步）才重新挑；别的偏好变了不清（不然手动换过的会被拉回去，评审）
    let triggers = profiles.map { [$0.name, $0.trigger?.code ?? ""] }
    loadRules()
    if profiles.map({ [$0.name, $0.trigger?.code ?? ""] }) != triggers { forgetAutoProfile() }
    evaluate()
    configureReveal()
    applyChevron()
    // 15–26：「始终隐藏」开关换了，双线跟着建 / 拿掉。刚打开：旧版本第一次添加时替它写过位置（紧贴竖线），清掉让它建在最左
    if Self.usesDividers, dividers.isInstalled, dividers.hasAlways != alwaysHiddenOn {
      if alwaysHiddenOn {
        UserDefaults.standard.removeObject(forKey: Self.positionKey(MenuBarDividers.alwaysName))
      }
      installDividers()
      scan()
    }
    apply()
    refreshPanel()
  }

  private func prefsSnapshot() -> [String] {
    [
      defaults.string(forKey: Prefs.menuBarTidySections) ?? "",
      "\(defaults.bool(forKey: Prefs.menuBarTidyChevron))",
      "\(defaults.bool(forKey: Prefs.menuBarTidyHover))",
      "\(defaults.bool(forKey: Prefs.menuBarTidyClickEmpty))",
      "\(defaults.bool(forKey: Prefs.menuBarTidyScroll))",
      "\(defaults.bool(forKey: Prefs.menuBarTidySystemRelease))",
      "\(defaults.bool(forKey: Prefs.menuBarTidyShowNewApps))",
      "\(defaults.bool(forKey: Prefs.menuBarTidyRemembersMenus))",
      (defaults.stringArray(forKey: Prefs.clipboardExcludedBundleIDs) ?? []).joined(separator: ","),
      defaults.string(forKey: Prefs.menuBarTidyConditions) ?? "",
      defaults.string(forKey: Prefs.menuBarTidyProfiles) ?? "",
      defaults.string(forKey: Prefs.menuBarTidyProfile) ?? "",
      (defaults.stringArray(forKey: Prefs.menuBarTidySensitive) ?? []).joined(separator: ","),
      "\(defaults.bool(forKey: Prefs.menuBarTidyPresentAuto))",
      defaults.string(forKey: Prefs.menuBarTidyEngine) ?? "",
      "\(alwaysHiddenOn)",
      "\(defaults.bool(forKey: Prefs.menuBarTidyGrid))",
      defaults.string(forKey: Prefs.menuBarTidyGroups) ?? "",
      defaults.string(forKey: Prefs.menuBarTidyOrder) ?? "",
      "\(defaults.double(forKey: Prefs.menuBarTidyHoverDelay))",
      // Kitty 的图标藏起来 / 露出来：小箭头在它上面和单独一项之间换
      "\(defaults.bool(forKey: Prefs.statusItemVisible))",
    ]
  }

  /// 按开关挂上 / 拿掉展开方式的监听；系统图标那一段只在 27 的白名单方式下看（15–26 的分隔线不藏系统图标）
  private func configureReveal() {
    let delay = min(3, max(0.1, defaults.double(forKey: Prefs.menuBarTidyHoverDelay)))
    reveal.hoverDelay = .milliseconds(Int(delay * 1000))
    let releaseSystem =
      !Self.usesDividers && !usesSystemSwitch
      && defaults.bool(forKey: Prefs.menuBarTidySystemRelease)
    if !releaseSystem {
      resumeTask?.cancel()
      suspended = false
    }
    reveal.configure(
      hover: defaults.bool(forKey: Prefs.menuBarTidyHover),
      click: defaults.bool(forKey: Prefs.menuBarTidyClickEmpty),
      scroll: defaults.bool(forKey: Prefs.menuBarTidyScroll),
      systemZone: releaseSystem,
      commandDrag: true)
  }

  /// D5：指针进了系统图标那一段、白名单正收着——先放开（收起的图标露一下，时钟、电池、Wi‑Fi 点得动）；出来了、系统的面板
  /// （控制中心、通知中心、图标的菜单）都收了再收回
  private func systemZone(_ inside: Bool) {
    resumeTask?.cancel()
    if inside {
      guard !suspended, !isRevealing, wanted.holds else { return }
      noteWindows()
      suspended = true
      apply()
      return
    }
    guard suspended else { return }
    // 在边上来回晃不反复开关（每开一次系统菜单栏重排一次）、点了 Wi‑Fi 往下移时面板还没出来：先等 0.8 s；有菜单 / 面板开着
    // 再等，最多 30 s（有的 App 一直挂着一扇 101 层的窗口）
    resumeTask = Task { [weak self] in
      try? await Task.sleep(for: .milliseconds(800))
      for _ in 0..<100 {
        guard let self, !Task.isCancelled else { return }
        // 放开着时点开的第三方弹窗不在菜单那一层
        if !MenuBarItems.menuIsOpen(), !iconPopupOpen() { break }
        try? await Task.sleep(for: .milliseconds(300))
      }
      guard let self, !Task.isCancelled else { return }
      suspended = false
      apply()
    }
  }

  /// 排除名单和记录开关同时约束缓存、落盘和在途读取。关掉后又马上打开也不接收旧任务的结果。
  private func applyMenuPrivacy(force: Bool = false) {
    let enabled = defaults.bool(forKey: Prefs.menuBarTidyRemembersMenus)
    let excluded = Set(defaults.stringArray(forKey: Prefs.clipboardExcludedBundleIDs) ?? [])
    let next = enabled ? excluded : nil
    guard force || menuExclusions != next else { return }
    menuExclusions = next
    menuPolicyRevision += 1
    menuSeen = MenuBarSections.permittedMenus(menuSeen, enabled: enabled, excluded: excluded)
    let kept = MenuBarSections.permittedMenus(menus, enabled: enabled, excluded: excluded)
    guard kept != menus || !enabled else { return }
    menus = kept
    searchCache = nil
    if kept.isEmpty {
      if defaults.object(forKey: Prefs.menuBarTidyMenus) != nil {
        defaults.removeObject(forKey: Prefs.menuBarTidyMenus)
      }
    } else {
      defaults.set(MenuBarSections.encodeMenus(kept), forKey: Prefs.menuBarTidyMenus)
    }
  }

  private func canRemember(_ bundle: String) -> Bool {
    defaults.bool(forKey: Prefs.menuBarTidyRemembersMenus)
      && MenuBarSections.remembersMenu(
        of: bundle,
        excluded: Set(defaults.stringArray(forKey: Prefs.clipboardExcludedBundleIDs) ?? []))
  }

  /// 15–26：等两条线停稳（MenuBarDividers.isSettled）
  private func settled() async {
    while Self.usesDividers, !dividers.isSettled, !Task.isCancelled {
      try? await Task.sleep(for: .milliseconds(100))
    }
  }

  /// 问一遍这些 App 在菜单栏上的图标。15–26：线刚建好、刚撑开 / 缩回时读的位置和线对不上、会记错段——停稳了再读，读的时候
  /// （最多 3 秒）线又动了就重读
  private func readIcons(_ candidates: [MenuBarItems.Candidate]) async -> (
    found: [MenuBarItems.App], silent: Set<pid_t>
  ) {
    while true {
      await settled()
      let resized = dividers.resizedAt
      let reading = await MenuBarItems.read(candidates)
      guard Task.isCancelled || dividers.resizedAt == resized else { continue }
      guard !Self.usesDividers, !Task.isCancelled else { return (reading.found, reading.silent) }
      // 27：说没有图标的，看系统菜单栏此刻画着谁再定
      let drawn = await drawnItems()
      func concealed(_ bundle: String) -> Bool {
        switch MenuBarSections.section(of: bundle, in: effectiveSections) {
        case .shown: false
        case .hidden: state == .collapsed
        case .alwaysHidden: state != .expandedAll
        }
      }
      let seen = Set((reading.found + apps).map(\.bundleID))
      let strip = MenuBarItems.strip(at: anchorPoint)
      let more = MenuBarItems.recover(
        reading.empty, silent: candidates.filter { reading.silent.contains($0.pid) },
        known: Set(apps.map(\.pid)), drawn: drawn,
        // 满了、放不下的整个不见（MenuBarSections.isFull）：同没露着，看不出来
        barShown: strip.map { !isFull(drawn, on: $0) } ?? false, concealed: concealed,
        // 同一个 App 的别的进程有图标的，不替这一个补
        parked: { [iconless] app in
          concealed(app.bundleID) && !seen.contains(app.bundleID) && !iconless.contains(app.pid)
        })
      noticeBackground(drawn)
      return (reading.found + more.found, reading.silent.union(more.silent))
    }
  }

  private func isFull(_ drawn: [MenuBarItems.Drawn], on strip: CGRect) -> Bool {
    MenuBarSections.isFull(
      drawn.map(\.frame), strip: strip, notches: MenuBarItems.notchesInAXSpace())
  }

  /// 菜单栏上画着、却不在候选里的（标成纯后台的第三方 App；苹果的照 systemExtras）：记下来，再读一遍就列出来、收着时也认得它
  private func noticeBackground(_ drawn: [MenuBarItems.Drawn]) {
    let listed = Set(MenuBarItems.candidates().map(\.pid)).union([getpid()])
    let fresh = Set(
      Set(drawn.map(\.pid)).subtracting(listed)
        .compactMap { NSRunningApplication(processIdentifier: $0)?.bundleIdentifier }
    ).subtracting(MenuBarItems.background).filter { !$0.hasPrefix("com.apple.") }
    guard !fresh.isEmpty else { return }
    MenuBarItems.background.formUnion(fresh)
    Task { [weak self] in self?.applicationsChanged() }
  }

  /// 重新读一遍谁在菜单栏上有图标（设置页打开时、启动时）；第一次读到的一律常显，以后新出现的照「新出现的图标」那一档
  func scan() {
    guard isRunning else { return }
    scanTask?.cancel()
    isScanning = true
    let candidates = MenuBarItems.scanOrder(MenuBarItems.candidates(), known: apps)
    scanTask = Task { [weak self] in
      guard let reading = await self?.readIcons(candidates), let self, !Task.isCancelled, isRunning
      else { return }
      // 没答上来的照上一次的留着：当成没有图标的话，它从设置、面板、搜索里都没了，15–26 演示模式也挡不住它
      let requested = Set(candidates.map(\.pid)).subtracting(reading.silent)
      let kept = apps.filter { !requested.contains($0.pid) }
      let found = processes.current(reading.found + kept)
      isScanning = false
      if Self.usesDividers {
        guard lent == nil, returning == nil, !movingIcon else { return }
        let keys = Set(
          kept.flatMap { app in
            (0..<app.count).map { MenuBarSections.iconKey(app.bundleID, $0) }
          })
        scannedSections = scannedSections.filter { keys.contains($0.key) }
        recordPositions(reading.found)
        rememberPlaces(reading.found, missed: kept)
        measureSpots()
      }
      adopt(found)
      // 第一次添加、Kitty 的图标还量不到位置：先不往名单里写（不然一律记成常显，就再也不会照位置收起了）
      if await layOutFirstTime(found) { place(found, firstScan: sections.isEmpty) }
      guard !Task.isCancelled, isRunning else { return }
      if Permissions.isAccessibilityTrusted { askAgain(candidates, silent: reading.silent) }
      // 面板开着：照新读到的再填一次
      refreshPanel()
      guard !Self.usesDividers else { return noticeStrays(reading.found) }
      // 露着时收起的也占着地方，那时放不下不算：只看收着的样子
      guard state == .collapsed, !suspended, !isRevealing, building.isEmpty,
        let strip = MenuBarItems.strip(at: anchorPoint)
      else { return }
      let drawn = await drawnItems()
      guard !Task.isCancelled, isRunning else { return }
      var crowded = MenuBarSections.overflowed(
        in: drawn.map { (pid: $0.pid, frame: $0.frame) }, strip: strip)
      if isFull(drawn, on: strip) {
        crowded.formUnion(
          Set(apps.filter { !$0.frames.isEmpty && $0.bundleID != ownBundle }.map(\.pid))
            .subtracting(drawn.map(\.pid)))
      }
      // 收起的这会儿露着、也放不下的不算
      overflowed = Set(
        apps.filter {
          crowded.contains($0.pid)
            && MenuBarSections.section(of: $0.bundleID, in: effectiveSections) == .shown
        }.map(\.bundleID))
    }
  }

  /// 这一轮忙着没答上来、上一次又没有它的（登录时一堆 App 一起起来），15–26 上还没摆上菜单栏的：单独再问几次。原来要等下次
  /// 开面板、开设置才重读，这中间收起里就没有它（2026-12-24 用户，见 MenuBarItems.recover）
  private func askAgain(_ candidates: [MenuBarItems.Candidate], silent: Set<pid_t>) {
    for candidate in candidates where launchTasks[candidate.pid] == nil {
      let app = apps.first { $0.pid == candidate.pid }
      let key = MenuBarSections.iconKey(candidate.bundleID, 0)
      let missed =
        silent.contains(candidate.pid)
        && (app?.frames.isEmpty != false || Self.usesDividers && scannedSections[key] == nil)
      let unplaced =
        Self.usesDividers
        && app.map { !$0.frames.contains(where: MenuBarSections.isPlaced) } == true
      // 27：登录时比 Kitty 先起来、该露着却还没露过面的
      let unbuilt =
        !Self.usesDividers && atLogin && app == nil
        && effectiveSections[candidate.bundleID] == .shown
      if missed || unplaced || unbuilt { noticeLaunch(of: candidate, again: true) }
    }
  }

  /// 15–26：没记过的图标记下它在哪段；learnsPlaces 时全部照这一次读到的记。线没摆好时认的段不作数。同一个 App 有几个图标、又没名字的
  /// 认不准是哪一个，不记。missed：这一轮没答上来的，全部重记时先忘掉、下次读到再记（留着旧的会把用户刚拖的挪回去，Thaw #1474）
  private func rememberPlaces(_ read: [MenuBarItems.App], missed: [MenuBarItems.App]) {
    guard dividers.isPlaced, !dividers.isCrossed, !read.isEmpty else { return }
    var next = places
    for app in read {
      for index in tellable(app) {
        let key = placeKey(app, index)
        guard let section = scannedSections[MenuBarSections.iconKey(app.bundleID, index)] else {
          continue
        }
        next[key] = MenuBarSections.remembered(
          next[key], now: section, learning: learnsPlaces, strayedTo: straying[key])
      }
    }
    if learnsPlaces {
      for app in missed { for index in tellable(app) { next[placeKey(app, index)] = nil } }
    }
    learnsPlaces = false
    guard next != places else { return }
    places = next
    defaults.set(next.mapValues(\.rawValue), forKey: Prefs.menuBarTidyPlaces)
  }

  /// places 的键：系统图标按标识（控制中心里「活跃时才显示」的来来去去，序号跟着变，按序号会认成别的，Thaw #1080），别的按第几个
  private func placeKey(_ app: MenuBarItems.App, _ index: Int) -> String {
    app.identifiers[index] ?? MenuBarSections.iconKey(app.bundleID, index)
  }

  /// 分得清是哪一个的那几个图标：只有一个，或者有名字、名字又不重（26 能加两个一样的控制中心）
  private func tellable(_ app: MenuBarItems.App) -> [Int] {
    (0..<app.count).filter { index in
      guard app.count > 1 else { return true }
      let name = app.identifiers[index]
      return app.extras[index] != nil
        && (name == nil || app.identifiers.values.filter { $0 == name }.count == 1)
    }
  }

  private typealias Stray = (
    index: Int, key: String, now: MenuBarSections.Section, home: MenuBarSections.Section
  )

  /// 这个 App 的图标里跑到左边那几段去了的
  private func strays(of app: MenuBarItems.App) -> [Stray] {
    let pinned = MenuBarSections.pinned(app)
    return tellable(app).compactMap { index in
      let key = placeKey(app, index)
      guard !pinned.contains(index), strayTries["\(app.pid)#\(key)", default: 0] < 3,
        let now = scannedSections[MenuBarSections.iconKey(app.bundleID, index)],
        let home = MenuBarSections.strayed(was: places[key], now: now)
      else { return nil }
      return (index, key, now, home)
    }
  }

  /// 15–26：App 没重开、只把图标拆了重建，也会排到最左（Little Snitch、SwiftBar……；Thaw #575、Ice #666）——窗口是新的、又比记着的
  /// 靠左才算，别的跑位分不清是不是用户自己拖了线。刚开机那两分钟（atLogin）不看窗口：比 Kitty 先起来的也跑了位（Ice #431）。
  /// 一下子跑了三个以上的，多半是线自己换了地方，不动。用户正拖着、刚松手还没重记的不算跑位
  private func noticeStrays(_ read: [MenuBarItems.App]) {
    guard atLogin || !freshWindows.isEmpty, !dragging, NSEvent.pressedMouseButtons == 0,
      !learnsPlaces, dividers.isPlaced, !dividers.isCrossed,
      let strip = MenuBarItems.strip(at: anchorPoint)
    else { return }
    let all = windows(strip, all: true)
    // 没对上哪个图标的先留着：这一轮它的 App 可能忙着没答上来
    var seen: Set<CGWindowID> = []
    let strayed = read.filter { app in
      let fresh = app.frames.indices.filter { index in
        guard
          let id = MenuBarSections.statusWindow(of: app.pid, near: app.frames[index], in: all)?.id,
          freshWindows.contains(id)
        else { return false }
        seen.insert(id)
        return true
      }
      return launchTasks[app.pid] == nil
        && strays(of: app).contains { atLogin || fresh.contains($0.index) }
    }
    // 前面还有几个等着挪：这几个留到下次重读再看
    if 1...3 ~= strayed.count, strayed.count + straying.count > 3 { return }
    freshWindows.subtract(seen)
    guard strayed.count <= 3 else {
      return Log.menuBarTidy.warning("一下子有 \(strayed.count) 个 App 的图标不在原来那段，不动它们")
    }
    for app in strayed {
      launchTasks[app.pid] = Task { [weak self] in
        _ = await self?.returnStrays(of: app)
        if !Task.isCancelled { self?.launchTasks[app.pid] = nil }
      }
    }
  }

  /// 15–26：重开以后跑到左边去的图标挪回原来那段（Ice #344：不让系统记位置的 App，重开一律排到最左）。指针会跟着动一下，所以等到
  /// 没人动鼠标、键盘，菜单栏上什么都没开着时再挪；一刻钟都等不到、挪不成就算了，下次重开再说。有要挪的 true（不用再露一下给人看）。
  /// ponytail: 开机以后才打开 Kitty 的，分不清是跑了位还是 Kitty 没开时用户自己拖的，照现在的位置重记
  private func returnStrays(of app: MenuBarItems.App) async -> Bool {
    let first = strays(of: app)
    guard !first.isEmpty else { return false }
    for stray in first { straying[stray.key] = stray.now }
    var queued: Set<String> = []
    defer { for stray in first where !queued.contains(stray.key) { straying[stray.key] = nil } }
    var waited = 0
    while waited < 900 {
      try? await Task.sleep(for: .seconds(1))
      guard !Task.isCancelled, isRunning, apps.contains(where: { $0.pid == app.pid }) else {
        return true
      }
      // 锁着屏、切到了别的用户时也没人动鼠标：那时拖不了，等回来再说（不算在一刻钟里）
      guard !InputBlock.isSessionAway else { continue }
      waited += 1
      guard Self.sinceInput() >= 2, !dragging, !learnsPlaces, operation == nil, !isPresenting,
        panel.panel?.isVisible != true, canCollapse, MenuBarItems.strip(at: anchorPoint) != nil
      else { continue }
      // 等着的时候用户可能自己挪过：照这时的再算
      for stray in strays(of: app) {
        queued.insert(stray.key)
        strayTries["\(app.pid)#\(stray.key)", default: 0] += 1
        enqueue(keeps: true) { [weak self] _ in
          guard let self else { return }
          let moved = await moveIcon(
            app, index: stray.index, to: stray.home, quietly: true,
            valid: { [self] in
              isRunning && !Task.isCancelled && NSEvent.pressedMouseButtons == 0
            })
          straying[stray.key] = nil
          Log.menuBarTidy.info(
            "\(app.bundleID) 跑了位，挪回 \(stray.home)：\(moved == true ? "成了" : "没成")")
        }
      }
      return true
    }
    return true
  }

  /// 换上新读到的。系统开关要拨哪几条还看谁有图标（装在别的 App 里的小助手拨外层的）：谁有图标变了就重算。刚读到图标、开关早就
  /// 关了的（登录时、它刚打开），这时才看得出菜单栏认没认（账上记的是外层的，不能拿图标的去对，整本账都看）；原来说「没认」的
  /// 只看了那几个，也从头试起
  private func adopt(_ found: [MenuBarItems.App]) {
    let before = Set(apps.map(\.bundleID))
    let now = Set(found.map(\.bundleID))
    apps = found
    guard now != before, usesSystemSwitch else { return }
    unverified.formUnion(MenuBarSystemSwitch.ledger(defaults))
    if switchIgnored {
      switchIgnored = false
      reflipped = false
    }
    switchedTo = nil
    apply()
  }

  /// 第一次添加（27，照 Ice）：Kitty 图标左边的 App 记成收起、右边的常显，菜单栏当场变短，小箭头一定看得见。只做一次
  /// （Prefs.menuBarTidyLaidOut），只在名单还空着时做（测试包里已经排好的不动）；Kitty 的图标藏着时不量、照旧一律常显。
  /// Kitty 的图标刚建好、量不到位置时返回 false：这一次先不写名单，下一次再来。只和 Kitty 那条菜单栏上画着的比：App 自己报的
  /// 可能是另一块屏上的位置（Thaw #1241）
  private func layOutFirstTime(_ found: [MenuBarItems.App]) async -> Bool {
    guard !Self.usesDividers, !defaults.bool(forKey: Prefs.menuBarTidyLaidOut), !found.isEmpty
    else { return true }
    guard sections.isEmpty, defaults.bool(forKey: Prefs.statusItemVisible) else {
      defaults.set(true, forKey: Prefs.menuBarTidyLaidOut)
      return true
    }
    // 刚建好时位置是 0（主屏左边的屏上 x 是负的，照样能排）
    guard let kitty = kittyFrame(), MenuBarSections.isPlaced(kitty) else { return false }
    let strip = MenuBarItems.strip(at: NSPoint(x: kitty.midX, y: kitty.midY))
    let drawn = await drawnItems().filter { strip?.intersects($0.frame) == true }
    guard !Task.isCancelled, isRunning, kittyFrame() == kitty else { return false }
    defaults.set(true, forKey: Prefs.menuBarTidyLaidOut)
    let next = MenuBarSections.firstLayout(
      found.map { app in
        let here = drawn.filter { $0.pid == app.pid }.map(\.frame)
        return (app.bundleID, here.isEmpty ? app.frames : here)
      }, boundary: kitty.minX, existing: sections)
    if next.values.contains(.hidden) { introduceLater() }
    if next != sections { save(next) }
    return true
  }

  /// 第一次添加排好了：记下「收起来了」还没说（false）。这会儿收不了的，重启以后能收了照样要说
  private func introduceLater() {
    guard defaults.object(forKey: Prefs.menuBarTidyIntroduced) == nil else { return }
    defaults.set(false, forKey: Prefs.menuBarTidyIntroduced)
    introDue = true
  }

  /// 第一次添加、刚把 Kitty 图标左边的收起来的那一下（2026-12-17 全局优化 A3：用户「不会操作」；不做引导卡，只说一句）：
  /// 岛上说怎么看、去哪换位置，点它打开 设置 › 菜单栏收纳。说过记在这台 Mac 上（Prefs.menuBarTidyIntroduced），只说一次。
  /// 真的收下去了才说：别的收纳工具在跑、27.4 上系统不让收时，等到能收了再说
  private func introduce() {
    guard introDue, currentBlock() == nil else { return }
    introDue = false
    defaults.set(true, forKey: Prefs.menuBarTidyIntroduced)
    island?.show(
      "Kitty 左边的图标收起来了", detail: "点 ‹ 看，在设置里拖图标换位置", tone: .info, symbol: Self.symbol,
      actions: [Island.Action("打开设置", opens: true) { [weak self] in self?.openSettings() }])
  }

  /// 15–26：建分隔线。第一次（Prefs.menuBarTidyLaidOut）把竖线摆到自家图标紧左边（照 Ice：它的图标和「隐藏」线挨着）。
  /// 位置是系统记的（本 App 偏好里的 NSStatusItem Preferred Position，离屏幕右边多远，越大越靠左），建之前写好；之后用户 ⌘ 拖到哪
  /// 就在哪。自家图标的位置读不到（刚建好）时照旧建在最左、过 3 秒再摆。
  /// **双线（「始终隐藏」开着才建）第一次不写位置**：系统把没记过位置的新项放在最左，收起的都在它右边、照旧是收起（同 Ice）。
  /// 原来写成竖线 + 1、紧贴着竖线，一打开「始终隐藏」收起的就整排落到双线左边、点小箭头什么都不出（2026-12-22 查；用户 26 截图里
  /// 「收起」那排是空的），竖线正撑开着时还可能落到它右边（两条线反了）
  private func installDividers() {
    if !defaults.bool(forKey: Prefs.menuBarTidyLaidOut), seedDividers() {
      defaults.set(true, forKey: Prefs.menuBarTidyLaidOut)
      introduceLater()
    }
    dividers.install(always: alwaysHiddenOn)
    learnsPlaces = true
    _ = curtain
    applyDividers()
  }

  /// 系统按这个键记一个状态栏项的位置（本 App 的偏好里，离屏幕右边多远）
  static func positionKey(_ autosave: String) -> String {
    "NSStatusItem Preferred Position \(autosave)"
  }

  /// 自家图标：画着的小箭头（Kitty 图标上那一块，或单独的那一项）。小箭头关着时不护——用户可以有意把 Kitty 图标拖进收起那段、
  /// 靠悬停或快捷键展开（2026-12-17 审查）
  private func controlFrame() -> NSRect? { chevronFrame() }

  /// 第一次摆线时按谁摆：小箭头，没有就 Kitty 图标
  private func anchorFrame() -> NSRect? { chevronFrame() ?? kittyFrame() }

  /// 15–26：自家图标此刻在某条线左边（一撑开就被推出屏幕）
  private var controlBehind: Bool {
    MenuBarSections.controlBehind(
      lines: dividers.lineFrames, control: controlFrame(), screens: NSScreen.screens.map(\.frame))
  }

  /// 自家图标此刻报着另一块屏上的位置，和线比不出左右
  private var controlElsewhere: Bool {
    controlFrame().map {
      MenuBarSections.isElsewhere(
        $0, from: dividers.lineFrames, screens: NSScreen.screens.map(\.frame))
    } ?? false
  }

  /// 每秒核对时连着两秒看到挡着（watchTick 记的）
  private var behindConfirmed: Bool { behindTicks >= 2 }

  /// 单独的小箭头记位置用的名字
  static let chevronName = "kitty.menuBarTidy.chevron"

  /// 第一次添加：按自家图标此刻的左沿写好竖线的位置（已经建着的先拿掉，install 时按新位置重建）；量不到 false、什么都不动
  private func seedDividers() -> Bool {
    let standard = UserDefaults.standard
    let anchorFrame = anchorFrame()
    let stored = (chevron?.autosaveName ?? kittyAutosaveName()).flatMap {
      standard.object(forKey: Self.positionKey($0)) as? Double
    }
    let screenMaxX = anchorFrame.flatMap { frame in
      NSScreen.screens.first { $0.frame.intersects(frame) }?.frame.maxX
    }
    guard
      let anchor = MenuBarSections.anchorPosition(
        stored: stored, frame: anchorFrame, screenMaxX: screenMaxX ?? 0)
    else { return false }
    dividers.remove()
    standard.set(anchor + 1, forKey: Self.positionKey(MenuBarDividers.hiddenName))
    standard.removeObject(forKey: Self.positionKey(MenuBarDividers.alwaysName))
    return true
  }

  /// 重摆挡着自家图标的那一样（2026-12-17 审查：原来两条线一起按图标重写，「始终隐藏」那段会整段并进收起、单独的小箭头在最左时
  /// 线也被挪到最左）。单独的小箭头被挤到了线左边：把它摆回最右（位置 0 重建），线不动。不然只挪跑到右边的那条线，另一条
  /// 照原来记的位置建回去（MenuBarSections.reseated）。做了什么 true
  private func reseat() -> Bool {
    guard let control = controlFrame() else { return false }
    let standard = UserDefaults.standard
    if let item = chevron, item.isVisible {
      NSStatusBar.system.removeStatusItem(item)
      chevron = nil
      standard.set(0, forKey: Self.positionKey(Self.chevronName))
      applyChevron()
      return true
    }
    guard
      let screenMaxX = NSScreen.screens.first(where: { $0.frame.intersects(control) })?.frame.maxX,
      let anchor = MenuBarSections.anchorPosition(
        stored: nil, frame: control, screenMaxX: screenMaxX)
    else { return false }
    let hiddenKey = Self.positionKey(MenuBarDividers.hiddenName)
    let alwaysKey = Self.positionKey(MenuBarDividers.alwaysName)
    let screens = NSScreen.screens.map(\.frame)
    let hiddenBehind = MenuBarSections.controlBehind(
      lines: [dividers.hiddenFrame].compactMap(\.self), control: control, screens: screens)
    let alwaysBehind = MenuBarSections.controlBehind(
      lines: [dividers.alwaysFrame].compactMap(\.self), control: control, screens: screens)
    // 先拿掉再读：拿掉时才按角色把位置写回各自的名下
    dividers.remove()
    let next = MenuBarSections.reseated(
      hidden: standard.object(forKey: hiddenKey) as? Double,
      always: standard.object(forKey: alwaysKey) as? Double, anchor: anchor,
      hiddenBehind: hiddenBehind, alwaysBehind: alwaysBehind)
    if let hidden = next.hidden { standard.set(hidden, forKey: hiddenKey) }
    if let always = next.always { standard.set(always, forKey: alwaysKey) }
    dividers.install(always: alwaysHiddenOn)
    return true
  }

  /// 15–26：两条线左右反了就对调角色（MenuBarDividers.settleOrder），按现在的状态重画、重撑，等图标滑到位再重读谁在哪段
  private func settleDividers() {
    crossedTicks = 0
    guard dividers.settleOrder() else { return }
    Log.menuBarTidy.info("两条分隔线左右反了，对调")
    applyDividers()
    scan()
  }

  /// 15–26 两条线该多宽。自家图标确认落在线左边时一条都不撑（不然一收起连它一起推出屏幕、再也点不开），先把线摆回去（A1）。
  /// 演示模式开着、全露出来会露出要藏的 App 时不撑开也不重摆（隐私优先），等它关了再说
  private func applyDividers() {
    let wanted = block == nil ? state : .expandedAll
    introduce()
    guard behindConfirmed, wanted != .expandedAll else { return dividers.apply(wanted) }
    if isPresenting, exposesSensitive(.expandedAll) { return dividers.apply(wanted) }
    dividers.apply(.expandedAll)
    repairDividers()
  }

  /// 15–26：线跑到了自家图标右边。等线缩回，重摆挡着的那一样（reseat）；还不对就保持全部露着、不再自动重摆（不然每次重建整排
  /// 图标都跳），刘海岛说一次，带「帮我挪」（点了才发合成的 ⌘ 拖：自己动手会打扰正在用电脑的人）；用户自己 ⌘ 拖过、换屏、醒来后
  /// 再给一次机会。用户按着鼠标、⌘（正在拖）和自家在借位时不动；一分钟最多重摆一次。全露着等满 8 秒还挡着才重摆：睡醒、换屏后
  /// 头几秒报的位置常是错的，过一会儿自己就对了（别家 26 上的日志），急着重摆反而把用户排好的线挪走
  private func repairDividers() {
    guard repairTask == nil, !reseatFailed, behindTicks >= 8,
      Date.now.timeIntervalSince(repairedAt) > 60,
      NSEvent.pressedMouseButtons == 0, !NSEvent.modifierFlags.contains(.command),
      !movingIcon, lent == nil, returning == nil
    else { return }
    repairedAt = .now
    repairTask = Task { [weak self] in
      try? await Task.sleep(for: .milliseconds(300))
      guard let self else { return }
      defer { repairTask = nil }
      guard isRunning, Self.usesDividers else { return }
      if controlBehind {
        Log.menuBarTidy.info("分隔线在自家图标右边，重摆")
        if reseat() {
          dividers.apply(.expandedAll)
          await settled()
          guard isRunning else { return }
          scan()
        }
      }
      guard controlBehind else {
        // 重摆好了，或线缩回后看不出挡着了（系统自己挪回去了）：照原来的状态收回去
        behindTicks = 0
        applyDividers()
        return
      }
      Log.menuBarTidy.warning("重摆后分隔线还在自家图标右边")
      reseatFailed = true
      guard !repairAnnounced else { return }
      repairAnnounced = true
      island?.show(
        "竖线跑到了小箭头右边", detail: "收起会把小箭头一起藏起来，先全部露着", tone: .warning, symbol: Self.symbol,
        actions: [Island.Action("帮我挪") { [weak self] in self?.dragDividersBack() }])
    }
  }

  /// 刘海岛上点了「帮我挪」：照借位的办法发合成的 ⌘ 拖，把竖线、再把双线挪到自家图标左边；成了按原来的状态收，不成说怎么自己拖
  private func dragDividersBack() {
    guard isRunning, Self.usesDividers, repairTask == nil else { return }
    repairTask = Task { [weak self] in
      guard let self else { return }
      defer { repairTask = nil }
      if controlBehind, let control = controlFrame(),
        let strip = MenuBarItems.strip(at: NSPoint(x: control.midX, y: control.midY)),
        let own = ownWindow(id: nil, frame: control, in: windows(strip, all: true))
          ?? windows(strip, all: true).first(where: {
            $0.pid == getpid() && !dividers.ids.contains($0.id) && $0.frame.minX <= control.midX
              && control.midX <= $0.frame.maxX
          })
      {
        var neighbor = own
        for (id, frame) in [
          (dividers.hiddenID, dividers.hiddenFrame), (dividers.alwaysID, dividers.alwaysFrame),
        ] {
          guard isRunning, let line = ownWindow(id: id, frame: frame, in: windows(strip, all: true))
          else { break }
          if line.frame.maxX > neighbor.frame.minX + 1 {
            guard await MenuBarMover.move(line, to: .leftOf, of: neighbor) else { break }
          }
          neighbor = windows(strip, all: true).first { $0.id == line.id } ?? line
        }
      }
      guard isRunning else { return }
      if controlBehind {
        island?.show(
          "挪不动竖线", detail: "按住 ⌘ 把竖线（|）拖到 Kitty 图标左边", tone: .warning, symbol: Self.symbol)
      } else {
        behindTicks = 0
        reseatFailed = false
        applyDividers()
        scan()
      }
    }
  }

  /// 按住 ⌘ 在菜单栏上按下（照 Ice：⌘ 拖的时候各段都露出来）：先记下按在哪个 App 的图标上（27：松手后看它落在 Kitty 图标哪边），
  /// 再全部露出来。点在空白处、自己的图标上也露（Ice 一样）
  private func commandDragBegan(at point: CGPoint) {
    guard isRunning, block == nil, !movingIcon, returning == nil else { return }
    dragTask?.cancel()
    dragEndTask?.cancel()
    dragged = nil
    dragging = true
    // 拖的正是借出来的那个：拖走了就是用户摆的，不再挪回原处（returnLent）
    if let id = lent?.window.id, let frame = MenuBarMover.frame(of: id), frame.contains(point) {
      draggedLoan = frame
    }
    dragTask = Task { [weak self] in
      guard let self else { return }
      if !Self.usesDividers {
        let drawn = await drawnItems()
        guard !Task.isCancelled else { return }
        if let pid = drawn.first(where: { !$0.system && $0.frame.contains(point) })?.pid,
          let bundle = NSRunningApplication(processIdentifier: pid)?.bundleIdentifier,
          bundle != ownBundle, let left = leftOfKitty(pid, in: drawn)
        {
          dragged = (bundle, left)
        }
      }
      expandForNow()
    }
  }

  /// 27：这个 App 的图标是不是都在 Kitty 图标左边（只看 Kitty 那条菜单栏）；量不到、那条上没有它 nil
  private func leftOfKitty(_ pid: pid_t, in drawn: [MenuBarItems.Drawn]) -> Bool? {
    guard let kitty = kittyFrame(), kitty.width > 0,
      let strip = MenuBarItems.strip(at: CGPoint(x: kitty.midX, y: kitty.midY))
    else { return nil }
    let frames = drawn.filter { $0.pid == pid && strip.intersects($0.frame) }.map(\.frame)
    return frames.isEmpty ? nil : MenuBarSections.isLeft(frames, of: kitty.minX)
  }

  /// 松手：27 上那个 App 的图标落在 Kitty 图标左边 = 收起、右边 = 常显（同设置里改，岛上说一声）；15–26 图标归哪段看位置，重读一遍
  private func commandDragEnded() {
    guard isRunning else { return }
    reseatFailed = false
    let began = dragTask
    dragEndTask?.cancel()
    dragging = true
    dragEndTask = Task { [weak self] in
      await began?.value
      // 等系统菜单栏放好（26 上旁边的要滑约半秒）
      try? await Task.sleep(for: .milliseconds(700))
      guard !Task.isCancelled, let self, isRunning else { return }
      dragging = false
      // 拖的可能是单独的小箭头：拖出菜单栏了就放回来
      applyChevron()
      if Self.usesDividers {
        // 拖之前量的不算数了：马上重量（正拖着图标，不会是在注销），没量成就用系统刚替它存的
        dividers.spots = nil
        kittySpot = nil
        exitedAt = .now - .seconds(60)
        // 拖的可能就是线：拖过了另一条就换角色，拖出菜单栏了就放回来
        if !movingIcon {
          dividers.restoreRemoved()
          settleDividers()
        }
        learnsPlaces = true
        return scan()
      }
      guard let (bundle, wasLeft) = dragged else { return }
      dragged = nil
      guard
        let pid = NSRunningApplication.runningApplications(withBundleIdentifier: bundle).first?
          .processIdentifier
      else { return }
      let kitty = kittyFrame()
      let drawn = await drawnItems()
      guard !Task.isCancelled, isRunning, kittyFrame() == kitty,
        let isLeft = leftOfKitty(pid, in: drawn),
        let next = MenuBarSections.dropped(
          wasLeft: wasLeft, isLeft: isLeft,
          current: MenuBarSections.section(of: bundle, in: sections))
      else { return }
      let previous = MenuBarSections.section(of: bundle, in: sections)
      setSection(next, for: bundle)
      let name = apps.first { $0.bundleID == bundle }.map(MenuBarTidyTab.displayName) ?? bundle
      // 先给不可选的值：三目直接写进可选参数只抽得到第一个分支（TRANSLATION.md）
      let detail: LocalizedStringResource =
        next == .shown ? "拖到 Kitty 图标左边就收起" : "点 Kitty 图标左边的小箭头露出来；拖回右边一直显示"
      island?.show(
        next == .shown ? "「\(name)」一直显示" : "「\(name)」收起来了", detail: detail, tone: .info,
        symbol: Self.symbol,
        actions: [
          Island.Action("撤销") { [weak self] in self?.setSection(previous, for: bundle) }
        ])
    }
  }

  /// 新启动的 App 过一会儿（图标要等它建好）看它有没有图标
  /// again：刚刚才开过、又重启的，或者多起了一个进程：不为它露、不替它挪
  private func noticeLaunch(of candidate: MenuBarItems.Candidate, again: Bool) {
    let bundle = candidate.bundleID
    guard bundle != ownBundle else { return }
    // 15–26 分段只体现在位置上，见过没有照记着的位置看
    let known =
      (Self.usesDividers ? MenuBarSections.list(from: places) : sections)[bundle] != nil
    launchTasks[candidate.pid]?.cancel()
    launchTasks[candidate.pid] = Task { [weak self] in
      defer { if !Task.isCancelled { self?.launchTasks[candidate.pid] = nil } }
      // 起得慢的 App 2 秒时图标还没建好、15–26 上还没摆上菜单栏：过 4 秒、8 秒再各看一次；登录、同步完才出图标的，
      // 半分钟、两分钟再看（Hidden Bar #612）
      var found: [MenuBarItems.App] = []
      var late = false
      for wait in [2, 4, 8, 30, 120]
      where found.isEmpty
        || (Self.usesDividers && wait <= 8
          && !found.flatMap(\.frames).contains(where: MenuBarSections.isPlaced))
      {
        try? await Task.sleep(for: .seconds(wait))
        guard !Task.isCancelled, let self,
          NSRunningApplication(processIdentifier: candidate.pid)?.bundleIdentifier == bundle
        else { return }
        late = wait > 8
        found = await readIcons([candidate]).found
        if !again || atLogin, found.flatMap(\.frames).isEmpty, await letBuild(candidate, at: wait) {
          found = await readIcons([candidate]).found
        }
      }
      guard !Task.isCancelled, let self, isRunning, let app = found.first, processes.contains(app),
        !apps.contains(where: { $0.bundleID == bundle && $0.pid != app.pid })
      else { return }
      if Self.usesDividers {
        guard lent == nil, returning == nil, !movingIcon else { return }
        recordPositions(found)
      }
      adopt(processes.current(found + apps))
      refreshPanel()
      // 第一次添加还没照位置排好（27）：等 scan 那一轮一起排
      if Self.usesDividers || defaults.bool(forKey: Prefs.menuBarTidyLaidOut) {
        place(found, firstScan: sections.isEmpty)
      }
      guard !again else { return }
      if Self.usesDividers, await returnStrays(of: app) { return }
      // 15–26 只能整段露：过了这么久才出来的不为它展开；早就收着的那些也不为它展开——每开一个收起的 App，整排都露 8 秒，晃眼
      if !known, !Self.usesDividers || !late { revealBriefly(bundle, known: false, found: found) }
    }
  }

  /// 27：这次开机还没露过面的图标，收着时系统可能不建。放行了它自己、过 6 秒还没有的，整个放开一下（单独放行够不够，两家的说法
  /// 不一样：dimble #190、#204 要整个放开，SmartHiddenBar #22 说放行后两秒内就摆上）。没人在用菜单栏时放开，建好了就收回，最多
  /// 一秒半。没授权时看不出有没有，不放。
  /// 名单里该露着的、刚打开先露一下的，每次打开后 6 秒、14 秒各试一次（起得慢的那时才建）；没见过的只为只住在菜单栏的 App 试一次——
  /// 分不清是没有图标还是没建，不能每开一个 App 都把收起的闪出来。不在「应用程序」里的都不试：放开时出来，一收起系统又把它藏了
  /// （2026-12-25 本机 27.3），白闪
  private func letBuild(_ candidate: MenuBarItems.Candidate, at wait: Int) async -> Bool {
    let bundle = candidate.bundleID
    guard !Self.usesDividers, !usesSystemSwitch, !bundle.hasPrefix("com.apple."),
      Permissions.isAccessibilityTrusted
    else { return false }
    let known = sections[bundle] != nil
    // 用户自己在系统设置里关掉的，放开也没有
    guard
      let attempt = MenuBarSections.buildAttempt(
        bundle, pid: candidate.pid, wait: wait, known: known),
      !buildTried.contains(attempt), !MenuBarSystemSwitch.isOff(bundle),
      MenuBarSections.isInApplications(candidate.path)
    else { return false }
    // 该露着、却没露面的才放开：「刚打开先露一下」到点了的不为它闪
    func isDue() -> Bool { !known || briefly[bundle] != nil || effectiveSections[bundle] == .shown }
    if !known {
      guard candidate.path.components(separatedBy: ".app").count == 2,
        NSRunningApplication(processIdentifier: candidate.pid)?.activationPolicy == .accessory
      else { return false }
    } else {
      guard isDue() else { return false }
    }
    func isFree() -> Bool { canCollapse && panel.panel?.isVisible != true }
    for _ in 0..<10 where !Task.isCancelled && !isFree() {
      try? await Task.sleep(for: .seconds(1))
    }
    guard !Task.isCancelled, isRunning, isDue(), isFree(), assertion != nil, !suspended,
      !isPresenting, !isRevealing, operation == nil
    else { return false }
    buildTried.insert(attempt)
    noteWindows()
    building.insert(candidate.pid)
    apply()
    var built = false
    for _ in 0..<15 where !built && !Task.isCancelled {
      try? await Task.sleep(for: .milliseconds(100))
      built = await drawnItems().contains { $0.pid == candidate.pid }
    }
    if built, known { buildTried.remove(attempt) }
    // 正好有人去点闪出来的图标：点完再收
    while !Task.isCancelled, isBarInUse {
      try? await Task.sleep(for: .milliseconds(250))
    }
    building.remove(candidate.pid)
    apply()
    Log.menuBarTidy.info("放开一下让系统建 \(bundle) 的图标：\(built ? "有了" : "没有")")
    return built
  }

  /// 没在名单里的 App 写进去（或者问一句）。15–26 上图标归哪段看位置，不记名单、不问
  private func place(_ found: [MenuBarItems.App], firstScan: Bool) {
    guard !Self.usesDividers else { return }
    let rule =
      MenuBarSections.NewApps(rawValue: defaults.string(forKey: Prefs.menuBarTidyNewApps) ?? "")
      ?? .shown
    var next = sections
    for app in found where next[app.bundleID] == nil {
      if let section = MenuBarSections.placement(rule: rule, firstScan: firstScan) {
        next[app.bundleID] = section
      } else if !asked.contains(app.bundleID) {
        asked.insert(app.bundleID)
        ask(about: app)
      }
    }
    if next != sections { save(next) }
  }

  /// 「新出现的图标：问我」：岛上问收不收
  private func ask(about app: MenuBarItems.App) {
    let bundle = app.bundleID
    island?.show(
      "「\(app.name)」在菜单栏上加了图标", detail: "要收起来吗？", tone: .info, symbol: Self.symbol,
      actions: [
        Island.Action(
          LocalizedStringResource(
            "menuBarTidy.ask.hide", defaultValue: "收起", comment: "刘海岛上问新图标收不收：收起")
        ) {
          [weak self] in self?.setSection(.hidden, for: bundle)
        },
        Island.Action("一直显示") { [weak self] in self?.setSection(.shown, for: bundle) },
      ])
  }

  // MARK: - 面板（第 3 批）

  /// 27 上系统菜单栏此刻画着的图标（主线程外读，第一次约 0.24 s）
  private func drawnItems() async -> [MenuBarItems.Drawn] {
    await MenuBarItems.drawnItems(
      agent: NSRunningApplication.runningApplications(
        withBundleIdentifier: "com.apple.MenuBarAgent"
      )
      .first?.processIdentifier)
  }

  /// 快捷键「打开收起的图标」、菜单、启动器：开着就收，没开就照设置的位置开
  func togglePanel() { togglePanel(by: .elsewhere) }

  /// 所有打开面板的都走这里：开着就收，没开就开在 MenuBarSections.panelSpot 说的地方
  private func togglePanel(
    by opener: MenuBarSections.PanelOpener, pointer: NSPoint = NSEvent.mouseLocation,
    scope: MenuBarSections.Scope = .normal, makingKey: Bool = true
  ) {
    if let open = panel.panel, open.isVisible { return open.dismiss() }
    guard isRunning, explainBlock() else { return }
    let place =
      MenuBarSections.PanelPlace(
        rawValue: defaults.string(forKey: Prefs.menuBarTidyPanelPlace) ?? "")
      ?? .chevron
    var icon: NSRect?
    var anchor: NSPoint?
    switch MenuBarSections.panelSpot(
      place, by: opener,
      icon: MenuBarSections.panelAnchor(
        chevron: chevronFrame(), kitty: kittyFrame(), lines: dividers.lineFrames),
      pointer: pointer, screen: NSScreen.containing(pointer)?.frame)
    {
    case .below(let frame): icon = frame
    case .near(let point): anchor = point
    case .top: break
    }
    let point = icon.map { NSPoint(x: $0.midX, y: $0.midY) } ?? pointer
    panelModel.availableWidth = (NSScreen.containing(point)?.visibleFrame.width ?? 640) - 16
    panelModel.scope = scope
    panelModel.selection = nil
    panelModel.query = nil
    panelModel.results = []
    scan()  // 先标成读取中，第一次开面板时不闪过「没有收起的图标」。
    fillPanel()
    let shown = panel.open()
    shown.fitMenuBarPanel(panelModel.size)
    shown.present(
      makingKey: makingKey, anchor: anchor, atTop: icon == nil && anchor == nil, below: icon)
  }

  private func makePanel() -> OverlayPanel {
    panelModel.onOpen = { [unowned self] item, showMenu in
      open(item, showMenu: showMenu, scope: panelModel.scope)
    }
    panelModel.onSwitch = { [unowned self] in
      panelModel.scope = panelModel.scope == .normal ? .alwaysHidden : .normal
      panelModel.selection = nil
      refreshPanel()
    }
    panelModel.onManage = { [unowned self] item, point in
      showManagement(for: item, at: point)
    }
    panelModel.onSettings = { [unowned self] in
      panel.panel?.hide()
      if panelModel.emptyState == .needsAccess {
        Permissions.openAccessibilitySettings()
      } else {
        openSettings()
      }
    }
    panelModel.search = { [unowned self] in searchRows($0, limit: 8, scope: panelModel.scope) }
    panelModel.onRun = { [unowned self] target in
      open(target: target, scope: panelModel.scope)
    }
    panelModel.onResize = { [unowned self] in
      panel.panel?.fitMenuBarPanel(panelModel.size)
    }
    let made = OverlayPanel(
      size: panelModel.size, firstMouse: true,
      autoHide: .clickOutside, isPinned: { false }, content: MenuBarPanelView(model: panelModel))
    made.onHide = { [unowned self] in panelClosedAt = CACurrentMediaTime() }
    return made
  }

  private func refreshPanel() {
    guard let open = panel.panel, open.isVisible else { return }
    fillPanel()
    open.fitMenuBarPanel(panelModel.size)
  }

  /// 视图、搜索缓存和执行入口都按同一份归属判定。15–26 只用扫描那一刻的分段，避免拿收起前的框和收起后的线比。
  struct Icon: Equatable {
    let id: String
    let bundle: String
    let index: Int
    let pid: pid_t
    let name: String
    let section: MenuBarSections.Section
    let notched: Bool
    let count: Int
    var extra: MenuBarItems.Extra?
    /// 系统菜单的辅助功能标识：27 上按它在画着的格子里找（系统菜单栏进程名下好几格，序号对不上）
    var identifier: String?
    var label: String { extra?.name ?? (count > 1 ? "\(name) \(index + 1)" : name) }
    /// 单独收的系统图标（Wi‑Fi、电池……），名单里记成 com.apple.menuextra.…
    var isSystemItem: Bool { MenuBarSections.systemNumber(bundle: bundle) != nil }
  }

  /// 15–26：扫描那一刻每个图标在哪段（iconKey → 段）
  @ObservationIgnored private var scannedSections: [String: MenuBarSections.Section] = [:]
  /// 设置页的三排照它摆：扫描读到的，刚拖过去、还没挪完的先摆在要去的那一排（placing）——挪和重读要一两秒，等它们的话格子会弹回
  /// 原来那排、消失一下再过来。截图自检直接摆
  var tileSections: [String: MenuBarSections.Section] = [:]
  @ObservationIgnored private var placing: [String: MenuBarSections.Section] = [:]
  /// 27：放出来也没有图标的进程（在它自己的设置里关掉了）：不再照名单补一格（MenuBarItems.recover）
  @ObservationIgnored private var iconless: Set<pid_t> = []
  /// 上一次读的时候线还没摆上菜单栏：那时认的段不作数，摆上了重读（watchTick）
  @ObservationIgnored private var readEarly = false

  private func recordPositions(_ found: [MenuBarItems.App]) {
    if !dividers.isPlaced { readEarly = true }
    // 线一直没摆上菜单栏（图标太多放不下、系统设置里把 Kitty 关了）：它什么都没收着，都是露着的
    let unlined = dividers.hiddenFrame == nil
    for app in found {
      for (index, frame) in app.frames.enumerated() {
        let key = MenuBarSections.iconKey(app.bundleID, index)
        scannedSections[key] =
          unlined && MenuBarSections.isPlaced(frame)
          // 还没摆上菜单栏、量不出在哪段的：先照记住的那一段列着，别从面板里没了
          ? .shown : dividers.section(of: frame) ?? places[placeKey(app, index)]
      }
    }
    tileSections = scannedSections.merging(placing) { $1 }
  }

  /// 设置页、面板、搜索看的那份 apps：27 用白名单收时，系统菜单栏进程名下能单独收的系统图标（Wi‑Fi、电池……）拆成各自一格
  /// （MenuBarSections.separatingSystemItems，2026-12-21 用户「把 Wi‑Fi、电池做成能拖进收起吧」）；系统开关只认 App，用它时
  /// 不拆、照旧固定。15–26 一个图标一格，本来就能挪
  var listed: [MenuBarItems.App] {
    guard !Self.usesDividers, !usesSystemSwitch else { return apps }
    let hidden = sections.filter {
      $0.value != .shown && MenuBarSections.systemNumber(bundle: $0.key) != nil
    }
    return MenuBarSections.separatingSystemItems(
      apps, hidden: hidden.keys.sorted(), host: Self.agentPID())
  }

  private func icons() -> [Icon] {
    let effective = effectiveSections
    let notches = Self.usesDividers ? MenuBarItems.notchesInAXSpace(toEdge: true) : []
    var icons: [Icon] = []
    for app in listed
    where app.bundleID != ownBundle && !conceals(app.bundleID) {
      for index in 0..<app.count {
        let id = MenuBarSections.iconKey(app.bundleID, index)
        let section =
          Self.usesDividers
          ? scannedSections[id] : MenuBarSections.section(of: app.bundleID, in: effective)
        guard var section else { continue }
        if !alwaysHiddenOn && section == .alwaysHidden { section = .hidden }
        let notched =
          Self.usesDividers && section == .shown && app.frames.indices.contains(index)
          && MenuBarSections.coveredByNotch([app.frames[index]], notches: notches)
        icons.append(
          Icon(
            id: id, bundle: app.bundleID, index: index, pid: app.pid,
            name: MenuBarTidyTab.displayName(app), section: section, notched: notched,
            count: app.count, extra: app.extras[index], identifier: app.identifiers[index]))
      }
    }
    // 设置页里排过的顺序（收起 / 始终隐藏那两排）：面板、搜索、刘海岛那一排都照它
    return MenuBarSections.ordered(
      icons, by: MenuBarSections.decodeOrder(defaults.string(forKey: Prefs.menuBarTidyOrder) ?? "")
    ) { ($0.bundle, $0.index) }
  }

  private func fillPanel() {
    let trusted = Permissions.isAccessibilityTrusted
    let available = trusted ? icons() : []
    panelModel.remembersMenus = defaults.bool(forKey: Prefs.menuBarTidyRemembersMenus)
    panelModel.emptyState =
      !trusted ? .needsAccess : isScanning && apps.isEmpty ? .loading : .noItems
    if !trusted {
      panelModel.query = nil
      panelModel.results = []
      panelModel.scope = .normal
    }
    if !alwaysHiddenOn { panelModel.scope = .normal }
    panelModel.compact = !defaults.bool(forKey: Prefs.menuBarTidyGrid)
    panelModel.canSwitch =
      panelModel.scope == .alwaysHidden || available.contains { $0.section == .alwaysHidden }
    panelModel.groups = panelGroups(available, scope: panelModel.scope)
    panelModel.refreshSearch()
    if let selection = panelModel.selection,
      !panelModel.flat.contains(where: { $0.id == selection })
    {
      panelModel.selection = nil
    }
  }

  private func panelGroups(_ available: [Icon], scope: MenuBarSections.Scope) -> [MenuBarPanelModel
    .Group]
  {
    let groups = MenuBarSections.decodeGroups(
      defaults.string(forKey: Prefs.menuBarTidyGroups) ?? "")
    let entries = available.map { (id: $0.id, bundle: $0.bundle, section: $0.section) }
    let byID = Dictionary(available.map { ($0.id, $0) }, uniquingKeysWith: { first, _ in first })
    let notched = available.filter { scope == .normal && $0.notched }.map(\.id)
    // id 分开自己起的名字和三种段（起的名字可能正好叫「收起」）
    var built = MenuBarSections.panelGroups(entries, groups: groups, scope: scope).map { group in
      if let name = group.name { return (id: "custom:\(name)", title: name, ids: group.items) }
      return group.section == .alwaysHidden
        ? (id: "section:always", title: String(localized: "始终隐藏"), ids: group.items)
        : (
          id: "section:hidden", title: String(localized: MenuBarTidyTab.hiddenTitle),
          ids: group.items
        )
    }
    if !notched.isEmpty {
      built.append((id: "section:notch", title: String(localized: "被刘海挡住的"), ids: notched))
    }
    let hints = MenuBarSections.hints(for: built.flatMap(\.ids).map { byID[$0]?.label ?? "" })
    var hintIndex = 0
    return built.map { id, title, ids in
      MenuBarPanelModel.Group(
        id: id, title: title,
        items: ids.compactMap { id in
          defer { hintIndex += 1 }
          guard let icon = byID[id] else { return nil }
          return MenuBarPanelModel.Item(
            id: id, bundleID: icon.bundle, index: icon.index,
            name: icon.label, hint: hints[hintIndex], extra: icon.extra)
        })
    }
  }

  /// 打开和归类共用一个队列。下一次等上一趟收尾；过期的请求不再投递点击。keeps：后面又来了新的也照样做（接连拖几个图标）
  private func enqueue(keeps: Bool = false, _ run: @escaping (Int) async -> Void) {
    let previous = operation
    operationID += 1
    let id = operationID
    operation = Task { [weak self] in
      await previous?.value
      guard let self, keeps ? isRunning && !Task.isCancelled : current(id) else { return }
      await run(id)
      if operationID == id { operation = nil }
    }
  }

  /// 正在开一个、还没点着。排着队就被取消的那一趟不会自己清 opening，看编号
  private var isOpening: Bool { operation != nil && opening?.id == operationID }

  private func current(_ id: Int) -> Bool {
    isRunning && id == operationID && !Task.isCancelled
  }

  private func permits(_ icon: Icon, _ scope: MenuBarSections.Scope) -> Bool {
    guard Permissions.isAccessibilityTrusted, let live = icons().first(where: { $0.id == icon.id }),
      live.pid == icon.pid,
      live.count == icon.count, live.extra == icon.extra,
      scope.includes(live.section, notched: live.notched),
      let owner = NSRunningApplication(processIdentifier: live.pid)?.bundleIdentifier,
      owner == live.bundle || (live.isSystemItem && MenuBarSections.systemHosts.contains(owner))
    else { return false }
    return true
  }

  private func open(
    _ item: MenuBarPanelModel.Item, showMenu: Bool,
    scope: MenuBarSections.Scope = .normal, path: [String]? = nil
  ) {
    let pointer =
      panel.panel.flatMap { $0.isVisible ? NSPoint(x: $0.frame.midX, y: $0.frame.midY) : nil }
      ?? NSEvent.mouseLocation
    panel.panel?.hide()
    guard let icon = icons().first(where: { $0.id == item.id }), icon.extra == item.extra,
      permits(icon, scope)
    else {
      return
    }
    // 图标出来要等一会儿，等不及又点了同一个：接着等那一趟，从头再来只会更慢
    let request = ([icon.id, "\(showMenu)"] + (path ?? [])).joined(separator: "\n")
    if isOpening, opening?.request == request { return }
    enqueue { [weak self] id in
      guard let self, permits(icon, scope),
        path.map({ canRemember(icon.bundle) && menus[icon.id]?.contains($0) == true }) ?? true
      else { return }
      // 一秒还没点着的说一声，不然像没点到
      let slow = Task { [weak self] in
        try? await Task.sleep(for: .seconds(1))
        // 这一会儿又点了别的：不说前一个
        guard let self, current(id) else { return }
        island?.show("正在打开「\(item.name)」", tone: .info, symbol: Self.symbol)
      }
      defer {
        slow.cancel()
        if opening?.id == id { opening = nil }
      }
      // 菜单栏没画着（自动隐藏、全屏）时先放下来：图标在它上面才点得到
      let bar = await MenuBarItems.showBar(at: pointer)
      defer { MenuBarItems.putBack(bar.nudge) }
      guard bar.shown else {
        island?.show(
          "菜单栏没出来，点不开它", detail: "把指针移到屏幕顶上，菜单栏出来了再点", tone: .warning, symbol: Self.symbol)
        return
      }
      let pid = icon.pid
      var spot: CGRect?
      var index = icon.index
      unread = false
      if Self.usesDividers {
        // 上一次点的就是它、还没收回去：原地再点，不还了再借
        var landing = await stillOut(icon, operation: id)
        if landing != nil {
          // 等松手的那一会儿别把它收走；点完、没点成都会重新安排
          lentWait?.cancel()
          lentWait = nil
        } else {
          await finishPrevious()
          // 上一个刚还回去、那一段刚收回：图标还在滑，这时读的位置认不准是哪一段
          await settled()
          guard current(id), permits(icon, scope) else { return }
          movingIcon = true
          landing = await prepareLegacy(icon, at: pointer, scope: scope, operation: id)
          movingIcon = false
        }
        spot = landing?.frame
        index = landing?.index ?? index
      } else {
        let drawn = await drawnItems()
        guard current(id), permits(icon, scope) else { return }
        // 系统菜单按辅助功能标识认（几个系统图标同一个进程）；单独收的系统图标没画着时同样先放出来
        let key = MenuBarSections.extraKey(icon.identifier)
        let isDrawn =
          key.map { key in drawn.contains { MenuBarSections.extraKey($0.identifier) == key } }
          ?? drawn.contains(where: { $0.pid == pid })
        // 上一次放开还没收回，或刚从系统图标移到面板时，不能把整排留到菜单关掉。
        if suspended || isRevealing || !building.isEmpty || !isDrawn {
          resumeTask?.cancel()
          suspended = false
          revealWait?.cancel()
          releasedForClick = false
          revealing = [icon.bundle]
          apply()
        }
        // 单屏、多屏都只点用户这块屏上连续两次看到的同一格，不能退到另一块屏的 AXPress。
        var last: CGRect?
        for attempt in 0..<40 {
          guard current(id), let strip = MenuBarItems.strip(at: pointer) else { break }
          // 放出来了还是点不到：菜单栏满了、被系统收进「«」的，替用户点开它（多看几次：图标回来得慢的、整排放开后才挤满的，
          // 「«」后来才有）；还不行的（不在「应用程序」里、收着时重开过的，单独放行它没有用）先整个放开。用完都收回去（clearReveal）
          if attempt > 0, attempt % 10 == 0,
            await MenuBarItems.pressOverflow(agent: Self.agentPID(), on: strip, opening: true)
          {
            overflowOpened = strip
          }
          if attempt == 20, !usesSystemSwitch, wanted.holds {
            releasedForClick = true
            apply()
          }
          let drawn = await drawnItems()
          let slot =
            key.map {
              MenuBarSections.systemSlot(
                $0, in: drawn.map { (identifier: $0.identifier, frame: $0.frame) }, strip: strip,
                notches: MenuBarItems.notchesInAXSpace())
            }
            ?? MenuBarSections.visibleSlot(
              index: index, of: pid, in: drawn.map { (pid: $0.pid, frame: $0.frame) },
              strip: strip, notches: MenuBarItems.notchesInAXSpace(),
              // 照名单补的那一格不知道有几个图标（recover）：露出来几个都点最左边那个
              expectedCount: apps.first { $0.pid == pid }?.frames.isEmpty == true
                ? nil : icon.count)
          if MenuBarSections.settled(last, slot), MenuBarItems.strip(at: pointer) == strip {
            spot = slot
            break
          }
          last = slot
          try? await Task.sleep(for: .milliseconds(50))
        }
      }
      slow.cancel()
      // 手还按着（点得急，又按了一下）：混在一起会成了拖，最多等一秒；等完再核对这一趟还算不算数
      for _ in 0..<20 where spot != nil && NSEvent.pressedMouseButtons != 0 {
        try? await Task.sleep(for: .milliseconds(50))
      }
      guard let spot, current(id), permits(icon, scope) else {
        if lent != nil { await returnLent() }
        // 放出来等了这么久还是没有：它自己关了图标，拿掉
        let bare = await hasNoIcon(icon, at: pointer)
        // 等「«」那一下插件停了：也要点回去（apply 自己看在不在跑）
        if isRevealing {
          clearReveal()
          apply()
        }
        guard current(id), permits(icon, scope) else { return }
        // 用白名单收时也一样：用户自己在系统设置里关掉的（读不到那份文件就不说）
        if !Self.usesDividers, MenuBarSystemSwitch.isAvailable,
          MenuBarSystemSwitch.isOff(icon.bundle),
          !MenuBarSystemSwitch.ledger(defaults).contains(icon.bundle)
        {
          island?.show("「\(item.name)」在 系统设置 › 菜单栏 里是关着的", tone: .warning, symbol: Self.symbol)
        } else if Self.usesDividers, isPresenting,
          exposesSensitive(MenuBarSections.revealing(icon.section, from: state))
        {
          sayPresenting()
        } else if bare {
          iconless.insert(pid)
          apps.removeAll { $0.pid == pid }
          island?.show("「\(item.name)」现在没有菜单栏图标", tone: .info, symbol: Self.symbol)
        } else if unread {
          // 没读到它在哪，和放不下是两回事。重读一遍：图标的个数、次序变过的，下一次点就对了
          scan()
          island?.show(
            "没读到「\(item.name)」的图标", detail: "它可能正忙，再点一次试试", tone: .warning,
            symbol: Self.symbol)
        } else {
          sayNoRoom()
        }
        return
      }
      lastPress = (lent?.strip ?? MenuBarItems.strip(at: pointer)).map {
        Press(
          pid: pid, icon: spot, strip: $0, before: Set(MenuBarItems.windows(of: [pid]).keys))
      }
      var pressed = false
      // 单独收的系统图标在系统菜单栏进程里的序号和这里的对不上：一律点它画着的那一格
      if !showMenu && !icon.isSystemItem && activation(for: icon.bundle) == .accessibility {
        pressed = MenuBarItems.press(pid: pid, index: index, showMenu: false)
      } else {
        // 那一格上盖着别的窗口（软件画的刘海）：点下去点的是它，改成按一下图标；按不了再点
        let top = NSScreen.screens.first?.frame.maxY ?? 0
        if !icon.isSystemItem, MenuBarItems.isCovered(NSPoint(x: spot.midX, y: top - spot.midY)) {
          pressed = MenuBarItems.press(pid: pid, index: index, showMenu: showMenu)
        }
        if !pressed {
          pressed = await MenuBarItems.click(
            at: CGPoint(x: spot.midX, y: spot.midY), right: showMenu)
        }
      }
      // 点着了：再点同一个就是另一下（多半是要关掉它）
      if opening?.id == id { opening = nil }
      if lent != nil {
        returnLentWhenIdle()
      } else if isRunning, isRevealing {
        endRevealWhenIdle()
      }
      // 菜单栏是推着指针放下来的：菜单、弹窗开出来了指针才能走，不然菜单栏一收它们也跟着关
      if bar.nudge != nil {
        for _ in 0..<20 where !hasPopup { try? await Task.sleep(for: .milliseconds(50)) }
      }
      guard current(id), permits(icon, scope) else { return }
      guard pressed else {
        Log.menuBarTidy.error("menubar-tidy: 按不到图标")
        island?.show("按不到「\(item.name)」的图标", tone: .warning, symbol: Self.symbol)
        return
      }
      guard !showMenu else { return }
      let moved = MenuBarPanelModel.Item(
        id: item.id, bundleID: item.bundleID, index: index,
        name: item.name, hint: item.hint)
      await afterPress(
        moved, pid: pid, path: path, valid: { self.current(id) && self.permits(icon, scope) })
    }
    opening = (operationID, request)
  }

  /// 27：它自己答没有图标、菜单栏上也没画着它。菜单栏满了（有「«」，或 27.2 上挤到刘海边、放不下的整个不见）时看不出来，不算；
  /// 建得慢的多等一会儿；用系统开关时图标回来要好几秒，只认照名单补的那一格
  private func hasNoIcon(_ icon: Icon, at pointer: NSPoint) async -> Bool {
    guard !Self.usesDividers, !icon.isSystemItem, overflowOpened == nil,
      !usesSystemSwitch || apps.first(where: { $0.pid == icon.pid })?.frames.isEmpty == true,
      let candidate = MenuBarItems.candidates().first(where: { $0.pid == icon.pid })
    else { return false }
    for attempt in 0..<3 {
      if attempt > 0 { try? await Task.sleep(for: .milliseconds(400)) }
      let answered = await MenuBarItems.read([candidate]).empty
      let drawn = await drawnItems()
      guard !answered.isEmpty, let strip = MenuBarItems.strip(at: pointer), !drawn.isEmpty,
        !isFull(drawn, on: strip), !drawn.contains(where: { $0.pid == icon.pid })
      else { return false }
    }
    return true
  }

  private typealias Window = MenuBarSections.StatusWindow
  private typealias Landing = (frame: CGRect, index: Int)

  private func windows(_ strip: CGRect, all: Bool = false) -> [Window] {
    let top = NSScreen.screens.first?.frame.maxY ?? 0
    return MenuBarMover.statusWindows(
      in: strip, dividers: dividers.ids,
      lines: dividers.lineFrames.map { MenuBarSections.topLeft($0, top: top) },
      includingOffscreen: all)
  }

  /// 自家的一扇（线、Kitty 图标）在窗口列表里是哪扇：先按窗口号认；26 起菜单栏图标的窗口都记在控制中心名下，认不出时按它在屏幕上的
  /// 位置认（MenuBarSections.statusWindow）
  private func ownWindow(id: CGWindowID?, frame: NSRect?, in all: [Window]) -> Window? {
    if let id, let window = all.first(where: { $0.id == id }) { return window }
    guard let frame, let top = NSScreen.screens.first?.frame.maxY else { return nil }
    return MenuBarSections.statusWindow(
      of: getpid(), near: MenuBarSections.topLeft(frame, top: top), in: all)
  }

  /// 15–26 点开一个图标：先只借它一个（borrow，整排不动）；借不成就把它那一段露出来、在原处点，露出来还在刘海或菜单后面的
  /// 这时候再借一次；都不行收回原样，岛上说放不下。
  /// 只借一个在 26 上靠不住（窗口归控制中心，推出屏幕的那扇认不认得出、拖不拖得动都看系统），原来借不成就直接说「放不下」，
  /// 菜单栏明明空着（2026-12-22 用户截图）。演示模式要藏的在那一段里时不露（move 拦着）
  private func prepareLegacy(
    _ icon: Icon, at pointer: NSPoint, scope: MenuBarSections.Scope,
    operation id: Int
  ) async -> Landing? {
    guard let strip = MenuBarItems.strip(at: pointer),
      let candidate = MenuBarItems.candidates().first(where: { $0.pid == icon.pid })
    else { return nil }
    guard let (frame, _) = await place(of: icon, candidate, strip: strip, operation: id) else {
      unread = true
      Log.menuBarTidy.warning("点不开 \(icon.id)：读不到它的位置")
      return nil
    }
    // 刚收回去、刚重开的一阵子报的是屏幕左沿，看不出在哪段：照扫描记着的那一段（面板就是照它列的）
    let parked = MenuBarMover.isAtLeftEdge(frame)
    let section = parked ? icon.section : dividers.section(of: frame) ?? icon.section
    guard
      scope.includes(
        section,
        // 同面板列它时的认法（icons）：整扇挤过了刘海的也算
        notched: MenuBarSections.coveredByNotch(
          [frame], notches: MenuBarItems.notchesInAXSpace(toEdge: true)))
    else {
      Log.menuBarTidy.warning("点不开 \(icon.id)：它已经不在这一段（\(section)）")
      return nil
    }
    let blocked = await blockedAreas()
    guard current(id), permits(icon, scope) else { return nil }
    let shown = MenuBarSections.revealing(section, from: state)
    let borrows = !borrowing.skips(icon.bundle) || shown == state
    if borrows,
      let result = await borrow(
        icon, candidate, at: frame, in: section, strip: strip, blocked: blocked, scope: scope,
        operation: id)
    {
      if lent != nil { borrowing.note(icon.bundle, worked: true) }
      return result
    }
    guard current(id), permits(icon, scope), lent == nil, block == nil else { return nil }
    let revealed = shown == state ? nil : (from: shown, to: step)
    let mark = changes
    // 露出来的这一两秒里用户自己又换过状态：听他的，点完、没点着都不收回去
    var undo: (from: MenuBarSections.State, to: Step)? { changes == mark ? revealed : nil }
    if undo != nil {
      guard move(to: shown, announce: false, temporary: true) else { return nil }
      rehide?.cancel()
    }
    // 没挪动它、露出来在原处点的：也记着，点完那一段还要收回去
    func inPlace(_ frame: CGRect) -> Lent {
      Lent(
        key: icon.id, pid: icon.pid, window: Window(id: 0, pid: icon.pid, frame: frame),
        neighbor: nil, strip: strip, side: .leftOf, name: icon.label, section: section, undo: undo)
    }
    var last: CGRect?
    var still = 0
    for _ in 0..<20 {
      try? await Task.sleep(for: .milliseconds(50))
      guard current(id), state == shown else { break }
      guard
        let (now, index) = await place(
          of: icon, candidate, strip: strip, patient: false, operation: id)
      else { continue }
      // 还报着屏幕左沿的不是它真的位置：点那里点中的是苹果菜单
      let away = MenuBarMover.isAtLeftEdge(now)
      // 报了位置不等于画着（放不下的、挨着刘海的系统不画）：屏上的窗口里也得有它
      if now == last, !away, MenuBarSections.isShown(now, strips: [strip], notches: blocked),
        windows(strip).contains(where: { $0.frame.minX <= now.midX && now.midX <= $0.frame.maxX })
      {
        // 刚才报着左沿、其实没去拖的不算没借成
        if undo != nil, borrows, !parked { borrowing.note(icon.bundle, worked: false) }
        lent = inPlace(now)
        Log.menuBarTidy.info("露出 \(section) 点开 \(icon.id)")
        return (now, index)
      }
      // 都停稳了还是没露面（在刘海、菜单后面）：再等也不会出来，直接去借
      still = now == last && !away && dividers.isSettled ? still + 1 : 0
      last = now
      if still >= 6 { break }
    }
    if undo != nil || parked, state == shown, let last,
      let result = await borrow(
        icon, candidate, at: last, in: section, strip: strip, blocked: blocked, scope: scope,
        operation: id)
    {
      if lent == nil { lent = inPlace(result.frame) }
      lent?.undo = undo
      return result
    }
    // 到最后也没报出真的位置：不是放不下。用户自己又收起来的不算
    if state == shown { unread = last.map { MenuBarMover.isAtLeftEdge($0) } ?? true }
    if let undo, isRunning, state == undo.from { back(to: undo.to) }
    return nil
  }

  /// 挡着图标的地方：刘海、前台 App 的菜单
  private func blockedAreas() async -> [CGRect] {
    let menus = await MenuBarItems.appMenus(
      pid: NSWorkspace.shared.menuBarOwningApplication?.processIdentifier)
    return MenuBarItems.notchesInAXSpace()
      + MenuBarSections.replicated(menus, across: MenuBarItems.strips())
  }

  /// 这个图标此刻在哪（辅助功能的坐标）、是它那个 App 的第几个。没答上来的（App 忙着，一次只等 0.25 秒）、和面板上那一格对不上的，
  /// patient 时再问三次；原来只问一次，App 一忙就报「放不下」（2026-12-25 用户 15）。只有一个图标、名下也只有一扇图标窗口的不用等它
  /// 答：窗口在哪它就在哪（26 起窗口都归控制中心，按进程找不到）。都不行 nil
  private func place(
    of icon: Icon, _ candidate: MenuBarItems.Candidate, strip: CGRect, patient: Bool = true,
    operation id: Int
  ) async -> Landing? {
    for attempt in 0..<(patient ? 4 : 1) {
      if attempt > 0 { try? await Task.sleep(for: .milliseconds(250)) }
      guard current(id) else { return nil }
      if let fresh = await MenuBarItems.scan([candidate]).first,
        let index = MenuBarSections.iconIndex(
          icon.index, of: icon.count, extra: icon.extra, now: fresh.count, extras: fresh.extras),
        let frame = fresh.frames[safe: index], !frame.isEmpty
      {
        return (frame, index)
      }
      if icon.count == 1, let only = onlyWindow(of: icon.pid, strip: strip) {
        return (only.frame, 0)
      }
    }
    return nil
  }

  /// 这个进程名下唯一的一扇图标窗口；没有、不止一扇 nil
  private func onlyWindow(of pid: pid_t, strip: CGRect) -> Window? {
    let mine = windows(strip, all: true).filter { $0.pid == pid }
    return mine.count == 1 ? mine.first : nil
  }

  /// 上一次从面板点的就是它、这会儿还露着：在原地再点一下就行。原来先拖回去、再拖出来，慢一两秒还多抢两次指针（Thaw #342）
  private func stillOut(_ icon: Icon, operation id: Int) async -> Landing? {
    guard let out = lent, out.key == icon.id, out.pid == icon.pid, returning == nil,
      let candidate = MenuBarItems.candidates().first(where: { $0.pid == icon.pid })
    else { return nil }
    // 没挪动它、在原处点开的没记窗口编号：重问一遍它在哪。照点开那时的位置找，旁边有图标退出、整排挪过一格就点成别的了
    let now =
      out.neighbor == nil
      ? await place(of: icon, candidate, strip: out.strip, patient: false, operation: id)?.frame
      : nil
    let blocked = await blockedAreas()
    let visible = windows(out.strip)
    let window =
      out.neighbor == nil
      ? now.flatMap { MenuBarSections.statusWindow(of: icon.pid, near: $0, in: visible) }
      : visible.first { $0.matches(out.window) }
    guard let window,
      MenuBarSections.clickable(window, in: visible, strip: out.strip, blocked: blocked),
      let landing = await landing(
        candidate, icon, window: window, strip: out.strip, blocked: blocked, operation: id),
      // 等的这一会儿已经在往回挪了
      lent?.key == icon.id, returning == nil
    else { return nil }
    return landing
  }

  /// 只借这一个：在屏上就直接点它，不在就发合成的 ⌘-拖挪到竖线右边放得下的地方。没成的原因和当时菜单栏上的窗口都进日志
  /// （开发机是 27，26 上哪一步不行只能靠诊断包）：no window 认不出它的窗口、no return spot 找不到挪回去的位置、no room 竖线右边
  /// 放不下、drag ignored ⌘-拖没拖动、moved … not confirmed 落点核对不上、moved … missed 没落在邻居左边；off = 不在屏上
  private func borrow(
    _ icon: Icon, _ candidate: MenuBarItems.Candidate, at frame: CGRect,
    in section: MenuBarSections.Section, strip: CGRect, blocked: [CGRect],
    scope: MenuBarSections.Scope, operation id: Int
  ) async -> Landing? {
    let all = windows(strip, all: true)
    func fail(_ reason: String) -> Landing? {
      let list = all.map { "\($0.id)/\($0.pid)\($0.onScreen ? "" : "off") \($0.frame)" }
      Log.menuBarTidy.warning(
        "借不出 \(icon.id)（进程 \(icon.pid)，\(section)，\(state)）：\(reason)；图标 \(frame)，菜单栏 \(strip)，线 \(dividers.ids) \(dividers.lineFrames)，挡着的 \(blocked)，窗口 \(list.joined(separator: "、"))"
      )
      return nil
    }
    guard
      let source = MenuBarSections.statusWindow(of: icon.pid, near: frame, in: all)
        ?? (icon.count == 1 ? onlyWindow(of: icon.pid, strip: strip) : nil)
    else {
      return fail("no window")
    }
    // 从左沿那一点拖不动它，按下、抬起都落在苹果菜单上
    guard !MenuBarMover.isAtLeftEdge(source.frame) else { return fail("at the left edge") }
    if MenuBarSections.clickable(source, in: windows(strip), strip: strip, blocked: blocked),
      let result = await landing(
        candidate, icon, window: source, strip: strip, blocked: blocked, operation: id)
    {
      return result
    }
    guard current(id), permits(icon, scope), block == nil else { return nil }
    let limit = blocked.filter { $0.intersects(strip) }.map(\.maxX).max() ?? strip.minX
    // 藏着的图标，右边的邻居也得在线的左边（最多就是线自己）：认漏了线的话，会挪回线右边、从此一直露着
    guard let line = dividers.lineMaxX,
      let spot = MenuBarSections.returnSpot(for: source.id, in: all),
      let neighbor = all.first(where: { $0.id == spot.neighbor }),
      section == .shown || neighbor.frame.minX < line
    else { return fail("no return spot") }
    guard
      let target = MenuBarSections.dropTarget(
        width: source.frame.width, in: windows(strip),
        rightOf: line, clearOf: max(strip.minX, limit), excluding: source.id)
    else { return fail("no room") }
    let borrowed = Lent(
      key: icon.id, pid: icon.pid, window: source, neighbor: neighbor, strip: strip,
      side: spot.side, name: icon.label, section: section)
    let moved = await MenuBarMover.move(source, to: .leftOf, of: target)
    guard moved || MenuBarMover.frame(of: source.id) != source.frame else {
      return fail("drag ignored")
    }
    lent = borrowed
    // 没贴着邻居也看一眼：在菜单栏上看得见、点得到就行
    if current(id),
      let result = await landing(
        candidate, icon, window: source, strip: strip, blocked: blocked, operation: id)
    {
      return result
    }
    let now = MenuBarMover.frame(of: source.id) ?? .null
    await returnLent()
    return fail("moved \(now), \(moved ? "not confirmed" : "missed \(target.frame)")")
  }

  /// 那扇窗口此刻在菜单栏上看得见、点得到，连看两次都停在一处就行：窗口编号和进程对得上就是它，点的是这扇窗口。原来还要那个 App
  /// 自己也报对位置，它忙着、答得慢时图标明明已经出来了，又被拖回去、报「放不下」（2026-12-25 用户 15）。
  /// 挪动后它在自己 App 里的序号可能变，另问一次；没答上来就照原来的（只有读菜单、用辅助功能按时用得着）
  private func landing(
    _ candidate: MenuBarItems.Candidate, _ icon: Icon, window: Window,
    strip: CGRect, blocked: [CGRect], operation id: Int
  ) async -> Landing? {
    var last: Window?
    for _ in 0..<20 {
      guard current(id), MenuBarItems.strips().contains(strip) else { return nil }
      let visible = windows(strip)
      let found = visible.first {
        $0.matches(window) && !MenuBarMover.isAtLeftEdge($0.frame)
          && MenuBarSections.clickable($0, in: visible, strip: strip, blocked: blocked)
      }
      if let found, found == last {
        guard icon.count > 1, let fresh = await MenuBarItems.scan([candidate]).first else {
          return (found.frame, icon.index)
        }
        let index = fresh.frames.firstIndex {
          MenuBarSections.statusWindow(of: icon.pid, near: $0, in: visible) == found
        }
        return (found.frame, index ?? icon.index)
      }
      last = found
      try? await Task.sleep(for: .milliseconds(50))
    }
    return nil
  }

  /// 那个图标露不出来、也挪不出地方时岛上说一声
  private func sayNoRoom() {
    island?.show(
      "它的图标没出来，菜单栏可能放不下了", detail: "把不常用的收起来，给它腾出地方", tone: .warning,
      symbol: Self.symbol)
  }

  /// 有菜单开着，或者从面板点开的那个图标的弹窗开着（MenuBarSections.isPopup）。点了打开的主窗口不算，不然窗口开多久图标就借多久
  private var hasPopup: Bool {
    if MenuBarItems.menuIsOpen() { return true }
    guard let press = lastPress else { return false }
    let icon = lent.flatMap { MenuBarMover.frame(of: $0.window.id) } ?? press.icon
    return MenuBarItems.windows(of: [press.pid]).contains { id, window in
      !press.before.contains(id)
        && MenuBarSections.isPopup(window.frame, icon: icon, strip: press.strip)
    }
  }

  /// 同 hasPopup；点下去头 3 秒当它还在开：有的 App 一两秒才弹出来，这时把图标收走，弹窗会开到屏幕外。关了（或者没开出来）就忘掉
  /// 那一下：它的 App 以后再开的窗口不算
  private func popupOpen() -> Bool {
    if hasPopup { return true }
    if let lastPress, lastPress.at.duration(to: .now) < .seconds(3) { return true }
    lastPress = nil
    return false
  }

  /// 露着时用户直接在菜单栏上点开的弹窗（不在菜单那一层的）：露出来之后才有的、挂在菜单栏下面的窗口。收了它就孤零零挂着。
  /// 一直挂着的（有的 App 总有一扇贴着菜单栏）过一会儿就不算（freshPopUps）
  private func iconPopupOpen() -> Bool {
    let strips = MenuBarItems.strips()
    let open = MenuBarItems.windows(of: iconOwners).filter { id, window in
      window.layer > 0 && !windowsBefore.contains(id)
        && strips.contains { MenuBarSections.hangs(window.frame, under: $0) }
    }
    return MenuBarSections.freshPopUps(Array(open.keys), seen: &popupsSeen, now: .now)
  }

  /// 有菜单栏图标的 App（系统的那几个的面板在菜单那一层，menuIsOpen 管）
  private var iconOwners: Set<pid_t> {
    Set(apps.filter { !MenuBarSections.systemHosts.contains($0.bundleID) }.map(\.pid))
  }

  /// 又点了一个：上一个借出去的先还。点面板那一下会关掉前一个弹窗，等它一拍（最多半秒）；还开着也照样还——
  /// 用户已经去点别的了，挪回图标不会挪走已经开出来的弹窗。还不回去时 moveBack 在岛上说，这一次照样往下走
  private func finishPrevious() async {
    if lent != nil {
      for _ in 0..<10 where hasPopup {
        try? await Task.sleep(for: .milliseconds(50))
      }
    }
    lentWait?.cancel()
    lentWait = nil
    await returnLent()
  }

  @discardableResult private func returnLent() async -> Bool {
    if let returning { return await returning.value }
    guard let borrowed = lent else { return true }
    lent = nil
    let dragged = draggedLoan.map { start in
      abs((MenuBarMover.frame(of: borrowed.window.id) ?? start).midX - start.midX) > 4
    }
    draggedLoan = nil
    // 借出来这一会儿用户自己拖到了别处：那是他摆的，不挪回去
    let task = Task {
      // 为了点它露出来的那一段先收回去，再挪它：露着的时候邻居、分隔线可能挤在刘海后面，往那里放系统不认，它就留在外面了
      if self.isRunning, let undo = borrowed.undo, self.state == undo.from {
        self.back(to: undo.to)
        await self.settled()
      }
      return dragged == true ? true : await self.moveBack(borrowed)
    }
    returning = task
    let returned = await task.value
    returning = nil
    if isRunning { scan() }
    return returned
  }

  /// 借出来的图标此刻在哪条菜单栏上：借的时候那条；那块屏不在了（拔掉、换了边）就是小箭头那条。没画着（自动隐藏、全屏）nil
  private func strip(of borrowed: Lent) -> CGRect? {
    if let same = MenuBarItems.strips().first(where: { $0.intersects(borrowed.strip) }) {
      return same
    }
    let top = NSScreen.screens.first?.frame.maxY ?? 0
    let remains = NSScreen.screens.contains {
      MenuBarSections.topLeft($0.frame, top: top).origin == borrowed.strip.origin
    }
    return remains ? nil : MenuBarItems.strip(at: anchorPoint)
  }

  /// 刚拖完，算不算落在那一段了。那一段此刻收在屏幕外、它等满两秒还报着屏幕左沿的（MenuBarSections.isAtLeftEdge）也算：它已经不在
  /// 菜单栏上，再拖一次只会让指针多跑一趟。ponytail: 这时分不出「收起」还是「始终隐藏」，真落错了要用户自己再拖；要更准得等系统报出真的位置
  private func isPut(_ frame: CGRect?, in section: MenuBarSections.Section) -> Bool {
    if dividers.section(of: frame) == section { return true }
    guard
      state == .collapsed && section != .shown || state == .expanded && section == .alwaysHidden,
      MenuBarMover.isAtLeftEdge(frame)
    else { return false }
    Log.menuBarTidy.info("拖到 \(section) 后还报着屏幕左沿，当它落对了")
    return true
  }

  /// 挪回原来的邻居旁边；邻居不在了、挪不成就挪到它那一段的边上：留在常显里的话，收着时它一直露着
  private func moveBack(_ borrowed: Lent) async -> Bool {
    // 没挪动过的不用还；App 退出了也没什么可还的
    guard let previous = borrowed.neighbor,
      let candidate = MenuBarItems.candidates().first(where: { $0.pid == borrowed.pid })
    else { return true }
    let strip = strip(of: borrowed) ?? borrowed.strip
    var all = windows(strip, all: true)
    var window = all.first { $0.matches(borrowed.window) }
    if window == nil {
      // 有的 App 点一下会重建图标、换一个窗口编号：只有一个图标的照位置找；图标自己撤了的不用还
      let reading = await MenuBarItems.read([candidate])
      guard let app = reading.found.first else {
        if reading.silent.isEmpty { return true }
        return sayNotReturned(borrowed)
      }
      all = windows(strip, all: true)
      window =
        app.count == 1
        ? app.frames.first.flatMap {
          MenuBarSections.statusWindow(of: borrowed.pid, near: $0, in: all)
        } : nil
    }
    guard let window else { return sayNotReturned(borrowed) }
    let section = borrowed.section
    func isHome(_ moved: Bool) -> Bool {
      section == .shown
        ? moved : isPut(MenuBarMover.frame(of: window.id), in: section)
    }
    // 还没拖：只认真量出来的
    if section != .shown, dividers.section(of: window.frame) == section { return true }
    var spots: [(neighbor: Window, side: MenuBarSections.Side)] = []
    if let neighbor = all.first(where: { $0.matches(previous) }) {
      spots.append((neighbor, borrowed.side))
    } else if section == .shown {
      // 本来就常显、邻居又没了：放在哪都是常显
      return true
    }
    if section != .shown {
      for (line, side) in MenuBarSections.boundaries(to: section, from: .shown) {
        let line =
          line == .always
          ? ownWindow(id: dividers.alwaysID, frame: dividers.alwaysFrame, in: all)
          : ownWindow(id: dividers.hiddenID, frame: dividers.hiddenFrame, in: all)
        if let line { spots.append((line, side)) }
      }
    }
    for (neighbor, side) in spots {
      let moved = await MenuBarMover.move(window, to: side, of: neighbor) { isHome(false) }
      // 挪到一半插件停了：线已经拿掉，看不出、也用不着再管它在哪一段
      if !isRunning || isHome(moved) { return true }
      Log.menuBarTidy.warning(
        "没挪回 \(borrowed.key)（\(section)，\(state)）：图标 \(MenuBarMover.frame(of: window.id) ?? .null)，邻居 \(MenuBarMover.frame(of: neighbor.id) ?? .null) 的 \(side)，两条线 \(dividers.lineFrames)"
      )
    }
    // 本来就常显、只是挤在刘海后面的：没放回去也还是常显，还看得见了。原来的地方用户自己也拖不回去，不说
    return section == .shown || sayNotReturned(borrowed)
  }

  private func sayNotReturned(_ borrowed: Lent) -> Bool {
    guard isRunning else { return false }
    island?.show(
      "「\(borrowed.name)」没挪回原处", detail: "按住 ⌘ 把它拖回原来的地方", tone: .warning,
      symbol: Self.symbol)
    return false
  }

  /// ponytail: 挪回去之前 Kitty 退出、插件移除的，它就留在小箭头那边，要用户自己 ⌘-拖回去。
  private func returnLentWhenIdle() {
    lentWait?.cancel()
    lentWait = Task { [weak self] in
      var concealed = false
      while !Task.isCancelled {
        try? await Task.sleep(for: .seconds(1))
        guard !Task.isCancelled, let self, isRunning, let borrowed = lent else { return }
        // 锁着屏、切到了别的用户时拖不了，回来再还
        guard NSEvent.pressedMouseButtons == 0, !popupOpen(), !InputBlock.isSessionAway else {
          continue
        }
        // 露出来的那一段里又点开了旁边的：它的弹窗还开着就先不收
        if borrowed.undo != nil, iconPopupOpen() { continue }
        // 菜单栏这会儿没画着（自动隐藏、全屏）时拖不动：等它下次出来，出来了就还，那时指针多半正在上面
        let moves = borrowed.neighbor != nil
        if moves, strip(of: borrowed) == nil {
          concealed = true
          continue
        }
        if !concealed, Self.pointerInMenuBar() { continue }
        // 为了点它露出来的那一段先收，不用指针；下一轮看手停没停再挪它。等到手停了才一起收的话，收完那半秒手可能又动了
        if moves, let undo = borrowed.undo, state == undo.from {
          back(to: undo.to)
          continue
        }
        // 挪的时候要借用指针：手正动着鼠标、打着字就一直等，图标多露一会儿没关系，抢鼠标不行
        if moves, Self.sinceInput() < 0.7 { continue }
        await returnLent()
        return
      }
    }
  }

  /// 离上一次真的动鼠标、按键过了多久
  private static func sinceInput() -> TimeInterval {
    guard let any = CGEventType(rawValue: ~0) else { return .infinity }
    return CGEventSource.secondsSinceLastEventType(.hidSystemState, eventType: any)
  }

  /// 按下去之后：等菜单开出来（最多 1 秒），记下来、要按的那一项按下去
  private func afterPress(
    _ item: MenuBarPanelModel.Item, pid: pid_t, path: [String]?, valid: () -> Bool
  ) async {
    guard canRemember(item.bundleID) else { return }
    let revision = menuPolicyRevision
    var read: MenuBarItems.MenuRead?
    for _ in 0..<10 {
      try? await Task.sleep(for: .milliseconds(100))
      guard valid(), revision == menuPolicyRevision else { return }
      read = await MenuBarItems.readMenu(pid: pid, index: item.index)
      if read != nil { break }
    }
    guard valid(), revision == menuPolicyRevision, canRemember(item.bundleID) else { return }
    if let read {
      remember(read, for: item.id)
    }
    guard let path else { return }
    let name = path.last ?? ""
    switch await MenuBarItems.pressMenuItem(pid: pid, index: item.index, path: path) {
    case .pressed: break
    case .missing:
      await MenuBarItems.closeMenu(pid: pid, index: item.index)
      forget(path, for: item.id)
      island?.show("菜单里没有「\(name)」了", detail: "已经从搜索里拿掉", tone: .warning, symbol: Self.symbol)
    case .disabled:
      island?.show("「\(name)」此刻用不了", detail: "它在菜单里是灰的", tone: .warning, symbol: Self.symbol)
    case .refused:
      island?.show("「\(item.name)」没接这一下", tone: .warning, symbol: Self.symbol)
    case .notOpen:
      island?.show("「\(item.name)」打开的不是菜单", tone: .warning, symbol: Self.symbol)
    }
  }

  /// 读到一次菜单：只新记两次打开都一样的项（MenuBarSections.rememberedMenu），这一次的留着下次比
  private func remember(_ read: MenuBarItems.MenuRead, for key: String) {
    let next = MenuBarSections.rememberedMenu(
      existing: menus[key], previous: menuSeen[key], read: read.paths, finished: read.finished)
    let cleaned = MenuBarSections.cleanMenu(read.paths)
    if !cleaned.isEmpty { menuSeen[key] = cleaned }
    guard menus[key] != next else { return }
    menus[key] = next
    defaults.set(MenuBarSections.encodeMenus(menus), forKey: Prefs.menuBarTidyMenus)
  }

  private func forget(_ path: [String], for key: String) {
    guard var paths = menus[key] else { return }
    paths.removeAll { $0 == path }
    menus[key] = paths.isEmpty ? nil : paths
    defaults.set(MenuBarSections.encodeMenus(menus), forKey: Prefs.menuBarTidyMenus)
  }

  /// 启动器、面板（D9）：菜单栏图标和记下来的菜单项里对上 query 的
  func searchRows(
    _ query: String, limit: Int = MenuBarSearch.limit,
    scope: MenuBarSections.Scope = .launcher
  ) -> [LauncherItem] {
    guard isRunning, Permissions.isAccessibilityTrusted else { return [] }
    return matches(query, limit: limit, scope: scope, available: icons())
  }

  /// 只有范围、图标归属或菜单变了才重算拼音。菜单的名字表也只给这个范围内的图标。
  func matches(_ query: String, limit: Int, scope: MenuBarSections.Scope, available: [Icon])
    -> [LauncherItem]
  {
    if searchCache?.scope != scope || searchCache?.icons != available || searchCache?.menus != menus
    {
      var names: [String: String] = [:]
      var resources: [String: LocalizedStringResource] = [:]
      var paths: [String: String] = [:]
      let filtered = available.filter { scope.includes($0.section, notched: $0.notched) }
      for icon in filtered {
        names[icon.id] = icon.extra?.name ?? icon.name
        resources[icon.id] = icon.extra?.resource
        paths[icon.bundle] = NSRunningApplication(processIdentifier: icon.pid)?.bundleURL?.path
      }
      let rows =
        MenuBarSearch.iconRows(
          filtered.map { ($0.id, $0.label) }, paths: paths, resources: resources)
        + MenuBarSearch.menuRows(menus, names: names, paths: paths)
      searchCache = (scope, available, menus, rows)
    }
    return MenuBarSearch.matched(searchCache?.rows ?? [], query: query, limit: limit)
  }

  /// 正在重新打开菜单栏上的 App（图标间距，设置 › 高级…；放在这里不放在页面上：换一页再回来不复位、不会叠着开第二轮）
  private(set) var isRelaunching = false

  /// 重新打开确认过的那几个 App（MenuBarSpacing.relaunch），完了岛上说结果
  func relaunch(_ apps: [NSRunningApplication]) {
    guard !isRelaunching, !apps.isEmpty else { return }
    isRelaunching = true
    Task {
      let skipped = await MenuBarSpacing.relaunch(apps)
      isRelaunching = false
      if skipped.isEmpty {
        island?.show("重新打开好了", tone: .success, symbol: Self.symbol)
      } else {
        island?.show(
          "这几个没有重新打开", detail: "\(ListFormatter.localizedString(byJoining: skipped))",
          tone: .warning, symbol: Self.symbol)
      }
    }
  }

  /// 空闲回收（AppDelegate.reclaimIdleMemory）：丢掉搜索的行，下次搜时重建
  func dropSearchCache() { searchCache = nil }

  /// 启动器那一行的 ↩（MenuBarSearch.target）：打开那个图标的菜单，要按的项按下去
  func open(target: String, scope: MenuBarSections.Scope = .launcher) {
    guard let (key, path) = MenuBarSearch.target(target),
      let (bundle, index) = MenuBarSections.iconKey(key),
      let app = listed.first(where: { $0.bundleID == bundle }),
      path.map({ canRemember(bundle) && menus[key]?.contains($0) == true }) ?? true
    else { return NSSound.beep() }
    // 收不起来时（block）图标本来就都露着，照样按
    open(
      MenuBarPanelModel.Item(
        id: key, bundleID: bundle, index: index,
        name: app.extras[index]?.name ?? MenuBarTidyTab.displayName(app), hint: nil,
        extra: app.extras[index]),
      showMenu: false, scope: scope, path: path)
  }

  /// 刘海岛那一张上的一排（D8）：同面板里列的那些，点了打开它真的菜单
  func islandIcons() -> [Island.MenuBarIcon] {
    guard isRunning, block == nil, Permissions.isAccessibilityTrusted else { return [] }
    return panelGroups(icons(), scope: .normal).flatMap(\.items).map { item in
      Island.MenuBarIcon(
        id: item.id, name: item.name, bundleID: item.bundleID, extra: item.extra
      ) { [weak self] in self?.open(item, showMenu: false) }
    }
  }

  // MARK: - 条件、配置档、演示模式（第 5 批）

  static let presentSymbol = "rectangle.on.rectangle.slash"

  /// 条件或配置档里用到了专注模式（SystemFocus 要跑起来才知道开没开）
  nonisolated static func usesFocus(_ defaults: UserDefaults) -> Bool {
    let conditions = MenuBarSections.decodeConditions(
      defaults.string(forKey: Prefs.menuBarTidyConditions) ?? "")
    let profiles = MenuBarSections.decodeProfiles(
      defaults.string(forKey: Prefs.menuBarTidyProfiles) ?? "")
    return (Array(conditions.values.joined()) + profiles.compactMap(\.trigger)).contains {
      if case .focus = $0 { true } else { false }
    }
  }

  /// 读偏好里的条件、配置档、敏感 App（启动、偏好变了时）
  private func loadRules() {
    conditions = MenuBarSections.decodeConditions(
      defaults.string(forKey: Prefs.menuBarTidyConditions) ?? "")
    sensitive = Set(defaults.stringArray(forKey: Prefs.menuBarTidySensitive) ?? [])
    guard !Self.usesDividers else { return }
    profiles = MenuBarSections.decodeProfiles(
      defaults.string(forKey: Prefs.menuBarTidyProfiles) ?? "")
    if !profiles.contains(where: { $0.name.isEmpty }) {
      profiles.insert(.init(name: "", sections: sections, trigger: nil), at: 0)
    }
    let active = defaults.string(forKey: Prefs.menuBarTidyProfile) ?? ""
    profile = profiles.contains { $0.name == active } ? active : ""
  }

  /// 每秒一次：读此刻的情况，算该露哪些、该用哪套配置档、演示模式开没开；变了才重开白名单
  private func evaluate() {
    guard isRunning else { return }
    // 到点了、条件不满足了，正好有人在用菜单栏（点开了它的弹窗）：等用完再收（dimble #172、#206）
    var isBusy: Bool?
    func canHide() -> Bool {
      if isBusy == nil { isBusy = isBarInUse }
      return isBusy == false
    }
    let before = briefly.count
    briefly = briefly.filter { $0.value > .now || !canHide() }
    var changed = briefly.count != before
    let triggers = profiles.compactMap(\.trigger)
    let all = Array(conditions.values.joined()) + triggers
    let current: MenuBarSections.Signals?
    if all.isEmpty {
      // 条件全删掉了：网络监听也停
      signals.stop()
      current = nil
    } else {
      current = signals.read(
        needsNetwork: all.contains(.offline), needsMeeting: all.contains(.meeting))
    }
    if setPresenting(presenting || isAutoPresenting(), announce: false) { changed = true }
    // 配置档：自动挑的那套变了才换（手动换过的不被每秒拉回去；lastAutoProfile 只在条件改了时清，见 forgetAutoProfile）。
    // 刚启动那几秒网络、专注模式还没读到，挑出来「没有」的先不算
    if let current, profiles.count > 1 {
      let target = MenuBarSections.autoProfile(profiles, signals: current)
      if target != lastAutoProfile, !target.isEmpty || Date.now.timeIntervalSince(startedAt) > 5,
        canHide()
      {
        let previous = lastAutoProfile
        lastAutoProfile = target
        defaults.set(target, forKey: Prefs.menuBarTidyAutoProfile)
        // 条件不满足了、换回默认：只换它自己换上去的那套，用户中间手动换过就不动
        if target != profile, !target.isEmpty || previous == profile { switchProfile(to: target) }
      }
    }
    var met = current.map { MenuBarSections.conditionsMet(conditions, signals: $0) } ?? []
    if !Self.usesDividers, !conditional.isSubset(of: met), !canHide() { met.formUnion(conditional) }
    if Self.usesDividers {
      holdForConditions(met)
    } else if met != conditional {
      conditional = met
      changed = true
    }
    if changed { apply() }
    holdForDisplay()
  }

  /// 15–26：条件新满足的 App 在收起那段里就整段展开（始终隐藏的不动），满足过的都不满足了收回——只收自己展开的，
  /// 用户中间收起过就不管；被演示模式挡住的静静跳过（评审：不然每秒弹一次岛）
  private func holdForConditions(_ met: Set<String>) {
    guard !movingIcon, lent == nil, returning == nil else {
      // 借着、挪着时先不动，只记下谁不满足了：中间断过、又满足的算新满足
      lastMet.formIntersection(met)
      return
    }
    let eligible =
      met.isEmpty
      ? Set<String>()
      : Set(
        icons().filter {
          $0.section == .hidden && met.contains($0.bundle)
        }.map(\.bundle))
    let fresh = eligible.subtracting(lastMet)
    lastMet = eligible
    if !fresh.isEmpty {
      // 已经露着的也由它撑住，不然过几秒照样收回去、条件还满足着却不再展开
      let opens = state != .expanded
      if block == nil, state == .expandedAll {
        if !heldBelow, returnsTo?.state != .expanded { conditionOpened = true }
        heldBelow = true
      } else if block == nil, !opens || move(to: .expanded, announce: false) {
        rehide?.cancel()
        if opens { conditionOpened = true }
        conditionHeld = true
      } else {
        // 这会儿露不出来（别的收纳工具在跑、演示模式拦着）：不算露过，能露了再露
        lastMet.subtract(fresh)
      }
    } else if eligible.isEmpty {
      heldBelow = false
      guard conditionHeld else { return }
      conditionHeld = false
      if conditionOpened { collapseWhenIdle(after: 0) } else { scheduleRehide() }
    }
  }

  /// 刚打开的 App 先露几秒（Prefs.menuBarTidyShowNewApps）：27 临时放行它，15–26 它的图标在收起那段时整段展开一下。
  /// known：27 上已经在名单里、此刻收着的；没在名单里的等 noticeLaunch 读到它有图标（found）再来。插件刚开的半分钟里
  /// （登录时一堆 App 一起起来）不做
  private func revealBriefly(_ bundle: String, known: Bool, found: [MenuBarItems.App] = []) {
    guard isRunning, block == nil, defaults.bool(forKey: Prefs.menuBarTidyShowNewApps),
      Date.now.timeIntervalSince(startedAt) > 30, state == .collapsed,
      !conceals(bundle)
    else { return }
    if Self.usesDividers {
      guard !known, lent == nil, returning == nil, !movingIcon else { return }
      let sections = found.flatMap(\.frames).compactMap { dividers.section(of: $0) }
      // 新装的 App 图标排在最左，开着「始终隐藏」时一出来就在那一段里：也要露一下，不然不知道它有图标
      guard sections.contains(where: { $0 != .shown }),
        move(to: sections.contains(.hidden) ? .expanded : .expandedAll, announce: false)
      else { return }
      conditionOpened = true
      collapseWhenIdle(after: 8)
    } else {
      guard effectiveSections[bundle] == .hidden
      else { return }
      noteWindows()
      briefly[bundle] = .now.addingTimeInterval(8)
      apply()
    }
  }

  /// 演示模式此刻藏不藏它：挑了的那几个；一个都没挑、自己打开的，第三方的都藏（自动开的不算：不然每次截图菜单栏都空一下）
  private func conceals(_ bundle: String) -> Bool {
    guard isPresenting else { return false }
    guard sensitive.isEmpty else { return sensitive.contains(bundle) }
    return presenting && bundle != ownBundle && !bundle.hasPrefix("com.apple.")
  }

  private func concealed(_ bundles: [String]) -> Set<String> { Set(bundles.filter(conceals)) }

  /// 演示模式换了：返回变没变
  @discardableResult private func setPresenting(_ next: Bool, announce: Bool) -> Bool {
    let changed = next != isPresenting
    isPresenting = next
    if next, Self.usesDividers, state != .collapsed, exposesSensitive(state) {
      let held = conditionHeld || heldBelow
      move(to: .collapsed)
      // 条件撑着的：演示模式关了由它再露出来
      if held { lastMet = [] }
    }
    guard changed else { return false }
    // 面板开着：照新的样子再填一次（不收起：截图要能截到本 App 开着的浮层）
    refreshPanel()
    if announce {
      // 先给不可选的值：三目直接写进可选参数只抽得到第一个分支（TRANSLATION.md）
      let detail: LocalizedStringResource =
        sensitive.isEmpty
        ? Self.usesDividers ? "没挑要藏的 App，收起的图标都不露出来" : "没挑要藏的 App，第三方图标都藏起来了"
        : "要藏的 App 连面板里都不出"
      island?.show(
        next ? "演示模式开着" : "演示模式关了",
        detail: next ? detail : nil, tone: .info, symbol: Self.presentSymbol)
    }
    return true
  }

  /// 快捷键、小箭头菜单「演示模式」。截图、录屏、投屏自动开着时手动关不掉：说一声什么时候自己关
  func togglePresenting() {
    guard isRunning else { return }
    if isPresenting, !presenting, isAutoPresenting() {
      return island?.show(
        "演示模式自动开着", detail: "截图、录屏或投屏结束后自己关", tone: .info, symbol: Self.presentSymbol) ?? ()
    }
    // 收不起来时什么都藏不住，不能说「开着」
    if !presenting, !explainBlock() { return }
    presenting.toggle()
    // 自己关了、自动的还开着：藏哪些也会变，一律重算
    setPresenting(presenting || isAutoPresenting(), announce: true)
    apply()
  }

  private func isAutoPresenting() -> Bool {
    defaults.bool(forKey: Prefs.menuBarTidyPresentAuto)
      && (capturing > 0 || isRecordingScreen() || MenuBarSignals.isMirroring())
  }

  /// 15–26：露到 state 时有没有敏感 App 跟着露出来
  private func exposesSensitive(_ state: MenuBarSections.State) -> Bool {
    // 还没开（prepareForCapture 先问一句）：按挑了的那几个算
    guard state != .collapsed, isPresenting || !sensitive.isEmpty else { return false }
    return apps.contains { app in
      guard isPresenting ? conceals(app.bundleID) : sensitive.contains(app.bundleID) else {
        return false
      }
      return (0..<app.count).contains { index in
        // 扫描后分隔线可能已经移动。分段还没量到时先不放开。
        switch scannedSections[MenuBarSections.iconKey(app.bundleID, index)] {
        case .shown: false
        case .alwaysHidden: !alwaysHiddenOn || state == .expandedAll
        case .hidden, nil: true
        }
      }
    }
  }

  /// Kitty 截图 / 录屏框选开始前（AppDelegate.beginCapture）：开着「截图、录屏时自动打开」、有要藏的 App 时先藏好再冻结屏幕，
  /// 等图标真的下去（27 的白名单约 0.05 s，最多等 0.3 s；系统开关要 1 秒多，最多等 1.5 s）。返回 true 时出完图要调
  /// captureEnded（两次截图会叠着，按次数记）
  @discardableResult func prepareForCapture() async -> Bool {
    guard isRunning, !sensitive.isEmpty, defaults.bool(forKey: Prefs.menuBarTidyPresentAuto)
    else { return false }
    capturing += 1
    let collapses = Self.usesDividers && state != .collapsed && exposesSensitive(state)
    guard setPresenting(true, announce: false) else { return true }
    apply()
    if Self.usesDividers {
      // 真的收起了才等它收好：26 上图标要滑约半秒，冻结早了会拍到正滑出去的那几个
      if collapses {
        if #available(macOS 26, *) {
          try? await Task.sleep(for: .milliseconds(650))
        } else {
          try? await Task.sleep(for: .milliseconds(250))
        }
      }
      return true
    }
    // 收不起来时没藏任何东西：不等
    guard block == nil else { return true }
    let pids = Set(
      sensitive.flatMap { NSRunningApplication.runningApplications(withBundleIdentifier: $0) }
        .map(\.processIdentifier))
    for _ in 0..<(usesSystemSwitch ? 30 : 6) {
      let drawn = await drawnItems()
      // 一格都没读到（没授权、系统菜单栏进程正忙）：看不出来，等满
      if !drawn.isEmpty, !drawn.contains(where: { pids.contains($0.pid) }) { break }
      try? await Task.sleep(for: .milliseconds(50))
    }
    return true
  }

  /// 截图 / 录屏框选完了（出图之后；开始录了的话录着时照样开着）
  func captureEnded() {
    guard capturing > 0 else { return }
    capturing -= 1
    evaluate()
  }

  /// 设置页：一个 App 的一条条件开 / 关（电量那一条只留一档）
  func setCondition(_ condition: MenuBarSections.Condition, on: Bool, for bundle: String) {
    var list = conditions[bundle] ?? []
    if case .batteryBelow = condition {
      list.removeAll { if case .batteryBelow = $0 { true } else { false } }
    } else {
      list.removeAll { $0 == condition }
    }
    if on { list.append(condition) }
    conditions[bundle] = list.isEmpty ? nil : list
    defaults.set(MenuBarSections.encodeConditions(conditions), forKey: Prefs.menuBarTidyConditions)
  }

  /// 设置页：演示时藏不藏这个 App
  func setSensitive(_ on: Bool, for bundle: String) {
    if on { sensitive.insert(bundle) } else { sensitive.remove(bundle) }
    defaults.set(sensitive.sorted(), forKey: Prefs.menuBarTidySensitive)
  }

  /// 换到某一套配置档（名字空的是默认）：先把现在的名单存回这一套，再换上那一套的
  func switchProfile(to name: String, announce: Bool = true) {
    guard isRunning, !Self.usesDividers, name != profile,
      let index = profiles.firstIndex(where: { $0.name == name })
    else { return }
    if let current = profiles.firstIndex(where: { $0.name == profile }) {
      profiles[current].sections = sections
    }
    profile = name
    clearReveal()
    sections = profiles[index].sections
    refreshPanel()
    // 三个键一起写：写到一半 prefsChanged 不能从偏好里读回旧的（评审：不然会把默认那套的名单写坏）
    let outer = isApplyingPrefs
    isApplyingPrefs = true
    defaults.set(MenuBarSections.encode(sections), forKey: Prefs.menuBarTidySections)
    defaults.set(MenuBarSections.encodeProfiles(profiles), forKey: Prefs.menuBarTidyProfiles)
    defaults.set(name, forKey: Prefs.menuBarTidyProfile)
    isApplyingPrefs = outer
    lastPrefs = prefsSnapshot()
    apply()
    guard announce else { return }
    island?.show(
      name.isEmpty ? "换回默认的配置档" : "换到配置档「\(name)」", tone: .info, symbol: Self.symbol)
  }

  /// 快捷键「切换菜单栏配置档」：按顺序换到下一套
  func cycleProfile() {
    if Self.usesDividers {
      return island?.show(
        "这台系统上没有配置档", detail: "图标归哪段看它在哪条线左边，换名单换不动", tone: .info,
        symbol: Self.symbol) ?? ()
    }
    guard profiles.count > 1 else {
      return island?.show(
        "还没有别的配置档", detail: "在 设置 › 菜单栏收纳 里新建", tone: .info, symbol: Self.symbol) ?? ()
    }
    let index = profiles.firstIndex { $0.name == profile } ?? 0
    switchProfile(to: profiles[(index + 1) % profiles.count].name)
  }

  /// 设置页：新建一套（照现在的名单）、删一套、改它的自动切换条件
  func addProfile(_ name: String) {
    guard let name = MenuBarSections.groupName(name), !profiles.contains(where: { $0.name == name })
    else { return }
    if !profiles.contains(where: { $0.name.isEmpty }) {
      profiles.insert(.init(name: "", sections: sections, trigger: nil), at: 0)
    }
    guard profiles.count < MenuBarSections.maxProfiles else {
      island?.show(
        "配置档最多 \(MenuBarSections.maxProfiles) 套", tone: .warning, symbol: Self.symbol)
      return
    }
    if let current = profiles.firstIndex(where: { $0.name == profile }) {
      profiles[current].sections = sections
    }
    profiles.append(.init(name: name, sections: sections, trigger: nil))
    saveProfiles()
  }

  func removeProfile(_ name: String) {
    guard !name.isEmpty else { return }
    if profile == name { switchProfile(to: "") }
    profiles.removeAll { $0.name == name }
    // 自动换上去的就是它：忘掉，不然以后同名的那套手动换上去也会被拉回默认
    if lastAutoProfile == name { forgetAutoProfile() }
    saveProfiles()
  }

  func setTrigger(_ trigger: MenuBarSections.Condition?, for name: String) {
    guard let index = profiles.firstIndex(where: { $0.name == name }), !name.isEmpty else { return }
    profiles[index].trigger = trigger
    forgetAutoProfile()
    saveProfiles()
  }

  /// 自动切换的条件改了、自动换上去的那套删了：从头挑
  private func forgetAutoProfile() {
    lastAutoProfile = nil
    defaults.removeObject(forKey: Prefs.menuBarTidyAutoProfile)
  }

  private func saveProfiles() {
    defaults.set(MenuBarSections.encodeProfiles(profiles), forKey: Prefs.menuBarTidyProfiles)
  }

  /// 小箭头菜单「一键还原…」：先问一句（和设置页同一段说明）
  private func confirmRestore() {
    let alert = NSAlert()
    alert.messageText = String(localized: "把菜单栏收纳改过的全部还原？")
    alert.informativeText = String(localized: Self.restoreExplanation)
    alert.addButton(withTitle: String(localized: "还原"))
    alert.addButton(withTitle: String(localized: "取消"))
    alert.buttons.first?.hasDestructiveAction = true
    NSApp.activate()
    guard alert.runModal() == .alertFirstButtonReturn else { return }
    restoreEverything()
  }

  /// 一键还原会做什么（设置页的确认框、小箭头菜单的弹框同一段）
  static let restoreExplanation: LocalizedStringResource =
    "所有图标都露出来、改回常显（先换回默认的配置档）；系统开关方式下 Kitty 关掉的 App 打开回来、换回白名单；图标间距改回系统默认；关掉演示模式。分组、配置档里存的名单、记下的菜单项都留着。"

  // MARK: - 小箭头

  static let symbol = "menubar.arrow.up.rectangle"

  /// 按偏好画上 / 拿掉小箭头，换方向：平时画在 Kitty 图标上（StatusItem 只在变了时重画）；Kitty 的图标藏着时退回单独一项
  private func applyChevron() {
    guard !isApplyingChevron else { return }
    isApplyingChevron = true
    defer { isApplyingChevron = false }
    let wants = isRunning && defaults.bool(forKey: Prefs.menuBarTidyChevron)
    let collapsed = state == .collapsed && block == nil
    let onKitty = wants && defaults.bool(forKey: Prefs.statusItemVisible)
    setArrow(onKitty ? StatusItem.Arrow(collapsed: collapsed) : nil)
    guard wants, !onKitty else {
      if let chevron { NSStatusBar.system.removeStatusItem(chevron) }
      chevron = nil
      return
    }
    if chevron == nil {
      let item = Self.rightmostItem(named: Self.chevronName)
      chevron = item
      item.button?.target = self
      item.button?.action = #selector(chevronClicked)
      item.button?.sendAction(on: [.leftMouseUp, .rightMouseUp])
      item.button?.setAccessibilityCustomActions([
        NSAccessibilityCustomAction(name: String(localized: "显示菜单")) { [weak self] in
          self?.showArrowMenu()
          return true
        }
      ])
    }
    guard let chevron, let button = chevron.button else { return }
    // 26 起能被 ⌘ 拖出菜单栏，系统记着「不显示」、重启也不回来
    if !chevron.isVisible { chevron.isVisible = true }
    let image = NSImage(
      systemSymbolName: collapsed ? "chevron.left" : "chevron.right",
      accessibilityDescription: collapsed
        ? String(localized: "显示收起的图标") : String(localized: "收起菜单栏图标"))?
      .withSymbolConfiguration(NSImage.SymbolConfiguration(pointSize: 12, weight: .semibold))
    image?.isTemplate = true
    button.image = image
    let tip = StatusItem.arrowTip(collapsed: collapsed, symbol: false)
    if button.toolTip != tip { button.toolTip = tip }
  }

  /// 建一个自家的状态栏项，照 Ice / Thaw 摆在最右（位置 0）：不写的话系统把新建的项放最左，15–26 上正好落在竖线左边、一收起就被
  /// 推出屏幕（A1）——小箭头、录制的「■」、没刘海时的活动都点不到了。27 上新建的一律排最左，写了也不碍事
  static func rightmostItem(named name: String) -> NSStatusItem {
    seatRightmost(name)
    let item = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
    item.autosaveName = name
    // 26 起能被 ⌘ 拖出菜单栏，系统按名字记着「不显示」
    if !item.isVisible { item.isVisible = true }
    return item
  }

  /// 系统没记着它的位置时写成最右（用户拖过的照用户的）
  static func seatRightmost(_ name: String) {
    let key = positionKey(name)
    if UserDefaults.standard.object(forKey: key) == nil {
      UserDefaults.standard.set(0, forKey: key)
    }
  }

  /// 15–26 没有刘海的屏上菜单栏满了：展开了也没地方画，系统一个都不摆，看着像点了没反应（别家 15.7 上的反馈）。等它们滑到位，隔半秒
  /// 看三次，该露出来的每次都整个排在 App 菜单底下或菜单栏外面，才收回去、改开面板；有一个落在空处就不动
  private func openPanelIfNoRoom(all: Bool) {
    guard Self.usesDividers, state != .collapsed, Permissions.isAccessibilityTrusted else { return }
    let mark = changes
    Task { [weak self] in
      await self?.settled()
      for _ in 0..<3 {
        try? await Task.sleep(for: .milliseconds(500))
        let menus = await MenuBarItems.appMenus(
          pid: NSWorkspace.shared.menuBarOwningApplication?.processIdentifier)
        // 正从面板、启动器点开一个的：这时收起来，拖到一半的、开着的弹窗就没了着落。用完了、只等着挪回去的不碍事
        guard let self, isRunning, changes == mark, state != .collapsed, !menus.isEmpty,
          !isOpening, !movingIcon, lent == nil || !popupOpen(), returning == nil,
          panel.panel?.isVisible != true,
          let strip = MenuBarItems.strip(at: anchorPoint),
          let top = NSScreen.screens.first?.frame.maxY
        else { return }
        let lines = dividers.lineFrames.map { MenuBarSections.topLeft($0, top: top) }
        let revealed = windows(strip, all: true).map(\.frame).filter { frame in
          guard !MenuBarSections.isLine(frame, lines: lines) else { return false }
          let section = dividers.section(of: frame)
          return section == .hidden || all && section == .alwaysHidden
        }
        let blocked =
          MenuBarItems.notchesInAXSpace()
          + MenuBarSections.replicated(menus, across: MenuBarItems.strips())
        guard !revealed.isEmpty,
          !revealed.contains(where: {
            MenuBarSections.isShown($0, strips: [strip], notches: blocked)
          })
        else { return }
      }
      guard let self, changes == mark, move(to: .collapsed, announce: false) else { return }
      Log.menuBarTidy.info("展开了没地方画，改开面板")
      openByArrow(all: all)
    }
  }

  /// 点小箭头开的面板。指针不在菜单栏上（读屏、键盘按的）：开在量得到的那个小箭头下面，不跟着指针跑到别的屏上
  private func openByArrow(all: Bool) {
    let hand =
      Self.pointerInMenuBar()
      ? nil : chevronFrame().map { NSPoint(x: $0.midX, y: $0.midY) }
    togglePanel(
      by: .arrow, pointer: hand ?? NSEvent.mouseLocation,
      scope: all && alwaysHiddenOn ? .alwaysHidden : .normal)
  }

  /// 收起、始终隐藏哪一段里有图标。15–26 照窗口看：有的 App 辅助功能读不到，它的图标也算
  private func concealedSections() -> Set<MenuBarSections.Section> {
    var found = icons().map(\.section)
    if Self.usesDividers {
      guard let strip = MenuBarItems.strip(at: anchorPoint),
        let top = NSScreen.screens.first?.frame.maxY
      else { return [.hidden, .alwaysHidden] }
      let lines = dividers.lineFrames.map { MenuBarSections.topLeft($0, top: top) }
      found += windows(strip, all: true).filter {
        !MenuBarSections.isLine($0.frame, lines: lines)
      }.compactMap { dividers.section(of: $0.frame) }
    }
    return Set(found).subtracting([.shown])
  }

  /// 单独的小箭头被点了：右键、⌃点是它的菜单，别的同点 Kitty 图标上的小箭头
  @objc private func chevronClicked() {
    let event = NSApp.currentEvent
    if StatusItem.showsMenu(
      type: event?.type, flags: event?.modifierFlags ?? [],
      pressedButtons: NSEvent.pressedMouseButtons, held: NSEvent.modifierFlags)
    {
      return showArrowMenu()
    }
    arrowClicked(option: (event?.modifierFlags ?? NSEvent.modifierFlags).contains(.option))
  }

  /// 点了 Kitty 图标上的小箭头（右键、⌃点由 StatusItem 交给 showArrowMenu）
  func arrowClicked(option: Bool) {
    // 27 睡醒解锁后，系统有时把同一下点击送来两次、只隔 1 毫秒（别家的日志）：开了又关，看着像点了没反应
    let now = CACurrentMediaTime()
    defer { arrowAt = now }
    guard isRunning, now - arrowAt > 0.1 else { return }
    // 27 上没给辅助功能就读不到有哪些图标，名单还空着，点了什么都不会露：开面板，里面请你去授权（Hidden Bar #576）
    let needsAccess =
      !Self.usesDividers && !Permissions.isAccessibilityTrusted
      && !sections.values.contains { $0 != .shown }
    // 用面板时，已经在菜单栏上露着（悬停、滚动、快捷键、麦克风展开的）：点它收起，同它的提示「收起菜单栏图标」。
    // 指针在菜单栏上（不是读屏按的）：看点的那块屏，27 上每块屏各有一份小箭头
    let point = Self.pointerInMenuBar() ? NSEvent.mouseLocation : nil
    if needsAccess || clickShowsPanel(at: point), state == .collapsed {
      if CACurrentMediaTime() - panelClosedAt < 0.4 { return }
      return openByArrow(all: option)
    }
    if state == .collapsed, !apps.isEmpty, !isScanning, block == nil, !isPresenting {
      // 没有可露的：说一声，不然点了像坏了。读不到图标的（没授权）照旧展开
      let hidden = concealedSections()
      if hidden.isEmpty || (!option && !hidden.contains(.hidden)) {
        let detail: LocalizedStringResource =
          hidden.isEmpty ? "在设置里把图标拖到「收起」那一排" : "按住 ⌥ 点，看始终隐藏的图标"
        island?.show(
          "没有收起的图标", detail: detail, tone: .info, symbol: Self.symbol,
          actions: [Island.Action("去设置", opens: true) { [weak self] in self?.openSettings() }])
        return
      }
    }
    toggle(all: option)
  }

  /// 点小箭头开面板还是在菜单栏上露出来（设置「点小箭头」）：自动 = 小箭头（点空白处时是点的那块屏）在有刘海的屏上时用面板
  private func clickShowsPanel(at point: NSPoint? = nil) -> Bool {
    switch MenuBarSections.Click(rawValue: defaults.string(forKey: Prefs.menuBarTidyClick) ?? "")
      ?? .auto
    {
    case .bar: false
    case .panel: true
    case .auto:
      // 没给辅助功能时面板读不到图标，只会请你去授权；15–26 的分隔线不要授权，在菜单栏上照样露得出来
      if !Permissions.isAccessibilityTrusted {
        false
      } else {
        (point.flatMap(NSScreen.containing)
          ?? chevronFrame().flatMap { frame in
            NSScreen.screens.first { $0.frame.intersects(frame) }
          } ?? NSScreen.main).map { Island.notchRect(of: $0) != nil } ?? false
      }
    }
  }

  /// 小箭头在屏幕上的位置：单独的那一项露着就是它，不然是 Kitty 图标上的那一块
  private func chevronFrame() -> NSRect? {
    if let chevron, chevron.isVisible, let frame = chevron.placedFrame { return frame }
    return arrowFrame()
  }

  /// 小箭头的右键菜单（从小箭头下面弹）
  func showArrowMenu() {
    guard isRunning else { return }
    let menu = NSMenu()
    menu.autoenablesItems = false
    func add(_ title: String, enabled: Bool = true, _ run: @escaping () -> Void) {
      let item = NSMenuItem(
        title: title, action: #selector(ClosureMenuTarget.fire), keyEquivalent: "")
      let target = ClosureMenuTarget(run)
      item.target = target
      item.representedObject = target
      item.isEnabled = enabled
      menu.addItem(item)
    }
    add(
      String(
        localized: "menuBarTidy.menu.collapse", defaultValue: "收起", comment: "小箭头右键菜单的一项：把图标收起来"),
      enabled: state != .collapsed
    ) { [weak self] in self?.collapse() }
    add(String(localized: "显示收起的图标"), enabled: state != .expanded) { [weak self] in self?.expand() }
    add(String(localized: "打开面板")) { [weak self] in self?.togglePanel(by: .arrow) }
    add(
      String(
        localized: "menuBarTidy.menu.showAll", defaultValue: "全部显示",
        comment: "小箭头右键菜单的一项：连始终隐藏的一起露出来"),
      enabled: state != .expandedAll
    ) { [weak self] in
      self?.expand(all: true)
    }
    menu.addItem(.separator())
    add(String(localized: "演示模式")) { [weak self] in self?.togglePresenting() }
    menu.items.last?.state = isPresenting ? .on : .off
    if profiles.count > 1 {
      let submenu = NSMenu()
      for entry in profiles {
        let title = entry.name.isEmpty ? String(localized: "默认") : entry.name
        let item = NSMenuItem(
          title: title, action: #selector(ClosureMenuTarget.fire), keyEquivalent: "")
        let target = ClosureMenuTarget { [weak self] in self?.switchProfile(to: entry.name) }
        item.target = target
        item.representedObject = target
        item.state = entry.name == profile ? .on : .off
        submenu.addItem(item)
      }
      let holder = NSMenuItem(title: String(localized: "配置档"), action: nil, keyEquivalent: "")
      holder.submenu = submenu
      menu.addItem(holder)
    }
    menu.addItem(.separator())
    add(String(localized: "一键还原…")) { [weak self] in self?.confirmRestore() }
    add(String(localized: "菜单栏收纳设置…")) { [weak self] in self?.openSettings() }
    // 顶边同 Kitty 图标的菜单：按图标下沿算，27.3 刘海屏上顶进菜单栏里，头几项被收进滚动箭头
    if let button = chevron?.button, let point = StatusItem.menuPoint(under: button, x: 0) {
      menu.popUp(positioning: nil, at: point, in: nil)
    } else {
      popArrowMenu(menu)
    }
  }
}

/// 菜单项点了跑一个闭包（菜单项的 representedObject 拿着它）
private final class ClosureMenuTarget: NSObject {
  private let run: () -> Void
  init(_ run: @escaping () -> Void) { self.run = run }
  @objc func fire() { run() }
}
