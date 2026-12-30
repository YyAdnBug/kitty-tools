// 启动台的总控（SPEC §5）：热键 / 菜单栏 / 现有启动器 / 触发角都调 toggle()。管本机 App 目录的刷新、
// 布局的读写（Prefs.launchpadLayout，JSON 字符串）、第一次用的默认排法、面板的建立与释放、打开 App。
// 不激活本 App（mac-overlay-panel 的规矩）；和别的浮层互斥由 AppDelegate 的 willOpen / hidePanels 接线。
// 面板收起后放掉窗口和界面（R11）。图标在后台画成位图、常驻（2026-10-18 真机反馈「第一次打开卡一阵」，用户定的常驻）；
// 背景是那块屏的壁纸模糊后的样子（LaunchpadWallpaper），第一次自动导入旧布局时岛上先挂「正在排列…」。
// 触控板捏合（TouchpadWatcher）和触发角（LaunchpadCorner）也由它拿着：applySettings() 按偏好和系统手势开关起停。
// 2026-10-19 起捏合跟手（GESTURE.md A）：认到开始捏就建面板（透明、不收鼠标、不拿键盘），画面跟着手指走，松手按进度和速度
// 打开（这时才 makeKey）或缩回；开着时张开手指同样跟手收起。所有入口的开关都由那块面板的 `LaunchpadZoom` 走同一条弹簧。
// 2026-10-18 四批评审之后：面板先出、刘海岛的提示后出（F14）；收起的簿记按窗口记，旧的收晚到也只会收走自己（F20）；
// 内容晚一拍再拆（F21）；删 App 走 NSWorkspace.recycle、失败带「在访达里看」（F22）；失去 key 时看新 key 是不是自己的（F23）；
// 布局「存过但读不出来」时原文另存、这次只在内存里用默认排法（F27）；撤销存在偏好里，重启后还能用一次（F41）；
// App 目录在后台扫、扫完接上，导入也在后台（F31）。
// 只在 macOS 26 起有（`isAvailable`，2026-10-19 用户定）：15 上系统自带启动台，我们的整个藏起来、什么都不起。

import AppKit
import SwiftUI

@MainActor
final class Launchpad {
  /// 只在 macOS 26 起有：系统自带的启动台 15 是最后一版（26 删了），15 上用系统的、我们的整个藏起来——菜单栏、启动器、
  /// 快捷键页、速查表、设置侧栏都没有它，快捷键不注册，不扫目录、不起捏合和触发角。排法和快捷键照旧存着、导出导入照旧带上（升到 26 就出来）
  nonisolated static let isAvailable: Bool = {
    if #available(macOS 26, *) { return true }
    return false
  }()

  /// 这台系统有、功能开关也开着（设置 › 通用 › 功能，Feature）
  static var isOn: Bool { Feature.launchpad.isOn }

  /// 刘海岛（打不开 App、导入 / 恢复默认的结果）
  var island: Island?
  /// 启动器的使用记录（2026-11-10）：搜索按它排，打开成功记一次（搜着时连输入一起记，直接点格子只记全局）
  var usage: LauncherUsage?
  /// 现在能不能打开（截图框选、录屏、状态屏、正在录快捷键…时不能）
  var canOpen: () -> Bool = { true }
  /// 打开之前把别的浮层收起（主界面、剪贴板、启动器、选状态、快速记一条、翻译浮窗）
  var willOpen: () -> Void = {}
  /// 打开系统设置 › 触控板（捏合让给系统时岛上的按钮，U5）
  var openTrackpadSettings: () -> Void = {}
  private(set) var isOpen = false
  /// 打开中的窗口 / 收起的簿记（F20：按窗口记，不信一个全局代号）
  private let book = LaunchpadWindowBook()
  private var panel: LaunchpadPanel? { book.panel as? LaunchpadPanel }
  /// 这一次打开：打开前点开的慢 App 启动完抢走键盘时拿回来、不收（Shell/LaunchSteal.swift）；收起就放掉
  private var launchSteal: LaunchSteal?
  private var model: LaunchpadModel?
  private var catalog: [LaunchpadProjectApp] = []
  private var signature: [Date?] = []
  /// 上次扫目录的时刻：超过 5 分钟打开时在后台再扫一次（子文件夹里新装、升级的顶层目录修改时间不变，第三轮体检 U4）
  private var scannedAt: Date?
  private var screen: NSScreen?
  private let icons = LaunchpadIcons(synchronous: false)
  private let wallpaper = LaunchpadWallpaper()
  /// 上一次打开看的是第几页（F24：关掉再开回到那一页）
  private var lastPage = 0
  private var prepareTask: Task<Void, Never>?
  private var importTask: Task<Void, Never>?
  /// 本次打开是「还没存过布局」：等目录扫完（或马上）自动按系统旧库导入一次
  private var pendingAutoImport = false
  /// 正在拖 / 正在搜时扫完的目录还没并进布局（G14）
  private var mergePending = false
  /// 上一次导入 / 恢复默认之前的布局：设置页和岛上的「撤销」用它（只留一份；存在偏好里，重启后还在，F41）
  private var undoLayout: LaunchpadLayout?
  /// 上一次导入 / 恢复默认换上去的排法（这次运行里的）：还是它就说明中间没动过，见 keepForUndo
  private var placedLayout: LaunchpadLayout?
  /// 换屏 / 拔掉屏的通知：总控和 App 同寿命，不注销（deinit 是 nonisolated，碰不了它）
  private var screenObserver: NSObjectProtocol?
  /// 触控板捏合（SPEC §5.6，R7）：功能开着就注册回调；系统的捏合开着时认到也不打开（开始捏的那一刻读系统设置）
  private let touchpad = TouchpadWatcher()
  /// 触发角（SPEC §5.7，R8）
  private let corner = LaunchpadCorner()
  /// 开着时数触控板上的手指：三指拖移翻页、触控板上拖着翻页抬手就松手（2026-12-11）
  private let fingers = LaunchpadFingers()
  /// 现在这块面板的开 / 收进度（窗口透明度 + 上面那层的缩放）；收起时交给那块面板自己走完
  private var zoom: LaunchpadZoom?
  /// 正在跟手的那一下：捏合 = 正在打开，张开 = 正在收起；nil = 没在跟
  private var pinchTracking: PinchRecognizer.Gesture?
  /// 捏合建的面板还没定开不开（松手走完才算打开）：这期间不自动导入、不出提示
  private var awaitingCommit = false
  /// 捏合打开时先压着的提示（排列读不出来）：松手定了打开才出，捏一下又退回去的不出
  private var deferredNotice: (() -> Void)?
  /// 跟手时看触控板还有没有在报帧：设备中途断开（妙控板没电）就收不到松手了
  private var pinchWatchdog: Task<Void, Never>?
  /// 调度中心开着时打开的：在等它退干净（这期间面板不收鼠标、不拿键盘，`waitForMissionControl`）
  private var missionControlWait: Task<Void, Never>?
  /// 认到了捏合、却因为系统的捏合手势开着让给了系统，还没说过（U5）：下次打开启动台时岛上说一次。不当场说——
  /// 系统的「应用程序」那一屏这时正盖着，岛出来也看不见
  private var owesPinchHint = false

