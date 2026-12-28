// 窗口切换器（2026-12-14）的纯函数：排序、一开始选哪张、要按着的修饰键、↑↓ 换排、一次列几个 App 的快捷键归属；
// 2026-12-15 加强第 1 批：排序的几档和按 App 分组、列哪些（筛选）、大小档位、读设置、数字键；
// 第 2 批：App 图标、标题列表的排法，同一 App 合成一格，样式和出现前等多久的读法；第 3 批：打字搜索；第 4 批：启动器里搜窗口
import AppKit
import Carbon.HIToolbox
import Testing

@testable import KittyTools

@MainActor
struct WindowSwitcherTests {
  private func entry(
    _ id: CGWindowID, pid: pid_t, state: DockWindow.State = .shown
  ) -> WindowSwitcherModel.Entry {
    .init(
      window: DockWindow(
        id: id, title: "\(id)", state: state, size: CGSize(width: 800, height: 600)),
      pid: pid, appName: "App \(pid)")
  }

  /// 在屏上的按窗口服务器的前后；别的按 App 最近被激活的先后，同一个 App 的保持原顺序；没激活过的 App 最后
  @Test func orderedByScreenThenRecentApps() {
    let entries = [
      entry(1, pid: 10, state: .minimized), entry(2, pid: 20), entry(3, pid: 10),
      entry(4, pid: 30, state: .elsewhere), entry(5, pid: 20, state: .hidden),
      entry(6, pid: 40, state: .elsewhere), entry(7, pid: 30, state: .elsewhere),
    ]
    let ordered = WindowSwitcher.ordered(entries, zOrder: [3: 5, 2: 9], recent: [30, 10, 20])
    #expect(ordered.map(\.id) == [3, 2, 4, 7, 1, 5, 6])
  }

