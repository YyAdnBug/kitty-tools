// 官网截图（按需启用，2026-11-03）：给官网出一套界面截图，内容是一个普通上班族真实在用的样子（不是测试图）。
// 这份存在 main 分支的 tools/WebsiteShotsTests.swift（2026-12-28 起；以前只在本地分支上，丢过一次），不进 macos 分支。
// 用的时候从发版 tag 开一个 worktree，拷进去跑，跑完把改过的拷回 tools/：
//   git worktree add --detach ../kitty-tools-site-shots macos-v0.12.0
//   cp tools/WebsiteShotsTests.swift ../kitty-tools-site-shots/macos/KittyToolsTests/
// 只有设了目录才跑，往里写 PNG（@2x 像素）：
//   TEST_RUNNER_KITTY_WEBSITE_SHOTS=<绝对目录> xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
//     -derivedDataPath macos/build/dd-site test -only-testing:KittyToolsTests/WebsiteShotsTests
// 再回 main 的检出里 swift tools/site-shots.swift <目录> [en] 转格式。
// 只出一张就 -only-testing 到那个函数（要带括号），如 'KittyToolsTests/WebsiteShotsTests/clipboard()'。
// 英文版（官网英文页）：加 -testLanguage en -testRegion US。假内容换成英文用户电脑上的样子（zh(_:en:)），
// 启动器打「sys」、换算打「30 celsius to fahrenheit」，翻译浮窗是一段中文译成英文。
//
// 两种出图法：
// - 屏上（要「屏幕录制」授权；用户 2026-11-03 同意随时跑）：毛玻璃 / 液态玻璃屏外画不出来（屏外是一块平的灰底，
//   macOS 26 起的玻璃干脆是空白），这些在屏幕上截——主屏左下角开一扇不激活的壁纸窗口，真的面板 / 窗口摆在它正中上方，
//   等入场动画走完，用 ScreenCaptureKit 只截那一扇（desktopIndependentWindow，不带系统阴影、圆角外透明，网站自己加阴影）；
//   几扇拼成的场景（截图标注、长截图）截那一块屏、只含自己的几扇窗口。每个函数几秒，截完窗口全部收走；外观只设在
//   自己的窗口上（不动 App 和系统的外观）。全套约四分钟（一种语言），跑的时候别点屏幕左下角（面板点外面会收起）。
// - 屏外（不弹窗、不要授权）：自己画背景的全屏类（状态屏、启动台、便签屏幕边缘那叠）和纯黑的刘海岛。
//
// 不碰本机数据：库都是内存库、图片在临时目录，偏好要改的放临时偏好域（defaultAppStorage），不读浏览器、不联网。
// 图里的假内容（图表、网页、桌面、照片感的渐变）都是这里用 CoreGraphics 现画的。
//
// 出的图（<场景>-light / -dark 是浅深两套）：
// - wallpaper-light / -dark：品牌壁纸 1600 × 1000 pt（奶油底 / 深酒红底上几团很柔的粉、蜜桃、淡紫色晕），屏上截的面板背后就是它
// - home：菜单栏左键的主界面，功能全开（屏上）
// - clipboard：剪贴板面板，一段工作文字选中、原地展开，另有图表图片、链接、颜色、代码、文件、片段（屏上）
// - launcher：启动器输入拼音首字母「xt」搜出系统设置这几个（屏上）
// - translate：翻译浮窗，一段英文、两个服务的译文都出完（屏上）
// - screenshot-annotate：截图框选 + 标注（矩形、箭头、序号、文字、马赛克盖住假邮箱），工具栏在选区下方（屏上：工具栏是玻璃）
// - launcher-calc：启动器里「30 摄氏度 转 华氏度」= 86 °F（屏上）
// - notes-capture：快速记一条（⌥N），写了三行（屏上）
// - notes-wall：全部便签窗口的便签墙，8 张纸色各不相同（任务五种状态、带颜色的字、代码块、带图的…），选中一张（屏上，真窗口）
// - notes-deck：屏幕边缘那叠，扇出的标签 + 一张预览卡，垫着壁纸（屏外；扇出时药丸本来就收起，图里没有它）
// - screenshot-scroll：长截图进行中（一扇长文章网页、选区粉框、右边面板里实时拼出的预览；屏上，三扇自己的窗口拼起来截）
// - shot-history：截图历史窗口，几张画出来的缩略图，选中第一张（屏上，真窗口）
// - status-screen：状态屏「马上回来」（只有屏外渲染一张，绝不真进入状态屏，mac-overlay-panel §11）
// - launchpad：启动台第一页，只摆苹果自带的 App、实用工具收进「其他」，背景是品牌壁纸（屏外）
// - dock-preview：程序坞预览，Safari 三扇窗口的缩略图（画出来的），鼠标停在第一扇（屏上）
// - island / island-board：刘海岛展开成卡片（已存到「桌面」+ 在访达中显示 / 打开）、点刘海叫出的「那一张」（屏外，透明底，
//   只有一张：岛本来就是纯黑的，不分浅深）
// - window-switcher：窗口切换器，几个 App 的六扇窗口（画出来的），选中第二扇（屏上）
// - window-layout：窗口布局摆完的样子：假桌面上三扇窗口占左半屏、右上角、右下角，位置由 WindowPlacement 算（画出来的整幅）
// - settings：设置 › 通用页顶（语言、外观、强调色；屏上，真窗口）
// 2026-12-30 起功能页每一节都有图，另有这些（屏上的除非另注；设置页都是真窗口）：
// - clipboard-code / clipboard-cards / snippets：剪贴板选中一段 SQL、「卡片」样式的那一排、片段
// - launcher-files / -kill / -time / -scripts：找文件、结束进程、时区、脚本命令
// - translate-word / translate-image：查单词的词典卡、截图翻译把译文盖回外文网页
// - pick-text：在图上选字（真的系统识字 + VisionKit 选字层）；clothesline：晾衣绳上夹着几张截图（屏外）
// - record-scene：录屏的整幅场景（选区框、摄像头小窗、点按圈、按键胶囊、录制条）
// - reminders / reminder-screen：设置 › 提醒、全屏提醒（屏外渲染，不真进全屏）；transcribe：转文字窗口
// - island-media / -record / -event / -awake / -shelf / -reminder / -listening：刘海岛的几种样子（屏外）
// - menubar-panel / app-shortcuts：菜单栏收纳的面板、App 快捷键面板
// - finder-menu、menubar-tidy、keep-awake、smooth-scroll、trackpad-gestures、bluetooth-snooze、key-remapping、plugins、sync：
//   各自的设置页；shortcuts：快捷键速查表；welcome：第一次打开的欢迎页
//
// 键位映射那张要假的规则和键盘：先在出图的 worktree 里把 KeyRemapping 的 profiles、connected 和 KeyRemappingTab 的
// keyboardID 三处 private 去掉（只为出图，不进任何分支）；别 start()，会真的改键盘。
// 带标题栏的真窗口截的时候临时激活本 App（不当 key 的窗口标题栏是灰的、开关不上色），每张一两秒，截完把前台还给原来的
// App——这几秒里键盘在本 App 上，跑整套时别用电脑。
import AppKit
import ScreenCaptureKit
import SwiftUI
import Testing
import VisionKit

@testable import KittyTools

/// 假内容的两种写法：测试宿主跑英文（xcodebuild 加 -testLanguage en -testRegion US）时出英文版（官网英文页用），
/// 写成英文用户自己电脑上的样子（不是把中文的生活直译过去）；中文跑出来和原来一样
nonisolated private func zh(_ chinese: String, en english: String) -> String {
  InterfaceLanguage.isEnglish ? english : chinese
}

@MainActor @Suite(.serialized)
struct WebsiteShotsTests {
  nonisolated private static let directory =
    ProcessInfo.processInfo.environment["KITTY_WEBSITE_SHOTS"]

  // MARK: 壁纸

  @Test(.enabled(if: directory != nil)) func wallpaper() throws {
    for dark in [false, true] {
      try Self.write(Self.wallpaper(dark: dark), "wallpaper-\(dark ? "dark" : "light")")
    }
  }

  // MARK: P0

  @Test(.enabled(if: directory != nil)) func home() async throws {
    Prefs.registerDefaults()
    let keys = Dictionary(
      uniqueKeysWithValues: HotKeyAction.allCases.compactMap { action in
        action.defaultHotKey.map { (action, $0.display) }
      })
    var state = LauncherItem.ActionState()
    state.features = Set(Feature.allCases.filter(\.isAvailable))
    for dark in [false, true] {
      let model = HomeModel(sections: Home.sections(state: state, keys: keys))
      try await Self.panelShot(
        "home", size: model.size, dark: dark, content: HomeView(model: model))
    }
  }