  init() {
    undoLayout = LaunchpadUndo.load(from: .standard)
    touchpad.onPinch = { [weak self] event in self?.pinch(event) }
    corner.onTrigger = { [weak self] in
      guard let self, canOpen(), !isOpen else { return }
      open()
    }
    corner.isLaunchpadOpen = { [weak self] in self?.isOpen ?? false }
    fingers.onLift = { [weak self] in self?.model?.fingersLifted() }
    screenObserver = NotificationCenter.default.addObserver(
      forName: NSApplication.didChangeScreenParametersNotification, object: nil, queue: .main
    ) { [weak self] _ in
      MainActor.assumeIsolated {
        guard let self else { return }
        // 换屏 / 拔掉屏：全屏面板跟着收起（下次按鼠标所在的屏重新开，SPEC R9），触发角重新摆
        if self.isOpen { self.close(animated: false) }
        self.applyCorner()
      }
    }
  }

  // MARK: 打开 / 收起

  func toggle(fromDock: Bool = false) {
    if isOpen { close(animated: true) } else { open(fromDock: fromDock) }
  }

  /// 打开；`interactive` = 捏合开始时建的（跟着手指走，松手才定开不开）。返回真的建了面板没有
  @discardableResult
  func open(interactive: Bool = false, fromDock: Bool = false) -> Bool {
    guard !isOpen else { return false }
    guard Self.isOn else { return false }
    guard canOpen() else {
      Log.launchpad.warning("打不开（canOpen 不让）")
      NSSound.beep()
      return false
    }
    // 调度中心开着：先让它退。启动台照常马上出来，退干净之前不收鼠标、不拿键盘（`waitForMissionControl`）
    let missionControl = LaunchpadMissionControl.isActive()
    Log.launchpad.info("打开\(interactive ? "（捏合）" : "")\(missionControl ? " · 先退调度中心" : "")")
    if missionControl { LaunchpadMissionControl.dismiss() }
    willOpen()
    prepare()
    // 已经画好的不再画；启动时启动台还关着、刚打开的话这里补上
    icons.prewarm(catalog, pixelSize: Self.iconPixelSize)
    guard let screen = NSScreen.underMouse else { return false }
    self.screen = screen
    let capacity = Self.capacity
    let stored = LaunchpadLayout.stored(in: .standard)
    let plan = LaunchpadLayout.openingPlan(
      stored: stored, apps: layoutApps.map(\.ref), defaults: Self.defaultApps(layoutApps),
      capacity: capacity, recall: recall, keepsGaps: Self.keepsGaps)
    let layout = plan.layout
    recall = plan.recall
    var notice: (title: LocalizedStringResource, detail: LocalizedStringResource?, symbol: String)?
    if case .unreadable(let text) = stored {
      // 存过、读不出来：原文另存一份，这次只在内存里用默认排法，**不写盘**（用户第一次改动才写，F27）
      UserDefaults.standard.set(text, forKey: Prefs.launchpadLayoutUnreadable)
      notice = (
        title: LocalizedStringResource("排列读不出来，先按默认排法打开"),
        detail: LocalizedStringResource("原来的排布另存了一份，没有被覆盖"),
        symbol: "exclamationmark.triangle"
      )
    }
    if case .missing = stored {
      // 第一次打开（还没存过布局）：面板先出，这一帧过去再按系统旧启动台导入（SPEC §3.6 / R9，F31）
      pendingAutoImport = true
    }
    if plan.shouldSave { save(layout) }
    mergePending = false
    // 独立图标打开时，网格、页点和拖动坐标都给程序坞让出位置，壁纸仍铺满屏幕。
    let visibleFrame = fromDock ? screen.visibleFrame : nil
    let model = LaunchpadModel(
      layout: layout, catalog: catalog, icons: icons, columns: Self.columns, rows: Self.rows,
      screenSize: (visibleFrame ?? screen.frame).size, startPage: lastPage)
    model.onClose = { [weak self] in self?.close(animated: true) }
    // 只认现在这块的：收起途中的旧面板还是 key，按 ↩ 打开 App 时别把新开的（正在捏的那块）收掉
    model.onOpenApp = { [weak self, weak model] app in
      guard let self, let model, model === self.model else { return }
      self.open(app, query: model.isSearching ? model.query : "")
    }
    model.boost = { [weak self] item, query in
      self?.usage?.boost(for: item, query: query) ?? (0, 0)
    }
    model.frequent = frequentApps(limit: Self.columns)
    model.keepsGaps = Self.keepsGaps
    model.smoothPaging = UserDefaults.standard.bool(forKey: Prefs.launchpadSmoothPaging)
    model.reversesWheel = UserDefaults.standard.bool(forKey: Prefs.launchpadWheelReversed)
    model.onLayoutChange = { [weak self] layout in self?.save(layout) }
    model.appAliasesText = { UserDefaults.standard.string(forKey: Prefs.launcherAppAliases) ?? "" }
    model.onDeleteApp = { [weak self] app in self?.delete(app) }
    model.onReveal = { [weak self] app in
      Log.launchpad.info("菜单：在访达中显示")
      self?.close(animated: true)
      NSWorkspace.shared.activateFileViewerSelecting([app.url])
    }
    model.onHide = { [weak self] app, hidden in self?.setHidden(app, hidden) }
    model.onDissolve = { [weak self] folder, before in
      guard let self else { return }
      setUndoLayout(before)
      island?.show(
        "已解散「\(folder.name)」", detail: "里面的 App 放回了网格", symbol: "square.grid.3x3",
        actions: undoAction(after: before))
    }
    model.folderName = { first, second in
      LaunchpadCatalog.folderName(first: first, second: second)
    }
    // 壁纸：做过的直接用；没做过（第一次、换了壁纸）后台做好再换上，这次先是系统毛玻璃
    let blurred = wallpaper.image(for: screen) { [weak model] images in
      model?.wallpaperLight = images.light
      model?.wallpaper = images.full
    }
    model.wallpaperLight = blurred?.light
    model.wallpaper = blurred?.full
    // 先停在「收着」：面板第一帧画完再走（present）
    model.zoom = 0
    // 打开这一刻按着的键（用带 ⌥ 的快捷键打开的）：松开它们不算按下 ⌥（E24⑥）
    model.modifiers = NSEvent.modifierFlags.intersection(LaunchpadModel.modifierKeys)
    self.model = model
    model.fingersOnTrackpad = { [fingers] in fingers.count }
    fingers.start()
    let panel = LaunchpadPanel(frame: screen.frame, model: model, visibleFrame: visibleFrame)
    let zoom = LaunchpadZoom(host: panel.contentView)
    zoom.apply = { [weak panel, weak model] value in
      panel?.alphaValue = value
      model?.zoom = value
    }
    self.zoom = zoom
    panel.onNavigate = { [weak model] direction in model?.navigate(direction) }
    panel.onReturn = { [weak model] in model?.returnPressed() }
    panel.onCancel = { [weak model] in model?.cancel() }
    panel.onFirstPage = { [weak model] in model?.firstPage() }
    panel.onLastPage = { [weak model] in model?.lastPage() }
    panel.onCloseRequest = { [weak model] in model?.requestClose() }
    panel.onFlagsChanged = { [weak model] flags in model?.optionChanged(flags) }
    // 拿到键盘时再对一次（E24⑥）：打开到当 key 之间（捏合跟手、等调度中心退掉）松开的 ⌥ 收不到 flagsChanged，
    // 不对的话还当它按着、吃掉下一次单按 ⌥
    panel.onBecomeKey = { [weak model] in
      model?.modifiers = NSEvent.modifierFlags.intersection(LaunchpadModel.modifierKeys)
    }
    // 只认现在这块：收起途中的旧面板走完 orderOut 时也会失去 key，那时新开的那块（捏合建的，还没当过 key）不能被当成「别的 App 到前台」收掉
    panel.onResignKey = { [weak self, weak panel] in
      guard let self, let panel, panel === self.panel else { return }
      self.panelResignedKey()
    }
    panel.onSearchClick = { [weak model] in model?.searchClicked() }
    panel.onDragToDock = { [weak self] in self?.close(animated: true) }
    model.onShowMenu = { [weak panel] target, point in panel?.showMenu(target, at: point) }
    model.onSearchFocus = { [weak panel] focused in panel?.setSearchFocus(focused) }
    model.onSettled = { [weak self] in self?.applyPending() }
    book.adopt(panel)
    isOpen = true
    launchSteal = LaunchSteal()
    // 岛在面板之后出：面板一 orderFrontRegardless 就盖满屏，先出岛会被盖住（F14）
    let showNotice: (() -> Void)? = notice.map { notice in
      { [weak self] in
        self?.island?.show(
          notice.title, detail: notice.detail, symbol: notice.symbol)
      }
    }
    // 捏合建的：提示和第一次自动导入等松手定了打开再做（捏一下又退回去的不该导入布局、挂提示）
    awaitingCommit = interactive
    deferredNotice = interactive ? showNotice : nil
    LaunchpadOpenSequence.run(
      present: {
        present(panel, zoom: zoom, interactive: interactive, holdKey: missionControl)
      },
      notice: interactive ? nil : showNotice)
    if missionControl { waitForMissionControl(panel) }
    if !interactive {
      // 先看要不要说捏合的事、再起第一次导入：导入一起来就把 pendingAutoImport 清掉了，看不出这次岛上会挂导入的进度和结果
      tellPinchYieldedIfOwed(notice: showNotice != nil)
      autoImportIfNeeded()
    }
    return true
  }