  /// 记着一扇扇窗口的先后（对标排查 dock-A1）：从全屏、别的桌面按一下切回去的是刚才用的那扇，不看窗口编号、不看屏上还露着谁
  @Test func orderedByLastUsedAcrossDesktops() {
    func previous(
      _ entries: [WindowSwitcherModel.Entry], used: [CGWindowID], z: [CGWindowID: Int],
      recent: [pid_t]
    ) -> CGWindowID {
      let ordered = WindowSwitcher.ordered(entries, used: used, zOrder: z, recent: recent)
      return ordered[WindowSwitcher.initialSelection(ordered, front: recent[0])].id
    }
    // 桌面 1 开着 VS Code 两扇（先开的 1、后开的 2，一直在用 2），切到全屏的 Chrome（3）
    let code = [
      entry(1, pid: 10, state: .elsewhere), entry(2, pid: 10, state: .elsewhere), entry(3, pid: 20),
    ]
    #expect(previous(code, used: [3, 2, 1], z: [3: 0], recent: [20, 10]) == 2)
    // 桌面 1 是 VS Code（1）和 Chrome 甲（2），从 VS Code 切到桌面 2 的 Chrome 乙（3）；桌面 2 上还露着没用过的 4
    let chrome = [
      entry(1, pid: 10, state: .elsewhere), entry(2, pid: 20, state: .elsewhere),
      entry(3, pid: 20), entry(4, pid: 30),
    ]
    #expect(previous(chrome, used: [3, 1, 2, 4], z: [3: 0, 4: 1], recent: [20, 10, 30]) == 1)
    // 桌面 1 上刚收起 1、露着 2，再划到全屏的 3：上一扇是 2，不是收起来的 1
    let away = [
      entry(1, pid: 10, state: .minimized), entry(2, pid: 20, state: .elsewhere), entry(3, pid: 30),
    ]
    #expect(previous(away, used: [3, 1, 2], z: [3: 0], recent: [30, 10, 20]) == 2)
    // 刚最小化的（1）不当上一扇：排在露着的后面；没记到的（5）最后
    let tucked = [
      entry(1, pid: 10, state: .minimized), entry(2, pid: 20), entry(3, pid: 30),
      entry(5, pid: 40, state: .elsewhere),
    ]
    #expect(
      WindowSwitcher.ordered(
        tucked, used: [2, 1, 3], zOrder: [2: 0, 3: 1], recent: [20, 10, 30, 40]
      ).map(\.id) == [2, 3, 1, 5])
  }

  /// 窗口先后的名单怎么跟上（WindowRecency.updated）
  @Test func recencyFollowsWhatWasUsed() {
    func updated(
      _ used: [CGWindowID], _ screen: [(id: CGWindowID, pid: pid_t)], front: CGWindowID?
    ) -> [CGWindowID] { WindowRecency.updated(used, screen: screen, front: front) }
    // 刚开始记：屏上的从前到后
    #expect(updated([], [(3, 30), (1, 10), (2, 20)], front: 3) == [3, 1, 2])
    // 点程序坞图标，那个 App 的两扇（1、2）全抬上来：只有正在用的 1 算刚用过，原来的 3 还是上一扇
    #expect(updated([3, 1, 2], [(1, 10), (2, 10), (3, 30)], front: 1) == [1, 3, 2])
    // 同一个 App 里换过窗口却没听到（名单上 1 在 2 前，屏上 2 压着 1）：按屏上的对齐，别的 App 的位置不动
    #expect(updated([5, 1, 3, 2], [(3, 30), (2, 10), (1, 10)], front: 3) == [3, 5, 2, 1])
    // 切到别的桌面：原来那边的留着，这边没记过的补在最后
    #expect(updated([1, 2], [(8, 80), (9, 90)], front: 8) == [8, 1, 2, 9])
    #expect(updated([1, 2], [], front: nil) == [1, 2])
    #expect(WindowRecency.moved(2, toFrontOf: [1, 2, 3], limit: 2) == [2, 1])
    // 正在用的是哪扇：切桌面的动画里焦点窗口（3，刚从切换器切过去、记过）还不在屏上，不能认成同一个 App 露着的 2
    #expect(WindowRecency.current(focused: 3, onScreen: [2], known: [3, 1, 2]) == 3)
    #expect(WindowRecency.current(focused: 2, onScreen: [4, 2], known: []) == 2)
    // 面板当着焦点（9）、问不到：屏上最前面那扇
    #expect(WindowRecency.current(focused: 9, onScreen: [4, 2], known: [2]) == 4)
    #expect(WindowRecency.current(focused: nil, onScreen: [], known: [2]) == nil)
  }

  /// 最小化和隐藏的排在最后（tuckedLast）、按 App 分组（byApp）；没有窗口的 App 不管怎么排都在最后
  @Test func orderedTiersAndGroups() {
    let entries = [
      entry(99, pid: 50, state: .windowless),
      entry(1, pid: 10, state: .minimized), entry(2, pid: 20), entry(3, pid: 10),
      entry(4, pid: 30, state: .elsewhere), entry(5, pid: 20, state: .hidden),
      entry(6, pid: 40, state: .elsewhere), entry(7, pid: 30, state: .elsewhere),
    ]
    let z: [CGWindowID: Int] = [3: 5, 2: 9]
    let recent: [pid_t] = [30, 10, 20, 50]
    #expect(
      WindowSwitcher.ordered(entries, zOrder: z, recent: recent).map(\.id)
        == [3, 2, 4, 7, 1, 5, 6, 99])
    #expect(
      WindowSwitcher.ordered(entries, zOrder: z, recent: recent, tuckedLast: true).map(\.id)
        == [3, 2, 4, 7, 6, 1, 5, 99])
    #expect(
      WindowSwitcher.ordered(entries, zOrder: z, recent: recent, byApp: true).map(\.id)
        == [3, 1, 2, 5, 4, 7, 6, 99])
    #expect(
      WindowSwitcher.ordered(entries, zOrder: z, recent: recent, tuckedLast: true, byApp: true)
        .map(\.id) == [3, 1, 2, 5, 4, 7, 6, 99])
  }

  /// 列哪些：别的桌面、最小化和隐藏的看开关；别的屏幕 = 中心落在另一块屏上，不知道在哪、不在任何屏上的照列
  @Test func keepsFollowsTheFilters() {
    let left = CGRect(x: 0, y: 0, width: 1000, height: 800)
    let right = CGRect(x: 1000, y: 0, width: 1000, height: 800)
    func window(_ state: DockWindow.State, _ frame: CGRect = .zero) -> DockWindow {
      DockWindow(id: 1, title: "", state: state, size: frame.size, frame: frame)
    }
    func keeps(_ window: DockWindow, _ options: SwitcherOptions) -> Bool {
      WindowSwitcher.keeps(window, options: options, screen: left, screens: [left, right])
    }
    var options = SwitcherOptions()
    #expect(keeps(window(.elsewhere), options))
    #expect(keeps(window(.minimized), options))
    options.otherSpaces = false
    #expect(!keeps(window(.elsewhere), options))
    #expect(keeps(window(.shown), options))
    options.tucked = .hide
    #expect(!keeps(window(.minimized), options) && !keeps(window(.hidden), options))
    options = SwitcherOptions()
    let onRight = CGRect(x: 1200, y: 100, width: 600, height: 400)
    let straddling = CGRect(x: 700, y: 100, width: 600, height: 400)  // 中心 1000 在右边那块
    let offscreen = CGRect(x: 3000, y: 100, width: 600, height: 400)
    #expect(keeps(window(.shown, onRight), options))
    options.otherScreens = false
    #expect(!keeps(window(.shown, onRight), options))
    #expect(!keeps(window(.minimized, straddling), options))
    #expect(keeps(window(.shown, CGRect(x: 100, y: 100, width: 300, height: 300)), options))
    #expect(keeps(window(.shown), options))
    #expect(keeps(window(.shown, offscreen), options))
  }

  /// AppKit 的框换成窗口服务器的：主屏 900 高，左下角 (0, 0) 的 100 × 100 在窗口服务器里顶边是 800
  @Test func serverRectFlipsY() {
    #expect(
      WindowSwitcher.serverRect(NSRect(x: 10, y: 0, width: 100, height: 100), primaryHeight: 900)
        == CGRect(x: 10, y: 800, width: 100, height: 100))
  }

  /// 大小：自动从大那一档（200）起、放不下就缩；小中大就用那个高，放不下换行，排满屏还放不下才缩（不低于 fixedFloor）；
  /// 没有屏幕录制授权时是定死的图标位
  @Test func planFollowsTheSize() {
    let three = Array(repeating: CGSize(width: 1200, height: 800), count: 3)
    func height(_ windows: [CGSize], _ size: SwitcherOptions.Size, along: CGFloat = 1300)
      -> CGFloat?
    {
      WindowSwitcher.plan(windows, size: size, along: along, across: 700, compact: false)
        .thumbs.first?.height
    }
    #expect(height(three, .auto) == 200)
    #expect(height(three, .small) == 100)
    #expect(height(three, .medium) == 140)
    #expect(height(three, .large) == 200)
    // 一排放不下：自动缩，定的换行不缩
    let eight = Array(repeating: CGSize(width: 1200, height: 800), count: 8)
    #expect(height(eight, .auto)! < 200)
    #expect(height(eight, .large) == 200)
    #expect(
      WindowSwitcher.plan(eight, size: .large, along: 1300, across: 700, compact: false).lines.count
        > 1)
    // 多到排满屏：定的那一档也缩，直到全列下或到下限
    let many = Array(repeating: CGSize(width: 1200, height: 800), count: 40)
    let crowded = WindowSwitcher.plan(many, size: .large, along: 1300, across: 700, compact: false)
    #expect(crowded.thumbs.count == 40 || crowded.thumbs.first?.height == WindowSwitcher.fixedFloor)
    #expect(crowded.thumbs.first!.height < 200)
    // 自动也一样接着缩：不比「小」列得少（评审 5）
    let auto = WindowSwitcher.plan(many, size: .auto, along: 1300, across: 700, compact: false)
    let small = WindowSwitcher.plan(many, size: .small, along: 1300, across: 700, compact: false)
    #expect(auto.thumbs.count >= small.thumbs.count)
    let compact = WindowSwitcher.plan(three, size: .large, along: 1300, across: 700, compact: true)
    #expect(compact.thumbs.first == DockPreviewLayout.compactThumb)
  }

  /// 读设置：没存过、认不出的值按默认（导入的文件、手改的偏好）
  @Test func optionsFallBackToDefaults() throws {
    let suite = "kitty-test-switcher-options"
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { defaults.removePersistentDomain(forName: suite) }
    #expect(SwitcherOptions(defaults) == SwitcherOptions())
    defaults.set("huge", forKey: Prefs.dockPreviewSwitcherSize)
    defaults.set(3, forKey: Prefs.dockPreviewSwitcherRelease)
    defaults.set("yes", forKey: Prefs.dockPreviewSwitcherSpaces)
    #expect(SwitcherOptions(defaults) == SwitcherOptions())
    defaults.set("large", forKey: Prefs.dockPreviewSwitcherSize)
    defaults.set("stay", forKey: Prefs.dockPreviewSwitcherRelease)
    defaults.set("app", forKey: Prefs.dockPreviewSwitcherOrder)
    defaults.set(false, forKey: Prefs.dockPreviewSwitcherScreens)
    defaults.set(["com.example.vm"], forKey: Prefs.dockPreviewSwitcherExcluded)
    let options = SwitcherOptions(defaults)
    #expect(options.size == .large && options.release == .stay && options.order == .app)
    #expect(!options.otherScreens && options.excluded == ["com.example.vm"])
  }

  /// 第二张是「没有窗口的 App」那一格：按一下马上松开不该去打开它，选第一张；按 App 分组只改排法，「上一扇」照最近用过认
  @Test func initialSelectionSkipsWindowlessAndFollowsGrouping() {
    let windowless = [entry(1, pid: 10), entry(99, pid: 50, state: .windowless)]
    #expect(WindowSwitcher.initialSelection(windowless, front: 10) == 0)
    // 最近用过：A-1、B-1、A-2 → 上一扇是 B-1；分组后 [A-1, A-2, B-1]，B-1 在下标 2
    let recency = [entry(1, pid: 10), entry(2, pid: 20), entry(3, pid: 10)]
    let previous = recency[WindowSwitcher.initialSelection(recency, front: 10)]
    #expect(previous.id == 2)
    #expect(WindowSwitcher.grouped(recency).map(\.id) == [1, 3, 2])
    #expect(WindowSwitcher.grouped(recency).firstIndex { $0.id == previous.id } == 2)
  }

  /// App 图标样式：自动从 96 起、一排放不下缩（不低于 48）再换行，定的就用那一档；多到排满屏接着缩到 iconFloor
  @Test func iconPlanSizes() {
    func side(_ count: Int, _ size: SwitcherOptions.Size) -> CGFloat? {
      WindowSwitcher.iconPlan(count: count, size: size, along: 1300, across: 700).thumbs.first
        .map { $0.width - WindowSwitcher.iconPadding * 2 }
    }
    #expect(side(5, .auto) == 96)
    #expect(side(5, .small) == 48)
    #expect(side(5, .medium) == 64)
    #expect(side(5, .large) == 96)
    // 20 个一排放不下：自动缩到 48、换成两排，全列下
    let twenty = WindowSwitcher.iconPlan(count: 20, size: .auto, along: 1300, across: 700)
    #expect(twenty.thumbs.count == 20 && twenty.lines.count == 2)
    #expect(side(20, .auto) == 48)
    #expect(side(20, .large) == 96)
    // 多到排满屏：缩到下限
    #expect(side(500, .large) == WindowSwitcher.iconFloor)
    // 面板 = 格子那一块 + 四周 + 顶上一行 + 底下写标题那一行
    let plan = WindowSwitcher.iconPlan(count: 3, size: .small, along: 1300, across: 700)
    #expect(
      plan.panel.height
        == plan.content.height + DockPreviewLayout.padding * 2 + DockPreviewLayout.headerHeight
        + WindowSwitcher.iconFooter)
  }

  /// 本 App 自己开着的普通窗口也列（2026-12-22 用户报：换掉 ⌘Tab 后切不回设置窗）：关掉的、面板不列；按编号找得回那扇、关得掉
  @Test func listsOwnOrdinaryWindows() throws {
    // 全透明、摆在屏外，不激活、不当 key
    func shown(_ window: NSWindow, _ title: String) -> NSWindow {
      window.isReleasedWhenClosed = false
      window.title = title
      window.alphaValue = 0
      window.setFrameOrigin(NSPoint(x: -20000, y: -20000))
      window.orderFrontRegardless()
      return window
    }
    let rect = NSRect(x: 0, y: 0, width: 300, height: 200)
    func titled() -> NSWindow {
      NSWindow(
        contentRect: rect, styleMask: [.titled, .closable], backing: .buffered, defer: false)
    }
    let settings = shown(titled(), "通用")
    let closed = shown(titled(), "日志")
    let panel = shown(
      NSPanel(
        contentRect: rect, styleMask: [.titled, .nonactivatingPanel], backing: .buffered,
        defer: false), "面板")
    defer { for window in [settings, closed, panel] { window.close() } }
    closed.close()
    let all = [panel, closed, settings]
    let listed = DockWindows.own(all, appHidden: false)
    #expect(listed.map(\.title) == ["通用"])
    let window = try #require(listed.first)
    #expect(Int(window.id) == settings.windowNumber && window.state == .shown)
    #expect(window.size == settings.frame.size)
    #expect(window.frame == WindowSwitcher.serverRect(settings.frame))
    #expect(DockWindows.own(all, appHidden: true).map(\.state) == [.hidden])

    let lister = DockWindows()
    #expect(lister.canClose(window) && !lister.toggleFullScreen(window))
    #expect(lister.close(window) && !settings.isVisible)
    #expect(DockWindows.own(all, appHidden: false).isEmpty)
  }

  /// 启动器里选了一扇窗口、切过去之前的核对：最小化着、不在屏上的也认得，关掉的不认（2026-12-24：原来按窗口号问窗口服务器，
  /// 它只回在屏上的，最小化的窗口按 ↩ 只响一声）
  @Test func knowsMinimizedWindowsStillExist() throws {
    // 真的最小化要往程序坞飞一趟，这里只让它自己说「最小化着」、窗口真的不在屏上。放上屏幕之后才能说：orderFront 时说「最小化着」，
    // AppKit 会去等程序坞把它放回来，放回来了又问、又去等，一直套到事件循环套得太深闪退（2026-12-28 诊断包）
    final class Minimized: NSWindow {
      var minimized = false
      override var isMiniaturized: Bool { minimized }
    }
    let window = Minimized(
      contentRect: NSRect(x: -20000, y: -20000, width: 300, height: 200),
      styleMask: [.titled, .closable, .miniaturizable], backing: .buffered, defer: false)
    window.isReleasedWhenClosed = false
    window.alphaValue = 0
    window.orderFrontRegardless()
    defer { window.close() }
    window.orderOut(nil)
    window.minimized = true
    let listed = try #require(DockWindows.own([window], appHidden: false).first)
    #expect(listed.state == .minimized && !window.isVisible)

    let lister = DockWindows()
    #expect(lister.exists(listed, of: .current))
    window.minimized = false
    window.close()
    #expect(!lister.exists(listed, of: .current))
  }

  /// 标题列表：一列排满了另起一列，宽按档位；排满这块屏的不列
  @Test func titlePlanColumns() {
    let plan = WindowSwitcher.titlePlan(count: 30, size: .auto, along: 1300, across: 700)
    #expect(plan.thumbs.count == 30)
    #expect(plan.lines == [0..<20, 20..<30])
    #expect(plan.thumbs.first == CGSize(width: 420, height: 30))
    #expect(plan.content == CGSize(width: 844, height: 676))
    let narrow = WindowSwitcher.titlePlan(count: 100, size: .large, along: 600, across: 300)
    #expect(narrow.lines.count == 1 && narrow.thumbs.first?.width == 540)
    #expect(narrow.thumbs.count == narrow.lines[0].count)
  }

  /// 同一个 App 合成一格：每个 App 留排在最前的那张，members 按原来的先后
  @Test func mergedKeepsFirstOfEachApp() {
    let entries = [entry(1, pid: 10), entry(2, pid: 20), entry(3, pid: 10), entry(4, pid: 30)]
    let merged = WindowSwitcher.merged(entries)
    #expect(merged.cells.map(\.id) == [1, 2, 4])
    #expect(merged.members[10]?.map(\.id) == [1, 3])
    #expect(merged.members[20]?.map(\.id) == [2])
  }

  /// 样式、出现前等多久：认不出的按默认（等多久只认 0 / 100 / 200）
  @Test func lookAndDelayOptions() throws {
    let suite = "kitty-test-switcher-look"
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { defaults.removePersistentDomain(forName: suite) }
    defaults.set("icons", forKey: Prefs.dockPreviewSwitcherLook)
    defaults.set(150, forKey: Prefs.dockPreviewSwitcherDelay)
    defaults.set(true, forKey: Prefs.dockPreviewSwitcherMerges)
    var options = SwitcherOptions(defaults)
    #expect(options.look == .icons && options.delay == 0 && options.merges)
    defaults.set(200, forKey: Prefs.dockPreviewSwitcherDelay)
    defaults.set("cards", forKey: Prefs.dockPreviewSwitcherLook)
    options = SwitcherOptions(defaults)
    #expect(options.look == .thumbnails && options.delay == 200)
  }

  /// 搜索：标题、App 名（中文认拼音全拼和首字母）；空的给原样；合成一格时这一格里任何一扇对上都算
  @Test func searchMatchesTitlesAppsAndPinyin() {
    func titled(_ id: CGWindowID, _ title: String, pid: pid_t, app: String)
      -> WindowSwitcherModel.Entry
    {
      .init(
        window: DockWindow(
          id: id, title: title, state: .shown, size: CGSize(width: 800, height: 600)),
        pid: pid, appName: app)
    }
    let entries = [
      titled(1, "起始页", pid: 10, app: "Safari"), titled(2, "下载", pid: 20, app: "访达"),
      titled(3, "周报.docx", pid: 30, app: "Microsoft Word"), titled(4, "文稿", pid: 20, app: "访达"),
    ]
    #expect(WindowSwitcher.searched(entries, query: "").map(\.id) == [1, 2, 3, 4])
    #expect(WindowSwitcher.searched(entries, query: "  ").map(\.id) == [1, 2, 3, 4])
    #expect(WindowSwitcher.searched(entries, query: "safari").map(\.id) == [1])
    #expect(WindowSwitcher.searched(entries, query: "qsy").map(\.id) == [1])
    #expect(WindowSwitcher.searched(entries, query: "fangda").map(\.id) == [2, 4])
    #expect(WindowSwitcher.searched(entries, query: "word").map(\.id) == [3])
    #expect(WindowSwitcher.searched(entries, query: "zhoubao").map(\.id) == [3])
    #expect(WindowSwitcher.searched(entries, query: "xyzzy").isEmpty)
    // 合成一格：访达那一格摆的是「下载」，搜「文稿」对上格里的「文稿」那扇、给出它（这一格改摆它，↩ 切到它）；
    // 搜「访达」两扇一样好，留现在摆的「下载」
    let merged = WindowSwitcher.merged(entries)
    #expect(
      WindowSwitcher.searched(merged.cells, query: "文稿", members: merged.members).map(\.id) == [4])
    #expect(
      WindowSwitcher.searched(merged.cells, query: "访达", members: merged.members).map(\.id) == [2])
    // 先算好的搜索词和当场算的一样
    let terms = Dictionary(
      uniqueKeysWithValues: entries.map { ($0.id, WindowSwitcher.searchTerms(for: $0)) })
    #expect(WindowSwitcher.searched(entries, query: "qsy", terms: terms).map(\.id) == [1])
  }

  /// 第 4 批：启动器的「窗口」一组——每次呼出第一次要用时排一个任务去列（打字那一下先没有），列完重搜；有本地结果时接在
  /// 后面，没有时对得好的（词首以上）是第一行（↩ 切过去），只是子串对上的排在兜底搜索后面；插件没添加时不列；↩ 收起、按编号切
  @Test func launcherListsWindows() async throws {
    let model = LauncherModel(usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [])
    var lists = 0
    var focused: [String] = []
    func window(_ id: Int, _ title: String) -> LauncherItem {
      let terms = LauncherItem.searchTerms(title, chinese: nil, english: title)
      return LauncherItem(
        kind: .window, target: String(id), title: title, subtitle: "Microsoft Word",
        names: terms.names, initials: terms.initials)
    }
    model.listWindows = {
      lists += 1
      return [window(42, "周报.docx"), window(43, "我的周报草稿")]
    }
    model.focusWindow = { focused.append($0) }
    model.prepareForShow()
    model.query = "周报"
    await model.windowLookup()
    #expect(lists == 1)
    // 「周报.docx」开头对上：第一行、默认选中；「我的周报草稿」只是子串：排在兜底搜索后面
    #expect(model.results.first?.target == "42" && model.selection == 0)
    let search = try #require(model.results.firstIndex { $0.kind == .search })
    let weak = try #require(model.results.firstIndex { $0.target == "43" })
    #expect(search < weak)
    // 同一次呼出里再打字不重列
    model.query = "周报.d"
    await model.windowLookup()
    #expect(lists == 1)
    model.execute(try #require(model.results.first { $0.kind == .window }))
    #expect(focused == ["42"])
    // 再呼出：重列
    model.didHide()
    model.prepareForShow()
    model.query = "周报"
    await model.windowLookup()
    #expect(lists == 2)
    // 插件没添加：不列
    model.didHide()
    var state = LauncherItem.ActionState()
    state.features.remove(.dockPreview)
    model.actionState = { state }
    model.prepareForShow()
    model.query = "周报"
    await model.windowLookup()
    #expect(!model.results.contains { $0.kind == .window })
    #expect(lists == 2)
  }

  /// 启动器那一行的副标题：App 名，最小化、隐藏、在别的桌面的再带上；没标题的（标题已经是 App 名）只写状态
  @Test func launcherSubtitle() {
    #expect(WindowSwitcher.launcherSubtitle(entry(1, pid: 10)) == "App 10")
    #expect(
      WindowSwitcher.launcherSubtitle(entry(1, pid: 10, state: .minimized)) == "App 10 · 已最小化")
    let untitled = WindowSwitcherModel.Entry(
      window: DockWindow(id: 2, title: "", state: .elsewhere, size: .zero), pid: 10, appName: "访达")
    #expect(WindowSwitcher.launcherSubtitle(untitled) == "在别的桌面")
  }

  /// 数字键：上面一排和小键盘的 1–9；0 不算
  @Test func digitKeys() {
    #expect(WindowSwitcher.digits[kVK_ANSI_1] == 1 && WindowSwitcher.digits[kVK_ANSI_9] == 9)
    #expect(WindowSwitcher.digits[kVK_ANSI_5] == 5 && WindowSwitcher.digits[kVK_ANSI_6] == 6)
    #expect(WindowSwitcher.digits[kVK_ANSI_Keypad7] == 7)
    #expect(WindowSwitcher.digits[kVK_ANSI_0] == nil)
    #expect(Set(WindowSwitcher.digits.values) == Set(1...9))
    // 没有窗口的 App 那一格的编号不会和真的窗口撞
    #expect(WindowSwitcher.placeholderID(1234) > 0x7FFF_0000)
  }

  /// 排第一的是前台 App 露着的那扇（现在用着的）→ 选第二张；前台是别的（本 App、桌面）或者第一张不在屏上 → 第一张
  @Test func initialSelectionSkipsTheCurrentWindow() {
    let entries = [entry(1, pid: 10), entry(2, pid: 20)]
    #expect(WindowSwitcher.initialSelection(entries, front: 10) == 1)
    #expect(WindowSwitcher.initialSelection(entries, front: 99) == 0)
    #expect(WindowSwitcher.initialSelection([entry(1, pid: 10)], front: 10) == 0)
    #expect(
      WindowSwitcher.initialSelection(
        [entry(1, pid: 10, state: .minimized), entry(2, pid: 20)], front: 10) == 0)
    #expect(WindowSwitcher.initialSelection([], front: 10) == 0)
  }

  /// 要一直按着的：快捷键里的 ⌘ ⌥ ⌃（⇧ 是往回挑，不算）；连按两下修饰键、菜单栏打开的（nil）一直开着
  @Test func holdingModifiers() {
    #expect(
      WindowSwitcher.holding(HotKey(keyCode: kVK_Tab, modifiers: optionKey)) == [.option])
    #expect(
      WindowSwitcher.holding(HotKey(keyCode: kVK_Tab, modifiers: cmdKey | shiftKey)) == [.command])
    #expect(
      WindowSwitcher.holding(HotKey(keyCode: kVK_Tab, modifiers: controlKey | optionKey))
        == [.control, .option])
    #expect(WindowSwitcher.holding(HotKey(doubleTap: .option)).isEmpty)
    #expect(WindowSwitcher.holding(nil).isEmpty)
    #expect(WindowSwitcher.isHolding([.option], [.option, .shift]))
    #expect(!WindowSwitcher.isHolding([.option], [.shift]))
    #expect(!WindowSwitcher.isHolding([.control, .option], [.option]))
    #expect(WindowSwitcher.isHolding([], []))
  }

  /// ↑↓：上一排 / 下一排同一个位置，那一排短就停在它最后一张，到头不动
  @Test func verticalMovesBetweenLines() {
    let lines = [0..<4, 4..<8, 8..<10]
    #expect(WindowSwitcher.vertical(1, by: 1, lines: lines) == 5)
    #expect(WindowSwitcher.vertical(7, by: 1, lines: lines) == 9)
    #expect(WindowSwitcher.vertical(9, by: -1, lines: lines) == 5)
    #expect(WindowSwitcher.vertical(2, by: -1, lines: lines) == 2)
    #expect(WindowSwitcher.vertical(9, by: 1, lines: lines) == 9)
    #expect(WindowSwitcher.vertical(0, by: 1, lines: []) == 0)
  }

  /// 换掉系统的 ⌘Tab（第 3 批）：要换、还没换 → 关掉（设成 false）；不要了、本 App 关着它 → 还回去（true）；一致时不动——
  /// 本 App 从没关过的（别的工具关的）不去开。系统切换 App 的键录不进录制框
  @Test func commandTabChange() {
    #expect(WindowSwitcher.commandTabChange(wanted: true, taken: false) == false)
    #expect(WindowSwitcher.commandTabChange(wanted: false, taken: true) == true)
    #expect(WindowSwitcher.commandTabChange(wanted: true, taken: true) == nil)
    #expect(WindowSwitcher.commandTabChange(wanted: false, taken: false) == nil)
    #expect(WindowSwitcher.holding(WindowSwitcher.commandTab) == [.command])
    #expect(WindowSwitcher.commandTab.isSystemSwitcherKey)
    #expect(HotKey(keyCode: kVK_Tab, modifiers: cmdKey | shiftKey).isSystemSwitcherKey)
    #expect(!HotKey(keyCode: kVK_Tab, modifiers: optionKey).isSystemSwitcherKey)
    #expect(!HotKey(keyCode: kVK_Tab, modifiers: cmdKey | optionKey).isSystemSwitcherKey)
  }

  /// 两个快捷键归程序坞预览（关着不注册）、默认 ⌥Tab 和 ⌥`，在快捷键页「程序坞预览」那一节
  @Test func hotKeysBelongToDockPreview() {
    #expect(HotKeyAction.windowSwitcher.feature == .dockPreview)
    #expect(HotKeyAction.windowSwitcherApp.feature == .dockPreview)
    #expect(
      HotKeyAction.windowSwitcher.defaultHotKey == HotKey(keyCode: kVK_Tab, modifiers: optionKey))
    #expect(
      HotKeyAction.windowSwitcherApp.defaultHotKey
        == HotKey(keyCode: kVK_ANSI_Grave, modifiers: optionKey))
    #expect(
      HotKeyAction.visibleSections(enabled: [.dockPreview]).contains {
        $0.actions == [.windowSwitcher, .windowSwitcherApp]
      })
    #expect(
      !HotKeyAction.visibleSections(enabled: []).contains { $0.actions.contains(.windowSwitcher) })
  }
}