  @Test(.enabled(if: directory != nil)) func clipboard() async throws {
    Prefs.registerDefaults()
    let dir = FileManager.default.temporaryDirectory.appending(path: "kitty-site-\(UUID())")
    try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: dir) }
    let store = try ClipboardStore(
      db: Database(path: ":memory:"), images: ImageStore(directory: dir))
    func text(_ text: String, _ ago: Double, _ name: String, _ bundle: String) {
      var item = ClipItem(
        kind: .text, sourceName: name, sourceBundleID: bundle,
        copiedAt: .now.addingTimeInterval(-ago))
      item.text = text
      store.record(item)
    }
    // 从旧到新记：最新的在最上面
    var snippet = ClipItem(kind: .text, copiedAt: .now.addingTimeInterval(-1500))
    snippet.text = zh(
      "您好 {cursor}，\n附件是本周的周报，请查收。有问题随时找我。",
      en: "Hi {cursor},\nAttached is this week’s report. Let me know if you have any questions.")
    snippet.isSnippet = true
    snippet.note = zh("邮件开头", en: "Email greeting")
    store.record(snippet)
    let messages = (
      zh("微信", en: "Messages"), zh("com.tencent.xinWeChat", en: "com.apple.MobileSMS")
    )
    text(
      "Let's sync on the launch timeline tomorrow at 10am.", 2400, zh("邮件", en: "Mail"),
      "com.apple.mail")
    text(
      zh(
        "明天上午十点在 3 楼会议室过一下方案，记得带电脑",
        en: "Room 3B at 10 tomorrow to walk through the plan. Bring your laptop"),
      2100, messages.0, messages.1)
    text("#FF4D7E", 1200, "Safari", "com.apple.Safari")
    text(
      "SELECT city, COUNT(*) AS orders\nFROM orders\nWHERE created_at >= '2026-10-01'\nGROUP BY city\nORDER BY orders DESC\nLIMIT 10;",
      840, zh("终端", en: "Terminal"), "com.apple.Terminal")
    // 文件：临时目录里真建一个（行图标按文件类型取）
    let folder = dir.appending(path: zh("文稿", en: "Documents"))
    try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
    let pdf = folder.appending(path: zh("第四季度预算汇总.pdf", en: "Q4 Budget Summary.pdf"))
    try Self.pdfData().write(to: pdf)
    var file = ClipItem(
      kind: .file, sourceName: zh("访达", en: "Finder"), sourceBundleID: "com.apple.finder",
      copiedAt: .now.addingTimeInterval(-540))
    file.filePaths = [pdf.path]
    store.record(file)
    let link = zh("https://www.apple.com.cn/macos/", en: "https://www.apple.com/macos/")
    text(link, 360, "Safari", "com.apple.Safari")
    // 图片：一张图表，真写进图片目录（缩略图异步读它）
    let chart = Self.barChart()
    let png = try #require(
      NSBitmapImageRep(cgImage: chart).representation(using: .png, properties: [:]))
    var image = ClipItem(
      kind: .image, sourceName: messages.0, sourceBundleID: messages.1,
      copiedAt: .now.addingTimeInterval(-180))
    try png.write(to: store.images.url(for: image.id))
    image.image = .init(
      width: chart.width, height: chart.height, byteCount: png.count, sha256: "website")
    image.ocrText = zh("10 月各渠道销售额", en: "October Revenue by Channel")
    store.record(image)
    text(
      zh(
        "周五产品例会要点\n1. 新版首页下周三提测，设计稿今天定稿\n2. 会员续费提醒改成提前 7 天发\n3. 数据看板加上「次日留存」，周报里一起看",
        en:
          "Friday product sync\n1. New homepage goes to QA next Wednesday; designs are final today\n2. Send renewal reminders 7 days ahead instead of 3\n3. Add “Day-1 retention” to the dashboard and review it in the weekly report"
      ),
      70, zh("备忘录", en: "Notes"), "com.apple.Notes")
    for maxPixel in [72, 720] {
      _ = await ThumbnailView.load(image.id, images: store.images, maxPixel: maxPixel)
    }
    var preview = LinkPreview.Entry()
    preview.metadata = LinkMetadata(
      title: zh("macOS - Apple (中国大陆)", en: "macOS - Apple"),
      siteName: zh("Apple (中国大陆)", en: "Apple"))
    preview.image = NSImage(cgImage: Self.heroImage(), size: .zero)
    preview.icon = NSImage(systemSymbolName: "apple.logo", accessibilityDescription: nil)
    preview.tint = .systemGray
    preview.isLoading = false
    LinkPreview.shared.store(preview, for: try #require(URL(string: link)))
    let model = ClipboardPanelModel(store: store)
    if let first = model.visibleItems.first { model.select(first) }
    for dark in [false, true] {
      try await Self.panelShot(
        "clipboard",
        size: NSSize(
          width: ClipboardPanelView.width, height: ClipboardPanelView.height(for: model)),
        dark: dark, content: ClipboardPanelView(model: model))
    }
    // 选中代码那条：原地展开、带行号和语法着色
    model.select(try #require(model.visibleItems.first { $0.text?.hasPrefix("SELECT") == true }))
    for dark in [false, true] {
      try await Self.panelShot(
        "clipboard-code",
        size: NSSize(
          width: ClipboardPanelView.width, height: ClipboardPanelView.height(for: model)),
        dark: dark, content: ClipboardPanelView(model: model))
    }
    // 卡片样式：屏幕底部横着一排，顶上是收藏夹的标签
    for name in [zh("工作", en: "Work"), zh("常用", en: "Handy"), zh("旅行", en: "Travel")] {
      _ = store.createGroup(named: name)
    }
    let cards = ClipboardPanelModel(store: store)
    cards.cardsLayout = true
    _ = await ThumbnailView.load(
      image.id, images: store.images, maxPixel: ThumbnailView.lensPixel)
    for dark in [false, true] {
      try await Self.panelShot(
        "clipboard-cards", size: NSSize(width: 1280, height: ClipShelfView.height), dark: dark,
        content: ClipShelfView(model: cards))
    }
  }

  @Test(.enabled(if: directory != nil)) func launcher() async throws {
    Prefs.registerDefaults()
    let model = try Self.launcherModel()
    // 拼音首字母：xt = 系统设置、系统信息（后面还有内置的「识字」、文本编辑）；英文名字打前几个字母
    model.query = zh("xt", en: "sys")
    for dark in [false, true] {
      try await Self.panelShot(
        "launcher", size: NSSize(width: 720, height: LauncherPanelView.height(for: model)),
        dark: dark, content: LauncherPanelView(model: model))
    }
  }

  @Test(.enabled(if: directory != nil)) func translate() async throws {
    Prefs.registerDefaults()
    let saved = (ServiceIcons.shared.directory, ServiceIcons.shared.fetch)
    defer { (ServiceIcons.shared.directory, ServiceIcons.shared.fetch) = saved }
    ServiceIcons.shared.directory = FileManager.default.temporaryDirectory.appending(
      path: UUID().uuidString)
    ServiceIcons.shared.fetch = { _ in nil }
    let (suite, suiteName) = try Self.scratchDefaults()
    defer { suite.removePersistentDomain(forName: suiteName) }
    let services = TranslateServiceStore(services: [.zhipu, .builtin(.google)])
    let coordinator = TranslateCoordinator(
      services: services, history: try HistoryStore(db: Database(path: ":memory:")))
    coordinator.beginInput()
    // 英文版反过来：同事发来的一段中文，译成英文
    let english = InterfaceLanguage.isEnglish
    coordinator.sourceText =
      english
      ? "我们下周会上线重新设计的新手引导。早期反馈显示，新用户完成设置的速度快了 40%。"
      : "We're shipping the redesigned onboarding next week. Early feedback shows new users finish setup 40% faster."
    coordinator.detected = english ? .zhHans : .en
    coordinator.target = english ? .en : .zhHans
    coordinator.translatedSource = coordinator.sourceText
    coordinator.cards = [
      .init(
        service: .zhipu,
        state: .done(
          zh(
            "我们下周会上线重新设计的新手引导。早期反馈显示，新用户完成设置的速度快了 40%。",
            en:
              "We’re launching the redesigned onboarding next week. Early feedback shows new users finish setup 40% faster."
          ))),
      .init(
        service: .builtin(.google),
        state: .done(
          zh(
            "我们将于下周发布重新设计的入门流程。早期反馈表明，新用户完成设置的速度提高了 40%。",
            en:
              "We will release the redesigned onboarding flow next week. Early feedback indicates that new users complete setup 40% faster."
          ))),
    ]
    let speaker = Speaker()
    for dark in [false, true] {
      weak var shown: OverlayPanel?
      let view = TranslatePanelView(
        coordinator: coordinator, speaker: speaker,
        resize: { height, mustFit in
          // 同 AppDelegate.translatePanel：高度随内容
          guard let panel = shown else { return }
          let visible = (panel.screen ?? NSScreen.main)?.visibleFrame.height ?? 800
          panel.setContentHeight(
            TranslatePanelView.panelHeight(height, mustFit: mustFit, visible: visible),
            animated: false)
        }
      ).defaultAppStorage(suite)
      try await Self.panelShot(
        "translate", size: NSSize(width: 420, height: 420), dark: dark, content: view
      ) { shown = $0 }
    }
  }

  /// 截图框选 + 标注：冻结的是一张假桌面（一扇数据报表网页），选区里矩形、箭头、序号、文字，马赛克盖住页面上的假邮箱。
  /// 屏上截：工具栏是玻璃，屏外画出来是空白。一扇 1440 × 900 的无边框窗口摆在主屏左下角，只截它
  @Test(.enabled(if: directory != nil)) func screenshotAnnotate() async throws {
    Prefs.registerDefaults()
    let size = CGSize(width: 1440, height: 900)
    // 选区和标注是视图坐标（原点左下）；下面先按左上原点想，再翻过来
    func flip(_ rect: CGRect) -> CGRect {
      CGRect(x: rect.minX, y: size.height - rect.maxY, width: rect.width, height: rect.height)
    }
    func flip(_ point: CGPoint) -> CGPoint { CGPoint(x: point.x, y: size.height - point.y) }
    for dark in [false, true] {
      let desktop = Self.desktop(size, dark: dark)
      let report = Self.reportFrame
      let view = SelectionView(
        image: desktop, windows: [flip(report), CGRect(origin: .zero, size: size)],
        session: SelectionSession(mode: .capture, lastRegion: .zero))
      let window = NSWindow(
        contentRect: NSRect(origin: try Self.corner(), size: size), styleMask: [.borderless],
        backing: .buffered, defer: false)
      window.isReleasedWhenClosed = false
      window.level = .floating
      window.ignoresMouseEvents = true  // 鼠标经过不出悬停、放大镜
      window.appearance = NSAppearance(named: dark ? .darkAqua : .aqua)
      view.frame = NSRect(origin: .zero, size: size)
      window.contentView = view
      window.orderFrontRegardless()
      defer { window.orderOut(nil) }
      let origin = report.origin
      let card = Self.kpiCard(0)
      view.select(flip(CGRect(x: origin.x + 20, y: origin.y + 70, width: 1100, height: 476)))
      let arrow = Annotation(
        shape: .arrow(
          from: flip(CGPoint(x: origin.x + 548, y: origin.y + 292)),
          to: flip(CGPoint(x: origin.x + 640, y: origin.y + 352))),
        style: .init(color: .red, weight: .medium))
      view.annotations = [
        Annotation(
          shape: .rectangle(flip(card.insetBy(dx: -6, dy: -6))), style: .init(color: .red)),
        Annotation(
          shape: .text(
            zh("环比 +12.4%，这个月最好", en: "+12.4%, best month yet"),
            origin: flip(CGPoint(x: origin.x + 300, y: origin.y + 266))),
          style: .init(color: .red, weight: .medium)),
        arrow,
        Annotation(
          shape: .counter(1, center: flip(CGPoint(x: card.minX, y: card.minY))),
          style: .init(color: .pink)),
        Annotation(
          shape: .counter(2, center: flip(CGPoint(x: origin.x + 40, y: origin.y + 300))),
          style: .init(color: .pink)),
        Annotation(
          shape: .counter(3, center: flip(CGPoint(x: origin.x + 760, y: origin.y + 300))),
          style: .init(color: .pink)),
        Annotation(shape: .mosaic(flip(Self.emailFrame.insetBy(dx: -4, dy: -3)))),
      ]
      view.tool = .arrow
      view.selectedAnnotation = arrow.id
      try await Task.sleep(for: .seconds(1))
      try Self.write(
        try await Self.capture(window.frame, windows: [window]),
        "screenshot-annotate-\(dark ? "dark" : "light")")
    }
  }

  // MARK: P1

  @Test(.enabled(if: directory != nil)) func launcherCalc() async throws {
    Prefs.registerDefaults()
    let model = try Self.launcherModel()
    model.query = zh("30 摄氏度 转 华氏度", en: "30 celsius to fahrenheit")
    for dark in [false, true] {
      try await Self.panelShot(
        "launcher-calc", size: NSSize(width: 720, height: LauncherPanelView.height(for: model)),
        dark: dark, content: LauncherPanelView(model: model))
    }
  }

  /// 快速记一条（⌥N）：写了两三行
  @Test(.enabled(if: directory != nil)) func notesCapture() async throws {
    Prefs.registerDefaults()
    let store = try NoteStore(db: Database(path: ":memory:"))
    let model = NoteCaptureModel(store: store)
    model.draft = zh(
      "周四下午 3 点约了牙医\n记得带上次的片子和医保卡\n顺路去取干洗的外套",
      en:
        "Dentist Thursday at 3 PM\nBring last time’s X-rays and my insurance card\nPick up the coat from the dry cleaner on the way"
    )
    for dark in [false, true] {
      try await Self.panelShot(
        "notes-capture", size: NSSize(width: Style.listPanelWidth, height: model.height),
        dark: dark, content: NoteCaptureView(model: model))
    }
  }

  /// 全部便签窗口的便签墙：任务五种状态、带颜色的字、代码块、一张带图的……纸色各不相同（真窗口，屏上截）
  @Test(.enabled(if: directory != nil)) func notesWall() async throws {
    Prefs.registerDefaults()
    let dir = FileManager.default.temporaryDirectory.appending(path: "kitty-site-\(UUID())")
    try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: dir) }
    let store = try Self.wallStore(images: dir)
    for dark in [false, true] {
      let model = NotesWindowModel(store: store)
      model.layout = .wall
      model.selection = store.active.first { $0.title == Self.meetingTitle }?.id
      let notes = NotesWindow(model: model, frameName: nil)
      notes.window.setContentSize(NSSize(width: 1080, height: 560))
      try await Self.windowShot("notes-wall", notes.window, dark: dark, settle: 1.6)
    }
  }

  /// 屏幕边缘的那叠：扇出的标签 + 第一条的预览卡，垫着壁纸（屏外；扇出时边上的药丸收起来，图里没有它）
  @Test(.enabled(if: directory != nil)) func notesDeck() throws {
    Prefs.registerDefaults()
    let dir = FileManager.default.temporaryDirectory.appending(path: "kitty-site-\(UUID())")
    try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: dir) }
    let store = try Self.wallStore(images: dir)
    let size = CGSize(width: 1440, height: 900)
    let screen = NoteDeckScreen(
      name: "", frame: CGRect(origin: .zero, size: size),
      visibleFrame: CGRect(x: 0, y: 0, width: size.width, height: size.height - 33))
    let options = NoteDeckOptions()
    let frame = NoteDeckLayout.panelFrame(on: screen, edge: .right, options: options)
    let pill = NoteDeckLayout.pillFrame(
      on: screen, edge: .right, count: store.active.count, options: options)
    for dark in [false, true] {
      let model = NoteDeckModel(store: store)
      model.options = options
      model.edge = .right
      model.panelSize = frame.size
      model.pillCenter = frame.maxY - pill.midY
      model.setRevealed(true)
      model.send(.pillEntered(optionDown: false, allowed: true))
      if let meeting = store.active.first(where: { $0.title == Self.meetingTitle }) {
        model.setPreview(meeting.id)
      }
      let wallpaper = Self.wallpaper(dark: dark)
      try Self.offscreen(
        NoteDeckView(model: model)
          .frame(width: frame.width, height: frame.height)
          .background(alignment: .topLeading) {
            Image(decorative: wallpaper, scale: 2).resizable()
              .frame(width: size.width, height: size.height)
              .offset(x: -frame.minX, y: -(size.height - frame.maxY))
          }
          .clipped(),
        size: frame.size, dark: dark, name: "notes-deck-\(dark ? "dark" : "light")",
        crop: CGRect(x: frame.width - 400, y: frame.height / 2 - 310, width: 400, height: 620))
    }
  }

  /// 长截图进行中：一扇长文章网页、选区的粉框、右边的面板里实时拼出来的预览（三扇自己的窗口拼在主屏左下角，截那一块屏）
  @Test(.enabled(if: directory != nil)) func screenshotScroll() async throws {
    Prefs.registerDefaults()
    try #require(CGPreflightScreenCaptureAccess(), "要「屏幕录制」授权")
    let size = CGSize(width: 1440, height: 900)
    let browser = CGRect(x: 110, y: 64, width: 900, height: 800)  // 左上原点
    let viewport = CGSize(width: browser.width, height: browser.height - 52)
    let origin = try Self.corner()
    // 选区 = 网页的可见区（全局坐标，原点左下）
    let region = CGRect(
      x: origin.x + browser.minX, y: origin.y + size.height - browser.maxY,
      width: viewport.width, height: viewport.height)
    for dark in [false, true] {
      let page = Self.articlePage(width: viewport.width, dark: dark)
      let offsets: [CGFloat] = [0, 300, 600, 900, 1200, 1500, 1800]
      func frame(_ offset: CGFloat) throws -> CGImage {
        try #require(
          page.cropping(
            to: CGRect(x: 0, y: offset * 2, width: viewport.width * 2, height: viewport.height * 2))
        )
      }
      var stitcher = try #require(
        ScrollStitcher(first: try frame(0), scrollbarWidth: 32, maxHeight: 30_000))
      for offset in offsets.dropFirst() { _ = stitcher.add(try frame(offset)) }
      let shown = try frame(offsets.last ?? 0)
      let desktop = Self.paint(size) { context in
        NSImage(cgImage: Self.wallpaper(dark: dark), size: size).draw(
          in: CGRect(origin: .zero, size: size), from: .zero, operation: .sourceOver, fraction: 1,
          respectFlipped: true, hints: nil)
        Self.menuBar(width: size.width, dark: dark)
        let content = Self.browserChrome(
          browser, url: "travel.example.com/weekend/old-towns", dark: dark, context: context)
        NSGraphicsContext.saveGraphicsState()
        NSBezierPath(
          roundedRect: browser, xRadius: 16, yRadius: 16
        ).addClip()
        NSImage(cgImage: shown, size: content.size).draw(
          in: content, from: .zero, operation: .sourceOver, fraction: 1, respectFlipped: true,
          hints: nil)
        NSGraphicsContext.restoreGraphicsState()
      }
      let backdrop = Self.imageWindow(
        desktop, frame: NSRect(origin: origin, size: size), level: .floating)
      let border = NSWindow(
        contentRect: region.insetBy(dx: -ScrollBorderView.margin, dy: -ScrollBorderView.margin),
        styleMask: [.borderless], backing: .buffered, defer: false)
      border.isReleasedWhenClosed = false
      border.isOpaque = false
      border.backgroundColor = .clear
      border.level = .floating
      border.ignoresMouseEvents = true
      border.contentView = ScrollBorderView(animates: false)
      border.orderFrontRegardless()
      let screen = try #require(NSScreen.screens.first)
      let panel = ScrollCapturePanel(region: region, screen: screen)
      panel.appearance = NSAppearance(named: dark ? .darkAqua : .aqua)
      panel.ignoresMouseEvents = true
      panel.orderFrontRegardless()
      panel.layoutIfNeeded()
      panel.hudView.show(
        ScrollCapture.status(notice: nil, isFull: false, isLost: false, isAutoScrolling: false)
          .text, width: stitcher.width, height: stitcher.outputHeight)
      panel.hudView.updatePreview(stitcher: stitcher, scale: 2)
      defer {
        for window in [panel, border, backdrop] { window.orderOut(nil) }
      }
      try await Task.sleep(for: .seconds(1))
      try Self.write(
        try await Self.capture(backdrop.frame, windows: [backdrop, border, panel]),
        "screenshot-scroll-\(dark ? "dark" : "light")")
    }
  }

  /// 截图历史窗口：几张像样的缩略图（报表、长图、图表、照片、录屏封面），选中第一张（真窗口，屏上截）
  @Test(.enabled(if: directory != nil)) func shotHistory() async throws {
    Prefs.registerDefaults()
    let root = FileManager.default.temporaryDirectory.appending(path: "kitty-site-\(UUID())")
    defer { try? FileManager.default.removeItem(at: root) }
    let history = try ShotHistory(db: Database(path: ":memory:"), directory: root)
    try FileManager.default.createDirectory(at: root, withIntermediateDirectories: true)
    // 时间：今天的按「几分钟前」，昨天、前天的按下午几点（别出凌晨）
    let today = Calendar.current.startOfDay(for: .now)
    let shots: [(ShotHistory.Kind, CGImage, Date, String)] = [
      (.shot, Self.reportShot(), .now.addingTimeInterval(-6 * 60), "Safari"),
      (
        .scroll, Self.articlePage(width: 700, dark: false), .now.addingTimeInterval(-38 * 60),
        "Safari"
      ),
      (.shot, Self.barChart(), .now.addingTimeInterval(-95 * 60), zh("微信", en: "Messages")),
      (
        .shot, Self.photo(), today.addingTimeInterval(-86_400 + 17.5 * 3600),
        zh("照片", en: "Photos")
      ),
      (
        .video, Self.heroImage(), today.addingTimeInterval(-86_400 + 15.1 * 3600),
        zh("Keynote 讲演", en: "Keynote")
      ),
      (
        .shot, Self.reportShot(dark: true), today.addingTimeInterval(-2 * 86_400 + 16.3 * 3600),
        "Safari"
      ),
    ]
    var items: [ShotHistory.Item] = []
    for (kind, image, createdAt, source) in shots {
      let id = UUID()
      let png = try #require(
        NSBitmapImageRep(cgImage: image).representation(using: .png, properties: [:]))
      try png.write(to: history.url(for: id))
      let thumb = Self.scaled(image, maxPixel: 640)
      try #require(NSBitmapImageRep(cgImage: thumb).representation(using: .png, properties: [:]))
        .write(to: history.thumbnailURL(for: id))
      items.append(
        ShotHistory.Item(
          id: id, kind: kind, createdAt: createdAt,
          pixelSize: CGSize(width: image.width, height: image.height), scale: 2, source: source,
          savedPath: nil,
          filePath: kind == .video
            ? root.appending(path: zh("录屏.mov", en: "Screen Recording.mov")).path : nil,
          bytes: png.count))
    }
    history.seed(items)
    // 浅深共用一扇窗口：英文时同一个进程里新建的第二扇，工具栏上的筛选会排得比给它的宽还宽、被裁掉（2026-11-16 实测，
    // 「全部」那段的字没了、「录制」只剩半个；第一扇正常）
    let model = ShotHistoryModel(history: history)
    model.selection = items.first?.id
    let window = ShotHistoryWindow(model: model, frameName: nil)
    // 英文的四段筛选比中文宽，默认 960 宽时被搜索框挤着：英文版窗口放宽
    if InterfaceLanguage.isEnglish {
      window.window.setContentSize(NSSize(width: 1120, height: 620))
    }
    for dark in [false, true] {
      try await Self.windowShot("shot-history", window.window, dark: dark, settle: 1.6)
    }
  }

  /// 状态屏「马上回来」（屏外；绝不真进入状态屏，mac-overlay-panel §11）
  @Test(.enabled(if: directory != nil)) func statusScreen() throws {
    let size = CGSize(width: 1440, height: 900)
    let preset = try #require(StatusPreset.builtIn.first { $0.id == "back" })
    let screen = StatusScreen(
      showing: preset, startedAt: .now.addingTimeInterval(-725), elapsed: 725)
    try Self.offscreen(
      ZStack {
        Image(decorative: Self.desktop(size, dark: false), scale: 2)
        StatusScreenView(screen: screen)
      }, size: size, dark: false, name: "status-screen")
  }

  /// 启动台第一页：只摆苹果自带的 App（实用工具收进「其他」文件夹），背景是品牌壁纸（屏外）
  @Test(.enabled(if: directory != nil)) func launchpad() throws {
    let size = NSSize(width: 1440, height: 900)
    // 新系统里另带的几个（App 列表、两个 Siri、国内没有的 News）不摆
    let skipped = ["Apps.app", "Siri AI.app", "News.app", "Games.app"]
    let folders = ["/System/Applications", "/System/Applications/Utilities"]
    let paths = try folders.flatMap { folder in
      try FileManager.default.contentsOfDirectory(atPath: folder)
        .filter { $0.hasSuffix(".app") && !skipped.contains($0) }.map { "\(folder)/\($0)" }
    }
    // /Applications/Safari.app 是指向 /System/Cryptexes 的链接，按它取图标会带替身的小箭头：用解开后的路径
    let safari = URL(filePath: "/Applications/Safari.app").resolvingSymlinksInPath().path
    let apple = (paths + [safari]).map {
      LaunchpadCatalog.app(AppCatalog.item(path: $0, languages: Self.appLanguages))
    }
    // 照系统旧启动台默认的前几个排，其余按名字
    let order = [
      "com.apple.AppStore", "com.apple.Safari", "com.apple.mail", "com.apple.AddressBook",
      "com.apple.iCal", "com.apple.reminders", "com.apple.Notes", "com.apple.Maps",
      "com.apple.Photos", "com.apple.MobileSMS", "com.apple.FaceTime", "com.apple.Music",
      "com.apple.podcasts", "com.apple.TV", "com.apple.news", "com.apple.freeform",
      "com.apple.iBooksX", "com.apple.weather", "com.apple.clock", "com.apple.calculator",
      "com.apple.Preview", "com.apple.TextEdit", "com.apple.systempreferences",
    ]
    func rank(_ app: LaunchpadProjectApp) -> Int {
      order.firstIndex(of: app.bundleID ?? "") ?? order.count
    }
    let main = apple.filter { !$0.inUtilities }.sorted {
      (rank($0), $0.item.title) < (rank($1), $1.item.title)
    }
    let utilities = apple.filter(\.inUtilities)
    try #require(main.count >= 10, "本机苹果自带的 App 太少")
    var tiles = main.prefix(34).map { LaunchpadTile.app($0.ref) }
    if !utilities.isEmpty {
      // 同 LaunchpadLayout 默认排法里的那个文件夹（英文 Other）
      tiles.append(
        .folder(
          LaunchpadFolder(name: zh("其他", en: "Other"), pages: [utilities.map(\.ref)])))
    }
    let layout = LaunchpadLayout(pages: LaunchpadLayout.paginate(tiles, capacity: 35))
    for dark in [false, true] {
      let model = LaunchpadModel(
        layout: layout, catalog: apple, icons: LaunchpadIcons(), columns: 7, rows: 5,
        screenSize: size)
      model.wallpaper = LaunchpadWallpaper.render(
        source: Self.wallpaper(dark: dark), width: 640, height: 400)
      try Self.offscreen(
        LaunchpadView(model: model), size: size, dark: dark,
        name: "launchpad-\(dark ? "dark" : "light")", settle: 1.5)
    }
  }

  /// 程序坞预览：Safari 的三扇窗口缩略图（画出来的），鼠标停在第一扇上（屏上，垫着壁纸）
  @Test(.enabled(if: directory != nil)) func dockPreview() async throws {
    Prefs.registerDefaults()
    let icon = NSWorkspace.shared.icon(
      forFile: URL(filePath: "/Applications/Safari.app").resolvingSymlinksInPath().path)
    let windows = [
      DockWindow(id: 11, title: Self.reportTitle, state: .shown, size: Self.reportFrame.size),
      DockWindow(
        id: 12,
        title: Self.articleTitle, state: .shown, size: CGSize(width: 1280, height: 860)),
      DockWindow(
        id: 13, title: zh("会议室预订", en: "Book a Room"), state: .minimized,
        size: CGSize(width: 1200, height: 800)),
    ]
    let images: [CGWindowID: CGImage] = [
      11: Self.reportShot(),
      12: Self.articleShot(CGSize(width: 1280, height: 860)), 13: Self.bookingShot(),
    ]
    for dark in [false, true] {
      let model = DockPreviewModel()
      model.appName = "Safari"
      model.appIcon = icon
      model.edge = .bottom
      model.plan = DockPreviewLayout.plan(
        windows.map(\.size), edge: .bottom, along: 720, across: 860, compact: false)
      model.windows = Array(windows.prefix(model.plan.thumbs.count))
      model.closable = Set(windows.map(\.id))
      model.images = images
      model.hovered = 11
      try await Self.panelShot(
        "dock-preview", size: model.plan.panel, dark: dark, content: DockPreviewView(model: model))
    }
  }

  /// 刘海岛：展开成卡片（已存到「桌面」，在访达中显示 / 打开）和点刘海叫出的「那一张」。纯黑，透明背景（屏外）
  @Test(.enabled(if: directory != nil)) func island() throws {
    let notch = Island.Geometry.notch(width: 200, height: 32)
    let thumbnail = NSImage(cgImage: Self.scaled(Self.barChart(), maxPixel: 200), size: .zero)
    // 英文照 App 自己的英文（Localizable.xcstrings）和起名（ScreenshotOutput.availableURL）。字已经按语言挑好，
    // 用 "\(…)" 交给收 LocalizedStringResource 的参数（同 App 里传用户数据的写法，不再查目录）
    let savedTitle = zh("已存到「桌面」", en: "Saved to “Desktop”")
    let file = zh("截屏 2026-11-03 14.32.08.png", en: "Screenshot 2026-11-03 14.32.08.png")
    let saved = Island(
      showing: .init(
        title: "\(savedTitle)", detail: "\(file)", tone: .success,
        symbol: "checkmark.circle.fill", leading: .thumbnail(thumbnail)), geometry: notch,
      actions: [
        Island.Action("\(zh("在访达中显示", en: "Show in Finder"))") {},
        Island.Action("\(zh("打开", en: "Open"))") {},
      ],
      expanded: true)
    try Self.offscreen(
      IslandView(island: saved), size: notch.windowSize, dark: false, name: "island", trims: true)
    let quick = HotKeyAction.islandShortcuts.map {
      Island.Action($0.titleResource, symbol: $0.symbol) {}
    }
    let records = [
      Island.Record(
        content: .init(
          title: "\(savedTitle)", detail: "\(file)", tone: .success,
          symbol: "checkmark.circle.fill", leading: .thumbnail(thumbnail)),
        actions: [.reveal(URL(filePath: zh("/tmp/截屏.png", en: "/tmp/Screenshot.png")))],
        at: .now.addingTimeInterval(-130)),
      Island.Record(
        content: .init(
          title: "\(zh("已存为片段", en: "Saved as snippet"))",
          detail:
            "\(zh("您好 {cursor}，附件是本周的周报，请查收。", en: "Hi {cursor}, attached is this week’s report."))",
          tone: .success, symbol: "text.badge.star", leading: .tone), actions: [],
        at: .now.addingTimeInterval(-320)),
      Island.Record(
        content: .init(
          title: "\(zh("已复制色值", en: "Copied color"))", detail: "#FF4D7E", tone: .success,
          symbol: "checkmark.circle.fill", leading: .color(Self.hex(0xFF4D7E))), actions: [],
        at: .now.addingTimeInterval(-900)),
      // 英文：App 识字完岛上就是「已复制」+ 识别出的字（AppDelegate.copyRecognizedText）
      Island.Record(
        content: .init(
          title: "\(zh("识别出 3 行文字", en: "Copied"))",
          detail: "\(zh("已拷贝到剪贴板", en: "Q4 planning review · Thu 2:00 PM · Room 3B"))",
          tone: .success, symbol: "text.viewfinder", leading: .tone), actions: [],
        at: .now.addingTimeInterval(-2400)),
    ]
    try Self.offscreen(
      IslandView(
        island: Island(showing: nil, geometry: notch, board: records, quickActions: quick)),
      size: notch.windowSize, dark: false, name: "island-board", trims: true)
  }

  /// 设置 › 通用（外观、强调色那一段）：真的设置窗，屏上截（侧栏是玻璃）。偏好读临时域（全是默认值）
  @Test(.enabled(if: directory != nil)) func settings() async throws {
    Prefs.registerDefaults()
    let (suite, suiteName) = try Self.scratchDefaults()
    defer { suite.removePersistentDomain(forName: suiteName) }
    let restore = try Self.fakeStoredLanguage()
    defer { restore() }
    for dark in [false, true] {
      let navigation = SettingsNavigation(defaults: nil)
      navigation.page = .general
      let settings = SettingsWindow(
        navigation: navigation,
        page: { page in
          page == .general ? AnyView(GeneralTab().defaultAppStorage(suite)) : AnyView(EmptyView())
        }, onboarding: { AnyView(EmptyView()) }, frameName: nil)
      settings.window.setContentSize(NSSize(width: 780, height: 640))
      try await Self.windowShot("settings", settings.window, dark: dark, settle: 1.2)
    }
  }

  // MARK: 窗口切换器、窗口布局（2026-12-28，0.12.0）

  /// 窗口切换器：Safari、预览、终端的六扇窗口（画出来的），按最近用过排，选中第二扇（屏上，垫着壁纸）
  @Test(.enabled(if: directory != nil)) func windowSwitcher() async throws {
    Prefs.registerDefaults()
    let browser = CGSize(width: 1280, height: 860)
    let picture = CGSize(width: 1000, height: 677)
    let terminal = CGSize(width: 900, height: 600)
    let photoTitle = zh("江边晚霞.jpg", en: "Riverside Sunset.jpg")
    let chartTitle = zh("10 月各渠道销售额.png", en: "October Revenue by Channel.png")
    let shellTitle = "blog — zsh — 100×30"
    let apps: [(pid: pid_t, name: String, path: String)] = [
      (1, "Safari", "/Applications/Safari.app"),
      (2, zh("预览", en: "Preview"), "/System/Applications/Preview.app"),
      (3, zh("终端", en: "Terminal"), "/System/Applications/Utilities/Terminal.app"),
    ]
    let windows: [(DockWindow, Int, CGImage)] = [
      (
        DockWindow(id: 21, title: Self.articleTitle, state: .shown, size: browser), 0,
        Self.articleShot(browser)
      ),
      (
        DockWindow(id: 22, title: Self.reportTitle, state: .shown, size: Self.reportFrame.size), 0,
        Self.reportShot()
      ),
      (
        DockWindow(id: 23, title: photoTitle, state: .shown, size: picture), 1,
        Self.pictureShot(Self.photo(), title: photoTitle, size: picture)
      ),
      (
        DockWindow(id: 24, title: shellTitle, state: .elsewhere, size: terminal), 2,
        Self.paint(terminal) { context in
          Self.terminalPage(
            Self.windowChrome(
              CGRect(origin: .zero, size: terminal), title: shellTitle, dark: true, context: context
            ))
        }
      ),
      (
        DockWindow(id: 25, title: chartTitle, state: .shown, size: picture), 1,
        Self.pictureShot(Self.barChart(), title: chartTitle, size: picture)
      ),
      (
        DockWindow(
          id: 26, title: zh("会议室预订", en: "Book a Room"), state: .minimized,
          size: CGSize(width: 1200, height: 800)), 0, Self.bookingShot()
      ),
    ]
    for dark in [false, true] {
      let model = WindowSwitcherModel()
      model.entries = windows.map {
        .init(window: $0.0, pid: apps[$0.1].pid, appName: apps[$0.1].name)
      }
      for app in apps {
        model.icons[app.pid] = NSWorkspace.shared.icon(
          forFile: URL(filePath: app.path).resolvingSymlinksInPath().path)
      }
      for (window, _, image) in windows { model.images[window.id] = image }
      model.closable = Set(windows.filter { $0.0.state == .shown }.map(\.0.id))
      model.selected = 1
      model.plan = WindowSwitcher.plan(
        windows.map(\.0.size), size: .large, along: 1000, across: 900 * WindowSwitcher.heightShare,
        compact: false)
      try await Self.panelShot(
        "window-switcher", size: model.plan.panel, dark: dark,
        content: WindowSwitcherView(model: model))
    }
  }

  /// 窗口布局摆完的样子：网页占左半屏，会议室预订在右上角，图表在右下角。它自己没有界面，画的是结果；
  /// 三扇的位置就是按那几个动作时 App 会算出来的框（WindowPlacement，菜单栏以下的可用区域）
  @Test(.enabled(if: directory != nil)) func windowLayout() throws {
    let size = CGSize(width: 1440, height: 900)
    let visible = CGRect(x: 0, y: 0, width: size.width, height: size.height - 30)
    func frame(_ action: HotKeyAction) throws -> CGRect {
      let rect = try #require(WindowPlacement.frame(for: action, in: visible, window: .zero))
      return CGRect(
        x: rect.minX, y: size.height - rect.maxY, width: rect.width, height: rect.height)
    }
    let (left, topRight, bottomRight) = (
      try frame(.layoutLeftHalf), try frame(.layoutTopRight), try frame(.layoutBottomRight)
    )
    let chart = Self.barChart()
    let lake = Self.paint(CGSize(width: 800, height: 500)) { context in
      Self.landscape(
        CGRect(x: 0, y: 0, width: 800, height: 500), warm: false, context: context)
    }
    for dark in [false, true] {
      let image = Self.paint(size) { context in
        NSImage(cgImage: Self.wallpaper(dark: dark), size: size).draw(
          in: CGRect(origin: .zero, size: size), from: .zero, operation: .sourceOver, fraction: 1,
          respectFlipped: true, hints: nil)
        Self.menuBar(width: size.width, dark: dark)
        let title = zh("10 月各渠道销售额.png", en: "October Revenue by Channel.png")
        let picture = Self.windowChrome(bottomRight, title: title, dark: dark, context: context)
        Self.draw(chart, fitting: picture.insetBy(dx: 16, dy: 12), in: bottomRight)
        let photo = Self.windowChrome(
          topRight, title: zh("湖边早晨.jpg", en: "Morning by the Lake.jpg"), dark: dark,
          context: context)
        Self.draw(lake, filling: photo, in: topRight)
        let page = Self.browserChrome(
          left, url: "travel.example.com/weekend/old-towns", dark: dark, context: context)
        Self.draw(Self.articlePage(width: page.width, dark: dark), topOf: page, in: left)
      }
      try Self.write(image, "window-layout-\(dark ? "dark" : "light")")
    }
  }

  // MARK: 启动器搜文件和进程、欢迎页、提醒

  /// 启动器搜文件（假的文件，家目录写成 ~；不放 PDF、表格：它们的图标是本机默认打开它的那个 App 的）
  @Test(.enabled(if: directory != nil)) func launcherFiles() async throws {
    Prefs.registerDefaults()
    let model = try Self.launcherModel()
    func hit(_ path: String, _ type: String, _ daysAgo: Double) -> FileSearch.Hit {
      FileSearch.Hit(
        path: NSHomeDirectory() + path, name: (path as NSString).lastPathComponent,
        contentType: type, date: .now.addingTimeInterval(-daysAgo * 86_400))
    }
    model.query = zh("open 报告", en: "open report")
    model.showFiles(
      [
        hit(zh("/Documents/报告", en: "/Documents/Reports"), "public.folder", 3),
        hit(
          zh("/Documents/工作/季度报告汇总.md", en: "/Documents/Work/Quarterly Report.md"),
          "net.daringfireball.markdown", 1),
        hit(
          zh("/Downloads/年度报告附件", en: "/Downloads/Annual Report Attachments"),
          "public.folder", 2),
        hit(
          zh("/Desktop/报告封面.png", en: "/Desktop/Report Cover.png"), "public.png", 9),
        hit(
          "/Library/Mobile Documents/com~apple~CloudDocs/"
            + zh("周报/2026/第 39 周工作报告.txt", en: "Weekly/2026/Week 39 Report.txt"),
          "public.plain-text", 5),
      ], for: try #require(model.fileRequest))
    for dark in [false, true] {
      try await Self.panelShot(
        "launcher-files", size: NSSize(width: 720, height: LauncherPanelView.height(for: model)),
        dark: dark, content: LauncherPanelView(model: model))
    }
  }

  /// 启动器里 kill：后台进程和监听的端口（编的，不读本机）
  @Test(.enabled(if: directory != nil)) func launcherKill() async throws {
    Prefs.registerDefaults()
    let model = try Self.launcherModel()
    model.processTargets = { _ in
      let node = "/opt/homebrew/bin/node"
      return Processes.items(
        [
          .init(pid: 4321, memory: 312 << 20, path: node),
          .init(pid: 5173, memory: 180 << 20, path: node),
          .init(pid: 902, memory: 96 << 20, path: "/opt/homebrew/bin/python3.12"),
          .init(pid: 1474, memory: 64 << 20, path: "/usr/bin/ruby"),
          .init(pid: 387, memory: 8 << 20, path: "/usr/sbin/cfprefsd"),
        ], ports: [4321: [3000], 5173: [5173], 902: [8000, 8001]], excluding: [])
    }
    model.query = "kill "
    await model.processLookup()
    for dark in [false, true] {
      try await Self.panelShot(
        "launcher-kill", size: NSSize(width: 720, height: LauncherPanelView.height(for: model)),
        dark: dark, content: LauncherPanelView(model: model))
    }
  }

  /// 第一次打开：挑要用的功能（勾选读写都在临时偏好域）
  @Test(.enabled(if: directory != nil)) func welcome() async throws {
    Prefs.registerDefaults()
    let (suite, suiteName) = try Self.scratchDefaults()
    defer { suite.removePersistentDomain(forName: suiteName) }
    // 新装的样子：五个功能勾着、插件都没勾，再替他挑几个插件
    Feature.seedNewInstall(suite, domainName: suiteName)
    for feature in [Feature.snippets, .notes, .reminders] {
      suite.set(true, forKey: feature.prefsKey)
    }
    let view = OnboardingView(center: HotKeyCenter(), firstRun: true, screen: .welcome)
    let height = max(OnboardingView.size.height, NSHostingView(rootView: view).fittingSize.height)
    // 引导是设置窗上的一张 sheet，截设置窗截不到它：放进一扇看不见标题栏的窗口里截（要能当 key，勾选才上色）
    let window = NSWindow(
      contentRect: NSRect(x: 0, y: 0, width: OnboardingView.size.width, height: height),
      styleMask: [.titled, .fullSizeContentView], backing: .buffered, defer: false)
    window.isReleasedWhenClosed = false
    window.titlebarAppearsTransparent = true
    window.titleVisibility = .hidden
    window.contentView = NSHostingView(rootView: view.ignoresSafeArea().defaultAppStorage(suite))
    for dark in [false, true] {
      try await Self.windowShot("welcome", window, dark: dark, settle: 1.2)
    }
  }

  /// 设置 › 提醒：几条提醒和它们下一次响的时间（固定的列表和「现在」，不读写偏好）
  @Test(.enabled(if: directory != nil)) func reminders() async throws {
    Prefs.registerDefaults()
    let now = try #require(
      Calendar.current.date(from: DateComponents(year: 2026, month: 11, day: 2, hour: 8)))
    var water = Reminder.examples[0]
    water.isOn = true
    let list =
      [
        water,
        Reminder(
          id: "meeting", title: zh("周会", en: "Team Sync"),
          detail: zh("带上周报", en: "Bring the weekly report"), symbol: "busts",
          schedule: .init(kind: .weekly, time: 10 * 60, days: [2])),
        Reminder(
          id: "rent", title: zh("交房租", en: "Pay Rent"),
          schedule: .init(kind: .monthly, time: 9 * 60, day: 31), alert: .full),
        Reminder(
          id: "call", title: zh("给妈妈打电话", en: "Call Mom"),
          schedule: .init(kind: .once, date: now.addingTimeInterval(26 * 3600))),
        Reminder(
          id: "nap", title: zh("午休", en: "Lunch Break"), symbol: "sleeping-face",
          schedule: .init(kind: .weekly, time: 12 * 60 + 30, days: Reminder.Schedule.workdays),
          alert: .status, statusID: "back"),
      ] + Reminder.examples.dropFirst()
    let (suite, suiteName) = try Self.scratchDefaults()
    defer { TestDefaults.remove(suiteName) }
    try await Self.settingsShot("reminders", .reminders, suite: suite) {
      RemindersTab(fixed: list, now: now, plugins: [.reminders, .island, .statusScreen])
    }
  }

  // MARK: 每个功能一张（2026-12-30，官网和 README 每一节都配图）

  /// 片段：剪贴板面板切到「片段」，几条带备注和关键词的，选中一条展开（屏上）
  @Test(.enabled(if: directory != nil)) func snippets() async throws {
    Prefs.registerDefaults()
    let (store, dir) = try Self.snippetStore()
    defer { try? FileManager.default.removeItem(at: dir) }
    let model = ClipboardPanelModel(store: store)
    model.scope = .snippets
    if let first = model.visibleItems.first { model.select(first) }
    for dark in [false, true] {
      try await Self.panelShot(
        "snippets",
        size: NSSize(
          width: ClipboardPanelView.width, height: ClipboardPanelView.height(for: model)),
        dark: dark, content: ClipboardPanelView(model: model))
    }
  }

  /// 启动器：时区换算、脚本命令（屏上）
  @Test(.enabled(if: directory != nil)) func launcherTime() async throws {
    Prefs.registerDefaults()
    let model = try Self.launcherModel()
    let now = try Date("2026-11-03T06:32:00Z", strategy: .iso8601)
    let zone = try #require(TimeZone(identifier: zh("Asia/Shanghai", en: "America/New_York")))
    model.clock = { (now, zone) }
    model.query = zh("伦敦 3pm 是北京几点", en: "3pm London in New York")
    for dark in [false, true] {
      try await Self.panelShot(
        "launcher-time", size: NSSize(width: 720, height: LauncherPanelView.height(for: model)),
        dark: dark, content: LauncherPanelView(model: model))
    }
  }

  @Test(.enabled(if: directory != nil)) func launcherScripts() async throws {
    Prefs.registerDefaults()
    let package = zh("我的脚本", en: "My Scripts")
    func script(_ title: String, _ keyword: String, _ icon: ScriptCommand.Icon, _ summary: String)
      -> ScriptCommand
    {
      var script = ScriptCommand(
        path: "/Users/me/Scripts/\(keyword).sh", title: title, interpreter: ["/bin/zsh"])
      script.keyword = keyword
      script.icon = icon
      script.summary = summary
      script.package = package
      return script
    }
    let all = [
      script(
        zh("天气", en: "Weather"), "tq", .emoji("⛅"), zh("查一个城市今天的天气", en: "Today’s forecast for a city")
      ),
      script(
        zh("JSON 格式化", en: "Format JSON"), "json", .symbol("curlybraces"),
        zh("排好版再拷贝", en: "Pretty-print, then copy")),
      script(
        zh("Unix 时间戳", en: "Unix Timestamp"), "time", .emoji("⏱\u{FE0F}"),
        zh("时间戳和日期互转", en: "Convert to and from dates")),
      script(
        zh("切换深色模式", en: "Toggle Dark Mode"), "dark", .symbol("circle.lefthalf.filled"),
        zh("浅色和深色来回切", en: "Switch between light and dark")),
      script(
        zh("切换声音输出", en: "Switch Audio Output"), "out", .symbol("speaker.wave.2.fill"),
        zh("耳机、显示器、扬声器", en: "Headphones, display, or speakers")),
      script(
        zh("更新 Homebrew", en: "Update Homebrew"), "up", .emoji("🍺"),
        zh("边跑边显示输出", en: "Shows output as it runs")),
    ]
    let model = LauncherModel(usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [])
    model.engines = { [] }
    model.boundHotKey = { $0.defaultHotKey }
    model.scripts = { all }
    model.query = package
    for dark in [false, true] {
      try await Self.panelShot(
        "launcher-scripts", size: NSSize(width: 720, height: LauncherPanelView.height(for: model)),
        dark: dark, content: LauncherPanelView(model: model))
    }
  }

  /// 翻译：查一个词，系统词典的释义卡 + 大模型的一张（屏上）
  @Test(.enabled(if: directory != nil)) func translateWord() async throws {
    Prefs.registerDefaults()
    let saved = (ServiceIcons.shared.directory, ServiceIcons.shared.fetch)
    defer { (ServiceIcons.shared.directory, ServiceIcons.shared.fetch) = saved }
    ServiceIcons.shared.directory = FileManager.default.temporaryDirectory.appending(
      path: UUID().uuidString)
    ServiceIcons.shared.fetch = { _ in nil }
    let (suite, suiteName) = try Self.scratchDefaults()
    defer { TestDefaults.remove(suiteName) }
    var google = TranslateService.builtin(.google)
    google.isEnabled = true
    let coordinator = TranslateCoordinator(
      services: TranslateServiceStore(services: [google]),
      history: try HistoryStore(db: Database(path: ":memory:")))
    coordinator.beginInput()
    let english = InterfaceLanguage.isEnglish
    coordinator.sourceText = english ? "灵感" : "resilient"
    coordinator.detected = english ? .zhHans : .en
    coordinator.target = english ? .en : .zhHans
    coordinator.translatedSource = coordinator.sourceText
    coordinator.isWordLookup = true
    coordinator.dictionary =
      english
      ? DictionaryEntry(
        headword: "灵感", phonetic: "línggǎn",
        groups: [
          .init(
            partOfSpeech: "noun",
            senses: [
              .init(
                definition: "inspiration; a sudden creative idea",
                examples: ["突然来了灵感 to be struck by a sudden inspiration"])
            ])
        ])
      : DictionaryEntry(
        headword: "resilient", phonetic: "BrE rɪˈzɪlɪənt, AmE rəˈzɪljənt",
        groups: [
          .init(
            partOfSpeech: "adjective",
            senses: [
              .init(
                definition: "能复原的；有弹性的", note: "material",
                examples: ["a resilient rubber 有弹性的橡胶"]),
              .init(
                definition: "适应力强的；能很快恢复的", note: "person, economy",
                examples: ["Children are often very resilient. 孩子的适应力往往很强。"]),
            ])
        ])
    coordinator.cards = [
      .init(service: google, state: .done(english ? "inspiration" : "有弹性的；适应力强的"))
    ]
    let speaker = Speaker()
    for dark in [false, true] {
      weak var shown: OverlayPanel?
      let view = TranslatePanelView(
        coordinator: coordinator, speaker: speaker,
        resize: { height, mustFit in
          guard let panel = shown else { return }
          let visible = (panel.screen ?? NSScreen.main)?.visibleFrame.height ?? 800
          panel.setContentHeight(
            TranslatePanelView.panelHeight(height, mustFit: mustFit, visible: visible),
            animated: false)
        }
      ).defaultAppStorage(suite)
      try await Self.panelShot(
        "translate-word", size: NSSize(width: 420, height: 420), dark: dark, content: view
      ) { shown = $0 }
    }
  }

  /// 截图翻译盖回原图：一篇外文网页，选区里已经换成译文，选区外还是原文（屏上；译文是写好的，识字、排版、贴回走 App 自己的）
  @Test(.enabled(if: directory != nil)) func translateImage() async throws {
    Prefs.registerDefaults()
    let (suite, suiteName) = try Self.scratchDefaults()
    defer { TestDefaults.remove(suiteName) }
    suite.set(true, forKey: Prefs.translateScreenshotOverlay)
    let story = Self.foreignStory
    for dark in [false, true] {
      let page = CGRect(x: 340, y: 60, width: 760, height: 800)
      let desktop = Self.foreignDesktop(Self.sceneSize, page: page, dark: dark)
      try await Self.selectionScene(
        "translate-image", image: desktop, windows: [page],
        selection: CGRect(x: 364, y: 136, width: 712, height: 384), styles: suite, dark: dark,
        crop: CGRect(x: 200, y: 30, width: 1040, height: 650)
      ) { view in
        view.translateHandler = { image, scale in
          guard let lines = await OCR.recognizeLines(in: image) else { return .init() }
          let segments = await ScreenshotOverlay.prepareSegments(of: lines, in: image)
          let translations = segments.map { segment in
            story.first { $0.0.prefix(8) == segment.text.prefix(8) }?.1 ?? segment.text
          }
          return await ScreenshotOverlay.render(
            image, segments: segments, translations: translations, pixelsPerPoint: scale)
        }
        view.translateInPlace()
        for _ in 0..<100 where view.translated == nil {
          try await Task.sleep(for: .milliseconds(100))
        }
        try #require(view.translated != nil, "没翻出来")
        try await Task.sleep(for: .seconds(3))  // 顶上那句提示收起
      }
    }
  }

  /// 在图上选字：截图框好，按 O 认字，选中一段（屏上；高亮是系统的选字层画的）
  @Test(.enabled(if: directory != nil)) func pickText() async throws {
    Prefs.registerDefaults()
    let (suite, suiteName) = try Self.scratchDefaults()
    defer { TestDefaults.remove(suiteName) }
    suite.set(true, forKey: Prefs.screenshotPicksText)
    let phrase = zh("需要密码时找前台", en: "Ask the front desk")
    for dark in [false, true] {
      let board = CGRect(x: 330, y: 110, width: 780, height: 560)
      let desktop = Self.paint(Self.sceneSize) { context in
        Self.drawDesk(Self.sceneSize, dark: dark)
        Self.noticePicture(board, context: context, dark: dark)
      }
      try await Self.selectionScene(
        "pick-text", image: desktop, windows: [board],
        selection: CGRect(x: 370, y: 178, width: 700, height: 460), styles: suite, dark: dark,
        crop: CGRect(x: 176, y: 36, width: 1088, height: 680)
      ) { view in
        view.startPickingText()
        for _ in 0..<150 where view.textLayer == nil {
          try await Task.sleep(for: .milliseconds(100))
        }
        let layer = try #require(view.textLayer, "没认出字")
        let range = try #require(layer.text.range(of: phrase), "没找到要选的那句：\(layer.text)")
        let line = layer.text.lineRange(for: range)
        layer.selectedRanges = [
          line.lowerBound..<(layer.text[line].lastIndex { !$0.isNewline }.map(layer.text.index(after:))
            ?? line.upperBound)
        ]
        try await Task.sleep(for: .seconds(1))
      }
    }
  }

  /// 晾衣绳：菜单栏下面一根绳子，挂着几张截图（屏外）
  @Test(.enabled(if: directory != nil)) func clothesline() async throws {
    Prefs.registerDefaults()
    let root = FileManager.default.temporaryDirectory.appending(path: "kitty-site-\(UUID())")
    defer {
      try? FileManager.default.removeItem(at: root)
      ShotThumbnails.shared.clear()
    }
    let history = try ShotHistory(db: Database(path: ":memory:"), directory: root)
    try FileManager.default.createDirectory(at: root, withIntermediateDirectories: true)
    let lake = Self.paint(CGSize(width: 800, height: 500)) { context in
      Self.landscape(CGRect(x: 0, y: 0, width: 800, height: 500), warm: false, context: context)
    }
    let shots = [
      Self.reportShot(), Self.barChart(), Self.photo(), Self.bookingShot(), Self.heroImage(), lake,
    ]
    var items: [ShotHistory.Item] = []
    for (index, shot) in shots.enumerated() {
      let id = UUID()
      let thumb = Self.scaled(shot, maxPixel: 640)
      try #require(NSBitmapImageRep(cgImage: thumb).representation(using: .png, properties: [:]))
        .write(to: history.thumbnailURL(for: id))
      items.append(
        ShotHistory.Item(
          id: id, kind: .shot, createdAt: .now.addingTimeInterval(-Double(index) * 90),
          pixelSize: CGSize(width: shot.width, height: shot.height), scale: 2, source: "Safari",
          bytes: 1))
    }
    history.seed(items)
    for item in items { _ = await ShotThumbnails.shared.image(for: item, in: history) }
    let width: CGFloat = 1000
    let height = ClotheslineLayout.panelHeight(width: width)
    let line = Clothesline(history: history)
    line.model.setPegged(items.map(\.id))
    line.layout(width: width, gap: ClotheslineLayout.gap(notch: nil))
    line.settleNow()
    // 取整：带小数的高度会在顶上多出一行透明像素，转格式时被当成圆角面板
    let size = CGSize(width: width, height: (height + 60).rounded(.down))
    for dark in [false, true] {
      let desk = Self.paint(size) { _ in Self.drawDesk(size, dark: dark) }
      try Self.offscreen(
        ZStack(alignment: .top) {
          Image(decorative: desk, scale: 2)
          ClotheslineView(model: line.model).frame(width: width, height: height)
            .padding(.top, 30)
        }, size: size, dark: dark, name: "clothesline-\(dark ? "dark" : "light")", settle: 1)
    }
  }

  /// 正在录屏：选区边框、录制条、摄像头小窗、点按圈和按键胶囊（屏上，几扇自己的窗口拼起来截）
  @Test(.enabled(if: directory != nil)) func recordScene() async throws {
    Prefs.registerDefaults()
    let size = Self.sceneSize
    let origin = try Self.corner()
    let browser = CGRect(x: 170, y: 70, width: 1100, height: 700)  // 左上原点
    let region = CGRect(
      x: origin.x + browser.minX, y: origin.y + size.height - browser.maxY, width: browser.width,
      height: browser.height)
    let screen = CGRect(origin: origin, size: size)
    for dark in [false, true] {
      let desktop = Self.paint(size) { context in
        Self.drawDesk(size, dark: dark)
        let page = Self.browserChrome(
          browser, url: "travel.example.com/weekend/old-towns", dark: dark, context: context)
        Self.draw(Self.articlePage(width: page.width, dark: dark), topOf: page, in: browser)
      }
      let backdrop = Self.imageWindow(desktop, frame: screen, level: .floating)
      let border = NSWindow(
        contentRect: region.insetBy(dx: -ScrollBorderView.margin, dy: -ScrollBorderView.margin),
        styleMask: [.borderless], backing: .buffered, defer: false)
      border.isReleasedWhenClosed = false
      border.isOpaque = false
      border.backgroundColor = .clear
      border.level = .floating
      border.ignoresMouseEvents = true
      border.contentView = ScrollBorderView(animates: false)
      border.orderFrontRegardless()
      let input = InputOverlay(frame: region, clicks: true, keysBottom: region.minY + 28)
      input.panel.orderFrontRegardless()  // 不 present：不装鼠标键盘监听
      input.press(0, at: CGPoint(x: region.minX + 470, y: region.minY + 250), animated: false)
      for key in ["⌘", "C"].prefix(1) { input.showKey(key + "C", animated: false) }
      let bubble = RecordCamera.defaultFrame(
        diameter: RecordCamera.Size.medium.diameter, region: region, visible: screen)
      let camera = NSWindow(
        contentRect: bubble, styleMask: [.borderless], backing: .buffered, defer: false)
      camera.isReleasedWhenClosed = false
      camera.isOpaque = false
      camera.backgroundColor = .clear
      camera.level = .floating
      camera.ignoresMouseEvents = true
      let face = CameraBubble(frame: NSRect(origin: .zero, size: bubble.size))
      let portrait = NSImageView(frame: face.bounds)
      portrait.image = NSImage(cgImage: Self.portrait(), size: bubble.size)
      face.addSubview(portrait)
      camera.contentView = face
      camera.orderFrontRegardless()
      let hud = RecordingHUD(
        state: .recording(83), stopKey: "⌥R", systemAudio: true, microphone: true)
      hud.arrange(
        region: region, screen: screen, visible: screen.insetBy(dx: 0, dy: 16), display: nil,
        isFullScreen: false)
      hud.panel.appearance = NSAppearance(named: dark ? .darkAqua : .aqua)
      hud.panel.ignoresMouseEvents = true
      hud.panel.orderFrontRegardless()
      defer {
        hud.close()
        input.panel.orderOut(nil)
        for window in [camera, border, backdrop] { window.orderOut(nil) }
      }
      try await Task.sleep(for: .seconds(0.5))
      try Self.write(
        try await Self.capture(
          backdrop.frame, windows: [backdrop, border, input.panel, camera, hud.panel]),
        "record-scene-\(dark ? "dark" : "light")")
    }
  }

  /// 转文字的窗口：一段例会录音，带时间，两段对照着译文（屏上，真窗口）
  @Test(.enabled(if: directory != nil)) func transcribe() async throws {
    Prefs.registerDefaults()
    let (suite, suiteName) = try Self.scratchDefaults()
    defer { TestDefaults.remove(suiteName) }
    let center = TranscribeCenter(
      dataDirectory: URL.temporaryDirectory.appending(path: "kitty-site-\(UUID())"))
    let lines: [(Double, String, String)] = [
      (
        0, zh("我们先过一下上周的数据，主要看留存和转化。", en: "Let’s start with last week’s numbers, mainly retention."),
        zh("Let’s start with last week’s numbers, mainly retention and conversion.", en: "先看上周的数据，主要是留存。")
      ),
      (
        9, zh("首页改版之后，次日留存涨了大概四个点，比预期好。", en: "Day-1 retention is up about four points after the redesign."),
        zh("Day-1 retention is up about four points since the redesign, better than we expected.",
          en: "改版之后次日留存涨了大概四个点。")
      ),
      (
        21, zh("会员续费提醒下周开始提前七天发，文案我今天给出来。", en: "Renewal reminders go out seven days ahead starting next week."),
        ""
      ),
      (
        34, zh("数据看板还差一张渠道对比的图，周三之前补上。", en: "The dashboard still needs a channel comparison by Wednesday."),
        ""
      ),
      (
        48, zh("好，那下次例会还是周五下午两点，三楼会议室。", en: "Great. Next sync is Friday at two, same room."), ""
      ),
    ]
    let name = zh("录音 2026-11-03 14.02.10", en: "Recording 2026-11-03 14.02.10")
    for dark in [false, true] {
      let document = TranscriptDocument(media: URL(fileURLWithPath: "/tmp/\(name).m4a"))
      document.state = .ready
      let locale = zh("zh_CN", en: "en_US")
      document.locale = Locale(identifier: locale)
      var segments = lines.enumerated().map { index, line in
        Transcript.Segment(
          start: line.0, end: index + 1 < lines.count ? lines[index + 1].0 : 58, text: line.1)
      }
      for index in lines.indices where !lines[index].2.isEmpty {
        segments[index].translation = lines[index].2
      }
      document.transcript = Transcript(
        locale: locale, segments: segments, duration: 58, created: .now, summary: nil)
      document.saved = URL(fileURLWithPath: "/tmp/\(name).md")
      document.now = 24
      let window = NSWindow(
        contentViewController: .windowContent(
          TranscriptView(document: document, center: center).defaultAppStorage(suite)))
      window.title = document.title
      window.styleMask = [.titled, .closable, .miniaturizable, .resizable, .fullSizeContentView]
      window.toolbarStyle = .unified
      window.isReleasedWhenClosed = false
      window.setContentSize(NSSize(width: 760, height: 430))
      try await Self.windowShot("transcribe", window, dark: dark, settle: 1.2)
    }
  }

  /// 刘海岛的几种样子：正在播放、录屏计时、下一个日程、文件暂存 + 月历、保持唤醒、提醒、按住说话（屏外，透明底，各一张）
  @Test(.enabled(if: directory != nil)) func islandStates() throws {
    Prefs.registerDefaults()
    let notch = Island.Geometry.notch(width: 200, height: 32)
    func shot(_ name: String, _ island: Island) throws {
      try Self.offscreen(
        IslandView(island: island), size: notch.windowSize, dark: false, name: "island-\(name)",
        trims: true)
    }
    func card(_ activities: [Island.Activity]) -> Island {
      let island = Island(showing: nil, geometry: notch, activities: activities)
      island.tapped()
      return island
    }
    let cover = NSImage(cgImage: Self.scaled(Self.photo(), maxPixel: 512), size: .zero)
    let playing = NowPlayingSnapshot(
      bundleID: "com.apple.Music", parentBundleID: nil, appName: zh("音乐", en: "Music"),
      title: zh("江边的晚霞", en: "Riverside Sunset"), artist: zh("示例乐队", en: "The Samples"),
      album: "", duration: 240, elapsed: 84, timestamp: .now, rate: 1, isPlaying: true,
      canPrevious: true, canNext: true, canSeek: true, shuffle: 1, repeatMode: 1, artworkID: "a",
      artwork: nil)
    try shot(
      "media",
      card([
        Island.Activity(
          id: NowPlaying.activityID, kind: .media, title: playing.title, detail: playing.artist,
          symbol: "music.note",
          media: Island.Media(
            snapshot: playing, artwork: cover, tint: ArtworkTint.color(of: cover), appIcon: nil,
            send: { _ in }, seek: { _ in }, open: {}))
      ]))
    let recording = Island.Activity(
      id: "record", kind: .record, title: zh("录屏中", en: "Recording"),
      symbol: "record.circle.fill", tone: .error,
      trailing: .elapsed(since: .now.addingTimeInterval(-83)),
      actions: [
        Island.Action("\(zh("停止", en: "Stop"))") {}, Island.Action("\(zh("暂停", en: "Pause"))") {},
      ])
    let compressing = Island.Activity(
      id: "compress", kind: .progress, title: zh("正在压缩", en: "Compressing"),
      detail: zh("录屏 2026-11-03 14.02.08.mov", en: "Screen Recording 2026-11-03.mov"),
      symbol: "film", trailing: .fraction(0.37),
      actions: [Island.Action("\(zh("停止", en: "Stop"))") {}])
    try shot("record", card([recording, compressing]))
    let start = Date.now.addingTimeInterval(8 * 60 + 2)
    var event = NextEvent.activity(
      NextEvent.Entry(
        id: "e", title: zh("产品周会", en: "Standup"), start: start,
        end: start.addingTimeInterval(1800), url: URL(string: "https://zoom.us/j/1")),
      join: { _ in }, openCalendar: {})
    event.detail = zh("10:30–11:00 · 三楼会议室", en: "10:30–11:00 AM · Room 3B")  // 别跟着跑测试的钟点走
    try shot("event", card([event]))
    try shot(
      "awake", card([KeepAwake.activity(until: .now.addingTimeInterval(3600), display: true) {}]))
    // 点刘海那一张：快捷动作 + 暂存的文件 + 月历和今天的日程
    let quick = HotKeyAction.islandShortcuts.map {
      Island.Action($0.titleResource, symbol: $0.symbol) {}
    }
    let day = try #require(
      Calendar.current.date(from: DateComponents(year: 2026, month: 11, day: 3, hour: 9)))
    let agenda = Island.Agenda(
      items: [
        Island.AgendaItem(
          id: "1", title: zh("产品周会", en: "Standup"), time: "10:30",
          color: Self.hex(0x5B7CFA).cgColor),
        Island.AgendaItem(
          id: "2", title: zh("设计评审", en: "Design Review"), time: "14:00",
          color: Self.hex(0xFF9F0A).cgColor),
        Island.AgendaItem(
          id: "3", title: zh("牙医", en: "Dentist"), time: "18:30",
          color: Self.hex(0x34C759).cgColor),
      ], busy: [3, 5, 12, 13, 20, 27])
    let shelf = [
      zh("季度方案.md", en: "Q4 Plan.md"), zh("封面.png", en: "Cover.png"),
      zh("素材.zip", en: "Assets.zip"), zh("会议纪要.txt", en: "Minutes.txt"),
    ].map { URL(filePath: "/tmp/kitty-site-shelf/\($0)") }
    try shot(
      "shelf",
      Island(
        showing: nil, geometry: notch, board: [], quickActions: quick, showsHistory: false,
        calendarDay: day, agenda: agenda, shelf: shelf))
    // 提醒到点：挂在刘海上，有「知道了」「稍后」
    var due = Island.Content(
      title: "\(zh("周会", en: "Team Sync"))",
      detail: "\(zh("带上周报", en: "Bring the weekly report"))", tone: .info, symbol: "alarm.fill",
      leading: .tone)
    due.isPinned = true
    try shot(
      "reminder",
      Island(
        showing: due, geometry: notch,
        actions: [
          Island.Action("\(zh("知道了", en: "Got It"))") {},
          Island.Action("\(zh("稍后 5 分钟", en: "Snooze 5 Min"))") {},
        ], expanded: true))
    var listening = Island.Content(
      title: HoldToTalk.listening,
      detail: "\(zh("明天下午三点在三楼会议室开周会", en: "Let’s move the review to Friday at two"))",
      tone: .progress, symbol: HoldToTalk.symbol, leading: .tone)
    listening.keepsOpen = true
    try shot("listening", Island(showing: listening, geometry: notch))
  }

  /// 全屏提醒：整屏压暗、中间一张卡，倒数 20 秒（屏外）
  @Test(.enabled(if: directory != nil)) func reminderScreen() throws {
    Prefs.registerDefaults()
    let size = Self.sceneSize
    let example = Reminder.examples[1]
    let model = ReminderScreenModel(
      content: .init(
        title: example.displayTitle, detail: example.displayDetail, symbol: "sleeping-face",
        seconds: 20, snoozes: [5, 15, 60]), remaining: 18, isSettled: true)
    try Self.offscreen(
      ZStack {
        Image(decorative: Self.desktop(size, dark: false), scale: 2)
        ReminderScreenView(model: model)
      }, size: size, dark: false, name: "reminder-screen")
  }

  /// App 快捷键的面板：访达的菜单快捷键按菜单分栏列出来（屏上）
  @Test(.enabled(if: directory != nil)) func appShortcuts() async throws {
    Prefs.registerDefaults()
    typealias Row = (String, String)
    let english: [(String, [Row])] = [
      ("Finder", [("Settings", "⌘,"), ("Empty Trash", "⇧⌘⌫"), ("Hide Finder", "⌘H")]),
      (
        "File",
        [
          ("New Finder Window", "⌘N"), ("New Folder", "⇧⌘N"), ("New Tab", "⌘T"), ("Open", "⌘O"),
          ("Close Window", "⌘W"), ("Get Info", "⌘I"), ("Duplicate", "⌘D"), ("Quick Look", "⌘Y"),
          ("Move to Trash", "⌘⌫"),
        ]
      ),
      (
        "Edit",
        [
          ("Undo", "⌘Z"), ("Redo", "⇧⌘Z"), ("Cut", "⌘X"), ("Copy", "⌘C"), ("Paste", "⌘V"),
          ("Select All", "⌘A"), ("Emoji & Symbols", "🌐E"),
        ]
      ),
      (
        "View",
        [
          ("as Icons", "⌘1"), ("as List", "⌘2"), ("as Columns", "⌘3"), ("Show Path Bar", "⌥⌘P"),
          ("Enter Full Screen", "🌐F"),
        ]
      ),
      (
        "Go",
        [
          ("Back", "⌘["), ("Forward", "⌘]"), ("Enclosing Folder", "⌘↑"), ("Downloads", "⌥⌘L"),
          ("Applications", "⇧⌘A"), ("Go to Folder", "⇧⌘G"), ("Connect to Server", "⌘K"),
        ]
      ),
      ("Window", [("Minimize", "⌘M"), ("Fill", "🌐⌃F"), ("Center", "🌐⌃C")]),
    ]
    let chinese: [(String, [Row])] = [
      ("访达", [("设置", "⌘,"), ("清倒废纸篓", "⇧⌘⌫"), ("隐藏访达", "⌘H")]),
      (
        "文件",
        [
          ("新建访达窗口", "⌘N"), ("新建文件夹", "⇧⌘N"), ("新建标签页", "⌘T"), ("打开", "⌘O"), ("关闭窗口", "⌘W"),
          ("显示简介", "⌘I"), ("复制", "⌘D"), ("快速查看", "⌘Y"), ("移到废纸篓", "⌘⌫"),
        ]
      ),
      (
        "编辑",
        [
          ("撤销", "⌘Z"), ("重做", "⇧⌘Z"), ("剪切", "⌘X"), ("拷贝", "⌘C"), ("粘贴", "⌘V"), ("全选", "⌘A"),
          ("表情与符号", "🌐E"),
        ]
      ),
      (
        "显示",
        [("为图标", "⌘1"), ("为列表", "⌘2"), ("为分栏", "⌘3"), ("显示路径栏", "⌥⌘P"), ("进入全屏幕", "🌐F")]
      ),
      (
        "前往",
        [
          ("返回", "⌘["), ("前进", "⌘]"), ("上层文件夹", "⌘↑"), ("下载", "⌥⌘L"), ("应用程序", "⇧⌘A"),
          ("前往文件夹", "⇧⌘G"), ("连接服务器", "⌘K"),
        ]
      ),
      ("窗口", [("最小化", "⌘M"), ("填充", "🌐⌃F"), ("居中", "🌐⌃C")]),
    ]
    var reading = MenuReading()
    for (bar, menu) in (InterfaceLanguage.isEnglish ? english : chinese).enumerated() {
      for (index, row) in menu.1.enumerated() {
        reading.shortcuts.append(
          MenuShortcut(
            menu: menu.0, path: [], title: row.0, keys: row.1, location: [bar + 1, index]))
      }
    }
    for dark in [false, true] {
      let model = AppShortcutsModel()
      model.load(
        reading, name: zh("访达", en: "Finder"),
        icon: NSWorkspace.shared.icon(forFile: "/System/Library/CoreServices/Finder.app"),
        available: NSSize(width: 1100, height: 620))
      try await Self.panelShot(
        "app-shortcuts", size: model.layout.size, dark: dark, content: AppShortcutsView(model: model)
      )
    }
  }

  /// 菜单栏收纳：设置页的几排布局（真窗口）和点小箭头出来的那一条（屏上）。不 start：不动真的菜单栏
  @Test(.enabled(if: directory != nil)) func menuBarTidy() async throws {
    Prefs.registerDefaults()
    let (suite, suiteName) = try Self.scratchDefaults()
    defer { TestDefaults.remove(suiteName) }
    let tidy = MenuBarTidy(defaults: suite)
    let apps: [(String, String, MenuBarSections.Section)] = [
      ("com.apple.iCal", zh("日历", en: "Calendar"), .shown),
      ("com.apple.Notes", zh("备忘录", en: "Notes"), .shown),
      ("com.apple.Music", zh("音乐", en: "Music"), .hidden),
      ("com.apple.weather", zh("天气", en: "Weather"), .hidden),
      ("com.apple.reminders", zh("提醒事项", en: "Reminders"), .hidden),
      ("com.apple.MobileSMS", zh("信息", en: "Messages"), .hidden),
      ("com.apple.Photos", zh("照片", en: "Photos"), .hidden),
      ("com.apple.podcasts", zh("播客", en: "Podcasts"), .alwaysHidden),
      ("com.apple.stocks", zh("股市", en: "Stocks"), .alwaysHidden),
    ]
    tidy.apps = apps.map {
      .init(bundleID: $0.0, name: $0.1, pid: -1, count: 1, outsideApplications: false)
    }
    tidy.sections = Dictionary(uniqueKeysWithValues: apps.map { ($0.0, $0.2) })
    try await Self.settingsShot(
      "menubar-tidy", .menuBarTidy, suite: suite,
      values: [Prefs.menuBarTidyAlwaysHidden: true]
    ) { MenuBarTidyTab(tidy: tidy, trusted: true, legacy: false, overflowed: []) }
    let model = MenuBarPanelModel()
    let hidden = apps.filter { $0.2 == .hidden }
    model.groups = [
      .init(
        id: "hidden", title: String(localized: MenuBarTidyTab.hiddenTitle),
        items: hidden.enumerated().map { index, app in
          .init(
            id: "\(app.0)#0", bundleID: app.0, index: 0, name: app.1, hint: Array("ASDFG")[index])
        })
    ]
    model.canSwitch = true
    model.compact = false
    model.selection = "\(hidden[0].0)#0"
    for dark in [false, true] {
      try await Self.panelShot(
        "menubar-panel", size: model.size, dark: dark, content: MenuBarPanelView(model: model))
    }
  }

  /// 各插件的设置页（真的设置窗，屏上）：保持唤醒、平滑滚动、键位映射、触控板手势、睡眠关蓝牙、访达右键、插件页、同步
  @Test(.enabled(if: directory != nil)) func pluginPages() async throws {
    Prefs.registerDefaults()
    let (suite, suiteName) = try Self.scratchDefaults()
    defer { TestDefaults.remove(suiteName) }
    try await Self.settingsShot(
      "finder-menu", .finderMenu, suite: suite, scroll: 0.13
    ) {
      FinderMenuTab(
        extensionEnabled: true, finderAutomation: .granted, desktopInICloud: false,
        defaults: suite, startTarget: .image)
    }
    try await Self.settingsShot(
      "keep-awake", .keepAwake, suite: suite,
      values: [Prefs.keepAwakeSchedule: KeepAwakePlan.Schedule(isOn: true).encoded]
    ) {
      KeepAwakeTab(
        keepAwake: KeepAwake(defaults: suite),
        apps: ["com.apple.QuickTimePlayerX", "com.apple.TV"])
    }
    try await Self.settingsShot(
      "smooth-scroll", .smoothScroll, suite: suite,
      values: [
        FingerGesture.Edge.left.wheelEffectKey: EdgeEffect.brightness.rawValue,
        FingerGesture.Edge.right.wheelEffectKey: EdgeEffect.volume.rawValue,
        Prefs.smoothScrollReverseVertical: true,
      ]
    ) {
      SmoothScrollTab(
        smoothScroll: SmoothScroll(defaults: suite, observes: false), authorized: true, others: [],
        natural: true, excluded: [])
    }
    try await Self.settingsShot(
      "trackpad-gestures", .trackpadGestures, suite: suite,
      values: [
        Prefs.trackpadGestureBindings:
          "3.tap=app:com.apple.Safari;keys:13.256\n3.doubleTap=action:screenshot\n"
          + "4.tap=action:clipboard\n4.doubleTap=system:missionControl\n4.hold=action:launcher",
        FingerGesture.Edge.left.effectKey: EdgeEffect.brightness.rawValue,
        FingerGesture.Edge.right.effectKey: EdgeEffect.volume.rawValue,
      ]
    ) { TrackpadGesturesTab(fixed: .init()) }
    let off = try Date("2026-11-02T15:41:00Z", strategy: .iso8601).timeIntervalSince1970
    try await Self.settingsShot(
      "bluetooth-snooze", .bluetoothSnooze, height: 520, suite: suite,
      values: [Prefs.bluetoothSnoozeOffAt: off, Prefs.bluetoothSnoozeOnAt: off + 8.4 * 3600]
    ) { BluetoothSnoozeTab(requestAccess: {}, authorized: true) }
    // 键位映射：键盘和规则直接摆上，**不 start**——start 会改真键盘的映射。connected / profiles / keyboardID 在 App 里
    // 是 private，出图用的 worktree 里要先放开（见文件头「键位映射」）
    let remapping = KeyRemapping(rulesKey: "kitty-site-rules", defaults: suite)
    let keyboard = RemapKeyboard(id: "site", name: zh("机械键盘", en: "Mechanical Keyboard"))
    func usage(_ value: UInt64) -> UInt64 { 0x7_0000_0000 | value }
    remapping.connected = [keyboard]
    remapping.profiles = [
      .init(
        keyboard: keyboard,
        rules: [
          RemapRule(source: usage(0x39), target: usage(0x29)),  // Caps Lock → Esc
          RemapRule(source: usage(0xE6), target: usage(0xE7)),  // Right Option → Right Command
          RemapRule(source: usage(0x46), target: 0xC_0000_00CD),  // Print Screen → 播放 / 暂停
          RemapRule(source: usage(0x4A), target: 0xC_0000_00EA),  // Home → 音量 −
        ])
    ]
    try await Self.settingsShot("key-remapping", .keyRemapping, suite: suite) {
      KeyRemappingTab(remapping: remapping, keyboardID: keyboard.id)
    }
    try await Self.settingsShot("plugins", .plugins, suite: suite) {
      PluginsPage(
        fixed: .init(added: [.snippets, .notes, .reminders, .windowLayout, .island], lacking: []))
    }
    let syncer = NoteSyncer(store: try NoteStore(db: Database(path: ":memory:")), defaults: suite)
    suite.set(
      SyncSection.iCloudDrive.appending(path: zh("Kitty Tools 同步", en: "Kitty Tools Sync")).path,
      forKey: Prefs.notesSyncFolder)
    suite.set("site", forKey: Prefs.notesSyncLibrary)
    suite.set([String](), forKey: Prefs.syncSkipped)
    let synced = NoteSyncer(store: syncer.store, defaults: suite)
    synced.status = .idle
    synced.lastSync = .now.addingTimeInterval(-120)
    synced.peers = [
      .init(id: "1", name: "MacBook Air", seen: .now.addingTimeInterval(-300)),
      .init(id: "2", name: "iMac", seen: .now.addingTimeInterval(-7200)),
    ]
    try await Self.settingsShot("sync", .general, height: 700, suite: suite) {
      Form { SyncSection(syncer: synced) }.formStyle(.grouped)
    }
  }

  /// 快捷键速查表（设置窗上的表单，放进一扇看不见标题栏的窗口里截，同欢迎页）
  @Test(.enabled(if: directory != nil)) func shortcuts() async throws {
    Prefs.registerDefaults()
    let (suite, suiteName) = try Self.scratchDefaults()
    defer { TestDefaults.remove(suiteName) }
    let window = NSWindow(
      contentRect: NSRect(x: 0, y: 0, width: ShortcutsSheet.width, height: 520),
      styleMask: [.titled, .fullSizeContentView], backing: .buffered, defer: false)
    window.isReleasedWhenClosed = false
    window.titlebarAppearsTransparent = true
    window.titleVisibility = .hidden
    window.contentView = NSHostingView(
      rootView: ShortcutsSheet(page: .screenshot).ignoresSafeArea().defaultAppStorage(suite))
    for dark in [false, true] {
      try await Self.windowShot("shortcuts", window, dark: dark, settle: 1.2)
    }
  }

  // MARK: 新画面用的

  static let sceneSize = CGSize(width: 1440, height: 900)

  /// 设置窗停在某一页（780 宽），浅深各一张。values 写进临时偏好域，截完去掉；scroll：表单往下滚到几成
  private static func settingsShot(
    _ name: String, _ page: SettingsPage, height: CGFloat = 640, suite: UserDefaults,
    values: [String: Any] = [:], scroll: CGFloat = 0, view: @escaping () -> some View
  ) async throws {
    for (key, value) in values { suite.set(value, forKey: key) }
    if let feature = page.feature { suite.set(true, forKey: feature.prefsKey) }
    defer { for key in values.keys { suite.removeObject(forKey: key) } }
    for dark in [false, true] {
      let navigation = SettingsNavigation(defaults: nil)
      navigation.page = page
      let settings = SettingsWindow(
        navigation: navigation,
        page: {
          $0 == page ? AnyView(view().settingsDefaults(suite)) : AnyView(EmptyView())
        }, onboarding: { AnyView(EmptyView()) }, frameName: nil)
      settings.window.setContentSize(NSSize(width: 780, height: height))
      try await windowShot(name, settings.window, dark: dark, settle: 1.2) { window in
        window.makeFirstResponder(nil)  // 第一个输入框别带着选中的底色
        guard scroll > 0, let view = window.contentView else { return }
        // 侧栏也是滚动视图：挑内容最高的那一个
        func scrolls(_ view: NSView) -> [NSScrollView] {
          [view as? NSScrollView].compactMap(\.self) + view.subviews.flatMap(scrolls)
        }
        let form = scrolls(view).max {
          ($0.documentView?.frame.height ?? 0) < ($1.documentView?.frame.height ?? 0)
        }
        guard let form, let document = form.documentView else { return }
        document.scroll(
          NSPoint(x: 0, y: (document.frame.height - form.contentSize.height) * scroll))
      }
    }
  }

  /// 截图框选的一幕：冻结的假桌面 + 选区（左上原点），prepare 摆到要拍的样子再截
  private static func selectionScene(
    _ name: String, image: CGImage, windows: [CGRect], selection: CGRect, styles: UserDefaults,
    dark: Bool, crop: CGRect = CGRect(origin: .zero, size: sceneSize),
    prepare: (SelectionView) async throws -> Void
  ) async throws {
    let size = sceneSize
    func flip(_ rect: CGRect) -> CGRect {
      CGRect(x: rect.minX, y: size.height - rect.maxY, width: rect.width, height: rect.height)
    }
    let view = SelectionView(
      image: image, windows: windows.map(flip) + [CGRect(origin: .zero, size: size)],
      session: SelectionSession(mode: .capture, lastRegion: .zero))
    view.styleDefaults = styles
    let window = NSWindow(
      contentRect: NSRect(origin: try corner(), size: size), styleMask: [.borderless],
      backing: .buffered, defer: false)
    window.isReleasedWhenClosed = false
    window.level = .floating
    window.ignoresMouseEvents = true
    window.appearance = NSAppearance(named: dark ? .darkAqua : .aqua)
    view.frame = NSRect(origin: .zero, size: size)
    window.contentView = view
    window.orderFrontRegardless()
    defer { window.orderOut(nil) }
    view.select(flip(selection))
    try await Task.sleep(for: .seconds(0.6))
    try await prepare(view)
    let shot = try await capture(window.frame, windows: [window])
    try write(
      try #require(shot.cropping(to: crop.applying(.init(scaleX: 2, y: 2)))),
      "\(name)-\(dark ? "dark" : "light")")
  }

  /// 壁纸 + 菜单栏（在 paint 里调）
  static func drawDesk(_ size: CGSize, dark: Bool) {
    NSImage(cgImage: wallpaper(dark: dark), size: sceneSize).draw(
      in: CGRect(origin: .zero, size: CGSize(width: size.width, height: size.width * 0.625)),
      from: .zero, operation: .sourceOver, fraction: 1, respectFlipped: true, hints: nil)
    menuBar(width: size.width, dark: dark)
  }

  /// 外文网页的几段：（原文，译文）。中文版是英文译成中文，英文版是法文译成英文
  static var foreignStory: [(String, String)] {
    InterfaceLanguage.isEnglish
      ? [
        ("Un week-end au bord du lac", "A Weekend by the Lake"),
        (
          "Le premier train part à sept heures et longe la rive pendant quarante minutes. Installez-vous à gauche pour voir le soleil se lever sur l’eau.",
          "The first train leaves at seven and follows the shore for forty minutes. Sit on the left to watch the sun rise over the water."
        ),
        (
          "Au village, le marché ouvre le samedi matin. On y trouve du pain encore chaud, des fromages de montagne et du miel des environs.",
          "In the village, the market opens on Saturday morning. You’ll find warm bread, mountain cheeses, and local honey."
        ),
        (
          "L’après-midi, louez un vélo près de la gare. Le tour du lac prend environ deux heures, avec une longue pause pour le café.",
          ""
        ),
      ]
      : [
        ("A Weekend by the Lake", "湖边的周末"),
        (
          "The first train leaves at seven and follows the shore for forty minutes. Sit on the left side of the car to watch the sun come up over the water.",
          "第一班火车早上七点出发，沿着湖岸开四十分钟。记得坐在车厢左边，能看着太阳一点一点从水面上升起来。"
        ),
        (
          "In the village, the market opens early on Saturday morning. You will find warm bread, mountain cheese, and honey from the farms nearby.",
          "镇上的集市周六一早就开张，买得到刚出炉的面包、山里的奶酪，还有附近农场自己产的蜂蜜。"
        ),
        (
          "In the afternoon, rent a bike next to the station. The ride around the lake takes about two hours, with a long stop for coffee.",
          ""
        ),
      ]
  }

  /// 一扇外文网页的窗口摆在桌面上：标题、两段、一张风景、再一段
  static func foreignDesktop(_ size: CGSize, page frame: CGRect, dark: Bool) -> CGImage {
    paint(size) { context in
      drawDesk(size, dark: dark)
      let page = browserChrome(
        frame, url: "lakeside.example.com/weekend", dark: dark, context: context)
      let ink = dark ? hex(0xF2F2F5) : hex(0x1D1D1F)
      let style = NSMutableParagraphStyle()
      style.lineSpacing = 9
      func text(_ text: String, y: CGFloat) {
        NSAttributedString(
          string: text,
          attributes: [
            .font: NSFont.systemFont(ofSize: 20), .foregroundColor: ink, .paragraphStyle: style,
          ]
        ).draw(in: CGRect(x: page.minX + 48, y: y, width: page.width - 96, height: 130))
      }
      let story = foreignStory
      label(
        story[0].0, at: CGPoint(x: page.minX + 48, y: page.minY + 48), size: 36, weight: .bold,
        color: ink)
      text(story[1].0, y: page.minY + 122)
      text(story[2].0, y: page.minY + 268)
      let picture = CGRect(x: page.minX + 48, y: page.minY + 450, width: page.width - 96, height: 170)
      NSGraphicsContext.saveGraphicsState()
      NSBezierPath(roundedRect: picture, xRadius: 12, yRadius: 12).addClip()
      landscape(picture, warm: false, context: context)
      NSGraphicsContext.restoreGraphicsState()
      text(story[3].0, y: picture.maxY + 24)
    }
  }

  /// 一扇看图窗口：一张墙上告示的照片（字在图里，选不中的那种）
  static func noticePicture(_ frame: CGRect, context: CGContext, dark: Bool) {
    let content = windowChrome(
      frame, title: zh("会议室告示.jpg", en: "Meeting Room Notice.jpg"), dark: dark, context: context)
    NSGraphicsContext.saveGraphicsState()
    NSBezierPath(roundedRect: frame, xRadius: 16, yRadius: 16).addClip()
    NSBezierPath(rect: content).addClip()
    fill(content, hex(0xD9CDBF))
    let paper = content.insetBy(dx: 60, dy: 38)
    context.saveGState()
    context.setShadow(
      offset: CGSize(width: 0, height: 6), blur: 18, color: NSColor(white: 0, alpha: 0.3).cgColor)
    fill(paper, hex(0xFFFDF8), radius: 4)
    context.restoreGState()
    label(
      zh("三楼会议室", en: "Meeting Room 3B"), at: CGPoint(x: paper.minX + 48, y: paper.minY + 52),
      size: 36, weight: .bold, color: hex(0x1D1D1F))
    let lines =
      InterfaceLanguage.isEnglish
      ? [
        "Open 9 AM to 7 PM, Monday to Friday", "Book online at least one hour ahead",
        "Wi-Fi network: Office-Guest", "Ask the front desk for the password",
        "Please wipe the whiteboard when you leave",
      ]
      : [
        "开放时间：周一到周五 9:00–19:00", "至少提前一小时在线预订", "无线网络：Office-Guest", "需要密码时找前台要一下",
        "离开前请擦掉白板上的字",
      ]
    for (index, line) in lines.enumerated() {
      label(
        line, at: CGPoint(x: paper.minX + 48, y: paper.minY + 128 + CGFloat(index) * 50), size: 23,
        color: hex(0x3A3A3C))
    }
    NSGraphicsContext.restoreGraphicsState()
  }

  /// 摄像头小窗里的人：画出来的半身像（400 × 400 pt）
  static func portrait() -> CGImage {
    paint(CGSize(width: 400, height: 400)) { context in
      fill(CGRect(x: 0, y: 0, width: 400, height: 400), hex(0xBFD7EA))
      fill(CGRect(x: 250, y: 40, width: 110, height: 150), hex(0xEAF3FA), radius: 6)
      fill(CGRect(x: 303, y: 40, width: 4, height: 150), hex(0xBFD7EA))
      let oval = { (rect: CGRect, color: Int) in fill(rect, hex(color), oval: true) }
      fill(CGRect(x: 60, y: 300, width: 280, height: 200), hex(0xFF7A9C), radius: 90)  // 衣服
      fill(CGRect(x: 172, y: 250, width: 56, height: 80), hex(0xF0BE9A), radius: 26)  // 脖子
      oval(CGRect(x: 112, y: 88, width: 176, height: 180), 0x3B2A2A)  // 头发
      fill(CGRect(x: 112, y: 170, width: 176, height: 110), hex(0x3B2A2A), radius: 40)
      oval(CGRect(x: 130, y: 122, width: 140, height: 162), 0xF8CFAE)  // 脸
      fill(CGRect(x: 126, y: 108, width: 148, height: 52), hex(0x3B2A2A), radius: 26)  // 刘海
      oval(CGRect(x: 164, y: 192, width: 13, height: 16), 0x2B2020)
      oval(CGRect(x: 223, y: 192, width: 13, height: 16), 0x2B2020)
      oval(CGRect(x: 142, y: 218, width: 26, height: 14), 0xF5A99A)
      oval(CGRect(x: 232, y: 218, width: 26, height: 14), 0xF5A99A)
      let smile = NSBezierPath()
      smile.move(to: CGPoint(x: 180, y: 236))
      smile.curve(
        to: CGPoint(x: 220, y: 236), controlPoint1: CGPoint(x: 188, y: 252),
        controlPoint2: CGPoint(x: 212, y: 252))
      smile.lineWidth = 5
      smile.lineCapStyle = .round
      hex(0xB4534B).setStroke()
      smile.stroke()
    }
  }

  /// 片段的一库：几条常用的，带备注和关键词
  private static func snippetStore() throws -> (ClipboardStore, URL) {
    let dir = FileManager.default.temporaryDirectory.appending(path: "kitty-site-\(UUID())")
    try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
    let store = try ClipboardStore(
      db: Database(path: ":memory:"), images: ImageStore(directory: dir))
    let rows: [(String, String, String?)] = [
      (
        zh("会议号 482 1190 337，进来先静音，资料在日程附件里。", en: "Join with ID 482 1190 337. Please mute when you enter; slides are attached to the invite."),
        zh("例会链接", en: "Meeting info"), ";meet"
      ),
      (
        zh("上海市示例路 100 号 3 号楼 5 层，到了打前台电话。", en: "100 Example Street, Floor 5. Call the front desk when you arrive."),
        zh("公司地址", en: "Office address"), ";addr"
      ),
      ("{date:yyyy-MM-dd} {time}", zh("今天的日期和时间", en: "Today’s date and time"), ";now"),
      (
        zh("谢谢反馈，我们已经记下来了，有进展会第一时间告诉你。", en: "Thanks for the feedback. We’ve logged it and will let you know as soon as there’s news."),
        zh("客服回复", en: "Support reply"), ";thx"
      ),
      (
        zh(
          "{input:称呼}，你好：\n附件是 {date-1w:M月d日} 到 {date:M月d日} 的周报，请查收。\n{cursor}",
          en:
            "Hi {input:Name},\nAttached is the weekly report for {date-1w:MMM d} to {date:MMM d}.\n{cursor}"
        ), zh("周报邮件", en: "Weekly report email"), ";weekly"
      ),
    ]
    for (text, note, keyword) in rows {
      store.saveSnippet(text)
      if let id = store.items.first(where: { $0.text == text })?.id {
        store.update([id]) {
          $0.note = note
          $0.keyword = keyword
        }
      }
    }
    return (store, dir)
  }

  // MARK: 屏上出图

  /// 屏上：主屏左下角垫一块壁纸窗口，真的 OverlayPanel 摆在它正中上方（不当 key），等入场动画走完，只截面板那一扇。
  /// prepare 在面板露出来之前调（接 resize 回调这类）
  private static func panelShot(
    _ name: String, size: NSSize, dark: Bool, content: some View,
    prepare: (OverlayPanel) -> Void = { _ in }
  ) async throws {
    let panel = OverlayPanel(
      size: size, autoHide: .clickOutside, isPinned: { true }, content: AnyView(content))
    panel.appearance = NSAppearance(named: dark ? .darkAqua : .aqua)
    prepare(panel)
    try await shoot(name, panel, dark: dark) {
      panel.present(makingKey: false, keepsPlace: true)
      // 输入框里的字别是全选的（不当 key 时是一块灰底）：插入点放到末尾（不当 key 不画插入点）
      panel.contentView?.layoutSubtreeIfNeeded()
      caretToEnd(panel.contentView)
      // 焦点给主输入框（不然 SwiftUI 把焦点环画在别的按钮上，快速记一条那块就是）
      if let text = firstTextView(in: panel.contentView), panel.firstResponder !== text {
        panel.makeFirstResponder(text)
      }
    }
    panel.hide()
  }

  private static func firstTextView(in view: NSView?) -> NSTextView? {
    guard let view else { return nil }
    if let text = view as? NSTextView, text.isEditable { return text }
    for subview in view.subviews {
      if let text = firstTextView(in: subview) { return text }
    }
    return nil
  }

  private static func caretToEnd(_ view: NSView?) {
    guard let view else { return }
    if let text = view as? NSTextView {
      text.setSelectedRange(NSRange(location: (text.string as NSString).length, length: 0))
    }
    view.subviews.forEach(caretToEnd)
  }

  /// 把窗口摆在壁纸窗口正中上方、show 它，等 settle 秒，截它一扇写成 <name>-light / -dark
  private static func shoot(
    _ name: String, _ window: NSWindow, dark: Bool, margin: CGFloat = 80, settle: Double = 0.9,
    show: () -> Void
  ) async throws {
    try #require(CGPreflightScreenCaptureAccess(), "要「屏幕录制」授权")
    let screen = try #require(NSScreen.screens.first)
    let area = NSRect(
      x: screen.frame.minX, y: screen.frame.minY, width: window.frame.width + margin * 2,
      height: window.frame.height + margin * 2)
    let backdrop = backdropWindow(area, dark: dark, level: window.level)
    defer { backdrop.orderOut(nil) }
    window.ignoresMouseEvents = true  // 鼠标正好在屏幕左下角时，它底下那一行会带上悬停的底色
    window.setFrameOrigin(NSPoint(x: area.minX + margin, y: area.minY + margin))
    show()
    try await Task.sleep(for: .seconds(settle))
    // 带标题栏的窗口要当上 key 才是「活着」的样子：上一张截完把前台还回去的那一下可能比这次激活晚到，没当上就再要一次
    if window.styleMask.contains(.titled) {
      for _ in 0..<20 where !window.isKeyWindow {
        NSApp.activate(ignoringOtherApps: true)
        window.makeKeyAndOrderFront(nil)
        try await Task.sleep(for: .milliseconds(150))
      }
      try #require(window.isKeyWindow, "\(name)：窗口没当上 key")
      try await Task.sleep(for: .milliseconds(300))
    }
    // 激活本 App 时系统会把它的窗口重新排一遍，壁纸可能跑到上面去：截之前再压回它下面
    backdrop.order(.below, relativeTo: window.windowNumber)
    try await Task.sleep(for: .milliseconds(150))
    try #require(window.isVisible, "\(name)：窗口被收起了（跑的时候别点屏幕左下角），重跑")
    // 高度跟着内容变过（翻译浮窗）：壁纸还垫在正下方就行，位置不用再挪
    try write(try await composite(window, over: [backdrop]), "\(name)-\(dark ? "dark" : "light")")
  }

  /// 只截一扇窗口时玻璃没合进背后的壁纸（是一块平的灰底，2026-11-03 macOS 27 实测），所以颜色取「这块屏只合成壁纸和它」
  /// 的那张，形状（圆角外透明、抗锯齿的边）取单截它那一张的不透明度
  private static func composite(_ window: NSWindow, over below: [NSWindow]) async throws -> CGImage
  {
    let shape = try await capture(window)
    let color = try await capture(window.frame, windows: below + [window])
    return try masked(color, by: shape)
  }

  /// color 乘上 shape 的不透明度（两张一样大）
  private static func masked(_ color: CGImage, by shape: CGImage) throws -> CGImage {
    let (width, height) = (shape.width, shape.height)
    func pixels(_ image: CGImage) throws -> CGContext {
      let context = try #require(
        CGContext(
          data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: width * 4,
          space: CGColorSpace(name: CGColorSpace.sRGB)!,
          bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
      context.draw(image, in: CGRect(x: 0, y: 0, width: width, height: height))
      return context
    }
    let (out, mask) = (try pixels(color), try pixels(shape))
    let target = try #require(out.data).assumingMemoryBound(to: UInt8.self)
    let alpha = try #require(mask.data).assumingMemoryBound(to: UInt8.self)
    for index in 0..<(width * height) {
      let a = UInt16(alpha[index * 4 + 3])
      for channel in 0..<4 {
        let value = UInt16(target[index * 4 + channel])
        target[index * 4 + channel] = UInt8((value * a + 127) / 255)
      }
    }
    return try #require(out.makeImage())
  }

  /// 带标题栏的真窗口（设置、全部便签、截图历史）：设好外观，摆到壁纸上截，截完收走
  /// 不当 key 的窗口标题栏是灰的、开关不上色、侧栏的玻璃是平的，所以这几张截的时候**临时激活本 App**（几秒），
  /// 截完把前台还给原来那个 App。prepare：窗口露出来、排好版之后再摆（滚到哪）
  private static func windowShot(
    _ name: String, _ window: NSWindow, dark: Bool, settle: Double,
    prepare: (NSWindow) -> Void = { _ in }
  ) async throws {
    window.appearance = NSAppearance(named: dark ? .darkAqua : .aqua)
    let previous = NSWorkspace.shared.frontmostApplication
    defer {
      window.orderOut(nil)
      if previous?.bundleIdentifier != Bundle.main.bundleIdentifier { previous?.activate() }
    }
    try await shoot(name, window, dark: dark, settle: settle) {
      NSApp.activate()
      if !NSApp.isActive { NSApp.activate(ignoringOtherApps: true) }
      window.makeKeyAndOrderFront(nil)
      window.contentView?.layoutSubtreeIfNeeded()
      prepare(window)
    }
  }

  /// 屏外：放进屏外一扇透明的无边框窗口里画一遍，写成 <name>.png（透明处留透明）
  private static func offscreen(
    _ view: some View, size: CGSize, dark: Bool, name: String, settle: Double = 0.5,
    trims: Bool = false, crop: CGRect? = nil
  ) throws {
    let window = NSWindow(
      contentRect: NSRect(origin: NSPoint(x: -20000, y: -20000), size: size),
      styleMask: [.borderless], backing: .buffered, defer: false)
    window.isReleasedWhenClosed = false
    window.isOpaque = false
    window.backgroundColor = .clear
    window.appearance = NSAppearance(named: dark ? .darkAqua : .aqua)
    let host = NSHostingView(rootView: view.frame(width: size.width, height: size.height))
    host.frame = NSRect(origin: .zero, size: size)
    window.contentView = host
    window.orderFront(nil)
    defer { window.orderOut(nil) }
    let deadline = Date.now.addingTimeInterval(settle)
    while Date.now < deadline { RunLoop.main.run(until: .now.addingTimeInterval(0.05)) }
    let bitmap = try #require(host.bitmapImageRepForCachingDisplay(in: host.bounds))
    host.cacheDisplay(in: host.bounds, to: bitmap)
    var image = try #require(bitmap.cgImage)
    if let crop {
      image = try #require(image.cropping(to: crop.applying(.init(scaleX: 2, y: 2))))
    }
    try write(trims ? trimmed(image) : image, name)
  }

  /// 裁掉四周全透明的边（刘海岛的窗口比岛大一圈，留着阴影）
  private static func trimmed(_ image: CGImage) -> CGImage {
    let (width, height) = (image.width, image.height)
    guard
      let context = CGContext(
        data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: width * 4,
        space: CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue),
      let data = context.data?.assumingMemoryBound(to: UInt8.self)
    else { return image }
    context.draw(image, in: CGRect(x: 0, y: 0, width: width, height: height))
    var (minX, minY, maxX, maxY) = (width, height, -1, -1)
    for y in 0..<height {
      for x in 0..<width where data[(y * width + x) * 4 + 3] > 2 {
        (minX, minY, maxX, maxY) = (min(minX, x), min(minY, y), max(maxX, x), max(maxY, y))
      }
    }
    guard maxX >= minX else { return image }
    // 位图第 0 行在上：和 CGImage.cropping 的坐标同向
    return image.cropping(
      to: CGRect(x: minX, y: minY, width: maxX - minX + 1, height: maxY - minY + 1)) ?? image
  }

  /// 一扇只显示一张图的无边框窗口（不接鼠标、不激活）
  private static func imageWindow(_ image: CGImage, frame: NSRect, level: NSWindow.Level)
    -> NSWindow
  {
    let window = NSWindow(
      contentRect: frame, styleMask: [.borderless], backing: .buffered, defer: false)
    window.isReleasedWhenClosed = false
    window.level = level
    window.ignoresMouseEvents = true
    window.hasShadow = false
    let view = NSView(frame: NSRect(origin: .zero, size: frame.size))
    view.wantsLayer = true
    view.layer?.contents = image
    view.layer?.contentsGravity = .resizeAspectFill
    window.contentView = view
    window.orderFrontRegardless()
    return window
  }

  /// 便签墙里选中、那叠里预览的那一张（建的时候和选的时候用同一个标题）
  static var meetingTitle: String { zh("周会要点", en: "Weekly Sync") }

  /// 便签墙 / 那叠用的一库便签：8 种纸色各一张，任务五种状态、带颜色的字、Markdown、代码块、一张图
  static func wallStore(images directory: URL) throws -> NoteStore {
    let imageStore = NoteImageStore(directory: directory)
    let id = UUID()
    let url = directory.appending(path: "\(id.uuidString).png")
    try #require(
      NSBitmapImageRep(cgImage: scaled(photo(), maxPixel: 1200)).representation(
        using: .png, properties: [:])
    ).write(to: url)
    let image = NoteImages.Image(id: id, ext: "png", width: nil)
    imageStore.remember(
      NoteImageStore.Stored(image: image, size: try #require(NoteImageStore.readSize(at: url))))
    let store = try NoteStore(db: Database(path: ":memory:"))
    store.images = imageStore
    // (标题, 正文, 多久以前, 纸色)：新的在前。英文版只换字，任务标记、[字]{颜色}、Markdown、代码块、图片令牌原样
    typealias Entry = (String, String, TimeInterval, Int)
    let english: [Entry] = [
      (
        "Groceries",
        "☑ Milk (2)\n◧ Eggs, whole-wheat bread\n▣ Cat food (almost out)\n☐ Laundry detergent\n☒ Snacks",
        300, 0
      ),
      (
        "Today",
        "[Weekly report due by 10 AM]{red}\n[2 PM design review]{blue}\n[7:30 PM gym]{green}\nReply to the client’s email by 6 PM",
        1800, 4
      ),
      (
        meetingTitle,
        "1. Homepage redesign goes to QA next Wednesday\n2. Renewal reminders 7 days ahead\n3. Add **Day-1 retention** to the dashboard\n> Next sync Nov 14, 2 PM",
        3600 * 3, 2
      ),
      (
        "Inspiration",
        "Sunset by the river this weekend. Could be the next cover\n\(NoteImages.token(image))",
        3600 * 5, 3
      ),
      (
        "Commands",
        "```\ngit switch -c feature/home\ngit push -u origin HEAD\n```\nPull before you commit",
        3600 * 26, 7
      ),
      (
        "Reading Notes",
        "Walden: “I went to the woods because I wished to live deliberately.”", 86_400 * 2, 1
      ),
      ("Packing List", "☐ Passport\n☐ Power bank\n☑ Hotel booked\n☐ Get some yen", 86_400 * 3, 5),
      (
        "Ideas", "Q1 goals: **onboarding video**, referral rewards, polishing *dark mode*",
        86_400 * 4, 6
      ),
    ]
    let chinese: [Entry] = [
      ("周末采购", "☑ 牛奶两盒\n◧ 鸡蛋、全麦面包\n▣ 猫粮（快吃完了）\n☐ 洗衣液\n☒ 零食", 300, 0),
      ("今天", "[10:00 前交周报]{red}\n[14:00 设计评审]{blue}\n[19:30 健身房]{green}\n下班前回一下客户的邮件", 1800, 4),
      (
        meetingTitle, "1. 首页改版下周三提测\n2. 会员续费提醒提前 7 天\n3. 数据看板加上**次日留存**\n> 下次例会 11/14 14:00",
        3600 * 3, 2
      ),
      ("灵感", "周末在江边拍的晚霞，适合做下期封面\n\(NoteImages.token(image))", 3600 * 5, 3),
      (
        "常用命令", "```\ngit switch -c feature/home\ngit push -u origin HEAD\n```\n提交前先 pull 一下",
        3600 * 26, 7
      ),
      ("读书笔记", "《小王子》：真正重要的东西，用眼睛是看不见的。", 86_400 * 2, 1),
      ("旅行清单", "☐ 护照和签证\n☐ 充电宝\n☑ 订好酒店\n☐ 换一点日元", 86_400 * 3, 5),
      ("Ideas", "Q1 想做的：**新手引导视频**、邀请返利、*深色模式*的细节打磨", 86_400 * 4, 6),
    ]
    let entries = InterfaceLanguage.isEnglish ? english : chinese
    for (title, body, ago, color) in entries.reversed() {
      let note = store.create(body: body, title: title, now: .now.addingTimeInterval(-ago))
      store.setColor(color, of: note.id, now: .now.addingTimeInterval(-ago))
    }
    return store
  }

  /// 缩小到长边 maxPixel
  static func scaled(_ image: CGImage, maxPixel: Int) -> CGImage {
    let ratio = min(CGFloat(maxPixel) / CGFloat(max(image.width, image.height)), 1)
    let size = CGSize(
      width: (CGFloat(image.width) * ratio).rounded(),
      height: (CGFloat(image.height) * ratio).rounded())
    return paint(size, scale: 1) { _ in
      NSImage(cgImage: image, size: size).draw(
        in: CGRect(origin: .zero, size: size), from: .zero, operation: .copy, fraction: 1,
        respectFlipped: true, hints: [.interpolation: NSImageInterpolation.high.rawValue])
    }
  }

  /// 报表那扇窗口单独一张（窗口外透明）；页面上那个假邮箱打上马赛克（官网上不露邮箱）
  static func reportShot(dark: Bool = false) -> CGImage {
    paint(reportFrame.size) { context in
      context.translateBy(x: -reportFrame.minX, y: -reportFrame.minY)
      reportWindow(reportFrame, dark: dark, context: context)
      let cell: CGFloat = 4
      let rect = emailFrame.insetBy(dx: -2, dy: -1)
      for row in 0..<Int(rect.height / cell) {
        for column in 0..<Int(rect.width / cell) {
          let shade = 0.55 + 0.4 * abs(sin(Double(row * 31 + column * 17)))
          fill(
            CGRect(
              x: rect.minX + CGFloat(column) * cell, y: rect.minY + CGFloat(row) * cell,
              width: cell, height: cell), NSColor(white: dark ? 1 - shade : shade, alpha: 1))
        }
      }
    }
  }

  /// 一扇浏览器窗口的画面（程序坞预览的缩略图）
  static func browserShot(
    _ size: CGSize, url: String, _ content: (CGRect, CGContext) -> Void
  ) -> CGImage {
    paint(size) { context in
      let frame = CGRect(origin: .zero, size: size)
      content(browserChrome(frame, url: url, dark: false, context: context), context)
    }
  }

  /// 长文章网页的标题
  static var articleTitle: String {
    zh("周末去哪儿｜上海周边的 5 个小众古镇", en: "5 Small Towns Near San Francisco | Weekend Escapes")
  }

  /// 长文章网页那扇窗口（停在页顶）
  static func articleShot(_ size: CGSize) -> CGImage {
    browserShot(size, url: "travel.example.com/weekend/old-towns") { page, _ in
      draw(
        articlePage(width: page.width, dark: false), topOf: page,
        in: CGRect(origin: .zero, size: size))
    }
  }

  /// 会议室预订那扇窗口
  static func bookingShot() -> CGImage {
    browserShot(CGSize(width: 1200, height: 800), url: "rooms.example.com/booking") { page, _ in
      bookingPage(page)
    }
  }

  /// 看图的一扇窗口：标题栏 + 铺满的一张图
  static func pictureShot(_ image: CGImage, title: String, size: CGSize) -> CGImage {
    paint(size) { context in
      let frame = CGRect(origin: .zero, size: size)
      draw(
        image, filling: windowChrome(frame, title: title, dark: false, context: context), in: frame)
    }
  }

  /// 终端里的几行（深色）
  static func terminalPage(_ content: CGRect) {
    let lines: [(String, Int)] = [
      ("$ git switch -c feature/home", 0xF5F5F7),
      ("Switched to a new branch 'feature/home'", 0xA1A1A6), ("$ swift build", 0xF5F5F7),
      ("Building for debugging...", 0xA1A1A6), ("Build complete! (4.21s)", 0x30D158),
      ("$ swift test", 0xF5F5F7), ("Test run with 42 tests passed", 0x30D158), ("$", 0xF5F5F7),
    ]
    for (index, line) in lines.enumerated() {
      NSAttributedString(
        string: line.0,
        attributes: [
          .font: NSFont.monospacedSystemFont(ofSize: 20, weight: .regular),
          .foregroundColor: hex(line.1),
        ]
      ).draw(at: CGPoint(x: content.minX + 24, y: content.minY + 20 + CGFloat(index) * 34))
    }
  }

  /// 把图画进 rect，按 window 的圆角裁：topOf = 按 1:1（@2x 图）贴着上边，filling = 铺满居中，fitting = 完整放下居中
  static func draw(_ image: CGImage, topOf rect: CGRect, in window: CGRect) {
    let size = CGSize(
      width: rect.width, height: rect.width * CGFloat(image.height) / CGFloat(image.width))
    draw(image, at: CGRect(origin: rect.origin, size: size), clip: rect, window: window)
  }
  static func draw(_ image: CGImage, filling rect: CGRect, in window: CGRect) {
    draw(image, scale: max, rect: rect, window: window)
  }
  static func draw(_ image: CGImage, fitting rect: CGRect, in window: CGRect) {
    draw(image, scale: min, rect: rect, window: window)
  }
  private static func draw(
    _ image: CGImage, scale pick: (CGFloat, CGFloat) -> CGFloat, rect: CGRect, window: CGRect
  ) {
    let (width, height) = (CGFloat(image.width), CGFloat(image.height))
    let scale = pick(rect.width / width, rect.height / height)
    let size = CGSize(width: width * scale, height: height * scale)
    draw(
      image,
      at: CGRect(
        x: rect.midX - size.width / 2, y: rect.midY - size.height / 2, width: size.width,
        height: size.height), clip: rect, window: window)
  }
  private static func draw(_ image: CGImage, at target: CGRect, clip: CGRect, window: CGRect) {
    NSGraphicsContext.saveGraphicsState()
    NSBezierPath(roundedRect: window, xRadius: 16, yRadius: 16).addClip()
    NSBezierPath(rect: clip).addClip()
    NSImage(cgImage: image, size: target.size).draw(
      in: target, from: .zero, operation: .sourceOver, fraction: 1, respectFlipped: true, hints: nil
    )
    NSGraphicsContext.restoreGraphicsState()
  }

  /// 照片感的一张：晚霞、远山、水面（800 × 500 pt @2x）
  static func photo() -> CGImage {
    let size = CGSize(width: 800, height: 500)
    return paint(size) { context in
      landscape(CGRect(origin: .zero, size: size), warm: true, context: context)
    }
  }

  /// 风景：天空渐变、太阳、两层山、水面倒影
  static func landscape(_ rect: CGRect, warm: Bool, context: CGContext) {
    let space = CGColorSpace(name: CGColorSpace.sRGB)!
    let sky =
      warm
      ? [hex(0x3B2A63), hex(0xC0507A), hex(0xFF9A62), hex(0xFFD29A)]
      : [hex(0x4A90D9), hex(0x8CC4F0), hex(0xDDEFFA), hex(0xF4F8FA)]
    context.saveGState()
    context.clip(to: rect)
    let horizon = rect.minY + rect.height * 0.62
    if let gradient = CGGradient(
      colorsSpace: space, colors: sky.map(\.cgColor) as CFArray, locations: [0, 0.45, 0.8, 1])
    {
      context.drawLinearGradient(
        gradient, start: CGPoint(x: 0, y: rect.minY), end: CGPoint(x: 0, y: horizon), options: [])
    }
    (warm ? hex(0xFFE7B8) : NSColor.white).withAlphaComponent(0.95).setFill()
    let sun = rect.width * 0.08
    NSBezierPath(
      ovalIn: CGRect(
        x: rect.minX + rect.width * 0.62, y: horizon - sun * 1.6, width: sun * 1.5,
        height: sun * 1.5)
    ).fill()
    for (layer, color) in [
      (0.0, warm ? hex(0x6B3F6E) : hex(0x6E9BB8)), (1.0, warm ? hex(0x3A2447) : hex(0x3F6E80)),
    ] {
      let path = CGMutablePath()
      path.move(to: CGPoint(x: rect.minX, y: horizon))
      let steps = 8
      for step in 0...steps {
        let x = rect.minX + rect.width * CGFloat(step) / CGFloat(steps)
        let wave = sin(CGFloat(step) * (1.3 + layer) + layer * 2) * 0.5 + 0.5
        path.addLine(
          to: CGPoint(x: x, y: horizon - rect.height * (0.08 + 0.12 * wave) * (1.3 - layer * 0.5)))
      }
      path.addLine(to: CGPoint(x: rect.maxX, y: horizon))
      path.closeSubpath()
      context.addPath(path)
      context.setFillColor(color.cgColor)
      context.fillPath()
    }
    let water = [warm ? hex(0x5A3A66) : hex(0x5B8FB0), warm ? hex(0x23182E) : hex(0x2D5068)]
    if let gradient = CGGradient(
      colorsSpace: space, colors: water.map(\.cgColor) as CFArray, locations: [0, 1])
    {
      context.drawLinearGradient(
        gradient, start: CGPoint(x: 0, y: horizon), end: CGPoint(x: 0, y: rect.maxY), options: [])
    }
    (warm ? hex(0xFFC98A, 0.55) : NSColor(white: 1, alpha: 0.4)).setFill()
    for row in 0..<6 {
      let width = rect.width * (0.16 - CGFloat(row) * 0.02)
      NSBezierPath(
        roundedRect: CGRect(
          x: rect.minX + rect.width * 0.655 - width / 2 + sun * 0.3,
          y: horizon + 10 + CGFloat(row) * rect.height * 0.05, width: width, height: 3),
        xRadius: 1.5, yRadius: 1.5
      ).fill()
    }
    context.restoreGState()
  }

  /// 一页长文章（长截图、程序坞预览用）：周末出游的五个古镇，每段一个标题、一张风景、一段字
  static func articlePage(width: CGFloat, dark: Bool) -> CGImage {
    let towns: [(String, String)] =
      InterfaceLanguage.isEnglish
      ? [
        (
          "1. Sonoma: Wine Country Without the Rush",
          "About an hour’s drive north of the city. The historic plaza is ringed with tasting rooms, bakeries, and shady benches. Mornings are quiet and great for photos. Lunch at a café on the square runs about $20."
        ),
        (
          "2. Half Moon Bay: Coastal and Unhurried",
          "Fewer gift shops, more everyday life: a hardware store, a barber, a corner bakery. The light is best after 3 p.m., when the shadows on Main Street get long. Bring cash; a few old shops don’t take cards."
        ),
        (
          "3. Petaluma: Come Hungry",
          "It gets busier on weekends, so try a weekday. The creamery and the bakeries are worth a stop, and the riverfront inns look lovely with their lights on at night."
        ),
        (
          "4. Benicia: Small Museums",
          "A dozen tiny museums share a single ticket. Glass, clocks, and local history each get a room of their own. Great with kids."
        ),
        (
          "5. Los Gatos: A Long Main Street",
          "A mile of shops and cafés, perfect for an evening stroll. The theater nearby has free shows on weekends; reserve a seat online ahead of time."
        ),
      ]
      : [
        (
          "1. 金泽古镇：桥比人多",
          "从市区开车一个多小时就到。镇上保留了二十多座宋元明清的古桥，清晨的河面很安静，适合慢慢走、慢慢拍。中午在桥边的小馆子点一份酱鸭和阿婆菜，人均五十左右。"
        ),
        ("2. 新场古镇：本地人的日常", "没有太多商业化的店铺，沿街是茶馆、裁缝铺和理发店。下午三点以后光线最好，石板路上的影子很长。记得带现金，有几家老店只收零钱。"),
        ("3. 枫泾古镇：吃一碗丁蹄", "周末游客稍多，建议工作日去。镇上的丁蹄和状元糕都值得一试，河边的民宿可以看到夜里的灯笼倒影。"),
        ("4. 锦溪古镇：小众博物馆", "镇上有十几座小型博物馆，门票一张通用。古砖瓦、紫砂、钟表各有一间，适合带孩子去。"),
        ("5. 千灯古镇：石板长街", "一条两公里长的石板街，傍晚沿着河散步正好。附近的昆曲馆每周末有免费演出，提前在公众号上预约。"),
      ]
    let ink = dark ? hex(0xF2F2F5) : hex(0x1D1D1F)
    let secondary = dark ? hex(0xA1A1A6) : hex(0x6E6E73)
    let block: CGFloat = 470
    let size = CGSize(width: width, height: 230 + block * CGFloat(towns.count) + 60)
    return paint(size) { context in
      fill(CGRect(origin: .zero, size: size), dark ? hex(0x1C1C1E) : .white)
      fill(CGRect(x: 0, y: 0, width: width, height: 56), dark ? hex(0x232326) : hex(0xFAF7F2))
      label(
        zh("周末去哪儿", en: "Weekend Escapes"), at: CGPoint(x: 40, y: 16), size: 18, weight: .bold,
        color: hex(0xE8613C))
      var x = width - 40
      let menu =
        InterfaceLanguage.isEnglish
        ? ["Guides", "Destinations", "Collections", "Saved"] : ["攻略", "目的地", "专题", "我的"]
      for item in menu.reversed() {
        let font = NSFont.systemFont(ofSize: 14)
        x -= NSAttributedString(string: item, attributes: [.font: font]).size().width
        label(item, at: CGPoint(x: x, y: 19), size: 14, color: secondary)
        x -= 28
      }
      label(
        zh("上海周边的 5 个小众古镇，人少景美", en: "5 Small Towns Near San Francisco"),
        at: CGPoint(x: 40, y: 92), size: 30, weight: .bold, color: ink)
      label(
        zh(
          "旅行编辑部 · 2026 年 10 月 28 日 · 阅读约 8 分钟", en: "Travel Desk · October 28, 2026 · 8 min read"),
        at: CGPoint(x: 40, y: 140), size: 13,
        color: secondary)
      label(
        zh(
          "秋天是逛古镇最好的季节。这几个地方离市区都不远，一天来回，周末说走就走。",
          en: "Fall is the best season for a small-town day trip, and all five are an easy drive."),
        at: CGPoint(x: 40, y: 176), size: 15, color: ink)
      let paragraph = NSMutableParagraphStyle()
      paragraph.lineSpacing = 7
      for (index, town) in towns.enumerated() {
        let top = 230 + CGFloat(index) * block
        label(town.0, at: CGPoint(x: 40, y: top), size: 21, weight: .semibold, color: ink)
        let picture = CGRect(x: 40, y: top + 44, width: width - 80, height: 270)
        NSGraphicsContext.saveGraphicsState()
        NSBezierPath(roundedRect: picture, xRadius: 12, yRadius: 12).addClip()
        landscape(picture, warm: index % 2 == 0, context: context)
        NSGraphicsContext.restoreGraphicsState()
        NSAttributedString(
          string: town.1,
          attributes: [
            .font: NSFont.systemFont(ofSize: 15), .foregroundColor: ink, .paragraphStyle: paragraph,
          ]
        ).draw(in: CGRect(x: 40, y: picture.maxY + 18, width: width - 80, height: 110))
      }
    }
  }

  /// 会议室预订页（程序坞预览的第三扇）：一周的格子，几块已订的
  static func bookingPage(_ content: CGRect) {
    let ink = hex(0x1D1D1F)
    let secondary = hex(0x6E6E73)
    label(
      zh("会议室预订", en: "Book a Room"), at: CGPoint(x: content.minX + 40, y: content.minY + 30),
      size: 26, weight: .bold,
      color: ink)
    label(
      zh("3 楼大会议室 · 可坐 12 人 · 有投影", en: "Room 3A · Seats 12 · Projector"),
      at: CGPoint(x: content.minX + 40, y: content.minY + 72), size: 13,
      color: secondary)
    let grid = CGRect(
      x: content.minX + 40, y: content.minY + 110, width: content.width - 80,
      height: content.height - 150)
    let days =
      InterfaceLanguage.isEnglish
      ? ["Mon", "Tue", "Wed", "Thu", "Fri"] : ["周一", "周二", "周三", "周四", "周五"]
    let column = (grid.width - 60) / CGFloat(days.count)
    let row = grid.height / 9
    for (index, day) in days.enumerated() {
      label(
        day, at: CGPoint(x: grid.minX + 60 + CGFloat(index) * column + 8, y: grid.minY - 2),
        size: 13, weight: .medium, color: secondary)
    }
    for hour in 0..<8 {
      let y = grid.minY + row * CGFloat(hour + 1)
      fill(CGRect(x: grid.minX + 60, y: y, width: grid.width - 60, height: 1), hex(0xE5E5EA))
      let time =
        InterfaceLanguage.isEnglish
        ? "\((hour + 8) % 12 + 1) \(hour + 9 < 12 ? "AM" : "PM")" : "\(hour + 9):00"
      label(time, at: CGPoint(x: grid.minX, y: y - 8), size: 12, color: secondary)
    }
    let booked: [(Int, Int, Int, String, Int)] = [
      (0, 1, 2, zh("周会", en: "Team Sync"), 0x5B7CFA),
      (1, 4, 1, zh("面试", en: "Interview"), 0xFF4D7E),
      (2, 0, 2, zh("设计评审", en: "Design Review"), 0xFFB38A),
      (3, 5, 2, zh("季度复盘", en: "Q3 Retro"), 0xB9A2FF),
      (4, 2, 1, zh("客户电话", en: "Client Call"), 0x34C759),
    ]
    for (day, start, length, title, color) in booked {
      let rect = CGRect(
        x: grid.minX + 60 + CGFloat(day) * column + 4, y: grid.minY + row * CGFloat(start + 1) + 3,
        width: column - 8, height: row * CGFloat(length) - 6)
      fill(rect, hex(color, 0.22), radius: 8)
      fill(CGRect(x: rect.minX, y: rect.minY, width: 4, height: rect.height), hex(color), radius: 2)
      label(
        title, at: CGPoint(x: rect.minX + 12, y: rect.minY + 8), size: 13, weight: .medium,
        color: ink)
    }
  }

  /// 壁纸窗口：无边框、不接鼠标、不激活，内容是壁纸正中那一块（1 pt 对 1 pt）
  private static func backdropWindow(_ frame: NSRect, dark: Bool, level: NSWindow.Level) -> NSWindow
  {
    let wallpaper = wallpaper(dark: dark)
    let crop = CGRect(
      x: max((CGFloat(wallpaper.width) - frame.width * 2) / 2, 0),
      y: max((CGFloat(wallpaper.height) - frame.height * 2) / 2, 0),
      width: min(frame.width * 2, CGFloat(wallpaper.width)),
      height: min(frame.height * 2, CGFloat(wallpaper.height)))
    return imageWindow(wallpaper.cropping(to: crop) ?? wallpaper, frame: frame, level: level)
  }

  /// ScreenCaptureKit 只截这一扇窗口（不带系统阴影，圆角外透明），@2x
  private static func capture(_ window: NSWindow) async throws -> CGImage {
    let content = try await SCShareableContent.excludingDesktopWindows(
      false, onScreenWindowsOnly: true)
    let target = try #require(
      content.windows.first { $0.windowID == CGWindowID(window.windowNumber) })
    let filter = SCContentFilter(desktopIndependentWindow: target)
    let configuration = SCStreamConfiguration()
    configuration.width = Int(window.frame.width * 2)
    configuration.height = Int(window.frame.height * 2)
    configuration.ignoreShadowsSingleWindow = true
    configuration.showsCursor = false
    configuration.shouldBeOpaque = false
    return try await SCScreenshotManager.captureImage(
      contentFilter: filter, configuration: configuration)
  }

  /// 截一块屏（全局坐标，原点左下），只合成这几扇窗口
  private static func capture(_ rect: NSRect, windows: [NSWindow]) async throws -> CGImage {
    let screen = try #require(NSScreen.screens.first)
    let content = try await SCShareableContent.excludingDesktopWindows(
      false, onScreenWindowsOnly: true)
    let display = try #require(
      content.displays.first { $0.displayID == CGMainDisplayID() } ?? content.displays.first)
    let ids = Set(windows.map { CGWindowID($0.windowNumber) })
    let filter = SCContentFilter(
      display: display, including: content.windows.filter { ids.contains($0.windowID) })
    let configuration = SCStreamConfiguration()
    configuration.sourceRect = CGRect(
      x: rect.minX - screen.frame.minX, y: screen.frame.maxY - rect.maxY, width: rect.width,
      height: rect.height)
    configuration.width = Int(rect.width * 2)
    configuration.height = Int(rect.height * 2)
    configuration.showsCursor = false
    configuration.shouldBeOpaque = false
    configuration.backgroundColor = .clear
    return try await SCScreenshotManager.captureImage(
      contentFilter: filter, configuration: configuration)
  }

  // MARK: 小工具

  private static func write(_ image: CGImage, _ name: String) throws {
    let out = try #require(directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    let png = try #require(
      NSBitmapImageRep(cgImage: image).representation(using: .png, properties: [:]))
    try png.write(to: URL(filePath: out).appending(path: "\(name).png"))
  }

  /// 临时偏好域（用完 removePersistentDomain）：视图里 @AppStorage 读到的都是默认值，写也写不到用户的偏好
  private static func scratchDefaults() throws -> (UserDefaults, String) {
    let name = "kitty-website-\(UUID().uuidString)"
    return (try #require(UserDefaults(suiteName: name)), name)
  }

  /// 「语言」那一行读的是本 App 偏好域里存的那一项（这台 Mac 上选的）：换成这一套图的语言。只换这个进程读到的值，不写偏好；
  /// 返回还原它的那一下
  private static func fakeStoredLanguage() throws -> () -> Void {
    typealias Read = @convention(c) (UserDefaults, Selector, NSString) -> NSDictionary?
    let selector = #selector(UserDefaults.persistentDomain(forName:))
    let method = try #require(class_getInstanceMethod(UserDefaults.self, selector))
    let original = method_getImplementation(method)
    let read = unsafeBitCast(original, to: Read.self)
    let own = Bundle.main.bundleIdentifier
    let languages = appLanguages
    let fake: @convention(block) (UserDefaults, NSString) -> NSDictionary? = { defaults, name in
      let domain = read(defaults, selector, name)
      guard name as String == own else { return domain }
      let copy = NSMutableDictionary(dictionary: domain ?? [:])
      copy[Prefs.appleLanguages] = languages
      return copy
    }
    method_setImplementation(method, imp_implementationWithBlock(fake))
    return { method_setImplementation(method, original) }
  }

  /// App 名按哪种语言显示：跟着这一套图，不跟这台 Mac 的系统语言（0.11 起 App 名默认照系统语言）
  static var appLanguages: [String] { InterfaceLanguage.isEnglish ? ["en"] : ["zh-Hans"] }

  /// 启动器：只有苹果自带的 App（固定一份，不扫本机）、不读浏览器、键帽是默认键
  private static func launcherModel() throws -> LauncherModel {
    let paths = [
      "Calculator", "Utilities/Activity Monitor", "Notes", "Calendar", "Reminders", "Preview",
      "Photos", "Mail", "Maps", "System Settings", "Utilities/Terminal", "Music", "VoiceMemos",
      "Utilities/System Information", "Clock", "Weather", "Contacts", "FaceTime", "Messages",
      "Books", "Podcasts", "TV", "Freeform", "Home", "Stocks", "Shortcuts", "Image Capture",
      "Font Book", "Dictionary", "TextEdit", "Utilities/Disk Utility", "Utilities/Screenshot",
      "Passwords", "Photo Booth", "Chess", "Stickies", "Utilities/Console", "Utilities/Grapher",
      "Mission Control", "App Store", "Automator", "Find My", "News", "Journal", "Tips",
    ].map { "/System/Applications/\($0).app" }
    let apps = paths.filter { FileManager.default.fileExists(atPath: $0) }.map {
      AppCatalog.item(path: $0, languages: appLanguages)
    }
    let model = LauncherModel(usage: try LauncherUsage(db: Database(path: ":memory:")), apps: apps)
    model.boundHotKey = { $0.defaultHotKey }
    model.browsers = { [] }
    return model
  }

  /// 主屏左下角（全局坐标）
  private static func corner() throws -> NSPoint {
    try #require(NSScreen.screens.first).frame.origin
  }

  // MARK: 假桌面：一扇数据报表网页

  /// 报表那扇窗口在桌面上的位置（左上原点）
  static let reportFrame = CGRect(x: 150, y: 64, width: 1140, height: 780)
  /// 页面副标题里那个假邮箱（标注时盖马赛克）
  static let emailText = "ops-report@example.com"
  /// 副标题里邮箱前面那一段（画字和量邮箱位置用同一份）
  static var emailPrefix: String {
    zh("数据更新于 11 月 3 日 09:00 · 有问题联系 ", en: "Updated Nov 3, 9:00 AM · Questions? Contact ")
  }
  /// 报表网页的标题（程序坞预览里那扇窗口的标题也是它）
  static var reportTitle: String { zh("10 月经营数据报表", en: "October Business Report") }
  static var emailFrame: CGRect {
    let font = NSFont.systemFont(ofSize: 13)
    let prefix = NSAttributedString(string: emailPrefix, attributes: [.font: font]).size().width
    let width = NSAttributedString(string: emailText, attributes: [.font: font]).size().width
    return CGRect(
      x: reportFrame.minX + 40 + prefix, y: reportFrame.minY + 52 + 72, width: width, height: 17)
  }

  /// 第 index 张指标卡（左上原点）
  static func kpiCard(_ index: Int) -> CGRect {
    let width = (reportFrame.width - 80 - 3 * 20) / 4
    return CGRect(
      x: reportFrame.minX + 40 + CGFloat(index) * (width + 20), y: reportFrame.minY + 52 + 110,
      width: width, height: 104)
  }

  /// 整块假桌面：壁纸、菜单栏、一扇报表窗口
  static func desktop(_ size: CGSize, dark: Bool) -> CGImage {
    paint(size) { context in
      if let wallpaper = wallpaper(dark: dark).copy() {
        NSImage(cgImage: wallpaper, size: size).draw(
          in: CGRect(origin: .zero, size: size), from: .zero, operation: .sourceOver, fraction: 1,
          respectFlipped: true, hints: nil)
      }
      menuBar(width: size.width, dark: dark)
      reportWindow(reportFrame, dark: dark, context: context)
    }
  }

  static func menuBar(width: CGFloat, dark: Bool) {
    let ink = dark ? NSColor.white : hex(0x1D1D1F)
    fill(
      CGRect(x: 0, y: 0, width: width, height: 30),
      dark ? NSColor(white: 0, alpha: 0.3) : NSColor(white: 1, alpha: 0.45))
    var x: CGFloat = 20
    let items =
      InterfaceLanguage.isEnglish
      ? ["Safari", "File", "Edit", "View", "History", "Bookmarks", "Window", "Help"]
      : ["Safari", "文件", "编辑", "显示", "历史记录", "书签", "窗口", "帮助"]
    for (index, item) in items.enumerated() {
      x +=
        label(
          item, at: CGPoint(x: x, y: 6), size: 13, weight: index == 0 ? .bold : .regular, color: ink
        ) + 20
    }
    let clock = zh("11月3日 周一 14:32", en: "Mon Nov 3  2:32 PM")
    let font = NSFont.systemFont(ofSize: 13)
    let clockWidth = NSAttributedString(string: clock, attributes: [.font: font]).size().width
    label(clock, at: CGPoint(x: width - 18 - clockWidth, y: 6), size: 13, color: ink)
    for (index, name) in ["battery.75percent", "wifi", "magnifyingglass"].enumerated() {
      symbol(
        name,
        in: CGRect(
          x: width - 40 - clockWidth - CGFloat(index + 1) * 30, y: 6, width: 20, height: 18),
        color: ink)
    }
  }

  static func symbol(
    _ name: String, in rect: CGRect, color: NSColor, weight: NSFont.Weight = .regular
  ) {
    let configuration = NSImage.SymbolConfiguration(pointSize: rect.height, weight: weight)
      .applying(.init(paletteColors: [color]))
    guard
      let image = NSImage(systemSymbolName: name, accessibilityDescription: nil)?
        .withSymbolConfiguration(configuration)
    else { return }
    let fit =
      image.size.width / image.size.height > rect.width / rect.height
      ? CGSize(width: rect.width, height: rect.width * image.size.height / image.size.width)
      : CGSize(width: rect.height * image.size.width / image.size.height, height: rect.height)
    image.draw(
      in: CGRect(
        x: rect.midX - fit.width / 2, y: rect.midY - fit.height / 2, width: fit.width,
        height: fit.height),
      from: .zero, operation: .sourceOver, fraction: 1, respectFlipped: true, hints: nil)
  }

  /// 一扇窗口的外框（阴影、标题栏、红黄绿、标题），返回内容区
  static func windowChrome(_ frame: CGRect, title: String?, dark: Bool, context: CGContext)
    -> CGRect
  {
    let background = dark ? hex(0x1E1E20) : .white
    context.saveGState()
    context.setShadow(
      offset: CGSize(width: 0, height: 18), blur: 50,
      color: NSColor(white: 0, alpha: dark ? 0.55 : 0.28).cgColor)
    fill(frame, background, radius: 16)
    context.restoreGState()
    let bar = CGRect(x: frame.minX, y: frame.minY, width: frame.width, height: 52)
    let path = NSBezierPath(roundedRect: frame, xRadius: 16, yRadius: 16)
    NSGraphicsContext.saveGraphicsState()
    path.addClip()
    fill(bar, dark ? hex(0x2B2B2E) : hex(0xF2F2F4))
    fill(
      CGRect(x: frame.minX, y: bar.maxY - 1, width: frame.width, height: 1),
      dark ? hex(0x3A3A3C) : hex(0xDDDDE1))
    NSGraphicsContext.restoreGraphicsState()
    for (index, color) in [0xFF5F57, 0xFEBC2E, 0x28C840].enumerated() {
      let dot = CGRect(
        x: frame.minX + 20 + CGFloat(index) * 20, y: frame.minY + 20, width: 12, height: 12)
      hex(color).setFill()
      NSBezierPath(ovalIn: dot).fill()
    }
    if let title {
      label(
        title, at: CGPoint(x: frame.minX + 92, y: frame.minY + 17), size: 14, weight: .semibold,
        color: dark ? hex(0xE5E5EA) : hex(0x3A3A3C))
    }
    return CGRect(x: frame.minX, y: bar.maxY, width: frame.width, height: frame.height - bar.height)
  }

  /// 一扇浏览器窗口的外框（窗口外框 + 地址栏），返回内容区
  @discardableResult static func browserChrome(
    _ frame: CGRect, url: String, dark: Bool, context: CGContext
  ) -> CGRect {
    let content = windowChrome(frame, title: nil, dark: dark, context: context)
    let field = CGRect(x: frame.midX - 210, y: frame.minY + 12, width: 420, height: 28)
    fill(field, dark ? hex(0x3A3A3D) : hex(0xE3E3E8), radius: 8)
    let secondary = dark ? hex(0xAEAEB2) : hex(0x6E6E73)
    let font = NSFont.systemFont(ofSize: 13)
    let width = NSAttributedString(string: url, attributes: [.font: font]).size().width
    symbol(
      "lock.fill",
      in: CGRect(x: field.midX - width / 2 - 18, y: field.minY + 8, width: 12, height: 12),
      color: secondary)
    label(
      url, at: CGPoint(x: field.midX - width / 2, y: field.minY + 6), size: 13,
      color: dark ? hex(0xE5E5EA) : hex(0x3A3A3C))
    return content
  }

  /// 报表网页：标题、四张指标卡、日销售额折线、渠道占比环图、重点城市表
  static func reportWindow(_ frame: CGRect, dark: Bool, context: CGContext) {
    let page = browserChrome(
      frame, url: "report.example.com/2026/october", dark: dark, context: context)
    let ink = dark ? hex(0xF5F5F7) : hex(0x1D1D1F)
    let secondary = dark ? hex(0xA1A1A6) : hex(0x6E6E73)
    let cardFill = dark ? hex(0x2A2A2D) : hex(0xF6F6F8)
    let line = dark ? hex(0x3A3A3C) : hex(0xE5E5EA)
    let left = page.minX + 40
    label(
      reportTitle, at: CGPoint(x: left, y: page.minY + 34), size: 26, weight: .semibold, color: ink)
    label(
      emailPrefix + emailText, at: CGPoint(x: left, y: emailFrame.minY),
      size: 13, color: secondary)
    let kpis: [(String, String, String, Bool)] = [
      (zh("销售额", en: "Revenue"), zh("¥1,286 万", en: "$1.82M"), "+12.4%", true),
      (zh("订单数", en: "Orders"), "48,215", "+8.1%", true),
      (zh("新用户", en: "New Users"), "9,630", "+15.2%", true),
      (zh("复购率", en: "Repeat Rate"), "32.6%", "−1.3%", false),
    ]
    for (index, kpi) in kpis.enumerated() {
      let card = kpiCard(index)
      fill(card, cardFill, radius: 12)
      label(kpi.0, at: CGPoint(x: card.minX + 18, y: card.minY + 16), size: 13, color: secondary)
      label(
        kpi.1, at: CGPoint(x: card.minX + 18, y: card.minY + 38), size: 28, weight: .semibold,
        color: ink)
      label(
        zh("环比 " + kpi.2, en: kpi.2 + " vs. Sep"),
        at: CGPoint(x: card.minX + 18, y: card.minY + 76),
        size: 12, weight: .medium,
        color: kpi.3 ? hex(0x30B158) : hex(0xFF453A))
    }
    // 折线
    let chart = CGRect(x: left, y: page.minY + 250, width: 700, height: 250)
    fill(chart, cardFill, radius: 12)
    label(
      zh("日销售额趋势（万元）", en: "Daily Revenue ($K)"),
      at: CGPoint(x: chart.minX + 18, y: chart.minY + 14),
      size: 14,
      weight: .semibold, color: ink)
    let plot = CGRect(
      x: chart.minX + 24, y: chart.minY + 56, width: chart.width - 48, height: chart.height - 90)
    for row in 0...3 {
      fill(
        CGRect(
          x: plot.minX, y: plot.minY + CGFloat(row) * plot.height / 3, width: plot.width, height: 1),
        line)
    }
    let values: [CGFloat] = [
      32, 35, 33, 38, 41, 39, 44, 40, 42, 46, 45, 48, 52, 50, 47, 49, 53, 56, 54, 58, 61, 57, 55,
      59, 63, 66, 62, 64, 68, 72, 70,
    ]
    let points = values.enumerated().map { index, value in
      CGPoint(
        x: plot.minX + CGFloat(index) / 30 * plot.width,
        y: plot.maxY - (value - 25) / 50 * plot.height)
    }
    let curve = CGMutablePath()
    curve.move(to: points[0])
    for point in points.dropFirst() { curve.addLine(to: point) }
    let area = curve.mutableCopy()!
    area.addLine(to: CGPoint(x: plot.maxX, y: plot.maxY))
    area.addLine(to: CGPoint(x: plot.minX, y: plot.maxY))
    area.closeSubpath()
    context.saveGState()
    context.addPath(area)
    context.clip()
    let space = CGColorSpace(name: CGColorSpace.sRGB)!
    if let gradient = CGGradient(
      colorsSpace: space,
      colors: [hex(0x6E8BFF, 0.35).cgColor, hex(0x6E8BFF, 0).cgColor] as CFArray, locations: [0, 1])
    {
      context.drawLinearGradient(
        gradient, start: CGPoint(x: 0, y: plot.minY), end: CGPoint(x: 0, y: plot.maxY), options: [])
    }
    context.restoreGState()
    context.addPath(curve)
    context.setStrokeColor(hex(0x5B7CFA).cgColor)
    context.setLineWidth(2.5)
    context.setLineJoin(.round)
    context.strokePath()
    let days =
      InterfaceLanguage.isEnglish
      ? ["10/1", "10/8", "10/15", "10/22", "10/31"] : ["1日", "8日", "15日", "22日", "31日"]
    for (index, day) in days.enumerated() {
      label(
        day,
        at: CGPoint(
          x: plot.minX + CGFloat([0, 7, 14, 21, 30][index]) / 30 * plot.width - 8, y: plot.maxY + 8),
        size: 11, color: secondary)
    }
    // 环图
    let donut = CGRect(
      x: chart.maxX + 20, y: chart.minY, width: page.maxX - 40 - chart.maxX - 20,
      height: chart.height)
    fill(donut, cardFill, radius: 12)
    label(
      zh("渠道占比", en: "Revenue by Channel"), at: CGPoint(x: donut.minX + 18, y: donut.minY + 14),
      size: 14, weight: .semibold,
      color: ink)
    let slices: [(String, CGFloat, Int)] = [
      (zh("线上商城", en: "Online"), 0.38, 0x5B7CFA), (zh("门店", en: "In-store"), 0.27, 0xFF4D7E),
      (zh("小程序", en: "App"), 0.2, 0xFFB38A), (zh("其他", en: "Other"), 0.15, 0xB9A2FF),
    ]
    let center = CGPoint(x: donut.minX + 100, y: donut.minY + 140)
    var start = -CGFloat.pi / 2
    for slice in slices {
      let end = start + slice.1 * 2 * .pi
      let arc = CGMutablePath()
      arc.addArc(
        center: center, radius: 62, startAngle: start, endAngle: end - 0.03, clockwise: false)
      context.addPath(arc)
      context.setStrokeColor(hex(slice.2).cgColor)
      context.setLineWidth(22)
      context.strokePath()
      start = end
    }
    for (index, slice) in slices.enumerated() {
      let y = donut.minY + 82 + CGFloat(index) * 28
      fill(CGRect(x: donut.minX + 196, y: y + 4, width: 10, height: 10), hex(slice.2), radius: 3)
      label(slice.0, at: CGPoint(x: donut.minX + 214, y: y), size: 13, color: ink)
      label(
        "\(Int(slice.1 * 100))%", at: CGPoint(x: donut.maxX - 52, y: y), size: 13, color: secondary)
    }
    // 表
    let table = CGRect(
      x: left, y: chart.maxY + 24, width: page.width - 80, height: page.maxY - chart.maxY - 48)
    let columns: [CGFloat] = [0, 260, 520, 780]
    label(
      zh("重点城市", en: "Top Cities"), at: CGPoint(x: table.minX, y: table.minY), size: 14,
      weight: .semibold, color: ink)
    let rows =
      InterfaceLanguage.isEnglish
      ? [
        ["City", "Revenue ($K)", "Orders", "vs. Sep"], ["New York", "432.8", "11,842", "+14.1%"],
        ["San Francisco", "278.5", "7,605", "+9.8%"], ["Chicago", "233.6", "6,931", "+18.6%"],
      ]
      : [
        ["城市", "销售额（万元）", "订单数", "环比"], ["上海", "312.6", "11,842", "+14.1%"],
        ["杭州", "201.3", "7,605", "+9.8%"], ["成都", "168.9", "6,931", "+18.6%"],
      ]
    for (index, row) in rows.enumerated() {
      let y = table.minY + 30 + CGFloat(index) * 30
      if index > 0 { fill(CGRect(x: table.minX, y: y - 6, width: table.width, height: 1), line) }
      for (column, cell) in row.enumerated() {
        label(
          cell, at: CGPoint(x: table.minX + columns[column], y: y), size: 13,
          weight: index == 0 ? .medium : .regular, color: index == 0 ? secondary : ink)
      }
    }
  }

  static func hex(_ value: Int, _ alpha: CGFloat = 1) -> NSColor {
    NSColor(
      srgbRed: CGFloat((value >> 16) & 0xFF) / 255, green: CGFloat((value >> 8) & 0xFF) / 255,
      blue: CGFloat(value & 0xFF) / 255, alpha: alpha)
  }

  /// 画一张图：点坐标、左上角为原点（NSGraphicsContext 是翻转的，字和 NSImage 直接画），scale 倍像素
  static func paint(_ size: CGSize, scale: CGFloat = 2, _ draw: (CGContext) -> Void) -> CGImage {
    let context = CGContext(
      data: nil, width: Int(size.width * scale), height: Int(size.height * scale),
      bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpace(name: CGColorSpace.sRGB)!,
      bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue
        | CGBitmapInfo.byteOrder32Little.rawValue)!
    context.translateBy(x: 0, y: size.height * scale)
    context.scaleBy(x: scale, y: -scale)
    NSGraphicsContext.saveGraphicsState()
    NSGraphicsContext.current = NSGraphicsContext(cgContext: context, flipped: true)
    draw(context)
    NSGraphicsContext.restoreGraphicsState()
    return context.makeImage()!
  }

  static func fill(_ rect: CGRect, _ color: NSColor, radius: CGFloat = 0, oval: Bool = false) {
    color.setFill()
    (oval
      ? NSBezierPath(ovalIn: rect)
      : NSBezierPath(roundedRect: rect, xRadius: radius, yRadius: radius)).fill()
  }

  /// 一行字，左上角在 point；返回它的宽
  @discardableResult static func label(
    _ text: String, at point: CGPoint, size: CGFloat, weight: NSFont.Weight = .regular,
    color: NSColor, monospaced: Bool = false
  ) -> CGFloat {
    let font =
      monospaced
      ? NSFont.monospacedSystemFont(ofSize: size, weight: weight)
      : NSFont.systemFont(ofSize: size, weight: weight)
    let string = NSAttributedString(
      string: text, attributes: [.font: font, .foregroundColor: color])
    string.draw(at: point)
    return string.size().width
  }

  // MARK: 假内容

  /// 品牌壁纸 1600 × 1000 pt @2x：底色上几团很大、很柔的色晕
  static func wallpaper(dark: Bool) -> CGImage {
    let size = CGSize(width: 1600, height: 1000)
    return paint(size) { context in
      fill(CGRect(origin: .zero, size: size), dark ? hex(0x2A1D22) : hex(0xFFF5F0))
      // (中心 x, y, 半径, 颜色, 不透明度, 横向拉伸)：单位是画布宽高
      let blobs: [(CGFloat, CGFloat, CGFloat, Int, CGFloat, CGFloat)] =
        dark
        ? [
          (0.18, 0.28, 0.55, 0xFF4D7E, 0.20, 1.3), (0.82, 0.22, 0.45, 0x7A5AD6, 0.24, 1.2),
          (0.70, 0.85, 0.55, 0xB8573F, 0.18, 1.4), (0.30, 0.90, 0.40, 0x6B3FA0, 0.16, 1.2),
          (0.52, 0.50, 0.30, 0xFF4D7E, 0.08, 1.6),
        ]
        : [
          (0.18, 0.25, 0.55, 0xFF4D7E, 0.16, 1.3), (0.85, 0.20, 0.45, 0xB9A2FF, 0.30, 1.2),
          (0.72, 0.85, 0.55, 0xFFB38A, 0.38, 1.4), (0.25, 0.92, 0.40, 0xB9A2FF, 0.18, 1.2),
          (0.52, 0.50, 0.30, 0xFFB38A, 0.14, 1.6),
        ]
      let space = CGColorSpace(name: CGColorSpace.sRGB)!
      for (x, y, radius, color, alpha, stretch) in blobs {
        let base = hex(color)
        // 缓出的五档：中心最浓、到边上归零（柔边）
        let stops: [CGFloat] = [1, 0.72, 0.38, 0.12, 0]
        let colors = stops.map { base.withAlphaComponent(alpha * $0).cgColor } as CFArray
        guard
          let gradient = CGGradient(
            colorsSpace: space, colors: colors, locations: [0, 0.25, 0.5, 0.75, 1])
        else { continue }
        context.saveGState()
        context.translateBy(x: x * size.width, y: y * size.height)
        context.scaleBy(x: stretch, y: 1)
        context.drawRadialGradient(
          gradient, startCenter: .zero, startRadius: 0, endCenter: .zero,
          endRadius: radius * size.width, options: [])
        context.restoreGState()
      }
    }
  }

  /// 剪贴板里的那张图：10 月各渠道销售额的柱状图（600 × 380 pt @2x）
  static func barChart() -> CGImage {
    let size = CGSize(width: 600, height: 380)
    return paint(size) { _ in
      fill(CGRect(origin: .zero, size: size), .white)
      label(
        zh("10 月各渠道销售额", en: "October Revenue by Channel"), at: CGPoint(x: 32, y: 26), size: 20,
        weight: .semibold, color: hex(0x1D1D1F))
      label(
        zh("单位：万元 · 环比 +12.4%", en: "In $K · +12.4% vs. Sep"), at: CGPoint(x: 32, y: 56),
        size: 12, color: hex(0x86868B))
      let bars: [(String, CGFloat)] = [
        (zh("线上商城", en: "Online"), 286), (zh("门店", en: "In-store"), 214),
        (zh("小程序", en: "App"), 178), (zh("直播", en: "Social"), 152),
        (zh("分销", en: "Partners"), 96), (zh("企业采购", en: "B2B"), 68),
      ]
      let baseline: CGFloat = 330
      let top: CGFloat = 100
      for line in 0...4 {
        let y = baseline - CGFloat(line) * (baseline - top) / 4
        fill(CGRect(x: 32, y: y, width: 536, height: 1), hex(0xE8E8ED))
      }
      for (index, (name, value)) in bars.enumerated() {
        let x = 52 + CGFloat(index) * 88
        let height = value / 300 * (baseline - top)
        let color = index == 0 ? hex(0xFF4D7E) : hex(0x6E8BFF, 0.85 - CGFloat(index) * 0.08)
        fill(CGRect(x: x, y: baseline - height, width: 48, height: height), color, radius: 6)
        label(
          String(format: "%.0f", value), at: CGPoint(x: x + 8, y: baseline - height - 20), size: 12,
          weight: .medium, color: hex(0x424245))
        label(name, at: CGPoint(x: x - 2, y: baseline + 10), size: 12, color: hex(0x6E6E73))
      }
    }
  }

  /// 链接预览的头图：一张柔和的渐变 + 几块浮着的卡片（1200 × 630 px）
  static func heroImage() -> CGImage {
    let size = CGSize(width: 600, height: 315)
    return paint(size) { context in
      let space = CGColorSpace(name: CGColorSpace.sRGB)!
      let colors = [hex(0x5E5CE6).cgColor, hex(0xBF5AF2).cgColor, hex(0xFF9F0A).cgColor] as CFArray
      if let gradient = CGGradient(colorsSpace: space, colors: colors, locations: [0, 0.55, 1]) {
        context.drawLinearGradient(
          gradient, start: .zero, end: CGPoint(x: size.width, y: size.height), options: [])
      }
      fill(
        CGRect(x: 70, y: 70, width: 260, height: 170), NSColor(white: 1, alpha: 0.22), radius: 18)
      fill(
        CGRect(x: 300, y: 110, width: 230, height: 150), NSColor(white: 1, alpha: 0.32), radius: 18)
      fill(CGRect(x: 320, y: 132, width: 120, height: 10), NSColor(white: 1, alpha: 0.8), radius: 5)
      fill(CGRect(x: 320, y: 152, width: 170, height: 8), NSColor(white: 1, alpha: 0.55), radius: 4)
      fill(CGRect(x: 320, y: 168, width: 150, height: 8), NSColor(white: 1, alpha: 0.55), radius: 4)
    }
  }

  /// 一页的 PDF（访达里那个文件的内容；只为了让它是个真 PDF）
  static func pdfData() -> Data {
    let data = NSMutableData()
    var box = CGRect(x: 0, y: 0, width: 595, height: 842)
    guard let consumer = CGDataConsumer(data: data),
      let context = CGContext(consumer: consumer, mediaBox: &box, nil)
    else { return Data() }
    context.beginPDFPage(nil)
    context.endPDFPage()
    context.closePDF()
    return data as Data
  }
}