  /// 「捏合让给了系统」这次说不说（纯函数，U5）
  enum PinchHint: Equatable {
    /// 现在说
    case tell
    /// 这次岛上有别的话（排列读不出来的提示、第一次导入的进度和结果，会把它顶掉）：留到下次打开
    case later
    /// 不欠了（没欠过，或者系统的捏合这期间已经关了）
    case drop
  }

  static func pinchHint(owed: Bool, notice: Bool, importing: Bool, systemPinchOn: Bool)
    -> PinchHint
  {
    guard owed, systemPinchOn else { return .drop }
    return notice || importing ? .later : .tell
  }

  /// 捏合让给过系统、还没说过（U5）：岛上说一次，带「打开触控板设置」，记下说过了（偏好，不注册默认值）。
  /// 这次打开岛上已经有别的话（排列读不出来、要做第一次导入）就留到下次。在 autoImportIfNeeded 之前调
  private func tellPinchYieldedIfOwed(notice: Bool) {
    guard owesPinchHint else { return }
    switch Self.pinchHint(
      owed: true, notice: notice,
      // 第一次打开、本机有旧库：这次会挂「正在按原来的启动台排列…」再换成结果（没有旧库的不出岛，U13⑦）
      importing: pendingAutoImport && LaunchpadImport.systemDatabaseExists(),
      systemPinchOn: systemPinchIsOn)
    {
    case .later: return
    case .drop:
      owesPinchHint = false
      return
    case .tell: owesPinchHint = false
    }
    UserDefaults.standard.set(true, forKey: Prefs.launchpadPinchYieldTold)
    if TrackpadSystemGesture.usesDockPinchSetting {
      island?.show(
        "捏合打开的是系统的应用程序视图",
        detail: "要用捏合打开启动台，复制命令到「终端」里运行，关掉系统的应用程序捏合",
        tone: .info, symbol: "hand.pinch",
        actions: [.init("复制命令") { [weak self] in self?.copyPinchCommand() }])
    } else {
      // 27 上「App」（捏拢）和「显示桌面」（张开）共用系统的一个捏合手势：只开着显示桌面时捏合也让给系统，所以两行都要关
      island?.show(
        "捏合交给了系统",
        detail: "要用捏合打开启动台，到 系统设置 › 触控板 › 更多手势 里把「App」和「显示桌面」都关掉",
        tone: .info, symbol: "hand.pinch",
        actions: [.init("打开触控板设置", opens: true) { [weak self] in self?.openTrackpadSettings() }])
    }
  }

  /// macOS 26 关掉系统应用程序捏合的命令，复制给用户自己去「终端」里运行（Kitty 不替用户执行、不自己重启程序坞）。
  /// 设置 › 启动台的「复制命令」也走这里
  func copyPinchCommand() {
    Paster.write(string: TrackpadSystemGesture.disableSpotlightCommand, record: true)
    island?.show(
      "已复制命令", detail: "粘贴到「终端」里运行，程序坞会重启一下", tone: .info, symbol: "doc.on.doc")
  }

  /// 调度中心开着时打开的：它给窗口画的 ✕ 会盖在启动台上面、还点得到（调度中心不是普通窗口，层级调高也盖不住），所以先让它退；
  /// 面板照常马上出来（和它的退场一起淡入），但**等它退干净（WindowManager 那块 19 层窗口没了）才收鼠标、拿键盘**——
  /// 退场还没走完面板就 makeKey，WindowManager 的窗口排序会被打乱：之后某个应用的窗口一直压在最上面、切到别的应用也盖不过它，
  /// 要重启 WindowManager 才好（2026-10-19 真机两次）。独立小程序分开试过：光让它退、等退干净再盖面板、马上盖但退干净再 makeKey 都不乱。
  /// 1.5 s 还没退掉（真机见过一次第一下没退掉）就把启动台收起来：别拿着键盘压在调度中心上面
  private func waitForMissionControl(_ panel: LaunchpadPanel) {
    missionControlWait?.cancel()
    missionControlWait = Task { [weak self, weak panel] in
      var gone = false
      for _ in 0..<30 {
        try? await Task.sleep(for: .milliseconds(50))
        if Task.isCancelled { return }
        if !LaunchpadMissionControl.isActive() {
          gone = true
          break
        }
      }
      guard let self, let panel, panel === self.panel else { return }
      self.missionControlWait = nil
      guard gone else {
        self.close(animated: true)
        return
      }
      // 捏合建的还没松手：松手走完时再拿（`finishPinch`）
      if !self.awaitingCommit { self.activate(panel) }
    }
  }

  /// 收起；animated = false 用于打开别的窗口 / 截图 / 状态屏之前（不能留一块全屏面板盖着）
  func close(animated: Bool) {
    close(animated: animated, velocity: 0, forward: true)
  }

  /// `velocity`：开 / 收进度每秒变多少（张开松手时接着手指的速度）；`forward` = false 是捏到一半松手、倒着走打开那一段
  private func close(animated: Bool, velocity: Double, forward: Bool) {
    guard let panel = book.beginClose() as? LaunchpadPanel else { return }
    Log.launchpad.info("收起\(forward ? "" : "（捏到一半松手）")")
    // 这块面板的模型在这里就取：走完的时候 self.model 可能已经是后来又开的那块的（G20）
    let closingModel = model
    lastPage = model?.page ?? lastPage
    model?.beginClosing(forward: forward)
    isOpen = false
    launchSteal?.end()
    launchSteal = nil
    if awaitingCommit {
      // 捏一下又退回去：没真的打开过，第一次自动导入留到下次真打开（那时还没存过布局，会再排上）
      pendingAutoImport = false
      awaitingCommit = false
    }
    pinchTracking = nil
    pinchWatchdog?.cancel()
    missionControlWait?.cancel()
    missionControlWait = nil
    deferredNotice = nil
    // 触发角：开着的时候离开角收不到事件，收起时鼠标不在角里就重新武装（不然要再离开一次才推得开）
    corner.launchpadDidClose()
    fingers.stop()
    // 走的这一段里点击落到后面去（面板已经在淡掉了）
    panel.ignoresMouseEvents = true
    let zoom = self.zoom
    self.zoom = nil
    // 照 macOS 15：图标往前放大、整块淡掉（减弱动态效果时只淡掉，界面不缩）。这一份跟着这块面板走完，新开的面板用新的一份
    if animated, let zoom {
      zoom.onSettled = { [weak self] _ in self?.finishClose(panel, model: closingModel) }
      zoom.settle(to: 0, velocity: velocity, duration: LaunchpadZoom.closeDuration)
    } else {
      zoom?.stop()
      finishClose(panel, model: closingModel)
    }
  }

  /// 收尾按**窗口**做（F20）：哪怕收起动画还没完又打开了一块新的，晚到的 completion 也只收走自己；
  /// 内容和模型晚一拍再拆——收起可能是在这个面板的手势 / 按键回调里进来的（F21）
  private func finishClose(_ panel: LaunchpadPanel, model closingModel: LaunchpadModel?) {
    // 正从这块面板往程序坞里拖 App：起手的面板先没了，系统的拖曳就断了。这时它已经淡到看不见、不接鼠标，松手再收
    guard !panel.isDraggingToDock else {
      panel.onDragEnd = { [weak self] in self?.finishClose(panel, model: closingModel) }
      return
    }
    panel.orderOut(nil)
    // 这块面板的模型（收起那一刻取的）：晚一拍拆的时候只放它自己的（中间又开了一块新的，新模型不能被放掉，G20）
    DispatchQueue.main.async { [weak self] in
      // 面板在这里强持一拍：非动画收起时它在那一轮自动释放池倒掉时就没了，原来的 weak 拿不到、模型一直放不掉
      panel.contentView = nil
      guard let self, let closingModel, self.model === closingModel, !self.isOpen else { return }
      self.model = nil
    }
  }

  /// 打开：整块（壁纸和上面的图标）跟着窗口淡入，图标同时从 1.1 倍缩回原大（照 macOS 15），都由 `zoom` 一个数管。
  /// 淡入只在窗口上做一次：原来界面里再淡一遍，两层透明度相乘，开头那段几乎看不见、像是晚了一拍才出来。
  /// 捏合开始建的（`interactive`）：不收鼠标、不拿键盘，跟着手指走，松手定了打开才 `activate`；
  /// `holdKey`：调度中心还在退，退干净了再 `activate`（`waitForMissionControl`）
  private func present(
    _ panel: LaunchpadPanel, zoom: LaunchpadZoom, interactive: Bool, holdKey: Bool
  ) {
    panel.alphaValue = 0
    panel.ignoresMouseEvents = interactive || holdKey
    panel.orderFrontRegardless()
    panel.layoutIfNeeded()
    if !interactive, !holdKey { activate(panel) }
    // 先把第一帧画好（建界面、上百个图标的图层，这一下最重），动画从画好之后才开始算：不然开头几帧被这一下吃掉，看着是跳出来的
    panel.displayIfNeeded()
    if interactive {
      zoom.track { [weak self] in self?.touchpad.pinchProgress ?? 0 }
    } else {
      zoom.settle(to: 1, duration: LaunchpadZoom.openDuration)
    }
  }

  /// 拿键盘：收鼠标、当 key、焦点进搜索框（initialFirstResponder，CommandTextField 挂进窗口时登记的；一打开就能打字，R3）
  private func activate(_ panel: LaunchpadPanel) {
    panel.ignoresMouseEvents = false
    panel.makeKey()
    if !(panel.firstResponder is NSText), let first = panel.initialFirstResponder {
      panel.makeFirstResponder(first)
    }
  }

  // MARK: 捏合跟手

  /// 识别器的三件事（已经在主线程）：开始捏（关着时）→ 建面板跟手；开始张开（开着时）→ 跟手收；松手 / 取消 → 走完或退回去
  private func pinch(_ event: PinchRecognizer.Event) {
    switch event {
    case .began(.pinch):
      guard pinchTracking == nil, !isOpen, canOpen() else { return }
      // 系统手势可能在监听起来之后才被打开：认到的那一刻再读一次（F13）；让给系统的，第一次记下、下次打开时说（U5）
      guard !systemPinchIsOn else {
        if !UserDefaults.standard.bool(forKey: Prefs.launchpadPinchYieldTold) {
          owesPinchHint = true
        }
        return
      }
      guard open(interactive: true) else { return }
      pinchTracking = .pinch
      watchPinch()
    case .began(.spread):
      guard pinchTracking == nil, isOpen, let model, !model.isClosing, let zoom else { return }
      pinchTracking = .spread
      model.zoomForward = true
      zoom.track { [weak self] in 1 - (self?.touchpad.pinchProgress ?? 0) }
      watchPinch()
    case .ended(let gesture, let progress, let velocity):
      guard pinchTracking == gesture else { return }
      pinchTracking = nil
      finishPinch(
        gesture, completes: PinchRecognizer.completes(progress: progress, velocity: velocity),
        velocity: velocity)
    case .cancelled(let gesture):
      guard pinchTracking == gesture else { return }
      pinchTracking = nil
      finishPinch(gesture, completes: false, velocity: 0)
    }
  }

  /// 松手之后走到哪（纯函数，单测）：`velocity` 是捏合 / 张开的进度每秒变多少。打开那一段 zoom 就是进度；
  /// 收起那一段 zoom = 1 − 进度，速度反号。`forward` 只对走到 0 有意义：张开收起往前冲出去，捏一半退回是倒着走打开那一段
  nonisolated static func release(
    _ gesture: PinchRecognizer.Gesture, completes: Bool, velocity: Double
  ) -> (target: Double, velocity: Double, forward: Bool) {
    switch (gesture, completes) {
    case (.pinch, true): (1, velocity, false)
    case (.pinch, false): (0, velocity, false)
    case (.spread, true): (0, -velocity, true)
    case (.spread, false): (1, -velocity, true)
    }
  }

  private func finishPinch(_ gesture: PinchRecognizer.Gesture, completes: Bool, velocity: Double) {
    pinchWatchdog?.cancel()
    guard let panel, let zoom else { return }
    let end = Self.release(gesture, completes: completes, velocity: velocity)
    if end.target == 0 {
      close(animated: true, velocity: end.velocity, forward: end.forward)
      return
    }
    zoom.settle(to: 1, velocity: end.velocity, duration: LaunchpadZoom.openDuration)
    guard gesture == .pinch else { return }
    // 定了打开：拿键盘（调度中心还在退的话等它退干净再拿），压着的提示和第一次自动导入这时才做
    awaitingCommit = false
    if missionControlWait == nil { activate(panel) }
    deferredNotice?()
    deferredNotice = nil
    autoImportIfNeeded()
  }

  /// 跟手期间每 0.5 s 看一眼触控板还在不在报帧（手指放着不动也一直有帧）：没涨 = 设备断了 / 监听没了，等不到松手，当取消。
  /// 不然面板半透明地挂着、不收鼠标也不拿键盘，Esc 都到不了它
  private func watchPinch() {
    pinchWatchdog?.cancel()
    pinchWatchdog = Task { [weak self] in
      var last = Touchpad.framesSeen
      while !Task.isCancelled {
        try? await Task.sleep(for: .milliseconds(500))
        guard !Task.isCancelled, let self, let gesture = self.pinchTracking else { return }
        let now = Touchpad.framesSeen
        if now == last {
          self.pinchTracking = nil
          self.finishPinch(gesture, completes: false, velocity: 0)
          return
        }
        last = now
      }
    }
  }

  /// 面板失去 key（F23）：新的 key 窗口不是自己的（确认框的 sheet、文件夹上弹出的东西）才收起。
  /// 打开 App 时那个 App 自己会变 key，这时也要收——它不挂在面板上，判断照样成立。
  /// 例外（2026-12-08 面板焦点）：打开启动台之前点开的慢 App 启动完自己跳上来，不收、把键盘拿回来（LaunchSteal 判，50 ms 后才知道）
  private func panelResignedKey() {
    guard isOpen, let panel, let launchSteal else { return }
    // 等这一轮 key 的交接走完再看：resignKey 发出来的时候 NSApp.keyWindow 可能还是自己
    launchSteal.keyLost(by: panel) { [weak self, weak panel] in
      guard let self, self.isOpen, let panel, panel === self.panel else { return }
      guard LaunchpadPanelShouldClose.onResign(key: NSApp.keyWindow, own: panel) else { return }
      self.close(animated: false)
    }
  }

  // MARK: 本机 App 目录

  /// 扫目录（启动时预热一次，打开时按目录修改时间决定要不要重扫，超过 5 分钟也重扫：接住子文件夹里新装、升级的，U4）。
  /// 真正的扫描在后台（F31），不挡打开；扫完接上：已经开着的话把新目录喂给模型、新装的接在最后。
  func prepare() {
    guard Self.isAvailable else { return }
    let signature = AppCatalog.signature()
    let fresh = scannedAt.map { Date.now.timeIntervalSince($0) <= LauncherModel.rescanInterval }
    if !catalog.isEmpty, signature == self.signature, fresh == true {
      // 功能开关刚打开（关着时放掉了图标）：缺的在后台补画，第一次打开不用等
      if Self.isOn { icons.prewarm(catalog, pixelSize: Self.iconPixelSize) }
      autoImportIfNeeded()
      return
    }
    self.signature = signature
    scannedAt = .now
    prepareTask?.cancel()
    prepareTask = Task { [weak self] in
      let apps = await LaunchpadCatalog.loadInBackground()
      guard !Task.isCancelled, let self else { return }
      let changed = self.catalog.map(\.id) != apps.map(\.id)
      self.catalog = apps
      // 卸掉的 App 的位图放掉（B3）
      self.icons.prune(keeping: apps)
      // 图标在后台画好、常驻：打开时只贴位图（新装的、升级换了图标的只补画它自己）。启动台关着时不画（约 15 MB），开了以后第一次打开再补
      if Self.isOn {
        self.icons.prewarm(apps, pixelSize: Self.iconPixelSize)
        if let screen = NSScreen.main { _ = self.wallpaper.image(for: screen) { _ in } }
      }
      if let model = self.model {
        model.adopt(catalog: apps)
        if changed, self.isOpen, !self.pendingAutoImport { self.mergeCatalogIntoOpenModel() }
      }
      self.autoImportIfNeeded()
    }
  }

  /// 扫完 / 导入完把目录喂进去（模型里按 id 找 App）。正在拖 / 正在搜时先压着，松手 / 清空搜索时接上（G14）
  private func mergeCatalogIntoOpenModel() {
    guard let model else { return }
    guard model.drag == nil, !model.isSearching else {
      mergePending = true
      return
    }
    mergePending = false
    let merged = model.layout.merged(
      apps: layoutApps.map(\.ref), capacity: Self.capacity, recall: recall,
      keepsGaps: Self.keepsGaps)
    recall = merged.recall
    let updated = merged.layout
    guard updated != model.layout else { return }
    model.replace(layout: updated)
    save(updated)
  }

  /// 换一份布局进开着的模型：正在拖的话模型压到松手再换，换上时再存一次盘（G26 / B4，`LaunchpadModel.replaceWhenIdle`）
  private func replaceOpenLayout(_ layout: LaunchpadLayout) {
    model?.replaceWhenIdle(layout)
  }

  /// 松手 / 清空搜索之后：压着的目录接上（压着的布局模型自己在松手时换上、存盘）
  private func applyPending() {
    if mergePending { mergeCatalogIntoOpenModel() }
  }

  /// 第一次打开时自动导入旧库（F31）：目录还没扫出来就等扫完；导入在后台做，面板已经显示默认排法
  private func autoImportIfNeeded() {
    // 捏合建的面板还没定开不开：等松手（`finishPinch`）
    guard pendingAutoImport, !catalog.isEmpty, !awaitingCommit else { return }
    guard !LaunchpadLayout.isStored(in: .standard) else {
      pendingAutoImport = false
      return
    }
    pendingAutoImport = false
    let local = Self.localApps(catalog)
    let capacity = Self.capacity
    // 系统里根本没有旧启动台的库（新 Mac、新账户）：直接按默认排法，不挂「正在按原来的启动台排列…」、也不出结果提示
    // （第四轮体检 U13⑦；面板上本来就是默认排法；只看文件在不在，不读库）
    guard LaunchpadImport.systemDatabaseExists() else {
      let layout = LaunchpadLayout.defaultLayout(Self.defaultApps(layoutApps), capacity: capacity)
      save(layout)
      replaceOpenLayout(layout)
      return
    }
    // 读旧库要一会儿：岛上先挂着「进行中」，排好换成结果（2026-10-18 真机反馈「卡一阵、没有提示」）
    island?.show("正在按原来的启动台排列…", tone: .progress, symbol: "square.grid.3x3")
    importTask?.cancel()
    importTask = Task { [weak self] in
      let result = await LaunchpadImport.readSystemLayoutInBackground(
        local: local, capacity: capacity)
      guard !Task.isCancelled, let self else { return }
      // 这期间用户可能已经动过布局（那就不要再覆盖）；进行中的提示照样换掉
      guard !LaunchpadLayout.isStored(in: .standard) else {
        self.island?.show("已保留你刚才的排列", symbol: "square.grid.3x3")
        return
      }
      let layout: LaunchpadLayout
      let detail: LocalizedStringResource?
      if let result, !result.layout.tiles.isEmpty {
        layout = result.layout.merged(apps: self.layoutApps.map(\.ref), capacity: capacity)
        detail = result.skipped > 0 ? "跳过 \(result.skipped) 个已经卸掉的 App" : nil
      } else {
        layout = LaunchpadLayout.defaultLayout(
          Self.defaultApps(self.layoutApps), capacity: capacity)
        detail = nil
      }
      self.save(layout)
      self.replaceOpenLayout(layout)
      self.island?.show(
        result == nil ? "已按默认排法排好" : "已按原来的启动台排好", detail: detail,
        symbol: "square.grid.3x3")
    }
  }

  /// 本机 App 现在有没有（删 App 前确认用）
  func app(id: String) -> LaunchpadProjectApp? { catalog.first { $0.id == id } }

  /// 排进网格的 App：本机目录去掉设置里隐藏的（issue #44）。排布、默认排法、导入后合并都用它，等于隐藏的当成没装；
  /// 搜索、按 id 打开、图标用的还是整个目录（隐藏的照样搜得到）。导入读旧库时给的也是整个目录，不然隐藏的会被说成「已经卸掉」
  private var layoutApps: [LaunchpadProjectApp] {
    let hidden = Self.hiddenIDs
    return hidden.isEmpty ? catalog : catalog.filter { !hidden.contains($0.id) }
  }

  static var hiddenIDs: Set<String> {
    Self.hiddenIDs(UserDefaults.standard.string(forKey: Prefs.launchpadHiddenApps) ?? "")
  }

  nonisolated static func hiddenIDs(_ text: String) -> Set<String> {
    Set(text.split(separator: "\n").map(String.init))
  }

  /// 常用那一排（设置里开着才有）：按系统记的使用（Spotlight 的 kMDItemUsedDates，28 天衰减，程序坞、访达打开的都算）
  /// 加上在启动器 / 启动台里打开的次数（LauncherUsage 的全局分，14 天衰减）排，隐藏的不要
  private func frequentApps(limit: Int) -> [LaunchpadAppRef] {
    guard UserDefaults.standard.bool(forKey: Prefs.launchpadFrequentRow) else { return [] }
    return Self.frequent(
      layoutApps.map { app in
        (
          app.ref, app.name,
          app.item.systemUse + (usage?.boost(for: app.item, query: "").global ?? 0)
        )
      }, limit: limit)
  }

  /// 排常用（纯函数）：分高的在前、同分按名字；没用过（0 分）的不上
  nonisolated static func frequent(
    _ scored: [(ref: LaunchpadAppRef, name: String, score: Double)], limit: Int
  ) -> [LaunchpadAppRef] {
    scored.filter { $0.score > 0 }
      .sorted {
        $0.score != $1.score
          ? $0.score > $1.score : $0.name.localizedStandardCompare($1.name) == .orderedAscending
      }
      .prefix(max(limit, 0)).map(\.ref)
  }

  var apps: [LaunchpadProjectApp] { catalog }

  // MARK: 打开 App / 删除

  /// 打开成功才记使用（同启动器）；query 是打开时搜索框里的字（没在搜是空的）
  private func open(_ app: LaunchpadProjectApp, query: String) {
    // 照 macOS 15：启动台淡出、App 出来（2026-10-18 交互对齐；原来一下子消失）
    close(animated: true)
    let configuration = NSWorkspace.OpenConfiguration()
    configuration.activates = true
    let name = app.name
    let item = app.item
    NSWorkspace.shared.openApplication(at: app.url, configuration: configuration) {
      [weak self] _, error in
      let detail = error?.localizedDescription
      Task { @MainActor [weak self] in
        guard let detail else {
          self?.usage?.record(item, query: query)
          return
        }
        self?.island?.show("打不开「\(name)」", detail: "\(detail)", tone: .warning)
      }
    }
  }

  /// 抖动模式里的 ✕（R6）：界面里已经确认过，这里移到废纸篓（NSWorkspace.recycle，异步，F22）再把布局拿掉。
  /// 只在 App Store 装的 App 上出现（SPEC R6），系统 App 不给删。失败时岛上带「在访达中显示」。
  private func delete(_ app: LaunchpadProjectApp) {
    guard LaunchpadCatalog.canDelete(app) else { return }
    LaunchpadRecycle.moveToTrash(app) { [weak self] success in
      guard let self else { return }
      Log.launchpad.info("删 App：\(success ? "进了废纸篓" : "没成")")
      guard success else {
        self.island?.show(
          "没能删掉「\(app.name)」",
          detail: "可能没有权限，或者它正在被使用；可以在访达里看它",
          tone: .warning,
          actions: [
            .init("在访达中显示", opens: true) {
              NSWorkspace.shared.activateFileViewerSelecting([app.url])
            }
          ])
        return
      }
      self.catalog.removeAll { $0.id == app.id }
      // 等的这会儿启动台可能已经收起了（模型放掉了）：布局下次打开时照目录合，结果照样要说
      if let model = self.model {
        let updated = model.layout.removing(
          app.id, capacity: Self.capacity, keepsGaps: Self.keepsGaps)
        self.save(updated)
        model.frequent.removeAll { $0.id == app.id }
        model.adopt(catalog: self.catalog)
        model.replace(layout: updated)
      }
      self.island?.show("已移到废纸篓", detail: "\(app.name)", symbol: "trash")
    }
  }

  /// 右键菜单「从启动台隐藏」/ 放回来：改的是设置 › 启动台 › 隐藏的 App 那份名单，开着的网格当场跟上
  /// （同卸掉 / 装上：拿掉过的 7 天内放回来还在原处，LaunchpadLayout.Recall）
  private func setHidden(_ app: LaunchpadProjectApp, _ hidden: Bool) {
    Log.launchpad.info("菜单：\(hidden ? "隐藏" : "放回来") \(app.bundleID ?? "-")")
    var ids = Self.hiddenIDs
    if hidden { ids.insert(app.id) } else { ids.remove(app.id) }
    UserDefaults.standard.set(
      ids.sorted().joined(separator: "\n"), forKey: Prefs.launchpadHiddenApps)
    if hidden { model?.frequent.removeAll { $0.id == app.id } }
    mergeCatalogIntoOpenModel()
    guard hidden else {
      island?.show("「\(app.name)」已放回启动台", symbol: "square.grid.3x3")
      return
    }
    island?.show(
      "已从启动台隐藏「\(app.name)」", detail: "搜索照样搜得到；设置 › 启动台 › 隐藏的 App 里能改回来",
      symbol: "eye.slash",
      actions: [.init("撤销") { [weak self] in self?.setHidden(app, false) }])
  }

  // MARK: 布局

  /// 存盘；和存着的已经一样就不写（打开一次不重写、也不把「读不出来」的原文顶掉，F27）
  private func save(_ layout: LaunchpadLayout) {
    LaunchpadLayout.save(layout, to: .standard)
  }

  /// 拿掉过 App 之前的布局（LaunchpadLayout.Recall），和存着的一样就不写
  private var recall: LaunchpadLayout.Recall? {
    get {
      UserDefaults.standard.data(forKey: Prefs.launchpadRecall)
        .flatMap { try? JSONDecoder().decode(LaunchpadLayout.Recall.self, from: $0) }
    }
    set {
      guard newValue != recall else { return }
      UserDefaults.standard.set(
        newValue.flatMap { try? JSONEncoder().encode($0) }, forKey: Prefs.launchpadRecall)
    }
  }

  // MARK: 捏合和触发角（R7 / R8）

  /// 私有框架在这台 Mac 上能不能用（设置页那一行据此显示 / 灰掉）
  var pinchAvailable: Bool { Touchpad.libraryAvailable }

  /// 系统的捏合手势还开着没有（设置页每次出现读一次，不轮询）
  var systemPinchIsOn: Bool { TrackpadSystemGesture.systemPinchIsOn() }

  /// 要不要注册触控板回调（纯函数，单测直接喂）：功能开着、这一项开着、框架能用。
  /// **不看系统手势开没开**（2026-10-19 真机）：原来系统的开着就不注册，可系统设置改了我们收不到——Kitty 启动时系统的开着，
  /// 之后用户照提示关掉，捏合一直没反应，要开一次设置页才接上。现在一直注册，开始捏的那一刻再读系统的（`pinch`）
  nonisolated static func pinchShouldRun(enabled: Bool, usePinch: Bool, available: Bool) -> Bool {
    enabled && usePinch && available
  }

  /// 功能开关关掉启动台（AppDelegate.applyFeatures）：开着就收起，停捏合和触发角，放掉常驻的图标位图；
  /// 目录、排法、撤销都留着，再打开时 prepare() 补画
  func turnOff() {
    if isOpen { close(animated: false) }
    applySettings()
    icons.discardAll()
  }

  /// 按偏好起停触控板监听和触发角（启动时、设置改了、导入设置之后调）
  func applySettings() {
    // macOS 15：什么都没起过，也就不用停；连私有框架都不去找
    guard Self.isAvailable else { return }
    let defaults = UserDefaults.standard
    let enabled = Self.isOn
    let fingers =
      PinchFingers(rawValue: defaults.string(forKey: Prefs.launchpadPinchGesture) ?? "") ?? .four
    let sensitivity =
      PinchRecognizer.Sensitivity(
        rawValue: defaults.string(forKey: Prefs.launchpadPinchSense) ?? "") ?? .standard
    // 系统的捏合还开着时我们认到也不打开（不然两个一起出来，SPEC R7）：在开始捏的那一刻读，不在这里挡
    if Self.pinchShouldRun(enabled: enabled, usePinch: fingers != .off, available: pinchAvailable) {
      touchpad.start(sensitivity: sensitivity, fingers: fingers)
    } else {
      touchpad.stop()
    }
    applyCorner()
  }

  private func applyCorner() {
    let enabled = Self.isOn
    let option =
      LaunchpadCornerOption(
        rawValue: UserDefaults.standard.string(forKey: Prefs.launchpadCorner) ?? "") ?? .off
    corner.apply(option: enabled ? option : .off, screens: NSScreen.screens)
  }

  /// 设置 › 启动台「从系统启动台导入」（不先问，2026-12-30）：导入前留一份，可在设置 / 岛上撤销一次
  func importFromSystem() {
    prepare()
    guard !catalog.isEmpty else {
      island?.show(
        "本机 App 目录还没扫出来", detail: "等几秒再试一次", tone: .warning, symbol: "square.grid.3x3")
      return
    }
    let local = Self.localApps(catalog)
    let capacity = Self.capacity
    island?.show("正在按原来的启动台排列…", tone: .progress, symbol: "square.grid.3x3")
    importTask?.cancel()
    importTask = Task { [weak self] in
      let result = await LaunchpadImport.readSystemLayoutInBackground(
        local: local, capacity: capacity)
      guard !Task.isCancelled, let self else { return }
      guard let result, !result.layout.tiles.isEmpty else {
        self.island?.show(
          "没找到系统启动台的数据", detail: "可能系统里已经没有了，或者读不了", tone: .warning,
          symbol: "square.grid.3x3")
        return
      }
      let old = LaunchpadLayout.load(from: .standard)
      let merged = result.layout.merged(apps: self.layoutApps.map(\.ref), capacity: capacity)
      // 已经是导进来的样子（又点了一次）：什么都不换，撤销点也不动（同 resetToDefault）
      if let old, old.isArranged(like: merged) {
        self.island?.show(
          "已经和原来的启动台一样", detail: "没有要换的", tone: .info, symbol: "square.grid.3x3")
        return
      }
      self.keepForUndo(old, placing: merged)
      self.save(merged)
      self.replaceOpenLayout(merged)
      // 之前没存过布局就没东西可撤：岛上不带「撤销」（G25）
      self.island?.show(
        "已按原来的启动台排好",
        detail: result.skipped > 0 ? "跳过 \(result.skipped) 个已经卸掉的 App" : nil,
        symbol: "square.grid.3x3", actions: self.undoAction(after: old))
    }
  }

  /// 设置里改了一页几列几行（old：改之前的列、行）：页边界保住（E12）——变大什么都不动，变小只把每页挤出来的顺到下一页开头；
  /// 真挪了图标才存盘、留撤销点（连同改之前的行列数，撤销时一起换回去），岛上带「撤销」。启动台没开着也生效
  func reflow(from old: LaunchpadGrid) {
    guard let layout = LaunchpadLayout.load(from: .standard) else { return }
    let updated = layout.tidied(capacity: Self.capacity)
    guard updated != layout else { return }
    setUndoLayout(layout, grid: old)
    save(updated)
    replaceOpenLayout(updated)
    island?.show(
      "已按每页 \(Self.columns) × \(Self.rows) 重新排好", detail: "挤不下的图标顺到了下一页开头",
      symbol: "square.grid.3x3", actions: undoAction(after: layout))
  }

  /// 设置里关掉了「允许留空位」（issue #76）：当场把空格都补上（页边界不动），真有空格才存盘、留撤销点，岛上带「撤销」
  /// （撤销时连开关一起打开）。启动台没开着也生效
  func closeGaps() {
    model?.keepsGaps = false
    guard let layout = LaunchpadLayout.load(from: .standard), layout.hasGaps else { return }
    let updated = layout.compacted()
    recall = recall?.following(from: layout, to: updated)
    setUndoLayout(layout)
    save(updated)
    replaceOpenLayout(updated)
    island?.show(
      "空位都补上了", detail: "每页的图标往前挨着排", symbol: "square.grid.3x3",
      actions: undoAction(after: layout))
  }

  /// 设置 › 启动台「恢复默认排列」（不先问，2026-12-30）
  func resetToDefault() {
    prepare()
    // 目录还没扫出来时别存一个空的默认排法（G2）
    guard !catalog.isEmpty else {
      island?.show(
        "本机 App 目录还没扫出来", detail: "等几秒再试一次", tone: .warning, symbol: "square.grid.3x3")
      return
    }
    let old = LaunchpadLayout.load(from: .standard)
    let layout = LaunchpadLayout.defaultLayout(
      Self.defaultApps(layoutApps), capacity: Self.capacity)
    // 已经是默认排法：什么都不换，撤销点也不动（不然连按两次，撤销点就成了默认排法，原来的排法换不回来了）
    if let old, old.isArranged(like: layout) {
      island?.show("已经是默认排列", detail: "没有要换的", tone: .info, symbol: "square.grid.3x3")
      return
    }
    keepForUndo(old, placing: layout)
    save(layout)
    replaceOpenLayout(layout)
    island?.show(
      "已恢复默认排列", detail: old == nil ? nil : "需要的话点「撤销」换回原来的",
      symbol: "arrow.uturn.backward", actions: undoAction(after: old))
  }

  /// 撤销上一次导入 / 恢复默认 / 改行列数 / 关掉留空位（只留一份；存在偏好里，重启后还能用一次，F41）。改行列数的那一份连行列数一起换回去
  /// （E12：只换布局的话下次打开又按现在的容量挤一遍，等于没撤）；换回来的有空格就把「允许留空位」也打开，同一个道理
  func undoLastLayoutChange() {
    guard let undoLayout else { return }
    let grid = LaunchpadUndo.grid(from: .standard)
    setUndoLayout(nil)
    if let grid {
      UserDefaults.standard.set(grid.columns, forKey: Prefs.launchpadColumns)
      UserDefaults.standard.set(grid.rows, forKey: Prefs.launchpadRows)
    }
    if undoLayout.hasGaps {
      UserDefaults.standard.set(true, forKey: Prefs.launchpadKeepsGaps)
      model?.keepsGaps = true
    }
    save(undoLayout)
    replaceOpenLayout(undoLayout)
    island?.show("已还原上一次的排列", symbol: "arrow.uturn.backward")
  }

  var canUndoLayout: Bool { undoLayout != nil }

  /// 岛上的「撤销」：之前没存过布局就没东西可撤，不带按钮（G25）。单独写成函数——直接在 Task 里写三目 + 捕获列表的闭包，
  /// Swift 6.2.4 的类型检查会崩
  private func undoAction(after old: LaunchpadLayout?) -> [Island.Action] {
    guard old != nil else { return [] }
    return [.init("撤销") { [weak self] in self?.undoLastLayoutChange() }]
  }

  /// 导入、恢复默认换上新排法之前留撤销点。刚导入完又点恢复默认（或者反过来）、中间没动过：撤销点还是原来那份，
  /// 不然自己排的就换不回来了（两样都不先问，2026-12-30）
  private func keepForUndo(_ old: LaunchpadLayout?, placing new: LaunchpadLayout) {
    let keeps = undoLayout != nil && LaunchpadUndo.isUntouched(old, since: placedLayout)
    placedLayout = new
    if !keeps { setUndoLayout(old) }
  }

  private func setUndoLayout(_ layout: LaunchpadLayout?, grid: LaunchpadGrid? = nil) {
    undoLayout = layout
    LaunchpadUndo.save(layout, grid: grid, to: .standard)
  }

  // MARK: 偏好

  static var capacity: Int { columns * rows }

  /// 允许留空位（issue #76）
  static var keepsGaps: Bool { UserDefaults.standard.bool(forKey: Prefs.launchpadKeepsGaps) }

  /// 图标位图的边长（像素）：所有屏里最大的那个图标 × 缩放倍数（换了更大的屏，下次扫完目录重画）
  static var iconPixelSize: Int {
    let sizes = NSScreen.screens.map {
      LaunchpadMetrics(size: $0.frame.size, columns: columns, rows: rows).icon
        * $0.backingScaleFactor
    }
    return Int((sizes.max() ?? 164).rounded(.up))
  }

  static var columns: Int {
    let value = UserDefaults.standard.integer(forKey: Prefs.launchpadColumns)
    return min(
      max(value, Prefs.launchpadColumnChoices.lowerBound), Prefs.launchpadColumnChoices.upperBound)
  }

  static var rows: Int {
    let value = UserDefaults.standard.integer(forKey: Prefs.launchpadRows)
    return min(
      max(value, Prefs.launchpadRowChoices.lowerBound), Prefs.launchpadRowChoices.upperBound)
  }

  /// 导入旧库时把库里的 bundle id / 标题对到本机路径
  private static func localApps(_ catalog: [LaunchpadProjectApp]) -> [LaunchpadImport.LocalApp] {
    catalog.map { LaunchpadImport.LocalApp(ref: $0.ref, name: $0.name) }
  }

  private static func defaultApps(_ catalog: [LaunchpadProjectApp]) -> [LaunchpadLayout.DefaultApp]
  {
    catalog.map {
      LaunchpadLayout.DefaultApp(
        ref: $0.ref, name: $0.name, isSystem: $0.isSystem, inUtilities: $0.inUtilities)
    }
  }
}

/// 一页几列几行
nonisolated struct LaunchpadGrid: Equatable, Sendable {
  var columns: Int
  var rows: Int
}

/// 撤销上一次导入 / 恢复默认 / 改行列数的「上一次」（F41）：只留一份，存在偏好里，重启后还能用一次。
/// 改行列数的那一份另记改之前的行列数（E12；`launchpadUndoGrid`，别的两种不记）。纯读写，单测用注入的 suite。
nonisolated enum LaunchpadUndo {
  static func save(
    _ layout: LaunchpadLayout?, grid: LaunchpadGrid? = nil, to defaults: UserDefaults
  ) {
    if let text = layout?.jsonString() {
      defaults.set(text, forKey: Prefs.launchpadUndoLayout)
    } else {
      defaults.removeObject(forKey: Prefs.launchpadUndoLayout)
    }
    if let grid, layout != nil {
      defaults.set([grid.columns, grid.rows], forKey: Prefs.launchpadUndoGrid)
    } else {
      defaults.removeObject(forKey: Prefs.launchpadUndoGrid)
    }
  }

  /// 现在的排法还是上一次导入 / 恢复默认换上去的那份（中间没动过）
  static func isUntouched(_ current: LaunchpadLayout?, since placed: LaunchpadLayout?) -> Bool {
    guard let current, let placed else { return false }
    return current.isArranged(like: placed)
  }

  /// 撤销点是改行列数留的：改之前的行列数；别的撤销点、读不出来是 nil
  static func grid(from defaults: UserDefaults) -> LaunchpadGrid? {
    guard let pair = defaults.array(forKey: Prefs.launchpadUndoGrid) as? [Int], pair.count == 2
    else { return nil }
    return LaunchpadGrid(columns: pair[0], rows: pair[1])
  }

  static func load(from defaults: UserDefaults) -> LaunchpadLayout? {
    guard let text = defaults.string(forKey: Prefs.launchpadUndoLayout),
      let data = text.data(using: .utf8)
    else { return nil }
    return try? JSONDecoder().decode(LaunchpadLayout.self, from: data)
  }
}

/// 打开时的顺序（F14）：先把全屏面板摆上，再出岛；拆成纯函数单测锁住
nonisolated enum LaunchpadOpenSequence {
  static func run(present: () -> Void, notice: (() -> Void)?) {
    present()
    notice?()
  }
}
