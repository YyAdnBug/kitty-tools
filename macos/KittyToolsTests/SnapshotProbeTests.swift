import AVKit
import AppKit
import Carbon.HIToolbox
import SwiftUI
import Testing
import UniformTypeIdentifiers

@testable import KittyTools

// 界面截图自检（按需启用）：在屏幕外、不激活的窗口里渲染各种状态，写成 PNG 供人 / agent 检查。
// 不会弹出面板、不抢键盘，也不需要屏幕录制权限。用法：
//   TEST_RUNNER_KITTY_SNAPSHOT_DIR=/tmp/shots xcodebuild -project macos/KittyTools.xcodeproj \
//     -scheme KittyTools test -only-testing:KittyToolsTests/SnapshotProbeTests
// 只改了一族界面时不用等整套（renderPanels 一个函数要七八分钟）：再加
//   TEST_RUNNER_KITTY_SNAPSHOT_ONLY=clip-,launcher-
// 只出文件名以这些前缀开头的图（逗号分隔；别的图跳过渲染，各种摆设照做）。
extension View {
  /// 设置页的截图读临时偏好域：页面上的 @AppStorage，和「删掉了的选项改过才列」（RetiredRows）看的都是它
  func settingsDefaults(_ defaults: UserDefaults) -> some View {
    defaultAppStorage(defaults).environment(\.settingsDefaults, defaults)
  }
}

struct SnapshotProbeTests {
  nonisolated static let directory =
    ProcessInfo.processInfo.environment["KITTY_SNAPSHOT_DIR"]
  /// 只出这些前缀的图；nil = 全出
  nonisolated private static let only =
    ProcessInfo.processInfo.environment["KITTY_SNAPSHOT_ONLY"]?.split(separator: ",").map(
      String.init)

  /// 摆出来的岛、按钮上的字：测试数据里写的就是 App 里的中文原文，当目录的 key 取（英文截图里是英文；目录里没有的照原样）
  static func key(_ text: String) -> LocalizedStringResource {
    LocalizedStringResource(stringLiteral: text)
  }

  /// 这张图出不出（按文件名的前缀）
  nonisolated static func wants(_ path: String) -> Bool {
    guard let only else { return true }
    let name = URL(filePath: path).lastPathComponent
    return only.contains { name.hasPrefix($0) }
  }

  @Test(.enabled(if: directory != nil)) func renderPanels() async throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    // 不读本机浏览器（体检 D6 D8、第 12 批）：网站图标用下面摆的假图，启动器的浏览历史用注入的；设置 › 启动器
    // 「浏览器书签与历史」读临时目录里的假数据，「装了」的固定是 Safari、Chrome、Edge、Arc、Firefox
    let savedLocate = Browsers.locate
    let fakeHome = try Self.fakeBrowserHome()
    defer {
      try? FileManager.default.removeItem(at: fakeHome)
      Browsers.home = URL.homeDirectory
      Browsers.locate = savedLocate
      BrowserHistory.shared.sources = { BrowserHistory.enabledSources() }
    }
    Browsers.home = fakeHome
    Browsers.locate = { browser in
      [
        // Safari 在 /Applications 里是个链接，LaunchServices 给的是它指向的真位置（链接的图标带角标）
        "safari": ("/Applications/Safari.app" as NSString).resolvingSymlinksInPath,
        "chrome": "/Applications/Google Chrome.app",
        "edge": "/Applications/Microsoft Edge.app", "arc": "/Applications/Arc.app",
        "firefox": "/Applications/Firefox.app",
      ][browser.id].map { URL(filePath: $0) }
    }
    SiteIcons.shared.roots = { [] }
    // 翻译服务的官网图标（第 13 批）：不联网、不碰真的缓存目录；要显示的图在设置 › 翻译那一组里直接摆假图
    ServiceIcons.shared.directory = FileManager.default.temporaryDirectory.appending(
      path: UUID().uuidString)
    ServiceIcons.shared.fetch = { _ in nil }
    let browser = { id in try #require(Browsers.all.first { $0.id == id }) }
    let (safari, chrome, edge, firefox) = try (
      browser("safari"), browser("chrome"), browser("edge"), browser("firefox")
    )
    BrowserHistory.shared.sources = {
      [
        .init(browser: safari, kind: .history), .init(browser: chrome, kind: .history),
        .init(browser: edge, kind: .history), .init(browser: firefox, kind: .firefoxBookmarks),
      ]
    }
    await BrowserHistory.shared.refresh()
    for (host, letter, color) in [
      ("linux.do", "L", NSColor.systemYellow), ("github.com", "G", .black),
      ("www.google.com", "G", .systemBlue), ("www.bing.com", "b", .systemTeal),
      ("scholar.google.com", "S", .systemBlue), ("developer.apple.com", "A", .darkGray),
      ("developer.mozilla.org", "M", .black),
    ] {
      SiteIcons.shared.remember(Self.fakeFavicon(letter, color), for: host)
    }
    let dir = FileManager.default.temporaryDirectory.appending(path: UUID().uuidString)
    try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
    let store = try ClipboardStore(
      db: Database(path: ":memory:"), images: ImageStore(directory: dir))
    let samples: [(String, Double, String, String)] = [
      ("昨天复制的一段比较长的中文文本，用来看看单行截断在面板里的效果到底怎么样", 100000, "备忘录", "com.apple.Notes"),
      ("会议纪要：周五发布 0.1.0 预发布版，负责人 yy", 90000, "飞书", "com.electron.lark"),
      (
        "import SwiftUI\nstruct A: View {\n  var body: some View { Text(\"hi\") }\n}", 3600,
        "Xcode", "com.apple.dt.Xcode"
      ),
      ("https://developer.apple.com/documentation/appkit", 200, "Safari", "com.apple.Safari"),
      ("https://sspai.com/post/73145", 250, "微信", "com.tencent.xinWeChat"),
      (
        "{\"name\": \"kitty\", \"tags\": [1, 2], \"nested\": {\"ok\": true}}", 120, "访达",
        "com.apple.finder"
      ),
      ("#3478F6", 60, "Safari", "com.apple.Safari"),
      (
        "透镜指令条的设计说明：单列、贴在屏幕上方的键盘指令条。\n选中哪条，哪条就在原地展开成预览，"
          + "范围和筛选变成搜索框里的粉色标签。\nTab 选筛选，→ 打开动作，⌫ 删标签。视线只沿一条竖线走，"
          + "手不用离开键盘。高度按类型定死，上下键永远不改窗口高度。", 7200, "备忘录", "com.apple.Notes"
      ),
    ]
    for (text, ago, name, bundle) in samples {
      var item = ClipItem(
        kind: .text, sourceName: name, sourceBundleID: bundle,
        copiedAt: Date.now.addingTimeInterval(-ago))
      item.text = text
      store.record(item)
    }
    var file = ClipItem(
      kind: .file, sourceName: "访达", sourceBundleID: "com.apple.finder",
      copiedAt: Date.now.addingTimeInterval(-30))
    file.filePaths = ["/Applications/Safari.app", "/System/Library/CoreServices/Finder.app"]
    store.record(file)
    var notes = ClipItem(
      kind: .file, sourceName: "访达", sourceBundleID: "com.apple.finder",
      copiedAt: Date.now.addingTimeInterval(-35))
    notes.filePaths = ["/System/Applications/Notes.app"]
    store.record(notes)
    // 图片：真的写一张 PNG 进图片目录（缩略图异步读它），带识别文字
    let picture = try ScreenshotTests.render(["Lens Bar", "透镜指令条"])
    let png = try #require(
      NSBitmapImageRep(cgImage: picture).representation(using: .png, properties: [:]))
    var image = ClipItem(
      kind: .image, sourceName: "微信", sourceBundleID: "com.tencent.xinWeChat",
      copiedAt: Date.now.addingTimeInterval(-45))
    try png.write(to: store.images.url(for: image.id))
    image.image = .init(
      width: picture.width, height: picture.height, byteCount: png.count, sha256: "snapshot")
    image.ocrText = "Lens Bar\n透镜指令条\n选中哪条哪条就在原地展开"
    store.record(image)
    var snippet = ClipItem(kind: .text, copiedAt: Date.now.addingTimeInterval(-5000))
    snippet.text = "您好 {cursor}，\n附件是本周的周报，请查收。"
    snippet.isSnippet = true
    snippet.note = "邮件开头"
    snippet.keyword = ";hi"
    store.record(snippet)
    // 屏外渲染时 .task 来不及跑：先把行图标、透镜、放大卡要用的缩略图放进缓存
    for maxPixel in [72, 720, 2400] {
      _ = await ThumbnailView.load(image.id, images: store.images, maxPixel: maxPixel)
    }
    let link = try #require(store.items.first { $0.text?.hasPrefix("https://developer") == true })
    store.toggleFavorite([link.id])
    store.update([link.id]) { $0.note = "AppKit 文档" }
    let group = try #require(store.createGroup(named: "工作"))
    store.createGroup(named: "读书笔记")
    store.createGroup(named: String(repeating: "长", count: ClipGroup.maxName))
    let meeting = try #require(store.items.first { $0.text?.hasPrefix("会议") == true })
    store.assign([meeting.id], to: group.id)
    // 普通条目也能写备注（体检 A3），行右侧显示备注
    let code = try #require(store.items.first { $0.text?.hasPrefix("import") == true })
    store.update([code.id]) { $0.note = "SwiftUI 示例" }
    let model = ClipboardPanelModel(store: store)
    // 链接预览：摆好取到的样子（不联网），另一条停在「正在取」
    var preview = LinkPreview.Entry()
    preview.metadata = LinkMetadata(
      title: "AppKit | Apple Developer Documentation", siteName: "Apple Developer")
    preview.image = NSImage(
      cgImage: try ScreenshotTests.render(["AppKit", "NSWindow · NSView"]), size: .zero)
    preview.icon = NSImage(systemSymbolName: "apple.logo", accessibilityDescription: nil)
    preview.tint = .systemGray
    preview.isLoading = false
    LinkPreview.shared.store(preview, for: try #require(URL(string: link.text ?? "")))
    LinkPreview.shared.store(
      LinkPreview.Entry(), for: try #require(URL(string: "https://sspai.com/post/73145")))
    func pick(_ m: ClipboardPanelModel, _ match: (ClipItem) -> Bool) {
      if let item = m.visibleItems.first(where: match) { m.select(item) }
    }
    // 透镜指令条（Lens Bar）：各类型的透镜、命中摘录、标签 + 筛选面板、标签待删、⌘K、多选、片段范围、对话框、空结果
    let states: [(String, (ClipboardPanelModel) -> Void)] = [
      ("list", { _ in }),
      ("lens-text", { m in pick(m) { $0.text?.hasPrefix("透镜") == true } }),
      (
        "lens-short",
        { m in
          m.sourceBundleID = "com.apple.Notes"
          pick(m) { $0.text?.hasPrefix("昨天") == true }
        }
      ),
      ("lens-code", { m in m.form = .code }),
      ("lens-json", { m in m.form = .json }),
      ("lens-color", { m in pick(m) { $0.text == "#3478F6" } }),
      ("lens-link", { m in m.scope = .favorites }),
      ("lens-link-loading", { m in pick(m) { $0.text?.hasPrefix("https://sspai") == true } }),
      ("lens-image", { m in pick(m) { $0.kind == .image } }),
      ("lens-file", { m in pick(m) { $0.kind == .file } }),
      ("search", { m in m.query = "上下键" }),
      ("search-code", { m in m.query = "swift" }),
      ("search-ocr", { m in m.query = "原地" }),
      (
        "tokens-filters",
        { m in
          m.scope = .favorites
          m.sourceBundleID = "com.apple.Safari"
          m.palette = .filters
        }
      ),
      (
        "token-armed",
        { m in
          m.kind = .text
          m.form = .code
          m.armsLastToken = true
        }
      ),
      ("actions", { m in m.showsActions = true }),
      (
        "actions-groups",
        { m in
          m.showsActions = true
          m.actionQuery = "收藏夹"
        }
      ),
      // ⌘K 分节 + 「移到收藏夹 ›」子列表（体检 C3）、按类型的动作（D1 D2）、拼音过滤（C4）
      (
        "actions-submenu",
        { m in
          m.showsActions = true
          if let groups = m.actions.first(where: { $0.id == "groups" }) { m.run(groups) }
        }
      ),
      (
        "actions-file",
        { m in
          pick(m) { $0.kind == .file }
          m.showsActions = true
        }
      ),
      (
        "actions-image",
        { m in
          pick(m) { $0.kind == .image }
          m.showsActions = true
        }
      ),
      (
        "actions-pinyin",
        { m in
          m.showsActions = true
          m.actionQuery = "fy"
        }
      ),
      ("multi", { m in m.multiSelection = Set(m.visibleItems.prefix(3).map(\.id)) }),
      // 多选底栏「收藏夹…」：同一份收藏夹列表，锚在按钮上方（体检 C3）
      (
        "multi-groups",
        { m in
          m.multiSelection = Set(m.visibleItems.prefix(3).map(\.id))
          m.palette = .groups
        }
      ),
      // 全是文件：「一起粘贴」（体检 B3）
      (
        "multi-files",
        { m in m.multiSelection = Set(m.visibleItems.filter { $0.kind == .file }.map(\.id)) }
      ),
      // 管理收藏夹（体检 A1）：键盘列表 + 新建框；删掉一个后底栏「撤销 ⌘Z」在对话框下面也能点
      ("manage-groups", { m in m.dialog = .manageGroups }),
      (
        "manage-groups-deleted",
        { m in
          m.dialog = .manageGroups
          // 插值写法和 App 里同一个 key（英文截图里是英文）
          m.toast = .undo("已删除收藏夹「\("旅行")」")
        }
      ),
      // 取消收藏后已超过保留天数（体检 A1）
      ("toast-expiring", { m in m.toast = .undo("超过 \(7) 天，稍后会被清理") }),
      // 菜单栏暂停了记录（D4）
      ("paused", { m in m.isRecordingPaused = true }),
      ("snippets", { m in m.scope = .snippets }),
      // 剪贴板关着、片段开着（2026-12-05）：只剩片段——没有范围标签、搜索框写「搜索片段」；⌘K 里没有收藏 / 收藏夹 / 移出片段，
      // 筛选面板没有收藏、范围、类型
      ("snippets-only", { m in m.showsHistory = false }),
      (
        "snippets-only-actions",
        { m in
          m.showsHistory = false
          m.keywordsOn = { true }
          m.showsActions = true
        }
      ),
      (
        "snippets-only-filters",
        { m in
          m.showsHistory = false
          m.palette = .filters
        }
      ),
      // 片段关着：列表里没有只是片段的条目、筛选面板没有「片段」
      ("no-snippets", { m in m.showsSnippets = false }),
      (
        "no-snippets-filters",
        { m in
          m.showsSnippets = false
          m.palette = .filters
        }
      ),
      ("dialog", { m in m.dialog = .note(link.id) }),
      // 编辑（没改动时「保存」置灰、不带格式的不提丢格式）、新建片段（顶上可选的名称，体检 C2）
      ("dialog-edit", { m in m.dialog = .edit(code.id) }),
      ("dialog-new-snippet", { m in m.dialog = .newSnippet }),
      // 片段展开插件添加着（2026-11-22）：新建片段多一行关键词；已有片段的「关键词…」
      (
        "dialog-new-snippet-keyword",
        { m in
          m.keywordsOn = { true }
          m.dialog = .newSnippet
        }
      ),
      (
        "dialog-keyword",
        { m in
          m.keywordsOn = { true }
          if let item = m.store.items.first(where: { $0.keyword == ";hi" }) {
            m.dialog = .keyword(item.id)
          }
        }
      ),
      ("dialog-new-group", { m in m.dialog = .newGroup([link.id]) }),
      // 清空普通历史的确认（issue #62）：「清空 ↩」键帽和按钮是危险色
      ("dialog-clear", { m in m.dialog = .clearHistory }),
      // 片段填空（X20）：第 2 / 2 个空，下面有「上一个」；只有一个空时没有 1/1
      (
        "dialog-fill",
        { m in
          m.dialog = .fill(.init(items: [], labels: ["称呼", "单号"], copies: false, plainText: nil))
        }
      ),
      // ⌘P / 底栏图钉：底栏就地提示（体检 A9）
      ("toast-pinned", { m in m.toast = .message("已固定") }),
      // 含图片的多选 ⌘C 只写了第 1 条：警告，不带绿色对勾（体检 B3）
      ("toast-partial", { m in m.toast = .warning("只复制了第 1 条") }),
      // 产品体检 D8：上次以来没记下来的复制（两种原因合成一句、带「设置…」）
      (
        "toast-skipped",
        { m in
          m.toast = .notice(
            ClipboardPanelModel.skippedText(.init(sensitive: 1, tooLarge: 1, images: 1)) ?? "",
            settings: true)
        }
      ),
      ("empty-search", { m in m.query = "zzzz" }),
      (
        "snippets-empty-search",
        { m in
          m.scope = .snippets
          m.query = "zzzz"
        }
      ),
      // 空收藏夹（第五轮体检 U8）：说「这个收藏夹还是空的」、教怎么放进来，不给「清除搜索和筛选」
      (
        "empty-group",
        { m in
          if let empty = m.store.groups.first(where: { $0.name == "读书笔记" }) {
            m.groupFilter = .group(empty.id)
          }
        }
      ),
      // 设置里开着「搜索框右边显示收藏和收藏夹」（2026-12-16）：搜索线右边一排范围标签，收藏夹不出粉色标签
      ("tabs", { m in m.listTabs = true }),
      (
        "tabs-group",
        { m in
          m.listTabs = true
          if let group = m.store.groups.first { m.selectTab(.group(group.id)) }
        }
      ),
    ]
    for dark in [false, true] {
      for (name, configure) in states {
        model.reset()
        model.isRecordingPaused = false  // 不归 reset 管（App 级的开关）
        model.keywordsOn = { false }  // 片段展开没添加：别的图和以前一样
        model.showsHistory = true  // 两个开关也不归 reset 管
        model.showsSnippets = true
        model.listTabs = false  // 设置里的开关，不归 reset 管
        configure(model)
        try snapshot(
          ClipboardPanelView(model: model),
          size: NSSize(
            width: ClipboardPanelView.width, height: ClipboardPanelView.height(for: model)),
          dark: dark, to: "\(out)/clip-\(name)\(dark ? "-dark" : "").png")
      }
      // 滚到底：面板画出来以后再选中最后一条（选中变了才滚，见 RevealsSelection），等滚完再出图——顶上是吸顶的分组标题
      // （材质底），透镜那一行就在高亮上（2026-10-03 列表改成只画可见区附近、吸顶标题自己画）
      model.reset()
      model.isRecordingPaused = false
      try snapshot(
        ClipboardPanelView(model: model),
        size: NSSize(
          width: ClipboardPanelView.width, height: ClipboardPanelView.height(for: model)),
        dark: dark, to: "\(out)/clip-list-scrolled\(dark ? "-dark" : "").png"
      ) { _ in
        model.visibleItems.last.map(model.select)
        RunLoop.main.run(until: .now.addingTimeInterval(0.8))
      }
      // ⌘K 选到最后一行（2026-10-07 是「删除」，issue #62 起是它下面一节的「清空普通历史…」）：菜单画出来以后再选
      // （选中变了才滚），整行滚进来（以前只滚出它上面的分节线），图标和字是危险色
      model.reset()
      model.isRecordingPaused = false
      model.showsActions = true
      try snapshot(
        ClipboardPanelView(model: model),
        size: NSSize(
          width: ClipboardPanelView.width, height: ClipboardPanelView.height(for: model)),
        dark: dark, to: "\(out)/clip-actions-delete\(dark ? "-dark" : "").png"
      ) { _ in
        model.actionSelection = model.filteredActions.count - 1
        RunLoop.main.run(until: .now.addingTimeInterval(0.3))
      }
      // 有新版本（2026-10-06）：底栏条数后面常驻「更新到 x」
      model.reset()
      model.isRecordingPaused = false
      try snapshot(
        ClipboardPanelView(model: model).environment(try Self.pendingUpdate()),
        size: NSSize(
          width: ClipboardPanelView.width, height: ClipboardPanelView.height(for: model)),
        dark: dark, to: "\(out)/clip-update\(dark ? "-dark" : "").png")
      // 这份 App 原地换不了（第五轮体检 E10）：底栏是「到发布页下载 x」
      try snapshot(
        ClipboardPanelView(model: model).environment(
          try Self.pendingUpdate(obstacle: .notInstalled)),
        size: NSSize(
          width: ClipboardPanelView.width, height: ClipboardPanelView.height(for: model)),
        dark: dark, to: "\(out)/clip-update-page\(dark ? "-dark" : "").png")
    }
    // 一行文本的透镜：行标题已经原样显示全的不画第二遍、只剩元信息行（很短的富文本；有搜索词时标题也不摘录、
    // 照样从头显示）；标题列放不下的一行字（≤ 60 字）还是给两行高的正文（上面的 lens-short 是正文只有一行的）。
    // 另起一个小库，不动上面那批图
    let lineStore = try ClipboardStore(
      db: Database(path: ":memory:"), images: ImageStore(directory: dir))
    let lines: [(String, Double, ClipItem.RichType?)] = [
      ("大合唱练歌", 300, .html),
      ("macos/build/Kitty Tools_0.3.0_arm64.dmg", 200, nil),
      (
        "一行字但是标题列放不下：行标题会在末尾截断，所以透镜里还是要把整句话完整地再显示一遍，这样才看得到后半句，最多两行",
        100, nil
      ),
    ]
    for (text, ago, rich) in lines {
      var item = ClipItem(
        kind: .text, sourceName: "Google Chrome", sourceBundleID: "com.google.Chrome",
        copiedAt: Date.now.addingTimeInterval(-ago))
      item.text = text
      item.richType = rich
      lineStore.record(item)
    }
    let lineModel = ClipboardPanelModel(store: lineStore)
    let lineStates: [(String, (ClipboardPanelModel) -> Void)] = [
      ("lens-wrapped", { _ in }),
      ("lens-whole", { m in pick(m) { $0.text == "大合唱练歌" } }),
      ("lens-whole-search", { m in m.query = "arm64" }),
    ]
    for dark in [false, true] {
      for (name, configure) in lineStates {
        lineModel.reset()
        configure(lineModel)
        try snapshot(
          ClipboardPanelView(model: lineModel),
          size: NSSize(
            width: ClipboardPanelView.width, height: ClipboardPanelView.height(for: lineModel)),
          dark: dark, to: "\(out)/clip-\(name)\(dark ? "-dark" : "").png")
      }
    }
    // 关掉透镜 = 纯列表（设置 › 剪贴板「选中时原地展开预览」）：在临时偏好域里关掉，不碰用户自己的设置
    let lensSuite = TestDefaults.name("kitty-snapshot")
    let noLens = try #require(UserDefaults(suiteName: lensSuite))
    defer { TestDefaults.remove(lensSuite) }
    noLens.set(false, forKey: Prefs.clipboardShowPreview)
    model.reset()
    try snapshot(
      ClipboardPanelView(model: model).settingsDefaults(noLens),
      size: NSSize(
        width: ClipboardPanelView.width,
        height: ClipboardPanelView.height(for: model, showsLens: false)),
      dark: false, to: "\(out)/clip-no-lens.png")
    // 图片行（设置「列表里直接显示图片」，默认开，2026-11-20）：常见比例的图，没选中 64 高、选中时图在原地长到 108
    try await renderImageRows(out)
    // 增强对比度（体检 B53）：发丝线 1 pt（分组标题线、底栏顶线、竖线、透镜里的描边），深浅色各一张
    for dark in [false, true] {
      model.reset()
      pick(model) { $0.kind == .image }
      try snapshot(
        ClipboardPanelView(model: model).environment(\._colorSchemeContrast, .increased),
        size: NSSize(
          width: ClipboardPanelView.width, height: ClipboardPanelView.height(for: model)),
        dark: dark, to: "\(out)/clip-contrast\(dark ? "-dark" : "").png")
    }
    // 换了强调色（设置 › 通用）：黄色最难（填充上的符号换深色、文字压深），石墨色看中性；
    // 只换内存里的颜色（persists: false），不写用户的偏好，试完换回原来的
    let savedAccent = Accent.shared.choice
    defer { Accent.shared.select(savedAccent, persists: false) }
    // 通用页同时摆成外观选了「深色」：最右那张缩略图的强调色描边（临时偏好域，不动用户的外观）
    let looksSuite = TestDefaults.name("kitty-snapshot")
    let looks = try #require(UserDefaults(suiteName: looksSuite))
    defer { TestDefaults.remove(looksSuite) }
    looks.set(AppAppearance.dark.rawValue, forKey: Prefs.appearance)
    for choice in [AccentChoice.yellow, .graphite] {
      Accent.shared.select(choice, persists: false)
      for dark in [false, true] {
        model.reset()
        model.scope = .favorites
        model.palette = .filters
        try snapshot(
          ClipboardPanelView(model: model),
          size: NSSize(
            width: ClipboardPanelView.width, height: ClipboardPanelView.height(for: model)),
          dark: dark, to: "\(out)/clip-accent-\(choice.rawValue)\(dark ? "-dark" : "").png")
        try snapshot(
          GeneralTab().settingsDefaults(looks), size: NSSize(width: 640, height: 560), dark: dark,
          to: "\(out)/settings-general-accent-\(choice.rawValue)\(dark ? "-dark" : "").png")
        // 主按钮的文字色（体检 B54）：关于页「更新并重新打开」、引导「开始使用」、速查表「完成」在亮强调色上要看得清
        let suffix = "\(choice.rawValue)\(dark ? "-dark" : "")"
        let available = Updater(
          state: .available(
            .init(
              version: "0.2.0", archive: URL(string: "https://example.com/Kitty.zip")!,
              page: Updater.releasesPage)))
        try snapshot(
          AboutTab(updater: available), size: NSSize(width: 590, height: 330), dark: dark,
          to: "\(out)/about-update-accent-\(suffix).png")
        try snapshot(
          OnboardingView(center: HotKeyCenter(), firstRun: true, screen: .tryIt),
          size: OnboardingView.size, dark: dark,
          to: "\(out)/onboarding-try-accent-\(suffix).png")
        try snapshot(
          ShortcutsSheet(), size: NSSize(width: ShortcutsSheet.width, height: 400), dark: dark,
          to: "\(out)/shortcuts-accent-\(suffix).png")
      }
    }
    Accent.shared.select(savedAccent, persists: false)
    // ⌘Y 放大预览 = 完整检查器：代码（放大的字）、链接（大头图）、图片（带识别文字）、多个文件（网格）、JSON（默认美化）、
    // 颜色（大色块 + 四行色值），按各自的理想尺寸；页脚第 3 个胶囊按类型（打开 / 钉到屏幕 / 在访达中显示 / 原文，体检 D2）
    let quickLooks: [(String, (ClipItem) -> Bool)] = [
      ("quicklook-code", { $0.text?.hasPrefix("import") == true }),
      ("quicklook-json", { $0.text?.hasPrefix("{\"name") == true }),
      ("quicklook-link", { $0.text?.hasPrefix("https://developer") == true }),
      ("quicklook-image", { $0.kind == .image }),
      ("quicklook-files", { $0.kind == .file }),
      ("quicklook-color", { $0.text == "#3478F6" }),
    ]
    for (name, match) in quickLooks {
      model.reset()
      let item = try #require(model.visibleItems.first { match($0) })
      model.select(item)
      model.showsQuickLookContent = true
      let size = QuickLookView.idealSize(for: item, form: model.contentForm(of: item))
      for dark in [false, true] {
        try snapshot(
          QuickLookView(model: model) { _ in }, size: size, dark: dark,
          to: "\(out)/\(name)\(dark ? "-dark" : "").png")
      }
    }
    // 屏幕放不下原尺寸的竖图（像手机截图）：窗口按图片的比例缩，到了最小宽度后图片比图片区窄，在里面居中
    // （原来跟着宽×高胶囊贴在右上角）。另起一个小库，不动上面那批图
    let tallStore = try ClipboardStore(
      db: Database(path: ":memory:"), images: ImageStore(directory: dir))
    let tallPicture = try ScreenshotTests.render([
      "祝福祖国", "满天星辰缅怀版", "", "前奏 · 还有 18 秒", "都说你的花朵真红火", "都说你的果实真丰硕",
      "都说你的土地真肥沃", "都说你的道路真宽阔", "祖国我的祖国", "", "0:03 ———— 3:18", "⏮  ⏸  ⏭",
    ])
    let tallPNG = try #require(
      NSBitmapImageRep(cgImage: tallPicture).representation(using: .png, properties: [:]))
    var tall = ClipItem(kind: .image, sourceName: "微信", sourceBundleID: "com.tencent.xinWeChat")
    try tallPNG.write(to: tallStore.images.url(for: tall.id))
    tall.image = .init(
      width: tallPicture.width, height: tallPicture.height, byteCount: tallPNG.count,
      sha256: "snapshot-tall")
    tall.ocrText = "祝福祖国\n满天星辰缅怀版\n前奏 · 还有 18 秒"
    tallStore.record(tall)
    _ = await ThumbnailView.load(tall.id, images: tallStore.images, maxPixel: 2400)
    let tallModel = ClipboardPanelModel(store: tallStore)
    tallModel.select(tall)
    tallModel.showsQuickLookContent = true
    let tallSize = QuickLookView.idealSize(
      for: tall, form: nil, within: NSSize(width: 1360, height: 700))
    for dark in [false, true] {
      try snapshot(
        QuickLookView(model: tallModel) { _ in }, size: tallSize, dark: dark,
        to: "\(out)/quicklook-image-fit\(dark ? "-dark" : "").png")
    }
    // 拖出去时指针下的预览（体检 D3）：这一行画在窗口底色的卡上（深浅按 App 外观，这里两种都画）
    let dragged: [(String, ClipItem?)] = [
      ("drag-preview-link", store.items.first { $0.text?.hasPrefix("https://developer") == true }),
      ("drag-preview-image", store.items.first { $0.kind == .image }),
    ]
    for (name, found) in dragged {
      let item = try #require(found)
      for dark in [false, true] {
        let image = try #require(
          ClipDrag.preview(
            item, form: model.contentForm(of: item), images: store.images,
            colorScheme: dark ? .dark : .light))
        let bitmap = try #require(image.tiffRepresentation.flatMap(NSBitmapImageRep.init(data:)))
        try #require(bitmap.representation(using: .png, properties: [:]))
          .write(to: URL(filePath: "\(out)/clip-\(name)\(dark ? "-dark" : "").png"))
      }
    }
    try renderTranslate(out)
    // 设置窗：侧栏 + 页头 + 各页表单（关于是品牌页），深色看几页；欢迎引导的每一步
    let hotKeys = HotKeyCenter()
    hotKeys.failures[.launcher] = OSStatus(eventInternalErr)  // 快捷键页 / 引导里的橙字（不真注册）
    // 读用户的服务列表来画，但传进去的一份不写回偏好（画的时候输入框会把绑定写一遍）
    let services = TranslateServiceStore(services: TranslateServiceStore().services)
    let history = try HistoryStore(db: Database(path: ":memory:"))
    let speaker = Speaker()
    let pages: (SettingsPage) -> AnyView = { page in
      switch page {
      case .general:
        AnyView(
          GeneralTab(
            transfer: SettingsTransfer(services: services, clipboard: store, history: history)))
      case .island: AnyView(IslandTab())
      // 添加着、缺授权是摆好的（不读 Dev 版的偏好、不查这台的授权）
      case .plugins:
        AnyView(PluginsPage(fixed: .init(added: [.notes, .reminders, .island], lacking: [])))
      case .clipboard: AnyView(ClipboardTab(store: store))
      case .snippets: AnyView(SnippetsTab(store: store))
      case .launcher: AnyView(LauncherTab())
      case .launchpad: AnyView(LaunchpadTab())
      case .screenshot: AnyView(ScreenshotTab(shots: nil))
      case .record: AnyView(RecordTab())
      case .notes: AnyView(NotesTab {})
      // 自带的三个状态（固定的列表：不读用户改过的那份）
      case .statusScreen: AnyView(StatusScreenTab(fixed: StatusPreset.builtIn))
      // 三条示例（固定的列表：不读用户的）
      case .reminders: AnyView(RemindersTab(fixed: Reminder.examples))
      // 私有接口在不在按固定的「都在」画（图不跟着机器变）
      case .dockPreview: AnyView(DockPreviewTab(missing: []))
      case .finderMenu:
        AnyView(
          FinderMenuTab(
            extensionEnabled: false, finderAutomation: .notAsked, desktopInICloud: false))
      // 没起的保持唤醒（只读偏好，不建断言）
      case .keepAwake: AnyView(KeepAwakeTab(keepAwake: KeepAwake()))
      // 授权按固定的「没给」画
      case .bluetoothSnooze: AnyView(BluetoothSnoozeTab(requestAccess: {}, authorized: false))
      case .smoothScroll:
        AnyView(
          SmoothScrollTab(
            smoothScroll: SmoothScroll(observes: false), authorized: false, others: [],
            natural: true, excluded: []
          ))

      // 授权按固定的「没给」画
      case .appShortcuts: AnyView(AppShortcutsTab(trusted: false))
      // 没 start()：不列键盘、不碰系统的键位
      case .keyRemapping: AnyView(KeyRemappingTab(remapping: KeyRemapping(rulesKey: "unused")))
      case .transcribe: AnyView(EmptyView())
      // 没 start()：不放小箭头、不开白名单、不读菜单栏
      case .menuBarTidy: AnyView(MenuBarTidyTab(tidy: MenuBarTidy(), trusted: false))
      // 授权按固定的「没给」画
      case .windowLayout: AnyView(WindowLayoutTab(trusted: false))
      // 系统的三指手势、触控板在不在按固定的画（图不跟着机器变）
      case .trackpadGestures: AnyView(TrackpadGesturesTab(fixed: .init()))
      case .translate:
        AnyView(TranslateTab(services: services, history: history, speaker: speaker))
      case .hotkeys: AnyView(HotkeysTab(center: hotKeys))
      case .about: AnyView(AboutTab(updater: Updater()))
      }
    }
    let navigation = SettingsNavigation(defaults: nil)  // 换页不写用户的偏好
    for (page, dark) in SettingsPage.allCases.map({ ($0, false) }) + [
      (.general, true), (.about, true), (.clipboard, true), (.hotkeys, true),
    ] {
      navigation.page = page
      try snapshot(
        SettingsRoot(navigation: navigation, page: pages) { AnyView(EmptyView()) },
        size: NSSize(width: 780, height: 600), dark: dark,
        to: "\(out)/settings-\(page.rawValue)\(dark ? "-dark" : "").png")
    }
    // 关于页的应用内更新：有新版本（强调色按钮）、正在更新（还不知道下了多少 / 下载到 42% / 下完在装）、装好了但退出被取消、
    // 已是最新、检查失败
    let release = Updater.Release(
      version: "0.2.0", archive: URL(string: "https://example.com/Kitty.zip")!,
      page: Updater.releasesPage)
    let updateStates: [(String, Updater.State, Bool, Double?)] = [
      ("available", .available(release), false, nil),
      ("available", .available(release), true, nil),
      // 跳过了这一版、后台已经下好（第四轮体检 X11）
      ("skipped", .available(release), false, nil),
      ("ready", .available(release), false, nil),
      ("ready", .available(release), true, nil),
      ("installing", .installing(release), false, nil),
      ("downloading", .installing(release), false, 0.42),
      ("downloading", .installing(release), true, 0.42),
      ("downloaded", .installing(release), false, 1),
      ("installed", .installed(release), false, nil),
      ("latest", .upToDate, false, nil),
      ("failed", .failed("检查更新失败：网络连接已中断。"), false, nil),
      // GitHub 限流（#12）：那一行只有一行宽，看话放不放得下
      ("failed-limited", .failed("检查更新失败：\(Updater.apiFailure(403))"), false, nil),
      // 第五轮体检 E10：没从「应用程序」里打开（只给发布页，原因写全）、没有权限；上次没装上：磁盘满、签名没过
      ("not-installed", .available(release), false, nil),
      ("not-installed", .available(release), true, nil),
      ("no-permission", .available(release), false, nil),
      ("disk-full", .available(release), false, nil),
      ("signature", .available(release), true, nil),
    ]
    navigation.page = .about
    for (name, state, dark, progress) in updateStates {
      // 下载中有「取消」（第四轮体检 E23），下完在装的没有
      let obstacle: Updater.Obstacle? =
        switch name {
        case "not-installed": .notInstalled
        case "no-permission": .noPermission
        default: nil
        }
      let failure: Updater.Failure? =
        switch name {
        case "disk-full": .init(message: Updater.diskFullMessage, kind: .diskFull)
        case "signature": .init(message: String(localized: "更新包的签名校验没通过"), kind: .other)
        default: nil
        }
      let updater = Updater(
        state: state, progress: progress, downloading: name == "downloading",
        skipped: name == "skipped" ? release.version : nil, ready: name == "ready" ? release : nil,
        obstacle: obstacle, failure: failure)
      try snapshot(
        SettingsRoot(navigation: navigation) { page in
          page == .about ? AnyView(AboutTab(updater: updater)) : pages(page)
        } onboarding: {
          AnyView(EmptyView())
        },
        size: NSSize(width: 780, height: 600), dark: dark,
        to: "\(out)/settings-about-update-\(name)\(dark ? "-dark" : "").png")
    }
    // 设置 › 截图选过文件夹（体检 A28）：文件夹图标 + 访达里的名字 +「恢复默认」；常驻缩略图关着（D18）；截图拷贝为 PNG 文件；操作提示关、只显示放大镜（2026-11-17）。
    // 设置 › 录制（2026-10-03 从截图页拆出来）同一份偏好：「保存到」也是那个文件夹；录屏组（录屏第 2 批）60 fps、倒数 5 秒、
    // 不显示光标；录音组（录音第 6 批）来源「两者」、「按快捷键后立即开始录音」开着（手测反馈第 3 批；默认的样子在下面
    // -default 那两张）。临时偏好域和临时文件夹，不改用户的快速保存位置
    let shotSuite = TestDefaults.name("kitty-snapshot")
    let shotPrefs = try #require(UserDefaults(suiteName: shotSuite))
    let inbox = FileManager.default.temporaryDirectory.appending(path: "kitty-snapshot/截图收件箱")
    try FileManager.default.createDirectory(at: inbox, withIntermediateDirectories: true)
    defer {
      TestDefaults.remove(shotSuite)
      try? FileManager.default.removeItem(at: inbox.deletingLastPathComponent())
    }
    shotPrefs.set(inbox.path, forKey: Prefs.screenshotSaveDirectory)
    shotPrefs.set(Prefs.ShotPlacement.clothesline.rawValue, forKey: Prefs.screenshotPlacement)
    shotPrefs.set("file", forKey: Prefs.screenshotCopyAs)
    // 存成 JPG（产品体检 C6）：「截图拷贝为」那一档跟着叫「JPG 文件」，「高级…」最上面那一节开着一项
    shotPrefs.set(true, forKey: Prefs.screenshotSavesJPEG)
    shotPrefs.set(false, forKey: Prefs.screenshotShowsHint)
    shotPrefs.set(Prefs.Loupe.loupe.rawValue, forKey: Prefs.screenshotLoupe)
    shotPrefs.set(60, forKey: Prefs.screenRecordFrameRate)
    shotPrefs.set(5, forKey: Prefs.screenRecordCountdown)
    shotPrefs.set(false, forKey: Prefs.screenRecordShowsCursor)
    shotPrefs.set(AudioRecorder.Source.both.rawValue, forKey: Prefs.audioRecordSource)
    shotPrefs.set(true, forKey: Prefs.audioRecordStartsImmediately)
    // 设置改版（2026-11-18）：外面、「截图历史」子页（历史关着：晾衣绳那句带「去打开」）、「高级…」表单（520 × 480 定死）
    shotPrefs.set(false, forKey: Prefs.shotHistory)
    shotPrefs.set(true, forKey: Prefs.screenshotFindsElements)
    let advanced = NSSize(width: 480, height: 480)
    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      navigation.path = []
      try snapshot(
        ScreenshotTab(shots: nil).settingsDefaults(shotPrefs).environment(navigation),
        size: NSSize(width: 640, height: 900),
        dark: dark, to: "\(out)/settings-screenshot-custom\(suffix).png")
      navigation.path = [SettingsSubpage.screenshotHistory.route]
      try snapshot(
        ScreenshotTab(shots: nil).settingsDefaults(shotPrefs).environment(navigation),
        size: NSSize(width: 640, height: 600),
        dark: dark, to: "\(out)/settings-screenshot-history\(suffix).png")
      // 2026-12-16 拍板 3：框选与截取子页（没授权辅助功能时「悬停时识别」下面出授权那一行）
      navigation.path = [SettingsSubpage.screenshotCapture.route]
      try snapshot(
        ScreenshotTab(shots: nil).settingsDefaults(shotPrefs).environment(navigation),
        size: NSSize(width: 640, height: 900),
        dark: dark, to: "\(out)/settings-screenshot-capture\(suffix).png")
      navigation.path = []
      try snapshot(
        ScreenshotTab(shots: nil, drawsAdvanced: true).settingsDefaults(shotPrefs)
          .environment(navigation),
        size: advanced, dark: dark, to: "\(out)/settings-screenshot-advanced\(suffix).png")
      try snapshot(
        RecordTab().settingsDefaults(shotPrefs), size: NSSize(width: 640, height: 760),
        dark: dark, to: "\(out)/settings-record-custom\(suffix).png")
      try snapshot(
        RecordTab(drawsAdvanced: true).settingsDefaults(shotPrefs), size: advanced, dark: dark,
        to: "\(out)/settings-record-advanced\(suffix).png")
      try snapshot(
        ClipboardTab(store: store, drawsAdvanced: true).settingsDefaults(shotPrefs),
        size: advanced,
        dark: dark, to: "\(out)/settings-clipboard-advanced\(suffix).png")
    }
    // 录制页的默认样子：没选过文件夹、30 fps、倒数 3 秒，录音来源麦克风、「按快捷键后立即开始录音」关。空的临时偏好域
    let recordSuite = TestDefaults.name("kitty-snapshot")
    let recordPrefs = try #require(UserDefaults(suiteName: recordSuite))
    defer { TestDefaults.remove(recordSuite) }
    for dark in [false, true] {
      try snapshot(
        RecordTab().settingsDefaults(recordPrefs), size: NSSize(width: 640, height: 760),
        dark: dark, to: "\(out)/settings-record-default\(dark ? "-dark" : "").png")
    }
    // 设置 › 刘海岛（PR #17）排过先后、关掉一个、不列提示；临时偏好域（功能关着的那几行变灰跟着本机的功能开关）
    let islandSuite = TestDefaults.name("kitty-snapshot")
    let islandPrefs = try #require(UserDefaults(suiteName: islandSuite))
    defer { TestDefaults.remove(islandSuite) }
    islandPrefs.set("noteCapture\nscreenshot", forKey: Prefs.islandActionOrder)
    islandPrefs.set("recognizeText", forKey: Prefs.islandActionsOff)
    islandPrefs.set(true, forKey: Prefs.islandShowsHistory)
    // 设置改版（S3）：外面一页、六个子页、「高级…」表单
    let islandNavigation = SettingsNavigation(defaults: nil)
    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      islandNavigation.path = []
      try snapshot(
        IslandTab().settingsDefaults(islandPrefs).environment(islandNavigation),
        size: NSSize(width: 640, height: 900), dark: dark,
        to: "\(out)/settings-island-custom\(suffix).png")
      for subpage in SettingsSubpage.allCases where subpage.page == .island {
        islandNavigation.path = [subpage.route]
        try snapshot(
          IslandTab().settingsDefaults(islandPrefs).environment(islandNavigation),
          size: NSSize(width: 640, height: 820), dark: dark,
          to: "\(out)/settings-\(subpage.rawValue.replacing(".", with: "-"))\(suffix).png")
      }
      islandNavigation.path = []
      // 滚到底（「活动」那几行）、窗口最矮时（设置窗最矮 460，去掉工具栏约 410）：预览还看不看得见
      try snapshot(
        IslandTab().settingsDefaults(islandPrefs).environment(islandNavigation),
        size: NSSize(width: 640, height: 600), dark: dark,
        to: "\(out)/settings-island-scrolled\(suffix).png"
      ) { Self.scrollToBottom($0) }
      try snapshot(
        IslandTab().settingsDefaults(islandPrefs).environment(islandNavigation),
        size: NSSize(width: 640, height: 410), dark: dark,
        to: "\(out)/settings-island-short\(suffix).png"
      ) { Self.scrollToBottom($0) }
      try snapshot(
        IslandTab(drawsAdvanced: true).settingsDefaults(islandPrefs),
        size: NSSize(width: 480, height: 480), dark: dark,
        to: "\(out)/settings-island-advanced\(suffix).png")
      // 没有刘海屏：最上面一组是「打开刘海岛」的快捷键（产品体检 A4；键读宿主的设置，没有默认键）
      try snapshot(
        IslandTab(notch: false).settingsDefaults(islandPrefs).environment(islandNavigation)
          .environment(HotKeyCenter()),
        size: NSSize(width: 640, height: 900), dark: dark,
        to: "\(out)/settings-island-nonotch\(suffix).png")
    }
    // 显示在主显示器、空闲时也显示（2026-12-14）：最上面一组那两行，开关不再灰着
    let mainSuite = "kitty-snapshot-\(UUID().uuidString)"
    let mainPrefs = try #require(UserDefaults(suiteName: mainSuite))
    defer { mainPrefs.removePersistentDomain(forName: mainSuite) }
    mainPrefs.set(Island.Display.main.rawValue, forKey: Prefs.islandDisplay)
    mainPrefs.set(true, forKey: Prefs.islandIdleNotch)
    islandNavigation.path = []
    for dark in [false, true] {
      try snapshot(
        IslandTab().settingsDefaults(mainPrefs).environment(islandNavigation),
        size: NSSize(width: 640, height: 900), dark: dark,
        to: "\(out)/settings-island-main\(dark ? "-dark" : "").png")
    }
    // 「音量和亮度」打开了、拦截却接不住（第五轮体检 U6）：建不起来、这一版系统认不出那两个字段，各一行橙字。
    // 状态是摆的（keyStatus），不建真的拦截；「没有辅助功能授权」那一行跟着本机测试宿主的真实授权
    islandPrefs.set(true, forKey: Prefs.islandKeyLevels)
    islandNavigation.path = [SettingsSubpage.islandLevels.route]
    for (name, status, dark) in [
      ("failed", MediaKeys.Status.failed, false), ("failed-dark", .failed, true),
      ("unreadable", .unreadable, false),
    ] {
      try snapshot(
        IslandTab(keyStatus: status).settingsDefaults(islandPrefs).environment(islandNavigation),
        size: NSSize(width: 640, height: 640), dark: dark,
        to: "\(out)/settings-island-keys-\(name).png")
    }
    islandNavigation.path = []
    // 设置 › 通用 › 高级…「菜单栏」（第 9 批 M1；设置改版挪进「高级…」）：显示、隐藏，各出深色；
    // 临时偏好域，不动用户的菜单栏图标
    let barSuite = TestDefaults.name("kitty-snapshot")
    let barPrefs = try #require(UserDefaults(suiteName: barSuite))
    defer { TestDefaults.remove(barSuite) }
    for (name, visible) in [("shown", true), ("hidden", false)] {
      barPrefs.set(visible, forKey: Prefs.statusItemVisible)
      for dark in [false, true] {
        try snapshot(
          GeneralTab(drawsAdvanced: true).settingsDefaults(barPrefs),
          size: NSSize(width: 480, height: 480), dark: dark,
          to: "\(out)/settings-general-advanced-\(name)\(dark ? "-dark" : "").png")
      }
    }
    // 设置 › 通用 › 权限 / 备份与导出导入两个子页（设置改版；权限的状态是本机真实的授权）；临时偏好域
    let permissionSuite = TestDefaults.name("kitty-snapshot")
    let permissionPrefs = try #require(UserDefaults(suiteName: permissionSuite))
    defer { TestDefaults.remove(permissionSuite) }
    let generalNavigation = SettingsNavigation(defaults: nil)
    for dark in [false, true] {
      for subpage in [SettingsSubpage.generalPermissions, .generalBackup] {
        generalNavigation.path = [subpage.route]
        try snapshot(
          GeneralTab(
            transfer: SettingsTransfer(services: services, clipboard: store, history: history)
          )
          .settingsDefaults(permissionPrefs).environment(generalNavigation),
          size: NSSize(width: 640, height: 640), dark: dark,
          to:
            "\(out)/settings-\(subpage.rawValue.replacing(".", with: "-"))\(dark ? "-dark" : "").png"
        )
      }
    }
    // 辅助功能那一行「只勾了几个 App」（27.3 起，2026-12-25）：两行说明放得下、不挤按钮
    for dark in [false, true] {
      try snapshot(
        Form {
          PermissionRow.accessibility(granted: false, short: true, limited: true)
          PermissionRow.accessibility(granted: false, short: true, limited: false)
        }.formStyle(.grouped), size: NSSize(width: 480, height: 200), dark: dark,
        to: "\(out)/permission-limited\(dark ? "-dark" : "").png")
    }
    try renderTransfer(out)
    // 菜单栏上的两种图标（浅色 / 深色菜单栏各一张，下面放大 5 倍）；彩色图的 @2x 位图另存原图
    for dark in [false, true] {
      try snapshot(
        StatusIconProbe(), size: NSSize(width: 420, height: 124), dark: dark,
        to: "\(out)/status-icons\(dark ? "-dark" : "").png")
    }
    // 资源目录里的图不是位图表示：经 TIFF 转一遍，取 @2x 那张
    let colorReps = NSBitmapImageRep.imageReps(
      with: try #require(StatusItem.colorIcon.tiffRepresentation))
    let colorRep = try #require(
      colorReps.compactMap { $0 as? NSBitmapImageRep }.max { $0.pixelsWide < $1.pixelsWide })
    try #require(colorRep.representation(using: .png, properties: [:]))
      .write(to: URL(filePath: "\(out)/status-icon-color@2x.png"))
    // 最小窗口（contentMinSize 700 × 460）下的通用页：外观缩略图、强调色两排放得下
    navigation.page = .general
    try snapshot(
      SettingsRoot(navigation: navigation, page: pages) { AnyView(EmptyView()) },
      size: NSSize(width: 700, height: 460), dark: false, to: "\(out)/settings-general-min.png")
    // 快捷键页（顶上分四类，先看文字与搜索），「划词翻译」那一行摆成正在录制（只改外观，不装按键监听）
    navigation.page = .hotkeys
    hotKeys.recording = .global(.selectionTranslate)
    for dark in [false, true] {
      try snapshot(
        SettingsRoot(navigation: navigation, page: pages) { AnyView(EmptyView()) },
        size: NSSize(width: 780, height: 2400), dark: dark,
        to: "\(out)/settings-hotkeys-recording\(dark ? "-dark" : "").png")
    }
    hotKeys.recording = nil
    // 功能页「快捷键 ›」点过来（产品体检 B5）：翻译那一节的节标题描一圈（focusedHotKeys 摆着，截图时不会被两秒后清掉）
    navigation.focusedHotKeys = .translate
    for dark in [false, true] {
      try snapshot(
        SettingsRoot(navigation: navigation, page: pages) { AnyView(EmptyView()) },
        size: NSSize(width: 780, height: 900), dark: dark,
        to: "\(out)/settings-hotkeys-focused\(dark ? "-dark" : "").png")
    }
    // 截图页点过来：先换到「截图与录制」那一类（连截图时的两组）
    navigation.focusedHotKeys = .screenshot
    try snapshot(
      SettingsRoot(navigation: navigation, page: pages) { AnyView(EmptyView()) },
      size: NSSize(width: 780, height: 1500), dark: false,
      to: "\(out)/settings-hotkeys-focused-capture.png")
    navigation.focusedHotKeys = nil
    // 剪贴板页拉长看到底：保留普通历史一行、默认粘贴为纯文本、排除的 App 列表（图标 + 名字，体检 A4 A5 A11）
    navigation.page = .clipboard
    for dark in [false, true] {
      try snapshot(
        SettingsRoot(navigation: navigation, page: pages) { AnyView(EmptyView()) },
        size: NSSize(width: 780, height: 1500), dark: dark,
        to: "\(out)/settings-clipboard-full\(dark ? "-dark" : "").png")
    }
    // 设置改版 S7：侧栏搜索时最上面「设置项」那一组（对上的行 + 下面一行写在哪一页）；选了一项之后那一行描一圈
    // （highlighted 摆着，截图时不会被两秒后清掉）
    navigation.page = .general
    for dark in [false, true] {
      try snapshot(
        SettingsRoot(navigation: navigation, page: pages, query: "显示") { AnyView(EmptyView()) },
        size: NSSize(width: 780, height: 600), dark: dark,
        to: "\(out)/settings-search-items\(dark ? "-dark" : "").png")
    }
    // 可发现性 S1 S2（2026-12-08）：issue 里用户的说法搜得到那一行（#74「原图」、「菜单栏图标」按顺序认）
    for query in ["原图", "菜单图标"] {
      try snapshot(
        SettingsRoot(navigation: navigation, page: pages, query: query) { AnyView(EmptyView()) },
        size: NSSize(width: 780, height: 600), dark: false,
        to: "\(out)/settings-search-words-\(query == "原图" ? "image" : "menubar").png")
    }
    navigation.page = .clipboard
    navigation.highlighted = .clipboardPasteOnClick
    for dark in [false, true] {
      try snapshot(
        SettingsRoot(navigation: navigation, page: pages) { AnyView(EmptyView()) },
        size: NSSize(width: 780, height: 900), dark: dark,
        to: "\(out)/settings-highlight\(dark ? "-dark" : "").png")
    }
    navigation.highlighted = nil
    // 侧栏选中是自绘的（SettingsWindow 文件头）：屏外窗口永远不是 key，上面那些都是后台的中性样子。这里用环境摆成
    // key，再把原生行强制成强调态（key 窗口里系统就这么标），看原生高亮确实没画、只剩自绘那块。
    // 跟随系统（本机「多色」= 品牌粉）和黄色（字换深色），深浅色各一张
    navigation.page = .clipboard
    for choice in [AccentChoice.system, .yellow] {
      Accent.shared.select(choice, persists: false)
      for dark in [false, true] {
        try snapshot(
          SettingsRoot(navigation: navigation, page: pages) { AnyView(EmptyView()) }
            .environment(\.controlActiveState, .key),
          size: NSSize(width: 780, height: 600), dark: dark,
          to: "\(out)/settings-sidebar-key-\(choice.rawValue)\(dark ? "-dark" : "").png",
          prepare: Self.emphasizeTableRows)
      }
    }
    Accent.shared.select(savedAccent, persists: false)
    // 设置 › 翻译 / 启动器的有序列表（N12）：整页拉长看到列表和「+ −」，外加一个详情页（不改用户的偏好和钥匙串）。
    // 网页搜索用临时的偏好域摆出各种状态：兜底、重复关键词（橙色）、网址 / 路径快捷链接、刚新建还没填的
    let suite = TestDefaults.name("kitty-snapshot")
    let engines = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    engines.set(
      SearchEngineDetail.encode(
        WebSearch.defaults.prefix(3) + [
          SearchEngine(
            id: "scholar", name: "Google 学术", keyword: "g",
            urlTemplate: "https://scholar.google.com/scholar?q={query}", enabled: false),
          SearchEngine(
            id: "docs", name: "Apple 开发文档", keyword: "doc",
            urlTemplate: "https://developer.apple.com/documentation", enabled: false),
          SearchEngine(
            id: "downloads", name: "下载", keyword: "", urlTemplate: "~/Downloads", enabled: false),
          SearchEngine(id: "new", name: "", keyword: "", urlTemplate: "https://", enabled: false),
        ]), forKey: Prefs.launcherWebSearchEngines)
    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      navigation.path = []
      try snapshot(
        TranslateTab(services: services, history: history, speaker: speaker)
          .environment(navigation),
        size: NSSize(width: 590, height: 1300), dark: dark,
        to: "\(out)/settings-translate-list\(suffix).png")
      // 设置改版：三个子页（翻译服务 2026-12-16 拍板 4 从外面挪进去）、「高级…」表单
      for subpage in [SettingsSubpage.translateServices, .translateLookup, .translateHistory] {
        navigation.path = [subpage.route]
        try snapshot(
          TranslateTab(services: services, history: history, speaker: speaker)
            .environment(navigation),
          size: NSSize(width: 590, height: subpage == .translateServices ? 1000 : 700), dark: dark,
          to: "\(out)/settings-\(subpage.rawValue.replacing(".", with: "-"))\(suffix).png")
      }
      navigation.path = []
      try snapshot(
        TranslateTab(services: services, history: history, speaker: speaker, drawsAdvanced: true)
          .environment(navigation),
        size: NSSize(width: 480, height: 480), dark: dark,
        to: "\(out)/settings-translate-advanced\(suffix).png")
      try snapshot(
        TranslateServiceDetail(store: services, id: TranslateService.Kind.deepl.rawValue),
        size: NSSize(width: 590, height: 460), dark: dark,
        to: "\(out)/settings-translate-detail\(suffix).png")
      // 大模型服务的「浮窗里的回答」（issue #35）：讲解打开、写了附加要求
      var explaining = TranslateService.zhipu
      explaining.explainsSentences = true
      explaining.extraPrompt = "术语保留英文；每个词多给一个例句"
      let explainStore = TranslateServiceStore(services: [explaining])
      try snapshot(
        TranslateServiceDetail(store: explainStore, id: explaining.id),
        size: NSSize(width: 590, height: 720), dark: dark,
        to: "\(out)/settings-translate-detail-explain\(suffix).png")
      // 附加请求参数（2026-12-28）：AI 服务的整页（填了一份对的）；写错时框下的红字
      var custom = TranslateService.newAI()
      custom.name = "DeepSeek"
      custom.model = "deepseek-chat"
      custom.baseURL = "https://api.deepseek.com"
      custom.extraBody = "{\n  \"temperature\": 0.3,\n  \"max_tokens\": 8000\n}"
      try snapshot(
        TranslateServiceDetail(store: TranslateServiceStore(services: [custom]), id: custom.id),
        size: NSSize(width: 590, height: 1120), dark: dark,
        to: "\(out)/settings-translate-detail-params\(suffix).png")
      for (name, stored, draft) in [
        ("empty", nil, ""), ("wrong", nil, "{\n  \"temperature\": \n}"),
        ("wrong-kept", "{\"top_p\": 0.5}", "{\"top_p\": 0.5, \"model\": \"x\"}"),
      ] as [(String, String?, String)] {
        try snapshot(
          Form { ExtraBodySection(stored: .constant(stored), draft: draft) }.formStyle(.grouped),
          size: NSSize(width: 590, height: 270), dark: dark,
          to: "\(out)/settings-translate-params-\(name)\(suffix).png")
      }
      // 哔哩哔哩 Index（2026-11-27）：三段模型、没有密钥那一节
      let index = TranslateService.builtin(.bilibili)
      try snapshot(
        TranslateServiceDetail(store: TranslateServiceStore(services: [index]), id: index.id),
        size: NSSize(width: 590, height: 620), dark: dark,
        to: "\(out)/settings-translate-detail-index\(suffix).png")
      // 系统翻译（2026-12-13）：离线的说明、「翻译语言」去系统设置下载
      let system = TranslateService.builtin(.apple)
      try snapshot(
        TranslateServiceDetail(store: TranslateServiceStore(services: [system]), id: system.id),
        size: NSSize(width: 590, height: 520), dark: dark,
        to: "\(out)/settings-translate-detail-apple\(suffix).png")
      // 阿里云翻译（2026-12-18）：去控制台开通、建 AccessKey 那一行，计费说明，两格密钥
      let aliyun = TranslateService.builtin(.aliyun)
      try snapshot(
        TranslateServiceDetail(store: TranslateServiceStore(services: [aliyun]), id: aliyun.id),
        size: NSSize(width: 590, height: 620), dark: dark,
        to: "\(out)/settings-translate-detail-aliyun\(suffix).png")
      try snapshot(
        LauncherTab().settingsDefaults(engines).environment(navigation),
        size: NSSize(width: 590, height: 1500),
        dark: dark, to: "\(out)/settings-launcher-list\(suffix).png")
      // 设置改版：脚本命令子页（没有脚本库：读不成的那几行不出）、「高级…」表单
      navigation.path = [SettingsSubpage.launcherScripts.route]
      try snapshot(
        LauncherTab().settingsDefaults(engines).environment(navigation),
        size: NSSize(width: 590, height: 900), dark: dark,
        to: "\(out)/settings-launcher-scripts-page\(suffix).png")
      navigation.path = []
      // 搜索范围子页（issue #107）：另加了三个文件夹、其中一块盘没连着；一个都没加的样子
      try snapshot(
        NavigationStack {
          FileScopePage(
            fixed: (
              ["/Volumes/资料盘", "/Volumes/Work Disk/Projects", "/Users/Shared/素材"],
              ["/", "/Volumes/资料盘"]
            ))
        }.environment(navigation),
        size: NSSize(width: 590, height: 420), dark: dark,
        to: "\(out)/settings-launcher-file-scope\(suffix).png")
      try snapshot(
        NavigationStack { FileScopePage(fixed: ([], ["/"])) }.environment(navigation),
        size: NSSize(width: 590, height: 320), dark: dark,
        to: "\(out)/settings-launcher-file-scope-empty\(suffix).png")
      try snapshot(
        LauncherTab(drawsAdvanced: true).settingsDefaults(engines).environment(navigation),
        size: NSSize(width: 480, height: 480), dark: dark,
        to: "\(out)/settings-launcher-advanced\(suffix).png")
      // 推进去的那一页（2026-11-07 从启动器页挪进来）
      try snapshot(
        NavigationStack { WebSearchPage() }.settingsDefaults(engines).environment(navigation),
        size: NSSize(width: 590, height: 760), dark: dark,
        to: "\(out)/settings-launcher-websearch\(suffix).png")
      try snapshot(
        NavigationStack { FeaturesPage() }, size: NSSize(width: 590, height: 900), dark: dark,
        to: "\(out)/settings-general-features\(suffix).png")
      try snapshot(
        SearchEngineDetail(id: "scholar").settingsDefaults(engines),
        size: NSSize(width: 590, height: 400), dark: dark,
        to: "\(out)/settings-launcher-detail\(suffix).png")
    }
    // 设置 › 翻译服务的 logo（第 13 批）：DeepSeek 按地址认、Kimi 按名字认（内置 logo），OpenCode 和「公司网关」是
    // 自动取的官网图标（注入假图：满版带底色的裁圆角、透明底的垫白底留 14%），本机模型没有图标（色块首字母）；旁边是
    // 内置的智谱（满版）和 DeepL（垫白底）对照尺寸、圆角和留白
    ServiceIcons.shared.remember(Self.fakeSiteIcon("O", background: .black), for: "opencode.ai")
    ServiceIcons.shared.remember(Self.fakeSiteIcon("G", background: nil), for: "example.com")
    let aiService = { (name: String, baseURL: String, model: String) -> TranslateService in
      var service = TranslateService.newAI()
      service.name = name
      service.baseURL = baseURL
      service.model = model
      service.isEnabled = true
      return service
    }
    let logoServices = TranslateServiceStore(services: [
      .zhipu, TranslateService.builtin(.deepl),
      aiService("DeepSeek", "https://api.deepseek.com", "deepseek-chat"),
      aiService("Kimi（公司代理）", "https://llm.corp-proxy.cn/v1", "kimi-k2"),
      aiService("OpenCode", "https://opencode.ai/zen/go", "qwen3-coder"),
      aiService("公司网关", "https://llm.example.com/v1", "gpt-oss-120b"),
      aiService("本机模型", "http://127.0.0.1:8000/v1", "qwen3"),
    ])
    for dark in [false, true] {
      try snapshot(
        TranslateTab(services: logoServices, history: history, speaker: speaker)
          .environment(navigation),
        size: NSSize(width: 590, height: 1720), dark: dark,
        to: "\(out)/settings-translate-logos\(dark ? "-dark" : "").png")
    }
    // 设置 › 启动器「浏览器书签与历史」（第 12 批）：只列装了的五家；Safari、Chrome 系统不让读（橙字 + 去授权 + 各自的路径，
    // 书签、历史两行都写）、Edge 没有文件（两行都写怎么才有）、Arc 读不了（权限位）、Firefox 书签读到（历史关着写它搜什么）。
    // 再看都读得到的「已读到 N 条」。系统不让读的错误造不出来，状态是摆的
    let browserSuite = TestDefaults.name("kitty-snapshot")
    let browserPrefs = try #require(UserDefaults(suiteName: browserSuite))
    defer { TestDefaults.remove(browserSuite) }
    browserPrefs.set("safari\nchrome\nedge\narc\nfirefox", forKey: Prefs.launcherBrowserBookmarks)
    browserPrefs.set("safari\nchrome\nedge", forKey: Prefs.launcherBrowserHistory)
    let staged: [String: Browsers.Status] = [
      "safari": .needsAccess, "chrome": .needsAccess, "arc": .unreadable,
    ]
    let denied = LauncherTab(
      bookmarkStatus: { staged[$0.id] ?? Bookmarks.status(of: $0) },
      historyStatus: {
        staged[$0.id] ?? BrowserHistory.shared.status(.init(browser: $0, kind: .history))
      })
    for dark in [false, true] {
      try snapshot(
        denied.settingsDefaults(browserPrefs).environment(navigation),
        size: NSSize(width: 590, height: 1000), dark: dark,
        to: "\(out)/settings-launcher-browsers\(dark ? "-dark" : "").png")
    }
    try snapshot(
      LauncherTab().settingsDefaults(browserPrefs).environment(navigation),
      size: NSSize(width: 590, height: 900), dark: false,
      to: "\(out)/settings-launcher-browsers-granted.png")
    // 快捷键速查表（N11）：默认大小的设置窗里 sheet 的尺寸（停在第一类、深色）；左栏每一类各出一张拉长的看全，
    // 搜索中（跨类列出对上的行）、什么都没搜到各一张
    let sheetHeight = ShortcutsButton.sheetHeight(available: 600 - 52)
    let sheetSize = NSSize(width: ShortcutsSheet.width, height: sheetHeight)
    for (name, dark) in [("shortcuts", false), ("shortcuts-dark", true)] {
      try snapshot(ShortcutsSheet(), size: sheetSize, dark: dark, to: "\(out)/\(name).png")
    }
    for page in ShortcutsSheet.sections(ShortcutsSheet.groups) {
      try snapshot(
        ShortcutsSheet(page: page), size: NSSize(width: ShortcutsSheet.width, height: 2400),
        dark: false, to: "\(out)/shortcuts-\(page.rawValue).png")
    }
    for (name, query) in [("shortcuts-search", "删除"), ("shortcuts-search-empty", "没有这种键")] {
      try snapshot(
        ShortcutsSheet(query: query), size: sheetSize, dark: false, to: "\(out)/\(name).png")
    }
    // 增强对比度（体检 B53）：速查表、通用页的发丝线 1 pt
    try snapshot(
      ShortcutsSheet().environment(\._colorSchemeContrast, .increased),
      size: sheetSize, dark: false,
      to: "\(out)/shortcuts-contrast.png")
    try snapshot(
      GeneralTab().environment(\._colorSchemeContrast, .increased),
      size: NSSize(width: 640, height: 560), dark: true,
      to: "\(out)/settings-general-contrast-dark.png")
    // 通用页的「提示」那一组（产品体检 D4，从刘海岛 › 高级 挪来）：整页够高才露得出来
    for dark in [false, true] {
      try snapshot(
        GeneralTab(), size: NSSize(width: 640, height: 900), dark: dark,
        to: "\(out)/settings-general-notices\(dark ? "-dark" : "").png")
    }
    // 欢迎引导（N14）：第一屏（全部功能）、第二屏「授权」（新装那两项；勾了访达右键、睡眠关蓝牙时四项，产品体检 A3）、
    // 第三屏「按一下试试」（两行已按过），各出深色
    for (name, screen, permissions) in [
      ("welcome", OnboardingView.Screen.welcome, [Permissions.Kind]?.none),
      ("permissions", .permissions, [.accessibility, .screenRecording]),
      (
        "permissions-plugins", .permissions,
        [.accessibility, .screenRecording, .bluetooth, .finderExtension]
      ),
      ("try", .tryIt, nil),
    ] {
      for dark in [false, true] {
        // 高至少 520、放不下时跟着内容长（第五轮体检 U3④）：按内容量
        let view = OnboardingView(
          center: hotKeys, firstRun: true, screen: screen, tried: [.clipboard, .screenshot],
          permissions: permissions)
        let height = max(
          OnboardingView.size.height, NSHostingView(rootView: view).fittingSize.height)
        try snapshot(
          view, size: NSSize(width: OnboardingView.size.width, height: height), dark: dark,
          to: "\(out)/onboarding-\(name)\(dark ? "-dark" : "").png")
      }
    }
    try renderSelection(out)
    // 常驻缩略图：存过（文件夹角标）、悬停（拷贝 / 存储 + 四角圆钮）
    let shot = try ScreenshotTests.render(["The quick brown fox", "敏捷的棕色狐狸"])
    for (name, badge, hovered) in [
      ("shelf", FlyCard.Badge.saved(URL(filePath: "/Users/me/Desktop/a.png")), false),
      ("shelf-hover", .saved(URL(filePath: "/Users/me/Desktop/a.png")), true),
    ] {
      let card = ShelfCard(
        image: shot, scale: 2, source: CGRect(x: 0, y: 0, width: 600, height: 120),
        rect: CGRect(x: 0, y: 0, width: 200, height: 40 * 2), badge: badge, screen: nil,
        panel: NSPanel(), shelf: ShotShelf())
      card.isHovered = hovered
      try snapshot(
        ShelfCardView(card: card),
        size: NSSize(width: 200 + ShotShelf.margin * 2, height: 80 + ShotShelf.margin * 2),
        dark: false, to: "\(out)/\(name).png")
    }
    try renderScrollCapture(out)
    try renderShotHistory(out)
    try await renderLauncher(out)
    // 刘海岛：刘海屏的下巴（成功 / 进行中）、无刘海屏的胶囊（取色色块 / 错误）
    let notch = Island.Geometry.notch(width: 200, height: 32)
    let islands: [(String, Island.Content, Island.Geometry)] = [
      (
        "island-copied",
        .init(
          title: "已复制", detail: "https://example.com/kitty-tools", tone: .success,
          symbol: "checkmark.circle.fill", leading: .tone), notch
      ),
      (
        "island-progress",
        .init(
          title: "翻译中…", detail: "再按一次快捷键取消", tone: .progress,
          symbol: "character.bubble.fill", leading: .tone), notch
      ),
      // 录音第 6 批：录系统声音停下后导出 m4a 超过 1 s 的进度
      (
        "island-audio-export",
        .init(
          title: "正在存储录音…", detail: nil, tone: .progress, symbol: "waveform.circle.fill",
          leading: .tone), notch
      ),
      // 录屏录音第 7 批：视频卡「转成 GIF」的进度（超过 60 s 的说只转前 60 秒）；第二轮体检 R3：后面带百分比
      (
        "island-gif-progress",
        .init(
          title: "正在转成 GIF…", detail: "\(ShelfCard.progressDetail(37, note: "只转前 60 秒"))",
          tone: .progress, symbol: ShelfCard.gifIslandSymbol, leading: .tone, fraction: 0.37),
        notch
      ),
      // 更新包下载（2026-10-13）：知道下了多少，标题后面多一条细进度条（上面转 GIF、压缩的两张同样）；无刘海屏的胶囊再出一张
      (
        "island-update-progress",
        .init(
          title: Updater.installingTitle("0.5.0"), detail: "\(Updater.installingDetail(0.42))",
          tone: .progress, symbol: "arrow.down.circle.fill", leading: .tone, fraction: 0.42), notch
      ),
      (
        "island-update-progress-capsule",
        .init(
          title: Updater.installingTitle("0.5.0"), detail: "\(Updater.installingDetail(1))",
          tone: .progress, symbol: "arrow.down.circle.fill", leading: .tone, fraction: 1),
        .capsule(menuBar: 24)
      ),
      // 第二轮体检 R1：视频卡「压缩」的进度；R3：识字慢的时候先出「识别中」
      (
        "island-compress-progress",
        .init(
          title: "正在压缩…", detail: "\(ShelfCard.progressDetail(37))", tone: .progress,
          symbol: ShelfCard.compressIslandSymbol, leading: .tone, fraction: 0.37), notch
      ),
      (
        "island-recognizing",
        .init(
          title: "识别中…", detail: nil, tone: .progress, symbol: "ellipsis.circle.fill",
          leading: .tone), notch
      ),
      (
        "island-color",
        .init(
          title: "已复制色值", detail: "#3478F6", tone: .success, symbol: "checkmark.circle.fill",
          leading: .color(.systemBlue)), .capsule(menuBar: 24)
      ),
      (
        "island-error",
        .init(
          title: "翻译失败", detail: "网络超时，请重试", tone: .error,
          symbol: "exclamationmark.circle.fill", leading: .tone), .capsule(menuBar: 24)
      ),
      // 视觉对齐第 3 批：没有圆底变体的符号由岛垫语气色圆（成功 = 绿底白符号）、警告默认的橙三角、
      // 警告 + 宽的裸符号（键盘缩进橙圆里，不出圆）
      (
        "island-bare",
        .init(
          title: "已存为片段", detail: "git rebase -i HEAD~3", tone: .success,
          symbol: "text.badge.star", leading: .tone), notch
      ),
      (
        "island-warning",
        .init(
          title: "已复制到剪贴板", detail: "授权辅助功能后才能直接粘贴", tone: .warning,
          symbol: "exclamationmark.triangle.fill", leading: .tone), notch
      ),
      (
        "island-warning-bare",
        .init(
          title: "有 2 个快捷键没注册上", detail: "到 设置 › 快捷键 里看原因、换一个组合", tone: .warning,
          symbol: "keyboard", leading: .tone), .capsule(menuBar: 24)
      ),
    ]
    for (name, content, geometry) in islands {
      try snapshot(
        IslandView(island: Island(showing: content, geometry: geometry)),
        size: geometry.windowSize, dark: false, to: "\(out)/\(name).png")
    }
    // 能交互（2026-10-26）：带按钮的收着时主按钮露在行尾；悬停后长成卡片——完整详情最多 4 行，按钮在第一行（主按钮白底、
    // 在 × 左边）。长错误、两个按钮、没按钮只有 ×、无刘海屏的卡片各一张
    let longError =
      "服务器返回 429：请求太频繁，请稍后再试。智谱 glm-4-flash 已经重试过 2 次，还是不行的话可以到 设置 › 翻译 里换一个服务，或者填上自己的密钥。"
    let interactive: [(String, Island.Content, Island.Geometry, [String], Bool)] = [
      (
        "island-action",
        .init(
          title: "已删除 3 条", detail: "剪贴板历史", tone: .info, symbol: "trash.circle.fill",
          leading: .tone), notch, ["撤销"], false
      ),
      (
        "island-expanded-error",
        .init(
          title: "翻译失败", detail: "\(longError)", tone: .error,
          symbol: "exclamationmark.circle.fill", leading: .tone), notch, ["重试"], true
      ),
      (
        "island-expanded-saved",
        .init(
          title: "已保存", detail: "截屏 2026-10-26 14.32.08.png", tone: .success,
          symbol: "checkmark.circle.fill", leading: .color(.systemTeal)), notch,
        ["在访达中显示", "打开"], true
      ),
      (
        "island-expanded-bare",
        .init(
          title: "已复制", detail: "https://example.com/kitty-tools", tone: .success,
          symbol: "checkmark.circle.fill", leading: .tone), notch, [], true
      ),
      (
        "island-expanded-capsule",
        .init(
          title: "需要「屏幕录制」授权", detail: "截图翻译要用", tone: .warning,
          symbol: "exclamationmark.triangle.fill", leading: .tone), .capsule(menuBar: 24),
        ["重新打开本 App"], true
      ),
    ]
    // 识字慢、磁盘快满（2026-11-26）：系统清掉了编好的模型，挂着说明和「打开储存空间」，收着 / 悬停展开各一张
    let rebuildNote = String(
      localized: "磁盘快满了，系统清掉了编好的识字模型，正在重新准备，要等半分钟左右；腾出磁盘空间后就不用等")
    let rebuilding = [false, true].map { expanded in
      (
        expanded ? "island-rebuilding-expanded" : "island-rebuilding",
        Island.Content(
          title: "正在准备识字模型…", detail: "\(rebuildNote) · 已等 \(12) 秒", tone: .progress,
          symbol: "text.viewfinder", leading: .tone), notch, ["打开储存空间"], expanded
      )
    }
    for (name, content, geometry, titles, expanded) in interactive + rebuilding {
      let island = Island(
        showing: content, geometry: geometry,
        actions: titles.map { Island.Action(Self.key($0)) {} },
        expanded: expanded)
      try snapshot(
        IslandView(island: island), size: geometry.windowSize, dark: false, to: "\(out)/\(name).png"
      )
    }
    // 双指往上推着（手感 G2）：展开的卡片推了 45%——形体往刘海里缩了快一半、内容淡、糊、往上缩；推到 0 就是上面那张
    for (name, amount) in [("island-pull-45", 0.45), ("island-pull-80", 0.8)] {
      let (_, content, geometry, titles, _) = interactive[2]
      let island = Island(
        showing: content, geometry: geometry,
        actions: titles.map { Island.Action(Self.key($0)) {} }, expanded: true)
      island.pull = amount
      try snapshot(
        IslandView(island: island), size: geometry.windowSize, dark: false, to: "\(out)/\(name).png"
      )
    }
    // 按「打开刘海岛」时键盘交给提示上的按钮（第五轮体检 A2）：展开成卡片，选中的按钮外面一圈强调色。主按钮（打开）在最右、
    // 按 ← 选到它左边的「在访达中显示」；只有一个按钮的「撤销」选中主按钮；没有刘海的屏上同样
    // （第几条 interactive：0 是「已删除 3 条 · 撤销」，2 是「已保存 · 在访达中显示 / 打开」）
    let keyboard: [(String, Int, Int, Island.Geometry)] = [
      ("island-keyboard-buttons", 2, 1, notch), ("island-keyboard-primary", 0, 0, notch),
      ("island-keyboard-capsule", 2, 1, .capsule(menuBar: 24)),
    ]
    for (name, row, selection, geometry) in keyboard {
      let (_, content, _, titles, _) = interactive[row]
      let island = Island(
        showing: content, geometry: geometry,
        actions: titles.map { Island.Action(Self.key($0)) {} }, expanded: true,
        buttonSelection: selection)
      try snapshot(
        IslandView(island: island), size: geometry.windowSize, dark: false, to: "\(out)/\(name).png"
      )
    }
    // 那一张（点刘海 / 快捷键叫出来，2026-10-26）：一排快捷动作 + 最近的提示（带打开类按钮的、截图缩略图前导、错误）；
    // 无刘海屏上是圆角卡片、还没有提示时的空样子；指针停在刘海上时鼓起一点
    let quick = HotKeyAction.islandShortcuts.map {
      Island.Action($0.titleResource, symbol: $0.symbol) {}
    }
    let records = [
      Island.Record(
        content: .init(
          title: "已保存到「桌面」", detail: "截屏 2026-10-26 14.32.08.png", tone: .success,
          symbol: "checkmark.circle.fill", leading: .color(.systemTeal)),
        actions: [.reveal(URL(filePath: "/tmp/a.png"))], at: .now.addingTimeInterval(-40)),
      Island.Record(
        content: .init(
          title: "已复制", detail: "https://example.com/kitty-tools", tone: .success,
          symbol: "checkmark.circle.fill", leading: .tone), actions: [],
        at: .now.addingTimeInterval(-300)),
      Island.Record(
        content: .init(
          title: "翻译失败", detail: "\(longError)", tone: .error,
          symbol: "exclamationmark.circle.fill",
          leading: .tone), actions: [], at: .now.addingTimeInterval(-1500)),
      Island.Record(
        content: .init(
          title: "需要「屏幕录制」授权", detail: "截图翻译要用", tone: .warning,
          symbol: "exclamationmark.triangle.fill", leading: .tone),
        actions: [.settings(for: .screenRecording)], at: .now.addingTimeInterval(-4000)),
    ]
    // 用快捷键叫出、←→ 选到第 2 个快捷动作（第四轮体检 U9）
    let boards: [(String, Island.Geometry, [Island.Record], Int?)] = [
      ("island-board", notch, records, nil),
      ("island-board-capsule", .capsule(menuBar: 24), records, nil),
      ("island-board-empty", notch, [], nil), ("island-board-keyboard", notch, records, 1),
    ]
    for (name, geometry, list, selection) in boards {
      let island = Island(
        showing: nil, geometry: geometry, board: list, quickActions: quick,
        boardSelection: selection)
      try snapshot(
        IslandView(island: island), size: geometry.windowSize, dark: false,
        to: "\(out)/\(name).png")
    }
    // 两指往下推着开（2026-12-10）：推到一半——形体从鼓起的样子长开到一半、内容刚开始亮（推够 55% 之前还看不见）
    if case .notch(let width, let height) = notch {
      for (name, amount) in [("island-pull-open-50", 0.5), ("island-pull-open-25", 0.25)] {
        let island = Island(showing: nil, geometry: notch, board: records, quickActions: quick)
        let peek = CGSize(
          width: width + Island.peekGrow.width * 2, height: height + Island.peekGrow.height)
        island.pullRest = IslandGeometry(
          frame: CGRect(
            x: (Island.canvasWidth - peek.width) / 2, y: 0, width: peek.width, height: peek.height),
          ear: 10, bottom: 13,
          floor: IslandGeometry.tucked(notchWidth: width, notchHeight: height),
          contentTop: height, capsule: false)
        island.pull = amount
        try snapshot(
          IslandView(island: island), size: notch.windowSize, dark: false,
          to: "\(out)/\(name).png")
      }
    }
    // 设置 › 刘海岛 里不列最近的提示（PR #17）：只有快捷动作；快捷动作也都关了就一句话
    for (name, actions) in [("island-board-no-history", quick), ("island-board-nothing", [])] {
      let island = Island(
        showing: nil, geometry: notch, board: records, quickActions: actions, showsHistory: false)
      try snapshot(
        IslandView(island: island), size: notch.windowSize, dark: false, to: "\(out)/\(name).png")
    }
    // 那一张上的月历（设置里打开时）：有今天的日程 / 没有日程 / 没有「日历」授权、同时列着最近的提示。日子定死
    do {
      let day = try #require(
        Calendar.current.date(from: DateComponents(year: 2026, month: 11, day: 14, hour: 9)))
      let busy = Island.Agenda(
        items: [
          Island.AgendaItem(id: "1", title: "周会", time: "10:30"),
          Island.AgendaItem(id: "2", title: "和供应商对一下第四季度的排期和报价", time: "14:00"),
          Island.AgendaItem(id: "3", title: "牙医", time: "18:30"),
        ], more: 2)
      let cases: [(String, Island.Agenda?, Bool)] = [
        ("island-board-calendar", busy, false),
        ("island-board-calendar-empty", Island.Agenda(items: []), false),
        ("island-board-calendar-history", nil, true),
        // 第 5 批：日历的颜色 + 月历上有日程的日子
        (
          "island-board-calendar-colors",
          Island.Agenda(
            items: [
              Island.AgendaItem(
                id: "1", title: "周会", time: "10:30",
                color: CGColor(red: 0.2, green: 0.5, blue: 1, alpha: 1)),
              Island.AgendaItem(
                id: "3", title: "牙医", time: "18:30",
                color: CGColor(red: 1, green: 0.6, blue: 0, alpha: 1)),
            ], busy: [3, 5, 14, 20, 21, 27]), false
        ),
      ]
      for (name, agenda, history) in cases {
        let island = Island(
          showing: nil, geometry: notch, board: records, quickActions: quick,
          showsHistory: history, calendarDay: day, agenda: agenda)
        try snapshot(
          IslandView(island: island), size: notch.windowSize, dark: false,
          to: "\(out)/\(name).png")
      }
    }
    try snapshot(
      IslandView(island: Island(showing: nil, geometry: notch, peeking: true)),
      size: notch.windowSize, dark: false, to: "\(out)/island-peek.png")
    // 活动（刘海岛扩展 B1–B3）：耳朵上的录屏计时、长任务一圈进度、指针停在耳朵上鼓起、点耳朵展开的卡片
    let recording = Island.Activity(
      id: "record", kind: .record, title: "录屏中", symbol: "record.circle.fill", tone: .error,
      trailing: .elapsed(since: .now.addingTimeInterval(-42)),
      actions: [Island.Action("停止") {}, Island.Action("暂停") {}])
    let compressing = Island.Activity(
      id: "compress", kind: .progress, title: "正在压缩", detail: "录屏 2026-11-13 14.32.08.mov",
      symbol: "film", trailing: .fraction(0.37), actions: [Island.Action("停止") {}])
    let wingStates: [(String, [Island.Activity], Bool)] = [
      ("island-wings-record", [recording], false), ("island-wings-progress", [compressing], false),
      ("island-wings-peek", [recording, compressing], true),
    ]
    for (name, list, peeking) in wingStates {
      try snapshot(
        IslandView(
          island: Island(showing: nil, geometry: notch, peeking: peeking, activities: list)),
        size: notch.windowSize, dark: false, to: "\(out)/\(name).png")
    }
    let card = Island(showing: nil, geometry: notch, activities: [recording, compressing])
    card.tapped()
    try snapshot(
      IslandView(island: card), size: notch.windowSize, dark: false,
      to: "\(out)/island-wings-card.png")
    // 保持唤醒手动开的那一段（刘海岛完善 D1）：左耳杯子、右耳倒数；点开的卡片上「停止」
    // 一小时以上耳朵上写「N小时」（2026-11-16）：「1小时」「15小时」（12 pt 放不下、缩到 10）、一小时以内照旧按秒倒数
    let awake = KeepAwake.activity(until: .now.addingTimeInterval(3600), display: true) {}
    for (name, seconds) in [("", 3600.0), ("-long", 15 * 3600.0), ("-minutes", 42 * 60.0)] {
      let shown = KeepAwake.activity(until: .now.addingTimeInterval(seconds), display: true) {}
      try snapshot(
        IslandView(island: Island(showing: nil, geometry: notch, activities: [shown])),
        size: notch.windowSize, dark: false, to: "\(out)/island-wings-awake\(name).png")
    }
    let awakeCard = Island(showing: nil, geometry: notch, activities: [awake])
    awakeCard.tapped()
    try snapshot(
      IslandView(island: awakeCard), size: notch.windowSize, dark: false,
      to: "\(out)/island-wings-awake-card.png")
    // 正在播放（刘海岛扩展第 2 期）：耳朵上的封面 + 跳动条（在播 / 暂停）、点耳朵的播放卡片（有封面 / 没有封面也没有 App 图标）、
    // 封面是画出来的一块渐变，不读用户的东西
    let cover = NSImage(size: NSSize(width: 256, height: 256), flipped: false) { rect in
      NSGradient(colors: [.systemPink, .systemOrange])?.draw(in: rect, angle: 45)
      return true
    }
    func media(
      playing: Bool, artwork: NSImage?, canSeek: Bool = true, canSkip: Bool = true,
      modes: Bool = false
    ) -> Island.Activity {
      let snapshot = NowPlayingSnapshot(
        bundleID: "com.apple.Music", parentBundleID: nil, appName: "音乐",
        title: "Right Now (Na Na Na)", artist: "Akon", album: "Freedom", duration: 240,
        elapsed: 84, timestamp: .now, rate: playing ? 1 : 0, isPlaying: playing,
        canPrevious: canSkip, canNext: canSkip && playing, canSeek: canSeek,
        shuffle: modes ? 3 : nil, repeatMode: modes ? 1 : nil,
        artworkID: artwork == nil ? nil : "a", artwork: nil)
      return Island.Activity(
        id: NowPlaying.activityID, kind: .media, title: snapshot.title, detail: snapshot.artist,
        symbol: "music.note",
        media: Island.Media(
          snapshot: snapshot, artwork: artwork, tint: artwork.flatMap(ArtworkTint.color(of:)),
          appIcon: nil, send: { _ in }, seek: { _ in }, open: {}))
    }
    for (name, playing) in [("island-wings-media", true), ("island-wings-media-paused", false)] {
      try snapshot(
        IslandView(
          island: Island(
            showing: nil, geometry: notch, activities: [media(playing: playing, artwork: cover)])),
        size: notch.windowSize, dark: false, to: "\(out)/\(name).png")
    }
    // 同时露两件（2026-12-30）：第二件在左耳外面另占一格；最要紧的那件右耳空着时在右耳
    let source = NSWorkspace.shared.icon(forFile: "/System/Applications/Mail.app")
    var external = Island.Activity(
      id: "x", kind: .external, title: "部署", symbol: "terminal.fill", trailing: .fraction(0.6))
    external.icon = source
    let forever = KeepAwake.activity(until: nil, display: false) {}
    let playing = media(playing: true, artwork: cover)
    let pairs: [(String, [Island.Activity], Bool)] = [
      ("record-media", [recording, playing], false), ("peek", [recording, playing], true),
      ("record-progress", [recording, compressing], false),
      ("progress-external", [compressing, external], false),
      ("awake-media", [forever, playing], false), ("awake-external", [forever, external], false),
    ]
    for (name, list, peeking) in pairs {
      try snapshot(
        IslandView(
          island: Island(showing: nil, geometry: notch, peeking: peeking, activities: list)),
        size: notch.windowSize, dark: false, to: "\(out)/island-two-\(name).png")
    }
    // 开着专注模式时一直挂在刘海上（2026-11-18）：左耳模式的符号，点开是卡片
    do {
      let dnd = SystemFocus.Mode(
        id: "com.apple.donotdisturb.mode.default", name: "Do Not Disturb", symbol: "moon.fill",
        tint: "systemIndigoColor")
      try snapshot(
        IslandView(
          island: Island(showing: nil, geometry: notch, activities: [SystemFocus.activity(dnd)])),
        size: notch.windowSize, dark: false, to: "\(out)/island-wings-focus.png")
      let island = Island(showing: nil, geometry: notch, activities: [SystemFocus.activity(dnd)])
      island.tapped()
      try snapshot(
        IslandView(island: island), size: notch.windowSize, dark: false,
        to: "\(out)/island-focus-card.png")
    }
    // 专注模式开着、打开了「跳动条换成专注模式的图标」：右耳画模式的符号（2026-11-17 第 2 批）
    do {
      let island = Island(
        showing: nil, geometry: notch, activities: [media(playing: true, artwork: cover)])
      island.focusMark = Island.FocusMark(symbol: "moon.fill", tint: .systemIndigo)
      try snapshot(
        IslandView(island: island), size: notch.windowSize, dark: false,
        to: "\(out)/island-wings-media-focus.png")
    }
    for (name, art) in [("island-media-card", cover), ("island-media-card-bare", nil)] {
      let island = Island(
        showing: nil, geometry: notch, activities: [media(playing: art != nil, artwork: art)])
      island.tapped()
      try snapshot(
        IslandView(island: island), size: notch.windowSize, dark: false, to: "\(out)/\(name).png")
    }
    // 按音量键 / 亮度键时的那一行：音量 62%、静音、亮度 30%
    // 第 7 批：描一圈细边（深色底上看）
    do {
      let island = Island(showing: nil, geometry: notch)
      island.outlined = true
      island.showLevel(Island.Level(kind: .volume, fraction: 0.625))
      try snapshot(
        IslandView(island: island), size: notch.windowSize, dark: true,
        to: "\(out)/island-level-outlined.png")
    }
    // 第 4 批：细条用强调色 + 旁边写百分比
    do {
      let island = Island(showing: nil, geometry: notch)
      island.levelAccent = true
      island.levelPercent = true
      island.showLevel(Island.Level(kind: .volume, fraction: 0.625))
      try snapshot(
        IslandView(island: island), size: notch.windowSize, dark: false,
        to: "\(out)/island-level-volume-options.png")
    }
    // issue #64：到 100% 时旁边的百分比整个放得下（原来被截成「10…」）；音量、亮度，浅深都出
    for (name, kind) in [("volume", Island.Level.Kind.volume), ("brightness", .brightness)] {
      for dark in [false, true] {
        let island = Island(showing: nil, geometry: notch)
        island.levelPercent = true
        island.showLevel(Island.Level(kind: kind, fraction: 1))
        try snapshot(
          IslandView(island: island), size: notch.windowSize, dark: dark,
          to: "\(out)/island-level-full-\(name)\(dark ? "-dark" : "").png")
      }
    }
    for (name, level) in [
      ("island-level-volume", Island.Level(kind: .volume, fraction: 0.625)),
      ("island-level-muted", Island.Level(kind: .volume, fraction: 0.625, muted: true)),
      ("island-level-brightness", Island.Level(kind: .brightness, fraction: 0.3125)),
      // 耳机连上：电量还没读到、读到了、快没电
      (
        "island-level-device-pending",
        Island.Level(kind: .device, fraction: -1, label: "AirPods Pro", glyph: "airpodspro")
      ),
      (
        "island-level-device",
        Island.Level(kind: .device, fraction: 0.85, label: "AirPods Pro", glyph: "airpodspro")
      ),
      (
        "island-level-device-low",
        Island.Level(
          kind: .device, fraction: 0.15, label: "WH-1000XM5", glyph: "headphones", tone: .low)
      ),
      // 电源：充电中、拔掉、电量低
      ("island-level-power", SystemNotices.powerLevel(plugged: true, percent: 99, low: false)),
      (
        "island-level-power-unplugged",
        SystemNotices.powerLevel(plugged: false, percent: 64, low: false)
      ),
      ("island-level-power-low", SystemNotices.powerLevel(plugged: false, percent: 9, low: true)),
      // 系统专注模式（SystemFocus，2026-11-17）：勿扰打开、自己建的「午睡」关掉、名字长的（每侧照名字加宽）
      (
        "island-level-focus",
        SystemFocus.level(
          SystemFocus.Mode(
            id: "com.apple.donotdisturb.mode.default", name: "Do Not Disturb", symbol: "moon.fill",
            tint: "systemIndigoColor"), on: true)
      ),
      (
        "island-level-focus-off",
        SystemFocus.level(
          SystemFocus.Mode(
            id: "com.apple.donotdisturb.mode.headphones", name: "午睡", symbol: "headphones",
            tint: "systemOrangeColor"), on: false)
      ),
      (
        "island-level-focus-long",
        SystemFocus.level(
          SystemFocus.Mode(
            id: "x", name: "写周报的时候不要打扰", symbol: "pencil", tint: "systemTealColor"),
          on: true)
      ),
      // 低电量模式打开（同专注模式那种开 / 关，2026-11-17 第 3 批）
      ("island-level-lowpower", SystemNotices.lowPowerLevel(on: true)),
      // 第 4 批：电量低时写还能用多久
      (
        "island-level-power-minutes",
        SystemNotices.powerLevel(plugged: false, percent: 9, low: true, minutes: 25)
      ),
    ] {
      let island = Island(showing: nil, geometry: notch)
      island.showLevel(level)
      try snapshot(
        IslandView(island: island), size: notch.windowSize, dark: false,
        to: "\(out)/\(name).png")
    }
    // 没有刘海的屏上还是一行（符号 · 细条 · 百分比）
    do {
      let capsule = Island.Geometry.capsule(menuBar: 24)
      let island = Island(showing: nil, geometry: capsule)
      island.showLevel(Island.Level(kind: .volume, fraction: 0.625))
      try snapshot(
        IslandView(island: island), size: capsule.windowSize, dark: false,
        to: "\(out)/island-level-capsule.png")
      let full = Island(showing: nil, geometry: capsule)
      full.showLevel(Island.Level(kind: .volume, fraction: 1))
      try snapshot(
        IslandView(island: full), size: capsule.windowSize, dark: false,
        to: "\(out)/island-level-full-capsule.png")
      let device = Island(showing: nil, geometry: capsule)
      device.showLevel(
        Island.Level(kind: .device, fraction: 0.85, label: "AirPods Pro", glyph: "airpodspro"))
      try snapshot(
        IslandView(island: device), size: capsule.windowSize, dark: false,
        to: "\(out)/island-level-device-capsule.png")
      let focus = Island(showing: nil, geometry: capsule)
      focus.showLevel(
        SystemFocus.level(
          SystemFocus.Mode(
            id: "com.apple.focus.work", name: "Work", symbol: "person.lanyardcard.fill",
            tint: "systemCyanColor"), on: true))
      try snapshot(
        IslandView(island: focus), size: capsule.windowSize, dark: false,
        to: "\(out)/island-level-focus-capsule.png")
    }
    // 下一个日程：开始前 10 分钟挂在耳朵上倒数；点开是标题、时间地点、加入会议 / 打开日历
    do {
      let start = Date.now.addingTimeInterval(8 * 60 + 2)
      let event = NextEvent.activity(
        NextEvent.Entry(
          id: "e", title: "周会", start: start, end: start.addingTimeInterval(1800),
          location: "会议室 A", url: URL(string: "https://zoom.us/j/1")),
        join: { _ in }, openCalendar: {})
      try snapshot(
        IslandView(island: Island(showing: nil, geometry: notch, activities: [event])),
        size: notch.windowSize, dark: false, to: "\(out)/island-wings-event.png")
      let island = Island(showing: nil, geometry: notch, activities: [event])
      island.tapped()
      try snapshot(
        IslandView(island: island), size: notch.windowSize, dark: false,
        to: "\(out)/island-event-card.png")
    }
    // 提醒的倒数（2026-11-17 拍板 C1–C5）：10 分钟以上只到分钟、最后 10 分钟走秒、最后 1 分钟强调色、设了图标的左耳画它
    do {
      // busts：要垫浅底的深色表情，App 是浅色时也要垫上（评审）
      let cases: [(String, TimeInterval, String?)] = [
        ("minutes", 42 * 60 - 3, nil), ("ticking", 9 * 60 + 42, nil), ("closing", 42, nil),
        ("emoji", 42 * 60 - 3, "sleeping-face"), ("emoji-plated", 42 * 60 - 3, "busts"),
      ]
      for (name, left, emoji) in cases {
        let countdown = Island.Activity(
          id: "reminder", kind: .reminder, title: "喝水", symbol: "alarm.fill",
          trailing: .countdown(to: .now.addingTimeInterval(left)), emoji: emoji)
        try snapshot(
          IslandView(island: Island(showing: nil, geometry: notch, activities: [countdown])),
          size: notch.windowSize, dark: false, to: "\(out)/island-wings-reminder-\(name).png")
      }
    }
    // 专注模式里压着的提醒（2026-11-17 拍板 B3）：左耳闹钟、右耳几条（强调色）；点开是卡片
    do {
      let held = Island.Activity(
        id: ReminderCenter.heldActivity, kind: .heldReminder, title: "喝水 · 交周报",
        symbol: "alarm.fill", trailing: .text("2"),
        actions: [Island.Action("知道了") {}, Island.Action("稍后 5 分钟") {}], tintsReading: true)
      try snapshot(
        IslandView(island: Island(showing: nil, geometry: notch, activities: [held])),
        size: notch.windowSize, dark: false, to: "\(out)/island-wings-reminder-held.png")
      let card = Island(showing: nil, geometry: notch, activities: [held])
      card.tapped()
      try snapshot(
        IslandView(island: card), size: notch.windowSize, dark: false,
        to: "\(out)/island-wings-reminder-held-card.png")
    }
    // 换歌的一瞥：耳朵不动，下面垂一行居中的「♪ 歌名 · 艺人」
    do {
      let island = Island(
        showing: nil, geometry: notch, activities: [media(playing: true, artwork: cover)])
      island.glance(
        NowPlaying.activityID, title: "Right Now (Na Na Na)", detail: "Akon", symbol: "music.note",
        leading: .thumbnail(cover))
      try snapshot(
        IslandView(island: island), size: notch.windowSize, dark: false,
        to: "\(out)/island-media-glance.png")
    }
    // 指针停在耳朵上：右耳的跳动条换成暂停符号
    try snapshot(
      IslandView(
        island: Island(
          showing: nil, geometry: notch, peeking: true,
          activities: [media(playing: true, artwork: cover)])),
      size: notch.windowSize, dark: false, to: "\(out)/island-wings-media-peek.png")
    // 双指往右滑（上一首）：岛往左伸出一截，里面一个箭头
    do {
      var previous = media(playing: true, artwork: cover)
      previous.media?.snapshot.canPrevious = true
      let island = Island(showing: nil, geometry: notch, peeking: true, activities: [previous])
      island.swipeTrack(forward: false)
      try snapshot(
        IslandView(island: island), size: notch.windowSize, dark: false,
        to: "\(out)/island-wings-media-skip.png")
    }
    // 上一首 / 下一首都没有的源（单个视频）：两个按钮换成后退 / 前进 15 秒
    do {
      let island = Island(
        showing: nil, geometry: notch,
        activities: [media(playing: true, artwork: cover, canSkip: false)])
      island.tapped()
      try snapshot(
        IslandView(island: island), size: notch.windowSize, dark: false,
        to: "\(out)/island-media-card-jumps.png")
    }
    // 随机开着、循环关着：按钮行两头各一个小符号，开着的染封面的主色
    do {
      let island = Island(
        showing: nil, geometry: notch,
        activities: [media(playing: true, artwork: cover, modes: true)])
      island.tapped()
      try snapshot(
        IslandView(island: island), size: notch.windowSize, dark: false,
        to: "\(out)/island-media-card-modes.png")
    }
    // 输出音量的滑杆开着（60%）：进度那一行换成它，右上角的设备图标亮着
    if let volume = media(playing: true, artwork: cover).media {
      try snapshot(
        IslandMediaCard(
          island: Island(showing: nil, geometry: notch), media: volume, stagedVolume: 0.6
        )
        .background(.black)
        .environment(\.colorScheme, .dark),
        size: NSSize(width: 340, height: 134), dark: true,
        to: "\(out)/island-media-card-volume.png")
      // issue #64：音量 100%
      try snapshot(
        IslandMediaCard(
          island: Island(showing: nil, geometry: notch), media: volume, stagedVolume: 1
        )
        .background(.black)
        .environment(\.colorScheme, .dark),
        size: NSSize(width: 340, height: 134), dark: true,
        to: "\(out)/island-media-card-volume-full.png")
    }
    // 进度条正拖着（拖到 2:30）：细条变粗、露出圆点、左边的时间是拖到的位置。卡片单独垫黑底出一张
    if let scrubbing = media(playing: true, artwork: cover).media {
      try snapshot(
        IslandMediaCard(
          island: Island(showing: nil, geometry: notch), media: scrubbing, staged: 150
        )
        .background(.black)
        // 岛固定是深色：强调色按深色那一档取
        .environment(\.colorScheme, .dark),
        size: NSSize(width: 360, height: 158), dark: true,
        to: "\(out)/island-media-card-scrub.png")
    }
    // 黄色强调色：信息 / 进行中的底是强调色，上面的符号要换深色（Style.onBrand）才看得见——岛垫的圆底、自带圆底的各一张。
    // 只换内存里的颜色，不写偏好
    Accent.shared.select(.yellow, persists: false)
    let onYellow: [(String, String, String?, Island.Tone, String)] = [
      ("island-accent-yellow", "已关闭全部钉图", "3 张", .info, "pin.slash"),
      ("island-accent-yellow-progress", "识别中…", nil, .progress, "ellipsis.circle.fill"),
    ]
    for (name, title, detail, tone, symbol) in onYellow {
      try snapshot(
        IslandView(
          island: Island(
            showing: .init(
              title: Self.key(title), detail: detail.map(Self.key), tone: tone, symbol: symbol,
              leading: .tone),
            geometry: notch)),
        size: notch.windowSize, dark: false, to: "\(out)/\(name).png")
    }
    Accent.shared.select(savedAccent, persists: false)
  }

  /// 换了强调色时系统控件跟不跟（2026-12-16 用户报「强调色换成蓝色，开关还是粉的」；Accent.swift 文件头）：
  ///   -only-testing:'KittyToolsTests/SnapshotProbeTests/accentControls()'（十几秒，图以 accent- 开头）
  /// 跟随系统 / 蓝 / 绿 × 浅深：一排控件（没写样式的开关、开关、分段、复选、单选、进度条、滑块、主按钮、默认按钮）、
  /// 设置 › 通用（报的那一页）、
  /// 设置 › 录制（分段）。屏外窗口不在前台时系统的开关、分段、进度条一律画成灰的，所以这里窗口自称 key、渲染的那一下把
  /// NSApp.isActive 换成 true（activeBitmap）。开关和分段另外取色核对：选了蓝 / 绿时它们的色相要对上（跟随系统不核：
  /// 本机系统强调色不定）。分段只在 26 起核（15 上选中段是中性的）
  @Test(.enabled(if: directory != nil)) func accentControls() throws {
    let out = try #require(Self.directory)
    let savedAccent = Accent.shared.choice
    defer { Accent.shared.select(savedAccent, persists: false) }
    // 通用页「提示」那组的两个开关摆成开着（临时偏好域，不动测试宿主的偏好）：开着才看得出开关的颜色
    let suite = "kitty-snapshot-\(UUID().uuidString)"
    let prefs = try #require(UserDefaults(suiteName: suite))
    defer { prefs.removePersistentDomain(forName: suite) }
    prefs.set(true, forKey: Prefs.islandHidesInFullScreen)
    prefs.set(true, forKey: Prefs.islandHidesFromCapture)
    for choice in [AccentChoice.system, .blue, .green] {
      Accent.shared.select(choice, persists: false)
      for dark in [false, true] {
        let suffix = "\(choice.rawValue)\(dark ? "-dark" : "")"
        let pages: [(String, AnyView, NSSize)] = [
          ("accent-controls", AnyView(AccentGallery()), NSSize(width: 520, height: 340)),
          (
            "accent-settings-general", AnyView(GeneralTab().settingsDefaults(prefs)),
            NSSize(width: 640, height: 760)
          ),
          ("accent-settings-record", AnyView(RecordTab()), NSSize(width: 640, height: 700)),
        ]
        for (name, view, size) in pages {
          let path = "\(out)/\(name)-\(suffix).png"
          guard Self.wants(path) else { continue }
          let bitmap = try activeBitmap(view.appAccent(), size: size, dark: dark)
          try #require(bitmap.representation(using: .png, properties: [:])).write(
            to: URL(filePath: path))
        }
        guard let fixed = choice.fixed else { continue }
        let expected = dark ? fixed.dark : fixed.light
        var probes: [(String, AnyView)] = [
          ("开关", AnyView(Toggle("开", isOn: .constant(true)).toggleStyle(.accentSwitch))),
          // 设置页里大多数开关没写样式（分组表单里默认画成开关），靠 .appAccent() 挂在根上的样式
          (
            "默认开关",
            AnyView(Form { Toggle("开", isOn: .constant(true)) }.formStyle(.grouped))
          ),
        ]
        if #available(macOS 26, *) {
          probes.append(
            (
              "分段",
              AnyView(
                Picker("分段", selection: .constant(0)) {
                  Text(verbatim: "A").tag(0)
                  Text(verbatim: "B").tag(1)
                }
                .accentSegmented())
            ))
        }
        for (name, view) in probes {
          let bitmap = try activeBitmap(
            view.labelsHidden().padding(10).appAccent(), size: NSSize(width: 160, height: 80),
            dark: dark)
          #expect(Self.pixels(near: expected, in: bitmap) >= 20, "\(name)：\(suffix)")
        }
      }
    }
  }

  /// 跟随系统时 .appAccent() 挂在根上的开关样式（系统默认 + nil 的 tint）不改任何一页：同一页挂 / 不挂各画一遍，
  /// 逐像素比（只换 .accentColor 的那一半原来就有）。不出图，一分多钟：
  ///   -only-testing:'KittyToolsTests/SnapshotProbeTests/accentRootStyleIsInvisible()'
  @Test(.enabled(if: directory != nil)) func accentRootStyleIsInvisible() throws {
    let savedAccent = Accent.shared.choice
    defer { Accent.shared.select(savedAccent, persists: false) }
    Accent.shared.select(.system, persists: false)
    let pages: [(String, AnyView)] = [
      ("general", AnyView(GeneralTab())), ("island", AnyView(IslandTab())),
      ("launcher", AnyView(LauncherTab())), ("screenshot", AnyView(ScreenshotTab(shots: nil))),
      ("record", AnyView(RecordTab())), ("notes", AnyView(NotesTab {})),
      ("statusScreen", AnyView(StatusScreenTab(fixed: StatusPreset.builtIn))),
      ("reminders", AnyView(RemindersTab(fixed: Reminder.examples))),
      ("dockPreview", AnyView(DockPreviewTab(missing: []))),
      (
        "finderMenu",
        AnyView(
          FinderMenuTab(
            extensionEnabled: false, finderAutomation: .notAsked, desktopInICloud: false))
      ),
      ("keepAwake", AnyView(KeepAwakeTab(keepAwake: KeepAwake()))),
      ("appShortcuts", AnyView(AppShortcutsTab(trusted: false))),
      ("menuBarTidy", AnyView(MenuBarTidyTab(tidy: MenuBarTidy(), trusted: false))),
      ("trackpadGestures", AnyView(TrackpadGesturesTab(fixed: .init()))),
      ("hotkeys", AnyView(HotkeysTab(center: HotKeyCenter()))),
    ]
    let size = NSSize(width: 640, height: 1600)
    let navigation = SettingsNavigation(defaults: nil)  // 有的页要它（换页不写用户的偏好）
    for dark in [false, true] {
      for (name, page) in pages {
        let page = page.environment(navigation)
        let before = try activeBitmap(page.accentColor(nil), size: size, dark: dark)
          .representation(using: .png, properties: [:])
        // 自己画两遍就不一样的页（刘海岛页顶上的预览在动）比不了，跳过
        let again = try activeBitmap(page.accentColor(nil), size: size, dark: dark)
          .representation(using: .png, properties: [:])
        guard before == again else {
          print("accent-ab: 跳过 \(name)\(dark ? " 深色" : "")：自己画两遍就不一样")
          continue
        }
        let after = try activeBitmap(page.appAccent(), size: size, dark: dark)
          .representation(using: .png, properties: [:])
        #expect(before == after, "\(name)\(dark ? " 深色" : "")")
        // 对不上时两张都存下来（有截图目录时）比哪里不一样
        if before != after, let out = Self.directory {
          let base = "\(out)/accent-ab-\(name)\(dark ? "-dark" : "")"
          try before?.write(to: URL(filePath: base + "-before.png"))
          try after?.write(to: URL(filePath: base + "-after.png"))
        }
      }
    }
  }

  /// 色相和 color 差不到 15°、够鲜艳的像素有几个（开关 / 分段的填充会被系统提亮一点，不比 RGB）
  private static func pixels(near color: NSColor, in bitmap: NSBitmapImageRep) -> Int {
    guard let target = color.usingColorSpace(.sRGB) else { return 0 }
    var count = 0
    for y in 0..<bitmap.pixelsHigh {
      for x in 0..<bitmap.pixelsWide {
        guard let pixel = bitmap.colorAt(x: x, y: y)?.usingColorSpace(.sRGB),
          pixel.saturationComponent > 0.35, pixel.brightnessComponent > 0.3
        else { continue }
        let gap = abs(pixel.hueComponent - target.hueComponent)
        if min(gap, 1 - gap) * 360 < 15 { count += 1 }
      }
    }
    return count
  }

  /// 摆成「在前台」的样子渲染：系统的开关、分段、进度条只在窗口是 key、App 在前台时画强调色。窗口自称 key；
  /// NSApp.isActive 在这一下换成 true、渲染完换回——只在测试进程里，不激活、不抢键盘。
  /// ponytail: 换着的这半秒里同进程别的截图也会当 App 在前台（整套一起跑时），要逐像素比就单跑这个函数
  private func activeBitmap(_ view: some View, size: NSSize, dark: Bool) throws
    -> NSBitmapImageRep
  {
    let window = ActiveLookingWindow(
      contentRect: NSRect(origin: NSPoint(x: -20000, y: -20000), size: size),
      styleMask: [.borderless], backing: .buffered, defer: false)
    window.appearance = NSAppearance(named: dark ? .darkAqua : .aqua)
    let background = NSVisualEffectView(frame: NSRect(origin: .zero, size: size))
    background.material = .windowBackground
    background.state = .active
    let host = NSHostingView(
      rootView: view.environment(\.controlActiveState, .key).frame(
        width: size.width, height: size.height))
    host.frame = background.bounds
    background.addSubview(host)
    window.contentView = background
    let method = try #require(
      class_getInstanceMethod(NSApplication.self, #selector(getter: NSApplication.isActive)))
    let original = method_getImplementation(method)
    let active: @convention(block) (NSApplication) -> Bool = { _ in true }
    method_setImplementation(method, imp_implementationWithBlock(active))
    defer {
      method_setImplementation(method, original)
      window.orderOut(nil)
    }
    window.orderFront(nil)
    window.makeKey()  // 本进程不在前台：只换本进程的 key 窗口，不激活、不抢键盘
    for _ in 0..<5 { RunLoop.main.run(until: Date.now.addingTimeInterval(0.1)) }
    let bitmap = try #require(background.bitmapImageRepForCachingDisplay(in: background.bounds))
    background.cacheDisplay(in: background.bounds, to: bitmap)
    return bitmap
  }

  /// 状态屏（PLAN §10）：一块 1200 × 800 的屏，底下垫着假桌面（不透明的两种样式看不到它）。单独一个测试函数：
  /// 改状态屏时只跑它（几秒钟），不用等整套 renderPanels——
  ///   -only-testing:'KittyToolsTests/SnapshotProbeTests/statusScreen()'
  /// 熄屏（纯黑，什么都不显示）、熄屏碰了一下（只浮出退出提示）、告示（提示浮着）、透出（HUD 底板，进度环按住到一半）、
  /// 透出的增强对比度（次要文字提一档）、自己加的状态（不带图标、两行标题、长说明）。进入时刻固定，图里的时间不随运行变。
  /// 图标是表情的静止画面（第 5 批；这几张是动画关着 / 减弱动态效果时的样子，也是帧还没解好时的样子）。另有：
  /// 眼睛从底边探出来的两张（提示开着 / 被设置关掉）和从另外三条边探出来的三张（status-screen-eyes-*）、出场摆在三个时刻（透出样式：底板淡入、表情落下、标题逐字浮现、
  /// 说明和小字还没出）和长标题折两行时的一刻、做着动画但出场已经播完的（该和不做动画的一样：status-screen-dim 一对、
  /// 长标题的 status-screen-sign-long 一对）。2026-10-11：小字精确到秒（图里是 1 小时 23 分 05 秒）、定了自动结束的
  /// 倒数（status-screen-sign-countdown）、退出密码的输入框三张（刚打开、6 位打了 2 位、刚输错；熄屏样式上一张）
  @Test(.enabled(if: directory != nil)) func statusScreen() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    let desktop = try ScreenshotSnapshotTests.desktop()
    let presets = StatusPreset.builtIn
    let startedAt = try #require(
      Calendar.current.date(
        from: DateComponents(year: 2026, month: 10, day: 10, hour: 14, minute: 2)))
    func shot(
      _ name: String, _ preset: StatusPreset, hint: Bool = false, held: Double = 0,
      contrast: ColorSchemeContrast = .standard, eyes: StatusScreen.Peek? = nil,
      animates: Bool = false,
      entrance: Double = .infinity, elapsed: Int = 83 * 60 + 5, asking: Passcode? = nil
    ) throws {
      let screen = StatusScreen(
        showing: preset, startedAt: startedAt, elapsed: elapsed, showsHint: hint, held: held,
        peek: eyes, animates: animates, entrance: entrance, asking: asking)
      try snapshot(
        ZStack {
          Image(decorative: desktop, scale: 2)
          StatusScreenView(screen: screen)
        }
        .environment(\._colorSchemeContrast, contrast),
        size: NSSize(width: 1200, height: 800), dark: false, to: "\(out)/\(name).png")
    }
    try shot("status-screen-blackout", presets[0])
    try shot("status-screen-blackout-hint", presets[0], hint: true)
    try shot("status-screen-sign", presets[2], hint: true)
    try shot("status-screen-dim", presets[1], hint: true, held: 0.5)
    try shot("status-screen-dim-contrast", presets[1], hint: true, contrast: .increased)
    // 不遮屏（issue #60）：胶囊面板本身那么大（展开、收着、按住到一半）；整块屏的样子看设置里的预览
    for (name, hint, held) in [
      ("expanded", true, 0.0), ("collapsed", false, 0.0), ("held", true, 0.5),
    ] {
      let screen = StatusScreen(
        showing: presets[3], startedAt: startedAt, elapsed: 65, showsHint: hint, held: held)
      try snapshot(
        StatusScreenView(screen: screen), size: StatusScreen.clearSize, dark: false,
        to: "\(out)/status-screen-clear-\(name).png")
    }
    try snapshot(
      StatusPreview(preset: presets[3]).frame(width: 480), size: NSSize(width: 480, height: 300),
      dark: false, to: "\(out)/status-screen-clear-preview.png")
    let custom = StatusPreset(
      id: "custom", title: "正在导出年度报告的全部视频素材，请不要合上盖子", detail: "预计下午四点半结束，有事打我手机；这台电脑不要断电、不要拔硬盘",
      symbol: "", style: .dim, power: .displayOn, autoEndMinutes: 0)
    try shot("status-screen-dim-long", custom)
    // 有人碰了键盘鼠标（Z17a）：屏幕边上探出一双眼睛（图里是静止画面，真机上会动；这两张摆在底边）；
    // 退出提示被设置关掉时眼睛照冒
    try shot(
      "status-screen-sign-eyes", presets[2], hint: true, eyes: .init(edge: .bottom, along: 0.72),
      animates: true)
    try shot(
      "status-screen-dim-eyes-no-hint", presets[1], eyes: .init(edge: .bottom, along: 0.2),
      animates: true)
    // 2026-10-12：眼睛从四条边里随机的一处探出来（没人碰时也隔一阵自己冒），沿着边整条都可能——另外三条边各一张：
    // 顶边是倒着的、左右是横着的，都露八成；再摆两个极端：贴着角（左边最上头）、底边正中时提示浮出来压在它上面
    let spots: [(String, StatusScreen.Peek.Edge, CGFloat)] = [
      ("top", .top, 0.3), ("left", .left, 0.6), ("right", .right, 0.35), ("corner", .left, 1),
    ]
    for (name, edge, along) in spots {
      try shot(
        "status-screen-eyes-\(name)", presets[1], eyes: .init(edge: edge, along: along),
        animates: true)
    }
    try shot(
      "status-screen-eyes-middle-hint", presets[2], hint: true,
      eyes: .init(edge: .bottom, along: 0.5), animates: true)
    // 出场（Z16a）摆在三个时刻
    for (name, time) in [("start", 0.08), ("mid", 0.2), ("late", 0.42)] {
      try shot("status-screen-entrance-\(name)", presets[1], animates: true, entrance: time)
    }
    // 长标题折成两行、缩小了字号：逐字浮现跟着折行走（带表情的告示样式）
    var long = custom
    long.symbol = "rocket"
    long.style = .sign
    try shot("status-screen-entrance-long", long, animates: true, entrance: 0.7)
    // 做着动画、出场播完：标题走的是逐字的渲染器，该和不做动画的看不出差别（短标题、折两行又缩了字号的长标题各一对）
    try shot("status-screen-dim-animated", presets[1], hint: true, held: 0.5, animates: true)
    try shot("status-screen-sign-long", long)
    try shot("status-screen-sign-long-animated", long, animates: true)
    // 定了自动结束的状态：小字是倒数（进入 28 秒，还剩 4 分 32 秒）
    var timed = presets[2]
    timed.autoEndMinutes = 5
    try shot("status-screen-sign-countdown", timed, elapsed: 28)
    // 做着动画的会话里小字是图层版（Shell/Ticker.swift）：该和上面那张、和 status-screen-dim 的小字对得上
    try shot("status-screen-sign-countdown-animated", timed, animates: true, elapsed: 28)
    // 关了「显示时间」（issue #61）：没有那一行小字，表情、标题、说明照样在正中；透出的底板跟着变矮
    var quiet = timed
    quiet.showsTime = false
    try shot("status-screen-sign-no-time", quiet, hint: true, elapsed: 28)
    try shot("status-screen-sign-no-time-animated", quiet, animates: true, elapsed: 28)
    var quietBusy = presets[1]
    quietBusy.showsTime = false
    try shot("status-screen-dim-no-time", quietBusy, hint: true)
    // 退出密码的输入框（设了密码、按住满了之后，占着退出提示的位置）：4 位刚打开、6 位打了 2 位、8 位刚输错；熄屏样式上一张
    try shot("status-screen-passcode", presets[2], asking: Passcode("1234"))
    try shot("status-screen-passcode-typing", presets[1], asking: Passcode("123456", typed: 2))
    try shot("status-screen-passcode-wrong", presets[1], asking: Passcode("12345678", misses: 1))
    try shot("status-screen-blackout-passcode", presets[0], asking: Passcode("1234", typed: 3))
    // 本身是深色的两个表情（开会的人影、黑猫）在纯黑的告示上
    for emoji in ["busts", "black-cat"] {
      var dark = presets[2]
      dark.symbol = emoji
      try shot("status-screen-sign-\(emoji)", dark)
    }
  }

  /// 设置 › 状态屏（PLAN §10 第 2 批）。单独一个测试函数：改这一页、速查表页头或快捷键页那一行时只跑它（十来秒）——
  ///   -only-testing:'KittyToolsTests/SnapshotProbeTests/statusScreenSettings()'
  /// 列表是固定的一份（StatusScreenTab / StatusPresetDetail 的 fixed：只画，不读不写用户的偏好，也不建临时偏好域）：
  /// 自带三个 + 自己加的两个（不带图标的、标题顶到 30 字的）。出：整页浅色 / 深色、满 20 个（「+」置灰、列表下面说原因）、
  /// 推进到详情的整页、「改一个状态」的详情三种样式（透出的预览垫着示意桌面；浅色 / 深色）、草稿有问题时的橙字、只剩一个时删除置灰、
  /// 速查表的新页头（跳转胶囊两行）和拉长的全表（看「状态屏」那一组）、快捷键页（「进入排在最前面的状态」那一行）。
  /// 第 5 批：列表行和详情页页头是表情的静止画面（没选的是家族色块）、详情页的图标格子是「无」+ 16 个表情、
  /// 页里多了「动画」一组（「告示上的动画」开关）、关于页最底下那行素材出处
  /// 提醒（PLAN §10「提醒」第 1 批）：设置 › 提醒的列表（浅深、空的）、各种详情页、刘海岛上挂着的提醒（收着 / 展开、
  /// 刘海屏 / 胶囊、几条合成一条、错过的）。图都以 reminders- 开头，几秒钟：
  /// -only-testing:'KittyToolsTests/SnapshotProbeTests/reminders()'
  @Test(.enabled(if: directory != nil)) func reminders() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    var calendar = Calendar(identifier: .gregorian)
    calendar.timeZone = .current
    // 摘要里的「今天 / 明天」按固定的现在画（2026-11-02 周一 8:00）
    let now = calendar.date(from: DateComponents(year: 2026, month: 11, day: 2, hour: 8))!
    var meeting = Reminder(
      id: "meeting", title: "周会", detail: "带上周报", symbol: "busts",
      schedule: .init(kind: .weekly, time: 10 * 60, days: [2]))
    meeting.nagMinutes = 5
    var rent = Reminder(
      id: "rent", title: "交房租", schedule: .init(kind: .monthly, time: 9 * 60, day: 31),
      alert: .full)
    rent.sound = .speak
    let call = Reminder(
      id: "call", title: "给妈妈打电话",
      schedule: .init(kind: .once, date: now.addingTimeInterval(26 * 3600)))
    let nap = Reminder(
      id: "nap", title: "午休", symbol: "sleeping-face",
      schedule: .init(kind: .weekly, time: 12 * 60 + 30, days: Reminder.Schedule.workdays),
      alert: .status, statusID: "back")
    var water = Reminder.examples[0]
    water.isOn = true
    let list = [water, meeting, rent, call, nap] + Reminder.examples.dropFirst()
    let navigation = SettingsNavigation(defaults: nil)
    let hotKeys = HotKeyCenter()
    // 刘海岛、状态屏插件都添加着（产品体检 P6：没添加的那几档灰着、行尾「添加」，另出 -noplugins 的图）
    let added: Set<Feature> = [.reminders, .island, .statusScreen]
    func root(_ reminders: [Reminder], plugins: Set<Feature> = added) -> some View {
      SettingsRoot(navigation: navigation) { page in
        page == .hotkeys
          ? AnyView(HotkeysTab(center: hotKeys))
          : AnyView(RemindersTab(fixed: reminders, now: now, plugins: plugins))
      } onboarding: {
        AnyView(EmptyView())
      }
    }
    navigation.page = .reminders
    for dark in [false, true] {
      try snapshot(
        root(list), size: NSSize(width: 780, height: 900), dark: dark,
        to: "\(out)/reminders-settings\(dark ? "-dark" : "").png")
    }
    try snapshot(
      root([]), size: NSSize(width: 780, height: 600), dark: false,
      to: "\(out)/reminders-settings-empty.png")
    // 拉长到最下面的「专注模式」一节（2026-11-17：任何专注模式都认、滤镜按模式另选）
    try snapshot(
      root(list), size: NSSize(width: 780, height: 1500), dark: false,
      to: "\(out)/reminders-settings-focus.png")
    // 产品体检 D1 P6：刘海岛没添加——「专注模式开着时」菜单旁边一颗「添加刘海岛」；深色一张
    for dark in [false, true] {
      try snapshot(
        root(list, plugins: [.reminders]), size: NSSize(width: 780, height: 1500), dark: dark,
        to: "\(out)/reminders-settings-focus-noisland\(dark ? "-dark" : "").png")
    }
    try snapshot(
      root(list), size: NSSize(width: 700, height: 460), dark: false,
      to: "\(out)/reminders-settings-min.png")
    // 详情：间隔（星期 + 时段）、每周（只勾周一）、每月 + 全屏、一次、进入状态屏、全天的间隔 + 全屏 20 秒；深色一张
    for (name, id, dark) in [
      ("interval", "water", false), ("weekly", "meeting", false), ("monthly", "rent", false),
      ("once", "call", false), ("status", "nap", false), ("eyes", "eyes", false),
      ("interval-dark", "water", true),
    ] {
      try snapshot(
        ReminderDetail(id: id, fixed: list, now: now, plugins: added),
        size: NSSize(width: 590, height: 1100), dark: dark,
        to: "\(out)/reminders-detail-\(name).png")
    }
    // 产品体检 P6：状态屏没添加——分段里没有「进入状态屏」，下面一行灰字 +「添加状态屏」；选着它的那条分段里照旧有
    for (name, id, dark) in [
      ("noplugin", "meeting", false), ("noplugin-dark", "meeting", true),
      ("noplugin-status", "nap", false),
    ] {
      try snapshot(
        ReminderDetail(id: id, fixed: list, now: now, plugins: [.reminders]),
        size: NSSize(width: 590, height: 1100), dark: dark,
        to: "\(out)/reminders-detail-\(name).png")
    }
    // 产品体检 C4：启动器认出的重复提醒推进来、还没存——预填好，页头右边「添加」；「+」›「新提醒」同样
    if let draft = ReminderPhrase.repeating("每周五下午4点 交周报", now: now, calendar: calendar) {
      let fresh = Reminder(id: "fresh", title: draft.title, schedule: draft.schedule)
      for dark in [false, true] {
        try snapshot(
          ReminderDetail(id: "fresh", fixed: list, now: now, plugins: added, fresh: fresh),
          size: NSSize(width: 590, height: 1100), dark: dark,
          to: "\(out)/reminders-detail-fresh\(dark ? "-dark" : "").png")
      }
    }
    // 跨过半夜的时段（第五轮体检 U10）：22:00–6:00，「到」下面一行「第二天」，页头是摘要、不报「比间隔还短」
    let night = Reminder(
      id: "night", title: "夜班喝水", symbol: "hot-beverage",
      schedule: .init(
        kind: .interval, time: 22 * 60, until: 6 * 60, days: Reminder.Schedule.workdays))
    try snapshot(
      ReminderDetail(id: "night", fixed: [night], now: now), size: NSSize(width: 590, height: 1100),
      dark: false, to: "\(out)/reminders-detail-night.png")
    // 时间已经过了的一次性提醒：页头换成橙色说明
    var late = call
    late.schedule.date = now.addingTimeInterval(-600)
    try snapshot(
      ReminderDetail(id: "call", fixed: [late], now: now), size: NSSize(width: 590, height: 700),
      dark: false, to: "\(out)/reminders-detail-problem.png")
    // 提示音是别的 Mac 上自己选的文件（这台没有）：那一行下面说到点响什么；自定义每 7 分钟催；图标是自己挑的系统表情
    var bell = call
    bell.chime = "file:下课铃.mp3"
    bell.nagMinutes = 7
    bell.symbol = "🐶"  // 自己挑的系统表情（还没下好动画）：页头和图标格子最后一格画系统表情字
    try snapshot(
      ReminderDetail(id: "call", fixed: [bell], now: now), size: NSSize(width: 590, height: 1100),
      dark: false, to: "\(out)/reminders-detail-sound.png")
    // 图标格子的预览：选中的那个在标题和格子之间那块里居中放大（屏外画的是静止画面）；深色一张；设置窗最窄时（详情页约 470 宽）
    // 放不放得下；选了动画表情包里的、系统表情
    for (name, selection, dark, width) in [
      ("selected", "hot-beverage", false, 590.0), ("dark", "birthday-cake", true, 590),
      ("narrow", "rocket", false, 470), ("custom-pack", "pack:dog", false, 590),
      ("custom-static", "👍🏽", false, 590),
    ] {
      try snapshot(
        Form { SymbolGrid(selection: .constant(selection)) }.formStyle(.grouped),
        size: NSSize(width: width, height: 330), dark: dark,
        to: "\(out)/reminders-icon-grid-\(name).png")
    }
    // 「动画表情」气泡：开头那几行（选着狗）、搜「狗」、深色。格子的缩略图平时在主线程外解，屏外只画一遍：先解进缓存
    for entry in (EmojiPack.catalog?.emoji ?? []).prefix(60) { _ = EmojiPack.thumbnail(entry.id) }
    for entry in EmojiPack.search("狗", in: EmojiPack.catalog?.emoji ?? []) {
      _ = EmojiPack.thumbnail(entry.id)
    }
    for (name, query, dark) in [("smileys", "", false), ("search", "狗", false), ("dark", "", true)]
    {
      try snapshot(
        AnimatedEmojiPicker(selection: "pack:dog", pick: { _ in }, query: query),
        size: AnimatedEmojiPicker.size, dark: dark,
        to: "\(out)/reminders-animated-picker-\(name).png")
    }
    // 刘海岛上挂着的提醒：一条（带说明）、几条合成一条、错过的；收着 / 展开，刘海屏 / 胶囊
    let notch = Island.Geometry.notch(width: 200, height: 32)
    let capsule = Island.Geometry.capsule(menuBar: 24)
    // 按钮的字走目录（英文截图里是英文；中文和原来一样）
    let buttons = [String(localized: "知道了"), String(localized: "稍后 \(5) 分钟")]
    let cases: [(String, (String, String?), [String], Island.Geometry, Bool)] = [
      ("one", ReminderCenter.notice(fired: [meeting], missed: [])!, buttons, notch, false),
      ("one-expanded", ReminderCenter.notice(fired: [meeting], missed: [])!, buttons, notch, true),
      (
        "merged", ReminderCenter.notice(fired: [water, Reminder.examples[2]], missed: [])!, buttons,
        capsule, false
      ),
      (
        "merged-expanded",
        ReminderCenter.notice(fired: [water, Reminder.examples[2]], missed: [])!,
        buttons, capsule, true
      ),
      // 刘海屏上没有说明的：展开时只是底角从 24 变成 44（离两头的按钮、前导最近）
      (
        "merged-notch", ReminderCenter.notice(fired: [water, Reminder.examples[2]], missed: [])!,
        buttons, notch, false
      ),
      (
        "merged-notch-expanded",
        ReminderCenter.notice(fired: [water, Reminder.examples[2]], missed: [])!, buttons, notch,
        true
      ),
      (
        "missed", ReminderCenter.notice(fired: [], missed: [rent, call, nap])!, [buttons[0]], notch,
        false
      ),
      (
        "missed-expanded", ReminderCenter.notice(fired: [meeting], missed: [rent, call])!, buttons,
        capsule, true
      ),
    ]
    for (name, notice, titles, geometry, expanded) in cases {
      // 和 Island.pin 换上来的一样：挂着直到处理
      var content = Island.Content(
        title: Self.key(notice.0), detail: notice.1.map(Self.key), tone: .info,
        symbol: "alarm.fill", leading: .tone)
      content.isPinned = true
      let island = Island(
        showing: content, geometry: geometry,
        actions: titles.map { Island.Action(Self.key($0)) {} }, expanded: expanded)
      try snapshot(
        IslandView(island: island), size: geometry.windowSize, dark: false,
        to: "\(out)/reminders-island-\(name).png")
    }
    // 刚弹出 vs 指针移上去展开（2026-11-18 用户反馈：悬停冒出来的「稍后」把「知道了」顶走、点错）：穿过按钮上半截
    // （胶囊的底色、还没到字）的那一行像素两张图逐个相同——前导、标题、两个按钮在屏上一点不挪。有说明的（刘海屏）、
    // 几条合成没说明的（胶囊、刘海屏）各一对
    for (name, geometry) in [("one", notch), ("merged", capsule), ("merged-notch", notch)] {
      let paths = ["", "-expanded"].map { "\(out)/reminders-island-\(name)\($0).png" }
      guard paths.allSatisfy(FileManager.default.fileExists(atPath:)) else { continue }
      let lines = try paths.map { path in
        let bitmap = try #require(NSBitmapImageRep(data: Data(contentsOf: URL(filePath: path))))
        let scale = CGFloat(bitmap.pixelsWide) / geometry.windowSize.width
        let top: CGFloat = if case .notch(_, let height) = geometry { height } else { 2 }
        let y = Int((top + 9) * scale)
        return (0..<bitmap.pixelsWide).map {
          bitmap.colorAt(x: $0, y: y)?.usingColorSpace(.deviceRGB)?.brightnessComponent ?? -1
        }
      }
      // 只比黑色形体里面、两边各让开 3 pt：外面的阴影跟着形体变高本来就不一样，形体的弹簧截图时也还没完全停
      // （边上差零点几个点；内容按最终尺寸排好，不跟着动）。胶囊是 0.92 的黑、透出背后的阴影，差 1 级亮度不算
      let edge = Int(3 * CGFloat(lines[0].count) / geometry.windowSize.width)
      let first = try #require(lines[0].firstIndex { $0 < 0.1 })
      let last = try #require(lines[0].lastIndex { $0 < 0.1 })
      let inside = (first + edge)...(last - edge)
      let moved = inside.filter { abs(lines[0][$0] - lines[1][$0]) > 0.02 }
      #expect(moved.isEmpty, "reminders-island-\(name)：悬停展开后第一行挪了（x = \(moved.prefix(5))）")
      #expect(lines[0][inside].contains { $0 > 0.85 }, "那一行没穿过白底的主按钮")
    }
    // 全屏（第 2 批）：带表情和说明、20 秒倒数；几条合成一条、点了才收；进不去状态屏时的橙字和「去授权」；
    // 出现后那 1 秒按钮还没出来；小屏
    let fullScreens: [(String, ReminderScreen.Content, Bool, CGSize)] = [
      (
        "full",
        .init(
          title: Reminder.examples[1].displayTitle, detail: Reminder.examples[1].displayDetail,
          symbol: "sleeping-face", seconds: 20,
          snoozes: [5, 15, 60]), true, CGSize(width: 1440, height: 900)
      ),
      (
        "full-merged",
        .init(
          title: "周会 · 交房租", detail: String(localized: "还错过了：\("给妈妈打电话")"), symbol: "busts",
          seconds: 0,
          snoozes: [15, 60]), true, CGSize(width: 1440, height: 900)
      ),
      (
        "full-note",
        .init(
          title: "午休", detail: nil, symbol: "", seconds: 0, snoozes: [5, 15, 60],
          note: (String(localized: "还没给辅助功能授权，进不了状态屏"), true)), true,
        CGSize(width: 1440, height: 900)
      ),
      (
        "full-settling",
        .init(
          title: "喝水", detail: nil, symbol: "hot-beverage", seconds: 300, snoozes: [5, 15, 60]),
        false, CGSize(width: 1440, height: 900)
      ),
      (
        "full-small",
        .init(
          title: "起来走走，顺便把窗户打开透透气", detail: "已经坐了一个多小时", symbol: "waving-hand",
          seconds: 60, snoozes: [5, 15, 60]), true, CGSize(width: 1024, height: 640)
      ),
    ]
    for (name, content, settled, size) in fullScreens {
      let model = ReminderScreenModel(
        content: content, remaining: max(content.seconds - 2, 0), isSettled: settled)
      try snapshot(
        ReminderScreenView(model: model), size: NSSize(width: size.width, height: size.height),
        dark: false, to: "\(out)/reminders-\(name).png")
    }
  }

  /// 第七轮体检 N6「日程到点像提醒那样出」：设置 › 刘海岛 › 日程与月历（「日程开始时」选单，浅深）、设置 › 提醒「开会、通话时
  /// 也算专注模式」、开始时的全屏卡（有 / 没有会议链接）、刘海上挂着的卡、边框（屏外拍不到图层窗口：拿 ReminderGlow 同一份渐变
  /// 摆在一张假桌面上，刘海上那张卡贴在顶上中间，浅深各一张）。日程是假数据，不碰 EventKit；偏好用临时域。几秒，图以 event-alert- 开头：
  /// -only-testing:'KittyToolsTests/SnapshotProbeTests/eventAlerts()'
  @Test(.enabled(if: directory != nil)) func eventAlerts() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    let name = TestDefaults.name("kitty-snapshot-event-alert")
    let prefs = try #require(UserDefaults(suiteName: name))
    defer { TestDefaults.remove(name) }
    prefs.set(true, forKey: Prefs.islandNextEvent)
    prefs.set(true, forKey: Prefs.islandEventChime)
    prefs.set(NextEvent.StartAlert.full.rawValue, forKey: Prefs.islandEventAlert)
    let navigation = SettingsNavigation(defaults: nil)
    for dark in [false, true] {
      try snapshot(
        NavigationStack { IslandCalendarPage(calendarAccess: true) }
          .environment(navigation).settingsDefaults(prefs),
        size: NSSize(width: 640, height: 900), dark: dark,
        to: "\(out)/event-alert-settings-island\(dark ? "-dark" : "").png")
    }
    // 设置 › 提醒：「专注模式」一节里的新开关（列表空着，一节就在上面）
    navigation.page = .reminders
    for dark in [false, true] {
      try snapshot(
        SettingsRoot(navigation: navigation) { _ in
          AnyView(RemindersTab(fixed: [], now: .now, plugins: [.reminders, .island]))
        } onboarding: {
          AnyView(EmptyView())
        }, size: NSSize(width: 780, height: 820), dark: dark,
        to: "\(out)/event-alert-settings-reminders\(dark ? "-dark" : "").png")
    }
    // 假日程：14:30–15:00、会议室 A、备注里有 Zoom 链接
    var calendar = Calendar(identifier: .gregorian)
    calendar.timeZone = .current
    let start = calendar.date(
      from: DateComponents(year: 2026, month: 12, day: 8, hour: 14, minute: 30))!
    let event = NextEvent.Entry(
      id: "weekly", title: InterfaceLanguage.isEnglish ? "Product Sync" : "产品周会", start: start,
      end: start.addingTimeInterval(1800),
      location: InterfaceLanguage.isEnglish ? "Room A" : "会议室 A",
      notes: "https://zoom.us/j/123456789")
    let title = NextEvent.startedTitle(event)
    let detail = NextEvent.detail(event)
    // 全屏卡（永远深色）：有会议链接、没有
    for (suffix, joins) in [("", true), ("-nolink", false)] {
      let model = ReminderScreenModel(
        content: .init(
          title: title, detail: detail, symbol: "", seconds: 0, snoozes: [], joins: joins))
      try snapshot(
        ReminderScreenView(model: model), size: NSSize(width: 1440, height: 900), dark: true,
        to: "\(out)/event-alert-full\(suffix).png")
    }
    // 边框模式时刘海上挂着的卡（同 Island.pin）：「知道了」主按钮在最右，「加入会议」
    let notch = Island.Geometry.notch(width: 200, height: 32)
    var content = Island.Content(
      title: "\(title)", detail: "\(detail)", tone: .info, symbol: "calendar", leading: .tone)
    content.isPinned = true
    let island = Island(
      showing: content, geometry: notch,
      actions: [Island.Action("知道了") {}, Island.Action("加入会议") {}])
    try snapshot(
      IslandView(island: island), size: notch.windowSize, dark: false,
      to: "\(out)/event-alert-island.png")
    // 边框：假桌面 + 四条渐变 + 顶上那张卡
    let card = try Self.transparentBitmap(IslandView(island: island), size: notch.windowSize)
    for dark in [false, true] {
      try Self.glowComposite(
        size: CGSize(width: 1440, height: 900), dark: dark, card: card,
        to: "\(out)/event-alert-glow\(dark ? "-dark" : "").png")
    }
  }

  /// 第七轮体检 N7：设置 › 保持唤醒「这些 App 开着时」——空着、列了三个 App（本机装着的两个 + 一个没装的），浅深。
  /// 名单直接摆进去，不读写偏好；几秒，图以 keep-awake-apps- 开头：-only-testing:'KittyToolsTests/SnapshotProbeTests/keepAwakeApps()'
  @Test(.enabled(if: directory != nil)) func keepAwakeApps() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    let name = TestDefaults.name("kitty-snapshot-awake-apps")
    let prefs = try #require(UserDefaults(suiteName: name))
    defer { TestDefaults.remove(name) }
    prefs.set(true, forKey: Feature.keepAwake.prefsKey)
    let size = NSSize(width: 600, height: 1180)
    try snapshot(
      KeepAwakeTab(keepAwake: KeepAwake(defaults: prefs), apps: []).settingsDefaults(prefs),
      size: size, dark: false, to: "\(out)/keep-awake-apps-empty.png")
    let apps = ["com.apple.dt.Xcode", "com.apple.Safari", "com.example.not-installed"]
    for dark in [false, true] {
      try snapshot(
        KeepAwakeTab(keepAwake: KeepAwake(defaults: prefs), apps: apps).settingsDefaults(prefs),
        size: size, dark: dark, to: "\(out)/keep-awake-apps\(dark ? "-dark" : "").png")
    }
  }

  /// 第七轮体检 N8：设置 › 录制 的「麦克风」挪到「保存到」下面、录屏录音共用（只拍页面上半截：开关、保存到、麦克风、
  /// 录屏那一节的开头）；-missing 是选过的麦克风现在没接着（假的编号），选单写「选过的麦克风（没接着）」。临时偏好域
  @Test(.enabled(if: directory != nil)) func recordMicrophone() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    let name = TestDefaults.name("kitty-snapshot-record-mic")
    let prefs = try #require(UserDefaults(suiteName: name))
    defer { TestDefaults.remove(name) }
    prefs.set(true, forKey: Feature.record.prefsKey)
    let size = NSSize(width: 640, height: 400)
    for dark in [false, true] {
      try snapshot(
        RecordTab().settingsDefaults(prefs), size: size, dark: dark,
        to: "\(out)/record-mic-settings\(dark ? "-dark" : "").png")
    }
    prefs.set("kitty-snapshot-unplugged-mic", forKey: Prefs.screenRecordMicrophoneDevice)
    try snapshot(
      RecordTab().settingsDefaults(prefs), size: size, dark: false,
      to: "\(out)/record-mic-settings-missing.png")
  }

  /// 截图自检：把视图画成透明底的位图（刘海岛那张卡贴到假桌面上用；snapshot 底下垫着一层毛玻璃）
  private static func transparentBitmap(_ view: some View, size: NSSize) throws
    -> NSBitmapImageRep
  {
    let window = NSWindow(
      contentRect: NSRect(origin: NSPoint(x: -20000, y: -20000), size: size),
      styleMask: [.borderless], backing: .buffered, defer: false)
    window.isOpaque = false
    window.backgroundColor = .clear
    let host = NSHostingView(rootView: view.frame(width: size.width, height: size.height))
    host.frame = NSRect(origin: .zero, size: size)
    window.contentView = host
    window.orderFront(nil)
    for _ in 0..<5 { RunLoop.main.run(until: Date.now.addingTimeInterval(0.1)) }
    let bitmap = try #require(host.bitmapImageRepForCachingDisplay(in: host.bounds))
    host.cacheDisplay(in: host.bounds, to: bitmap)
    window.orderOut(nil)
    return bitmap
  }

  /// 截图自检：边框在一块屏上的样子——灰色桌面、两扇假窗口、ReminderGlow 的四条渐变（同一份 gradient，按这个外观取强调色），
  /// 顶上中间贴刘海岛那张卡。图层用 render(in:) 画（屏外窗口拍不到图层窗口），1 倍
  private static func glowComposite(
    size: CGSize, dark: Bool, card: NSBitmapImageRep, to path: String
  ) throws {
    guard wants(path) else { return }
    let appearance = try #require(NSAppearance(named: dark ? .darkAqua : .aqua))
    var brand = CGColor.clear
    var desk = CGColor.clear
    var pane = CGColor.clear
    appearance.performAsCurrentDrawingAppearance {
      brand = NSColor(Style.brand).cgColor
      desk = NSColor(white: dark ? 0.16 : 0.82, alpha: 1).cgColor
      pane = NSColor.windowBackgroundColor.cgColor
    }
    let root = CALayer()
    root.frame = CGRect(origin: .zero, size: size)
    root.backgroundColor = desk
    for rect in [
      CGRect(x: 160, y: 140, width: 620, height: 520),
      CGRect(x: 700, y: 220, width: 560, height: 460),
    ] {
      let window = CALayer()
      window.frame = rect
      window.backgroundColor = pane
      window.cornerRadius = 12
      root.addSublayer(window)
    }
    for edge in ReminderGlow.Edge.allCases {
      let gradient = ReminderGlow.gradient(edge, color: brand)
      gradient.frame = edge.frame(in: root.frame, depth: ReminderGlow.depth)
      root.addSublayer(gradient)
    }
    let context = try #require(
      CGContext(
        data: nil, width: Int(size.width), height: Int(size.height), bitsPerComponent: 8,
        bytesPerRow: 0, space: CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
    root.render(in: context)
    let image = try #require(card.cgImage)
    let cardSize = card.size
    context.draw(
      image,
      in: CGRect(
        x: (size.width - cardSize.width) / 2, y: size.height - cardSize.height,
        width: cardSize.width, height: cardSize.height))
    let composite = try #require(context.makeImage())
    let png = try #require(
      NSBitmapImageRep(cgImage: composite).representation(using: .png, properties: [:]))
    try png.write(to: URL(filePath: path))
  }

  /// 设置 › 快捷键 最下面「在这些 App 里停用」（2026-11-10，HotKeyBlock）：空着、三个 App（全部 / 只停两个 / 本机没装的），
  /// 浅深。名单直接摆进去，不读写偏好；几秒，图以 hotkey-block- 开头
  @Test(.enabled(if: directory != nil)) func hotKeyBlocks() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    let center = HotKeyCenter()
    let size = NSSize(width: 640, height: 340)
    try snapshot(
      Form { HotKeyBlockSection(center: center, fixed: []) }.formStyle(.grouped), size: size,
      dark: false, to: "\(out)/hotkey-block-empty.png")
    let list = [
      "com.apple.Terminal", "com.apple.Safari|clipboard,screenshot", "com.example.not-installed",
    ]
    for dark in [false, true] {
      try snapshot(
        Form { HotKeyBlockSection(center: center, fixed: list) }.formStyle(.grouped), size: size,
        dark: dark, to: "\(out)/hotkey-block-list\(dark ? "-dark" : "").png")
    }
  }

  /// 设置 › 快捷键「鼠标按键」（issue #92）：一颗都没设（固定的三行）、设了几颗（中键那一行的提醒、侧键 4 发 ⌘[ 的录制框、侧键 5
  /// 调度中心、带修饰键的第 6 颗）、缺授权 + 别的工具在运行的橙字，浅深。绑定放在临时偏好域里，不碰用户的；几秒，图以 mouse-buttons- 开头
  @Test(.enabled(if: directory != nil)) func mouseButtons() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    let center = HotKeyCenter()
    let suite = TestDefaults.name("kitty-snapshot")
    let prefs = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    let size = NSSize(width: 640, height: 420)
    func section(_ status: MouseButtons.Status, others: [String] = []) -> some View {
      Form {
        MouseButtonsSection(
          center: center, library: nil, mouse: nil, fixedStatus: status, fixedOthers: others)
      }
      .formStyle(.grouped)
      .settingsDefaults(prefs)
    }
    try snapshot(section(.off), size: size, dark: false, to: "\(out)/mouse-buttons-empty.png")
    prefs.set(
      "3=action:launcher\n4=keys:33.256\n5=system:missionControl\n6.2048=action:screenshot",
      forKey: Prefs.mouseButtonBindings)
    for dark in [false, true] {
      try snapshot(
        section(.running), size: size, dark: dark,
        to: "\(out)/mouse-buttons-bound\(dark ? "-dark" : "").png")
    }
    try snapshot(
      section(.needsPermission, others: ["Mac Mouse Fix Helper"]), size: size, dark: false,
      to: "\(out)/mouse-buttons-warning.png")
  }

  @Test(.enabled(if: directory != nil)) func statusScreenSettings() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    var meeting = StatusPreset.new(id: "meeting")
    meeting.title = "开会中"
    meeting.detail = "三点回来"
    meeting.power = .displayOn
    meeting.autoEndMinutes = 60
    var export = StatusPreset.new(id: "export")
    export.title = "正在导出年度报告的全部视频素材，请不要合上盖子也不要拔电源"
    export.detail = "预计下午四点半结束，有事打我手机"
    export.symbol = "rocket"
    export.style = .dim
    let list = StatusPreset.sanitized(StatusPreset.builtIn + [meeting, export])
    let navigation = SettingsNavigation(defaults: nil)  // 换页不写用户的偏好
    let hotKeys = HotKeyCenter()
    func root(_ presets: [StatusPreset]) -> some View {
      SettingsRoot(navigation: navigation) { page in
        page == .hotkeys
          ? AnyView(HotkeysTab(center: hotKeys, startKind: .plugins))
          : AnyView(StatusScreenTab(fixed: presets))
      } onboarding: {
        AnyView(EmptyView())
      }
    }
    navigation.page = .statusScreen
    for dark in [false, true] {
      try snapshot(
        root(list), size: NSSize(width: 780, height: 980), dark: dark,
        to: "\(out)/settings-status-screen\(dark ? "-dark" : "").png")
    }
    // 最小窗口（700 × 460）：页头那句说明、列表行不被截坏
    try snapshot(
      root(list), size: NSSize(width: 700, height: 460), dark: false,
      to: "\(out)/settings-status-screen-min.png")
    // 已经设了退出密码：那一行只剩「移除」（没设的样子在上面几张的最下面一组里）
    try snapshot(
      StatusScreenTab(fixed: list, fixedPasscode: true).environment(navigation),
      size: NSSize(width: 590, height: 1040), dark: false,
      to: "\(out)/settings-status-passcode-set.png")
    let full = (1...StatusPreset.maxCount).map { index in
      var preset = StatusPreset.new(id: "p\(index)")
      preset.title = "状态 \(index)"
      return preset
    }
    try snapshot(
      root(full), size: NSSize(width: 780, height: 1420), dark: false,
      to: "\(out)/settings-status-screen-full.png")
    // 从列表推进到详情（真的 NavigationStack，和点一行一样走 navigation.path）：页头换成详情页自己的
    navigation.path = ["busy"]
    try snapshot(
      root(list), size: NSSize(width: 780, height: 760), dark: false,
      to: "\(out)/settings-status-screen-pushed.png")
    navigation.path = []
    // 详情：透出（预览垫示意桌面）、熄屏（预览纯黑）、告示、自己加的长标题；深色一张
    for (name, id, dark) in [
      ("dim", "busy", false), ("dim-dark", "busy", true), ("blackout", "clean", false),
      ("sign", "back", false), ("long", "export", false), ("plain", "meeting", false),
    ] {
      try snapshot(
        StatusPresetDetail(id: id, fixed: list), size: NSSize(width: 590, height: 940), dark: dark,
        to: "\(out)/settings-status-detail-\(name).png")
    }
    // 关了「显示时间」的告示（issue #61）：页头摘要多一段「不显示时间」，开关关着，预览里没有那行小字
    var quiet = StatusPreset.builtIn[2]
    quiet.showsTime = false
    try snapshot(
      StatusPresetDetail(id: "back", fixed: [quiet] + list.filter { $0.id != "back" }),
      size: NSSize(width: 590, height: 940), dark: false,
      to: "\(out)/settings-status-detail-no-time.png")
    // 视觉对齐 E8：颜色很深的两个表情（开会、黑猫）当小图标时深色外观下垫浅底、浅色不垫——列表行、详情页页头和
    // 图标格子里选中的那一格
    var talk = meeting
    talk.id = "talk"
    talk.symbol = "busts"
    var cat = StatusPreset.new(id: "cat")
    cat.title = "猫在键盘上"
    cat.symbol = "black-cat"
    for dark in [false, true] {
      try snapshot(
        StatusScreenTab(fixed: [talk, cat] + StatusPreset.builtIn).environment(navigation),
        size: NSSize(width: 590, height: 360), dark: dark,
        to: "\(out)/settings-status-plate\(dark ? "-dark" : "").png")
      try snapshot(
        StatusPresetDetail(id: "cat", fixed: [talk, cat]), size: NSSize(width: 590, height: 360),
        dark: dark, to: "\(out)/settings-status-detail-plate\(dark ? "-dark" : "").png")
    }
    // 输入框里的标题超了 30 字（没收拾过的一份，等于正在改的草稿）：页头的摘要换成橙色说明。
    // 这张图里预览也是超长的标题——真用的时候存着的那份收拾过，预览只到 30 字
    var overlong = export
    overlong.title += "，谢谢配合"
    try snapshot(
      StatusPresetDetail(id: "export", fixed: [overlong] + StatusPreset.builtIn),
      size: NSSize(width: 590, height: 940), dark: false,
      to: "\(out)/settings-status-detail-problem.png")
    // 只剩一个：删除置灰，下面说至少留一个
    try snapshot(
      StatusPresetDetail(id: "clean", fixed: [StatusPreset.builtIn[0]]),
      size: NSSize(width: 590, height: 940), dark: false,
      to: "\(out)/settings-status-detail-only.png")
    // 速查表：从状态屏页点开（停在状态屏那一类），默认大小的设置窗里的 sheet
    let sheetHeight = ShortcutsButton.sheetHeight(available: 600 - 52)
    for (name, dark) in [("shortcuts-status", false), ("shortcuts-status-dark", true)] {
      try snapshot(
        ShortcutsSheet(page: .statusScreen),
        size: NSSize(width: ShortcutsSheet.width, height: sheetHeight), dark: dark,
        to: "\(out)/\(name).png")
    }
    // 快捷键页插件那一类：「状态屏」那一行
    navigation.page = .hotkeys
    try snapshot(
      root(list), size: NSSize(width: 780, height: 1000), dark: false,
      to: "\(out)/settings-status-hotkeys.png")
    // 滚到底：「面板里的按键」那组页脚右边「全部恢复默认」（issue #67 起管整页，截图那组底下不再有）
    for dark in [false, true] {
      try snapshot(
        HotkeysTab(center: hotKeys, startKind: .general), size: NSSize(width: 590, height: 560),
        dark: dark,
        to: "\(out)/settings-hotkeys-bottom\(dark ? "-dark" : "").png"
      ) { Self.scrollToBottom($0) }
    }
    // 新装时会吞字母、替用户空着的默认键（第五轮体检 E9）：那一行下面写为什么空着（录制框里照旧是 Dev 版现在的键）
    let swallowed: [HotKeyAction: Character] = [.clipboard: "ç", .screenshot: "å"]
    for dark in [false, true] {
      try snapshot(
        HotkeysTab(center: hotKeys) { action in
          // 启动器那一行：新装时空着、后来换了布局不吞字母了的通用说明
          if action == .launcher { return HotKeyAction.withheldNote }
          guard let key = action.defaultHotKey, let letter = swallowed[action] else { return nil }
          return HotKeyAction.withheldNote(key, letter: letter)
        }, size: NSSize(width: 590, height: 420), dark: dark,
        to: "\(out)/settings-hotkeys-withheld\(dark ? "-dark" : "").png")
    }
    // 关于页拉高看全：品牌区接着更新日志
    for dark in [false, true] {
      try snapshot(
        AboutTab(), size: NSSize(width: 590, height: 900), dark: dark,
        to: "\(out)/settings-about-tall\(dark ? "-dark" : "").png")
    }
    // 关于页最底下那行素材出处：滚到底再拍
    for dark in [false, true] {
      try snapshot(
        AboutTab(), size: NSSize(width: 590, height: 420), dark: dark,
        to: "\(out)/settings-about-credits\(dark ? "-dark" : "").png"
      ) { Self.scrollToBottom($0) }
    }
  }

  /// 设置 › 通用最上面（多语言第 0 批，2026-11-15）：功能、语言、外观、强调色。几秒，图以 settings-language 开头：
  ///   -only-testing:'KittyToolsTests/SnapshotProbeTests/language()'
  /// 英文图加 -testLanguage en -testRegion US 再跑一遍（多语言的每一批都这样出英文图）
  @Test(.enabled(if: directory != nil)) func language() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    for dark in [false, true] {
      try snapshot(
        GeneralTab(), size: NSSize(width: 640, height: 420), dark: dark,
        to: "\(out)/settings-language\(dark ? "-dark" : "").png")
    }
  }

  /// 主界面（Shell/HomePanel.swift，2026-10-29 拍板）。单独一个测试函数，几秒：
  ///   -only-testing:'KittyToolsTests/SnapshotProbeTests/home()'
  /// 面板的大小取模型算出来的（和真面板一样）。出：全开浅 / 深色（键盘选中「截图」、鼠标停在「启动器」上；插件收在最后
  /// 一节）、新装默认的五个功能（没有「插件」一节；产品体检 A5 之前少录制、多一行「1 个功能关着 · 管理…」）、只添加了一个插件（「插件」一节里一格）、
  /// 在录屏、有钉图（深色；两个开关开着也不占格子）、没添加便签、关掉录制、增强对比度（选中描边、发丝线）、
  /// 有新版本（底栏左边「更新到 x」，Updater 从环境给）、别的 App 开着安全输入（issue #27，浅：知道是谁 + 关着的功能；深：不知道是谁）
  @Test(.enabled(if: directory != nil)) func home() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    let all = Set(Feature.allCases)
    let keys: [HotKeyAction: String] = [
      .clipboard: "⌥C", .launcher: "⌥Space", .selectionTranslate: "⌥D", .inputTranslate: "⌥T",
      .screenshotTranslate: "⌥S", .screenshot: "⌥A", .screenshotLastRegion: "⌥X",
      .recognizeText: "⌥O", .screenRecord: "⌥R", .noteCapture: "⌥N",
    ]
    func model(
      _ state: LauncherItem.ActionState, off: Int = 0, selection: Int? = nil, hovered: Int? = nil
    ) -> HomeModel {
      HomeModel(
        sections: Home.sections(state: state, keys: keys), offCount: off, selection: selection,
        hovered: hovered)
    }
    func shot(_ name: String, _ view: some View, _ model: HomeModel, dark: Bool = false) throws {
      try snapshot(view, size: model.size, dark: dark, to: "\(out)/\(name).png")
    }
    var state = LauncherItem.ActionState()
    state.features = all
    for dark in [false, true] {
      let home = model(state, selection: 6, hovered: 1)
      try shot("home\(dark ? "-dark" : "")", HomeView(model: home), home, dark: dark)
    }
    for (name, plugins) in [("home-default", Set<Feature>()), ("home-plugin-one", [.reminders])] {
      var fresh = state
      fresh.features = Feature.core.union(plugins)
      let home = model(fresh, off: Home.offCount(enabled: fresh.features, available: all))
      try shot(name, HomeView(model: home), home)
    }
    var busy = LauncherItem.ActionState(
      recordingPaused: true, copyToTranslate: true, pinsHidden: false, recording: .screenRecord)
    busy.features = all
    let busyModel = model(busy)
    try shot("home-busy-dark", HomeView(model: busyModel), busyModel, dark: true)
    // 同步停了（第五轮体检 U1）：底栏「设置」前面一个橙色小圆点
    for dark in [false, true] {
      let trouble = HomeModel(
        sections: Home.sections(state: state, keys: keys), syncTrouble: true)
      try shot(
        "home-sync-trouble\(dark ? "-dark" : "")", HomeView(model: trouble), trouble, dark: dark)
    }
    var fewer = state
    fewer.features = all.subtracting([.notes, .record])
    let fewerModel = model(fewer, off: Home.offCount(enabled: fewer.features, available: all))
    try shot("home-features-off", HomeView(model: fewerModel), fewerModel)
    // 别的 App 开着安全输入、只带 ⌥ 的快捷键收不到（issue #27）：底下一行橙字，和关着的功能那一行一起；取不到是谁时（深色）
    let secure = HomeModel(
      sections: Home.sections(state: fewer, keys: keys),
      offCount: Home.offCount(enabled: fewer.features, available: all),
      secureInput: .init(holder: "Google Chrome"))
    try shot("home-secure-input", HomeView(model: secure), secure)
    let secureUnknown = HomeModel(
      sections: Home.sections(state: state, keys: keys), secureInput: .init(holder: nil))
    try shot("home-secure-input-dark", HomeView(model: secureUnknown), secureUnknown, dark: true)
    let contrast = model(state, selection: 0)
    try shot(
      "home-contrast",
      HomeView(model: contrast).environment(\._colorSchemeContrast, .increased), contrast)
    let updater = Updater(
      state: .available(
        .init(
          version: "0.7.1", archive: URL(string: "https://example.com/Kitty.zip")!,
          page: Updater.releasesPage)))
    let update = model(state)
    try shot("home-update", HomeView(model: update).environment(updater), update)
    // 这份 App 原地换不了（第五轮体检 E10）：底栏改成「到发布页下载 x」
    let stuck = Updater(
      state: .available(
        .init(
          version: "0.7.1", archive: URL(string: "https://example.com/Kitty.zip")!,
          page: Updater.releasesPage)), obstacle: .notInstalled)
    try shot("home-update-page", HomeView(model: update).environment(stuck), update)
  }

  /// 主界面自己挑、自己排（issue #60）：单色、藏掉几格 + 不分组 + 挪过先后、全藏光了，和 设置 › 通用 › 菜单栏 子页（临时偏好域：
  /// 藏了两格、单色、挪过先后）。单独一个函数，改这块时只跑它：-only-testing:'KittyToolsTests/SnapshotProbeTests/homeLayout()'
  @Test(.enabled(if: directory != nil)) func homeLayout() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    var state = LauncherItem.ActionState()
    state.features = Set(Feature.allCases)
    let keys: [HotKeyAction: String] = [
      .clipboard: "⌥C", .launcher: "⌥Space", .selectionTranslate: "⌥D", .inputTranslate: "⌥T",
      .screenshotTranslate: "⌥S", .screenshot: "⌥A", .screenshotLastRegion: "⌥X",
      .recognizeText: "⌥O", .screenRecord: "⌥R", .noteCapture: "⌥N",
    ]
    func shot(_ name: String, _ layout: Home.Layout, dark: Bool = false) throws {
      let sections = Home.sections(state: state, keys: keys, layout: layout)
      let model = HomeModel(sections: sections, emptied: sections.isEmpty && !layout.hidden.isEmpty)
      try snapshot(HomeView(model: model), size: model.size, dark: dark, to: "\(out)/\(name).png")
    }
    let custom = Home.Layout(
      order: ["clipboard", "screenshot", "recognizeText", "launcher"],
      hidden: ["screenshotLastRegion", "delayedScreenshot", "translateReplace", "noteNew"],
      grouped: false)
    try shot("home-custom", custom)
    try shot("home-custom-dark", custom, dark: true)
    let everything = Set(Home.sections(state: state, keys: keys).flatMap(\.tiles).map(\.id))
    try shot("home-emptied", Home.Layout(hidden: everything))
    // 放进来的启动器命令（第 3 批）：单独一节「命令」，在插件前面
    let commands = [
      ("bundled:script-dark.sh", "切换深色模式", "circle.lefthalf.filled"),
      ("bundled:script-uuid.sh", "UUID 生成器", "number.square"),
      ("builtin:port", "查看端口占用", "network"),
      ("builtin:ip", "IP 地址", "network"), ("system:lock", "锁定屏幕", "lock.fill"),
    ].map {
      Home.Tile(
        target: .command($0.0), title: $0.1, symbol: $0.2, color: Style.Family.command, key: nil)
    }
    for dark in [false, true] {
      let sections = Home.sections(state: state, keys: keys, commands: commands)
      let model = HomeModel(sections: sections)
      try snapshot(
        HomeView(model: model), size: model.size, dark: dark,
        to: "\(out)/home-commands\(dark ? "-dark" : "").png")
    }

    // 端口、IP 原地展开（第 4 批）：一行上了膛、一行没退出要强制、一行选中；IP 那一页
    func entry(_ pid: Int32, _ path: String, memory: Int64) -> Processes.Entry {
      Processes.Entry(pid: pid, memory: memory, path: path)
    }
    var docker = entry(812, "/Applications/Docker.app/Contents/MacOS/Docker", memory: 512_000_000)
    docker.app = .init(path: "/Applications/Docker.app", name: "Docker")
    let listeners = [
      Processes.Listener(
        entry: entry(41233, "/usr/local/bin/node", memory: 186_000_000), ports: [3000, 3001],
        directory: "~/work/blog"),
      Processes.Listener(entry: docker, ports: [5432, 6379], directory: nil),
      Processes.Listener(
        entry: entry(9921, "/usr/bin/python3", memory: 412_000_000), ports: [8000],
        directory: "~/ml/api"),
    ]
    for dark in [false, true] {
      let ports = HomeModel()
      ports.detail = .ports
      ports.apply(listeners)
      ports.detailSelection = 0
      ports.armed = 9921
      ports.stubborn = [812]
      try snapshot(
        HomeView(model: ports), size: ports.size, dark: dark,
        to: "\(out)/home-ports\(dark ? "-dark" : "").png")
    }
    let ip = HomeModel()
    ip.detail = .ip
    ip.addresses = [
      .init(
        id: "en0", title: "192.168.1.23", subtitle: "局域网 · Wi-Fi（en0）", payload: "192.168.1.23"),
      .init(id: "utun4", title: "10.8.0.6", subtitle: "内网 · VPN（utun4）", payload: "10.8.0.6"),
      .init(id: "public", title: "外网 IP", subtitle: "正在查询…", payload: nil),
    ]
    ip.detailNotice = "已复制"
    try snapshot(HomeView(model: ip), size: ip.size, dark: false, to: "\(out)/home-ip.png")
    let empty = HomeModel()
    empty.detail = .ports
    empty.loading = true
    try snapshot(
      HomeView(model: empty), size: empty.size, dark: true, to: "\(out)/home-ports-loading-dark.png"
    )

    let suite = TestDefaults.name("kitty-snapshot")
    let prefs = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    prefs.set("screenshotLastRegion\ndelayedScreenshot", forKey: Prefs.homeHidden)
    prefs.set("launcher\nclipboard", forKey: Prefs.homeOrder)
    prefs.set("builtin:port\nsystem:lock", forKey: Prefs.homeCommands)
    for dark in [false, true] {
      try snapshot(
        NavigationStack { MenuBarPage() }.settingsDefaults(prefs),
        size: NSSize(width: 640, height: 1400), dark: dark,
        to: "\(out)/settings-menubar\(dark ? "-dark" : "").png")
    }
    // 不分组、菜单栏图标换成彩色；图标藏着时「图标样式」那一行淡掉
    prefs.set(false, forKey: Prefs.homeGrouped)
    prefs.set(StatusItem.IconStyle.color.rawValue, forKey: Prefs.statusItemStyle)
    try snapshot(
      NavigationStack { MenuBarPage() }.settingsDefaults(prefs),
      size: NSSize(width: 640, height: 1400), dark: false,
      to: "\(out)/settings-menubar-ungrouped.png")
    // 「左键点图标」选了弹出菜单（2026-12-19）
    prefs.set(false, forKey: Prefs.homeOnLeftClick)
    try snapshot(
      NavigationStack { MenuBarPage() }.settingsDefaults(prefs),
      size: NSSize(width: 640, height: 700), dark: false,
      to: "\(out)/settings-menubar-click-menu.png")
    prefs.set(false, forKey: Prefs.statusItemVisible)
    try snapshot(
      NavigationStack { MenuBarPage() }.settingsDefaults(prefs),
      size: NSSize(width: 640, height: 700), dark: true,
      to: "\(out)/settings-menubar-icon-hidden-dark.png")
  }

  /// 选状态的面板（PLAN §10 第 4 批，Z13a Z14a）。单独一个测试函数：改这块面板时只跑它（十来秒）——
  ///   -only-testing:'KittyToolsTests/SnapshotProbeTests/statusPicker()'
  /// 卡片里的图标是表情的静止画面（第 5 批：卡片不动）。
  /// 面板的大小取排版算出来的（和真面板一样）。出：自带的 3 个状态浅 / 深色（选中第二张）、7 个折成两行（选中第二行的、
  /// 鼠标停在第一张上、有不带图标和标题很长的）、只有 1 个（面板不窄于两格）、20 个在矮屏上（卡片那一块滚动，默认选中
  /// 最后一张：一出来就滚到它）、设置 › 状态屏（多了「进入」那一组）、启动器里搜「状态屏」出来的那几行（表情当图标）；
  /// 放大（Z14a）的起点和半路：一块 1200 × 800 的「屏」正中摆着面板，真的状态屏画面铺满整屏、图层设上
  /// StatusScreenPanel.zoomStart 算的变换——起点那张里它正好盖住选中的卡片（面板真用的时候这一刻已经收起，这里留着对位置）
  @Test(.enabled(if: directory != nil)) func statusPicker() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    func shot(_ name: String, _ model: StatusPickerModel, dark: Bool = false) throws {
      try snapshot(
        StatusPickerView(model: model), size: model.layout.size, dark: dark,
        to: "\(out)/\(name).png")
    }
    let builtIn = StatusPreset.builtIn
    for dark in [false, true] {
      try shot(
        "status-picker\(dark ? "-dark" : "")", StatusPickerModel(presets: builtIn, selection: 1),
        dark: dark)
    }
    var meeting = StatusPreset.new(id: "meeting")
    meeting.title = "开会中"
    meeting.detail = "三点回来"
    var export = StatusPreset.new(id: "export")
    export.title = "正在导出年度报告的全部视频素材，请不要合上盖子也不要拔电源"
    export.symbol = "rocket"
    export.style = .dim
    var lunch = StatusPreset.new(id: "lunch")
    lunch.title = "吃饭去了"
    lunch.symbol = "hot-beverage"
    var night = StatusPreset.new(id: "night")
    night.title = "夜里跑训练"
    night.symbol = "sleeping-face"
    night.style = .blackout
    let seven = StatusPreset.sanitized(builtIn + [meeting, export, lunch, night])
    try shot("status-picker-two-rows", StatusPickerModel(presets: seven, selection: 5, hovered: 0))
    try shot("status-picker-one", StatusPickerModel(presets: [builtIn[2]]))
    let full = (1...StatusPreset.maxCount).map { index in
      var preset = StatusPreset.new(id: "p\(index)")
      preset.title = "状态 \(index)"
      preset.symbol = StatusEmoji.ids[index % StatusEmoji.ids.count]
      preset.style = StatusPreset.Look.allCases[index % 3]
      return preset
    }
    try shot(
      "status-picker-scrolled",
      StatusPickerModel(presets: full, selection: full.count - 1, maxHeight: 700))
    // 设置 › 状态屏：列表下面多了「进入」一组（开关读的是注册的默认值：关）
    let navigation = SettingsNavigation(defaults: nil)
    navigation.page = .statusScreen
    try snapshot(
      SettingsRoot(navigation: navigation) { _ in
        AnyView(StatusScreenTab(fixed: builtIn))
      } onboarding: {
        AnyView(EmptyView())
      }, size: NSSize(width: 780, height: 820), dark: false,
      to: "\(out)/settings-status-screen-enter.png")
    // 启动器里的状态行（搜「状态屏」）：图标是各自的表情，没选的是家族色块里「只有几行字」的符号
    let launcher = LauncherModel(
      usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [])
    launcher.boundHotKey = { $0.defaultHotKey }
    launcher.engines = { [] }
    launcher.actionState = { .init(statusPresets: Array(seven.prefix(5))) }
    launcher.query = "状态屏"
    try snapshot(
      LauncherPanelView(model: launcher),
      size: NSSize(width: 720, height: LauncherPanelView.height(for: launcher)), dark: false,
      to: "\(out)/launcher-status-presets.png")

    // 放大：屏外窗口里叠三层——假桌面、面板（摆在正中）、铺满的状态屏画面（图层按 zoomStart 缩到选中的卡片上）
    let desktop = try ScreenshotSnapshotTests.desktop()
    let model = StatusPickerModel(presets: builtIn, selection: 1)
    let screenSize = NSSize(width: 1200, height: 800)
    let window = NSWindow(
      contentRect: NSRect(origin: NSPoint(x: -20000, y: -20000), size: screenSize),
      styleMask: [.borderless], backing: .buffered, defer: false)
    window.appearance = NSAppearance(named: .aqua)
    let root = NSView(frame: NSRect(origin: .zero, size: screenSize))
    root.wantsLayer = true
    let backdrop = NSHostingView(rootView: Image(decorative: desktop, scale: 2))
    backdrop.frame = root.bounds
    let pickerFrame = NSRect(
      x: (screenSize.width - model.layout.size.width) / 2,
      y: (screenSize.height - model.layout.size.height) / 2, width: model.layout.size.width,
      height: model.layout.size.height)
    let picker = NSHostingView(
      rootView: StatusPickerView(model: model)
        .background(Color(nsColor: .windowBackgroundColor))
        .clipShape(.rect(cornerRadius: Style.Radius.panel, style: .continuous)))
    picker.frame = pickerFrame
    let startedAt = try #require(
      Calendar.current.date(
        from: DateComponents(year: 2026, month: 10, day: 10, hour: 14, minute: 2)))
    let screen = NSHostingView(
      rootView: StatusScreenView(
        screen: StatusScreen(showing: builtIn[1], startedAt: startedAt, elapsed: 0)))
    screen.sizingOptions = []
    screen.wantsLayer = true
    screen.frame = root.bounds
    for view in [backdrop, picker, screen] { root.addSubview(view) }
    window.contentView = root
    window.orderFront(nil)
    defer { window.orderOut(nil) }
    for _ in 0..<5 { RunLoop.main.run(until: Date.now.addingTimeInterval(0.1)) }
    // 选中的卡片的位置：画面报上来的是 SwiftUI 的 global 坐标（窗口内容区、原点左上；真面板里内容铺满窗口，
    // 所以就是面板里的位置，OverlayPanel.screenRect 再换成屏幕坐标）→ 这块「屏」的坐标（原点左下）
    let reported = try #require(model.cardFrames[1])
    let card = CGRect(
      x: reported.minX, y: screenSize.height - reported.maxY, width: reported.width,
      height: reported.height)
    // 报的是放大了 4% 之后的那一圈里面的卡片；它在面板的第二格里
    #expect(abs(reported.width - StatusPicker.card.width * StatusPicker.selectedScale) < 0.5)
    let cellLeft =
      pickerFrame.minX + StatusPicker.inset + StatusPicker.cell.width + StatusPicker.gap
    #expect(abs(reported.midX - (cellLeft + StatusPicker.cell.width / 2)) < 0.5)
    let layer = try #require(screen.layer)
    let start = StatusScreenPanel.zoomStart(from: card, to: screen.frame, about: layer.position)
    func grown(_ progress: CGFloat, to name: String) throws {
      // 半路：各分量在起点和原位之间线性取（弹簧走到这个进度时的样子）
      let lerp = { (from: CGFloat, to: CGFloat) in from + (to - from) * progress }
      CATransaction.begin()
      CATransaction.setDisableActions(true)
      layer.setAffineTransform(
        CGAffineTransform(
          a: lerp(start.a, 1), b: 0, c: 0, d: lerp(start.d, 1), tx: lerp(start.tx, 0),
          ty: lerp(start.ty, 0)))
      layer.cornerRadius = lerp(Style.Radius.card / start.a, 0)
      layer.masksToBounds = true
      CATransaction.commit()
      picker.isHidden = progress > 0
      RunLoop.main.run(until: Date.now.addingTimeInterval(0.1))
      let bitmap = try #require(root.bitmapImageRepForCachingDisplay(in: root.bounds))
      root.cacheDisplay(in: root.bounds, to: bitmap)
      try #require(bitmap.representation(using: .png, properties: [:]))
        .write(to: URL(filePath: "\(out)/\(name).png"))
    }
    try grown(0, to: "status-picker-grow-start")
    try grown(0.5, to: "status-picker-grow-half")
    try grown(1, to: "status-picker-grow-end")
  }

  /// 翻译浮窗：空态、结果（没有「翻译」按钮）、原文改过（弹出「翻译 ↩」）、复制即译状态胶囊 + 固定、
  /// 替换原文、查词、历史（分组 + 选中第三条 + 范围胶囊）、收藏范围、空历史、提示、长译文（卡内滚动 + 渐隐，
  /// 默认和 140% 字号）；「⋯」菜单是 NSMenu，屏外画不出来
  /// 便签（PLAN §10「便签」第 2 批）。单独一个测试函数：改便签的界面时只跑它（半分钟）——
  ///   -only-testing:'KittyToolsTests/SnapshotProbeTests/notes()'
  /// 便签都在内存库里（不碰用户的便签库和偏好），文件名都以 notes- 开头。出：
  /// 快速记一条——空的、有草稿（目的地一排纸色圆点）、选了已有的便签（浅 / 深）、打了十几行（到 8 行封顶、在框里滚）、
  /// 存不了时底栏的原因；
  /// 全部便签窗口——有便签（浅 / 深，各选一条不同纸色的）、最小窗口、还没有便签、搜索无结果、归档是空的、最近删除
  /// （只读）、正文到上限时底下那行警告、带标题栏和工具栏的真窗口（摆在屏外）；8 种纸色两套并排；
  /// 设置 › 便签（浅 / 深）、快捷键页的「便签」一节、速查表（页头的跳转胶囊 5 + 4，和拉长的全表）、
  /// 启动器里搜「便签」出来的三行；
  /// 第 6 批 Markdown（notes-window-markdown*、notes-markdown-paper-*）——标记都藏着的（浅 / 深）、光标所在的行
  /// 露出标记的（正文里的一行、标题那一行、选了几行）、四档字号、开关关掉的、8 种纸色两套各一张小图
  @Test(.enabled(if: directory != nil)) func notes() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    let now = Date.now
    func library() throws -> (store: NoteStore, ids: [String]) {
      let store = try NoteStore(db: Database(path: ":memory:"))
      // 倒着建：新建的排最前，建完就是下面这个顺序；颜色接着轮（6 条 6 种）
      let entries: [(title: String, body: String, ago: TimeInterval)] = [
        ("", "周五前交的东西\n☐ 周报\n☐ 报销单\n☑ 订会议室\n下午三点和设计过一遍首页的改动，记得带上数据。", 180),
        ("读书笔记", "「慢慢来，比较快」这句话放在重构上也成立：先把现有的行为用测试钉住，再一小步一小步地挪。", 3600 * 2),
        ("", "wifi 密码 kitty-2026", 3600 * 26),
        ("想法", "", 86_400 * 3),
        ("", "一条很长很长的标题，长到列表里的这一行放不下，后面要用省略号收住，看它和右边的时间挤不挤在一起", 86_400 * 9),
        ("", "Groceries: milk, eggs, bread", 86_400 * 40),
      ]
      for entry in entries.reversed() {
        store.create(body: entry.body, title: entry.title, now: now.addingTimeInterval(-entry.ago))
      }
      return (store, store.active.map(\.id))
    }

    // MARK: 快速记一条
    func capture(_ name: String, _ model: NoteCaptureModel, dark: Bool = false) throws {
      try snapshot(
        NoteCaptureView(model: model),
        size: NSSize(width: Style.listPanelWidth, height: model.height), dark: dark,
        to: "\(out)/notes-capture-\(name).png")
    }
    try capture("empty", NoteCaptureModel(store: try NoteStore(db: Database(path: ":memory:"))))
    let (store, ids) = try library()
    store.setPinned(true, of: ids[1])
    let draft = NoteCaptureModel(store: store)
    draft.draft = "下周一上午十点牙医\n带上上次的片子"
    try capture("draft", draft)
    // 新便签的标题：填了的、只填了标题的（「记下」亮着）
    let titled = NoteCaptureModel(store: store)
    titled.title = "周五的牙医"
    titled.draft = "上午十点，带上上次的片子"
    try capture("title", titled)
    let titleOnly = NoteCaptureModel(store: store)
    titleOnly.title = "只有标题的一条"
    try capture("title-only", titleOnly)
    try capture("title-only-dark", titleOnly, dark: true)
    for dark in [false, true] {
      let target = NoteCaptureModel(store: store)
      target.select(2)
      target.draft = "第 3 章：先加测试，再动代码"
      try capture("target\(dark ? "-dark" : "")", target, dark: dark)
    }
    let hovering = NoteCaptureModel(store: store)
    hovering.draft = "鼠标停在第四个圆点上"
    hovering.hovered = 4
    try capture("hover", hovering)
    let long = NoteCaptureModel(store: store)
    long.draft = (1...14).map { "第 \($0) 行：打到第九行起在框里滚" }.joined(separator: "\n")
    try capture("long", long)
    // 存不了：接在一条快到上限的便签后面
    let full = try NoteStore(db: Database(path: ":memory:"))
    full.create(body: String(repeating: "满", count: Note.maxBodyBytes / 3 - 2), title: "攒了一年的流水账")
    let refused = NoteCaptureModel(store: full)
    refused.select(1)
    refused.draft = "再记一句就超过上限了"
    #expect(refused.save() == .tooLong)
    try capture("too-long", refused)

    // MARK: 全部便签窗口
    let windowSize = NSSize(width: 940, height: 580)
    func window(
      _ name: String, _ model: NotesWindowModel, size: NSSize = windowSize, dark: Bool = false,
      prepare: ((NSView) -> Void)? = nil
    ) throws {
      // 这一组是列表视图（便签墙是下面的 notes-wall-*）
      model.layout = .list
      try snapshot(
        NotesWindowView(model: model), size: size, dark: dark,
        to: "\(out)/notes-window-\(name).png", prepare: prepare)
    }
    let model = NotesWindowModel(store: store)
    try window("list", model)
    // 多选（X6）：列表里勾了两条，右边写勾了几条、底下浮着整批操作的那一条
    model.setListSelection([ids[0], ids[2]])
    for dark in [false, true] { try window("marked\(dark ? "-dark" : "")", model, dark: dark) }
    model.clearMarks()
    model.selection = ids[1]
    try window("list-dark", model, dark: true)
    model.selection = ids[4]
    try window("min", model, size: NSSize(width: 720, height: 420))
    model.selection = ids[3]
    try window("blank-body", model)
    model.selection = ids[0]
    model.overflowed()
    try window("over-limit", model)
    model.query = "找不到的词"
    try window("search-empty", model)
    model.query = "周"
    try window("search", model)
    model.query = ""
    model.scope = .archive
    try window("archive-empty", model)
    model.scope = .trash
    try window("trash-empty", model)
    store.delete(ids[2], now: now.addingTimeInterval(-86_400 * 12))
    store.delete(ids[5], now: now.addingTimeInterval(-600))
    store.setArchived(true, of: ids[4])
    model.scope = .all
    model.scope = .trash
    for dark in [false, true] { try window("trash\(dark ? "-dark" : "")", model, dark: dark) }
    model.scope = .archive
    try window("archive", model)
    try window("empty", NotesWindowModel(store: try NoteStore(db: Database(path: ":memory:"))))

    // 第 5 批：任务——没做完 / 做完的（划线、变淡）、缩进的、做完的一长行折行、和普通行混排；列表行上的进度
    // （没做完的、全做完的）；四档字号各一张（方框和字的大小、行距）
    let tasks = try NoteStore(db: Database(path: ":memory:"))
    tasks.create(body: "☑ 都做完了\n☑ 这条也是", title: "全做完的", now: now.addingTimeInterval(-7200))
    tasks.create(body: "只有字，没有任务", now: now.addingTimeInterval(-3600))
    let todo = tasks.create(
      body:
        "周五前交的东西 Abc\n☐ 周报 Report\n☑ 订会议室 Done\n  ☐ 缩进的子任务\n  ☑ 做完的子任务\n"
        + "☑ 一条做完的很长的任务，长到一行放不下要折到第二行，看划线和变淡是不是整段都有、行距是不是还一样\n"
        + "☐ 报销单\n- 普通的列表项\n下午三点和设计过一遍首页的改动 plain line。",
      now: now.addingTimeInterval(-120))
    let tasksModel = NotesWindowModel(store: tasks)
    tasksModel.selection = todo.id
    for dark in [false, true] {
      try window("tasks\(dark ? "-dark" : "")", tasksModel, dark: dark)
    }
    for size in Prefs.notesFontSizeChoices where size != 15 {
      let suite = TestDefaults.name("kitty-snapshot-notes-size")
      let sized = try #require(UserDefaults(suiteName: suite))
      defer { TestDefaults.remove(suite) }
      sized.set(size, forKey: Prefs.notesFontSize)
      try snapshot(
        NotesWindowView(model: tasksModel).settingsDefaults(sized), size: windowSize,
        dark: false, to: "\(out)/notes-window-tasks-\(size).png")
    }

    // 第 6 批：Markdown——标记都藏着的（浅 / 深）、光标所在的行露出标记的（一行、选了几行）、四档字号、
    // 开关关掉的（原样显示，任务照常）、8 种纸色两套各一张（光标在第一行：露出来的标记、引用的竖线、代码的底）
    let markdown = try NoteStore(db: Database(path: ":memory:"))
    let styled = markdown.create(body: Self.markdownSample, now: now.addingTimeInterval(-90))
    let markdownModel = NotesWindowModel(store: markdown)
    markdownModel.selection = styled.id
    let sample = Self.markdownSample as NSString
    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      try window("markdown\(suffix)", markdownModel, dark: dark)
      try window(
        "markdown-caret\(suffix)", markdownModel, dark: dark,
        prepare: Self.reveal(NSRange(location: sample.range(of: "粗体").location, length: 0)))
    }
    try window(
      "markdown-selection", markdownModel,
      prepare: Self.reveal(
        NSRange(
          location: sample.range(of: "项目主页").location,
          length: sample.range(of: "第二行引用").location - sample.range(of: "项目主页").location)))
    try window("markdown-heading-caret", markdownModel, prepare: Self.reveal(NSRange()))
    for size in Prefs.notesFontSizeChoices where size != 15 {
      let suite = TestDefaults.name("kitty-snapshot-notes-markdown")
      let sized = try #require(UserDefaults(suiteName: suite))
      defer { TestDefaults.remove(suite) }
      sized.set(size, forKey: Prefs.notesFontSize)
      try snapshot(
        NotesWindowView(model: markdownModel).settingsDefaults(sized), size: windowSize,
        dark: false, to: "\(out)/notes-window-markdown-\(size).png")
    }
    let plainSuite = TestDefaults.name("kitty-snapshot-notes-markdown-off")
    let plain = try #require(UserDefaults(suiteName: plainSuite))
    defer { TestDefaults.remove(plainSuite) }
    plain.set(false, forKey: Prefs.notesMarkdown)
    try snapshot(
      NotesWindowView(model: markdownModel).settingsDefaults(plain), size: windowSize,
      dark: false, to: "\(out)/notes-window-markdown-off.png")
    // 8 种预设之后是 4 种自定义的（便签未来计划 B2：浅蓝原样当纸、深蓝提亮、纯红、灰），文件名 custom-0…3
    let customs = [0xC2DFF8, 0x203040, 0xFF0000, 0x808080].map(Note.custom(rgb:))
    for (index, color) in (Array(0..<Note.colorCount) + customs).enumerated() {
      var note = Note(
        id: "纸色\(index)", body: Self.markdownPaperSample, createdAt: now, modifiedAt: now)
      note.color = color
      let name = index < Note.colorCount ? "\(index)" : "custom-\(index - Note.colorCount)"
      for dark in [false, true] {
        try snapshot(
          NoteBodyField(note: note, fontSize: 15, margin: 14, setBody: { _ in }, onOverflow: {})
            .background(NotePaper.of(color: color).paper),
          size: NSSize(width: 330, height: 300), dark: dark,
          to: "\(out)/notes-markdown-paper-\(name)\(dark ? "-dark" : "").png",
          prepare: Self.reveal(NSRange(location: 4, length: 0)))
      }
    }

    // 第 8 批之后的一轮：块格式（标题 1–3、引用、有序 / 无序列表、代码块）和合并成一段的颜色。
    // 「格式」子菜单展开的样子系统菜单在屏外画不出来，改成看正文
    for dark in [false, true] {
      let note = Note(
        id: "合并格式", body: Self.mergedFormatSample, createdAt: now, modifiedAt: now)
      try snapshot(
        NoteBodyField(note: note, fontSize: 15, margin: 14, setBody: { _ in }, onOverflow: {})
          .background(NotePaper.all[0].paper),
        size: NSSize(width: 360, height: 420), dark: dark,
        to: "\(out)/notes-markdown-merged\(dark ? "-dark" : "").png")
    }

    // 第 7 批：行内图片——正文里一张图（浅 / 深）、行内图和字同行、选中带把手、文件找不到的占位框。
    // 图片是测试现画的（输出目录下的 notes-images/，不进仓库）；缩略图第一次画的时候才开始解，所以同一个名字出两次
    // （第一次画的是纸色，第二次才是图）
    let imageDirectory = URL(filePath: "\(out)/notes-images")
    try FileManager.default.createDirectory(at: imageDirectory, withIntermediateDirectories: true)
    let imageStore = NoteImageStore(directory: imageDirectory)
    func addImage(_ width: Int, _ height: Int, _ ext: String = "png") throws -> NoteImages.Image {
      let id = UUID()
      let url = imageDirectory.appending(path: "\(id.uuidString).\(ext)")
      try NoteImageFixture.data(type: ext == "png" ? .png : .jpeg, width: width, height: height)
        .write(to: url)
      let size = try #require(NoteImageStore.readSize(at: url))
      let image = NoteImages.Image(id: id, ext: ext, width: nil)
      imageStore.remember(NoteImageStore.Stored(image: image, size: size))
      return image
    }
    let photo = try addImage(600, 300)
    let small = try addImage(160, 120)
    // 快速记一条贴了图（X5）：正文下面一排缩略图（缩略图在后台解，屏外这一帧可能还是灰块）
    let pictured = try NoteStore(db: Database(path: ":memory:"))
    pictured.images = imageStore
    for dark in [false, true] {
      let withImages = NoteCaptureModel(store: pictured)
      withImages.restore(
        .init(body: "截图里那个按钮的位置", images: [photo, small].map(NoteImages.token)))
      try capture("images\(dark ? "-dark" : "")", withImages, dark: dark)
    }
    let missing = NoteImages.Image(id: UUID(), ext: "png", width: nil)
    let imageNotes = try NoteStore(db: Database(path: ":memory:"))
    imageNotes.images = imageStore
    let alone = imageNotes.create(
      body: "图片这一行\n\(NoteImages.token(photo))\n图片下面的一行字",
      now: now.addingTimeInterval(-60))
    let inLine = imageNotes.create(
      body:
        // 图和字同一行的**不放在第一行**（2026-10-17 用户真机报：第一行看不出来，往下的图片行上的字被推到行外面）
        "图和字同一行\n前面\(NoteImages.token(NoteImages.Image(id: small.id, ext: small.ext, width: 120)))后面还有字，看图和字是不是坐在同一条基线上\n"
        + "\(NoteImages.token(NoteImages.Image(id: small.id, ext: small.ext, width: 80)))12312323123\n最后一行",
      now: now.addingTimeInterval(-120))
    let broken = imageNotes.create(
      body: "文件找不到的：\n\(NoteImages.token(missing))", now: now.addingTimeInterval(-180))
    let imageModel = NotesWindowModel(store: imageNotes)
    func imageTokenRange(_ body: String) -> NSRange {
      NoteImages.matches(in: body as NSString).first?.range ?? NSRange()
    }
    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      imageModel.selection = alone.id
      for _ in 0..<2 { try window("image\(suffix)", imageModel, dark: dark) }
      imageModel.selection = inLine.id
      for _ in 0..<2 { try window("image-inline\(suffix)", imageModel, dark: dark) }
    }
    imageModel.selection = broken.id
    for _ in 0..<2 {
      try window(
        "image-missing", imageModel,
        prepare: { root in
          guard let editor = NotesWindow.editor(in: root),
            let manager = editor.layoutManager, let container = editor.textContainer
          else { return }
          // 这一条便签的正文先排出来（图按行片段宽量尺寸；调试输出已经删掉）
          manager.ensureLayout(for: container)
        })
    }
    // 选中：一圈描边 + 右下角的拖动把手
    imageModel.selection = alone.id
    for _ in 0..<2 {
      // 编辑器里图片就是一个字：存的形式里令牌开头的位置就是那个附件字符的位置
      try window(
        "image-selected", imageModel,
        prepare: Self.reveal(NSRange(location: imageTokenRange(alone.body).location, length: 1)))
    }

    // 2026-10-16 评审后：比正文宽的图（F3：缩到可用宽、不压上一行）、图后面接着打长字折行（F16②：折出来的行
    // 是正文行高）、深色的选中描边和占位框
    let wide = try addImage(1440, 900)
    let wideNote = imageNotes.create(
      body: "宽图这一行\n\(NoteImages.token(wide))\n后面的一行字", now: now.addingTimeInterval(-240))
    let wrapped = imageNotes.create(
      body: "\(NoteImages.token(photo)) " + String(repeating: "图后面接着打的一长串字，", count: 12),
      now: now.addingTimeInterval(-300))
    imageModel.selection = wideNote.id
    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      for _ in 0..<2 { try window("image-wide\(suffix)", imageModel, dark: dark) }
    }
    imageModel.selection = wrapped.id
    for _ in 0..<2 { try window("image-wrapped", imageModel) }
    imageModel.selection = alone.id
    try window(
      "image-selected-dark", imageModel, dark: true,
      prepare: Self.reveal(NSRange(location: imageTokenRange(alone.body).location, length: 1)))
    imageModel.selection = broken.id
    for _ in 0..<2 { try window("image-missing-dark", imageModel, dark: true) }
    // 便签未来计划 D2：裁切层（锁 4:3：左右两边压暗）浅深各一、窗口最小时一张
    func crop(_ root: NSView) {
      guard let editor = NotesWindow.editor(in: root), let container = editor.textContainer
      else { return }
      editor.layoutManager?.ensureLayout(for: container)
      editor.beginImageCrop(at: imageTokenRange(alone.body).location)
      editor.imageCrop?.choose(ratioAt: 3)
    }
    imageModel.selection = alone.id
    for dark in [false, true] {
      for _ in 0..<2 {
        try window("image-crop\(dark ? "-dark" : "")", imageModel, dark: dark, prepare: crop)
      }
    }
    for _ in 0..<2 {
      try window("image-crop-min", imageModel, size: NotesWindow.minSize, prepare: crop)
    }

    // 手测反馈第 4 批：行距三档（标题、正文折行、任务、列表、引用、代码块混排；标准档就是 spacing-standard）、
    // 代码块（光标不在块里 / 在块里，浅深）、空的正文的占位和第一个字对齐（placeholder：占位 + 同一个位置打了字的
    // 另一条，两张对着看）
    let mixed = try NoteStore(db: Database(path: ":memory:"))
    let mix = mixed.create(body: Self.spacingSample, now: now.addingTimeInterval(-60))
    let mixModel = NotesWindowModel(store: mixed)
    mixModel.layout = .list
    mixModel.selection = mix.id
    let mixText = Self.spacingSample as NSString
    for spacing in NoteStyles.Spacing.allCases {
      let suite = TestDefaults.name("kitty-snapshot-notes-spacing")
      let spaced = try #require(UserDefaults(suiteName: suite))
      defer { TestDefaults.remove(suite) }
      spaced.set(spacing.rawValue, forKey: Prefs.notesLineSpacing)
      try snapshot(
        NotesWindowView(model: mixModel).settingsDefaults(spaced), size: windowSize,
        dark: false, to: "\(out)/notes-window-spacing-\(spacing.rawValue).png")
    }
    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      try window("code\(suffix)", mixModel, dark: dark)
      try window(
        "code-caret\(suffix)", mixModel, dark: dark,
        prepare: Self.reveal(NSRange(location: mixText.range(of: "let total").location, length: 0)))
    }
    try window(
      "spacing-heading-caret", mixModel,
      prepare: Self.reveal(NSRange(location: mixText.range(of: "待办").location, length: 0)))
    let placeholder = try NoteStore(db: Database(path: ":memory:"))
    let typed = placeholder.create(body: "写点什么…", title: "打了字的", now: now.addingTimeInterval(-30))
    let empty = placeholder.create(body: "", title: "空的", now: now)
    let placeholderModel = NotesWindowModel(store: placeholder)
    for (name, id) in [("placeholder", empty.id), ("placeholder-typed", typed.id)] {
      placeholderModel.selection = id
      try window(name, placeholderModel)
    }

    // 手测反馈第 3 批：正文的滚动条。系统「根据鼠标或触控板自动」连着鼠标时是常显的老式滚动条：强制成老式的出图。
    // 挂在图层树里的滚动条由系统的图层画，屏外出图拍不到轨道——前后对照另出一张 notes-scroller-legacy-compare：
    // 不挂层的纸上并排画系统原样的老式滚动条（左，改之前：一条浅色的轨道）和 NoteScroller（右，只有滑块）
    let tall = try NoteStore(db: Database(path: ":memory:"))
    let longNote = tall.create(
      body: (1...40).map { "第 \($0) 行：内容超出正文框，右边该有滚动条" }.joined(separator: "\n"),
      title: "很长的一条", now: now.addingTimeInterval(-60))
    let longModel = NotesWindowModel(store: tall)
    longModel.selection = longNote.id
    func legacy() -> (NSView) -> Void {
      { root in
        guard let scroll = NotesWindow.editor(in: root)?.enclosingScrollView else { return }
        scroll.scrollerStyle = .legacy
        scroll.tile()
      }
    }
    for dark in [false, true] {
      try window("scroller-legacy\(dark ? "-dark" : "")", longModel, dark: dark, prepare: legacy())
    }
    for dark in [false, true] where Self.wants("\(out)/notes-scroller-legacy-compare.png") {
      let paper = PaperFill(color: NotePaper.all[0].paperColor)
      paper.frame = NSRect(x: 0, y: 0, width: 100, height: 240)
      paper.appearance = NSAppearance(named: dark ? .darkAqua : .aqua)
      for (index, scroller) in [NSScroller(), NoteScroller()].enumerated() {
        scroller.scrollerStyle = .legacy
        scroller.frame = NSRect(
          x: 20 + 45 * CGFloat(index), y: 10,
          width: NSScroller.scrollerWidth(for: .regular, scrollerStyle: .legacy), height: 220)
        scroller.isEnabled = true
        scroller.knobProportion = 0.3
        scroller.doubleValue = 0.2
        paper.addSubview(scroller)
      }
      let bitmap = try #require(paper.bitmapImageRepForCachingDisplay(in: paper.bounds))
      paper.cacheDisplay(in: paper.bounds, to: bitmap)
      try #require(bitmap.representation(using: .png, properties: [:])).write(
        to: URL(filePath: "\(out)/notes-scroller-legacy-compare\(dark ? "-dark" : "").png"))
    }

    // 带标题栏的真窗口：工具栏只有它有（上面那些是内容区）。摆在屏外，连标题栏一起出图
    model.scope = .all
    for (trash, wall) in [(false, false), (true, false), (false, true)]
    where Self.wants("\(out)/notes-window-toolbar.png")
      || (wall && Self.wants("\(out)/notes-wall-toolbar.png"))
    {
      model.scope = trash ? .trash : .all
      model.layout = wall ? .wall : .list
      let titled = OffscreenTitledWindow(
        contentViewController: .windowContent(NotesWindowView(model: model)))
      titled.title = HotKeyAction.noteAll.title  // 同 NotesWindow.init（标题的桥接要等第一次变化）
      titled.styleMask = [.titled, .closable, .miniaturizable, .resizable, .fullSizeContentView]
      titled.toolbarStyle = .unified
      titled.appearance = NSAppearance(named: .aqua)
      titled.setContentSize(windowSize)
      titled.setFrameOrigin(NSPoint(x: -20000, y: -20000))
      titled.orderFront(nil)
      defer { titled.orderOut(nil) }
      #expect(titled.screen == nil)  // 没被挪进屏幕里
      for _ in 0..<8 { RunLoop.main.run(until: Date.now.addingTimeInterval(0.1)) }
      let frame = try #require(titled.contentView?.superview)
      let bitmap = try #require(frame.bitmapImageRepForCachingDisplay(in: frame.bounds))
      frame.cacheDisplay(in: frame.bounds, to: bitmap)
      try #require(bitmap.representation(using: .png, properties: [:])).write(
        to: URL(
          filePath: wall
            ? "\(out)/notes-wall-toolbar.png"
            : "\(out)/notes-window-toolbar\(trash ? "-trash" : "").png"))
      // 工具栏上的项：和右键菜单同名
      let labels = titled.toolbar?.items.map(\.label) ?? []
      print("notes toolbar (\(trash ? "trash" : "all")):", labels)
    }

    // 2026-10-15 便签墙（notes-wall-*）：默认的显示方式。卡片高随内容、按宽度排几列（窄 2 / 默认 3 / 宽 5 列）、
    // 固定的一段在前、带任务和 Markdown 的、选中的（中性的选中底、立正）、拖着 / 鼠标停着时抬起来的那一张（单独出：
    // 悬停是追踪区报的，屏外摆不出来）、编辑卡开着（浅深、最近删除里只读的）、空状态、没搜到、8 种纸色两套
    let wallStore = try NoteStore(db: Database(path: ":memory:"))
    wallStore.images = imageStore
    let wallEntries: [(title: String, body: String, ago: TimeInterval)] = [
      ("", "周五前交的东西\n☐ 周报\n☐ 报销单\n☑ 订会议室\n☑ 交房租\n下午三点和设计过一遍首页的改动。", 180),
      ("读书笔记", "「慢慢来，比较快」这句话放在重构上也成立：先把现有的行为用测试钉住，再一小步一小步地挪。", 3600 * 2),
      ("", "wifi 密码 kitty-2026", 3600 * 26),
      (
        "发布清单",
        "## 打包前\n- 改版本号，补**更新日志**\n- 跑一遍 `build-dmg.sh`\n> 不公证，说明里写上「仍要打开」\n```\nmacos/build-dmg.sh\n```\n## 之后\n- 打 tag、传两个文件",
        3600 * 5
      ),
      ("想法", "", 86_400 * 3),
      (
        "", "Groceries: milk, eggs, bread, *two* kinds of cheese and some ~~cookies~~ fruit",
        86_400 * 4
      ),
      (
        "会议纪要 10/14",
        "参加的人：设计、前端、我\n结论：\n1. 首页的卡片改成两列\n2. 搜索框挪到顶上\n3. 下周三之前给出第二版\n剩下的问题：空状态的插画还没定，先用符号顶着；深色模式下的阴影要再看一遍；动效的曲线按现有的几条，不新造。还有一些很长很长的备注写在这里，看它在卡片底下截断渐隐的样子。再多写几行凑一凑高度，再多写几行凑一凑高度。",
        86_400 * 6
      ),
      ("", "一条很长很长的标题，长到卡片上一行放不下，要折到第二行，再长就在第二行末尾用省略号收住，看看是什么样子", 86_400 * 9),
      ("周末", "☐ 洗车\n☐ 买花", 86_400 * 12),
      ("", "电话 138-0000-0000（快递）", 86_400 * 20),
    ]
    for entry in wallEntries.reversed() {
      wallStore.create(
        body: entry.body, title: entry.title, now: now.addingTimeInterval(-entry.ago))
    }
    let wallIDs = wallStore.active.map(\.id)
    wallStore.setPinned(true, of: wallIDs[1])
    wallStore.setPinned(true, of: wallIDs[3])
    func wall(
      _ name: String, _ model: NotesWindowModel, size: NSSize = windowSize, dark: Bool = false
    ) throws {
      model.layout = .wall
      try snapshot(
        NotesWindowView(model: model), size: size, dark: dark, to: "\(out)/notes-wall-\(name).png")
    }
    let wallModel = NotesWindowModel(store: wallStore)
    for dark in [false, true] { try wall(dark ? "dark" : "light", wallModel, dark: dark) }
    // 多选（X6）：墙上 ⌘ 点了三张
    _ = wallModel.click(wallIDs[2], modifiers: .command)
    _ = wallModel.click(wallIDs[5], modifiers: .command)
    try wall("marked", wallModel)
    wallModel.clearMarks()
    // 第 7 批：卡片顶上那张缩略图（单独一面墙：两张卡片都在可见区里）
    let wallImages = try NoteStore(db: Database(path: ":memory:"))
    wallImages.images = imageStore
    wallImages.create(
      body: "这张有图：\n\(NoteImages.token(photo))\n下面还有一行字", now: now)
    wallImages.create(body: "这张没有图\n就是一行普通的字", now: now.addingTimeInterval(-60))
    // 墙卡片那张缩略图先在后台解好：屏外出图时 .task 的那一轮状态更新来不及回来（画的是纸色）
    let scale = NSScreen.main?.backingScaleFactor ?? 2
    let wallPixel = NoteImageThumbnails.pixel(
      for: CGSize(width: NoteWall.textWidth, height: NoteImageLayout.thumbnailMaxHeight),
      scale: scale)
    let wallKey = NoteImageThumbnails.key(photo.id, pixel: wallPixel)
    _ = NoteImageThumbnails.image(
      for: imageStore.url(for: photo.id, ext: photo.ext), id: photo.id, maxPixel: wallPixel,
      ready: {})
    for _ in 0..<200 where NoteImageThumbnails.peek(key: wallKey) == nil {
      RunLoop.main.run(until: Date.now.addingTimeInterval(0.02))
    }
    #expect(NoteImageThumbnails.peek(key: wallKey) != nil, "缩略图该解好了")
    let wallImageModel = NotesWindowModel(store: wallImages)
    for dark in [false, true] {
      // 缩略图在第一次画的时候才开始解：同一个名字出两次，第二次才是图（第一次画的是纸色）
      for _ in 0..<2 { try wall("image\(dark ? "-dark" : "")", wallImageModel, dark: dark) }
    }
    try wall("narrow", wallModel, size: NSSize(width: 720, height: 420))
    try wall("wide", wallModel, size: NSSize(width: 1280, height: 760))
    try wall("wide-dark", wallModel, size: NSSize(width: 1280, height: 760), dark: true)
    wallModel.selection = wallIDs[6]
    try wall("selected", wallModel)
    // 拖着 / 鼠标停着：立正、放大一点、往上抬、阴影加深
    for dark in [false, true] where Self.wants("\(out)/notes-wall-lifted.png") {
      let note = try #require(wallStore.note(wallIDs[0]))
      let card = wallStore.wallCard(of: note, markdown: true)
      try snapshot(
        HStack(spacing: 40) {
          WallCard(
            note: note, card: card, summary: wallStore.summary(of: note), tilt: -1.6,
            isSelected: false, isDragged: false
          )
          .frame(width: NoteWall.cardWidth, height: card.height)
          WallCard(
            note: note, card: card, summary: wallStore.summary(of: note), tilt: -1.6,
            isSelected: false, isDragged: true
          )
          .frame(width: NoteWall.cardWidth, height: card.height)
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .background(Color(nsColor: .windowBackgroundColor)),
        size: NSSize(width: 600, height: card.height + 80), dark: dark,
        to: "\(out)/notes-wall-lifted\(dark ? "-dark" : "").png")
    }
    // 编辑卡开着：后面一层暗、中央是列表右栏那一套编辑区
    wallModel.open(wallIDs[3], focus: false)
    for dark in [false, true] { try wall("open\(dark ? "-dark" : "")", wallModel, dark: dark) }
    try wall("open-narrow", wallModel, size: NSSize(width: 720, height: 420))
    wallModel.collapse()
    // 最近删除：卡片只读，打开的编辑卡也是，右下角「放回」「永久删除…」
    wallStore.delete(wallIDs[5], now: now.addingTimeInterval(-3600))
    wallStore.delete(wallIDs[8], now: now.addingTimeInterval(-86_400 * 3))
    wallModel.scope = .trash
    try wall("trash", wallModel)
    wallModel.open(wallIDs[5], focus: false)
    try wall("trash-open", wallModel)
    wallModel.scope = .all
    wallModel.query = "找不到的词"
    try wall("search-empty", wallModel)
    wallModel.query = ""
    try wall("empty", NotesWindowModel(store: try NoteStore(db: Database(path: ":memory:"))))
    // 8 种纸色两套：每种一张
    let papers = try NoteStore(db: Database(path: ":memory:"))
    for (index, paper) in NotePaper.all.enumerated().reversed() {
      let note = papers.create(
        body: "\(paper.name)色的便签\n☐ 一条任务\n☑ 做完的任务\n**粗体** 和 `代码`\n> 一行引用",
        now: now.addingTimeInterval(-Double(index) * 600))
      papers.setColor(index, of: note.id, now: now.addingTimeInterval(-Double(index) * 600))
    }
    for dark in [false, true] {
      try wall(
        "papers\(dark ? "-dark" : "")", NotesWindowModel(store: papers),
        size: NSSize(width: 1080, height: 640), dark: dark)
    }

    // 第 8 批：任务的五种状态、六种文字颜色（浅 / 深、叠在粗体 / 链接 / 引用 / 标题里、光标那一行露出标记）、
    // 便签墙卡片上的颜色和状态
    let states = try NoteStore(db: Database(path: ":memory:"))
    let five = states.create(
      body:
        "周五前交的东西\n☐ 待办\n◧ 进行中\n▣ 紧急\n☑ 完成（划掉、变淡）\n☒ 取消（划掉、变淡）\n"
        + "☐ 一个很长很长的任务，长到一行放不下要折到第二行，看方框和后面的字是不是还对得齐",
      title: "五种状态", now: now.addingTimeInterval(-120))
    let stateModel = NotesWindowModel(store: states)
    stateModel.selection = five.id
    for dark in [false, true] {
      try window("states\(dark ? "-dark" : "")", stateModel, dark: dark)
    }
    let colorful = states.create(
      body:
        "[红]{red} [橙]{orange} [绿]{green} [蓝]{blue} [紫]{purple} [灰]{gray}\n"
        + "[**粗体也红**]{red} [[链接也蓝](https://a.b)]{blue} [引用里的绿]{green}\n"
        + "# [标题里的紫]{purple}\n> [引用里的橙]{orange} 和普通字\n"
        + "默认颜色的字",
      title: "文字颜色", now: now.addingTimeInterval(-60))
    let colorModel = NotesWindowModel(store: states)
    colorModel.selection = colorful.id
    for dark in [false, true] {
      try window("colors\(dark ? "-dark" : "")", colorModel, dark: dark)
    }
    // 光标在上了色的那一行：`[` 和 `]{red}` 露出来（屏外的窗口不当 key，直接告诉编辑器）
    try window(
      "colors-caret", colorModel,
      prepare: Self.reveal(
        NSRange(
          location: (colorful.body as NSString).range(of: "红").location, length: 0)))
    let stateWallModel = NotesWindowModel(store: states)
    stateWallModel.layout = .wall
    stateWallModel.selection = five.id
    try snapshot(
      NotesWindowView(model: stateWallModel), size: NSSize(width: 940, height: 640), dark: false,
      to: "\(out)/notes-wall-colors-states.png")

    // 8 种纸色两套并排：纸、色条、墨、次要的字、圆点
    for dark in [false, true] {
      try snapshot(
        NotePaperProbe(), size: NSSize(width: 880, height: 150), dark: dark,
        to: "\(out)/notes-papers\(dark ? "-dark" : "").png")
    }

    // MARK: 设置、快捷键、速查表、启动器
    let navigation = SettingsNavigation(defaults: nil)  // 换页不写用户的偏好
    let hotKeys = HotKeyCenter()
    let settings = SettingsRoot(navigation: navigation) { page in
      page == .hotkeys
        ? AnyView(HotkeysTab(center: hotKeys, startKind: .plugins))
        : AnyView(NotesTab(openNotes: {}, notes: { states }))
    } onboarding: {
      AnyView(EmptyView())
    }
    navigation.page = .notes
    for dark in [false, true] {
      try snapshot(
        settings, size: NSSize(width: 780, height: 600), dark: dark,
        to: "\(out)/notes-settings\(dark ? "-dark" : "").png")
    }
    try snapshot(
      settings, size: NSSize(width: 700, height: 460), dark: false,
      to: "\(out)/notes-settings-min.png")
    // 第 8 批：「数据」那组的两行导出 / 导入（便签能用时按钮才亮；窗口拉高看全）
    try snapshot(
      SettingsRoot(navigation: navigation) { page in
        page == .hotkeys
          ? AnyView(HotkeysTab(center: hotKeys))
          : AnyView(NotesTab(openNotes: {}, notes: { states }))
      } onboarding: {
        AnyView(EmptyView())
      },
      size: NSSize(width: 640, height: 1320), dark: false,
      to: "\(out)/notes-settings-data.png")
    navigation.page = .hotkeys
    try snapshot(
      settings, size: NSSize(width: 780, height: 1120), dark: false,
      to: "\(out)/notes-settings-hotkeys.png")
    // 速查表从便签页点开：停在便签那一类（默认大小的 sheet，另出一张拉长的看全四组）
    let sheetHeight = ShortcutsButton.sheetHeight(available: 600 - 52)
    for (name, height, dark) in [
      ("shortcuts", sheetHeight, false), ("shortcuts-dark", sheetHeight, true),
      ("shortcuts-full", 3200, false),
    ] {
      try snapshot(
        ShortcutsSheet(page: .notes), size: NSSize(width: ShortcutsSheet.width, height: height),
        dark: dark, to: "\(out)/notes-\(name).png")
    }
    let launcher = LauncherModel(
      usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [])
    launcher.boundHotKey = { $0.defaultHotKey }
    launcher.engines = { [] }
    launcher.query = "便签"
    for dark in [false, true] {
      try snapshot(
        LauncherPanelView(model: launcher),
        size: NSSize(width: 720, height: LauncherPanelView.height(for: launcher)), dark: dark,
        to: "\(out)/notes-launcher\(dark ? "-dark" : "").png")
    }
  }

  /// 便签第 3 批「屏幕边缘那叠」（文件名都以 notes-deck- 开头；只跑这一个函数约一分钟）：药丸（1 / 6 / 20 条，左右两边）、
  /// 扇出的一列（两种样式 × 三档大小、「+N」和它展开后、固定的、长标题和中英混排、鼠标停着的、左边、深色）、预览卡、
  /// 打开的便签（四种大小、浅深、左边、固定、操作菜单和颜色那一级、打到上限、空白的）、设置 › 便签「屏幕边缘」一组
  /// （总开关开和关、深色、只有一块屏），另有一张全部便签窗口（编辑区抽成共用件之后和第 2 批的图逐像素对）；
  /// 第 6 批 Markdown：打开的便签（open-markdown*：标记藏着的 / 光标行露着的，浅深、左边特大）、预览卡和标签上
  /// 不带标记的标题（preview-markdown）
  @Test(.enabled(if: directory != nil)) func notesDeck() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    let now = Date.now
    typealias Entry = (title: String, body: String, ago: TimeInterval)
    // 和 notes() 里那 6 条一样（全部便签窗口那张图要和第 2 批的对得上）
    let six: [Entry] = [
      ("", "周五前交的东西\n☐ 周报\n☐ 报销单\n☑ 订会议室\n下午三点和设计过一遍首页的改动，记得带上数据。", 180),
      ("读书笔记", "「慢慢来，比较快」这句话放在重构上也成立：先把现有的行为用测试钉住，再一小步一小步地挪。", 3600 * 2),
      ("", "wifi 密码 kitty-2026", 3600 * 26),
      ("想法", "", 86_400 * 3),
      ("", "一条很长很长的标题，长到列表里的这一行放不下，后面要用省略号收住，看它和右边的时间挤不挤在一起", 86_400 * 9),
      ("", "Groceries: milk, eggs, bread", 86_400 * 40),
    ]
    func library(_ entries: [Entry]) throws -> (store: NoteStore, ids: [String]) {
      let store = try NoteStore(db: Database(path: ":memory:"))
      // 倒着建：新建的排最前，建完就是 entries 的顺序；颜色接着轮
      for entry in entries.reversed() {
        store.create(body: entry.body, title: entry.title, now: now.addingTimeInterval(-entry.ago))
      }
      return (store, store.active.map(\.id))
    }
    func many(_ count: Int) -> [Entry] {
      (1...count).map { ("第 \($0) 条", "内容 \($0)", Double($0) * 60) }
    }

    // MARK: 药丸（图层画的：放在一块灰底上出图，贴着它那一侧）
    for (name, count, edge, hidden) in [
      ("1", 1, NoteDeckOptions.Edge.right, false), ("6", 6, .right, false),
      ("20", 20, .right, false), ("6-left", 6, .left, false), ("6-large", 6, .right, false),
      ("hidden", 6, .right, true),
    ] where Self.wants("\(out)/notes-deck-pill-\(name).png") {
      var options = NoteDeckOptions()
      options.hidesPill = hidden
      if name == "6-large" { options.size = .large }
      let far = NoteDeckScreen(
        name: "", frame: CGRect(x: -30000, y: -30000, width: 1440, height: 900),
        visibleFrame: CGRect(x: -30000, y: -30000, width: 1440, height: 875))
      let pill = NoteDeckPill()
      let frame = NoteDeckLayout.pillFrame(on: far, edge: edge, count: count, options: options)
      pill.update(
        frame: frame, edge: edge, colors: (0..<count).map { $0 % Note.colorCount },
        options: options)
      let size = NSSize(width: 60, height: frame.height + 24)
      let backdrop = NSView(frame: NSRect(origin: .zero, size: size))
      backdrop.wantsLayer = true
      backdrop.layer?.backgroundColor = NSColor(white: 0.55, alpha: 1).cgColor
      let view = try #require(pill.panel.contentView)
      view.frame.origin = NSPoint(x: edge == .right ? size.width - frame.width : 0, y: 12)
      backdrop.addSubview(view)
      try renderLayers(
        backdrop, size: size, dark: false, configure: { _ in },
        to: "\(out)/notes-deck-pill-\(name).png")
    }

    // MARK: 那叠（透明的面板：垫一块像桌面的底出图）
    func deck(
      _ name: String, _ store: NoteStore, options: NoteDeckOptions = NoteDeckOptions(),
      edge: NoteDeckOptions.Edge = .right, dark: Bool = false, height: CGFloat = 860,
      setup: (NoteDeckModel) -> Void = { _ in }, prepare: ((NSView) -> Void)? = nil
    ) throws {
      let screen = NoteDeckScreen(
        name: "", frame: CGRect(x: 0, y: 0, width: 1440, height: height + 25),
        visibleFrame: CGRect(x: 0, y: 0, width: 1440, height: height))
      let frame = NoteDeckLayout.panelFrame(on: screen, edge: edge, options: options)
      let pill = NoteDeckLayout.pillFrame(
        on: screen, edge: edge, count: store.active.count, options: options)
      let model = NoteDeckModel(store: store)
      model.options = options
      model.edge = edge
      model.panelSize = frame.size
      model.pillCenter = frame.maxY - pill.midY
      model.setRevealed(true)
      model.send(.pillEntered(optionDown: false, allowed: true))
      setup(model)
      try snapshot(
        NoteDeckView(model: model).background(Color(white: dark ? 0.22 : 0.80)),
        size: frame.size, dark: dark, to: "\(out)/notes-deck-\(name).png", prepare: prepare)
    }
    let (store, ids) = try library(six)
    store.setPinned(true, of: ids[1])
    for style in NoteDeckOptions.TabStyle.allCases {
      for size in NoteDeckOptions.Size.allCases {
        var options = NoteDeckOptions()
        options.style = style
        options.size = size
        try deck("fan-\(style.rawValue)-\(size.rawValue)", store, options: options)
      }
    }
    try deck("fan-dark", store, dark: true)
    try deck("fan-left", store, edge: .left)
    var quiet = NoteDeckOptions()
    quiet.showsPreview = false
    try deck("fan-hover", store, options: quiet) { $0.hover(ids[2], true) }
    var chips = NoteDeckOptions()
    chips.style = .chips
    try deck("fan-chips-dark", store, options: chips, dark: true)
    // 中英混排、表情、很短的标题；一条的时候
    let mixed = try library([
      ("买 milk 和 eggs", "", 60), ("🙂 周末", "", 120), ("TODO", "", 180), ("2026 计划 v2", "", 240),
      ("好", "", 300),
    ])
    mixed.store.setPinned(true, of: mixed.ids[0])
    mixed.store.setPinned(true, of: mixed.ids[4])
    try deck("fan-mixed", mixed.store)
    var large = NoteDeckOptions()
    large.size = .large
    try deck("fan-mixed-large", mixed.store, options: large)
    try deck("fan-one", try library(many(1)).store)
    // 「+N」和它展开之后（30 条放不下：在视口里滚）；矮屏幕上压短
    let thirty = try library(many(30)).store
    try deck("fan-more", thirty)
    try deck("fan-all", thirty) { $0.send(.showAll) }
    try deck("fan-all-chips", thirty, options: chips) { $0.send(.showAll) }
    try deck("fan-short-screen", store, height: 600)
    try deck("fan-tiny-screen", store, height: 380)
    // 拖着第一张往下挪过两格：别的让位
    try deck("fan-dragging", store) { model in
      let step = model.layout.step
      model.dragChanged(ids[0], by: step * 1.7)
    }

    // 预览卡
    try deck("preview", store) { $0.setPreview(ids[1]) }
    try deck("preview-dark", store, dark: true) { $0.setPreview(ids[0]) }
    try deck("preview-blank-left", store, edge: .left) { $0.setPreview(ids[3]) }
    try deck("preview-last", store) { $0.setPreview(ids[4]) }

    // 打开的便签：四种大小、浅深、左边
    for size in NoteDeckOptions.NoteSize.allCases {
      var options = NoteDeckOptions()
      options.noteSize = size
      try deck("open-\(size.rawValue)", store, options: options) { $0.tapTab(ids[0]) }
    }
    try deck("open-dark", store, dark: true) { $0.tapTab(ids[1]) }
    try deck("open-left", store, edge: .left) { $0.tapTab(ids[2]) }
    try deck("open-left-dark", store, edge: .left, dark: true) { $0.tapTab(ids[4]) }
    try deck("open-pinned", store) { $0.tapTab(ids[1]) }
    try deck("open-blank", store) { $0.tapTab(ids[3]) }
    try deck("open-last", store) { $0.tapTab(ids[4]) }
    try deck("open-chips", store, options: chips) { $0.tapTab(ids[2]) }
    var bigDeck = NoteDeckOptions()
    bigDeck.size = .large
    bigDeck.noteSize = .large
    try deck("open-large-deck", store, options: bigDeck) { $0.tapTab(ids[1]) }
    try deck("open-menu", store) { model in
      model.tapTab(ids[1])
      model.toggleMenu()
    }
    try deck("open-menu-dark", store, dark: true) { model in
      model.tapTab(ids[0])
      model.toggleMenu()
    }
    try deck("open-menu-colors", store) { model in
      model.tapTab(ids[0])
      model.toggleMenu(fromDot: true)
    }
    try deck("open-menu-colors-left", store, edge: .left) { model in
      model.tapTab(ids[2])
      model.toggleMenu()
      model.run(model.menuItems[1])
    }
    try deck("open-over-limit", store) { model in
      model.tapTab(ids[0])
      model.overflowed()
    }
    try deck("open-short-screen", store, height: 360) { $0.tapTab(ids[0]) }
    // 第 7 批：行内图片——标签 / 预览卡上写「[图片]」，打开的便签里按图画（浅深各一次；缩略图第一次画时才解，
    // 同一个名字出两次，第二次才是图）
    let deckImageDirectory = URL(filePath: "\(out)/notes-images")
    try FileManager.default.createDirectory(
      at: deckImageDirectory, withIntermediateDirectories: true)
    let deckImages = NoteImageStore(directory: deckImageDirectory)
    let photoID = UUID()
    let photoURL = deckImageDirectory.appending(path: "\(photoID.uuidString).png")
    try NoteImageFixture.data(type: .png, width: 480, height: 240).write(to: photoURL)
    let photo = NoteImages.Image(id: photoID, ext: "png", width: nil)
    deckImages.remember(
      NoteImageStore.Stored(
        image: photo, size: try #require(NoteImageStore.readSize(at: photoURL))))
    let withImage = try library([
      ("", "这张有图：\n\(NoteImages.token(photo))\n下面还有一行字", 60),
      ("", "没有图的一条", 120),
    ])
    withImage.store.images = deckImages
    try deck("image-preview", withImage.store) { $0.setPreview(withImage.ids[0]) }
    // 整条便签只有一张图：标签和预览卡上写「[图片]」（第一行是图时标题取不到别的字）
    let onlyImage = try library([
      ("", "\(NoteImages.token(photo))", 60),
      ("", "没有图的一条", 120),
    ])
    onlyImage.store.images = deckImages
    try deck("image-tab", onlyImage.store) { $0.setPreview(onlyImage.ids[0]) }
    var imageDeck = NoteDeckOptions()
    imageDeck.noteSize = .extraLarge
    for dark in [false, true] {
      for _ in 0..<2 {
        try deck(
          "image-open\(dark ? "-dark" : "")", withImage.store, options: imageDeck, dark: dark
        ) { $0.tapTab(withImage.ids[0]) }
      }
    }
    // 便签开着时点「+N」：列出全部，便签留在原处
    try deck("open-all", thirty) { model in
      model.tapTab(model.tabs[1].id)
      model.send(.showAll)
    }
    // 没存上（把表挪走，之后的写都失败）：底下那行小字换成警告；全部便签窗口同一份
    let broken = try Database(path: ":memory:")
    let unsaved = try NoteStore(db: broken)
    let stuck = unsaved.create(body: "这几个字还没落下盘", title: "没存上的便签")
    try broken.execute("ALTER TABLE notes RENAME TO parked")
    unsaved.setPinned(true, of: stuck.id)
    #expect(unsaved.saveProblem != nil)
    try deck("open-unsaved", unsaved) { $0.tapTab(stuck.id) }
    try snapshot(
      NotesWindowView(model: Self.listModel(unsaved)),
      size: NSSize(width: 940, height: 580), dark: false, to: "\(out)/notes-deck-window-unsaved.png"
    )
    // 预览卡：只有一行字的便签（标题就是它）不另写「没有更多内容」；「+N」三四位数不折行
    let oneLine = try library([
      ("", "只有这一行字，稍微长一点，看它在预览卡里折到第二行第三行是什么样子，再长就截断了", 60),
      ("自己起的标题", "", 120),
    ])
    try deck("preview-title-only", oneLine.store) { $0.setPreview(oneLine.ids[0]) }
    try deck("preview-titled-blank", oneLine.store) { $0.setPreview(oneLine.ids[1]) }
    try deck("fan-more-thousands", try library(many(1205)).store)

    // 第 5 批：打开的便签里的任务（没做完 / 做完的、缩进、长行）、头部的「任务」钮、操作菜单里的「任务」，
    // 预览卡上的进度
    let todo = try library([
      (
        "",
        "周五前交的东西\n☐ 周报\n☑ 订会议室\n  ☐ 缩进的子任务\n☑ 一条做完的很长的任务，长到一行放不下要折到第二行\n☐ 报销单\n普通的一行",
        60
      ),
      ("全做完的", "☑ 一\n☑ 二", 120),
    ])
    for dark in [false, true] {
      try deck("open-tasks\(dark ? "-dark" : "")", todo.store, dark: dark) {
        $0.tapTab(todo.ids[0])
      }
    }
    try deck("open-tasks-menu", todo.store) { model in
      model.tapTab(todo.ids[0])
      model.toggleMenu()
    }
    try deck("preview-tasks", todo.store) { $0.setPreview(todo.ids[0]) }
    try deck("preview-tasks-done-dark", todo.store, dark: true) { $0.setPreview(todo.ids[1]) }

    // 第 8 批：那叠里打开的便签里有五种状态和六种颜色
    let colorsDeck = try library([
      (
        "",
        "☐ 待办\n◧ 进行中\n▣ 紧急\n☑ 完成\n☒ 取消\n[红]{red} [蓝]{blue} 普通",
        60
      )
    ])
    for dark in [false, true] {
      try deck("open-colors\(dark ? "-dark" : "")", colorsDeck.store, dark: dark) {
        $0.tapTab(colorsDeck.ids[0])
      }
    }

    // 第 6 批：打开的便签里的 Markdown——标记都藏着的（刚打开、还没当 key 的样子；浅 / 深、左边、特大）、
    // 光标所在的行露出标记的；标签和预览卡上的标题、摘要不带标记
    let written = try library([
      ("", Self.markdownSample, 60), ("", "**粗体的** 第一行 `code`\n- [链接](https://a.b) 的字", 120),
    ])
    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      try deck("open-markdown\(suffix)", written.store, dark: dark) { $0.tapTab(written.ids[0]) }
      try deck(
        "open-markdown-caret\(suffix)", written.store, dark: dark,
        setup: { $0.tapTab(written.ids[0]) },
        prepare: Self.reveal(
          NSRange(
            location: (Self.markdownSample as NSString).range(of: "粗体").location, length: 0)))
    }
    var roomy = NoteDeckOptions()
    roomy.noteSize = .extraLarge
    try deck("open-markdown-xl-left", written.store, options: roomy, edge: .left) {
      $0.tapTab(written.ids[0])
    }
    try deck("preview-markdown", written.store) { $0.setPreview(written.ids[1]) }

    // MARK: 设置 › 便签「屏幕边缘」
    let onSuite = TestDefaults.name("kitty-snapshot-notes-deck-on")
    let offSuite = TestDefaults.name("kitty-snapshot-notes-deck-off")
    let on = try #require(UserDefaults(suiteName: onSuite))
    let off = try #require(UserDefaults(suiteName: offSuite))
    defer {
      TestDefaults.remove(onSuite)
      TestDefaults.remove(offSuite)
    }
    off.set(false, forKey: Prefs.notesDeckEnabled)
    let displays = ["内建视网膜显示器", "DELL U2720Q"]
    let tabSize = NSSize(width: 640, height: 1100)
    // 设置改版：便签页外面一张（屏幕边缘是推进行），屏幕边缘的几张画子页
    let deckNavigation = SettingsNavigation(defaults: nil)
    for dark in [false, true] {
      try snapshot(
        NotesTab(openNotes: {}, displays: displays).settingsDefaults(on)
          .environment(deckNavigation), size: NSSize(width: 640, height: 900),
        dark: dark, to: "\(out)/notes-settings\(dark ? "-dark" : "").png")
    }
    deckNavigation.path = [SettingsSubpage.notesDeck.route]
    for dark in [false, true] {
      try snapshot(
        NotesTab(openNotes: {}, displays: displays).settingsDefaults(on)
          .environment(deckNavigation), size: tabSize,
        dark: dark, to: "\(out)/notes-deck-settings\(dark ? "-dark" : "").png")
    }
    try snapshot(
      NotesTab(openNotes: {}, displays: displays).settingsDefaults(off)
        .environment(deckNavigation), size: tabSize,
      dark: false, to: "\(out)/notes-deck-settings-off.png")
    on.set(true, forKey: Prefs.notesDeckAlwaysFanned)
    on.set(true, forKey: Prefs.notesDeckOpensOnHover)
    on.set("chosen", forKey: Prefs.notesDeckDisplay)
    on.set(displays[1], forKey: Prefs.notesDeckChosenDisplay)
    try snapshot(
      NotesTab(openNotes: {}, displays: displays).settingsDefaults(on)
        .environment(deckNavigation), size: tabSize,
      dark: false, to: "\(out)/notes-deck-settings-always.png")
    try snapshot(
      NotesTab(openNotes: {}, displays: ["内建视网膜显示器"]).settingsDefaults(off)
        .environment(deckNavigation),
      size: tabSize, dark: false, to: "\(out)/notes-deck-settings-one-display.png")

    // 全部便签窗口：编辑区抽成了两边共用的（Notes/NoteFields.swift），样子不该变——和第 2 批的 notes-window-list.png 对
    try snapshot(
      NotesWindowView(model: Self.listModel(store)), size: NSSize(width: 940, height: 580),
      dark: false, to: "\(out)/notes-deck-window-check.png")
  }

  /// 便签第 4 批「浮动便签」（文件名都以 notes-float- 开头；只跑这一个函数约半分钟）：浮动便签本身——和那叠里打开的
  /// 便签是同一个视图（NoteSheet），所以这里看的是它铺满一扇窗口时的样子：浅深、固定 / 没固定、8 种纸色两套（都在
  /// 最小尺寸上）、拉大、标签在右边（那叠在左边缘时）、标签宽一档、操作菜单和颜色那一级（平时的大小、最小尺寸时在
  /// 菜单里滚）、屏幕边缘没有那叠时菜单里那一项的名字、带任务和 Markdown 的、空白的；那叠里浮着那条的标签上的记号、
  /// 被拖出去的那一刻那叠的样子；设置 › 便签页脚的那句话。
  /// 浮动便签是单独的窗口，阴影是系统画的（图里没有）：出图时四周垫一圈灰底，看得见圆角和描边
  @Test(.enabled(if: directory != nil)) func notesFloat() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    let now = Date.now
    typealias Entry = (title: String, body: String, ago: TimeInterval)
    func library(_ entries: [Entry]) throws -> (store: NoteStore, ids: [String]) {
      let store = try NoteStore(db: Database(path: ":memory:"))
      for entry in entries.reversed() {
        store.create(body: entry.body, title: entry.title, now: now.addingTimeInterval(-entry.ago))
      }
      return (store, store.active.map(\.id))
    }
    let notes: [Entry] = [
      ("", "周五前交的东西\n☐ 周报\n☐ 报销单\n☑ 订会议室\n下午三点和设计过一遍首页的改动，记得带上数据。", 180),
      ("读书笔记", "「慢慢来，比较快」这句话放在重构上也成立：先把现有的行为用测试钉住，再一小步一小步地挪。", 3600 * 2),
      ("", "wifi 密码 kitty-2026", 3600 * 26),
      ("想法", "", 86_400 * 3),
      ("", "一条很长很长的标题，长到列表里的这一行放不下，后面要用省略号收住，看它和右边的时间挤不挤在一起", 86_400 * 9),
      ("", "Groceries: milk, eggs, bread", 86_400 * 40),
      ("", Self.markdownSample, 86_400 * 41),
      ("买 milk 和 eggs", "第八种纸色", 86_400 * 42),
    ]
    let (store, ids) = try library(notes)
    store.setPinned(true, of: ids[1])
    let medium = NoteDeckOptions.NoteSize.medium.size
    let minimum = NoteFloatLayout.minSize

    // MARK: 浮动便签（一扇窗口那么大；四周垫 24 的灰底）
    func float(
      _ name: String, _ id: String, size: CGSize = medium, dark: Bool = false,
      onLeading: Bool = true, scale: CGFloat = 1, edgeShown: Bool = true,
      setup: (NoteFloatModel) -> Void = { _ in }, prepare: ((NSView) -> Void)? = nil
    ) throws {
      let model = NoteFloatModel(store: store)
      model.tabOnLeading = onLeading
      model.metrics = NoteDeckMetrics(scale: scale)
      model.edgeShown = edgeShown
      model.send(.float(id))
      setup(model)
      let margin: CGFloat = 24
      try snapshot(
        NoteFloatView(model: model).frame(width: size.width, height: size.height).padding(margin)
          .background(Color(white: dark ? 0.22 : 0.80)),
        size: NSSize(width: size.width + 2 * margin, height: size.height + 2 * margin),
        dark: dark, to: "\(out)/notes-float-\(name).png", prepare: prepare)
    }
    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      try float("open\(suffix)", ids[0], dark: dark)
      try float("pinned\(suffix)", ids[1], dark: dark)
      // 8 种纸色，都拉到最小：头部的圆点、标题、四个钮排得下，正文和小字还在
      for (index, id) in ids.enumerated() {
        try float("paper-\(index)\(suffix)", id, size: minimum, dark: dark)
      }
      try float("menu\(suffix)", ids[1], dark: dark) { $0.toggleMenu() }
    }
    try float("large", ids[0], size: CGSize(width: 680, height: 560))
    try float("tall-narrow", ids[4], size: CGSize(width: minimum.width, height: 520))
    try float("wide-short", ids[1], size: CGSize(width: 700, height: minimum.height))
    try float("tab-right", ids[2], onLeading: false)
    try float("tab-right-dark", ids[1], dark: true, onLeading: false) { $0.toggleMenu() }
    try float("tab-wide", ids[1], scale: 1.25)
    try float("tab-narrow-min", ids[4], size: minimum, scale: 0.85)
    try float("blank", ids[3])
    // 操作菜单：屏幕边缘没有那叠时那一项叫「取消浮动」；颜色那一级（从「⋯」进、从圆点点开）
    try float("menu-no-edge", ids[0], edgeShown: false) { $0.toggleMenu() }
    try float("menu-colors", ids[0]) { model in
      model.toggleMenu()
      model.run(model.menuItems[1])
    }
    try float("menu-dot", ids[2]) { $0.toggleMenu(fromDot: true) }
    // 最小尺寸时的菜单：放不下的在菜单里滚，不出便签；标签最宽那一档时颜色菜单也在便签里
    try float("min-menu", ids[1], size: minimum) { $0.toggleMenu() }
    try float("min-menu-dark", ids[0], size: minimum, dark: true) { $0.toggleMenu() }
    try float("min-menu-dot-wide-tab", ids[2], size: minimum, scale: 1.25) {
      $0.toggleMenu(fromDot: true)
    }
    try float("min-menu-tab-right", ids[2], size: minimum, onLeading: false) { $0.toggleMenu() }
    try float("over-limit", ids[0]) { $0.overflowed() }
    // 自定义纸色（便签未来计划 B2 / B4）：推出来的纸、色条、墨，深浅各一；颜色那一级多一节自定义的和「其他颜色…」
    let custom = store.create(body: "挑的浅色就是纸本身\n☐ 待办\n☑ 做完\n> 引用", now: now)
    for (index, rgb) in [0xC2DFF8, 0x203040, 0xFF0000, 0x808080].enumerated() {
      store.setColor(Note.custom(rgb: rgb), of: custom.id)
      try float("custom-\(index)", custom.id)
      try float("custom-\(index)-dark", custom.id, dark: true)
    }
    try float("menu-custom-colors", custom.id) { model in
      model.recentColors = { [0xFFE0F0, 0xB4E8D0] }
      model.toggleMenu(fromDot: true)
    }
    // 截完删掉：后面那叠的几张图用的是同一个库，别让它多出一张标签
    store.erase(custom.id)
    // 裁切层（便签未来计划 D2）在最小的浮动便签里：底下那一排（比例、取消、完成）排得下，图按剩下的地方放。
    // 图是现画的（输出目录下的 notes-images/）；缩略图第一次画的时候才开始解，所以出两次。截完同样删掉
    let cropDirectory = URL(filePath: "\(out)/notes-images")
    try FileManager.default.createDirectory(at: cropDirectory, withIntermediateDirectories: true)
    let cropImages = NoteImageStore(directory: cropDirectory)
    store.images = cropImages
    let cropPhoto = NoteImages.Image(id: UUID(), ext: "png", width: nil)
    let cropURL = cropImages.url(for: cropPhoto.id, ext: "png")
    try NoteImageFixture.data(type: .png, width: 480, height: 240).write(to: cropURL)
    cropImages.remember(
      .init(image: cropPhoto, size: try #require(NoteImageStore.readSize(at: cropURL))))
    let cropNote = store.create(body: "\(NoteImages.token(cropPhoto))\n裁切", now: now)
    for _ in 0..<2 {
      try float(
        "crop-min", cropNote.id, size: minimum,
        prepare: { root in
          guard let editor = NotesWindow.editor(in: root), let container = editor.textContainer
          else { return }
          editor.layoutManager?.ensureLayout(for: container)
          editor.beginImageCrop(at: 0)
          editor.imageCrop?.choose(ratioAt: 2)
        })
    }
    store.erase(cropNote.id)
    store.images = nil
    // 带 Markdown 的：标记都藏着的、光标所在的行露着的（屏外的窗口不真的当 key，直接告诉编辑器）
    try float("markdown", ids[6], size: CGSize(width: 520, height: 460))
    try float(
      "markdown-caret-dark", ids[6], size: CGSize(width: 520, height: 460), dark: true,
      prepare: Self.reveal(
        NSRange(location: (Self.markdownSample as NSString).range(of: "粗体").location, length: 0)))

    // MARK: 那叠这边：浮着那条的标签上的记号（色条色的竖条，不探出来）；被拖出去的那一刻（那一份看不见、标签缩回去）
    func deck(
      _ name: String, options: NoteDeckOptions = NoteDeckOptions(),
      edge: NoteDeckOptions.Edge = .right, dark: Bool = false,
      setup: (NoteDeckModel) -> Void
    ) throws {
      let screen = NoteDeckScreen(
        name: "", frame: CGRect(x: 0, y: 0, width: 1440, height: 885),
        visibleFrame: CGRect(x: 0, y: 0, width: 1440, height: 860))
      let frame = NoteDeckLayout.panelFrame(on: screen, edge: edge, options: options)
      let pill = NoteDeckLayout.pillFrame(
        on: screen, edge: edge, count: store.active.count, options: options)
      let model = NoteDeckModel(store: store)
      model.options = options
      model.edge = edge
      model.panelSize = frame.size
      model.pillCenter = frame.maxY - pill.midY
      model.setRevealed(true)
      model.send(.pillEntered(optionDown: false, allowed: true))
      setup(model)
      try snapshot(
        NoteDeckView(model: model).background(Color(white: dark ? 0.22 : 0.80)),
        size: frame.size, dark: dark, to: "\(out)/notes-float-deck-\(name).png")
    }
    try deck("tab") { $0.floated([ids[2]]) }
    // 同时浮几张（便签未来计划 C）：两条标签都带竖条
    try deck("tab-two") { $0.floated([ids[1], ids[2]]) }
    try deck("tab-left-dark", edge: .left, dark: true) { $0.floated([ids[1]]) }
    var chips = NoteDeckOptions()
    chips.style = .chips
    try deck("tab-chips", options: chips) { $0.floated([ids[2]]) }
    // 浮着一条的同时在那叠里开着另一条
    try deck("tab-with-open") { model in
      model.floated([ids[2]])
      model.tapTab(ids[0])
    }
    // 被拖出去的那一刻：它在那叠里的那一份看不见了（还在视图树里），它的标签缩回去、带着「浮着」的记号
    try deck("lifted") { model in
      model.tapTab(ids[0])
      model.gripChanged(at: CGPoint(x: 900, y: 500))
      model.gripChanged(at: CGPoint(x: 800, y: 500))
      model.floated([ids[0]])
    }

    // MARK: 设置 › 便签「屏幕边缘」页脚多的那句话
    let suite = TestDefaults.name("kitty-snapshot-notes-float")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    let deckNavigation = SettingsNavigation(defaults: nil)
    deckNavigation.path = [SettingsSubpage.notesDeck.route]
    try snapshot(
      NotesTab(openNotes: {}, displays: ["内建视网膜显示器"]).settingsDefaults(defaults)
        .environment(deckNavigation),
      size: NSSize(width: 640, height: 1100), dark: false, to: "\(out)/notes-float-settings.png")
  }

  private func renderTranslate(_ out: String) throws {
    // 历史：今天两条（一条收藏）、昨天一条、三天前两条，按天分组
    let history = try HistoryStore(db: Database(path: ":memory:"))
    let day: TimeInterval = 86_400
    let samples: [(String, String, Lang, TimeInterval, Bool)] = [
      ("The quick brown fox jumps over the lazy dog", "敏捷的棕色狐狸跳过了懒狗", .zhHans, 60, false),
      ("会议纪要", "Meeting minutes", .en, 120, true),
      ("serendipity", "意外发现珍奇事物的本领", .zhHans, day, true),
      ("Ship it", "发布吧", .zhHans, day * 3, false),
      ("请帮我 review 一下这个 PR", "Please help me review this PR", .en, day * 3 + 60, false),
    ]
    for (source, result, target, ago, favorite) in samples {
      history.restore(
        .init(
          id: UUID(), source: source, target: target, result: result, service: "智谱",
          createdAt: .now.addingTimeInterval(-ago), favorite: favorite))
    }
    // 读用户的服务列表来画，但传进去的一份不写回偏好（画的时候输入框会把绑定写一遍）
    let services = TranslateServiceStore(services: TranslateServiceStore().services)
    let coordinator = TranslateCoordinator(services: services, history: history)
    // 历史 ⌘K 里的「记成便签」（产品体检 C7；App 里 AppDelegate 接上，这里只画）
    coordinator.historyList.recordNote = { _ in }
    let speaker = Speaker()
    let zhipu = TranslateService.zhipu
    var gpt = TranslateService.newAI()
    gpt.name = "GPT-4o mini"
    gpt.model = "gpt-4o-mini"
    var claude = TranslateService.newAI()
    claude.name = "Claude"
    claude.aiProtocol = .anthropic
    var deepseek = TranslateService.newAI()
    deepseek.name = "DeepSeek"
    deepseek.model = "deepseek-chat"
    let states: [(String, (TranslateCoordinator) -> Void)] = [
      ("translate-empty", { _ in }),
      (
        "translate-cards",
        { c in
          c.sourceText =
            "SwiftUI provides views, controls, and layout structures for declaring your app's user interface."
          c.detected = .en
          c.target = .zhHans
          c.translatedSource = c.sourceText
          c.cards = [
            .init(service: zhipu, state: .done("SwiftUI 提供了视图、控件和布局结构，用来**声明**应用的用户界面。")),
            .init(service: gpt, state: .running("SwiftUI 提供视图、控件以及")),
            .init(
              service: claude, state: .failed(.config(String(localized: Self.key("密钥无效或没有权限"))))),
          ]
        }
      ),
      // 体检第 4 批：思考中（骨架上的「思考中」扫光）、截断（正文 + 一行说明）、配置类（橙、只给打开设置）、
      // 网络 / 服务类（红、重试；自建 AI 另给打开设置）
      (
        "translate-card-states",
        { c in
          c.sourceText = "Explain the difference between a process and a thread."
          c.detected = .en
          c.target = .zhHans
          c.translatedSource = c.sourceText
          c.cards = [
            .init(service: zhipu, state: .running("")),
            .init(service: gpt, state: .truncated("进程是操作系统分配资源的基本单位，线程是 CPU 调度的基本单位。一个进程可以包含多个线程")),
            .init(service: .builtin(.microsoft), state: .truncated("进程是操作系统", reason: .stopped)),
            .init(
              service: claude, state: .failed(.config(String(localized: Self.key("App ID 或密钥不对"))))),
            .init(
              service: .builtin(.baidu),
              state: .failed(TranslateError(message: String(localized: Self.key("请求太频繁，稍后再试"))))),
            .init(
              service: deepseek,
              state: .failed(
                TranslateError(message: String(localized: Self.key("连不上服务地址")), kind: .network))),
          ]
        }
      ),
      // 有道词典没有这个词（灰字、没有「重试」）、系统翻译没下载语言（按钮直接去系统设置，2026-12-30）
      (
        "translate-free-states",
        { c in
          c.sourceText = "frobnicate"
          c.detected = .en
          c.target = .zhHans
          c.translatedSource = c.sourceText
          c.cards = [
            .init(
              service: .builtin(.youdaoDict),
              state: .failed(
                TranslateError(message: String(localized: "有道词典里没有这个词"), kind: .notFound))),
            .init(
              service: .builtin(.apple),
              state: .failed(
                .config(
                  String(
                    localized:
                      "系统翻译还没下载\(Lang.en.title)和\(Lang.zhHans.title)：到 系统设置 › 通用 › 语言与地区 › 翻译语言 里下载"
                  )))),
          ]
        }
      ),
      // 结果里的块级 Markdown（2026-10-29）：标题粗体、列表 •、引用次要色、分隔线、代码块等宽
      (
        "translate-markdown",
        { c in
          c.sourceText =
            "## Install\n- Download the app\n  - Open it\n> Requires macOS 15\n---\n```\nbrew install kitty\n```"
          c.detected = .en
          c.target = .zhHans
          c.translatedSource = c.sourceText
          c.cards = [
            .init(
              service: zhipu,
              state: .done(
                "## 安装\n- 下载 **App**\n  - 打开它\n> 需要 macOS 15\n---\n```\nbrew install kitty\n```\n1. 第一步 `--help`"
              )),
            .init(service: gpt, state: .done("## 安装\n- 下载 App")),
          ]
        }
      ),
      // 讲解外文句子（issue #35）：开了讲解的服务出译文 + 重点词 + 句型（块级 Markdown），没开的照常只出译文
      (
        "translate-explain",
        { c in
          c.sourceText = "The committee has yet to decide whether the proposal is worth pursuing."
          c.detected = .en
          c.target = .zhHans
          c.translatedSource = c.sourceText
          c.cards = [
            .init(
              service: deepseek,
              state: .done(
                "委员会还没决定这项提议值不值得继续推进。\n\n**重点词汇**\n- have yet to do 还没有做（某事），比 haven't 书面\n"
                  + "- proposal /prəˈpəʊzl/ n. 提议；方案\n- be worth doing 值得做\n"
                  + "- pursue /pəˈsjuː/ v. 追求；继续进行——这里指把提议推进下去\n\n**句型**\n"
                  + "whether 引导的从句作 decide 的宾语；has yet to decide 是现在完成时，表示到现在还没决定。")),
            .init(service: zhipu, state: .done("委员会尚未决定该提案是否值得推进。")),
          ]
        }
      ),
      // 增量翻译（2026-12-28，整篇重翻）：按钮亮着，接了三段：翻完的、新的还没有上一次长先摆着上一次的（按 Markdown 画）、
      // 没翻成的（上一次的译文留着、错误在下面）、被截断的（照平常的说明）
      (
        "translate-append",
        { c in
          c.incremental = true
          c.sourceText = "The first paragraph.\n\nThe second one.\n\nAnd the third."
          c.detected = .en
          c.target = .zhHans
          c.translatedSource = c.sourceText
          let earlier = "**第一段**。\n\n第二段。"
          c.cards = [
            .init(service: zhipu, state: .done("第一段。\n\n第二段。\n\n还有第三段。"), isAppended: true),
            .init(service: gpt, state: .running(earlier), earlier: earlier, isAppended: true),
            .init(
              service: deepseek, state: .failed(.offline), earlier: earlier, isAppended: true),
            .init(
              service: .builtin(.microsoft), state: .truncated("第一段。\n\n第二段。\n\n还有"),
              isAppended: true),
          ]
        }
      ),
      ("translate-append-empty", { c in c.incremental = true }),
      // 划词没取到文字：占位换成说明（体检 A16）
      ("translate-missed-selection", { c in c.beginInput(missedSelection: true) }),
      // 原文改过、还没重译：原文框右下角弹出「翻译 ↩」；用户点进去改了字，原文框亮强调色焦点环（美化 V7——
      // 别的状态都是呼出后没碰过的原文框：拿着焦点，但只是中性的框）
      (
        "translate-edited",
        { c in
          c.sourceTouched = true
          c.sourceText = "SwiftUI provides views and controls."
          c.translatedSource = "SwiftUI provides views."
          c.detected = .en
          c.target = .zhHans
          c.cards = [.init(service: zhipu, state: .done("SwiftUI 提供视图。"))]
        }
      ),
      (
        "translate-replace",
        { c in
          c.sourceText = "Ship it"
          c.detected = .en
          c.target = .zhHans
          c.translatedSource = c.sourceText
          c.replaceSource = TranslateCoordinator.ReplaceSource(text: "Ship it", pid: 1)
          c.cards = [
            .init(service: zhipu, state: .done("发布吧")), .init(service: gpt, state: .done("上线")),
          ]
        }
      ),
      (
        "translate-word",
        { c in
          c.sourceText = "run"
          c.translatedSource = c.sourceText
          c.detected = .en
          c.target = .zhHans
          c.dictionary = WordLookup.parse(WordLookupTests.run, query: "run")
          c.cards = [
            .init(
              service: zhipu,
              state: .done(
                "美 /rʌn/ 英 /rʌn/\nv. 跑；运转；经营；竞选\nn. 跑步；一段时间；连续\n例：I run every morning. 我每天早上跑步。")
            )
          ]
        }
      ),
      // 单词卡的读音行换成带小喇叭的一行（2026-11-05 R2；没有词典卡，看得到大模型那张）
      (
        "translate-word-pronounce",
        { c in
          c.sourceText = "name"
          c.translatedSource = c.sourceText
          c.detected = .en
          c.target = .zhHans
          c.isWordLookup = true
          c.cards = [
            // 有道词典（S2）：和大模型单词卡同一个样子
            .init(
              service: .builtin(.youdaoDict),
              state: .done(
                "美 /neɪm/  英 /neɪm/\nn. 名字，名称；名声，名誉\nv. 命名，给……取名；说出……的名称\n变形：复数 names；过去式 named\n例：What's your name? 你叫什么名字？"
              )),
            .init(
              service: zhipu,
              state: .done(
                "美 /neɪm/  英 /neɪm/\nn. 名字；名称；名声\nv. 命名；说出……的名字；任命\n例：What is your name? 你叫什么名字？")
            ),
          ]
        }
      ),
      // 双语词典（牛津英汉汉英排在最前，2026-11-05 反馈「没排版」）：按词性分组、义项后面跟注、拼音去掉、读音分英 / 美
      (
        "translate-word-bilingual",
        { c in
          c.sourceText = "stuff"
          c.translatedSource = c.sourceText
          c.detected = .en
          c.target = .zhHans
          c.dictionary = WordLookup.parse(WordLookupTests.bilingualStuff, query: "stuff")
          c.cards = [.init(service: zhipu, state: .done("美 /stʌf/ 英 /stʌf/\nn. 东西；材料\nv. 塞满；填充"))]
        }
      ),
      (
        "translate-history",
        { c in
          c.sourceText = "serendipity"
          c.translatedSource = c.sourceText
          c.showsHistory = true
          c.historyList.select(c.historyList.entries[2])
        }
      ),
      (
        "translate-history-favorites",
        { c in
          c.showsHistory = true
          c.historyList.favoritesOnly = true
        }
      ),
      // 历史 ⌘K（体检 C6）：第一级、进了「导出 ›」的子列表
      (
        "translate-history-menu",
        { c in
          c.showsHistory = true
          c.historyList.select(c.historyList.entries[1])
          c.historyList.showsActions = true
        }
      ),
      (
        "translate-history-menu-export",
        { c in
          c.showsHistory = true
          c.historyList.showsActions = true
          c.historyList.actionSelection = 5
          _ = c.handleHistoryCommand(#selector(NSResponder.insertNewline(_:)))
        }
      ),
      (
        "translate-notice",
        { c in
          c.showNotice(String(localized: Self.key("划词翻译需要「辅助功能」授权")), permission: .accessibility)
        }
      ),
      ("translate-screenshot-empty", { c in c.showNotice("没有识别到文字，可以把选区框大一些再试") }),
      // 只启用了词典类服务时翻一句话（第五轮体检 U8）：说「启用的服务只能查单词」，带「打开翻译设置」
      (
        "translate-dictionary-only",
        { c in
          c.sourceText = "This is a whole sentence, not a word."
          c.translatedSource = c.sourceText
          c.onlyDictionaries = true
        }
      ),
    ]
    for dark in [false, true] {
      for (name, configure) in states {
        coordinator.beginInput()
        coordinator.incremental = false
        configure(coordinator)
        // 焦点像 present() 那样给原文框（焦点环）；历史开着时焦点在它自己抢走的搜索框
        try snapshot(
          TranslatePanelView(coordinator: coordinator, speaker: speaker)
            .background { if !coordinator.showsHistory { InitialFocusProbe() } },
          size: NSSize(
            width: 420,
            height: ["translate-card-states", "translate-append"].contains(name) ? 720 : 560),
          dark: dark,
          to: "\(out)/\(name)\(dark ? "-dark" : "").png")
      }
    }
    // 卡片表面（体检 B17）：降低透明度时卡片底 windowBackground 0.9、错误卡仍是红底；增强对比度时描边 1 pt
    let cardsState = try #require(states.first { $0.0 == "translate-cards" }).1
    for dark in [false, true] {
      coordinator.beginInput()
      cardsState(coordinator)
      try snapshot(
        TranslatePanelView(coordinator: coordinator, speaker: speaker)
          .environment(\._accessibilityReduceTransparency, true),
        size: NSSize(width: 420, height: 560), dark: dark,
        to: "\(out)/translate-cards-reduce-transparency\(dark ? "-dark" : "").png")
      try snapshot(
        TranslatePanelView(coordinator: coordinator, speaker: speaker)
          .environment(\._colorSchemeContrast, .increased),
        size: NSSize(width: 420, height: 560), dark: dark,
        to: "\(out)/translate-cards-contrast\(dark ? "-dark" : "").png")
    }
    // 长译文：每张卡正文最多 8 行、在卡片里滚动（完成的从开头看、底部渐隐；生成中的跟着末尾）；
    // 字号 140% 再拍一张，看上限跟着字号走。浮窗高度按内容估的（屏外拿不到 resize 回调）
    let long = """
      SwiftUI 用声明式的方式描述界面：你只需要写出界面在某个状态下应该是什么样子，状态一变，框架就会自动更新对应的视图。\
      视图是轻量的值类型，组合起来很便宜，所以可以放心地把大界面拆成许多小视图。\
      布局由父视图提议尺寸、子视图自己决定大小，再由父视图摆放位置，三步走完。
      数据流方面，@State 管视图自己的状态，@Binding 把状态的读写权交给子视图，@Observable 的模型对象则在多个视图之间共享；\
      只有真正读到的属性变化时，视图才会重新计算。动画可以挂在某个值上，也可以用 withAnimation 包住一次状态修改。\
      在 macOS 上，SwiftUI 还能和 AppKit 混用：NSHostingView 把 SwiftUI 视图放进 AppKit 窗口，NSViewRepresentable 反过来把 AppKit 视图包进 SwiftUI。
      """
    coordinator.beginInput()
    coordinator.sourceText =
      "SwiftUI lets you describe your interface declaratively: say what it should look like for a state, and the framework keeps it up to date."
    coordinator.translatedSource = coordinator.sourceText
    coordinator.detected = .en
    coordinator.target = .zhHans
    coordinator.cards = [
      .init(service: zhipu, state: .done(long)),
      .init(service: gpt, state: .running(String(long.prefix(long.count * 3 / 4)))),
    ]
    let largeName = TestDefaults.name("KittyToolsSnapshot")
    let large = try #require(UserDefaults(suiteName: largeName))
    defer { TestDefaults.remove(largeName) }
    large.set(1.4, forKey: Prefs.translateFontScale)
    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      try snapshot(
        TranslatePanelView(coordinator: coordinator, speaker: speaker),
        size: NSSize(width: 420, height: 640), dark: dark,
        to: "\(out)/translate-long\(suffix).png")
      try snapshot(
        TranslatePanelView(coordinator: coordinator, speaker: speaker).settingsDefaults(large),
        size: NSSize(width: 420, height: 760), dark: dark,
        to: "\(out)/translate-long-large\(suffix).png")
    }
    // 折叠着的服务（2026-11-15）：GPT 折叠着没翻（只剩标题行，不发请求），Claude 折叠前就翻好了；只有智谱展开
    let foldName = TestDefaults.name("KittyToolsSnapshot")
    let fold = try #require(UserDefaults(suiteName: foldName))
    defer { TestDefaults.remove(foldName) }
    fold.set([gpt.id, claude.id].joined(separator: "\n"), forKey: Prefs.translateCollapsedServices)
    coordinator.beginInput()
    coordinator.sourceText = "Collapsed services wait until you open them."
    coordinator.translatedSource = coordinator.sourceText
    coordinator.detected = .en
    coordinator.target = .zhHans
    coordinator.cards = [
      .init(service: zhipu, state: .done("折叠的服务会等你点开再翻译。")),
      .init(service: gpt, state: .idle),
      .init(service: claude, state: .done("折叠起来的服务，要等你打开它们。")),
    ]
    for dark in [false, true] {
      try snapshot(
        TranslatePanelView(coordinator: coordinator, speaker: speaker).settingsDefaults(fold),
        size: NSSize(width: 420, height: 360), dark: dark,
        to: "\(out)/translate-collapsed\(dark ? "-dark" : "").png")
    }
    // 只有一家启用、它出了服务类的错（产品体检 D2）：错误卡多一个「换一个免费服务」；另一个只有智谱的列表，不碰上面那份
    let lone = TranslateCoordinator(
      services: TranslateServiceStore(services: [zhipu]),
      history: try HistoryStore(db: Database(path: ":memory:")))
    lone.sourceText = "The shared free quota is busy right now."
    lone.translatedSource = lone.sourceText
    lone.detected = .en
    lone.target = .zhHans
    lone.cards = [
      .init(
        service: zhipu,
        state: .failed(
          TranslateError(
            message: String(localized: Self.key("请求太频繁或额度已用完")), status: 429)))
    ]
    for dark in [false, true] {
      try snapshot(
        TranslatePanelView(coordinator: lone, speaker: speaker),
        size: NSSize(width: 420, height: 300), dark: dark,
        to: "\(out)/translate-free-fallback\(dark ? "-dark" : "").png")
    }
    // 复制即译开着（顶栏品牌粉状态胶囊）+ 固定（粉色图钉）：偏好放进临时的 suite，不碰 dev 版的真实设置
    let suiteName = TestDefaults.name("KittyToolsSnapshot")
    let suite = try #require(UserDefaults(suiteName: suiteName))
    defer { TestDefaults.remove(suiteName) }
    suite.set(true, forKey: Prefs.translateCopyToTranslate)
    suite.set(true, forKey: Prefs.floatingPinned)
    coordinator.beginInput()
    coordinator.sourceText = "Copy anything and it translates itself."
    coordinator.translatedSource = coordinator.sourceText
    coordinator.detected = .en
    coordinator.target = .zhHans
    coordinator.cards = [.init(service: zhipu, state: .done("复制任何内容，它都会自己翻译。"))]
    // 空历史：另一个空库
    let empty = TranslateCoordinator(
      services: services, history: try HistoryStore(db: Database(path: ":memory:")))
    empty.showsHistory = true
    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      try snapshot(
        TranslatePanelView(coordinator: coordinator, speaker: speaker).settingsDefaults(suite),
        size: NSSize(width: 420, height: 360), dark: dark,
        to: "\(out)/translate-copy-to-translate\(suffix).png")
      // 拖到最窄 360：两个胶囊一起收掉「自动」标签
      try snapshot(
        TranslatePanelView(coordinator: coordinator, speaker: speaker).settingsDefaults(suite),
        size: NSSize(width: 360, height: 200), dark: dark,
        to: "\(out)/translate-copy-to-translate-narrow\(suffix).png")
      try snapshot(
        TranslatePanelView(coordinator: empty, speaker: speaker),
        size: NSSize(width: 420, height: 560), dark: dark,
        to: "\(out)/translate-history-empty\(suffix).png")
    }
    // 服务身份：官方 logo（满版 / 垫白底）和还没有 logo 的色块首字母，18 pt 一排 + 36 pt 一排
    var gemini = TranslateService.newAI()
    gemini.name = "Gemini"
    // 第 13 批的各家厂商（按名字认）
    let vendors = AIVendor.allCases.filter { ![.zhipu, .gemini, .anthropic, .openai].contains($0) }
      .map { vendor in
        var service = TranslateService.newAI()
        service.name = vendor.rawValue
        return service
      }
    let everyService =
      TranslateService.Kind.allCases.filter { $0 != .ai }.map(TranslateService.builtin) + [
        claude, gemini, gpt,
      ] + vendors
    let tiles = VStack(alignment: .leading, spacing: 12) {
      ForEach([18.0, 36.0], id: \.self) { size in
        HStack(spacing: size / 2) {
          ForEach(everyService, id: \.id) { ServiceTile(service: $0, size: size) }
        }
      }
    }
    .padding(16)
    for dark in [false, true] {
      try snapshot(
        tiles, size: NSSize(width: 1180, height: 110), dark: dark,
        to: "\(out)/translate-logos\(dark ? "-dark" : "").png")
    }
  }

  /// 设置 › 启动器的假浏览器数据（临时目录当主目录）：Safari 书签 plist + History.db、Chrome 书签 JSON + History、
  /// Firefox places.sqlite；Arc 只有空的数据目录（没有书签文件）
  static func fakeBrowserHome() throws -> URL {
    let home = FileManager.default.temporaryDirectory.appending(
      path: "kitty-snapshot-browsers-\(UUID().uuidString)")
    let support = home.appending(path: "Library/Application Support")
    let directories = [
      "Library/Safari", "Library/Application Support/Google/Chrome/Default",
      "Library/Application Support/Arc/User Data/Default",
      "Library/Application Support/Firefox/Profiles/x.default-release",
    ]
    for directory in directories {
      try FileManager.default.createDirectory(
        at: home.appending(path: directory), withIntermediateDirectories: true)
    }
    let leaves = [
      ("Apple", "https://www.apple.com/"), ("Swift", "https://swift.org/"),
      ("WWDC", "https://developer.apple.com/wwdc/"),
    ].map {
      ["WebBookmarkType": "WebBookmarkTypeLeaf", "URLString": $1, "URIDictionary": ["title": $0]]
    }
    try PropertyListSerialization.data(
      fromPropertyList: ["WebBookmarkType": "WebBookmarkTypeList", "Children": leaves],
      format: .binary, options: 0
    ).write(to: home.appending(path: "Library/Safari/Bookmarks.plist"))
    try BrowsersTests.makeSafariHistory(
      Database(path: home.appending(path: "Library/Safari/History.db").path))
    let json = """
      {"roots": {"bookmark_bar": {"type": "folder", "children": [
        {"type": "url", "name": "GitHub", "url": "https://github.com/"},
        {"type": "url", "name": "linux.do", "url": "https://linux.do/"}]}}}
      """
    try Data(json.utf8).write(to: support.appending(path: "Google/Chrome/Default/Bookmarks"))
    let history = try Database(path: support.appending(path: "Google/Chrome/Default/History").path)
    try history.execute(
      "CREATE TABLE urls(url LONGVARCHAR, title LONGVARCHAR, visit_count INTEGER, typed_count INTEGER, last_visit_time INTEGER, hidden INTEGER)"
    )
    for index in 0..<3 {
      try history.execute(
        "INSERT INTO urls VALUES (?, 'x', 2, 0, ?, 0)",
        ["https://example.com/\(index)", 13_435_000_000_000_000 + index])
    }
    try BrowsersTests.makeFirefoxPlaces(
      Database(
        path: support.appending(path: "Firefox/Profiles/x.default-release/places.sqlite").path))
    return home
  }

  /// 截图自检用的假网站图标：圆角色块里一个字母（不读本机浏览器）
  /// 假的官网图标（128 px）：有底色 = 满版方块，没有 = 透明底上一个品牌色字母
  private static func fakeSiteIcon(_ letter: String, background: NSColor?) -> CGImage {
    let image = NSImage(size: NSSize(width: 128, height: 128), flipped: false) { rect in
      if let background {
        background.setFill()
        rect.fill()
      }
      let text = NSAttributedString(
        string: letter,
        attributes: [
          .font: NSFont.systemFont(ofSize: 96, weight: .heavy),
          .foregroundColor: background == nil ? NSColor.systemIndigo : NSColor.white,
        ])
      let size = text.size()
      text.draw(at: NSPoint(x: rect.midX - size.width / 2, y: rect.midY - size.height / 2))
      return true
    }
    var rect = NSRect(x: 0, y: 0, width: 128, height: 128)
    return image.cgImage(forProposedRect: &rect, context: nil, hints: nil)!
  }

  /// 剪贴板的图片行（设置「列表里直接显示图片」，2026-11-20）：一份只放图的历史，常见比例各一张（窗口截图 1600 × 1000、
  /// 照片 4032 × 3024、手机截图 1179 × 2556、长截图 1179 × 6000、横幅 2400 × 480），夹两条文字。clip-images-*：
  /// 没选中图片（都是 64 高的图片行）、选中一张（图在原地长到 108、透镜只剩元信息行）、选中手机截图（窄图在棋盘格里）、
  /// 搜到图中文字、多选、只看图片、关掉开关（原来的 24 pt 小方块 + 透镜里的图）。偏好走临时偏好域，不读 Dev 版里改过的设置
  private func renderImageRows(_ out: String) async throws {
    let dir = FileManager.default.temporaryDirectory.appending(path: UUID().uuidString)
    try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: dir) }
    let store = try ClipboardStore(
      db: Database(path: ":memory:"), images: ImageStore(directory: dir))
    func add(_ picture: CGImage, ago: Double, from source: (String, String), ocr: String? = nil)
      throws
    {
      let png = try #require(
        NSBitmapImageRep(cgImage: picture).representation(using: .png, properties: [:]))
      var item = ClipItem(
        kind: .image, sourceName: source.0, sourceBundleID: source.1,
        copiedAt: Date.now.addingTimeInterval(-ago))
      try png.write(to: store.images.url(for: item.id))
      // 去重按 sha256：每张给不同的
      item.image = .init(
        width: picture.width, height: picture.height, byteCount: png.count,
        sha256: item.id.uuidString)
      item.ocrText = ocr
      store.record(item)
    }
    func note(_ text: String, ago: Double) {
      var item = ClipItem(
        kind: .text, sourceName: "备忘录", sourceBundleID: "com.apple.Notes",
        copiedAt: Date.now.addingTimeInterval(-ago))
      item.text = text
      store.record(item)
    }
    let weChat = ("微信", "com.tencent.xinWeChat")
    note("会议纪要：周五发布 0.1.0 预发布版，负责人 yy", ago: 20)
    try add(
      Self.windowShot(1600, 1000, lines: ["Lens Bar", "透镜指令条"]), ago: 60, from: weChat,
      ocr: "Lens Bar\n透镜指令条")
    try add(Self.photo(4032, 3024, hue: 0.3), ago: 180, from: ("照片", "com.apple.Photos"))
    note("下周三前把发票寄回财务", ago: 300)
    try add(Self.photo(1179, 2556, hue: 0.6), ago: 480, from: weChat)
    try add(
      Self.windowShot(1179, 6000, lines: ["长截图", "Scrolling Capture"]), ago: 900,
      from: ("Safari", "com.apple.Safari"))
    try add(Self.photo(2400, 480, hue: 0.02), ago: 1200, from: ("预览", "com.apple.Preview"))
    // 屏外渲染时 .task 来不及跑：先把图片行那一档、透镜那一档放进缓存（关掉开关那张要行图标档）
    for item in store.items where item.kind == .image {
      for maxPixel in [
        ThumbnailView.rowPixel(for: item.image), ThumbnailView.lensPixel, ThumbnailView.iconPixel,
      ] {
        _ = await ThumbnailView.load(item.id, images: store.images, maxPixel: maxPixel)
      }
    }
    let model = ClipboardPanelModel(store: store)
    func pick(_ m: ClipboardPanelModel, _ match: (ClipItem) -> Bool) {
      if let item = m.visibleItems.first(where: match) { m.select(item) }
    }
    let states: [(String, (ClipboardPanelModel) -> Void)] = [
      ("", { m in pick(m) { $0.kind == .text } }),
      ("-open", { m in pick(m) { $0.kind == .image } }),
      ("-tall", { m in pick(m) { $0.image?.height == 2556 } }),
      ("-search", { m in m.query = "透镜" }),
      ("-multi", { m in m.multiSelection = Set(m.visibleItems.prefix(3).map(\.id)) }),
      ("-filter", { m in m.kind = .image }),
    ]
    for (on, names) in [(true, states.map(\.0)), (false, ["", "-open"])] {
      let suite = TestDefaults.name("kitty-snapshot")
      let prefs = try #require(UserDefaults(suiteName: suite))
      defer { TestDefaults.remove(suite) }
      prefs.set(on, forKey: Prefs.clipboardImageRows)
      for dark in on ? [false, true] : [false] {
        for (name, configure) in states where names.contains(name) {
          model.reset()
          configure(model)
          try snapshot(
            ClipboardPanelView(model: model).settingsDefaults(prefs),
            size: NSSize(
              width: ClipboardPanelView.width,
              height: ClipboardPanelView.height(
                for: model, showsLens: true, banner: false, imageRows: on)),
            dark: dark, to: "\(out)/clip-images\(on ? "" : "-off")\(name)\(dark ? "-dark" : "").png"
          )
        }
      }
    }
  }

  /// 截图自检用的「窗口截图」：浅灰底、标题栏和三个圆点、左上角几行字，下面一块块色条铺满（长截图也像一页网页）
  private static func windowShot(_ width: Int, _ height: Int, lines: [String]) throws -> CGImage {
    let context = try #require(
      CGContext(
        data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: 0,
        space: CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGImageAlphaInfo.noneSkipLast.rawValue))
    let (w, h) = (CGFloat(width), CGFloat(height))
    context.setFillColor(NSColor(white: 0.97, alpha: 1).cgColor)
    context.fill(CGRect(x: 0, y: 0, width: w, height: h))
    context.setFillColor(NSColor(white: 0.88, alpha: 1).cgColor)
    context.fill(CGRect(x: 0, y: h - 64, width: w, height: 64))
    for (index, color) in [NSColor.systemRed, .systemYellow, .systemGreen].enumerated() {
      context.setFillColor(color.cgColor)
      context.fillEllipse(in: CGRect(x: 28 + CGFloat(index) * 40, y: h - 46, width: 28, height: 28))
    }
    let text = try ScreenshotTests.render(lines)
    context.draw(
      text,
      in: CGRect(
        x: 40, y: h - 100 - CGFloat(text.height), width: CGFloat(text.width),
        height: CGFloat(text.height)))
    let colors: [NSColor] = [.systemBlue, .systemPink, .systemTeal, .systemOrange]
    var y = h - 140 - CGFloat(text.height)
    var index = 0
    while y > 60 {
      let block = CGRect(
        x: 40, y: y - 120, width: (w - 80) * [1, 0.7, 0.85][index % 3], height: 120)
      context.setFillColor(colors[index % colors.count].withAlphaComponent(0.25).cgColor)
      context.addPath(CGPath(roundedRect: block, cornerWidth: 16, cornerHeight: 16, transform: nil))
      context.fillPath()
      y -= 160
      index += 1
    }
    return try #require(context.makeImage())
  }

  /// 截图自检用的「照片」：两种颜色的斜向渐变 + 一个圆
  private static func photo(_ width: Int, _ height: Int, hue: CGFloat) -> CGImage {
    let space = CGColorSpace(name: CGColorSpace.sRGB)!
    let context = CGContext(
      data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: 0, space: space,
      bitmapInfo: CGImageAlphaInfo.noneSkipLast.rawValue)!
    let colors = [
      NSColor(hue: hue, saturation: 0.65, brightness: 0.9, alpha: 1).cgColor,
      NSColor(
        hue: (hue + 0.12).truncatingRemainder(dividingBy: 1), saturation: 0.7, brightness: 0.45,
        alpha: 1
      )
      .cgColor,
    ]
    let gradient = CGGradient(colorsSpace: space, colors: colors as CFArray, locations: [0, 1])!
    context.drawLinearGradient(
      gradient, start: .zero, end: CGPoint(x: width, y: height), options: [])
    let side = CGFloat(min(width, height)) * 0.4
    context.setFillColor(
      NSColor(
        hue: (hue + 0.5).truncatingRemainder(dividingBy: 1), saturation: 0.5, brightness: 1,
        alpha: 0.85
      )
      .cgColor)
    context.fillEllipse(
      in: CGRect(
        x: CGFloat(width) * 0.62 - side / 2, y: CGFloat(height) * 0.6 - side / 2, width: side,
        height: side))
    return context.makeImage()!
  }

  private static func fakeFavicon(_ letter: String, _ color: NSColor) -> NSImage {
    NSImage(size: NSSize(width: 32, height: 32), flipped: false) { rect in
      color.setFill()
      NSBezierPath(roundedRect: rect.insetBy(dx: 1, dy: 1), xRadius: 7, yRadius: 7).fill()
      let text = NSAttributedString(
        string: letter,
        attributes: [
          .font: NSFont.systemFont(ofSize: 20, weight: .bold), .foregroundColor: NSColor.white,
        ])
      let size = text.size()
      text.draw(at: NSPoint(x: rect.midX - size.width / 2, y: rect.midY - size.height / 2))
      return true
    }
  }

  /// 启动器：空查询的收藏 + 常用（底栏种类 + 主动作 ↩ + 操作 ⌘K）、⌘K 动作菜单（App、网址）、搜索结果（中文名 / 拼音）、
  /// 没有结果、cb / fy 那一行、选中的内置动作带全局快捷键键帽、中文输入法打的算式、底栏「已从常用中移除 · 撤销」、
  /// 书签没授权时第 2 行的授权提示（launcher-browser-access，产品体检 C2）；
  /// 文件搜索（结果、最近的文件、find 按住 ⌘、只输 1 个字母、文件的 ⌘K，结果是假的、不查 Spotlight）；深浅色
  private func renderLauncher(_ out: String) async throws {
    let usage = try LauncherUsage(db: Database(path: ":memory:"))
    let apps = [
      "/System/Applications/Calculator.app", "/System/Applications/Utilities/Activity Monitor.app",
      "/System/Applications/Utilities/Terminal.app", "/System/Applications/Notes.app",
      "/System/Applications/System Settings.app",
      // 应用名跟系统语言：截图固定成和界面同一种，不随跑测试的这台 Mac 变
    ].map { AppCatalog.item(path: $0, languages: [InterfaceLanguage.isEnglish ? "en" : "zh-Hans"]) }
    let model = LauncherModel(usage: usage, apps: apps)
    model.boundHotKey = { $0.defaultHotKey }  // 不读本机设置，键帽固定是默认键
    // 「用 X 打开」：固定两个浏览器 / 两个编辑器（不问本机的 LaunchServices）；fy 的释义固定一句
    model.browsers = {
      ["/Applications/Safari.app", "/Applications/Google Chrome.app"].map { URL(filePath: $0) }
    }
    model.applications = { _ in
      [
        (URL(filePath: "/System/Applications/TextEdit.app"), true),
        (URL(filePath: "/System/Applications/Preview.app"), false),
      ]
    }
    model.lookUp = { _ in "used as a greeting or to begin a phone conversation" }
    let linux = LauncherItem(
      kind: .url, target: "https://linux.do/latest", title: "linux.do/latest", subtitle: "")
    for (item, times) in [(apps[1], 3), (linux, 5), (LauncherItem.actions()[0], 1), (apps[2], 2)] {
      for _ in 0..<times { usage.record(item, query: "") }
    }
    // 收藏：备忘录、linux.do（空查询上面一组「收藏」，下面「常用」补足）
    usage.toggleFavorite(apps[3])
    usage.toggleFavorite(linux)
    for dark in [false, true] {
      for (name, query) in [
        ("launcher-recent", ""), ("launcher-search", "huo"), ("launcher-empty", "zzzz"),
        ("launcher-calc", "12*3+1"), ("launcher-calc-cn", "（1,299+1）×3"),
        ("launcher-prompt", "gh"), ("launcher-alternate", "swift ui"), ("launcher-actions", ""),
        ("launcher-actions-url", ""), ("launcher-actions-short", "截图"),
        ("launcher-cb", "cb 发票抬头"), ("launcher-hotkey", "截图"), ("launcher-fy", "fy hello"),
        // 内置动作里的「暂停记录剪贴板」（和菜单栏同一份：剪贴板家族色、副标题写开没开）
        ("launcher-builtins", "剪贴板"),
        // 设置项那几行（可发现性 S3）：没有本地结果时排在网页搜索、在文件里搜后面
        ("launcher-kitty-settings", "复制即译"),
      ] {
        model.query = query
        await model.definitionLookup()
        model.alternate = name == "launcher-alternate" ? .control : .none
        // 动作菜单那张选中「常用」里的 App（有 ⌘↩ ⌘C ⇥ ⌘D ⌘⌫ 这些替代动作），url 那张选中收藏的网址；
        // short 那张看面板撑高到放得下菜单
        if name == "launcher-actions" { model.selection = 2 }
        if name == "launcher-actions-url" { model.selection = 1 }
        model.showsActions = name.hasPrefix("launcher-actions")
        try snapshot(
          LauncherPanelView(model: model),
          size: NSSize(width: 720, height: LauncherPanelView.height(for: model)),
          dark: dark,
          to: "\(out)/\(name)\(dark ? "-dark" : "").png")
      }
      // 「常用」里 ⌘⌫ 移除一项：底栏换成「已从常用中移除 · 撤销 ⌘Z」，拍完撤回
      model.query = ""
      model.selection = 3
      if let item = model.selectedItem { model.forget(item) }
      try snapshot(
        LauncherPanelView(model: model),
        size: NSSize(width: 720, height: LauncherPanelView.height(for: model)), dark: dark,
        to: "\(out)/launcher-notice-undo\(dark ? "-dark" : "").png")
      model.undoForget()
      // 书签开着 Chrome、系统不让读（产品体检 C2）：结果第 2 行「允许读取 Chrome 书签」，选中它看底栏的「授权」
      model.deniedBrowser = { Browsers.all.first { $0.id == "chrome" } }
      model.query = "linux"
      model.selection = 1
      try snapshot(
        LauncherPanelView(model: model),
        size: NSSize(width: 720, height: LauncherPanelView.height(for: model)), dark: dark,
        to: "\(out)/launcher-browser-access\(dark ? "-dark" : "").png")
      model.deniedBrowser = { nil }
      model.accessHint = nil
      // 在运行的 App 那一行的 ⌘K：退出、隐藏、强制退出（红）；按了强制退出之后上膛（副标题、底栏「确认强制退出」，产品体检 C1）
      model.runningApp = { (path: $0, verbs: [.quit, .hide, .forcequit]) }
      model.query = "huo"
      model.showsActions = true
      try snapshot(
        LauncherPanelView(model: model),
        size: NSSize(width: 720, height: LauncherPanelView.height(for: model)), dark: dark,
        to: "\(out)/launcher-actions-running\(dark ? "-dark" : "").png")
      if let force = model.actions.first(where: { $0.title == SystemCommands.Verb.forcequit.title })
      {
        model.run(force)
      }
      try snapshot(
        LauncherPanelView(model: model),
        size: NSSize(width: 720, height: LauncherPanelView.height(for: model)), dark: dark,
        to: "\(out)/launcher-force-armed\(dark ? "-dark" : "").png")
      model.armed = nil
      model.runningApp = { _ in nil }
      model.query = ""
      // 有新版本（2026-10-06）：底栏种类后面常驻「更新到 x」
      try snapshot(
        LauncherPanelView(model: model).environment(try Self.pendingUpdate()),
        size: NSSize(width: 720, height: LauncherPanelView.height(for: model)), dark: dark,
        to: "\(out)/launcher-update\(dark ? "-dark" : "").png")
      try snapshot(
        LauncherPanelView(model: model).environment(
          try Self.pendingUpdate(obstacle: .notInstalled)),
        size: NSSize(width: 720, height: LauncherPanelView.height(for: model)), dark: dark,
        to: "\(out)/launcher-update-page\(dark ? "-dark" : "").png")
      // issue #2：关掉「空搜索框里列出常用」只列收藏；一个收藏都没有时只剩搜索框
      model.showsFrequent = { false }
      model.query = ""
      try snapshot(
        LauncherPanelView(model: model),
        size: NSSize(width: 720, height: LauncherPanelView.height(for: model)), dark: dark,
        to: "\(out)/launcher-favorites-only\(dark ? "-dark" : "").png")
      model.showsFrequent = { true }
      // 新装第一次呼出（产品体检 A2）：还没有使用记录，「常用」先列系统记的常用 App
      let firstApps = apps.enumerated().map { index, app in
        var app = app
        app.systemUse = Double(apps.count - index)
        return app
      }
      let first = LauncherModel(
        usage: try LauncherUsage(db: Database(path: ":memory:")), apps: firstApps)
      first.query = ""
      try snapshot(
        LauncherPanelView(model: first),
        size: NSSize(width: 720, height: LauncherPanelView.height(for: first)), dark: dark,
        to: "\(out)/launcher-first\(dark ? "-dark" : "").png")
      let bare = LauncherModel(usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [])
      bare.query = ""
      try snapshot(
        LauncherPanelView(model: bare),
        size: NSSize(width: 720, height: LauncherPanelView.height(for: bare)), dark: dark,
        to: "\(out)/launcher-bare\(dark ? "-dark" : "").png")
    }
    let home = NSHomeDirectory()
    func hit(_ path: String, _ type: String, daysAgo: Double) -> FileSearch.Hit {
      FileSearch.Hit(
        path: home + path, name: (path as NSString).lastPathComponent, contentType: type,
        date: .now.addingTimeInterval(-daysAgo * 86_400))
    }
    let found = [
      hit("/Documents/工作/季度报告汇总.md", "net.daringfireball.markdown", daysAgo: 1),
      hit("/Documents/报告", "public.folder", daysAgo: 3),
      hit("/Downloads/年度报告 2025.pdf", "com.adobe.pdf", daysAgo: 2),
      hit("/Desktop/报告模板.key", "com.apple.keynote.key", daysAgo: 9),
      hit(
        "/Library/Mobile Documents/com~apple~CloudDocs/周报/2026/09/第 39 周工作报告（终版）.docx",
        "org.openxmlformats.wordprocessingml.document", daysAgo: 5),
    ]
    let recent = [
      hit("/Downloads/Kitty Tools_0.1.0_arm64.dmg", "com.apple.disk-image-udif", daysAgo: 0),
      hit("/Downloads/report.html", "public.html", daysAgo: 1),
      hit("/Desktop/notes.md", "net.daringfireball.markdown", daysAgo: 2),
      hit("/Documents/Projects", "public.folder", daysAgo: 4),
    ]
    for dark in [false, true] {
      for (name, query, hits) in [
        ("launcher-files", "open 报告", found), ("launcher-files-recent", " ", recent),
        ("launcher-files-find", "find 报告", found), ("launcher-files-short", "open a", []),
        ("launcher-files-actions", "open 报告", found),
        // 带词一个都没找到：「打开 Spotlight 设置」，副标题写搜了哪些地方（产品体检 B2）
        ("launcher-files-none", "open 报告", []),
        // 多选（拍板 3A）：勾了 3 个（行首勾选圆、勾中的品牌粉淡底、底栏「已选 3 个」「打开 3 个 ↩」）和勾着时的 ⌘K
        ("launcher-files-multi", "open 报告", found),
        ("launcher-files-multi-actions", "open 报告", found),
      ] {
        model.query = query
        // 最近的文件那张带上最后一行的授权提示
        model.folderHint =
          name == "launcher-files-recent" ? FileSearch.accessHint(denied: nil) : nil
        if let request = model.fileRequest, !request.isTooShort {
          model.showFiles(hits, for: request)
        }
        model.alternate = name == "launcher-files-find" ? .command : .none
        if name.hasPrefix("launcher-files-multi") {
          model.checked = [0, 2, 3].map { model.results[$0].id }
          model.selection = 2
        }
        // 文件的 ⌘K：快速查看、打开方式（默认的标「默认」）、移到废纸篓（体检 C7）
        model.showsActions =
          name == "launcher-files-actions" || name == "launcher-files-multi-actions"
        try snapshot(
          LauncherPanelView(model: model),
          size: NSSize(width: 720, height: LauncherPanelView.height(for: model)),
          dark: dark,
          to: "\(out)/\(name)\(dark ? "-dark" : "").png")
      }
    }
    // 文件拖出去时指针下的预览（issue #114）
    model.query = "open 报告"
    model.showFiles(found, for: try #require(model.fileRequest))
    for dark in [false, true] {
      let image = try #require(
        LauncherPanelView.dragPreview(model.results[0], colorScheme: dark ? .dark : .light))
      let bitmap = try #require(image.tiffRepresentation.flatMap(NSBitmapImageRep.init(data:)))
      try #require(bitmap.representation(using: .png, properties: [:]))
        .write(to: URL(filePath: "\(out)/launcher-files-drag\(dark ? "-dark" : "").png"))
    }
    // 系统命令：固定命令（screen 搜到屏保 / 锁屏）、上膛（清倒废纸篓按了一下）、quit 的补全提示、
    // quit 列正在运行的 App（按住 ⌘ 看强制退出）、eject 列宗卷。执行是默认的空 perform，不会真做
    model.folderHint = nil
    model.commandTargets = { verb in
      verb == .eject
        ? [
          LauncherItem(
            kind: .path, target: "/Volumes/Kitty Tools", title: "Kitty Tools",
            subtitle: "/Volumes/Kitty Tools", contentType: .volume)
        ]
        : [apps[3], apps[0], apps[2]]
    }
    for dark in [false, true] {
      for (name, query) in [
        ("launcher-system", "screen"), ("launcher-system-armed", "emptytrash"),
        ("launcher-quit-prompt", "quit"), ("launcher-quit", "quit "),
        ("launcher-quit-force", "quit "),
        ("launcher-eject", "eject "),
      ] {
        model.query = query
        if name == "launcher-system-armed", let first = model.results.first { model.execute(first) }
        model.alternate = name == "launcher-quit-force" ? .command : .none
        try snapshot(
          LauncherPanelView(model: model),
          size: NSSize(width: 720, height: LauncherPanelView.height(for: model)),
          dark: dark,
          to: "\(out)/\(name)\(dark ? "-dark" : "").png")
      }
    }
    model.alternate = .none
    // 路径模式（2026-11-18）：临时目录里一个隐藏文件夹 .local（同反馈里的例子），列出里面的（第一行是它自己）、
    // 按开头筛、⌘K；东西多的一个滚到底（第一行固定着）
    let shotRoot = FileManager.default.temporaryDirectory.appending(path: "kitty-shot-\(UUID())")
      .resolvingSymlinksInPath()
    defer { try? FileManager.default.removeItem(at: shotRoot) }
    let local = shotRoot.appending(path: ".local")
    for folder in ["bin", "share", ".cache"] {
      try FileManager.default.createDirectory(
        at: local.appending(path: folder), withIntermediateDirectories: true)
    }
    for file in ["README.md", ".env"] { try Data().write(to: local.appending(path: file)) }
    let many = shotRoot.appending(path: "many")
    try FileManager.default.createDirectory(at: many, withIntermediateDirectories: true)
    for index in 1...20 { try Data().write(to: many.appending(path: "\(index).txt")) }
    for dark in [false, true] {
      for (name, query) in [
        ("launcher-path", local.path), ("launcher-path-filter", local.path + "/s"),
        ("launcher-path-selected", local.path),
        ("launcher-path-visible", local.path),
        ("launcher-path-actions", local.path + "/"),
      ] {
        // 眼睛关着的那张：隐藏的不列；不读宿主 App 的偏好
        let shows = name != "launcher-path-visible"
        model.showsPathHidden = (get: { shows }, set: { _ in })
        model.query = ""
        model.query = query
        await model.pathLookup()
        if name == "launcher-path-selected" { model.selection = 2 }
        model.showsActions = name == "launcher-path-actions"
        try snapshot(
          LauncherPanelView(model: model),
          size: NSSize(width: 720, height: LauncherPanelView.height(for: model)),
          dark: dark,
          to: "\(out)/\(name)\(dark ? "-dark" : "").png")
      }
    }
    model.showsActions = false
    model.query = many.path
    await model.pathLookup()
    for dark in [false, true] {
      model.selection = 0
      try snapshot(
        LauncherPanelView(model: model),
        size: NSSize(width: 720, height: LauncherPanelView.height(for: model)), dark: dark,
        to: "\(out)/launcher-path-scrolled\(dark ? "-dark" : "").png"
      ) { _ in
        _ = model.handleCommand(#selector(NSResponder.moveUp(_:)))
        RunLoop.main.run(until: Date.now.addingTimeInterval(0.8))
      }
    }
    try await renderLauncherBatch6(out, usage: usage, apps: apps)
    try renderLauncherFollow(out)
  }

  /// 第 10 批：结果多时连按 ↓ 列表跟着滚。40 行结果，窗口出来后逐下按 ↓ 到第 30 行（每下只隔 0.03 s，比滚动动画短：
  /// 以前会有窗口停在半路，见 ListReveal 的补滚），出图时第 30 行（「项目 31」）完整在列表里、带高亮，底下留一格内缩；
  /// 再按 ↑ 回到第 0 行：列表回到顶部。reset：按到第 30 行后输入没有结果的词（列表换成「没有匹配」）再改回来，
  /// 重建的列表从顶上开始、第 0 行带高亮（评审：ScrollPosition 在面板上，不复位会停在旧 y）
  private func renderLauncherFollow(_ out: String) throws {
    let apps = (1...40).map { index in
      LauncherItem(
        kind: .app, target: "/Applications/项目 \(index).app", title: "项目 \(index)",
        subtitle: "", names: [LauncherMatch.fold("项目 \(index)"), "xiangmu"])
    }
    let model = LauncherModel(
      usage: try LauncherUsage(db: Database(path: ":memory:")), apps: apps)
    model.boundHotKey = { $0.defaultHotKey }
    // 没有搜索引擎、关掉 open（不出「在文件里搜」，产品体检 B1）：搜不到时列表整个换成「没有匹配」（reset 要的就是这个）
    model.engines = { [] }
    model.commandSettings = { .init(off: ["builtin:open"]) }
    func press(_ selector: Selector, times: Int) {
      for _ in 0..<times {
        _ = model.handleCommand(selector)
        RunLoop.main.run(until: Date.now.addingTimeInterval(0.03))
      }
      RunLoop.main.run(until: Date.now.addingTimeInterval(0.8))
    }
    for dark in [false, true] {
      for (name, up) in [
        ("launcher-follow", 0), ("launcher-follow-top", 30), ("launcher-follow-reset", 0),
      ] {
        model.query = ""
        model.query = "xiangmu"
        try snapshot(
          LauncherPanelView(model: model),
          size: NSSize(width: 720, height: LauncherPanelView.height(for: model)), dark: dark,
          to: "\(out)/\(name)\(dark ? "-dark" : "").png"
        ) { _ in
          press(#selector(NSResponder.moveDown(_:)), times: 30)
          press(#selector(NSResponder.moveUp(_:)), times: up)
          guard name == "launcher-follow-reset" else { return }
          model.query = "zqzqzq"
          #expect(model.results.isEmpty)
          RunLoop.main.run(until: Date.now.addingTimeInterval(0.3))
          model.query = "xiangmu"
          RunLoop.main.run(until: Date.now.addingTimeInterval(0.8))
        }
      }
    }
  }

  /// 体检第 6 批：单位换算 / 进制 / 千分位（带 ⌘K 的复制项）、系统设置面板、浏览历史（排在用过的网址后面，网站图标是
  /// 开头摆的假图）、kill 列后台进程（按端口、⌘↩ 上膛）、port 列在监听的端口（补全提示、按端口号筛、⌘↩ 上膛）。
  /// 进程、历史都是注入的，不跑 ps、不读 Chrome
  private func renderLauncherBatch6(_ out: String, usage: LauncherUsage, apps: [LauncherItem])
    async throws
  {
    usage.record(
      LauncherItem(kind: .url, target: "https://github.com/", title: "GitHub", subtitle: ""),
      query: "")
    let model = LauncherModel(usage: usage, apps: apps + AppCatalog.panes())
    model.boundHotKey = { $0.defaultHotKey }
    model.historyItems = {
      BrowserHistory.items([
        .init(
          url: "https://github.com/trending", title: "Trending repositories on GitHub today",
          visitedAt: .now - 7200),
        .init(
          url: "https://github.com/apple/swift/pulls", title: "Pull requests · apple/swift",
          visitedAt: .now - 3 * 86_400),
        .init(
          url: "https://developer.mozilla.org/en-US/docs/Web/CSS/grid",
          title: "grid - CSS: Cascading Style Sheets | MDN", visitedAt: .now - 86_400),
        // 上百字的标题（第五轮体检 U9）：挤的是标题和副标题，行尾的类型标签不被压缩
        .init(
          url:
            "https://github.com/swiftlang/swift-evolution/blob/main/proposals/0461-async-function-isolation.md",
          title:
            "swift-evolution/proposals/0461-async-function-isolation.md at main · swiftlang/swift-evolution · Run nonisolated async functions on the caller’s actor by default",
          visitedAt: .now - 2 * 86_400),
      ])
    }
    // ip：Wi-Fi + 一块 VPN，开着代理时两家看到的外网地址不一样（文档用的保留地址，不是真的）
    model.localAddresses = {
      IPAddresses.localItems(
        [
          .init(interface: "en0", address: "192.168.1.23"),
          .init(interface: "utun4", address: "10.8.0.6"),
        ],
        primary: "en0", names: ["en0": "Wi-Fi"])
    }
    model.publicAddress = { $0 == .domestic ? "203.0.113.7" : "198.51.100.24" }
    let home = NSHomeDirectory()
    model.processTargets = { verb in
      let node = "/opt/homebrew/bin/node"
      guard verb == .port else {
        return Processes.items(
          [
            .init(pid: 4321, memory: 312 << 20, path: node),
            .init(pid: 5173, memory: 180 << 20, path: node),
            .init(
              pid: 902, memory: 96 << 20, path: "/Users/me/.pyenv/versions/3.12.4/bin/python3.12"
            ),
            .init(
              pid: 1474, memory: 64 << 20,
              path: "/Applications/Clash Verge.app/Contents/MacOS/clash-verge"),
            .init(pid: 387, memory: 8 << 20, path: "/usr/sbin/cfprefsd"),
          ], ports: [4321: [3000], 5173: [5173], 902: [8000, 8001]], excluding: [])
      }
      // 三个同名的 node 靠工作目录分开；控制中心的工作目录是根目录（不写）；微信是程序坞里的 App（装了就是它的图标）
      return Processes.portItems(
        [
          .init(pid: 4321, memory: 0, path: node), .init(pid: 5173, memory: 0, path: node),
          .init(pid: 5190, memory: 0, path: node),
          .init(pid: 902, memory: 0, path: "/Users/me/.pyenv/versions/3.12.4/bin/python3.12"),
          .init(
            pid: 417, memory: 0,
            path: "/System/Library/CoreServices/ControlCenter.app/Contents/MacOS/ControlCenter"),
          .init(
            pid: 621, memory: 0,
            path: "/Applications/Postgres.app/Contents/Versions/18/bin/postgres"),
          .init(pid: 1885, memory: 0, path: "/Applications/WeChat.app/Contents/MacOS/WeChat"),
        ],
        ports: [
          4321: [3000], 5173: [5173], 5190: [5174], 902: [8000], 417: [5000, 7000], 621: [5432],
          1885: [14013],
        ],
        directories: [
          4321: home + "/Codes/class-reunion/apps/server",
          5173: home + "/Codes/class-reunion/apps/web",
          5190: home + "/Codes/class-reunion/apps/admin", 902: home + "/Codes/notes-api",
          417: "/", 621: home + "/Library/Application Support/Postgres/var-18",
        ], apps: [1885: .init(path: "/Applications/WeChat.app", name: "微信")])
    }
    // 汇率换算（2026-11-04）：注入的表，不联网；「没取到」那张不给表（截图里的模型取表一律取不到）
    let rates = ExchangeRates.Table(
      date: "2026-11-03", fetchedAt: .now,
      rates: ["USD": 1, "CNY": 6.6714, "JPY": 157.84, "MYR": 4.2])
    for dark in [false, true] {
      for (name, query) in [
        ("launcher-currency", "100 usd to cny"), ("launcher-currency-failed", "100 美元 转 日元"),
        ("launcher-actions-currency", "100 usd to jpy"), ("launcher-currency-prompt", "汇率"),
        ("launcher-currency-prompt-option", "curr"), ("launcher-prompt-cn", "端口"),
        ("launcher-prompt-cb", "cb"), ("launcher-currency-hint", "100 美元 转 英"),
        ("launcher-currency-hint-empty", "100 美元 转"), ("launcher-currency-rate", "美元兑人民币"),
        ("launcher-currency-spoken", "100万日元是多少人民币"),
        ("launcher-currency-name", "100 美元 转 马来西亚林吉特"),
        ("launcher-units", "10 km to mi"), ("launcher-units-cn", "30 摄氏度 转 华氏度"),
        ("launcher-radix", "255 in hex"), ("launcher-calc-group", "1234567*3"),
        ("launcher-actions-calc", "0xff+1"), ("launcher-settings", "蓝牙"),
        ("launcher-settings-privacy", "yinsi"), ("launcher-history", "git"),
        ("launcher-kill", "kill "), ("launcher-kill-port", "kill :3000"),
        ("launcher-kill-force", "kill no"), ("launcher-port-prompt", "port"),
        ("launcher-port", "port "), ("launcher-port-filter", "port 5"),
        ("launcher-port-force", "port 3000"), ("launcher-port-app", "port 微信"),
        ("launcher-ip", "ip"),
      ] {
        model.rates = name == "launcher-currency-failed" ? nil : rates
        model.query = query
        await model.processLookup()
        await model.ipLookup()
        await model.ratesFetch()
        model.showsActions = ["launcher-actions-calc", "launcher-actions-currency"].contains(name)
        // 按住 ⌥ 时选中行的副标题换成替代动作（同 Alfred 按住修饰键换副标题）
        model.alternate = name == "launcher-currency-prompt-option" ? .option : .none
        if ["launcher-kill-force", "launcher-port-force"].contains(name),
          let first = model.results.first
        {
          model.commandReturn(first)
        }
        try snapshot(
          LauncherPanelView(model: model),
          size: NSSize(width: 720, height: LauncherPanelView.height(for: model)),
          dark: dark,
          to: "\(out)/\(name)\(dark ? "-dark" : "").png")
      }
    }
  }

  /// 识字核对窗口（2026-12-30）：按段接好、标出光标那一行，和表格，图以 text-proof- 开头，几秒：
  /// -only-testing:'KittyToolsTests/SnapshotProbeTests/textProof()'
  @Test(.enabled(if: directory != nil)) func textProof() async throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    for table in [false, true] {
      let image = try #require(TextProofTests.sample(table: table))
      let model = TextProofModel(
        image: image, lines: try #require(await OCR.recognizeLines(in: image)), joined: true)
      if table { await model.choose(.table) } else { model.caretLine = 1 }
      for dark in [false, true] {
        try snapshot(
          TextProofView(model: model, translate: { _ in }, copied: {}),
          size: NSSize(width: 900, height: 508), dark: dark,
          to: "\(out)/text-proof-\(table ? "table" : "text")\(dark ? "-dark" : "").png")
      }
    }
  }

  /// 截图圆角（2026-11-20 用户：悬停是圆角、单击选中后变直角；要圆角、图也要圆角、设置里能调）：假桌面上一扇圆角 16.5 的
  /// 窗口，「截图圆角」调成 16 时悬停、单击选中、选中后悬停左上角（加粗的边和圆弧）、方向键挪过一点、悬停窗口里的元素、
  /// 关着「窗口截图带阴影」时悬停、拖出来的选区（拖动中、选中），默认（直角，产品体检 A6）时拖出来的选区和悬停、单击窗口
  /// （窗口照旧按它的圆角），和拷贝出去的那张图（调成 16，垫棋盘格看透明的角），
  /// 图以 corner- 开头，几秒：-only-testing:'KittyToolsTests/SnapshotProbeTests/windowCorners()'
  @Test(.enabled(if: directory != nil)) func windowCorners() async throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    let size = NSSize(width: 600, height: 420)
    let frame = CGRect(x: 90, y: 90, width: 400, height: 250)
    let space = try #require(CGColorSpace(name: CGColorSpace.sRGB))
    let context = try #require(
      CGContext(
        data: nil, width: Int(size.width) * 2, height: Int(size.height) * 2, bitsPerComponent: 8,
        bytesPerRow: 0, space: space, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
    context.scaleBy(x: 2, y: 2)
    // 壁纸 + 一扇圆角 16.5 的窗口（标题栏、几行字的灰条）
    context.setFillColor(CGColor(srgbRed: 0.16, green: 0.42, blue: 0.47, alpha: 1))
    context.fill(CGRect(origin: .zero, size: size))
    context.addPath(
      CGPath(roundedRect: frame, cornerWidth: 16.5, cornerHeight: 16.5, transform: nil))
    context.setFillColor(CGColor(gray: 0.97, alpha: 1))
    context.fillPath()
    context.setFillColor(CGColor(gray: 0.82, alpha: 1))
    for row in 0..<6 {
      context.fill(
        CGRect(x: frame.minX + 24, y: frame.maxY - 60 - CGFloat(row) * 28, width: 280, height: 10))
    }
    let desktop = try #require(context.makeImage())
    let suite = TestDefaults.name("kitty-snapshot-corners")
    let prefs = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    let region = CGRect(x: 40, y: 40, width: 300, height: 160)
    let states: [(String, Bool, (SelectionView) -> Void)] = [
      ("corner-window-hover", true, { $0.mouse = CGPoint(x: 300, y: 160) }),
      (
        "corner-window-selected", true,
        {
          $0.clickedWindow = (7, frame, 0)
          $0.select(frame)
        }
      ),
      (
        "corner-window-selected-corner", true,
        {
          $0.clickedWindow = (7, frame, 0)
          $0.select(frame)
          $0.mouse = CGPoint(x: frame.minX + 2, y: frame.maxY - 2)
        }
      ),
      (
        "corner-window-moved", true,
        {
          $0.clickedWindow = (7, frame, 0)
          $0.select(frame.offsetBy(dx: 1, dy: 0))
        }
      ),
      ("corner-element-hover", true, { $0.mouse = CGPoint(x: 200, y: 265) }),
      (
        "corner-window-group", true,
        {
          // 右边那一扇没画，只看压暗和描边
          $0.windowGroup = [0, 1]
          $0.finishGroup()
        }
      ),
      ("corner-window-hover-off", false, { $0.mouse = CGPoint(x: 300, y: 160) }),
      (
        "corner-region-drag", true,
        {
          $0.selection = region
          $0.mouse = CGPoint(x: region.maxX, y: region.minY)
        }
      ),
      ("corner-region-selected", true, { $0.select(region) }),
      ("corner-region-square", true, { $0.select(region) }),
      ("corner-window-hover-square", true, { $0.mouse = CGPoint(x: 300, y: 160) }),
      (
        "corner-window-selected-square", true,
        {
          $0.clickedWindow = (7, frame, 0)
          $0.select(frame)
        }
      ),
    ]
    for (name, shadow, configure) in states {
      prefs.set(shadow, forKey: Prefs.screenshotWindowShadow)
      prefs.set(
        name.hasSuffix("square") ? Prefs.screenshotCornerRadiusDefault : 16,
        forKey: Prefs.screenshotCornerRadius)
      let session = SelectionSession(mode: .capture, lastRegion: .zero)
      session.measureRadius = { _ in 16.5 }
      session.findsElements = name.contains("element")
      // 指针那一行（问元素给的是全局坐标）
      session.findElements = { _, point in
        .chain([
          ElementFinder.Layer(
            frame: CGRect(x: point.x - 100, y: point.y - 15, width: 300, height: 30), name: "文本")
        ])
      }
      let view = SelectionView(
        image: desktop,
        windows: name.contains("group")
          ? [frame, CGRect(x: 510, y: 30, width: 70, height: 160)] : [frame],
        owners: [[4242]], windowIDs: [7], session: session,
        keepsColors: false, showsHint: false, loupe: .off)
      view.styleDefaults = prefs
      try renderLayers(
        view, size: size, dark: false, configure: configure, to: "\(out)/\(name).png")
    }
    // 拷贝出去的那张：拖出来的选区按调成 16 的圆角裁成透明的角，垫在棋盘格上
    prefs.set(16, forKey: Prefs.screenshotCornerRadius)
    let session = SelectionSession(mode: .capture, lastRegion: .zero)
    let view = SelectionView(
      image: desktop, windows: [frame], session: session, keepsColors: false, showsHint: false,
      loupe: .off)
    view.styleDefaults = prefs
    let window = NSWindow(
      contentRect: NSRect(origin: NSPoint(x: -20000, y: -20000), size: size),
      styleMask: [.borderless], backing: .buffered, defer: false)
    window.isReleasedWhenClosed = false
    window.contentView = view
    view.select(region)
    let outcome = await withCheckedContinuation { continuation in
      session.continuation = continuation
      view.output(.copy)
      session.continuation?.resume(returning: nil)
      session.continuation = nil
    }
    guard case .capture(let capture)? = outcome else { throw CocoaError(.featureUnsupported) }
    let shot = capture.image
    let board = try #require(
      CGContext(
        data: nil, width: shot.width, height: shot.height, bitsPerComponent: 8, bytesPerRow: 0,
        space: space, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
    for row in 0..<(shot.height / 16 + 1) {
      for column in 0..<(shot.width / 16 + 1) {
        board.setFillColor(CGColor(gray: (row + column) % 2 == 0 ? 1 : 0.85, alpha: 1))
        board.fill(CGRect(x: column * 16, y: row * 16, width: 16, height: 16))
      }
    }
    board.draw(shot, in: CGRect(x: 0, y: 0, width: shot.width, height: shot.height))
    let composed = try #require(board.makeImage())
    let png = try #require(
      NSBitmapImageRep(cgImage: composed).representation(using: .png, properties: [:]))
    try png.write(to: URL(filePath: "\(out)/corner-output.png"))
  }
  /// 框选遮罩：截图翻译的待选（整屏轻暗 + 提示）和拖动中（选区外变暗），截图的悬停窗口 + 放大镜、拖动中（尺寸）、
  /// 调整（手柄 + 工具栏，深浅色）。图层要在窗口里显示过才有内容，所以放进屏外窗口再 render
  private func renderSelection(_ out: String) throws {
    let frozen = try ScreenshotTests.render([
      "The quick brown fox jumps over the lazy dog", "敏捷的棕色狐狸跳过了懒狗", "日本語のテキスト",
    ])
    let translate: [(String, (SelectionView) -> Void)] = [
      ("select-idle", { _ in }),
      ("select-drag", { $0.selection = CGRect(x: 10, y: 95, width: 440, height: 60) }),
      // 翻译 / 识字的放大镜：只有格子，没有色值那张卡（2026-10-26）
      ("select-loupe", { $0.mouse = CGPoint(x: 300, y: 110) }),
    ]
    for (name, configure) in translate {
      try renderLayers(
        SelectionView(
          image: frozen,
          session: SelectionSession(mode: .quick, hint: "拖动框选要翻译的文字　Esc 取消"),
          showsHint: true, loupe: .full),
        size: NSSize(width: 600, height: 180), dark: false, configure: configure,
        to: "\(out)/\(name).png")
    }
    let desktop = try ScreenshotTests.render([
      "Finder  File  Edit  View", "The quick brown fox jumps over the lazy dog", "敏捷的棕色狐狸跳过了懒狗",
      "日本語のテキスト", "한국어 텍스트", "Привет мир", "Hello World", "#3478F6",
    ])
    let windows = [
      CGRect(x: 40, y: 250, width: 360, height: 130), CGRect(x: 0, y: 0, width: 600, height: 480),
    ]
    let selection = CGRect(x: 60, y: 200, width: 300, height: 150)
    // 四种标注各一个，选中蓝色箭头（样式栏显示它的颜色和粗细），当前工具是矩形
    let annotate: (SelectionView) -> Void = { view in
      view.select(selection)
      let arrow = Annotation(
        shape: .arrow(from: CGPoint(x: 240, y: 230), to: CGPoint(x: 330, y: 300)),
        style: .init(color: .blue, weight: .medium))
      view.annotations = [
        Annotation(shape: .rectangle(CGRect(x: 76, y: 282, width: 130, height: 40))),
        Annotation(shape: .mosaic(CGRect(x: 70, y: 206, width: 150, height: 34))),
        Annotation(
          shape: .text("看这里", origin: CGPoint(x: 230, y: 345)),
          style: .init(color: .red, weight: .large)),
        arrow,
      ]
      view.tool = .rectangle
      view.selectedAnnotation = arrow.id
    }
    // 截图翻译盖回截图上时放不下的段：选区外的译文卡片（2026-11-08 拍板 B1–B4）
    let translateCard: (SelectionView) -> Void = { view in
      view.select(selection)
      view.showTranslationCard(
        [
          .init(
            source: "识别元素的默认值改为关闭，保留原色以便验证",
            translation:
              "Change the default value of the recognition element to off, and keep the original color for verification."
          )
        ], translation: "", toggles: false)
    }
    // 全部排得下时翻完挂的窄栏（第二轮 E1）：看原文、拷贝、✕
    let translateBar: (SelectionView) -> Void = { view in
      view.select(selection)
      view.showTranslationCard([], translation: "Translated text", toggles: true)
    }
    let capture: [(String, Bool, (SelectionView) -> Void)] = [
      ("capture-hover", false, { $0.mouse = CGPoint(x: 150, y: 330) }),
      (
        "capture-crosshair", false,
        {
          $0.mouse = CGPoint(x: 150.4, y: 330.6)
          if let command = NSEvent.keyEvent(
            with: .flagsChanged, location: .zero, modifierFlags: .command, timestamp: 0,
            windowNumber: 0, context: nil, characters: "", charactersIgnoringModifiers: "",
            isARepeat: false, keyCode: 55)
          {
            $0.flagsChanged(with: command)
          }
        }
      ),
      (
        "capture-draw", false,
        {
          $0.selection = selection
          $0.mouse = CGPoint(x: selection.maxX, y: selection.minY)
        }
      ),
      ("capture-adjust", false, { $0.select(selection) }),
      ("capture-adjust-dark", true, { $0.select(selection) }),
      ("capture-translate-card", false, translateCard),
      ("capture-translate-card-dark", true, translateCard),
      ("capture-translate-bar", false, translateBar),
      ("capture-annotate", false, annotate),
      ("capture-annotate-dark", true, annotate),
      (
        "capture-text", false,
        {
          $0.select(selection)
          $0.tool = .text
          $0.beginEditing(at: CGPoint(x: 90, y: 340))
          ($0.window?.firstResponder as? NSTextView)?.insertText(
            "输入中的文字", replacementRange: NSRange(location: NSNotFound, length: 0))
        }
      ),
    ]
    for (name, dark, configure) in capture {
      // 悬停的窗口按它量出来的圆角画（cornerRadius(of:)；这里不问 ScreenCaptureKit）
      let session = SelectionSession(mode: .capture, lastRegion: .zero)
      session.measureRadius = { _ in WindowShot.defaultRadius }
      try renderLayers(
        SelectionView(
          image: desktop, windows: windows, windowIDs: [1, 2], session: session, showsHint: true,
          loupe: .full),
        size: NSSize(width: 600, height: 480), dark: dark, configure: configure,
        to: "\(out)/\(name).png")
    }
    // ⌥S 盖回截图的截图翻译也认元素（2026-11-16）：悬停框出指针下那一行，顶部提示是「单击翻译 · 滚轮 · Tab」
    let session = SelectionSession(mode: .capture, lastRegion: .zero)
    session.autoTranslates = true
    session.findsElements = true
    session.findElements = { _, point in
      .chain([
        ElementFinder.Layer(
          frame: CGRect(x: point.x - 120, y: point.y - 12, width: 240, height: 24), name: "文本")
      ])
    }
    try renderLayers(
      SelectionView(
        image: desktop, windows: windows, owners: [[4242], []], session: session,
        keepsColors: false, showsHint: true, loupe: .full),
      size: NSSize(width: 600, height: 480), dark: false,
      configure: { $0.mouse = CGPoint(x: 160, y: 330) }, to: "\(out)/capture-translate-hover.png")
  }

  /// 长截图面板：刚开始（还没预览）、拼了一段（预览 + 尺寸）、对不上（橙色提示）、自动滚动中，深浅色
  /// 长图标注窗口的画布：长图上画了矩形、箭头、序号，选中的那条带虚线框和手柄（工具栏是 HUD 皮肤，
  /// 和长截图面板一样在 macOS 26 起的玻璃下渲染出来是空白，这里只出画布）
  /// 截图历史窗口（历史第 2 批）：空的、有几条（按天分组、选中一条出右边的预览）、搜不到，深浅各一张；
  /// 空状态按设置说（第四轮体检 U13）：保留 7 天的、截图历史关着的（临时偏好域，用完删掉；不用 register——注册域是
  /// 整个进程共用的，会漏给 UserDefaults.standard 和后面的测试）
  private func renderShotHistory(_ out: String) throws {
    let root = FileManager.default.temporaryDirectory.appending(path: "kitty-shot-history-shots")
    try? FileManager.default.removeItem(at: root)
    let history = try ShotHistory(
      db: Database(path: ":memory:"), directory: root.appending(path: "shots"))
    defer { try? FileManager.default.removeItem(at: root) }
    let model = ShotHistoryModel(history: history)
    let suites = [TestDefaults.name("kitty-snapshot"), TestDefaults.name("kitty-snapshot")]
    let keeps = try #require(UserDefaults(suiteName: suites[0]))
    let off = try #require(UserDefaults(suiteName: suites[1]))
    defer {
      for name in suites { TestDefaults.remove(name) }
    }
    for prefs in [keeps, off] { prefs.set(true, forKey: Feature.screenshot.prefsKey) }
    keeps.set(true, forKey: Prefs.shotHistory)
    keeps.set(7, forKey: Prefs.shotHistoryDays)
    off.set(false, forKey: Prefs.shotHistory)
    for dark in [false, true] {
      try snapshot(
        ShotHistoryView(model: model).settingsDefaults(keeps),
        size: NSSize(width: 900, height: 560),
        dark: dark, to: "\(out)/shot-history-empty\(dark ? "-dark" : "").png")
      try snapshot(
        ShotHistoryView(model: model).settingsDefaults(off), size: NSSize(width: 900, height: 560),
        dark: dark, to: "\(out)/shot-history-off\(dark ? "-dark" : "").png")
    }
    // 摆几条（图不写盘：缩略图读不到就画种类符号，网格的排法一样看得出来）
    let now = Date.now
    let made: [(ShotHistory.Kind, Double, String?)] = [
      (.shot, 0, "Safari"), (.scroll, 0.02, "Chrome"), (.shot, 0.05, "Xcode"),
      (.video, 1.1, "Keynote"), (.audio, 1.2, nil), (.gif, 2.3, "Safari"),
    ]
    var items: [ShotHistory.Item] = []
    for (kind, daysAgo, source) in made {
      items.append(
        ShotHistory.Item(
          id: UUID(), kind: kind, createdAt: now.addingTimeInterval(-daysAgo * 86400),
          pixelSize: CGSize(width: 1600, height: 1000), scale: 2, source: source,
          savedPath: kind == .shot ? nil : "/tmp/\(kind.rawValue).mov",
          filePath: [ShotHistory.Kind.video, .audio, .gif].contains(kind)
            ? "/tmp/\(kind.rawValue).mov" : nil,
          annotations: kind == .shot
            ? [Annotation(shape: .rectangle(CGRect(x: 1, y: 2, width: 3, height: 4)))] : [],
          bytes: 1024))
    }
    history.seed(items)
    model.selection = items.first?.id
    for dark in [false, true] {
      try snapshot(
        ShotHistoryView(model: model), size: NSSize(width: 900, height: 560), dark: dark,
        to: "\(out)/shot-history\(dark ? "-dark" : "").png")
    }
    // 录屏那条（第四轮体检 U1）：右边是打开 / 拷贝 / 转成 GIF / 压缩 / 在访达中显示 / 删除
    model.selection = items.first { $0.kind == .video }?.id
    try snapshot(
      ShotHistoryView(model: model), size: NSSize(width: 900, height: 560), dark: false,
      to: "\(out)/shot-history-video.png")
    model.selection = items.first?.id
    // 多选（2026-10-27）：右边换成「已选 N 项」和能一起做的那几件
    model.picked = Set(items.prefix(3).map(\.id))
    model.anchor = items.first?.id
    try snapshot(
      ShotHistoryView(model: model), size: NSSize(width: 900, height: 560), dark: false,
      to: "\(out)/shot-history-many.png")
    model.picked = []
    model.search = "找不到的东西"
    try snapshot(
      ShotHistoryView(model: model), size: NSSize(width: 900, height: 560), dark: false,
      to: "\(out)/shot-history-nothing.png")
  }

  /// 长图 / 历史的标注窗口里的画布（几秒，图以 scroll-editor- 开头）：标注、正调着裁剪框、裁好了
  @Test(.enabled(if: directory != nil)) func annotateOverlay() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    let page = try ScreenshotTests.render([
      "The quick brown fox jumps over the lazy dog", "敏捷的棕色狐狸跳过了懒狗", "日本語のテキスト",
      "한국어 텍스트", "Привет мир", "Hello World", "第七行", "第八行", "第九行", "第十行", "第十一行",
      "第十二行", "第十三行", "第十四行",
    ])
    let long = try #require(page.cropping(to: CGRect(x: 0, y: 0, width: 1200, height: 1600)))
    let canvas = ScrollCanvas(image: long, scale: 2)
    let rectangle = Annotation(
      shape: .rectangle(CGRect(x: 40, y: 560, width: 300, height: 90)),
      style: Annotation.Style(color: .red, weight: .medium))
    canvas.annotations = [
      rectangle,
      Annotation(
        shape: .arrow(from: CGPoint(x: 460, y: 420), to: CGPoint(x: 340, y: 540)),
        style: Annotation.Style(color: .red, weight: .medium)),
      Annotation(
        shape: .counter(1, center: CGPoint(x: 70, y: 700)),
        style: Annotation.Style(color: .blue, weight: .medium)),
    ]
    // 虚线：矩形、椭圆、直线、弯的双头箭头，三档粗细
    let dashed: [(Annotation.Shape, Annotation.Weight)] = [
      (.rectangle(CGRect(x: 380, y: 560, width: 190, height: 70)), .medium),
      (.ellipse(CGRect(x: 380, y: 650, width: 190, height: 90)), .small),
      (.line(from: CGPoint(x: 40, y: 400), to: CGPoint(x: 300, y: 400)), .large),
      (.arrow(from: CGPoint(x: 40, y: 520), to: CGPoint(x: 300, y: 440)), .medium),
    ]
    canvas.annotations += dashed.map { shape, weight in
      var style = Annotation.Style(color: .green, weight: weight)
      style.dashed = true
      return Annotation(shape: shape, style: style)
    }
    // 点线、调过粗细和不透明度的、贴着字行的荧光笔、椭圆的聚光灯（2026-12-30）
    var dots = Annotation.Style(color: .blue, weight: .medium)
    dots.dotted = true
    var faint = Annotation.Style(color: .pink)
    faint.width = 14
    faint.opacity = 0.4
    let row = try #require(
      TextRow.at(CGPoint(x: 120, y: 640), in: long, viewSize: CGSize(width: 600, height: 800)))
    canvas.annotations += [
      Annotation(shape: .rectangle(CGRect(x: 30, y: 470, width: 100, height: 60)), style: dots),
      Annotation(
        shape: .arrow(from: CGPoint(x: 150, y: 480), to: CGPoint(x: 280, y: 500)), style: dots),
      Annotation(
        shape: .arrow(from: CGPoint(x: 400, y: 400), to: CGPoint(x: 560, y: 520)), style: faint),
      try #require(
        row.mark(
          from: CGPoint(x: 20, y: 640), to: CGPoint(x: 330, y: 636),
          style: Annotation.Style(color: .yellow), in: canvas.bounds)),
    ]
    canvas.selectedAnnotation = rectangle.id
    canvas.layoutSubtreeIfNeeded()
    let shown = CGRect(x: 0, y: 380, width: 600, height: 400)
    let bitmap = try #require(canvas.bitmapImageRepForCachingDisplay(in: shown))
    canvas.cacheDisplay(in: shown, to: bitmap)
    try #require(bitmap.representation(using: .png, properties: [:]))
      .write(to: URL(filePath: "\(out)/scroll-editor-canvas.png"))
    // 样式托盘和「更多样式」那块（材质屏外画不出来，垫深色）
    let desk = NSView(frame: CGRect(x: 0, y: 0, width: 640, height: 220))
    desk.wantsLayer = true
    desk.layer?.backgroundColor = NSColor(white: 0.2, alpha: 1).cgColor
    let window = NSWindow(
      contentRect: desk.frame, styleMask: .borderless, backing: .buffered, defer: false)
    window.isReleasedWhenClosed = false
    window.contentView = desk
    var picked = Annotation.Style(color: .red)
    picked.custom = 0x3FB6A8
    picked.opacity = 0.7
    picked.width = 9
    picked.dotted = true
    let tray = StyleBar()
    tray.update(tool: .rectangle, style: picked)
    tray.frame = CGRect(origin: CGPoint(x: 10, y: 180), size: tray.preferredSize)
    tray.applyGeometry()
    let more = StylePanel(tool: .rectangle, style: picked) { _, _ in }
    more.frame.origin = CGPoint(x: 200, y: 12)
    for view in [tray, more] as [NSView] { desk.addSubview(view) }
    desk.layoutSubtreeIfNeeded()
    let styles = try #require(desk.bitmapImageRepForCachingDisplay(in: desk.bounds))
    desk.cacheDisplay(in: desk.bounds, to: styles)
    try #require(styles.representation(using: .png, properties: [:]))
      .write(to: URL(filePath: "\(out)/annotate-styles.png"))
    canvas.annotations.append(
      Annotation(
        shape: .spotlight(CGRect(x: 120, y: 480, width: 300, height: 200)),
        style: Annotation.Style(option: 1)))
    let lit = try #require(canvas.bitmapImageRepForCachingDisplay(in: shown))
    canvas.cacheDisplay(in: shown, to: lit)
    try #require(lit.representation(using: .png, properties: [:]))
      .write(to: URL(filePath: "\(out)/annotate-spotlight.png"))
    canvas.annotations.removeLast()
    // 裁剪框开着（X17）：框外压暗、白边框、八个手柄
    canvas.selectedAnnotation = nil
    canvas.toggleCropping()
    canvas.setCropForSnapshot(CGRect(x: 60, y: 420, width: 420, height: 300))
    let cropped = try #require(canvas.bitmapImageRepForCachingDisplay(in: shown))
    canvas.cacheDisplay(in: shown, to: cropped)
    try #require(cropped.representation(using: .png, properties: [:]))
      .write(to: URL(filePath: "\(out)/scroll-editor-crop.png"))
    // 裁好了：框外的标注不画（1 号、箭头被裁掉一截），选中的那条的手柄还在外面
    canvas.finishCropping(apply: true)
    canvas.selectedAnnotation = rectangle.id
    let clipped = try #require(canvas.bitmapImageRepForCachingDisplay(in: shown))
    canvas.cacheDisplay(in: shown, to: clipped)
    try #require(clipped.representation(using: .png, properties: [:]))
      .write(to: URL(filePath: "\(out)/scroll-editor-cropped.png"))
  }

  private func renderScrollCapture(_ out: String) throws {
    let page = try ScreenshotTests.render([
      "The quick brown fox jumps over the lazy dog", "敏捷的棕色狐狸跳过了懒狗", "日本語のテキスト",
      "한국어 텍스트", "Привет мир", "Hello World", "第七行", "第八行",
    ])
    let first = try #require(page.cropping(to: CGRect(x: 0, y: 0, width: 1200, height: 480)))
    var stitcher = try #require(
      ScrollStitcher(first: first, scrollbarWidth: 32, maxHeight: 30_000))
    let opening = stitcher  // 刚开始：预览里是第一帧
    _ = stitcher.add(
      try #require(page.cropping(to: CGRect(x: 0, y: 360, width: 1200, height: 480))))
    var states: [(String, Bool, (ScrollCaptureHUD) -> Void)] = [
      (
        "scroll-start", false,
        {
          $0.show("在选区里滚动，或按空格自动滚动", width: 1200, height: 480)
          $0.updatePreview(stitcher: opening, scale: 2)
        }
      ),
      (
        "scroll-preview", false,
        {
          $0.show(
            "在选区里滚动，或按空格自动滚动", width: stitcher.width, height: stitcher.outputHeight)
          $0.updatePreview(stitcher: stitcher, scale: 2)
        }
      ),
      (
        "scroll-lost", false,
        {
          $0.show(
            "对不上了：往回滚一点，再慢慢滚", tone: .lost, width: stitcher.width,
            height: stitcher.outputHeight)
          $0.updatePreview(stitcher: stitcher, scale: 2)
        }
      ),
      (
        "scroll-auto-dark", true,
        {
          $0.isAutoScrolling = true
          $0.show(
            ScrollCapture.status(notice: nil, isFull: false, isLost: false, isAutoScrolling: true)
              .text, width: stitcher.width, height: stitcher.outputHeight)
          $0.updatePreview(stitcher: stitcher, scale: 2)
        }
      ),
    ]
    // 浏览态（滚轮往回看长图、右边一条位置指示条）：长图要比预览框高，所以另拼一张窄的
    let narrowFirst = try #require(page.cropping(to: CGRect(x: 0, y: 0, width: 400, height: 480)))
    let narrowNext = try #require(page.cropping(to: CGRect(x: 0, y: 360, width: 400, height: 480)))
    var narrow = try #require(
      ScrollStitcher(first: narrowFirst, scrollbarWidth: 32, maxHeight: 30_000))
    _ = narrow.add(narrowNext)
    let browsing = narrow
    states.append(
      (
        "scroll-browse", false,
        {
          $0.browseFrom = browsing.rows.lowerBound + 120
          $0.show(
            ScrollCapture.status(
              notice: nil, isFull: false, isLost: false, isAutoScrolling: false, isBrowsing: true
            ).text, width: browsing.width, height: browsing.outputHeight)
          $0.updatePreview(stitcher: browsing, scale: 2)
        }
      ))
    // 正常结束（到底 / 到顶 / 最长）不变橙（体检 B42），深浅色；缺授权是橙字（不抖）
    for (name, dark, status) in [
      (
        "scroll-full", false,
        ScrollCapture.status(notice: nil, isFull: true, isLost: false, isAutoScrolling: false)
      ),
      (
        "scroll-full-dark", true,
        ScrollCapture.status(notice: nil, isFull: true, isLost: false, isAutoScrolling: false)
      ),
      (
        "scroll-permission", false,
        ScrollCapture.Status(text: "自动滚动需要「辅助功能」授权，授权后点 ▶ 开始", tone: .warning)
      ),
      // 拼上过东西后第一下 Esc 只上膛（第四轮体检 U3）：危险色，深浅色
      (
        "scroll-armed", false,
        ScrollCapture.status(
          notice: nil, isFull: false, isLost: false, isAutoScrolling: false, isArmed: true)
      ),
      (
        "scroll-armed-dark", true,
        ScrollCapture.status(
          notice: nil, isFull: false, isLost: false, isAutoScrolling: false, isArmed: true)
      ),
    ] {
      states.append(
        (
          name, dark,
          {
            $0.show(
              status.text, tone: status.tone, width: stitcher.width, height: stitcher.outputHeight)
            $0.updatePreview(stitcher: stitcher, scale: 2)
          }
        ))
    }
    for (name, dark, configure) in states {
      let hud = ScrollCaptureHUD()
      try renderLayers(
        hud, size: NSSize(width: ScrollCaptureHUD.width, height: 360), dark: dark,
        configure: { _ in }, prepare: { configure(hud) }, to: "\(out)/\(name).png")
    }
  }

  private func renderLayers(
    _ view: NSView, size: NSSize, dark: Bool, configure: (SelectionView) -> Void,
    prepare: () -> Void = {}, to path: String
  ) throws {
    let window = NSWindow(
      contentRect: NSRect(origin: NSPoint(x: -20000, y: -20000), size: size),
      styleMask: [.borderless], backing: .buffered, defer: false)
    window.appearance = NSAppearance(named: dark ? .darkAqua : .aqua)
    view.wantsLayer = true
    window.contentView = view
    if let view = view as? SelectionView { configure(view) }
    window.orderFront(nil)
    window.layoutIfNeeded()
    prepare()  // 布局之后再设（预览按自己的实际大小出图）
    for _ in 0..<5 { RunLoop.main.run(until: Date.now.addingTimeInterval(0.1)) }
    let scale = 2
    let bitmap = try #require(
      NSBitmapImageRep(
        bitmapDataPlanes: nil, pixelsWide: Int(size.width) * scale,
        pixelsHigh: Int(size.height) * scale, bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true,
        isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0))
    let context = try #require(NSGraphicsContext(bitmapImageRep: bitmap)).cgContext
    context.scaleBy(x: CGFloat(scale), y: CGFloat(scale))
    try #require(view.layer).render(in: context)
    try #require(bitmap.representation(using: .png, properties: [:])).write(to: URL(filePath: path))
    window.orderOut(nil)
  }

  /// 把视图树里表格的每一行摆成强调态（key 窗口里第一响应者表格的样子）
  private static func emphasizeTableRows(_ view: NSView) {
    if let table = view as? NSTableView {
      for row in 0..<table.numberOfRows {
        table.rowView(atRow: row, makeIfNecessary: false)?.isEmphasized = true
      }
    }
    view.subviews.forEach(emphasizeTableRows)
  }

  /// 摆成「发现了新版本」的 Updater（面板底栏的「更新到 x」从环境里取它）
  private static func pendingUpdate(obstacle: Updater.Obstacle? = nil) throws -> Updater {
    Updater(
      state: .available(
        .init(
          version: "0.4.0", archive: try #require(URL(string: "https://example.com/Kitty.zip")),
          page: Updater.releasesPage)), obstacle: obstacle)
  }

  /// 设置 › 通用「导出与导入」的两张表单（2026-10-07）：导出（默认、勾了「包含密钥」露出密码框、一条片段和生词都没有时
  /// 那两类停用）、导入（带密钥的文件，文件里的保留天数比本机短、新打开了退出时清空 → 橙字提醒）。设置、快捷键读临时偏好域，
  /// 片段、收藏、生词本在内存库里，密钥是假的，不读钥匙串
  private func renderTransfer(_ out: String) throws {
    let suite = TestDefaults.name("kitty-snapshot")
    let prefs = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    prefs.set(AppAppearance.dark.rawValue, forKey: Prefs.appearance)
    prefs.set(1, forKey: Prefs.clipboardRetentionDays)
    prefs.set(true, forKey: Prefs.clipboardClearOnQuit)
    prefs.set(true, forKey: Prefs.translateCopyToTranslate)
    prefs.set(
      HotKeyAction.stored(HotKey(keyCode: kVK_ANSI_V, modifiers: cmdKey | shiftKey)),
      forKey: HotKeyAction.clipboard.prefsKey)
    prefs.set(HotKeyAction.stored(nil), forKey: HotKeyAction.recognizeText.prefsKey)
    var deepseek = TranslateService.newAI()
    deepseek.id = "ai:1a2b3c4d"
    deepseek.name = "DeepSeek"
    deepseek.baseURL = "https://api.deepseek.com/v1"
    var ollama = TranslateService.newAI()
    ollama.id = "ai:5e6f7a8b"
    ollama.name = "Ollama"
    ollama.baseURL = "http://127.0.0.1:11434/v1"
    let services = TranslateServiceStore(services: [.zhipu, deepseek, ollama, .builtin(.deepl)])
    // 片段、收藏（一条在收藏夹里、一张图片不进文件）、生词本
    let clipboard = try ClipboardStore(
      db: Database(path: ":memory:"),
      images: ImageStore(
        directory: FileManager.default.temporaryDirectory.appending(path: UUID().uuidString)))
    clipboard.saveSnippet("此致\n{date}")
    var link = ClipItem(kind: .text)
    link.text = "https://developer.apple.com/documentation"
    link.favorite = true
    clipboard.record(link)
    clipboard.assign([link.id], to: try #require(clipboard.createGroup(named: "工作")).id)
    var picture = ClipItem(kind: .image)
    picture.image = .init(width: 4, height: 4, byteCount: 16, sha256: "snapshot-transfer")
    picture.ocrText = ""
    picture.favorite = true
    clipboard.record(picture)
    let history = try HistoryStore(db: Database(path: ":memory:"))
    for (word, meaning) in [("serendipity", "意外发现美好事物的运气"), ("ephemeral", "短暂的")] {
      history.setFavorite(source: word, target: .zhHans, result: meaning, service: "智谱", true)
    }
    // 便签：两条没删的（一条归档了）、一条在「最近删除」里（不进文件）
    let notes = try NoteStore(db: Database(path: ":memory:"))
    notes.create(body: "买菜\n☐ 牛奶")
    notes.setArchived(true, of: notes.create(body: "去年的总结").id)
    notes.delete(notes.create(body: "删掉的").id)
    let transfer = SettingsTransfer(
      services: services, clipboard: clipboard, history: history, notes: { notes })
    let moment = Date(timeIntervalSince1970: 1_760_000_000)
    var archive = SettingsArchive.capture(
      from: prefs, domainName: suite, services: services.services, clips: clipboard.items,
      groups: clipboard.groups, words: history.search("", favoritesOnly: true, limit: 0),
      notes: notes.exportable, version: "0.3.2", now: moment)
    let secrets = ["zhipu.apiKey": "假的", "ai:1a2b3c4d.apiKey": "假的"]
    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      try snapshot(
        ExportSheet(archive: archive, secrets: secrets, island: nil, skippedImages: 1),
        size: NSSize(width: 460, height: 590), dark: dark,
        to: "\(out)/settings-transfer-export\(suffix).png")
      try snapshot(
        ExportSheet(
          archive: archive, secrets: secrets, island: nil, skippedImages: 1,
          includesSecrets: true),
        size: NSSize(width: 460, height: 690), dark: dark,
        to: "\(out)/settings-transfer-export-secrets\(suffix).png")
    }
    // 一条片段、收藏、生词、便签都没有：那三类不勾、停用
    try snapshot(
      ExportSheet(
        archive: .capture(
          from: prefs, domainName: suite, services: services.services, notes: [],
          version: "0.3.2", now: moment), secrets: [:], island: nil),
      size: NSSize(width: 460, height: 570), dark: false,
      to: "\(out)/settings-transfer-export-empty.png")
    // 便签这次运行里不可用：导出表单上那一行停用、说明原因；导入表单上说会跳过
    try snapshot(
      ExportSheet(
        archive: .capture(
          from: prefs, domainName: suite, services: services.services, clips: clipboard.items,
          groups: clipboard.groups, notes: nil, version: "0.3.2", now: moment),
        secrets: [:], island: nil),
      size: NSSize(width: 460, height: 570), dark: false,
      to: "\(out)/settings-transfer-export-no-notes.png")
    try snapshot(
      ImportSheet(
        archive: archive,
        transfer: SettingsTransfer(services: services, clipboard: clipboard, history: history),
        island: nil),
      size: NSSize(width: 460, height: 810), dark: false,
      to: "\(out)/settings-transfer-import-no-notes.png")
    try archive.seal(secrets, password: "只在截图自检里用")
    for dark in [false, true] {
      try snapshot(
        ImportSheet(archive: archive, transfer: transfer, island: nil),
        size: NSSize(width: 460, height: 810), dark: dark,
        to: "\(out)/settings-transfer-import\(dark ? "-dark" : "").png")
    }
    // 自己填的地址多于 8 个：放进定高的框里滚（不省略），其中一个长得离谱的主机名掐头留尾
    var many = SettingsArchive(version: "0.3.2", exportedAt: archive.exportedAt)
    many.translateServices = (0..<12).map { index in
      var service = TranslateService.newAI()
      service.name = "服务 \(index)"
      service.baseURL =
        index == 2
        ? "https://" + String(repeating: "very-long-subdomain.", count: 6) + "example.com/v1"
        : "https://api\(index).example.com/v1"
      return service
    }
    try snapshot(
      ImportSheet(archive: many, transfer: transfer, island: nil),
      size: NSSize(width: 460, height: 460), dark: false,
      to: "\(out)/settings-transfer-import-hosts.png")

    // 每天自动备份（2026-10-08）：通用页最后一组多出来的三行。临时目录里摆今天、昨天、三天前各一份和一份「导入前」
    let backups = FileManager.default.temporaryDirectory.appending(
      path: "kitty-snapshot-backups-\(UUID().uuidString)")
    let cloud = backups.appending(path: "Kitty 备份")
    try FileManager.default.createDirectory(at: cloud, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: backups) }
    archive.secrets = nil
    let payload = try archive.encoded()
    for days in [0, 1, 3] {
      try SettingsBackup.store(
        payload, kind: .daily, in: backups, creates: false,
        now: Date.now.addingTimeInterval(TimeInterval(-86_400 * days)))
    }
    try SettingsBackup.store(payload, kind: .beforeImport, in: backups, creates: false)
    var backedUp = transfer
    backedUp.backupFolder = backups
    let backupSuite = TestDefaults.name("kitty-snapshot")
    let backupPrefs = try #require(UserDefaults(suiteName: backupSuite))
    defer { TestDefaults.remove(backupSuite) }
    let section = { (dark: Bool, name: String) in
      try self.snapshot(
        Form { TransferSection(transfer: backedUp) }.formStyle(.grouped)
          .settingsDefaults(backupPrefs),
        size: NSSize(width: 640, height: 460), dark: dark,
        to: "\(out)/settings-transfer-\(name)\(dark ? "-dark" : "").png")
    }
    // 默认：开着、没另选文件夹
    for dark in [false, true] { try section(dark, "backup") }
    // 另选了文件夹：名字是选的时候存下的，说明里带这台电脑的编号
    backupPrefs.set(cloud.path, forKey: Prefs.settingsBackupFolder)
    backupPrefs.set("Kitty 备份", forKey: Prefs.settingsBackupFolderName)
    backupPrefs.set("3F9A", forKey: Prefs.settingsBackupID)
    for dark in [false, true] { try section(dark, "backup-folder") }
    // 两处橙字：本机那份有一类太多没带；另存的那份今天没存过去
    backupPrefs.set("片段与收藏太多，自动备份里没带，可以手动导出", forKey: Prefs.settingsBackupProblem)
    backupPrefs.set(
      SettingsBackup.describe(SettingsBackup.Failure.missingFolder),
      forKey: Prefs.settingsBackupFolderProblem)
    try section(false, "backup-problem")
    // 关着：已有的备份还能恢复，「另存一份到」不显示，橙字也不显示
    backupPrefs.set(false, forKey: Prefs.settingsBackupEnabled)
    try section(false, "backup-off")
    backupPrefs.removeObject(forKey: Prefs.settingsBackupEnabled)
    // 从备份恢复：同一张导入表单，页头和主按钮换说法，不提醒「信不信得过」
    let copy = try #require(SettingsBackup.list(in: backups).first { $0.kind == .daily })
    for dark in [false, true] {
      try snapshot(
        ImportSheet(
          archive: try SettingsArchive.read(contentsOf: copy.url), transfer: backedUp,
          island: nil, origin: SettingsBackup.source(of: copy)
        )
        .settingsDefaults(backupPrefs),
        size: NSSize(width: 460, height: 670), dark: dark,
        to: "\(out)/settings-transfer-restore\(dark ? "-dark" : "").png")
    }
  }

  /// 便签第 6 批的样例：各种 Markdown 的写法、和任务叠着的、不该变样的
  private static let markdownSample = """
    # 周会纪要
    ## 要点：**重点**和 `code`
    正文里有 **粗体**、*斜体*、~~删掉的~~、`行内代码` 和 ***又粗又斜***，snake_case_name 和 2 * 3 * 4 不变样。
    链接：[项目主页](https://example.com/kitty) 和 [本地文件](file:///tmp/a)，图片 ![图](a.png) 原样。
    > 引用的一段话，长一点看折行之后左边的竖线和缩进对不对，再长一点再长一点再长一点。
    > 第二行引用里的 *斜体*
    - 无序列表 **粗**
    - 第二项 `code`
    ☐ 任务里的 **粗体** 和 [链接](https://example.com)
    ☑ 做完的 **粗体**、`代码` 和 [链接](https://example.com)
    ### 三级标题
    #### 四级标题 Heading
    ##### 五级标题
    普通的一行收尾，\\*转义的星号\\* 照常显示。
    """

  /// 第 8 批之后的一轮：块格式和合并成一段的颜色（截图 notes-markdown-merged*）
  private static let mergedFormatSample = """
    # 一级标题
    ## 二级标题
    ### 三级标题
    > 引用的一段，**粗体** 和 *斜体* 留着。
    - 无序列表 **粗**
    1. 有序列表这一轮没有样式
    正文里颜色合成一段：[12312323123]{red}，后面是普通字。
    ```swift
    let merged = true
    ```
    收尾一行。
    """

  /// 手测反馈第 4 批的样例：行距三档、代码块（标题、正文折行、任务、列表、引用、代码块混排）
  private static let spacingSample = """
    # 周会纪要
    上周的事情都做完了，这周把发布前的检查过一遍。这一段长一点，折一行看看折行之后的行距舒不舒服，看着累不累。
    ## 待办
    ☐ 周报 **周五前**交
    ☑ 订会议室
    - 列表项一
    - 列表项二 `code`
    > 引用的一段话：先把现有的行为用测试钉住，再一小步一小步地挪。
    > 第二行引用
    ### 代码
    ```swift
    let total = items.reduce(0) { $0 + $1.price }
    print("**不是粗体**", total)  // ☐ 不是任务
    ```
    收尾的一行，[链接](https://example.com) 照常。
    """

  /// 每种纸色各看一眼的短样例（光标在第一行：露出来的标记有多淡；引用里带一段代码：它用墨色；最后一个代码块：块的底、
  /// 带语言名的围栏行在每种纸上读不读得出）
  private static let markdownPaperSample = """
    ## 标题 **粗** *斜*
    正文 **粗体** *斜体* ~~删除~~ `code` [链接](https://a.b)
    > 引用的话 `code`
    - 列表项
    ☑ 做完的 **粗**
    ☐ 没做完的 `code`
    ```swift
    let total = price * 3
    ```
    """

  /// 把图里的正文框摆成「拿着焦点、窗口是 key、选区在 selection」的样子：选区碰到的行露出 Markdown 的标记。
  /// 屏外的窗口不真的当 key：直接告诉编辑器（NoteTextView.keyChanged）
  /// 列表视图的全部便签窗口（便签墙是默认的；这几张图是拿来和列表视图的图对的）
  private static func listModel(_ store: NoteStore) -> NotesWindowModel {
    let model = NotesWindowModel(store: store)
    model.layout = .list
    return model
  }

  private static func reveal(_ selection: NSRange) -> (NSView) -> Void {
    { root in
      guard let editor = NotesWindow.editor(in: root) else { return }
      editor.window?.makeFirstResponder(editor)
      editor.keyChanged(true)
      editor.setSelectedRange(selection)
    }
  }

  /// prepare：布局完、出图前对窗口内容做点手脚（比如 emphasizeTableRows）
  /// 启动台（第八族，2026-10-18，SPEC §10.5）：第一页、第二页、搜索中、文件夹打开、抖动模式（带 ✕）、拖动中、
  /// 设置页；浅色 / 深色各一份，图以 launchpad- 开头，出到 TEST_RUNNER_KITTY_SNAPSHOT_DIR。
  /// 用本机真实的 App 目录（图标是真的），只把其中一个摆成「App Store 装的」好让抖动模式出 ✕。
  @Test(.enabled(if: directory != nil)) func launchpad() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    let real = LaunchpadCatalog.load()
    guard real.count >= 10 else { return }
    let apps = real.prefix(14).enumerated().map { index, app in
      LaunchpadProjectApp(
        id: app.id, ref: app.ref, item: app.item, url: app.url, isSystem: app.isSystem,
        inUtilities: app.inUtilities, isAppStore: index == 2, category: app.category)
    }
    let folder = LaunchpadFolder(
      name: "工具", pages: [[apps[3].ref, apps[4].ref, apps[5].ref]])
    var tiles = apps.prefix(3).map { LaunchpadTile.app($0.ref) }
    tiles.append(.folder(folder))
    tiles += apps.dropFirst(6).map { LaunchpadTile.app($0.ref) }
    // 一页 9 个（好让第二页真的有东西：真机上默认一页 35 个）
    let layout = LaunchpadLayout(pages: LaunchpadLayout.paginate(tiles, capacity: 9))
    let size = NSSize(width: 1280, height: 800)
    // 背景用本机主屏现在的壁纸（只读文件，同 LaunchpadWallpaper；拿不到就是没壁纸的那种样子）
    let wallpaper = NSScreen.main
      .flatMap { NSWorkspace.shared.desktopImageURL(for: $0) }
      .flatMap { LaunchpadWallpaper.load(url: $0, maxPixel: 1280) }
      .flatMap { LaunchpadWallpaper.render(source: $0, width: 640, height: 400) }
    func board() -> LaunchpadModel {
      let model = LaunchpadModel(
        layout: layout, catalog: Array(apps), icons: LaunchpadIcons(), columns: 7, rows: 5,
        screenSize: size, dragTiming: .immediate)
      model.wallpaper = wallpaper
      return model
    }
    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      try snapshot(
        LaunchpadView(model: board()), size: size, dark: dark,
        to: "\(out)/launchpad-page1\(suffix).png")
      let second = board()
      second.go(to: 1)
      try snapshot(
        LaunchpadView(model: second), size: size, dark: dark,
        to: "\(out)/launchpad-page2\(suffix).png")
      let search = board()
      search.query = apps[0].name
      try snapshot(
        LaunchpadView(model: search), size: size, dark: dark,
        to: "\(out)/launchpad-search\(suffix).png")
      // 点过搜索框、还没打字：放大镜 + 「搜索」挪到左边（插入点屏外画不出来），「搜索」两个字要和上一张打的字对齐
      let engaged = board()
      engaged.searchClicked()
      try snapshot(
        LaunchpadView(model: engaged), size: size, dark: dark,
        to: "\(out)/launchpad-search-engaged\(suffix).png")
      let open = board()
      open.openFolder(folder.id)
      try snapshot(
        LaunchpadView(model: open), size: size, dark: dark,
        to: "\(out)/launchpad-folder\(suffix).png")
      let jiggle = board()
      jiggle.enterJiggle()
      try snapshot(
        LaunchpadView(model: jiggle), size: size, dark: dark,
        to: "\(out)/launchpad-jiggle\(suffix).png")
      // 顶上一排常用的（issue #44）：网格往下让一排；搜着时那一排淡掉、地方留着
      let frequent = board()
      frequent.frequent = [apps[8].ref, apps[1].ref, apps[9].ref, apps[5].ref, apps[0].ref]
      try snapshot(
        LaunchpadView(model: frequent), size: size, dark: dark,
        to: "\(out)/launchpad-frequent\(suffix).png")
      if !dark {
        frequent.query = apps[0].name
        try snapshot(
          LaunchpadView(model: frequent), size: size, dark: dark,
          to: "\(out)/launchpad-frequent-search.png")
      }
      if !dark {
        // 留空位（issue #76）：第一排拿走一个放到第三排最右边，再一个放到第二排中间；原来的地方空着，别的不动
        let gaps = board()
        gaps.keepsGaps = true
        gaps.commit(
          layout.putting(tiles[1].id, toPage: 0, slot: 20, capacity: 35)
            .putting(tiles[4].id, toPage: 0, slot: 10, capacity: 35))
        try snapshot(
          LaunchpadView(model: gaps), size: size, dark: dark, to: "\(out)/launchpad-gaps.png")
      }
      let drag = board()
      drag.beginDrag(
        tile: .app(apps[1].ref), appID: apps[1].ref.id, folder: nil,
        at: CGPoint(x: 300, y: 400))
      drag.updateDrag(location: CGPoint(x: 520, y: 430), pageWidth: size.width)
      try snapshot(
        LaunchpadView(model: drag), size: size, dark: dark,
        to: "\(out)/launchpad-drag\(suffix).png")
    }
    // 停在另一个图标中心够久：目标后面长出合成底板，拿着的那份放大、不抖（2026-10-18 交互对齐）
    let combine = board()
    combine.gridFrames[0] = CGRect(
      x: 0, y: combine.metrics.gridTop, width: size.width, height: combine.metrics.gridHeight)
    let target = try #require(combine.cellCenter(page: 0, index: 0))
    let source = try #require(combine.cellCenter(page: 0, index: 1))
    combine.beginDrag(
      tile: .app(apps[1].ref), appID: apps[1].ref.id, folder: nil, at: source, origin: source)
    combine.updateDrag(location: CGPoint(x: target.x + 6, y: target.y + 4), pageWidth: size.width)
    combine.armCombineForTesting()
    try snapshot(
      LaunchpadView(model: combine), size: size, dark: true,
      to: "\(out)/launchpad-combine-dark.png")
    // 拿不到壁纸（视频 / 航拍壁纸）：退回系统毛玻璃
    let plain = board()
    plain.wallpaper = nil
    try snapshot(
      LaunchpadView(model: plain), size: size, dark: true,
      to: "\(out)/launchpad-nowallpaper-dark.png")
    // 满页：7 × 5 全部放满，看第 3–5 行和底下的页点（F30）
    if real.count >= 35 {
      let fullApps = real.prefix(35).map {
        LaunchpadProjectApp(
          id: $0.id, ref: $0.ref, item: $0.item, url: $0.url, isSystem: $0.isSystem,
          inUtilities: $0.inUtilities, isAppStore: false, category: $0.category)
      }
      let fullLayout = LaunchpadLayout(
        pages: LaunchpadLayout.paginate(fullApps.map { .app($0.ref) }, capacity: 35))
      let fullModel = LaunchpadModel(
        layout: fullLayout, catalog: fullApps, icons: LaunchpadIcons(), columns: 7, rows: 5,
        screenSize: size)
      fullModel.wallpaper = wallpaper
      try snapshot(
        LaunchpadView(model: fullModel), size: size, dark: false,
        to: "\(out)/launchpad-full.png")
    }
    // 跨页拖动：源在第 1 页，翻到第 2 页，让位空位画在第 2 页的落点（F18）
    let across = board()
    across.go(to: 1)
    across.beginDrag(
      tile: .app(apps[0].ref), appID: apps[0].ref.id, folder: nil,
      at: CGPoint(x: 200, y: 300))
    across.updateDrag(location: CGPoint(x: 700, y: 500), pageWidth: size.width)
    try snapshot(
      LaunchpadView(model: across), size: size, dark: true,
      to: "\(out)/launchpad-page2-gap-dark.png")
    // 文件夹按新的 7 × 5 一页画，内容只有两行时面板收短（F10 / F34）
    let many = LaunchpadFolder(
      name: "更多工具", pages: [Array(apps.prefix(10).map(\.ref))])
    let manyLayout = LaunchpadLayout(pages: [[.folder(many)]])
    let manyModel = LaunchpadModel(
      layout: manyLayout, catalog: Array(apps), icons: LaunchpadIcons(), columns: 7, rows: 5,
      screenSize: size)
    manyModel.wallpaper = wallpaper
    manyModel.openFolder(many.id)
    try snapshot(
      LaunchpadView(model: manyModel), size: size, dark: true,
      to: "\(out)/launchpad-folder-wide-dark.png")
    let navigation = SettingsNavigation(defaults: nil)
    navigation.page = .launchpad
    try snapshot(
      SettingsRoot(navigation: navigation) { page in
        // 第一组「快捷键」的录制框（产品体检 A4）：键读的是宿主的设置（启动台没有默认键，多半是空的）
        page == .launchpad
          ? AnyView(LaunchpadTab().environment(HotKeyCenter())) : AnyView(EmptyView())
      } onboarding: {
        AnyView(EmptyView())
      },
      size: NSSize(width: 780, height: 1260), dark: false, to: "\(out)/launchpad-settings.png")
    let name = TestDefaults.name("kitty-snapshot-launchpad-hidden")
    let prefs = try #require(UserDefaults(suiteName: name))
    defer { TestDefaults.remove(name) }
    prefs.set([apps[1].id, apps[4].id].joined(separator: "\n"), forKey: Prefs.launchpadHiddenApps)
    for dark in [false, true] {
      try snapshot(
        NavigationStack { LaunchpadHiddenPage(apps: Array(apps)) }.settingsDefaults(prefs),
        size: NSSize(width: 590, height: 720), dark: dark,
        to: "\(out)/launchpad-hidden\(dark ? "-dark" : "").png")
    }
  }

  /// 功能开关（Shell/Feature.swift，2026-10-21）：设置 › 通用最上面的「功能」一组（全开、关了剪贴板和翻译；浅 / 深），
  /// 关着的剪贴板页（页头右边的总开关关着，下面变灰，保留天数、清空那几项不灰）、关着的启动台页。十几秒，图以 features- 开头。
  /// 开关读的是临时偏好域（defaultAppStorage），不写用户的偏好
  @Test(.enabled(if: directory != nil)) func features() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    let name = TestDefaults.name("kitty-snapshot-features")
    let prefs = try #require(UserDefaults(suiteName: name))
    defer { TestDefaults.remove(name) }
    let images = FileManager.default.temporaryDirectory.appending(path: name)
    defer { try? FileManager.default.removeItem(at: images) }
    let store = try ClipboardStore(
      db: Database(path: ":memory:"), images: ImageStore(directory: images))
    let navigation = SettingsNavigation(defaults: nil)  // 换页不写用户的偏好
    func root() -> some View {
      SettingsRoot(navigation: navigation) { page in
        switch page {
        case .clipboard: AnyView(ClipboardTab(store: store).settingsDefaults(prefs))
        case .island: AnyView(IslandTab().settingsDefaults(prefs))
        case .launchpad: AnyView(LaunchpadTab().settingsDefaults(prefs))
        default: AnyView(GeneralTab().settingsDefaults(prefs))
        }
      } onboarding: {
        AnyView(EmptyView())
      }
    }
    navigation.page = .general
    for dark in [false, true] {
      try snapshot(
        root(), size: NSSize(width: 780, height: 760), dark: dark,
        to: "\(out)/features-general\(dark ? "-dark" : "").png")
    }
    prefs.set(false, forKey: Feature.clipboard.prefsKey)
    prefs.set(false, forKey: Feature.translate.prefsKey)
    prefs.set(false, forKey: Feature.launchpad.prefsKey)
    try snapshot(
      root(), size: NSSize(width: 780, height: 760), dark: false,
      to: "\(out)/features-general-off.png")
    navigation.page = .clipboard
    for dark in [false, true] {
      try snapshot(
        root(), size: NSSize(width: 780, height: 1100), dark: dark,
        to: "\(out)/features-clipboard-off\(dark ? "-dark" : "").png")
    }
    navigation.page = .launchpad
    try snapshot(
      root(), size: NSSize(width: 780, height: 1260), dark: false,
      to: "\(out)/features-launchpad-off.png")
  }

  /// 插件（2026-11-12；2026-11-17 插件页改版）：设置 › 全部插件（四组；添加了、没添加、要授权、新；浅 / 深；侧栏搜索、
  /// 启动器带过来时描着强调色那一圈）、没添加的插件的介绍页（睡眠关蓝牙：缺授权；保持唤醒：带快捷键；刘海岛：几项授权
  /// 各一种状态）、设置 › 保持唤醒（定时开着，浅 / 深）。几秒，图以 plugins- 开头：
  /// -only-testing:'KittyToolsTests/SnapshotProbeTests/plugins()'。添加着、缺授权是摆好的，开关和定时读临时偏好域
  @Test(.enabled(if: directory != nil)) func plugins() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    let name = TestDefaults.name("kitty-snapshot-plugins")
    let prefs = try #require(UserDefaults(suiteName: name))
    defer { TestDefaults.remove(name) }
    let navigation = SettingsNavigation(defaults: nil)
    navigation.fresh = [
      "plugin-keep-awake", "plugin-bluetooth-snooze", "plugin-smooth-scroll",
      "plugin-app-shortcuts",
    ]
    let fixed = PluginsPage.Fixed(
      added: [.notes, .reminders, .dockPreview, .island], lacking: [.dockPreview])
    func list() -> some View {
      PluginsPage(fixed: fixed).environment(navigation).settingsDefaults(prefs)
    }
    for dark in [false, true] {
      try snapshot(
        list(), size: NSSize(width: 600, height: 1000), dark: dark,
        to: "\(out)/plugins-list\(dark ? "-dark" : "").png")
    }
    navigation.focusedPlugin = .statusScreen
    try snapshot(
      list(), size: NSSize(width: 600, height: 1000), dark: false,
      to: "\(out)/plugins-list-focused.png")
    navigation.focusedPlugin = nil
    func intro(_ plugin: Feature, _ granted: @escaping (Permissions.Kind) -> Bool?) -> some View {
      NavigationStack { PluginIntroPage(plugin: plugin, granted: granted) }
        .environment(navigation).settingsDefaults(prefs)
    }
    for dark in [false, true] {
      try snapshot(
        intro(.bluetoothSnooze) { _ in false }, size: NSSize(width: 600, height: 760), dark: dark,
        to: "\(out)/plugins-intro-bt\(dark ? "-dark" : "").png")
    }
    try snapshot(
      intro(.keepAwake) { _ in true }, size: NSSize(width: 600, height: 760), dark: false,
      to: "\(out)/plugins-intro-awake.png")
    prefs.set(false, forKey: Feature.island.prefsKey)
    try snapshot(
      intro(.island) { $0 == .automation ? nil : $0 == .calendar },
      size: NSSize(width: 600, height: 900), dark: false,
      to: "\(out)/plugins-intro-island.png")
    // 状态屏的介绍页（它用起来的样子 2026-12-18 起画在右边的演示窗格里，这里只看表单）
    for dark in [false, true] {
      try snapshot(
        intro(.statusScreen) { _ in false }, size: NSSize(width: 600, height: 900), dark: dark,
        to: "\(out)/plugins-intro-status\(dark ? "-dark" : "").png")
    }
    // 没有刘海屏的 Mac 上换一套说法，不说「点刘海」（产品体检 A4）
    try snapshot(
      NavigationStack {
        PluginIntroPage(
          plugin: .island, granted: { $0 == .automation ? nil : $0 == .calendar }, notch: false)
      }
      .environment(navigation).settingsDefaults(prefs),
      size: NSSize(width: 600, height: 900), dark: false,
      to: "\(out)/plugins-intro-island-nonotch.png")
    prefs.set(true, forKey: Feature.keepAwake.prefsKey)
    try snapshot(
      intro(.keepAwake) { _ in true }, size: NSSize(width: 600, height: 760), dark: false,
      to: "\(out)/plugins-intro-awake-added.png")
    prefs.set(KeepAwakePlan.Schedule(isOn: true).encoded, forKey: Prefs.keepAwakeSchedule)
    for dark in [false, true] {
      try snapshot(
        KeepAwakeTab(keepAwake: KeepAwake(defaults: prefs)).settingsDefaults(prefs),
        size: NSSize(width: 600, height: 760), dark: dark,
        to: "\(out)/plugins-keep-awake\(dark ? "-dark" : "").png")
    }
  }

  /// 设置 › 睡眠关蓝牙整页：没授权、默认两个开关（还没关过），已授权、每次睡眠都关（上次关、开过），浅 / 深。几秒，图以 bt- 开头：
  /// -only-testing:'KittyToolsTests/SnapshotProbeTests/bluetoothSnoozeSettings()'。偏好读临时偏好域
  @Test(.enabled(if: directory != nil)) func bluetoothSnoozeSettings() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    let name = TestDefaults.name("kitty-snapshot-bt")
    let prefs = try #require(UserDefaults(suiteName: name))
    defer { TestDefaults.remove(name) }
    prefs.set(true, forKey: Feature.bluetoothSnooze.prefsKey)
    for dark in [false, true] {
      try snapshot(
        BluetoothSnoozeTab(requestAccess: {}, authorized: false).settingsDefaults(prefs),
        size: NSSize(width: 640, height: 640), dark: dark,
        to: "\(out)/bt-settings\(dark ? "-dark" : "").png")
    }
    prefs.set(false, forKey: Prefs.bluetoothSnoozeLidOnly)
    let off = Date.now.addingTimeInterval(-3600).timeIntervalSince1970
    prefs.set(off, forKey: Prefs.bluetoothSnoozeOffAt)
    prefs.set(off + 1500, forKey: Prefs.bluetoothSnoozeOnAt)
    try snapshot(
      BluetoothSnoozeTab(requestAccess: {}, authorized: true).settingsDefaults(prefs),
      size: NSSize(width: 640, height: 640), dark: false, to: "\(out)/bt-settings-any.png")
  }

  /// 设置 › 菜单栏收纳（插件，2026-12-09）：摆好的几个 App（一个有三个图标、一个装在「应用程序」外面、输入法）、一个没在运行的
  /// （日历），名单里还有两个没装的（example.…，不该画出来），
  /// 浅 / 深；收不起来时页顶的橙字（不在「应用程序」里、另一个收纳工具在跑）。几秒，图以 menubar-tidy- 开头：
  /// -only-testing:'KittyToolsTests/SnapshotProbeTests/menuBarTidySettings()'。偏好读临时偏好域，名单和读到的 App 直接摆（不 start：
  /// 不放小箭头、不开白名单、不读菜单栏），授权按固定的「给了」画
  /// 设置页截图里系统菜单栏进程名下的几格（从左到右）。声音、电池画这台机器此刻的样子（MenuBarLiveIcons）
  static let systemSample = ["sound", "wifi", "battery", "now-playing", "controlcenter", "clock"]

  @Test(.enabled(if: directory != nil)) func menuBarTidySettings() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    let name = TestDefaults.name("kitty-snapshot-menubar")
    let prefs = try #require(UserDefaults(suiteName: name))
    defer { TestDefaults.remove(name) }
    prefs.set(true, forKey: Feature.menuBarTidy.prefsKey)
    prefs.set(MenuBarSections.NewApps.ask.rawValue, forKey: Prefs.menuBarTidyNewApps)
    let tidy = MenuBarTidy(defaults: prefs)
    // 第 5 批：Clash 在前台、断网时也露；微信演示时藏
    tidy.setCondition(.frontmost, on: true, for: "io.clash.verge")
    tidy.setCondition(.offline, on: true, for: "io.clash.verge")
    tidy.setSensitive(true, for: "com.tencent.xinWeChat")
    tidy.addProfile("外接屏")
    tidy.setTrigger(.externalDisplay, for: "外接屏")
    tidy.apps = [
      .init(
        bundleID: "io.clash.verge", name: "Clash Verge", pid: -1, count: 1,
        outsideApplications: false),
      .init(
        bundleID: "com.apple.TextInputMenuAgent", name: "TextInputMenuAgent", pid: -1, count: 1,
        outsideApplications: false),
      .init(
        bundleID: "dev.local.agent", name: "local-agent", pid: -1, count: 1,
        outsideApplications: true),
      .init(
        bundleID: "eu.exelban.Stats", name: "Stats", pid: -1, count: 3, outsideApplications: false),
      .init(
        bundleID: "com.netease.uuremote", name: "UU 远程", pid: -1, count: 1,
        outsideApplications: false),
      .init(
        bundleID: "com.tencent.xinWeChat", name: "微信", pid: -1, count: 1, outsideApplications: false
      ),
      // 装着的 App：布局里画得出真图标（上面几个是假的 bundle id，画占位符号）
      .init(
        bundleID: "com.apple.Safari", name: "Safari", pid: -1, count: 1, outsideApplications: false),
      // 27 上系统菜单栏进程托管的系统图标一个个列出来（2026-12-20）；Wi‑Fi、电池这些能单独收（2026-12-21，电池放在收起），
      // 正在播放这类固定在「一直显示」
      .init(
        bundleID: "com.apple.MenuBarAgent", name: "MenuBarAgent", pid: -1,
        count: Self.systemSample.count,
        outsideApplications: false,
        extras: Dictionary(
          uniqueKeysWithValues: Self.systemSample.enumerated().compactMap { index, key in
            MenuBarItems.Extra.resolve(identifier: key, label: nil).map { (index, $0) }
          }),
        identifiers: Dictionary(
          uniqueKeysWithValues: Self.systemSample.enumerated().map {
            ($0, "com.apple.menuextra.\($1)")
          })),
    ]
    tidy.sections = [
      "com.apple.menuextra.battery": .hidden,
      "io.clash.verge": .hidden, "com.tencent.xinWeChat": .hidden, "com.apple.Safari": .hidden,
      "com.apple.iCal": .hidden,
      "com.netease.uuremote": .alwaysHidden,
      "eu.exelban.Stats": .shown, "com.apple.TextInputMenuAgent": .shown,
      "dev.local.agent": .hidden,
      "example.backup.helper": .alwaysHidden, "example.cloud.drive": .hidden,
    ]
    // 2026-12-17 A2 A4：页上是三排布局（名单里没在运行的半透明接在后面）+ 常用的几行，别的在「高级…」
    for dark in [false, true] {
      try snapshot(
        MenuBarTidyTab(tidy: tidy, trusted: true).settingsDefaults(prefs),
        size: NSSize(width: 640, height: 1100), dark: dark,
        to: "\(out)/menubar-tidy-settings\(dark ? "-dark" : "").png")
    }
    // 「始终隐藏」开着：三排；有一个放不下、被系统收进「«」
    prefs.set(true, forKey: Prefs.menuBarTidyAlwaysHidden)
    for dark in [false, true] {
      try snapshot(
        MenuBarTidyTab(tidy: tidy, trusted: true, overflowed: ["eu.exelban.Stats"])
          .settingsDefaults(prefs),
        size: NSSize(width: 640, height: 1100), dark: dark,
        to: "\(out)/menubar-tidy-settings-always\(dark ? "-dark" : "").png")
    }
    // 「高级…」表单：顶上、中间、底
    for (name, fraction) in [("top", 0.0), ("middle", 0.5), ("bottom", 1.0)] {
      for dark in [false, true] {
        try snapshot(
          MenuBarTidyTab(tidy: tidy, trusted: true, drawsAdvanced: true).settingsDefaults(prefs),
          size: NSSize(width: 480, height: 480), dark: dark,
          to: "\(out)/menubar-tidy-advanced-\(name)\(dark ? "-dark" : "").png"
        ) { Self.scroll($0, to: fraction) }
      }
    }
    prefs.removeObject(forKey: Prefs.menuBarTidyAlwaysHidden)
    // #101：旧版留下的开关记录只列出来供核对，不拨系统开关。
    if !MenuBarSystemSwitch.isAvailable, !MenuBarTidy.usesDividers {
      tidy.pendingSwitchReview = ["example.backup.helper", "example.cloud.drive"]
      for dark in [false, true] {
        try snapshot(
          MenuBarTidyTab(tidy: tidy, trusted: true).settingsDefaults(prefs),
          size: NSSize(width: 560, height: 1320), dark: dark,
          to: "\(out)/menubar-tidy-review\(dark ? "-dark" : "").png")
      }
      tidy.pendingSwitchReview = []
    }
    // 15–26（两条分隔线）：一个图标一格、按扫到的位置分排（Stats 三个图标分在两排）；微信、Clash 落在刘海后面（摆的刘海）
    tidy.apps[0].frames = [CGRect(x: 800, y: 7, width: 30, height: 24)]
    tidy.apps[5].frames = [CGRect(x: 840, y: 7, width: 24, height: 24)]
    tidy.tileSections = [
      "io.clash.verge#0": .shown, "com.apple.TextInputMenuAgent#0": .shown,
      "dev.local.agent#0": .hidden, "eu.exelban.Stats#0": .shown, "eu.exelban.Stats#1": .hidden,
      "eu.exelban.Stats#2": .hidden, "com.netease.uuremote#0": .hidden,
      "com.tencent.xinWeChat#0": .shown, "com.apple.Safari#0": .hidden,
      "com.apple.controlcenter#0": .hidden, "com.apple.controlcenter#1": .shown,
      "com.apple.controlcenter#2": .shown,
    ]
    // 26 上系统图标归控制中心：Wi‑Fi 能拖，控制中心、时钟系统定死（悬停出小锁）
    let system = ["wifi", "controlcenter", "clock"].enumerated()
    tidy.apps.append(
      .init(
        bundleID: "com.apple.controlcenter", name: "控制中心", pid: -1, count: 3,
        outsideApplications: false,
        extras: Dictionary(
          uniqueKeysWithValues: system.compactMap { index, key in
            MenuBarItems.Extra.resolve(identifier: "com.apple.menuextra.\(key)", label: nil)
              .map { (index, $0) }
          }),
        identifiers: Dictionary(
          uniqueKeysWithValues: system.map { ($0, "com.apple.menuextra.\($1)") })))
    for dark in [false, true] {
      try snapshot(
        MenuBarTidyTab(
          tidy: tidy, trusted: true, legacy: true,
          notches: [CGRect(x: 756, y: 0, width: 200, height: 37)]
        )
        .settingsDefaults(prefs),
        size: NSSize(width: 640, height: 1000), dark: dark,
        to: "\(out)/menubar-tidy-legacy\(dark ? "-dark" : "").png")
    }
    // 15–26 的「高级…」：「新出现的图标」问我那格先收着
    for dark in [false, true] {
      try snapshot(
        MenuBarTidyTab(tidy: tidy, trusted: true, legacy: true, drawsAdvanced: true)
          .settingsDefaults(prefs),
        size: NSSize(width: 480, height: 480), dark: dark,
        to: "\(out)/menubar-tidy-legacy-advanced\(dark ? "-dark" : "").png")
    }
    // 15–26 没有辅助功能授权：读不到图标、拖不了，橙字说
    let apps = tidy.apps
    tidy.apps = []
    try snapshot(
      MenuBarTidyTab(tidy: tidy, trusted: false, legacy: true).settingsDefaults(prefs),
      size: NSSize(width: 640, height: 900), dark: false,
      to: "\(out)/menubar-tidy-legacy-access.png")
    tidy.apps = apps
    tidy.tileSections = [:]
    // 普通面板只列收起，始终隐藏另开一页。紧凑横条、滚动和网格。
    let model = MenuBarPanelModel()
    func item(_ bundle: String, _ name: String, _ hint: Character, index: Int = 0)
      -> MenuBarPanelModel.Item
    {
      .init(id: "\(bundle)#\(index)", bundleID: bundle, index: index, name: name, hint: hint)
    }
    // 同一个控制中心进程的四格，紧凑横条也要能分清。
    let extras = ["battery", "wifi", "bluetooth", "airdrop"].enumerated().compactMap {
      index, key -> MenuBarPanelModel.Item? in
      guard
        let extra = MenuBarItems.Extra.resolve(identifier: "com.apple.menuextra." + key, label: nil)
      else { return nil }
      var tile = item(
        "com.apple.controlcenter", extra.name, ["D", "I", "Y", "E"][index], index: index)
      tile.extra = extra
      return tile
    }
    model.groups = [
      .init(
        id: "dev", title: "开发",
        items: [item("com.apple.finder", "Finder", "F"), item("com.apple.MobileSMS", "信息", "X")]),
      .init(
        id: "hidden", title: String(localized: MenuBarTidyTab.hiddenTitle),
        items: [
          item("com.apple.iCal", "日历", "R"), item("com.tencent.xinWeChat", "微信", "W"),
          // 一个 App 几个图标：格子上都是它的 App 图标，名字带序号（MenuBarTidy.fillPanel）
          item("com.apple.Safari", "Safari 1", "S"),
          item("com.apple.Safari", "Safari 2", "T", index: 1),
          item("com.apple.Safari", "Safari 3", "A", index: 2),
          item("com.apple.AppStore", "App Store", "P"),
        ] + extras),
    ]
    model.canSwitch = true
    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      model.compact = true
      model.availableWidth = 640
      model.selection = nil
      try snapshot(
        MenuBarPanelView(model: model), size: model.size,
        dark: dark, to: "\(out)/menubar-tidy-strip\(suffix).png")
      model.selection = "com.tencent.xinWeChat#0"
      model.availableWidth = 168
      try snapshot(
        MenuBarPanelView(model: model), size: model.size,
        dark: dark, to: "\(out)/menubar-tidy-strip-wrap\(suffix).png")
      model.compact = false
      try snapshot(
        MenuBarPanelView(model: model), size: model.size,
        dark: dark, to: "\(out)/menubar-tidy-panel\(suffix).png")
    }
    model.compact = true
    model.selection = nil
    model.scope = .alwaysHidden
    model.groups = [
      .init(
        id: "always", title: String(localized: "始终隐藏"),
        items: [item("com.apple.Safari", "Safari", "S")])
    ]
    try snapshot(
      MenuBarPanelView(model: model), size: model.size, dark: false,
      to: "\(out)/menubar-tidy-strip-always.png")
    // 没有收起的图标：横条模式下也是一行（2026-12-21）；网格模式还是一块
    let nothing = MenuBarPanelModel()
    nothing.canSwitch = true
    for dark in [false, true] {
      try snapshot(
        MenuBarPanelView(model: nothing), size: nothing.size, dark: dark,
        to: "\(out)/menubar-tidy-panel-empty\(dark ? "-dark" : "").png")
    }
    nothing.compact = false
    try snapshot(
      MenuBarPanelView(model: nothing), size: nothing.size, dark: false,
      to: "\(out)/menubar-tidy-panel-empty-grid.png")
    let empty = MenuBarPanelModel()
    empty.emptyState = .needsAccess
    try snapshot(
      MenuBarPanelView(model: empty), size: empty.size, dark: false,
      to: "\(out)/menubar-tidy-panel-access.png")
    empty.emptyState = .loading
    try snapshot(
      MenuBarPanelView(model: empty), size: empty.size, dark: true,
      to: "\(out)/menubar-tidy-panel-loading.png")
    // 面板里的搜索（第 4 批）：一个图标、两项记下来的菜单项，选中第一行
    let searching = MenuBarPanelModel()
    searching.query = "qj"
    searching.results = [
      LauncherItem(
        kind: .menuBarItem, target: "io.clash.verge#0\n代理模式\u{1F}全局", title: "全局",
        subtitle: "Clash Verge › 代理模式"),
      LauncherItem(
        kind: .menuBarItem, target: "io.clash.verge#0\n切换到全局", title: "切换到全局",
        subtitle: "Clash Verge"),
      LauncherItem(
        kind: .menuBarItem, target: "x.qj#0", title: "QJ Tools",
        subtitle: String(localized: "菜单栏图标")),
    ]
    searching.resultSelection = searching.results[0].id
    for dark in [false, true] {
      try snapshot(
        MenuBarPanelView(model: searching),
        size: NSSize(
          width: MenuBarPanelLayout.width, height: MenuBarPanelLayout.searchHeight(rows: 3)),
        dark: dark, to: "\(out)/menubar-tidy-search\(dark ? "-dark" : "").png")
    }
    let blank = MenuBarPanelModel()
    blank.query = ""
    try snapshot(
      MenuBarPanelView(model: blank),
      size: NSSize(
        width: MenuBarPanelLayout.width, height: MenuBarPanelLayout.searchHeight(rows: 0)),
      dark: false, to: "\(out)/menubar-tidy-search-empty.png")
    blank.remembersMenus = false
    try snapshot(
      MenuBarPanelView(model: blank), size: blank.size, dark: true,
      to: "\(out)/menubar-tidy-search-icons.png")
    blank.query = "wifi"
    blank.groups = [.init(id: "hidden", title: "", items: extras)]
    blank.results = extras.filter { $0.extra?.symbol == "wifi" }.map {
      LauncherItem(
        kind: .menuBarItem, target: $0.id, title: $0.name, subtitle: String(localized: "菜单栏图标"))
    }
    try snapshot(
      MenuBarPanelView(model: blank), size: blank.size, dark: false,
      to: "\(out)/menubar-tidy-search-wifi.png")
    for block in [
      MenuBarTidy.Block.outsideApplications, .rival, .refused, .unanswered, .switchFailed, .ignored,
    ] {
      tidy.block = block
      try snapshot(
        MenuBarTidyTab(tidy: tidy, trusted: false).settingsDefaults(prefs),
        size: NSSize(width: 640, height: 560), dark: false,
        to: "\(out)/menubar-tidy-blocked-\(block).png")
    }
  }

  /// 设置 › 平滑滚动整页：没授权、默认值（浅 / 深），授权了、调过两条滑块、关了加速和左右平滑、⌥ 滚快 / ⌃ 滚慢（2026-12-21）、
  /// 上下反向、屏幕边上的滚轮左边亮度 / 右边音量（issue #71）、
  /// 停用了两个 App、系统关着「自然滚动」、有别的改滚轮的工具开着（橙字）。几秒，图以 smooth- 开头：-only-testing:'KittyToolsTests/SnapshotProbeTests/smoothScrollSettings()'。
  /// 偏好读临时偏好域；授权、别的工具、系统方向、停用名单都传固定的
  @Test(.enabled(if: directory != nil)) func smoothScrollSettings() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    let name = TestDefaults.name("kitty-snapshot-smooth")
    let prefs = try #require(UserDefaults(suiteName: name))
    defer { TestDefaults.remove(name) }
    prefs.set(true, forKey: Feature.smoothScroll.prefsKey)
    let scroll = SmoothScroll(defaults: prefs, observes: false)
    for dark in [false, true] {
      try snapshot(
        SmoothScrollTab(
          smoothScroll: scroll, authorized: false, others: [], natural: true, excluded: []
        ).settingsDefaults(prefs),
        size: NSSize(width: 640, height: 1640), dark: dark,
        to: "\(out)/smooth-settings\(dark ? "-dark" : "").png")
    }
    prefs.set(80, forKey: Prefs.smoothScrollStrength)
    prefs.set(150, forKey: Prefs.smoothScrollSpeed)
    prefs.set(true, forKey: Prefs.smoothScrollReverseVertical)
    prefs.set(false, forKey: Prefs.smoothScrollAccelerates)
    prefs.set(false, forKey: Prefs.smoothScrollHorizontal)
    prefs.set(ScrollSmoothing.ModifierAction.fast.rawValue, forKey: Prefs.smoothScrollOptionAction)
    prefs.set(ScrollSmoothing.ModifierAction.slow.rawValue, forKey: Prefs.smoothScrollControlAction)
    prefs.set(true, forKey: Prefs.smoothScrollCommandZooms)
    prefs.set(EdgeEffect.brightness.rawValue, forKey: FingerGesture.Edge.left.wheelEffectKey)
    prefs.set(EdgeEffect.volume.rawValue, forKey: FingerGesture.Edge.right.wheelEffectKey)
    for dark in [false, true] {
      try snapshot(
        SmoothScrollTab(
          smoothScroll: scroll, authorized: true, others: ["另一个滚轮工具"], natural: false,
          excluded: ["com.apple.TextEdit", "com.apple.Preview"]
        ).settingsDefaults(prefs),
        size: NSSize(width: 640, height: 1740), dark: dark,
        to: "\(out)/smooth-settings-any\(dark ? "-dark" : "").png")
    }
  }

  /// 设置 › 触控板手势整页（插件，issue #59）：默认（四指轻点 = 剪贴板历史），系统的三指轻点查询、三指拖移都开着（橙字），浅 / 深；
  /// 另绑了三指双击、左下角双击、一条已经没有了的脚本（菜单里写「现在用不了」），找不到触控板（最上面一行）；三指轻点发 ⌘W 只在
  /// Safari 里、三指双击「发送快捷键」还没录、四指轻点调度中心、四指长按只在访达里（E3，trackpad-gestures-keys）；边缘滑动左边亮度、
  /// 右边音量、上边切换 App、下边快进快退（E2），没有辅助功能授权（橙字 + 去授权）、授权有却钉不住指针（橙字），和「高级…」表单
  /// （每步距离、触感、细调；上边、下边没有细调档变灰）。
  /// 几秒，图以 trackpad-gestures- 开头：
  /// -only-testing:'KittyToolsTests/SnapshotProbeTests/trackpadGestures()'。偏好读临时偏好域；系统设置、触控板在不在、授权传固定的
  @Test(.enabled(if: directory != nil)) func trackpadGestures() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    let name = TestDefaults.name("kitty-snapshot-trackpad")
    let prefs = try #require(UserDefaults(suiteName: name))
    defer { TestDefaults.remove(name) }
    prefs.set(true, forKey: Feature.trackpadGestures.prefsKey)
    let conflicts = TrackpadGesturesTab.Fixed(
      conflicts: .init(lookUp: true, drag: true, tapToClick: true))
    for dark in [false, true] {
      try snapshot(
        TrackpadGesturesTab(fixed: conflicts).settingsDefaults(prefs),
        size: NSSize(width: 640, height: 1480), dark: dark,
        to: "\(out)/trackpad-gestures\(dark ? "-dark" : "").png")
    }
    prefs.set(
      "3.doubleTap=action:screenshot\n4.tap=action:clipboard\n5.hold=command:script:~/脚本/备份.sh\n"
        + "bottomLeft.doubleTap=action:screenshot",
      forKey: Prefs.trackpadGestureBindings)
    for dark in [false, true] {
      try snapshot(
        TrackpadGesturesTab(fixed: .init(status: .noTrackpad)).settingsDefaults(prefs),
        size: NSSize(width: 640, height: 1480), dark: dark,
        to: "\(out)/trackpad-gestures-any\(dark ? "-dark" : "").png")
    }
    // E3：发送快捷键（录好的、还没录的）、系统动作、只在某个 App 里（名字下面一行、右边换成那个 App 的图标）
    let any = prefs.string(forKey: Prefs.trackpadGestureBindings) ?? ""
    prefs.set(
      "3.tap=app:com.apple.Safari;keys:13.256\n3.doubleTap=keys:\n4.tap=system:missionControl\n"
        + "4.hold=app:com.apple.finder;action:clipboard", forKey: Prefs.trackpadGestureBindings)
    for dark in [false, true] {
      try snapshot(
        TrackpadGesturesTab(fixed: .init()).settingsDefaults(prefs),
        size: NSSize(width: 640, height: 760), dark: dark,
        to: "\(out)/trackpad-gestures-keys\(dark ? "-dark" : "").png")
    }
    prefs.set(any, forKey: Prefs.trackpadGestureBindings)
    prefs.set(EdgeEffect.brightness.rawValue, forKey: FingerGesture.Edge.left.effectKey)
    prefs.set(EdgeEffect.volume.rawValue, forKey: FingerGesture.Edge.right.effectKey)
    prefs.set(EdgeEffect.switchApps.rawValue, forKey: FingerGesture.Edge.top.effectKey)
    prefs.set(EdgeEffect.seek.rawValue, forKey: FingerGesture.Edge.bottom.effectKey)
    prefs.set(0.08, forKey: FingerGesture.Edge.left.stepKey)
    prefs.set(EdgeHaptics.strong.rawValue, forKey: FingerGesture.Edge.right.hapticsKey)
    prefs.set(true, forKey: FingerGesture.Edge.left.fineKey)
    for dark in [false, true] {
      try snapshot(
        TrackpadGesturesTab(fixed: .init(trusted: false)).settingsDefaults(prefs),
        size: NSSize(width: 640, height: 1800), dark: dark,
        to: "\(out)/trackpad-gestures-edges\(dark ? "-dark" : "").png")
      try snapshot(
        TrackpadGesturesTab(fixed: .init(), drawsAdvanced: true).settingsDefaults(prefs),
        size: NSSize(width: 480, height: 480), dark: dark,
        to: "\(out)/trackpad-gestures-advanced\(dark ? "-dark" : "").png")
      try snapshot(
        TrackpadGesturesTab(fixed: .init(), drawsAdvanced: true).settingsDefaults(prefs),
        size: NSSize(width: 480, height: 480), dark: dark,
        to: "\(out)/trackpad-gestures-advanced-end\(dark ? "-dark" : "").png"
      ) { Self.scrollToBottom($0) }
    }
    try snapshot(
      TrackpadGesturesTab(fixed: .init(edgesFailed: true)).settingsDefaults(prefs),
      size: NSSize(width: 640, height: 1800), dark: false,
      to: "\(out)/trackpad-gestures-edges-failed.png")
    // 设置 › 通用「触控板触感」关着：触感那一组变灰，下面写原因、带去总开关的按钮
    prefs.set(false, forKey: Prefs.haptics)
    try snapshot(
      TrackpadGesturesTab(fixed: .init(), drawsAdvanced: true).settingsDefaults(prefs)
        .environment(SettingsNavigation()),
      size: NSSize(width: 480, height: 900), dark: false,
      to: "\(out)/trackpad-gestures-advanced-haptics-off.png")
  }

  /// 边缘滑动「切换 App」的面板（触控板手势，issue #59 E2）：十二个 App 选中第七个（一排摆九个、选中的在中间）、
  /// 三个 App（最窄的面板、名字放得下），浅 / 深。图标借系统自带的几个 App 的（只读图标，不碰它们）。
  /// 几秒，图以 trackpad-switcher- 开头：-only-testing:'KittyToolsTests/SnapshotProbeTests/trackpadSwitcher()'
  @Test(.enabled(if: directory != nil)) func trackpadSwitcher() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    let names = [
      "Finder", "Safari", "Mail", "Notes", "Calendar", "Music", "Photos", "Preview", "TextEdit",
      "Terminal", "Maps", "Messages",
    ]
    let icons = names.map { name in
      let base = name == "Finder" ? "/System/Library/CoreServices" : "/System/Applications"
      let utility = ["Terminal"].contains(name) ? "/Utilities" : ""
      return NSWorkspace.shared.icon(forFile: "\(base)\(utility)/\(name).app")
    }
    func shot(_ name: String, count: Int, moves: Int) throws {
      let apps = names.prefix(count).enumerated().map {
        AppSwitch.App(
          pid: pid_t($0.offset + 1), name: $0.element == "Safari" ? "Safari 浏览器" : $0.element)
      }
      var state = try #require(AppSwitch(apps: Array(apps), front: 1, device: 1))
      state.move(moves)
      let model = AppSwitcherModel()
      model.show(state, slots: EdgeSlide.defaultSlots) { icons[Int($0) - 1] }
      for dark in [false, true] {
        try snapshot(
          AppSwitcherView(model: model), size: model.size, dark: dark,
          to: "\(out)/trackpad-switcher-\(name)\(dark ? "-dark" : "").png")
      }
    }
    try shot("many", count: 12, moves: 6)
    try shot("few", count: 3, moves: 1)
  }

  /// 设置 › 片段（片段展开，2026-11-22；2026-12-05 起片段是单独的功能、有自己的页）「关键词」一节：开着、还没有关键词、没授权
  /// （浅 / 深）；授权了、三条关键词里两条重复、有 App 开着安全输入（橙字），浅 / 深；整页（浅 / 深、「高级…」表单、片段这个
  /// 功能关着时变灰）；展开关着；「高级…」里不展开的 App。几秒，图以 snippet- 开头：
  /// -only-testing:'KittyToolsTests/SnapshotProbeTests/snippetExpandSettings()'。偏好读临时偏好域；授权、安全输入传固定的
  @Test(.enabled(if: directory != nil)) func snippetExpandSettings() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    let name = TestDefaults.name("kitty-snapshot-snippet")
    let prefs = try #require(UserDefaults(suiteName: name))
    defer { TestDefaults.remove(name) }
    let dir = FileManager.default.temporaryDirectory.appending(path: UUID().uuidString)
    try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
    let store = try ClipboardStore(
      db: Database(path: ":memory:"), images: ImageStore(directory: dir))
    func section(trusted: Bool, secure: HotKeyCenter.SecureInputBlock?) -> some View {
      Form { SnippetExpandSection(store: store, trusted: trusted, secure: .some(secure)) }
        .formStyle(.grouped)
        .settingsDefaults(prefs)
    }
    for dark in [false, true] {
      try snapshot(
        section(trusted: false, secure: nil), size: NSSize(width: 640, height: 540), dark: dark,
        to: "\(out)/snippet-settings\(dark ? "-dark" : "").png")
    }
    for (text, note, keyword) in [
      ("yy@example.com", "邮箱", ";mail"), ("祝好，\n{cursor}", "签名", ";sig"),
      ("北京市海淀区…", nil, ";sig"),
    ] {
      store.saveSnippet(text)
      if let id = store.items.first(where: { $0.text == text })?.id {
        store.update([id]) {
          $0.note = note
          $0.keyword = keyword
        }
      }
    }
    for dark in [false, true] {
      try snapshot(
        section(trusted: true, secure: .init(holder: "终端", bundleID: "com.apple.Terminal")),
        size: NSSize(width: 640, height: 640), dark: dark,
        to: "\(out)/snippet-settings-any\(dark ? "-dark" : "").png")
    }
    // 设置 › 片段整页（2026-12-05 片段成了单独的功能）：开着、关着（变灰）、「高级…」表单
    for dark in [false, true] {
      try snapshot(
        SnippetsTab(store: store).settingsDefaults(prefs), size: NSSize(width: 640, height: 660),
        dark: dark, to: "\(out)/snippet-settings-page\(dark ? "-dark" : "").png")
    }
    try snapshot(
      SnippetsTab(store: store, drawsAdvanced: true).settingsDefaults(prefs),
      size: NSSize(width: 480, height: 480), dark: false,
      to: "\(out)/snippet-settings-advanced.png")
    prefs.set(false, forKey: Feature.snippets.prefsKey)
    try snapshot(
      SnippetsTab(store: store).settingsDefaults(prefs), size: NSSize(width: 640, height: 660),
      dark: false, to: "\(out)/snippet-settings-page-feature-off.png")
    prefs.removeObject(forKey: Feature.snippets.prefsKey)
    prefs.set(false, forKey: Prefs.clipboardSnippetExpand)
    try snapshot(
      section(trusted: true, secure: nil), size: NSSize(width: 640, height: 440), dark: false,
      to: "\(out)/snippet-settings-off.png")
    try snapshot(
      Form { SnippetExcludedSection() }.formStyle(.grouped).settingsDefaults(prefs),
      size: NSSize(width: 640, height: 500), dark: false, to: "\(out)/snippet-settings-excluded.png"
    )
  }

  /// App 快捷键（插件，2026-11-17）：面板（访达那样的几张卡、两段式和 🌐 的键帽，浅 / 深；221 条要竖着滚；一条都没有、
  /// 没响应、读不到、没读完）和 设置 › App 快捷键（没授权 / 已授权、关了按住 ⌘，浅 / 深）。几秒，图以 app-shortcuts- 开头：
  /// -only-testing:'KittyToolsTests/SnapshotProbeTests/appShortcuts()'。偏好读临时偏好域
  @Test(.enabled(if: directory != nil)) func appShortcuts() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    let screen = NSSize(width: 1470, height: 920)
    let icon = NSWorkspace.shared.icon(forFile: "/System/Library/CoreServices/Finder.app")
    func shot(_ name: String, _ reading: MenuReading, app: String = "访达", dark: Bool = false) throws
    {
      let model = AppShortcutsModel()
      model.load(reading, name: app, icon: icon, available: screen)
      try snapshot(
        AppShortcutsView(model: model), size: model.layout.size, dark: dark,
        to: "\(out)/app-shortcuts-\(name).png")
    }
    var finder = MenuReading()
    let menus: [(String, [(String, String, [String])])] = [
      ("访达", [("设置", "⌘,", []), ("清倒废纸篓", "⇧⌘⌫", []), ("清倒废纸篓", "⌥⇧⌘⌫", []), ("隐藏访达", "⌘H", [])]),
      (
        "文件",
        [
          ("新建访达窗口", "⌘N", []), ("新建文件夹", "⇧⌘N", []), ("新建标签页", "⌘T", []), ("打开", "⌘O", []),
          ("关闭窗口", "⌘W", []), ("显示简介", "⌘I", []), ("复制", "⌘D", []), ("制作替身", "⌃⌘A", []),
          ("快速查看", "⌘Y", []), ("移到废纸篓", "⌘⌫", []), ("添加到程序坞", "⌃⇧⌘T", []),
        ]
      ),
      (
        "编辑",
        [
          ("撤销", "⌘Z", []), ("重做", "⇧⌘Z", []), ("剪切", "⌘X", []), ("拷贝", "⌘C", []), ("粘贴", "⌘V", []),
          ("全选", "⌘A", []), ("开始听写", "🎤", []), ("表情与符号", "🌐E", []),
        ]
      ),
      (
        "显示",
        [
          ("为图标", "⌘1", []), ("为列表", "⌘2", []), ("为分栏", "⌘3", []), ("名称", "⌃⌥⌘1", ["排序方式"]),
          ("种类", "⌃⌥⌘2", ["排序方式"]), ("显示路径栏", "⌥⌘P", []), ("进入全屏幕", "🌐F", []),
        ]
      ),
      (
        "前往",
        [
          ("返回", "⌘[", []), ("前进", "⌘]", []), ("上层文件夹", "⌘↑", []), ("下载", "⌥⌘L", []),
          ("应用程序", "⇧⌘A", []),
          ("前往文件夹", "⇧⌘G", []), ("连接服务器", "⌘K", []),
        ]
      ),
      (
        "窗口",
        [
          ("最小化", "⌘M", []), ("填充", "🌐⌃F", []), ("居中", "🌐⌃C", []),
          ("左右", "🌐⌃⇧←", ["移动与调整大小"]), ("显示下一个标签页", "⌃⇥", []),
        ]
      ),
      ("帮助", [("键盘快捷键", "⌘K ⌘S", [])]),
    ]
    for (bar, (menu, items)) in menus.enumerated() {
      for (index, item) in items.enumerated() {
        finder.shortcuts.append(
          MenuShortcut(
            menu: menu, path: item.2, title: item.0, keys: item.1, location: [bar + 1, index]))
      }
    }
    for dark in [false, true] { try shot("finder\(dark ? "-dark" : "")", finder, dark: dark) }
    var small = MenuReading()
    small.shortcuts = Array(finder.shortcuts.prefix(6))
    try shot("small", small)
    var big = MenuReading()
    for bar in 1...12 {
      for index in 0..<(bar == 3 ? 60 : 14) {
        big.shortcuts.append(
          MenuShortcut(
            menu: "菜单 \(bar)", path: index % 7 == 3 ? ["子菜单"] : [],
            title: index % 5 == 0 ? "一个名字很长很长的菜单项会被截断在这里" : "第 \(index + 1) 项",
            keys: ["⌘S", "⇧⌘F", "⌃⌥⌘↩", "F6", "⌃⇧F7"][index % 5], location: [bar, index]))
      }
    }
    try shot("big", big, app: "Xcode")
    // 2026-11-20 用户截图里那个：Claude 的 64 条（11-17 本机读到的真实菜单；英文菜单、窗口 › 移动与调整大小 13 条），
    // 叠字、截断、碎卡都出在这份上
    var claude = MenuReading()
    var bars: [String] = []
    for line in #"""
    ⌘, Claude › Settings…
    ⌘H Claude › Hide Claude
    ⌥⌘H Claude › Hide Others
    ⌘Q Claude › Quit Claude
    ⌘N File › New Session
    ⌘O File › Open File…
    ⇧⌘O File › Open Folder…
    ⇧⌘T File › Reopen Closed Session
    ⌘W File › Close Session
    ⇧⌘W File › Close Window
    ⌥⇧⌘W File › Close All
    ⌘Z Edit › Undo
    ⇧⌘Z Edit › Redo
    ⌘X Edit › Cut
    ⌘C Edit › Copy
    ⌘V Edit › Paste
    ⌥⇧⌘V Edit › Paste and Match Style
    ⌘A Edit › Select All
    ⌘F Edit › Find › Find…
    ⌘G Edit › Find › Find Next
    ⇧⌘G Edit › Find › Find Previous
    🎤 Edit › Start Dictation…
    🌐E Edit › Emoji & Symbols
    ⌘K View › Command Palette…
    ⌘B View › Hide Sidebar
    ⇧⌘D View › Show Changes
    ⇧⌘B View › Show Browser
    ⇧⌘F View › Show Files
    ⌘J View › Show Terminal
    ⌘; View › Show Side Chat
    ⌘\ View › Close Pane
    ⌃⌘\ View › Split View › New Session on the Right
    ⌃⌘- View › Split View › New Session Below
    ⌃] View › Split View › Focus Next Split View
    ⌃[ View › Split View › Focus Previous Split View
    ⌃⌘W View › Split View › Close Split View
    ⌘0 View › Actual Size
    ⌘+ View › Zoom In
    ⌘- View › Zoom Out
    ⌘R View › Reload
    ⌃⌘F View › Enter Full Screen
    ⌘[ Go › Back
    ⌘] Go › Forward
    ⇧⌘[ Go › Previous Session
    ⇧⌘] Go › Next Session
    ⇧⌘K Go › Search…
    ⌘M Window › Minimize
    ⌥⌘M Window › Minimize All
    🌐⌃F Window › Fill
    🌐⌃C Window › Center
    🌐⌃← Window › Move & Resize › Left
    🌐⌃→ Window › Move & Resize › Right
    🌐⌃↑ Window › Move & Resize › Top
    🌐⌃↓ Window › Move & Resize › Bottom
    🌐⌃⇧← Window › Move & Resize › Left & Right
    🌐⌃⌥⇧← Window › Move & Resize › Left & Quarters
    🌐⌃⇧→ Window › Move & Resize › Right & Left
    🌐⌃⌥⇧→ Window › Move & Resize › Right & Quarters
    🌐⌃⇧↑ Window › Move & Resize › Top & Bottom
    🌐⌃⌥⇧↑ Window › Move & Resize › Top & Quarters
    🌐⌃⇧↓ Window › Move & Resize › Bottom & Top
    🌐⌃⌥⇧↓ Window › Move & Resize › Bottom & Quarters
    🌐⌃R Window › Move & Resize › Return to Previous Size
    ⌘/ Help › Keyboard Shortcuts
    """#.split(separator: "\n") {
      let text = line.trimmingCharacters(in: .whitespaces)
      guard let space = text.firstIndex(of: " ") else { continue }
      let parts = text[text.index(after: space)...].components(separatedBy: " › ")
      if !bars.contains(parts[0]) { bars.append(parts[0]) }
      let bar = bars.firstIndex(of: parts[0])! + 1
      let title = parts.last!
      claude.shortcuts.append(
        MenuShortcut(
          menu: parts[0], path: Array(parts.dropFirst().dropLast()),
          title: MenuShortcuts.cleaned(title), keys: String(text[..<space]),
          location: [bar, claude.shortcuts.count { $0.menu == parts[0] }],
          hasEllipsis: MenuShortcuts.endsWithEllipsis(title)))
    }
    let claudeIcon = NSWorkspace.shared.icon(for: .application)
    for dark in [false, true] {
      let model = AppShortcutsModel()
      model.load(claude, name: "Claude", icon: claudeIcon, available: screen)
      try snapshot(
        AppShortcutsView(model: model), size: model.layout.size, dark: dark,
        to: "\(out)/app-shortcuts-claude\(dark ? "-dark" : "").png")
    }
    // 点开「移动与调整大小」；按着 ⌘ 再按住 ⇧（只亮带 ⇧ 的）
    let expanded = AppShortcutsModel()
    expanded.load(claude, name: "Claude", icon: claudeIcon, available: screen)
    expanded.expand()
    try snapshot(
      AppShortcutsView(model: expanded), size: expanded.layout.size, dark: false,
      to: "\(out)/app-shortcuts-claude-expanded.png")
    let shifted = AppShortcutsModel()
    shifted.load(claude, name: "Claude", icon: claudeIcon, available: screen)
    shifted.heldModifiers = ["⇧"]
    try snapshot(
      AppShortcutsView(model: shifted), size: shifted.layout.size, dark: true,
      to: "\(out)/app-shortcuts-claude-shift.png")
    // 点了搜索框、留住之后：打了「废纸篓」，选中第一条；搜不到
    for (name, query) in [("search", "废纸篓"), ("search-none", "没有这个")] {
      let model = AppShortcutsModel()
      model.load(finder, name: "访达", icon: icon, available: screen)
      model.isStaying = true
      model.search(query)
      try snapshot(
        AppShortcutsView(model: model), size: model.layout.size, dark: false,
        to: "\(out)/app-shortcuts-\(name).png")
    }
    var unfinished = finder
    unfinished.finished = false
    try shot("unfinished", unfinished)
    try shot("empty", MenuReading(), app: "一个游戏")
    try shot("unresponsive", MenuReading(shortcuts: [], finished: false), app: "卡住的 App")
    try shot("unreadable", MenuReading(shortcuts: [], unreadable: true), app: "没有菜单的 App")

    let name = TestDefaults.name("kitty-snapshot-app-shortcuts")
    let prefs = try #require(UserDefaults(suiteName: name))
    defer { TestDefaults.remove(name) }
    prefs.set(true, forKey: Feature.appShortcuts.prefsKey)
    for dark in [false, true] {
      try snapshot(
        AppShortcutsTab(trusted: false).settingsDefaults(prefs),
        size: NSSize(width: 640, height: 780),
        dark: dark, to: "\(out)/app-shortcuts-settings\(dark ? "-dark" : "").png")
    }
    // 换成按住 ⇧（那一行下面多一句输入法的提醒）
    prefs.set(ModifierTaps.Key.shift.rawValue, forKey: Prefs.appShortcutsHoldKey)
    try snapshot(
      AppShortcutsTab(trusted: true).settingsDefaults(prefs),
      size: NSSize(width: 640, height: 780),
      dark: false, to: "\(out)/app-shortcuts-settings-shift.png")
    prefs.set(false, forKey: Prefs.appShortcutsHold)
    try snapshot(
      AppShortcutsTab(trusted: true).settingsDefaults(prefs),
      size: NSSize(width: 640, height: 780),
      dark: false, to: "\(out)/app-shortcuts-settings-off.png")
  }

  /// 设置 › 访达右键整页（「压缩时跳过」那一行的小字：填了一串、有一条写错了；另一张「⌘X 剪切、⌘V 移动」开着、没授权），推进去的「压缩时跳过」（空着、很多项带写错的，
  /// 浅 / 深），「+」弹出的小框（空着、能加、带「/」、已经有了；屏外画不出 popover，单画里面那块）。几秒，图以 finder- 开头：
  /// -only-testing:'KittyToolsTests/SnapshotProbeTests/finderMenuSettings()'。偏好读临时偏好域
  @Test(.enabled(if: directory != nil)) func finderMenuSettings() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    let name = TestDefaults.name("kitty-snapshot-finder")
    let prefs = try #require(UserDefaults(suiteName: name))
    defer { TestDefaults.remove(name) }
    prefs.set(true, forKey: Feature.finderMenu.prefsKey)
    let some = "node_modules, .git, *.log, build/out, Screenshot*.png, .venv, dist, coverage"
    prefs.set(some, forKey: Prefs.finderCompressSkip)
    for dark in [false, true] {
      try snapshot(
        FinderMenuTab(
          extensionEnabled: true, finderAutomation: .granted, desktopInICloud: false,
          defaults: prefs
        )
        .settingsDefaults(prefs),
        size: NSSize(width: 640, height: 2400), dark: dark,
        to: "\(out)/finder-settings\(dark ? "-dark" : "").png")
    }
    // 「访达右键下一版」B1：预览的四种右键（默认摆法）、全收进去、「高级…」表单
    for target in FinderMenuItem.Target.allCases {
      let layout = FinderMenuItem.layout(target, apps: 1) { $0.placement(prefs) }
      for dark in [false, true] {
        try snapshot(
          Form {
            FinderMenuPreview(
              target: .constant(target), top: layout.top, group: layout.group,
              apps: ["com.apple.Terminal"])
          }
          .formStyle(.grouped),
          size: NSSize(width: 640, height: 360), dark: dark,
          to: "\(out)/finder-preview-\(target)\(dark ? "-dark" : "").png")
      }
    }
    // 切到图片、空白处时下面每一行跟着变灰（这种右键里没有的）
    for target in [FinderMenuItem.Target.image, .blank] {
      try snapshot(
        FinderMenuTab(
          extensionEnabled: true, finderAutomation: .granted, desktopInICloud: false,
          defaults: prefs, startTarget: target
        )
        .settingsDefaults(prefs),
        size: NSSize(width: 640, height: 2400), dark: false,
        to: "\(out)/finder-settings-\(target).png")
    }
    // 关掉「菜单里显示图标」（issue #85）：预览里一个图标都不画，下面每一项那一行照旧带图标
    prefs.set(false, forKey: Prefs.finderMenuIcons)
    for dark in [false, true] {
      try snapshot(
        FinderMenuTab(
          extensionEnabled: true, finderAutomation: .granted, desktopInICloud: false,
          defaults: prefs, startTarget: .blank
        )
        .settingsDefaults(prefs),
        size: NSSize(width: 640, height: 900), dark: dark,
        to: "\(out)/finder-settings-noicons\(dark ? "-dark" : "").png")
    }
    prefs.removeObject(forKey: Prefs.finderMenuIcons)
    for item in FinderMenuItem.allCases { prefs.set(false, forKey: item.topKey) }
    try snapshot(
      FinderMenuTab(
        extensionEnabled: true, finderAutomation: .granted, desktopInICloud: false,
        defaults: prefs
      )
      .settingsDefaults(prefs),
      size: NSSize(width: 640, height: 900), dark: false, to: "\(out)/finder-settings-grouped.png")
    for item in FinderMenuItem.allCases { prefs.removeObject(forKey: item.topKey) }
    for dark in [false, true] {
      try snapshot(
        FinderMenuTab(
          extensionEnabled: true, finderAutomation: .granted, desktopInICloud: false,
          accessibilityTrusted: false, drawsAdvanced: true, defaults: prefs
        )
        .settingsDefaults(prefs),
        size: NSSize(width: 480, height: 480), dark: dark,
        to: "\(out)/finder-advanced\(dark ? "-dark" : "").png")
    }
    // 控制访达拒绝过（按钮「去打开…」）、桌面同步在 iCloud 里（页脚下面一行橙字）
    try snapshot(
      FinderMenuTab(
        extensionEnabled: true, finderAutomation: .denied, desktopInICloud: true, defaults: prefs
      )
      .settingsDefaults(prefs),
      size: NSSize(width: 640, height: 560), dark: false, to: "\(out)/finder-settings-icloud.png")
    // 打开了、访达却没把扩展跑起来（issue #54：那一行橙色 !、「去重新打开…」，页脚说怎么放行、能拷贝位置）+ 控制访达拒绝过
    for dark in [false, true] {
      try snapshot(
        FinderMenuTab(
          extensionEnabled: true, extensionStalled: true, finderAutomation: .denied,
          desktopInICloud: false, defaults: prefs
        )
        .settingsDefaults(prefs),
        size: NSSize(width: 640, height: 640), dark: dark,
        to: "\(out)/finder-settings-stalled\(dark ? "-dark" : "").png")
    }
    // 「在访达里用 ⌘X 剪切、⌘V 移动」开着、没有辅助功能授权（「高级…」里「整理文件」一行橙字 +「打开系统设置」）
    prefs.set(true, forKey: Prefs.finderMenuKeys)
    try snapshot(
      FinderMenuTab(
        extensionEnabled: true, finderAutomation: .granted, desktopInICloud: false,
        accessibilityTrusted: false, drawsAdvanced: true, defaults: prefs
      )
      .settingsDefaults(prefs),
      size: NSSize(width: 480, height: 480), dark: false, to: "\(out)/finder-settings-keys.png")
    // 授权显示有、拦截却没建起来（橙字换成「关掉再打开」那句）
    try snapshot(
      FinderMenuTab(
        extensionEnabled: true, finderAutomation: .granted, desktopInICloud: false,
        accessibilityTrusted: true, keysFailed: { true }, drawsAdvanced: true, defaults: prefs
      )
      .settingsDefaults(prefs),
      size: NSSize(width: 480, height: 480), dark: false,
      to: "\(out)/finder-settings-keys-failed.png")
    prefs.removeObject(forKey: Prefs.finderMenuKeys)
    func page() -> some View { NavigationStack { CompressSkipPage() }.settingsDefaults(prefs) }
    prefs.removeObject(forKey: Prefs.finderCompressSkip)
    for dark in [false, true] {
      try snapshot(
        page(), size: NSSize(width: 640, height: 1060), dark: dark,
        to: "\(out)/finder-skip-empty\(dark ? "-dark" : "").png")
    }
    let many = [
      "node_modules", ".git", "*.log", "~$*", "build/out", "Screenshot*.png", "dist", "coverage",
      ".idea", ".vscode", "*.bak", "tmp", String(repeating: "很长的名字", count: 22),
    ].joined(separator: ", ")
    prefs.set(many, forKey: Prefs.finderCompressSkip)
    for dark in [false, true] {
      try snapshot(
        page(), size: NSSize(width: 640, height: 1400), dark: dark,
        to: "\(out)/finder-skip-many\(dark ? "-dark" : "").png")
    }
    for (state, input) in [
      ("empty", ""), ("ok", "dist/, *.tmp"), ("path", "src/build"), ("dup", ".git"),
    ] {
      for dark in state == "path" ? [false, true] : [false] {
        try snapshot(
          SkipNameForm(text: .constant(some), input: input) {},
          size: NSSize(width: 300, height: 150),
          dark: dark, to: "\(out)/finder-skip-form-\(state)\(dark ? "-dark" : "").png")
      }
    }
    // 自己的脚本（issue #126）：右键菜单那一行、预览里的两条，推进去的页（有脚本 / 一个都没有）、新建的小表单
    let scripts = [
      "# @kitty.title 在这里起个服务\n# @kitty.icon 🌐\n# @kitty.finder folders blank",
      "# @kitty.title 缩小图片\n# @kitty.icon photo\n# @kitty.finder png jpg",
      "# @kitty.title 名字特别长的一条脚本命令看看这一行放不放得下会不会把按钮挤出去\n# @kitty.finder",
    ].enumerated().compactMap { index, head in
      try? ScriptCommand.parse("#!/bin/sh\n" + head, path: "/tmp/s/\(index).sh")?.get()
    }
    let library = ScriptLibrary(scripts: scripts)
    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      for (state, target) in [("image", FinderMenuItem.Target.image), ("blank", .blank)] {
        try snapshot(
          FinderMenuTab(
            extensionEnabled: true, finderAutomation: .granted, desktopInICloud: true,
            library: library, defaults: prefs, startTarget: target
          )
          .settingsDefaults(prefs)
          .environment(HotKeyCenter()),
          size: NSSize(width: 640, height: 1700), dark: dark,
          to: "\(out)/finder-settings-scripts-\(state)\(suffix).png")
      }
      try snapshot(
        NavigationStack { FinderScriptsPage(library: library) }.settingsDefaults(prefs),
        size: NSSize(width: 640, height: 560), dark: dark,
        to: "\(out)/finder-scripts\(suffix).png")
      try snapshot(
        NewScriptSheet(forFinder: true, created: { _, _ in }, cancel: {}),
        size: NSSize(width: 420, height: 330), dark: dark,
        to: "\(out)/finder-scripts-new\(suffix).png")
    }
    prefs.set(false, forKey: Prefs.launcherScripts)
    try snapshot(
      NavigationStack { FinderScriptsPage(library: ScriptLibrary(scripts: [])) }
        .settingsDefaults(prefs),
      size: NSSize(width: 640, height: 440), dark: false, to: "\(out)/finder-scripts-off.png")
    prefs.removeObject(forKey: Prefs.launcherScripts)
    // 「压缩为 ▸ 其他格式和选项…」的小面板（格式扩充第 2 批）：选了几样、上次是 ZIP；只选了一样、上次是 TAR（级别变灰）。系统画的确认框，
    // 屏外照同样的搭法画
    let samples: [(String, [URL], CompressOptions.Choice)] = [
      (
        "many", [URL(filePath: "/a/照片"), URL(filePath: "/a/文稿"), URL(filePath: "/a/说明.txt")],
        .init(format: .zip, level: .normal, separately: false)
      ),
      (
        "tar", [URL(filePath: "/a/2026 年项目资料")],
        .init(format: .tar, level: .small, separately: false)
      ),
      // 打开时是 ZIP（一行小字），再换成 TAR（最长的那句）：框是按最长的量的，不裁字（第 2 批评审）
      ("switch", [URL(filePath: "/a/资料")], .init(format: .zip, level: .normal, separately: false)),
      // DMG、带密码、勾着移到废纸篓（危险色）
      (
        "dmg", [URL(filePath: "/a/照片"), URL(filePath: "/a/文稿")],
        .init(
          format: .dmg, level: .small, separately: false, password: "secret",
          trashOriginals: true)
      ),
    ]
    for (state, items, start) in samples {
      for dark in [false, true] {
        let path = "\(out)/finder-compress-\(state)\(dark ? "-dark" : "").png"
        guard Self.wants(path) else { continue }
        let panel = CompressOptions.panel(for: items, start: start)
        if state == "switch", let popup = panel.focus as? NSPopUpButton {
          popup.selectItem(at: CompressOptions.formats.firstIndex(of: .tar) ?? 0)
          _ = popup.sendAction(popup.action, to: popup.target)
        }
        panel.alert.window.appearance = NSAppearance(named: dark ? .darkAqua : .aqua)
        panel.alert.layout()
        let view = try #require(panel.alert.window.contentView)
        view.layoutSubtreeIfNeeded()
        let bitmap = try #require(view.bitmapImageRepForCachingDisplay(in: view.bounds))
        view.cacheDisplay(in: view.bounds, to: bitmap)
        try #require(bitmap.representation(using: .png, properties: [:])).write(
          to: URL(filePath: path))
        withExtendedLifetime(panel.keep) {}
      }
    }
  }

  /// 刘海岛显示在主显示器（2026-12-08，设置 › 刘海岛「显示在」）：没有硬件刘海的主显示器上画出来的刘海（菜单栏高 24、宽 180），
  /// 垫一块壁纸和一条假的菜单栏看它在菜单栏里的样子：空着时指针停上去鼓起、耳朵（录屏、保持唤醒）和停在耳朵上鼓起、点开的卡片、
  /// 一行提示、那一张、音量提示；「空闲时也显示」打开时空着、指针停上去（idle-）；浅 / 深两种菜单栏（岛自己一直是黑的）。
  /// 几秒，图以 island-drawn- 开头：
  /// -only-testing:'KittyToolsTests/SnapshotProbeTests/islandDisplay()'
  @Test(.enabled(if: directory != nil)) func islandDisplay() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    let drawn = Island.Geometry.notch(width: Island.drawnNotchWidth, height: 24)
    let recording = Island.Activity(
      id: "record", kind: .record, title: "录屏中", symbol: "record.circle.fill", tone: .error,
      trailing: .elapsed(since: .now.addingTimeInterval(-42)),
      actions: [Island.Action("停止") {}, Island.Action("暂停") {}])
    let awake = KeepAwake.activity(until: .now.addingTimeInterval(42 * 60), display: true) {}
    let quick = HotKeyAction.islandShortcuts.map {
      Island.Action($0.titleResource, symbol: $0.symbol) {}
    }
    let card = Island(showing: nil, geometry: drawn, activities: [recording], drawnNotch: true)
    card.tapped()
    let level = Island(showing: nil, geometry: drawn, drawnNotch: true)
    level.showLevel(Island.Level(kind: .volume, fraction: 0.625))
    let short: CGFloat = 140
    let cases: [(String, Island, CGFloat)] = [
      ("peek", Island(showing: nil, geometry: drawn, peeking: true, drawnNotch: true), short),
      (
        "wings-record",
        Island(showing: nil, geometry: drawn, activities: [recording], drawnNotch: true), short
      ),
      (
        "wings-awake", Island(showing: nil, geometry: drawn, activities: [awake], drawnNotch: true),
        short
      ),
      (
        "wings-peek",
        Island(
          showing: nil, geometry: drawn, peeking: true, activities: [recording], drawnNotch: true),
        short
      ),
      (
        "wings-two",
        Island(showing: nil, geometry: drawn, activities: [recording, awake], drawnNotch: true),
        short
      ),
      ("card", card, 260),
      (
        "toast",
        Island(
          showing: .init(
            title: "已复制", detail: "https://example.com/kitty-tools", tone: .success,
            symbol: "checkmark.circle.fill", leading: .tone), geometry: drawn, drawnNotch: true),
        short
      ),
      (
        "board",
        Island(showing: nil, geometry: drawn, board: [], quickActions: quick, drawnNotch: true), 300
      ),
      ("level", level, short),
      ("idle", Island(showing: nil, geometry: drawn, drawnNotch: true, idleNotch: true), short),
      (
        "idle-peek",
        Island(showing: nil, geometry: drawn, peeking: true, drawnNotch: true, idleNotch: true),
        short
      ),
    ]
    for (name, island, height) in cases {
      for dark in [false, true] {
        try snapshot(
          IslandMenuBarStage(dark: dark) { IslandView(island: island) },
          size: NSSize(width: drawn.windowSize.width, height: height), dark: dark,
          to: "\(out)/island-drawn-\(name)\(dark ? "-dark" : "").png")
      }
    }
  }

  /// 正在播放的歌词（2026-12-30，Shell/Lyrics.swift）：播放卡片上的两句（唱着、前奏、一句很长）、垂在刘海下面的那一句、
  /// 设置 › 刘海岛 › 正在播放。几秒，图以 lyrics- 开头。歌词是编的
  @Test(.enabled(if: directory != nil)) func lyrics() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    let notch = Island.Geometry.notch(width: 212, height: 37.5)
    let long = "这一句特别长，长到刘海下面那一条放不下，要缩小一点还放不下就截断的那种，看看是什么样子，后面还有"
    let lines: [Lyrics.Line] = [
      .init(at: 10, text: "小猫蹲在窗台上"), .init(at: 20, text: "看着楼下的灯一盏盏亮"),
      .init(at: 30, text: long),
    ]
    for (name, elapsed) in [("singing", 12.0), ("intro", 2), ("long", 31)] {
      let media = Island.Activity(
        id: NowPlaying.activityID, kind: .media, title: "窗台", detail: "某人", symbol: "music.note",
        media: Island.Media(
          snapshot: NowPlayingSnapshot(
            bundleID: "com.spotify.client", parentBundleID: nil, appName: "Spotify", title: "窗台",
            artist: "某人", album: nil, duration: 180, elapsed: elapsed, timestamp: nil, rate: 1,
            isPlaying: true, canPrevious: true, canNext: true, canSeek: true, shuffle: 1,
            repeatMode: 1, artworkID: nil, artwork: nil),
          artwork: nil, tint: .systemOrange, appIcon: nil, send: { _ in }, seek: { _ in },
          lyrics: lines, open: {}))
      let card = Island(showing: nil, geometry: notch, activities: [media])
      card.tapped()
      try snapshot(
        IslandMenuBarStage(dark: false) { IslandView(island: card) },
        size: NSSize(width: notch.windowSize.width, height: 300), dark: false,
        to: "\(out)/lyrics-card-\(name).png")
      guard let index = Lyrics.index(in: lines, at: elapsed) else { continue }
      let strip = Island(showing: nil, geometry: notch, activities: [media])
      strip.glance(
        NowPlaying.activityID, title: lines[index].text, detail: nil, symbol: "music.note",
        leading: .tone, stay: 3)
      try snapshot(
        IslandMenuBarStage(dark: false) { IslandView(island: strip) },
        size: NSSize(width: notch.windowSize.width, height: 140), dark: false,
        to: "\(out)/lyrics-strip-\(name).png")
    }
    // 设置那一页开着「正在播放」的样子（关着时整块变淡，缩略图看不清）；深色那张另摆成「没听到声音」的橙字
    let suite = TestDefaults.name("kitty-test-lyrics-page")
    defer { TestDefaults.remove(suite) }
    let defaults = try #require(UserDefaults(suiteName: suite))
    defaults.set(true, forKey: Prefs.islandNowPlaying)
    defaults.set(Lyrics.Place.card.rawValue, forKey: Prefs.islandLyrics)
    for dark in [false, true] {
      try snapshot(
        IslandMediaPage(hearsNothing: dark).settingsDefaults(defaults),
        size: NSSize(width: 520, height: 520),
        dark: dark, to: "\(out)/lyrics-settings\(dark ? "-dark" : "").png")
    }
  }

  /// 刘海岛的文件暂存（2026-12-19，Shell/IslandShelf.swift）：那一张上暂存那一块（几个文件、外接盘推出了的画淡、多到横着滚、空着、拖着文件时那一块
  /// 变成「松手放进暂存」、连月历 / 最近的提示 / 菜单栏图标都开着时最高那一张），拖着文件靠近刘海时只有那一格的那一张（刚靠近、
  /// 拖到岛上亮起来、架子空着），放进去之后那一排；刘海屏和没刘海的胶囊，浅 / 深各一张。几秒，图以 island-shelf- 开头：
  /// -only-testing:'KittyToolsTests/SnapshotProbeTests/islandShelf()'。文件是摆的（不存在的路径，图标按扩展名取），不读偏好
  @Test(.enabled(if: directory != nil)) func islandShelf() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    let notch = Island.Geometry.notch(width: 200, height: 32)
    let capsule = Island.Geometry.capsule(menuBar: 24)
    let quick = HotKeyAction.islandShortcuts.map {
      Island.Action($0.titleResource, symbol: $0.symbol) {}
    }
    let files = [
      "季度方案 v3 定稿.pdf", "截屏 2026-12-19 10.21.08.png", "素材.zip", "Folder/", "合同.docx",
    ].map { URL(filePath: "/tmp/kitty-shelf-demo/\($0)") }
    let many =
      files
      + ["报价.numbers", "logo.svg", "录屏.mov"].map {
        URL(filePath: "/tmp/kitty-shelf-demo/\($0)")
      }
    let records = [
      Island.Record(
        content: .init(
          title: "已复制", detail: "https://example.com/kitty-tools", tone: .success,
          symbol: "checkmark.circle.fill", leading: .tone), actions: [],
        at: .now.addingTimeInterval(-300))
    ]
    let day = try #require(
      Calendar.current.date(from: DateComponents(year: 2026, month: 12, day: 19, hour: 9)))
    var scrollViews = 0
    let cases: [(String, Island.Geometry, () -> Island)] = [
      (
        "board", notch,
        {
          Island(
            showing: nil, geometry: notch, board: [], quickActions: quick, showsHistory: false,
            shelf: Array(files.prefix(3)))
        }
      ),
      (
        "board-many", notch,
        {
          Island(
            showing: nil, geometry: notch, board: [], quickActions: quick, showsHistory: false,
            shelf: many)
        }
      ),
      (
        "board-empty", notch,
        {
          Island(
            showing: nil, geometry: notch, board: [], quickActions: quick, showsHistory: false,
            shelf: [])
        }
      ),
      // 外接盘推出了：那一个画淡（暂时用不了，留着）
      (
        "board-offline", notch,
        {
          Island(
            showing: nil, geometry: notch, board: [], quickActions: quick, showsHistory: false,
            shelf: [URL(filePath: "/Volumes/kitty-no-such-disk/备份.zip")] + Array(files.prefix(2)))
        }
      ),
      (
        "board-receiving", notch,
        {
          Island(
            showing: nil, geometry: notch, board: [], quickActions: quick, showsHistory: false,
            shelf: files, shelfReceiving: true, shelfTargeted: true)
        }
      ),
      (
        "board-full", notch,
        {
          let island = Island(
            showing: nil, geometry: notch, board: records + records + records, quickActions: quick,
            calendarDay: day, agenda: Island.Agenda(items: []), shelf: files)
          island.menuBarIcons = (0..<6).map {
            Island.MenuBarIcon(id: "\($0)", name: "", bundleID: "kitty.preview.icon\($0)") {}
          }
          return island
        }
      ),
      (
        "drop", notch, { Island(showing: nil, geometry: notch, shelf: files, shelfReceiving: true) }
      ),
      (
        "drop-lit", notch,
        {
          Island(
            showing: nil, geometry: notch, shelf: files, shelfReceiving: true, shelfTargeted: true)
        }
      ),
      (
        "drop-empty", notch,
        { Island(showing: nil, geometry: notch, shelf: [], shelfReceiving: true) }
      ),
      (
        "row", notch,
        {
          let island = Island(showing: nil, geometry: notch, shelf: files, shelfReceiving: true)
          island.shelfReceiving = false
          return island
        }
      ),
      (
        "board-capsule", capsule,
        {
          Island(
            showing: nil, geometry: capsule, board: [], quickActions: quick, showsHistory: false,
            shelf: Array(files.prefix(3)))
        }
      ),
      (
        "drop-capsule", capsule,
        {
          Island(
            showing: nil, geometry: capsule, shelf: files, shelfReceiving: true, shelfTargeted: true
          )
        }
      ),
      (
        "board-empty-capsule", capsule,
        {
          Island(
            showing: nil, geometry: capsule, board: [], quickActions: quick, showsHistory: false,
            shelf: [])
        }
      ),
    ]
    for (name, geometry, make) in cases {
      for dark in [false, true] {
        let island = make()
        try snapshot(
          IslandMenuBarStage(dark: dark) { IslandView(island: island) },
          size: geometry.windowSize, dark: dark,
          to: "\(out)/island-shelf-\(name)\(dark ? "-dark" : "").png"
        ) { view in
          // 那一排横着滚是系统的滚动视图（NSScrollView）接滚动事件，不经过岛的宿主（它吞掉触控板的滚动、不交给 super）
          func count(_ view: NSView) -> Int {
            (view is NSScrollView ? 1 : 0) + view.subviews.map(count).reduce(0, +)
          }
          scrollViews += count(view)
        }
      }
    }
    print("island-shelf: 滚动视图 \(scrollViews) 个")
  }

  /// 新功能标记（Shell/WhatsNew.swift，2026-11-05）：设置窗停在通用页、提醒和「功能」那一节都标着（侧栏行尾的「新」、页里那一节
  /// 标题后的「新」；浅 / 深，外加窗口是 key、选中行是强调色的那一张），主界面里「新建提醒」名字前的小圆点和底栏「设置」前的小圆点
  /// （浅 / 深）。几秒，图以 whatsnew- 开头：-only-testing:'KittyToolsTests/SnapshotProbeTests/whatsNew()'。
  /// 标记直接摆在 SettingsNavigation.fresh / Home.sections 的 fresh 上，不碰偏好；开关读临时偏好域
  /// 设置焕新（2026-12-09）：第 2 批各页的缩略图选项和钉在页头下面的预览，第 3 批空列表的探头猫。「高级…」里那几行在整页截图里落在下面看不见，
  /// 这里摆在一张表单里；预览各换一种设置（跟随鼠标、上次位置、左边、只有色块）再画一遍
  @Test(.enabled(if: directory != nil)) func settingsRefresh() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    let name = TestDefaults.name("kitty-snapshot-thumbnails")
    let prefs = try #require(UserDefaults(suiteName: name))
    defer { TestDefaults.remove(name) }
    prefs.set("mouse", forKey: Prefs.clipboardPanelPosition)
    prefs.set("last", forKey: Prefs.launcherPanelPosition)
    prefs.set("mouse", forKey: Prefs.translatePanelPosition)
    prefs.set(1.3, forKey: Prefs.translateFontScale)
    prefs.set(NoteDeckOptions.Edge.left.rawValue, forKey: Prefs.notesDeckEdge)
    prefs.set(NoteDeckOptions.TabStyle.chips.rawValue, forKey: Prefs.notesDeckStyle)
    let rows = Form {
      Section {
        PanelPositionRow(title: "面板位置", info: "说明", position: .constant("top"))
        PanelPositionRow(title: "浮窗位置", info: "说明", position: .constant("last"))
        ThumbnailRow(
          title: "来源", info: "说明",
          options: [AudioRecorder.Source.microphone, .system, .both], name: RecordTab.sourceName,
          selection: .constant(.both)
        ) { AudioSourceThumbnail(source: $0) }
        ThumbnailRow(
          title: "框选时的放大镜", caption: ScreenshotTab.loupeCaption(.full), info: "说明",
          options: Prefs.Loupe.allCases, name: \.title, selection: .constant(.full)
        ) { LoupeThumbnail(loupe: $0) }
        ThumbnailRow(
          title: "工具栏位置", caption: "贴着选区右边", info: "说明", options: ["right", "center"],
          name: { $0 }, selection: .constant("right")
        ) { ToolbarAlignThumbnail(align: $0) }
      }
    }
    .formStyle(.grouped)
    for dark in [false, true] {
      try snapshot(
        rows, size: NSSize(width: 640, height: 820), dark: dark,
        to: "\(out)/settings-thumbnails\(dark ? "-dark" : "").png")
    }
    // 页头那几块舞台 2026-12-18 起都改成右边的演示窗格（SettingsPaneSnapshots*.swift）
    // 第 3 批：整个列表空着时的探头猫（提醒、网页搜索）
    prefs.set(SearchEngineDetail.encode([]), forKey: Prefs.launcherWebSearchEngines)
    let navigation = SettingsNavigation(defaults: nil)
    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      try snapshot(
        RemindersTab(fixed: []).environment(navigation), size: NSSize(width: 590, height: 620),
        dark: dark, to: "\(out)/settings-empty-reminders\(suffix).png")
      try snapshot(
        NavigationStack { WebSearchPage() }.settingsDefaults(prefs).environment(navigation),
        size: NSSize(width: 590, height: 560), dark: dark,
        to: "\(out)/settings-empty-websearch\(suffix).png")
    }
  }

  @Test(.enabled(if: directory != nil)) func whatsNew() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    let name = TestDefaults.name("kitty-snapshot-whatsnew")
    let prefs = try #require(UserDefaults(suiteName: name))
    defer { TestDefaults.remove(name) }
    let navigation = SettingsNavigation(defaults: nil)  // 换页不写用户的偏好
    navigation.page = .general
    navigation.fresh = ["reminders", "features"]
    func root() -> some View {
      SettingsRoot(navigation: navigation) { _ in
        AnyView(GeneralTab().settingsDefaults(prefs))
      } onboarding: {
        AnyView(EmptyView())
      }
    }
    for dark in [false, true] {
      try snapshot(
        root(), size: NSSize(width: 780, height: 600), dark: dark,
        to: "\(out)/whatsnew-settings\(dark ? "-dark" : "").png")
    }
    try snapshot(
      root().environment(\.controlActiveState, .key), size: NSSize(width: 780, height: 600),
      dark: false, to: "\(out)/whatsnew-settings-key.png", prepare: Self.emphasizeTableRows)
    var state = LauncherItem.ActionState()
    state.features = Set(Feature.allCases)
    let home = HomeModel(
      sections: Home.sections(state: state, keys: [.screenshot: "⌥A"], fresh: [.reminderNew]),
      settingsIsNew: true)
    for dark in [false, true] {
      try snapshot(
        HomeView(model: home), size: home.size, dark: dark,
        to: "\(out)/whatsnew-home\(dark ? "-dark" : "").png")
    }
  }

  /// 设置 › 通用「同步」（2026-10-23，SyncSection）：没开、第一轮还没完 / 第一轮就停了、好了（两台别的 Mac、还在下载几个；
  /// 浅 / 深）、还没有别的 Mac、等确认（刹车）、停了（文件夹不在、写不进去）、从只同步便签的版本升上来的（新加的几类没勾、
  /// 文件夹那一行多一句）、便签关着。几秒，图以 sync- 开头。
  /// 同步接的是内存库和临时偏好域（便签的功能开关也读它），状态直接设，不碰真的文件夹和偏好
  /// 日志窗口（2026-12-14 日志方案 C2）：三种级别的行、只看问题、没有日志；浅 / 深色，几秒，图以 logs- 开头：
  ///   -only-testing:'KittyToolsTests/SnapshotProbeTests/logs()'
  @Test(.enabled(if: directory != nil)) func logs() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    let folder = URL.temporaryDirectory.appending(path: "kitty-snapshot-logs-\(UUID().uuidString)")
    defer { try? FileManager.default.removeItem(at: folder) }
    let file = LogFile(directory: folder)
    file.start()
    let rows: [(String, LogLine.Level, String, String)] = [
      ("2026-12-13 22:10:04.120", .info, "app", "退出"),
      (
        "2026-12-14 09:00:01.004", .info, "app",
        "启动 0.11.1（1，Release）· macOS 27.0.1 · Apple silicon"
      ),
      ("2026-12-14 09:00:01.010", .info, "app", "屏幕：2 块 · #0 main 1512×982 @2x · #1 2560×1440 @1x"),
      ("2026-12-14 14:02:11.204", .info, "hotkeys", "快捷键 ⌥A → screenshot"),
      ("2026-12-14 14:02:11.318", .info, "screenshot", "开始框选：capture · 2 块屏 · 鼠标在屏 1"),
      (
        "2026-12-14 14:02:13.902", .info, "screenshot",
        "选区确定 2560×1440 pt（2560×1440 px）· 屏 1 2560×1440"
      ),
      ("2026-12-14 14:02:13.905", .warning, "screenshot", "工具栏 → inside (1180, 22) 412×44 · 出了屏幕"),
      ("2026-12-14 14:02:15.120", .info, "screenshot", "框选结束：copy 2560×1440 px"),
      (
        "2026-12-14 14:02:15.141", .info, "clipboard",
        "记下：image · 来自 com.yy.kitty-tools.native · 新的一条 · 共 412 条"
      ),
      ("2026-12-14 14:03:40.002", .info, "translate", "zhipu：好了 312 ms · 48 字"),
      ("2026-12-14 14:05:12.551", .error, "update", "安装没成：network NSURLErrorDomain -1009"),
      ("2026-12-14 14:06:01.010", .info, "app", "面板 LauncherPanel 出现"),
    ]
    for row in rows {
      file.append(LogLine(stamp: row.0, level: row.1, area: row.2, message: row.3))
    }
    file.stop()
    let size = NSSize(width: 860, height: 420)
    func model(_ file: LogFile, problems: Bool = false) -> LogViewerModel {
      let model = LogViewerModel(file: file)
      model.start()
      model.stop()
      model.problemsOnly = problems
      return model
    }
    for dark in [false, true] {
      try snapshot(
        LogView(model: model(file)), size: size, dark: dark,
        to: "\(out)/logs\(dark ? "-dark" : "").png")
    }
    try snapshot(
      LogView(model: model(file, problems: true)), size: size, dark: false,
      to: "\(out)/logs-problems.png")
    try snapshot(
      LogView(model: model(LogFile(directory: folder.appending(path: "none")))), size: size,
      dark: false, to: "\(out)/logs-empty.png")
  }

  @Test(.enabled(if: directory != nil)) func sync() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    let name = TestDefaults.name("kitty-snapshot-sync")
    let prefs = try #require(UserDefaults(suiteName: name))
    defer { TestDefaults.remove(name) }
    let store = try NoteStore(db: Database(path: ":memory:"))
    let size = NSSize(width: 640, height: 1000)
    func section(_ prepare: (NoteSyncer) -> Void = { _ in }) -> some View {
      let syncer = NoteSyncer(store: store, defaults: prefs)
      prepare(syncer)
      return Form { SyncSection(syncer: syncer) }.formStyle(.grouped).settingsDefaults(prefs)
    }
    try snapshot(section(), size: size, dark: false, to: "\(out)/sync-off.png")
    prefs.set(
      SyncSection.iCloudDrive.appending(path: "Kitty Tools 同步").path,
      forKey: Prefs.notesSyncFolder)
    prefs.set("库", forKey: Prefs.notesSyncLibrary)
    // 勾存过（这一版里开的同步）：不然每张都当成从只同步便签的版本升上来的
    prefs.set([String](), forKey: Prefs.syncSkipped)
    let now = Date.now
    let air = NoteSyncDisk.Peer(id: "1", name: "MacBook Air", seen: now.addingTimeInterval(-300))
    let imac = NoteSyncDisk.Peer(id: "2", name: "iMac", seen: now.addingTimeInterval(-86_400 * 1.2))
    let states: [(String, (NoteSyncer) -> Void)] = [
      ("first", { $0.status = .syncing }),
      ("first-stopped", { $0.status = .stopped(.downloading) }),
      (
        "idle",
        {
          $0.status = .idle
          $0.lastSync = now.addingTimeInterval(-120)
          $0.downloading = 3
          $0.peers = [air, imac]
        }
      ),
      (
        "alone",
        {
          $0.status = .idle
          $0.lastSync = now
        }
      ),
      (
        "waiting",
        {
          $0.status = .waiting(trashing: 8)
          $0.lastSync = now.addingTimeInterval(-40)
          $0.peers = [air]
        }
      ),
      (
        "missing",
        {
          $0.status = .stopped(.missingFolder)
          $0.lastSync = now.addingTimeInterval(-3600 * 5)
          $0.peers = [air]
        }
      ),
      (
        "failed",
        {
          $0.status = .stopped(.failed("文件“2C1F7A.md”无法存储，因为卷是只读的。"))
          $0.lastSync = now.addingTimeInterval(-600)
          $0.peers = [air]
        }
      ),
    ]
    for (state, prepare) in states {
      for dark in state == "idle" ? [false, true] : [false] {
        try snapshot(
          section(prepare), size: size, dark: dark,
          to: "\(out)/sync-\(state)\(dark ? "-dark" : "").png")
      }
    }
    // 连 WebDAV 服务器（issue #18）：服务器那一行、还有几个没拿下来 / 没传上去、请求太多、密码不对；连接的表单
    prefs.set(
      "https://dav.example.com/dav/Kitty%20Tools%20%E5%90%8C%E6%AD%A5/", forKey: Prefs.syncServer)
    prefs.set("kitty@example.com", forKey: Prefs.syncServerUser)
    let pc = NoteSyncDisk.Peer(id: "3", name: "DESKTOP-KITTY", seen: now.addingTimeInterval(-90))
    let servers: [(String, (NoteSyncer) -> Void)] = [
      (
        "server-idle",
        {
          $0.status = .idle
          $0.lastSync = now.addingTimeInterval(-50)
          $0.downloading = 5
          $0.uploading = 2
          $0.peers = [air, pc]
        }
      ),
      (
        "server-busy",
        {
          $0.status = .stopped(.busy(now.addingTimeInterval(600)))
          $0.lastSync = now.addingTimeInterval(-900)
          $0.peers = [pc]
        }
      ),
      (
        "server-failed",
        {
          $0.status = .stopped(.failed(WebDAV.Failure.unauthorized.message))
          $0.lastSync = now.addingTimeInterval(-3600)
          $0.peers = [pc]
        }
      ),
      // 服务器不认密码（第五轮体检 E1）：橙字 +「更新密码…」
      (
        "server-password",
        {
          $0.status = .stopped(.unauthorized)
          $0.lastSync = now.addingTimeInterval(-3600)
          $0.peers = [pc]
        }
      ),
    ]
    for (state, prepare) in servers {
      for dark in state == "server-idle" || state == "server-password" ? [false, true] : [false] {
        try snapshot(
          section(prepare), size: size, dark: dark,
          to: "\(out)/sync-\(state)\(dark ? "-dark" : "").png")
      }
    }
    // 「更新密码…」的表单（E1）
    for dark in [false, true] {
      try snapshot(
        SyncPasswordForm(syncer: NoteSyncer(store: store, defaults: prefs)),
        size: NSSize(width: 460, height: 300), dark: dark,
        to: "\(out)/sync-server-password-form\(dark ? "-dark" : "").png")
    }
    // 连服务器时「停止同步…」的确认框（U2②）：SwiftUI 的确认框在 macOS 上是系统画的确认框，屏外照同样的字画一个
    for dark in [false, true] {
      let path = "\(out)/sync-server-stop\(dark ? "-dark" : "").png"
      guard Self.wants(path) else { continue }
      let alert = NSAlert()
      alert.messageText = String(localized: SyncSection.stopTitle)
      alert.informativeText = String(localized: SyncSection.stopMessage)
      alert.addButton(withTitle: String(localized: "停止同步")).hasDestructiveAction = true
      alert.addButton(withTitle: String(localized: "取消"))
      alert.window.appearance = NSAppearance(named: dark ? .darkAqua : .aqua)
      alert.layout()
      let view = try #require(alert.window.contentView)
      view.layoutSubtreeIfNeeded()
      let bitmap = try #require(view.bitmapImageRepForCachingDisplay(in: view.bounds))
      view.cacheDisplay(in: view.bounds, to: bitmap)
      try #require(bitmap.representation(using: .png, properties: [:])).write(
        to: URL(filePath: path))
    }
    // http 连着（U2④）：服务器名后面橙字「未加密」；再加上「更新密码…」是这一行最挤的样子
    prefs.set(
      "http://192.168.1.20:5005/Kitty%20Tools%20%E5%90%8C%E6%AD%A5/", forKey: Prefs.syncServer)
    for (state, problem) in [
      ("server-http", nil), ("server-http-password", NoteSyncer.Problem.unauthorized),
    ] {
      try snapshot(
        section {
          $0.status = problem.map { .stopped($0) } ?? .idle
          $0.lastSync = now.addingTimeInterval(-50)
          $0.peers = [pc]
        }, size: size, dark: false, to: "\(out)/sync-\(state).png")
    }
    prefs.removeObject(forKey: Prefs.syncServer)
    prefs.removeObject(forKey: Prefs.syncServerUser)
    for dark in [false, true] {
      try snapshot(
        SyncServerForm(syncer: NoteSyncer(store: store, defaults: prefs)) {},
        size: NSSize(width: 460, height: 400), dark: dark,
        to: "\(out)/sync-server-form\(dark ? "-dark" : "").png")
    }
    // 从只同步便签的版本升上来：新加的几类没勾、文件夹那一行多一句（第三轮体检 R1）
    prefs.removeObject(forKey: Prefs.syncSkipped)
    try snapshot(
      section {
        $0.status = .idle
        $0.lastSync = now.addingTimeInterval(-120)
        $0.peers = [air]
      }, size: size, dark: false, to: "\(out)/sync-upgraded.png")
    prefs.set([String](), forKey: Prefs.syncSkipped)
    prefs.removeObject(forKey: Prefs.syncNewKindsHint)
    // 设置 › 通用 › 同步那一页（设置改版：从通用页里挪进子页）、便签关着时
    let general = NoteSyncer(store: store, defaults: prefs)
    general.status = .idle
    general.lastSync = now.addingTimeInterval(-120)
    general.peers = [air]
    let generalNavigation = SettingsNavigation(defaults: nil)
    generalNavigation.path = [SettingsSubpage.generalSync.route]
    try snapshot(
      GeneralTab(sync: general).settingsDefaults(prefs).environment(generalNavigation),
      size: NSSize(width: 640, height: 900), dark: false, to: "\(out)/sync-general.png")
    prefs.set(false, forKey: Feature.notes.prefsKey)
    try snapshot(
      section {
        $0.status = .off
        $0.lastSync = now.addingTimeInterval(-3600)
      }, size: size, dark: false, to: "\(out)/sync-notes-off.png")
  }

  /// macOS 15 的面板底（OverlayPanel.material 的毛玻璃 + 圆角蒙版 + PanelRim 的描边），在 26 起的开发机上也画出来看
  /// （issue #106：1x 屏上蒙版圆角大一倍、四角漏白）：1x / 2x × 浅 / 深 × 深色壁纸 / 白底，另出左上角放大 8 倍的
  /// `-corner` 图。窗口自称 1x / 2x（ScaledWindow）。屏外画不出背后的模糊，毛玻璃是平的。几秒，图以 panel-fallback- 开头：
  /// -only-testing:'KittyToolsTests/SnapshotProbeTests/panelFallback()'
  @Test(.enabled(if: directory != nil)) func panelFallback() throws {
    let out = try #require(Self.directory)
    let backdrops = [
      ("wall", NSColor(srgbRed: 0.12, green: 0.16, blue: 0.24, alpha: 1)), ("page", NSColor.white),
    ]
    for dark in [false, true] {
      for scale in [1, 2] as [CGFloat] {
        for (name, backdrop) in backdrops {
          let path = "\(out)/panel-fallback-\(dark ? "dark" : "light")-\(name)-\(Int(scale))x"
          guard Self.wants(path) else { continue }
          let margin: CGFloat = 24
          let panel = NSSize(width: 360, height: 146)
          let size = NSSize(width: panel.width + margin * 2, height: panel.height + margin * 2)
          let window = ScaledWindow(
            contentRect: NSRect(origin: NSPoint(x: -20000, y: -20000), size: size),
            styleMask: [.borderless], backing: .buffered, defer: false)
          window.scale = scale
          window.appearance = NSAppearance(named: dark ? .darkAqua : .aqua)
          let container = NSView(frame: NSRect(origin: .zero, size: size))
          container.wantsLayer = true
          container.layer?.backgroundColor = backdrop.cgColor
          let effect = OverlayPanel.material()
          effect.blendingMode = .withinWindow
          effect.frame = NSRect(origin: NSPoint(x: margin, y: margin), size: panel)
          let host = NSHostingView(
            rootView: VStack(spacing: 0) {
              SearchLine(symbol: "magnifyingglass") {
                Text("搜索 App、算式；空格开头搜文件").font(.system(size: 20)).foregroundStyle(.tertiary)
                  .frame(maxWidth: .infinity, alignment: .leading)
              }
              .frame(height: LauncherPanelView.searchHeight)
              Spacer(minLength: 0)
            }
            .frame(width: panel.width, height: panel.height)
            .overlay(PanelRim().rim))
          host.frame = effect.bounds
          effect.addSubview(host)
          container.addSubview(effect)
          window.contentView = container
          window.orderFront(nil)
          for _ in 0..<5 { RunLoop.main.run(until: Date.now.addingTimeInterval(0.1)) }
          let rep = try #require(
            NSBitmapImageRep(
              bitmapDataPlanes: nil, pixelsWide: Int(size.width * scale),
              pixelsHigh: Int(size.height * scale), bitsPerSample: 8, samplesPerPixel: 4,
              hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0,
              bitsPerPixel: 0))
          rep.size = size
          container.cacheDisplay(in: container.bounds, to: rep)
          window.orderOut(nil)
          try #require(rep.representation(using: .png, properties: [:]))
            .write(to: URL(filePath: "\(path).png"))
          // 左上角 56 × 56 pt（含背景 16 pt）放大成 448 × 448，不插值
          let cg = try #require(rep.cgImage)
          let crop = try #require(
            cg.cropping(
              to: CGRect(x: 8 * scale, y: 8 * scale, width: 56 * scale, height: 56 * scale)))
          let zoom = try #require(
            CGContext(
              data: nil, width: 448, height: 448, bitsPerComponent: 8, bytesPerRow: 0,
              space: CGColorSpaceCreateDeviceRGB(),
              bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
          zoom.interpolationQuality = .none
          zoom.draw(crop, in: CGRect(x: 0, y: 0, width: 448, height: 448))
          let zoomed = try #require(zoom.makeImage())
          try #require(
            NSBitmapImageRep(cgImage: zoomed).representation(using: .png, properties: [:])
          )
          .write(to: URL(filePath: "\(path)-corner.png"))
        }
      }
    }
  }

  /// 程序坞预览（第九族第 2 批）：面板（程序坞在下面 / 左边、窗口多到要滚、没有屏幕录制授权、长标题），浅深各一份；
  /// 设置 › 程序坞预览（私有接口都在 / 缺几个）。图以 dock-preview- 开头（设置页是 settings-dock-preview-）。悬停的样子
  /// （浅灰底、抬起、✕）是视图自己的状态，屏外摆不出来，看真机
  @Test(.enabled(if: directory != nil)) func dockPreview() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    // /Applications/Safari.app 是链接，直接取图标会带替身的小箭头
    let icon = NSWorkspace.shared.icon(
      forFile: URL(filePath: "/Applications/Safari.app").resolvingSymlinksInPath().path)
    /// 假的窗口画面：浅色底、一条标题栏、几块内容
    func shot(_ size: CGSize, tint: NSColor) throws -> CGImage {
      let width = Int(size.width) * 2
      let height = Int(size.height) * 2
      let context = try #require(
        CGContext(
          data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: 0,
          space: CGColorSpaceCreateDeviceRGB(),
          bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue))
      context.setFillColor(NSColor(white: 0.97, alpha: 1).cgColor)
      context.fill(CGRect(x: 0, y: 0, width: width, height: height))
      context.setFillColor(NSColor(white: 0.88, alpha: 1).cgColor)
      context.fill(CGRect(x: 0, y: height - 28, width: width, height: 28))
      context.setFillColor(tint.cgColor)
      context.fill(CGRect(x: 24, y: height - 120, width: width / 2, height: 40))
      context.setFillColor(NSColor(white: 0.8, alpha: 1).cgColor)
      for row in 0..<4 {
        context.fill(CGRect(x: 24, y: height - 170 - row * 30, width: width * 2 / 3, height: 12))
      }
      return try #require(context.makeImage())
    }
    func model(
      _ windows: [DockWindow], edge: DockPreviewLayout.Edge = .bottom, along: CGFloat = 1400,
      thumbnails: Bool = true, imaged: Set<CGWindowID>? = nil, hovered: CGWindowID? = nil,
      label: String = ""
    ) throws -> DockPreviewModel {
      let model = DockPreviewModel()
      model.appName = "Safari"
      model.appIcon = icon
      model.edge = edge
      model.showsThumbnails = thumbnails
      model.plan = DockPreviewLayout.plan(
        windows.map(\.size), edge: edge, along: along, across: 860, compact: !thumbnails,
        minimumWidth: label.isEmpty ? 0 : DockPreviewLayout.labelWidth(label))
      model.windows = Array(windows.prefix(model.plan.thumbs.count))
      model.closable = Set(windows.filter { $0.state != .elsewhere }.map(\.id))
      model.hovered = hovered
      if thumbnails {
        let tints: [NSColor] = [.systemBlue, .systemPink, .systemGreen, .systemOrange]
        for (index, window) in model.windows.enumerated() where imaged?.contains(window.id) ?? true
        {
          model.images[window.id] = try shot(window.size, tint: tints[index % tints.count])
        }
      }
      return model
    }
    let three = [
      DockWindow(id: 11, title: "起始页", state: .shown, size: CGSize(width: 1440, height: 900)),
      DockWindow(
        id: 12, title: "kitty-tools · GitHub", state: .elsewhere,
        size: CGSize(width: 1280, height: 800)),
      DockWindow(
        id: 13, title: "Apple 开发者文档：ScreenCaptureKit 与窗口截图的最佳做法", state: .minimized,
        size: CGSize(width: 1000, height: 1000)),
    ]
    func render(_ model: DockPreviewModel, _ name: String, dark: Bool) throws {
      try snapshot(
        DockPreviewView(model: model), size: model.plan.panel, dark: dark,
        to: "\(out)/dock-preview-\(name)\(dark ? "-dark" : "").png")
    }
    for dark in [false, true] {
      // 第一扇悬停着（浅灰底、抬起、✕），第二扇在别的桌面、还没截到图（图标位）
      try render(model(three, imaged: [11, 13], hovered: 11), "bottom", dark: dark)
      try render(model(three, edge: .left, along: 800, hovered: 13), "left", dark: dark)
      try render(model(three, thumbnails: false), "no-recording", dark: dark)
      // 停在程序坞右边最小化的那一格上：只有那一扇，至少和程序坞写着窗口名的提示一样宽（2026-12-09）
      try render(
        model(
          [
            DockWindow(
              id: 21, title: "起始页", state: .minimized, size: CGSize(width: 1710, height: 992))
          ], hovered: 21, label: "起始页"), "minimized", dark: dark)
    }
    let many = (1...14).map {
      DockWindow(
        id: CGWindowID(100 + $0), title: "文稿 \($0)", state: $0 == 14 ? .hidden : .shown,
        size: CGSize(width: 1200, height: 800))
    }
    // 窗口多到一排放不下：缩到最小再换行
    try render(model(many, along: 1100), "crowded", dark: false)
    try render(
      model([
        DockWindow(id: 1, title: "", state: .elsewhere, size: CGSize(width: 900, height: 2000))
      ]), "single-untitled", dark: false)

    // 窗口切换器（2026-12-14）：几个 App 的窗口一起，选中第二张；有一张还没截到（图标位）、一张最小化、一张在别的桌面；
    // 窗口多时换行；没有屏幕录制授权时只有图标位和标题
    let finder = NSWorkspace.shared.icon(forFile: "/System/Library/CoreServices/Finder.app")
    func switcher(
      _ windows: [(DockWindow, pid_t, String)], selected: Int = 1, thumbnails: Bool = true,
      imaged: Set<CGWindowID>? = nil
    ) throws -> WindowSwitcherModel {
      let model = WindowSwitcherModel()
      model.entries = windows.map { .init(window: $0.0, pid: $0.1, appName: $0.2) }
      model.icons = [
        1: icon, 2: finder,
        3: NSWorkspace.shared.icon(forFile: "/System/Applications/Calculator.app"),
      ]
      model.selected = selected
      model.showsThumbnails = thumbnails
      model.plan = DockPreviewLayout.plan(
        windows.map(\.0.size), edge: .bottom, along: 1512 * WindowSwitcher.widthShare,
        across: 900 * WindowSwitcher.heightShare, compact: !thumbnails)
      model.closable = Set(windows.filter { $0.0.state == .shown }.map(\.0.id))
      if thumbnails {
        let tints: [NSColor] = [.systemBlue, .systemPink, .systemGreen, .systemOrange]
        for (index, entry) in model.entries.enumerated() where imaged?.contains(entry.id) ?? true {
          model.images[entry.id] = try shot(entry.window.size, tint: tints[index % tints.count])
        }
      }
      return model
    }
    let mixed: [(DockWindow, pid_t, String)] = [
      (three[0], 1, "Safari"),
      (
        DockWindow(id: 31, title: "下载", state: .shown, size: CGSize(width: 900, height: 600)), 2,
        "访达"
      ),
      (three[1], 1, "Safari"),
      (three[2], 1, "Safari"),
      (
        DockWindow(id: 32, title: "文稿", state: .hidden, size: CGSize(width: 800, height: 1000)), 2,
        "访达"
      ),
    ]
    for dark in [false, true] {
      let model = try switcher(mixed, imaged: [11, 31, 13, 32])
      try snapshot(
        WindowSwitcherView(model: model), size: model.plan.panel, dark: dark,
        to: "\(out)/dock-preview-switcher\(dark ? "-dark" : "").png")
    }
    let crowd = try switcher(many.map { ($0, 1, "Safari") }, selected: 9)
    try snapshot(
      WindowSwitcherView(model: crowd), size: crowd.plan.panel, dark: false,
      to: "\(out)/dock-preview-switcher-crowded.png")
    let bare = try switcher(mixed, thumbnails: false)
    try snapshot(
      WindowSwitcherView(model: bare), size: bare.plan.panel, dark: false,
      to: "\(out)/dock-preview-switcher-no-recording.png")
    // 2026-12-15 加强第 1 批：「小」和「大」两档；列了一个没有窗口的 App（排在最后、图标位、角标「没有窗口」）
    let withApp =
      mixed + [
        (
          DockWindow(
            id: WindowSwitcher.placeholderID(3), title: "", state: .windowless,
            size: WindowSwitcher.placeholderSize), 3, "计算器"
        )
      ]
    for size in [SwitcherOptions.Size.small, .large] {
      let model = try switcher(withApp, imaged: [11, 31, 13, 32])
      model.plan = WindowSwitcher.plan(
        withApp.map(\.0.size), size: size, along: 1512 * WindowSwitcher.widthShare,
        across: 900 * WindowSwitcher.heightShare, compact: false)
      model.images[WindowSwitcher.placeholderID(3)] = nil
      try snapshot(
        WindowSwitcherView(model: model), size: model.plan.panel, dark: false,
        to: "\(out)/dock-preview-switcher-\(size.rawValue).png")
    }
    // 第 2 批：App 图标（合成一格，Safari 那一格写 3；选中访达）、每扇一个的 App 图标（中）、标题列表（浅深）、
    // 缩略图不写标题不带角标
    let along = 1512 * WindowSwitcher.widthShare
    let across = 900 * WindowSwitcher.heightShare
    for (merges, suffix) in [(true, ""), (false, "-each")] {
      for dark in [false, true] where !merges || !dark || suffix.isEmpty {
        let model = try switcher(withApp)
        model.look = .icons
        model.images = [:]
        if merges {
          let merged = WindowSwitcher.merged(model.entries)
          model.entries = merged.cells
          model.counts = merged.members.compactMapValues { $0.count > 1 ? $0.count : nil }
        }
        model.plan = WindowSwitcher.iconPlan(
          count: model.entries.count, size: merges ? .auto : .medium, along: along, across: across)
        try snapshot(
          WindowSwitcherView(model: model), size: model.plan.panel, dark: dark,
          to: "\(out)/dock-preview-switcher-icons\(suffix)\(dark ? "-dark" : "").png")
      }
    }
    for dark in [false, true] {
      let model = try switcher(withApp + many.prefix(6).map { ($0, 1, "Safari") })
      model.look = .titles
      model.images = [:]
      model.plan = WindowSwitcher.titlePlan(
        count: model.entries.count, size: .auto, along: along, across: across)
      try snapshot(
        WindowSwitcherView(model: model), size: model.plan.panel, dark: dark,
        to: "\(out)/dock-preview-switcher-titles\(dark ? "-dark" : "").png")
    }
    // 第 3 批：搜着（顶上那一行换成搜索框，只剩对上的），和一个都没对上
    for (query, suffix) in [("下载", "-search"), ("xyzzy", "-search-empty")] {
      let model = try switcher(mixed, imaged: [11, 31, 13, 32])
      model.query = query
      model.entries = WindowSwitcher.searched(model.entries, query: query)
      model.selected = 0
      var plan = WindowSwitcher.plan(
        model.entries.map(\.window.size), size: .auto, along: along, across: across, compact: false)
      plan.panel.width = max(plan.panel.width, WindowSwitcher.searchWidth)
      if model.entries.isEmpty { plan.panel.height += WindowSwitcher.emptyHeight }
      model.plan = plan
      try snapshot(
        WindowSwitcherView(model: model), size: plan.panel, dark: false,
        to: "\(out)/dock-preview-switcher\(suffix).png")
    }
    let plain = try switcher(mixed, imaged: [11, 31, 13, 32])
    plain.showsTitles = false
    plain.showsBadges = false
    plain.plan = WindowSwitcher.plan(
      mixed.map(\.0.size), size: .auto, along: along, across: across, compact: false, titled: false)
    try snapshot(
      WindowSwitcherView(model: plain), size: plain.plan.panel, dark: false,
      to: "\(out)/dock-preview-switcher-plain.png")
    // 「外观与窗口」子页：默认的样子（浅深），和改过几项的（保持开着、按 App 分组、别的屏幕不列、最小化和隐藏的不列、名单里两个 App）
    let switcherSuite = "kitty-snapshot-switcher"
    let switcherPrefs = try #require(UserDefaults(suiteName: switcherSuite))
    switcherPrefs.removePersistentDomain(forName: switcherSuite)
    defer { switcherPrefs.removePersistentDomain(forName: switcherSuite) }
    // 插件添加着画（没添加时整页是灰的，看不清演示和缩略图）
    switcherPrefs.set(true, forKey: Feature.dockPreview.prefsKey)
    for dark in [false, true] {
      try snapshot(
        NavigationStack { WindowSwitcherPage(fixedExcluded: []) }.settingsDefaults(switcherPrefs),
        size: NSSize(width: 640, height: 1180), dark: dark,
        to: "\(out)/settings-dock-preview-switcher\(dark ? "-dark" : "").png")
    }
    switcherPrefs.set("stay", forKey: Prefs.dockPreviewSwitcherRelease)
    switcherPrefs.set("app", forKey: Prefs.dockPreviewSwitcherOrder)
    switcherPrefs.set(false, forKey: Prefs.dockPreviewSwitcherScreens)
    switcherPrefs.set("hide", forKey: Prefs.dockPreviewSwitcherTucked)
    switcherPrefs.set("icons", forKey: Prefs.dockPreviewSwitcherLook)
    switcherPrefs.set(true, forKey: Prefs.dockPreviewSwitcherMerges)
    switcherPrefs.set(100, forKey: Prefs.dockPreviewSwitcherDelay)
    try snapshot(
      NavigationStack {
        WindowSwitcherPage(fixedExcluded: ["com.apple.Safari", "com.apple.finder"])
      }.settingsDefaults(switcherPrefs),
      size: NSSize(width: 640, height: 1240), dark: false,
      to: "\(out)/settings-dock-preview-switcher-custom.png")

    let navigation = SettingsNavigation(defaults: nil)  // 换页不写用户的偏好
    navigation.page = .dockPreview
    for (missing, suffix) in [
      ([String](), ""), (["CGSCopySpacesForWindows", "SLPSPostEventRecordTo"], "-missing"),
    ] {
      for dark in [false, true] where suffix.isEmpty || !dark {
        try snapshot(
          SettingsRoot(navigation: navigation) { _ in
            AnyView(DockPreviewTab(missing: missing).environment(HotKeyCenter()))
          } onboarding: {
            AnyView(EmptyView())
          },
          size: NSSize(width: 780, height: 760), dark: dark,
          to: "\(out)/settings-dock-preview\(suffix)\(dark ? "-dark" : "").png")
      }
    }
  }

  /// 晾衣绳（第十族第 1 批，2026-10-26 拍板 D1）：挂 1 / 4 / 8 张（有一张是长截图那种细长的），
  /// 浅深各一张；另出一张刘海屏的（中间让得更宽）。图是真写进临时目录的缩略图（和历史窗口同一份缓存）
  @Test(.enabled(if: directory != nil)) func clothesline() async throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    let root = FileManager.default.temporaryDirectory.appending(path: "kitty-clothesline-shots")
    try? FileManager.default.removeItem(at: root)
    defer {
      try? FileManager.default.removeItem(at: root)
      ShotThumbnails.shared.clear()
    }
    let history = try ShotHistory(
      db: Database(path: ":memory:"), directory: root.appending(path: "shots"))
    // 八张：几种常见比例 + 一张细长的长截图
    let sizes = [
      CGSize(width: 1600, height: 1000), CGSize(width: 1200, height: 1200),
      CGSize(width: 2400, height: 900), CGSize(width: 1000, height: 1400),
      CGSize(width: 1600, height: 1000), CGSize(width: 900, height: 1600),
      CGSize(width: 1400, height: 1000), CGSize(width: 1200, height: 7000),
    ]
    let tints: [NSColor] = [
      .systemBlue, .systemPink, .systemGreen, .systemOrange, .systemPurple, .systemTeal,
      .systemIndigo, .systemBrown,
    ]
    var items: [ShotHistory.Item] = []
    for (index, size) in sizes.enumerated() {
      let id = UUID()
      let thumb = try Self.swatch(size: size, tint: tints[index])
      let png = try #require(await ScreenshotOutput.png(thumb, scale: 1))
      try png.write(to: history.thumbnailURL(for: id))
      items.append(
        ShotHistory.Item(
          id: id, kind: index == 7 ? .scroll : .shot,
          createdAt: Date.now.addingTimeInterval(-Double(index) * 60), pixelSize: size, scale: 2,
          source: "Safari", bytes: png.count))
    }
    history.seed(items)
    // 缩略图在主线程外读、读好才画（ShotThumbnail）：先读进缓存，屏外渲染的第一帧就有图
    for item in items { _ = await ShotThumbnails.shared.image(for: item, in: history) }
    let width: CGFloat = 1512
    let size = NSSize(width: width, height: ClotheslineLayout.panelHeight(width: width))
    // 绳子的物理跑到静止再出图（真用的时候是 display link 一帧帧跑）
    let line = Clothesline(history: history)
    let model = line.model
    func stage(_ ids: [UUID], notch: CGRect?, reduced: Bool = false) {
      line.reducesMotion = { reduced }
      model.setPegged(ids)
      line.layout(width: width, gap: ClotheslineLayout.gap(notch: notch))
      line.settleNow()
    }
    for (count, notch) in [
      (0, CGRect?.none), (1, nil), (4, nil), (8, nil),
      (8, CGRect(x: 0, y: 0, width: 260, height: 38)),
    ] {
      stage(items.prefix(count).map(\.id), notch: notch)
      let name = notch == nil ? "clothesline-\(count)" : "clothesline-notch"
      for dark in [false, true] where notch == nil || !dark {
        try snapshot(
          ClotheslineView(model: model), size: size, dark: dark,
          to: "\(out)/\(name)\(dark ? "-dark" : "").png")
      }
    }
    // 悬停在中间那张上：右上角出图钉和 ✕；长截图那张的左下角有角标
    stage(items.prefix(4).map(\.id) + [items[7].id], notch: nil)
    model.hovered = items[2].id
    for dark in [false, true] {
      try snapshot(
        ClotheslineView(model: model), size: size, dark: dark,
        to: "\(out)/clothesline-hover\(dark ? "-dark" : "").png")
    }
    model.hovered = nil
    // 固定住的那张（第 3 批）：排到最左、夹子深灰
    stage(items.prefix(4).map(\.id), notch: nil)
    line.keep(items[3].id, true)
    line.layout(width: width, gap: ClotheslineLayout.gap(notch: nil))
    line.settleNow()
    try snapshot(
      ClotheslineView(model: model), size: size, dark: false,
      to: "\(out)/clothesline-kept.png")
    // 悬停在固定的那张上：图钉是实心的
    model.hovered = items[3].id
    try snapshot(
      ClotheslineView(model: model), size: size, dark: false,
      to: "\(out)/clothesline-kept-hover.png")
    model.hovered = nil
    line.keep(items[3].id, false)
    // 减弱动态效果：不跑物理，卡片在静止位置上、绳子是静止的悬链线
    stage(items.prefix(4).map(\.id), notch: nil, reduced: true)
    try snapshot(
      ClotheslineView(model: model), size: size, dark: false,
      to: "\(out)/clothesline-reduced.png")
  }

  /// 一块带渐变的色块，当缩略图用
  private static func swatch(size: CGSize, tint: NSColor) throws -> CGImage {
    let width = max(Int(size.width) / 8, 8)
    let height = max(Int(size.height) / 8, 8)
    let context = try #require(
      CGContext(
        data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: 0,
        space: CGColorSpaceCreateDeviceRGB(),
        bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue))
    context.setFillColor(tint.withAlphaComponent(0.85).cgColor)
    context.fill(CGRect(x: 0, y: 0, width: width, height: height))
    context.setFillColor(NSColor(white: 1, alpha: 0.85).cgColor)
    context.fill(CGRect(x: 0, y: height * 3 / 4, width: width, height: height / 4))
    context.setFillColor(NSColor(white: 0, alpha: 0.25).cgColor)
    for row in 0..<4 {
      context.fill(
        CGRect(x: width / 10, y: height / 2 - row * height / 8, width: width * 2 / 3, height: 4))
    }
    return try #require(context.makeImage())
  }

  /// 自己设快捷键（2026-12-24，PLAN §10「自己设快捷键」）：启动器 ⌘K 里那一项、录制页（正录着、和别的撞了）、快捷键页「自己加的」
  /// （有几条 / 一条都没有）。几秒，图都以 custom-hotkeys- 开头：
  ///   -only-testing:'KittyToolsTests/SnapshotProbeTests/customHotKeys()'
  /// 设过的键从参数域给，不写偏好；录制页真的开始录，停下时会重新注册热键：各动作的键都从参数域清空，一个都不会真注册
  @Test(.enabled(if: directory != nil)) func customHotKeys() async throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    let saved = UserDefaults.standard.volatileDomain(forName: UserDefaults.argumentDomain)
    defer { UserDefaults.standard.setVolatileDomain(saved, forName: UserDefaults.argumentDomain) }
    let key = { (code: Int) in HotKey(keyCode: code, modifiers: controlKey | optionKey) }
    let keys = [
      "app:com.apple.calculator": key(kVK_ANSI_1), "app:com.example.gone": key(kVK_ANSI_2),
      "web:google": key(kVK_ANSI_3), "action:pause-clipboard": key(kVK_ANSI_4),
      "action:statusScreen:back": key(kVK_ANSI_5), "system:lock": key(kVK_ANSI_6),
    ]
    func store(_ keys: [String: HotKey]) {
      var domain = saved
      for action in HotKeyAction.allCases { domain["hotkey." + action.rawValue] = Data() }
      domain[Prefs.launcherCommandHotKeys] = LauncherModel.text(of: keys)
      UserDefaults.standard.setVolatileDomain(domain, forName: UserDefaults.argumentDomain)
    }
    store(keys)
    let center = HotKeyCenter()
    center.knowsCommand = { $0 != "app:com.example.gone" }
    let model = LauncherModel(
      usage: try LauncherUsage(db: Database(path: ":memory:")),
      apps: [AppCatalog.item(path: "/System/Applications/Calculator.app")])
    model.engines = { [] }
    model.hotKeys = center
    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      let shoot = { (name: String, note: HotKeyNote?) in
        // 录制页一出来就开始录、清掉提示：撞了键的那句画出来以后再摆
        try self.snapshot(
          LauncherPanelView(model: model),
          size: NSSize(width: 720, height: LauncherPanelView.height(for: model)), dark: dark,
          to: "\(out)/custom-hotkeys-\(name)\(suffix).png"
        ) { _ in if let note { model.hotKeyNote = note } }
      }
      model.query = "计算器"
      if model.results.isEmpty { model.query = "Calculator" }
      let app = try #require(model.results.first { $0.kind == .app })
      model.toggleActions()
      model.actionQuery = "快捷键"
      try shoot("menu", nil)
      model.showsActions = false
      model.editHotKey(app, try #require(model.hotKeyTarget(of: app)))
      try shoot("record", nil)
      model.closeHotKeyEdit()
      model.editHotKey(app, try #require(model.hotKeyTarget(of: app)))
      try shoot("conflict", HotKeyNote(text: "和「划词翻译」重复") {})
      model.closeHotKeyEdit()
      try snapshot(
        HotkeysTab(center: center, startKind: .general), size: NSSize(width: 590, height: 760),
        dark: dark, to: "\(out)/custom-hotkeys-page\(suffix).png")
    }
    #expect(center.recording == nil)
    store([:])
    try snapshot(
      HotkeysTab(center: center, startKind: .general), size: NSSize(width: 590, height: 420),
      dark: false, to: "\(out)/custom-hotkeys-empty.png")
  }

  /// 启动器的脚本命令（2026-11-07，PLAN §10「脚本命令」）。单独一个测试函数，几秒，图都以 launcher-scripts 开头：
  ///   -only-testing:'KittyToolsTests/SnapshotProbeTests/launcherScripts()'
  /// 出：搜到的几条脚本（emoji / SF 符号 / 默认色块的图标，浅深）、写了 confirm 的上了膛、下载来的脚本先看全文那一页（浅深）、
  /// 参数没填的提示行、列表脚本的结果、全文输出那一页（浅深）
  @Test(.enabled(if: directory != nil)) func launcherScripts() async throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    func script(
      _ title: String, _ keyword: String, _ icon: ScriptCommand.Icon?, summary: String? = nil,
      confirm: String? = nil, downloaded: Bool = false
    ) -> ScriptCommand {
      var script = ScriptCommand(
        path: "/Users/me/脚本/\(keyword).sh", title: title, interpreter: ["/bin/zsh"])
      script.keyword = keyword
      script.icon = icon
      script.summary = summary
      script.package = "示例"
      script.confirmation = confirm
      script.isDownloaded = downloaded
      return script
    }
    let scripts = [
      script("Unix 时间戳", "time", .emoji("⏱\u{FE0F}"), summary: "时间戳和日期互转"),
      script("切换深色模式", "dark", .symbol("circle.lefthalf.filled")),
      script("清空下载文件夹", "cleandl", nil, confirm: "再按 ↩ 清空下载文件夹，不能撤销"),
      script("记到 flomo", "fl", nil, summary: "把一句话发到 flomo", downloaded: true),
    ]
    var weather = script("天气", "tq", .emoji("⛅"))
    weather.arguments = [.init(placeholder: "城市")]
    var base64 = script("Base64 编码 & 解码", "b64", .symbol("arrow.left.arrow.right.square"))
    base64.mode = .list
    var json = script("JSON 格式化", "json", .symbol("curlybraces"))
    json.mode = .full
    json.arguments = [.init(placeholder: "JSON", isOptional: true)]
    // 全文输出带终端颜色、边跑边显示（第三轮 A1 A2）：先交一截、停在那儿等截完「正在运行」那张
    var upgrade = script("更新 Homebrew", "up", .emoji("🍺"))
    upgrade.mode = .full
    // 列表结果写了 url / path、每条自己的图标（第三轮 B1 B2）
    var pulls = script("我的 PR", "pr", .symbol("arrow.triangle.pull"))
    pulls.mode = .list
    // 下拉参数（第三轮 C1）
    var output = script("切换声音输出", "out", .symbol("speaker.wave.2.fill"))
    output.arguments = [
      .init(
        placeholder: "设备",
        options: [
          .init(title: "AirPods Pro", value: "airpods"),
          .init(title: "Studio Display", value: "display"),
          .init(title: "MacBook 扬声器", value: "builtin"),
        ])
    ]
    let all = scripts + [weather, base64, json, upgrade, pulls, output]
    let model = LauncherModel(usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [])
    model.engines = { [] }
    model.boundHotKey = { $0.defaultHotKey }
    model.scripts = { all }
    let brew = [
      "\u{1B}[1;34m==>\u{1B}[0m \u{1B}[1mUpgrading 3 outdated packages:\u{1B}[0m",
      "node 22.1.0 -> 22.2.0", "\u{1B}[32m✔\u{1B}[0m ripgrep 14.1.1 已是最新",
      "\u{1B}[31mError:\u{1B}[0m python@3.13: 下载超时，重试中…",
      "\u{1B}[33mWarning:\u{1B}[0m \u{1B}[4m3 个旧版本\u{1B}[24m可以清理 \u{1B}[90m(brew cleanup)\u{1B}[0m",
    ]
    var hold: CheckedContinuation<Void, Never>?
    model.runScript = { script, _, live in
      switch script.mode {
      case .list where script.keyword == "pr":
        return .init(
          end: .finished(0),
          output: """
            {"items": [
              {"title": "修好截图翻译的小字", "subtitle": "kitty-tools #12 · 2 小时前", "url": "https://github.com/a/b/pull/12", "icon": "🟢"},
              {"title": "启动台捏合跟手", "subtitle": "kitty-tools #9 · 已合并", "url": "https://github.com/a/b/pull/9", "icon": "🟣"},
              {"title": "网速指示器", "subtitle": "kitty-clear #8 · 草稿", "url": "https://github.com/a/c/pull/8", "icon": "⚪️"},
              {"title": "发版说明.md", "subtitle": "~/Desktop", "path": "/System/Applications/Calculator.app"}
            ]}
            """)
      case .list: return .init(end: .finished(0), output: "YUdrPQ==\t编码\nhi\t解码\n")
      case .full where script.keyword == "up":
        live?(brew.prefix(4).joined(separator: "\n") + "\n")
        await withCheckedContinuation { hold = $0 }
        return .init(end: .finished(0), output: brew.joined(separator: "\n") + "\n")
      case .full:
        return .init(
          end: .finished(0),
          output:
            "{\n  \"name\": \"Kitty Tools\",\n  \"version\": \"0.8.0\",\n  \"features\": [\"启动器\", \"剪贴板\"]\n}\n"
        )
      default: return .init(end: .finished(0))
      }
    }
    model.readScript = { _ in
      let text = """
        #!/bin/zsh
        # @kitty.title 记到 flomo
        # @kitty.keyword fl
        # @kitty.argument1 想记的话
        # 把下面这行换成你自己的 API 地址（flomo › 设置 › API）
        api="https://flomoapp.com/iwh/xxxx/yyyy/"
        curl -sS -X POST "$api" -H 'Content-Type: application/json' \\
          -d "$(jq -n --arg c "$1" '{content: $c}')"
        """
      return ScriptReading(Data(text.utf8))
    }
    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      model.query = "示例"
      try snapshot(
        LauncherPanelView(model: model),
        size: NSSize(width: 720, height: LauncherPanelView.height(for: model)), dark: dark,
        to: "\(out)/launcher-scripts\(suffix).png")
      model.query = "cleandl"
      if let item = model.results.first { model.execute(item) }
      try snapshot(
        LauncherPanelView(model: model),
        size: NSSize(width: 720, height: LauncherPanelView.height(for: model)), dark: dark,
        to: "\(out)/launcher-scripts-armed\(suffix).png")
      model.query = "fl"
      model.reviewDwell = .zero
      if let item = model.results.first { model.execute(item) }
      for _ in 0..<40 where model.review?.isSettled != true { await Task.yield() }
      try snapshot(
        LauncherPanelView(model: model),
        size: NSSize(width: 720, height: LauncherPanelView.height(for: model)), dark: dark,
        to: "\(out)/launcher-scripts-review\(suffix).png")
      model.cancelReview()
      model.query = "tq "
      try snapshot(
        LauncherPanelView(model: model),
        size: NSSize(width: 720, height: LauncherPanelView.height(for: model)), dark: dark,
        to: "\(out)/launcher-scripts-argument\(suffix).png")
      model.query = "b64 aGk="
      await model.listRun()
      try snapshot(
        LauncherPanelView(model: model),
        size: NSSize(width: 720, height: LauncherPanelView.height(for: model)), dark: dark,
        to: "\(out)/launcher-scripts-list\(suffix).png")
      model.query = "pr "
      await model.listRun()
      try snapshot(
        LauncherPanelView(model: model),
        size: NSSize(width: 720, height: LauncherPanelView.height(for: model)), dark: dark,
        to: "\(out)/launcher-scripts-links\(suffix).png")
      model.query = "out "
      try snapshot(
        LauncherPanelView(model: model),
        size: NSSize(width: 720, height: LauncherPanelView.height(for: model)), dark: dark,
        to: "\(out)/launcher-scripts-choices\(suffix).png")
      // 新建脚本的小表单（第三轮 D2）
      try snapshot(
        NewScriptSheet(created: { _, _ in }, cancel: {}), size: NSSize(width: 420, height: 330),
        dark: dark, to: "\(out)/launcher-scripts-new\(suffix).png")
      model.query = "json "
      if let item = model.results.first { model.execute(item) }
      await model.scriptRun(json.path)
      try snapshot(
        LauncherPanelView(model: model),
        size: NSSize(width: 720, height: LauncherPanelView.height(for: model)), dark: dark,
        to: "\(out)/launcher-scripts-output\(suffix).png")
      model.closeOutput()
      model.query = "up"
      if let item = model.results.first { model.execute(item) }
      for _ in 0..<40 where hold == nil { await Task.yield() }
      try snapshot(
        LauncherPanelView(model: model),
        size: NSSize(width: 720, height: LauncherPanelView.height(for: model)), dark: dark,
        to: "\(out)/launcher-scripts-running\(suffix).png")
      hold?.resume()
      hold = nil
      await model.scriptRun(upgrade.path)
      try snapshot(
        LauncherPanelView(model: model),
        size: NSSize(width: 720, height: LauncherPanelView.height(for: model)), dark: dark,
        to: "\(out)/launcher-scripts-colors\(suffix).png")
      model.closeOutput()
      // 脚本行的 ⌘K（第二轮 D1）
      model.query = "tq"
      model.toggleActions()
      try snapshot(
        LauncherPanelView(model: model),
        size: NSSize(width: 720, height: LauncherPanelView.height(for: model)), dark: dark,
        to: "\(out)/launcher-scripts-actions\(suffix).png")
      model.toggleActions()
    }
    // 设置 › 启动器「脚本命令」「命令」两节、推进去的「命令和别名」表（改过别名的 kill → k、和网页搜索撞了的 g、关掉的端口）
    // 和「怎么写脚本」；一个读不成的脚本；偏好用临时的域（不碰宿主 App 的）
    let suite = TestDefaults.name("kitty-snapshot-scripts")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    var settings = LauncherCommands.Settings(
      aliases: ["builtin:kill": "k", LauncherCommands.scriptID(json): "g"], off: ["builtin:port"])
    settings.set(false, for: LauncherCommands.scriptID(scripts[2]))
    defaults.set(settings.aliasesText, forKey: Prefs.launcherCommandAliases)
    defaults.set(settings.offText, forKey: Prefs.launcherCommandsOff)
    defaults.set(true, forKey: Prefs.launcherScripts)
    defaults.set(
      SearchEngineDetail.encode(WebSearch.defaults), forKey: Prefs.launcherWebSearchEngines)
    var bundled = script("UUID 生成器", "uuid", .emoji("🆔"))
    bundled.isBundled = true
    let library = ScriptLibrary(
      scripts: [bundled] + all,
      problems: [.init(path: "/Users/me/脚本/backup.py", problem: .noShebang)])
    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      try snapshot(
        Form { ScriptsSection(library: library) }.formStyle(.grouped).settingsDefaults(defaults),
        size: NSSize(width: 590, height: 720), dark: dark,
        to: "\(out)/settings-launcher-scripts\(suffix).png")
      // 快捷键那一列（第三轮 D1）：给一个没注册过的热键中心，录制框画出来、不碰真热键
      try snapshot(
        NavigationStack { LauncherCommandsPage(library: library) }.settingsDefaults(defaults)
          .environment(HotKeyCenter()),
        size: NSSize(width: 590, height: 2420), dark: dark,
        to: "\(out)/settings-launcher-commands\(suffix).png")
      // 一个自己的脚本都没有：两处的空状态
      let empty = ScriptLibrary(scripts: [bundled])
      try snapshot(
        Form { ScriptsSection(library: empty) }.formStyle(.grouped).settingsDefaults(defaults),
        size: NSSize(width: 590, height: 720), dark: dark,
        to: "\(out)/settings-launcher-scripts-empty\(suffix).png")
      try snapshot(
        NavigationStack { LauncherCommandsPage(library: empty) }.settingsDefaults(defaults),
        size: NSSize(width: 590, height: 560), dark: dark,
        to: "\(out)/settings-launcher-commands-empty\(suffix).png")
      // 启动器 ⌘K「改别名…」推进来：只列那一条
      let navigation = SettingsNavigation(defaults: nil)
      navigation.focusedCommand = LauncherCommands.scriptID(weather)
      try snapshot(
        NavigationStack { LauncherCommandsPage(library: library) }.settingsDefaults(defaults)
          .environment(navigation),
        size: NSSize(width: 590, height: 420), dark: dark,
        to: "\(out)/settings-launcher-commands-focused\(suffix).png")
      try snapshot(
        NavigationStack { ScriptGuidePage(library: library) }.settingsDefaults(defaults),
        size: NSSize(width: 590, height: 2050), dark: dark,
        to: "\(out)/settings-launcher-script-guide\(suffix).png")
    }
  }

  /// 应用别名页（多个别名、长应用名、空列表，浅深）和按别名搜到的原名结果；不扫描本机、不写真实偏好。
  @Test(.enabled(if: directory != nil)) func appAliases() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    let apps = [
      LauncherItem(
        kind: .app, target: "/Applications/WeChat.app", title: "微信", subtitle: "WeChat",
        names: ["微信", "wechat"], appBundleID: "com.tencent.xinWeChat"),
      LauncherItem(
        kind: .app, target: "/Applications/Visual Studio Code.app", title: "Visual Studio Code",
        subtitle: "", names: ["visual studio code"], appBundleID: "com.microsoft.VSCode"),
      LauncherItem(
        kind: .app, target: "/Applications/Safari.app", title: "Safari", subtitle: "",
        names: ["safari"], appBundleID: "com.apple.Safari"),
    ]
    var text = try #require(AppAliases().setting("wx, 聊天", for: apps[0]))
    text = try #require(AppAliases(text: text).setting("code, 编辑器, work code", for: apps[1]))
    let suite = TestDefaults.name("kitty-snapshot-app-aliases")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    defaults.set(text, forKey: Prefs.launcherAppAliases)
    let model = LauncherModel(usage: try LauncherUsage(db: Database(path: ":memory:")), apps: apps)
    model.appAliasesText = { text }
    model.engines = { [] }
    model.boundHotKey = { $0.defaultHotKey }
    model.query = "wx"
    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      try snapshot(
        NavigationStack { AppAliasesPage(apps: apps) }.settingsDefaults(defaults),
        size: NSSize(width: 590, height: 580), dark: dark,
        to: "\(out)/settings-app-aliases\(suffix).png")
      try snapshot(
        NavigationStack { AppAliasesPage(apps: []) }.settingsDefaults(defaults),
        size: NSSize(width: 590, height: 420), dark: dark,
        to: "\(out)/settings-app-aliases-empty\(suffix).png")
      try snapshot(
        LauncherPanelView(model: model),
        size: NSSize(width: 720, height: LauncherPanelView.height(for: model)), dark: dark,
        to: "\(out)/launcher-app-aliases\(suffix).png")
    }
  }

  /// 第五轮体检第 8 批：设置 › 截图 › 高级里新加的两行（窗口截图带阴影、延时截图倒数，图以 settings-screenshot-batch8 开头）；
  /// 启动器里搜到前台 App 的菜单项（假的「预览」菜单，不读真的菜单；图以 launcher-menu-items 开头）。英文截图里假菜单也是英文
  /// （别的 App 的菜单跟系统语言）
  @Test(.enabled(if: directory != nil)) func batch8() async throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    let suite = TestDefaults.name("kitty-snapshot-batch8")
    let prefs = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    prefs.set(10, forKey: Prefs.screenshotDelay)
    let navigation = SettingsNavigation(defaults: nil)
    let english = InterfaceLanguage.isEnglish
    let preview = "/System/Applications/Preview.app"
    func item(_ menu: String, _ path: [String], _ title: String, _ keys: String = "", _ at: [Int])
      -> MenuShortcut
    {
      MenuShortcut(menu: menu, path: path, title: title, keys: keys, location: at)
    }
    let reading = MenuReading(
      shortcuts: english
        ? [
          item("File", [], "Export", "", [1, 9]), item("File", [], "Export as PDF", "", [1, 10]),
          item("File", ["Share"], "Mail", "", [1, 12, 0]),
          item("File", [], "Print", "⌘P", [1, 14]),
          item("View", [], "Hide Toolbar", "⌥⌘T", [3, 2]),
        ]
        : [
          item("文件", [], "导出", "", [1, 9]), item("文件", [], "导出为 PDF", "", [1, 10]),
          item("文件", ["共享"], "邮件", "", [1, 12, 0]), item("文件", [], "打印", "⌘P", [1, 14]),
          item("显示", [], "隐藏工具栏", "⌥⌘T", [3, 2]),
        ])
    let model = LauncherModel(
      usage: try LauncherUsage(db: Database(path: ":memory:")),
      apps: [AppCatalog.item(path: preview, languages: [english ? "en" : "zh-Hans"])])
    model.boundHotKey = { $0.defaultHotKey }
    model.engines = { [] }
    // 「前台 App」是测试宿主自己（只拿它的 pid 当缓存的键），读到的是上面那份假菜单
    let pid = NSRunningApplication.current.processIdentifier
    model.menuApp = { NSRunningApplication.current }
    model.readMenu = { pid, name, path in
      MenuSearch.rows(reading, pid: pid, appName: name, appPath: path)
    }
    model.prepareForShow()
    model.menuRows = (
      pid, .now,
      MenuSearch.rows(reading, pid: pid, appName: english ? "Preview" : "预览", appPath: preview)
    )
    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      navigation.path = []
      try snapshot(
        ScreenshotTab(shots: nil, drawsAdvanced: true).settingsDefaults(prefs)
          .environment(navigation),
        size: NSSize(width: 480, height: 560), dark: dark,
        to: "\(out)/settings-screenshot-batch8\(suffix).png")
      for (name, query) in [
        ("", english ? "export" : "导出"), ("-path", english ? "share mail" : "共享 邮件"),
        ("-keys", english ? "toolbar" : "隐藏工具"),
      ] {
        model.query = query
        try snapshot(
          LauncherPanelView(model: model),
          size: NSSize(width: 720, height: LauncherPanelView.height(for: model)), dark: dark,
          to: "\(out)/launcher-menu-items\(name)\(suffix).png")
      }
    }
  }

  /// 截图自检：把视图里第一个滚动区滚到底（拍页面最底下那几行）
  /// 滚到第一个滚动视图的某处（0 顶、1 底）
  private static func scroll(_ root: NSView, to fraction: CGFloat) {
    func scrollView(in view: NSView) -> NSScrollView? {
      if let scroll = view as? NSScrollView { return scroll }
      return view.subviews.firstNonNil(scrollView(in:))
    }
    guard let scroll = scrollView(in: root), let document = scroll.documentView else { return }
    let range = max(0, document.bounds.height - scroll.contentSize.height)
    document.scroll(NSPoint(x: 0, y: range * fraction))
  }

  private static func scrollToBottom(_ root: NSView) {
    func scrollView(in view: NSView) -> NSScrollView? {
      if let scroll = view as? NSScrollView { return scroll }
      return view.subviews.firstNonNil(scrollView(in:))
    }
    guard let scroll = scrollView(in: root), let document = scroll.documentView else { return }
    document.scroll(NSPoint(x: 0, y: document.bounds.height - scroll.contentSize.height))
  }

  /// 剪贴板 ⌘K「转换 ▸」（第七轮体检 N1）。单独一个测试函数，几秒，图都以 clip-transform- 开头：
  ///   -only-testing:'KittyToolsTests/SnapshotProbeTests/clipboardTransform()'
  /// 出：一条英文选中时的 ⌘K 第一级（「转换」那一行）、进了「转换」的子列表（大写、小写、首字母大写、URL、Base64），一条多行 JSON
  /// 的子列表（滚到底，看得见 JSON 排版 / 压成一行），一条繁体中文的子列表（繁体转简体）；浅深
  @Test(.enabled(if: directory != nil)) func clipboardTransform() async throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    let dir = FileManager.default.temporaryDirectory.appending(path: UUID().uuidString)
    try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: dir) }
    let store = try ClipboardStore(
      db: Database(path: ":memory:"), images: ImageStore(directory: dir))
    let english = "Kitty Tools keeps your clipboard history"
    let json = "{\n  \"name\" : \"kitty\",\n  \"tags\" : [1, 2]\n}"
    let traditional = "會議紀要：週五發布新版本"
    for (text, ago, name, bundle) in [
      (english, 60.0, "Safari", "com.apple.Safari"), (json, 120, "Xcode", "com.apple.dt.Xcode"),
      (traditional, 300, "备忘录", "com.apple.Notes"),
    ] {
      var item = ClipItem(
        kind: .text, sourceName: name, sourceBundleID: bundle,
        copiedAt: Date.now.addingTimeInterval(-ago))
      item.text = text
      store.record(item)
    }
    let model = ClipboardPanelModel(store: store)
    func open(_ text: String, submenu: Bool) -> (ClipboardPanelModel) -> Void {
      { m in
        if let item = m.visibleItems.first(where: { $0.text == text }) { m.select(item) }
        m.showsActions = true
        if submenu,
          let transform = m.actions.first(where: { $0.id == ClipboardPanelModel.transformMenu })
        {
          m.run(transform)
        }
      }
    }
    let states: [(String, (ClipboardPanelModel) -> Void)] = [
      ("actions", open(english, submenu: false)), ("text", open(english, submenu: true)),
      ("json", open(json, submenu: true)), ("chinese", open(traditional, submenu: true)),
    ]
    for dark in [false, true] {
      for (name, configure) in states {
        model.reset()
        model.showsHistory = true
        model.showsSnippets = true
        configure(model)
        try snapshot(
          ClipboardPanelView(model: model),
          size: NSSize(
            width: ClipboardPanelView.width, height: ClipboardPanelView.height(for: model)),
          dark: dark, to: "\(out)/clip-transform-\(name)\(dark ? "-dark" : "").png"
        ) { _ in
          // JSON 那两项在子列表最底下：菜单画出来以后选中最后一行，滚到看得见（选中变了才滚）
          guard name == "json" else { return }
          model.actionSelection = model.filteredActions.count - 1
          RunLoop.main.run(until: .now.addingTimeInterval(0.3))
        }
      }
    }
  }

  /// 剪贴板置顶（issue #88）。单独一个测试函数，几秒，图都以 clip-topped- 开头：
  ///   -only-testing:'KittyToolsTests/SnapshotProbeTests/clipboardTopped()'
  /// 出：两条几天前的置顶在最上面一组「置顶 · 2」（第一条选中、透镜展开），下面是今天的；在置顶那条上开 ⌘K（「取消置顶」）；
  /// 搜一个两边都有的词（置顶的命中仍在最上面一组）；浅深
  @Test(.enabled(if: directory != nil)) func clipboardTopped() async throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    let dir = FileManager.default.temporaryDirectory.appending(path: UUID().uuidString)
    try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: dir) }
    let store = try ClipboardStore(
      db: Database(path: ":memory:"), images: ImageStore(directory: dir))
    let address = "北京市海淀区中关村大街 1 号 3 层"
    let invoice = "发票抬头：某某科技有限公司，税号 91110108MA00000000"
    for (text, ago, name, bundle) in [
      (address, 4 * 86_400.0, "备忘录", "com.apple.Notes"),
      (invoice, 6 * 86_400, "邮件", "com.apple.mail"),
      ("会议纪要第三条：周五前交初稿", 120, "备忘录", "com.apple.Notes"),
      ("https://example.com/report", 600, "Safari", "com.apple.Safari"),
      ("北京的那家店周日不开门", 3_600, "信息", "com.apple.MobileSMS"),
    ] {
      var item = ClipItem(
        kind: .text, sourceName: name, sourceBundleID: bundle,
        copiedAt: Date.now.addingTimeInterval(-ago))
      item.text = text
      store.record(item)
    }
    let id = { (text: String) in store.items.first { $0.text == text }!.id }
    store.toggleTop([id(address)], now: Date.now.addingTimeInterval(-60))
    store.toggleTop([id(invoice)])
    let model = ClipboardPanelModel(store: store)
    let states: [(String, (ClipboardPanelModel) -> Void)] = [
      ("list", { _ in }),
      (
        "actions",
        { m in
          m.select(m.visibleItems[0])
          m.showsActions = true
        }
      ),
      ("search", { m in m.query = "北京" }),
    ]
    for dark in [false, true] {
      for (name, configure) in states {
        model.reset()
        model.showsHistory = true
        model.showsSnippets = true
        configure(model)
        try snapshot(
          ClipboardPanelView(model: model),
          size: NSSize(
            width: ClipboardPanelView.width, height: ClipboardPanelView.height(for: model)),
          dark: dark, to: "\(out)/clip-topped-\(name)\(dark ? "-dark" : "").png")
      }
    }
  }

  /// 剪贴板的卡片样式（issue #88）。单独一个测试函数，十几秒，图都以 clip-shelf- 开头：
  ///   -only-testing:'KittyToolsTests/SnapshotProbeTests/clipboardShelf()'
  /// 出：13 英寸（可见区 1470 宽，面板左右各留 8）一排各类型的卡（文字、代码、JSON、颜色、链接、图片、文件，第一张选中，
  /// 置顶的那张和后面隔一道竖线）；选中第三张；搜索；只看收藏；多选三张；搜不到（空态）；1280 宽；浅深
  @Test(.enabled(if: directory != nil)) func clipboardShelf() async throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    let dir = FileManager.default.temporaryDirectory.appending(path: UUID().uuidString)
    try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: dir) }
    let store = try ClipboardStore(
      db: Database(path: ":memory:"), images: ImageStore(directory: dir))
    func text(_ body: String, ago: Double, _ source: (String, String)) {
      var item = ClipItem(
        kind: .text, sourceName: source.0, sourceBundleID: source.1,
        copiedAt: Date.now.addingTimeInterval(-ago))
      item.text = body
      store.record(item)
    }
    let picture = try Self.windowShot(1600, 1000, lines: ["Lens Bar", "透镜指令条"])
    let png = try #require(
      NSBitmapImageRep(cgImage: picture).representation(using: .png, properties: [:]))
    var image = ClipItem(
      kind: .image, sourceName: "微信", sourceBundleID: "com.tencent.xinWeChat",
      copiedAt: Date.now.addingTimeInterval(-240))
    try png.write(to: store.images.url(for: image.id))
    image.image = .init(
      width: picture.width, height: picture.height, byteCount: png.count,
      sha256: image.id.uuidString)
    var file = ClipItem(
      kind: .file, sourceName: "访达", sourceBundleID: "com.apple.finder",
      copiedAt: Date.now.addingTimeInterval(-900))
    file.filePaths = ["/System/Applications/Notes.app", "/System/Applications/Calculator.app"]
    store.record(file)
    text("北京市海淀区中关村大街 1 号 3 层", ago: 6 * 86_400, ("备忘录", "com.apple.Notes"))
    text(
      "https://developer.apple.com/documentation/appkit", ago: 600, ("Safari", "com.apple.Safari"))
    store.record(image)
    text(
      "{\n  \"name\" : \"kitty\",\n  \"nested\" : {\n    \"ok\" : true\n  },\n  \"tags\" : [1, 2]\n}",
      ago: 180, ("Xcode", "com.apple.dt.Xcode"))
    text("#3478F6", ago: 120, ("Safari", "com.apple.Safari"))
    text(
      "func greet(_ name: String) -> String {\n  \"Hello, \\(name)!\"\n}", ago: 90,
      ("Xcode", "com.apple.dt.Xcode"))
    text(
      "会议纪要第三条：周五前交初稿，周一评审。初稿要包括这次改版的范围、要用户拍板的几项，以及每一批大概多久。",
      ago: 30, ("备忘录", "com.apple.Notes"))
    store.toggleTop([store.items.first { $0.text?.hasPrefix("北京") == true }!.id])
    // 收藏夹（#88 S1：顶栏的标签，1280 宽时放不下的收进「更多」）
    let groups = ["工作", "生活", "购物清单", "旅行计划"].compactMap { store.createGroup(named: $0) }
    store.assign([store.items.first { $0.text?.hasPrefix("{") == true }!.id], to: groups[0].id)
    _ = await ThumbnailView.load(image.id, images: store.images, maxPixel: ThumbnailView.lensPixel)
    let model = ClipboardPanelModel(store: store)
    model.cardsLayout = true
    let suite = TestDefaults.name("kitty-snapshot")
    let prefs = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    prefs.set(false, forKey: Prefs.clipboardLinkPreview)  // 不联网
    let states: [(String, CGFloat, (ClipboardPanelModel) -> Void)] = [
      ("", 1470, { _ in }),
      ("-selected", 1470, { m in m.select(m.visibleItems[2]) }),
      ("-search", 1470, { m in m.query = "kitty" }),
      ("-favorites", 1470, { m in m.scope = .favorites }),
      ("-multi", 1470, { m in m.multiSelection = Set(m.visibleItems.prefix(3).map(\.id)) }),
      ("-empty", 1470, { m in m.query = "没有这样的字" }),
      ("-1280", 1280, { _ in }),
      ("-group", 1470, { m in m.selectTab(.group(groups[0].id)) }),
      ("-1280-more", 1280, { m in m.selectTab(.group(groups[3].id)) }),
      ("-1280-multi", 1280, { m in m.multiSelection = Set(m.visibleItems.prefix(2).map(\.id)) }),
      // 第 4 批：菜单从顶栏往下落在卡上；对话框往上长（截图按 480 高的对话框区画，实际按卡的高度长）
      ("-actions", 1470, { m in m.palette = .actions }),
      ("-filters", 1470, { m in m.palette = .filters }),
      (
        "-groups", 1470,
        { m in
          m.multiSelection = Set(m.visibleItems.prefix(2).map(\.id))
          m.palette = .groups
        }
      ),
      ("-dialog-note", 1470, { m in m.dialog = .note(m.visibleItems[1].id) }),
      (
        "-dialog-new-snippet", 1470,
        { m in
          m.keywordsOn = { true }
          m.dialog = .newSnippet
        }
      ),
      ("-dialog-clear", 1280, { m in m.dialog = .clearHistory }),
      // 矮屏（1280 × 800 带程序坞）：长到顶也放不下，对话框往下压到卡上
      (
        "-dialog-short-screen", 1280,
        { m in
          m.shelfHeightLimit = 650
          m.dialog = .edit(m.visibleItems[1].id)
        }
      ),
    ]
    for dark in [false, true] {
      for (name, width, configure) in states {
        model.reset()
        model.showsHistory = true
        model.showsSnippets = true
        model.cardsLayout = true
        model.shelfHeightLimit = .infinity
        configure(model)
        try snapshot(
          ClipShelfView(model: model).settingsDefaults(prefs),
          size: NSSize(
            width: width - 16,
            height: min(
              ClipShelfView.height + (model.dialog == nil ? 0 : 480), model.shelfHeightLimit)),
          dark: dark, to: "\(out)/clip-shelf\(name)\(dark ? "-dark" : "").png")
      }
    }
  }

  /// 启动器算时区和日期（第七轮体检 N3）。单独一个测试函数，几秒，图都以 launcher-time- 开头：
  ///   -only-testing:'KittyToolsTests/SnapshotProbeTests/launcherTime()'
  /// 现在固定成 2026-12-07 23:30（北京时间），东京已经是第二天。英文截图（-testLanguage en）输英文说法；浅深
  @Test(.enabled(if: directory != nil)) func launcherTime() async throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    let model = LauncherModel(usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [])
    model.engines = { [] }
    model.historyItems = { [] }
    model.boundHotKey = { $0.defaultHotKey }
    let now = try Date("2026-12-07T15:30:00Z", strategy: .iso8601)
    let zone = try #require(TimeZone(identifier: "Asia/Shanghai"))
    model.clock = { (now, zone) }
    let english = InterfaceLanguage.isEnglish
    for dark in [false, true] {
      for (name, chinese, other) in [
        ("tokyo", "东京时间", "Tokyo time"), ("convert", "伦敦 3pm 是北京几点", "3pm London in Beijing"),
        ("offset", "今天 + 30 天", "today + 30 days"),
        ("until", "2027-01-01 还有几天", "days until 2027-01-01"),
      ] {
        model.query = english ? other : chinese
        try snapshot(
          LauncherPanelView(model: model),
          size: NSSize(width: 720, height: LauncherPanelView.height(for: model)), dark: dark,
          to: "\(out)/launcher-time-\(name)\(dark ? "-dark" : "").png")
      }
    }
  }

  /// 截图历史搜图里的字（第七轮体检 N2）。单独一个测试函数，几秒，图都以 shot-history-text- 开头：
  ///   -only-testing:'KittyToolsTests/SnapshotProbeTests/shotHistoryText()'
  /// 出：搜一个图里有的词（命中的卡底下露一行摘录、命中的词标黄底，没命中字的卡不露）、搜一个来源名（只命中来源，一行摘录都不露）；
  /// 浅深。缩略图是现画的带字的图，先放进缩略图缓存（不读盘、不读真历史）；英文截图（-testLanguage en）搜英文的词
  @Test(.enabled(if: directory != nil)) func shotHistoryText() async throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    let root = FileManager.default.temporaryDirectory.appending(path: "kitty-shot-text-\(UUID())")
    defer { try? FileManager.default.removeItem(at: root) }
    let history = try ShotHistory(
      db: Database(path: ":memory:"), directory: root.appending(path: "shots"))
    let model = ShotHistoryModel(history: history)
    let english = InterfaceLanguage.isEnglish
    let made: [(ShotHistory.Kind, Double, String, [String])] =
      english
      ? [
        (.shot, 0.01, "Safari", ["Order summary", "Invoice No. 2026-118", "Total $128.00"]),
        (.scroll, 0.03, "Mail", ["Monthly report", "Scanned invoice attached", "Thanks, Kitty"]),
        (.shot, 0.05, "Xcode", ["func render()", "let image = draw()", "return image"]),
        (.shot, 0.08, "Safari", ["Weather", "Sunny 21°C", "Wind 3 m/s"]),
        (.shot, 1.1, "Preview", ["INVOICE", "Kitty Tools Ltd.", "Due Dec 31"]),
      ]
      : [
        (.shot, 0.01, "Safari", ["订单摘要", "发票号 2026-118", "合计 ¥128.00"]),
        (.scroll, 0.03, "邮件", ["月度报告", "附件：发票扫描件两张", "谢谢，Kitty"]),
        (.shot, 0.05, "Xcode", ["func render()", "let image = draw()", "return image"]),
        (.shot, 0.08, "Safari", ["天气", "晴 21°C", "风力 3 级"]),
        (.shot, 1.1, "预览", ["增值税电子普通发票", "Kitty Tools 有限公司", "开票日期 12 月 31 日"]),
      ]
    let now = Date.now
    var items: [ShotHistory.Item] = []
    for (kind, daysAgo, source, lines) in made {
      var item = ShotHistory.Item(
        id: UUID(), kind: kind, createdAt: now.addingTimeInterval(-daysAgo * 86400),
        pixelSize: CGSize(width: 1200, height: 360), scale: 2, source: source)
      item.text = lines.joined(separator: "\n")
      let picture = try ScreenshotTests.render(lines)
      _ = await ShotThumbnails.shared.image(for: item) { picture }
      items.append(item)
    }
    // 一条录屏（不识字）：搜来源时也在
    items.append(
      ShotHistory.Item(
        id: UUID(), kind: .video, createdAt: now.addingTimeInterval(-0.2 * 86400),
        pixelSize: CGSize(width: 1600, height: 1000), scale: 2, source: "Safari",
        savedPath: "/tmp/kitty.mov", filePath: "/tmp/kitty.mov"))
    defer { for item in items { ShotThumbnails.shared.forget(item.id) } }
    history.seed(items)
    for dark in [false, true] {
      for (name, search) in [("hit", english ? "invoice" : "发票"), ("source", "Safari")] {
        model.search = search
        try snapshot(
          ShotHistoryView(model: model), size: NSSize(width: 900, height: 560), dark: dark,
          to: "\(out)/shot-history-text-\(name)\(dark ? "-dark" : "").png")
      }
    }
  }

  /// 更新前就能看到这一版改了什么（第七轮体检 N4）。单独一个测试函数，几秒，图都以 update-summary- 开头：
  ///   -only-testing:'KittyToolsTests/SnapshotProbeTests/updateSummary()'
  /// 出：刘海岛「有新版本」收着 / 悬停展开（摘要第一句 + 怎么更新，两个按钮）、菜单栏图标藏起来时那一句，关于页有新版本时那一组；
  /// 长摘要（0.9.0 那一版，第一句到 160 字截断，评审）的岛和关于页各一张（-long）；浅深。摘要取随包更新日志里的，按界面语言挑、
  /// 过 Updater.notes（同读清单时），不联网
  @Test(.enabled(if: directory != nil)) func updateSummary() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    func release(_ entry: AboutTab.Release?) throws -> Updater.Release {
      let entry = try #require(entry)
      return Updater.Release(
        version: "0.11.0", archive: URL(string: "https://example.com/Kitty_arm64.zip")!,
        page: Updater.releasesPage,
        notes: Updater.notes(InterfaceLanguage.isEnglish ? entry.summaryEn : entry.summary))
    }
    let latest = try release(AboutTab.releases.first)
    let long = try release(AboutTab.releases.first { $0.version == "0.9.0" })
    let notch = Island.Geometry.notch(width: 200, height: 32)
    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      for (name, release, expanded, statusItem) in [
        ("island", latest, false, true), ("island-expanded", latest, true, true),
        ("island-no-icon", latest, true, false), ("island-long", long, true, true),
      ] {
        let island = Island(
          showing: Island.Content(
            title: "有新版本 \(release.version)",
            detail: Updater.availableDetail(
              release, skipping: false, obstacle: nil, statusItem: statusItem),
            tone: .info, symbol: "arrow.down.circle.fill", leading: .tone),
          geometry: notch,
          actions: [Island.Action("更新") {}, Island.Action("跳过这个版本") {}], expanded: expanded)
        try snapshot(
          IslandView(island: island), size: notch.windowSize, dark: dark,
          to: "\(out)/update-summary-\(name)\(suffix).png")
      }
      for (name, release) in [("about", latest), ("about-long", long)] {
        try snapshot(
          AboutTab(updater: Updater(state: .available(release), skipped: nil)),
          size: NSSize(width: 590, height: 420), dark: dark,
          to: "\(out)/update-summary-\(name)\(suffix).png")
      }
    }
  }

  func snapshot(
    _ view: some View, size: NSSize, dark: Bool, to path: String,
    prepare: ((NSView) -> Void)? = nil
  ) throws {
    guard Self.wants(path) else { return }
    let window = NSWindow(
      contentRect: NSRect(origin: NSPoint(x: -20000, y: -20000), size: size),
      styleMask: [.borderless], backing: .buffered, defer: false)
    window.appearance = NSAppearance(named: dark ? .darkAqua : .aqua)
    let background = NSVisualEffectView(frame: NSRect(origin: .zero, size: size))
    background.material = .popover
    background.state = .active
    let host = NSHostingView(rootView: view.frame(width: size.width, height: size.height))
    host.frame = background.bounds
    background.addSubview(host)
    window.contentView = background
    window.orderFront(nil)
    for _ in 0..<5 { RunLoop.main.run(until: Date.now.addingTimeInterval(0.1)) }
    if let prepare {
      prepare(background)
      RunLoop.main.run(until: Date.now.addingTimeInterval(0.1))
    }
    let bitmap = try #require(background.bitmapImageRepForCachingDisplay(in: background.bounds))
    background.cacheDisplay(in: background.bounds, to: bitmap)
    try #require(bitmap.representation(using: .png, properties: [:])).write(to: URL(filePath: path))
    window.orderOut(nil)
  }
}

/// 截图自检：自称 key 的屏外窗口（换强调色那组要系统控件画成前台的样子，accentControls）
private final class ActiveLookingWindow: NSWindow {
  override var canBecomeKey: Bool { true }
  override var isKeyWindow: Bool { true }
  override var isMainWindow: Bool { true }
}

/// 截图自检：系统控件一排（换强调色时都要跟上；开关、分段走 Accent.swift 的两个样式）
private struct AccentGallery: View {
  var body: some View {
    Form {
      Section {
        Toggle(isOn: .constant(true)) { Text(verbatim: "Switch (default)") }
        Toggle(isOn: .constant(true)) { Text(verbatim: "Switch") }.toggleStyle(.accentSwitch)
        Picker(selection: .constant(1)) {
          Text(verbatim: "One").tag(0)
          Text(verbatim: "Two").tag(1)
          Text(verbatim: "Three").tag(2)
        } label: {
          Text(verbatim: "Segmented")
        }
        .accentSegmented()
        Toggle(isOn: .constant(true)) { Text(verbatim: "Checkbox") }.toggleStyle(.checkbox)
        Picker(selection: .constant(0)) {
          Text(verbatim: "Radio A").tag(0)
          Text(verbatim: "Radio B").tag(1)
        } label: {
          Text(verbatim: "Radio")
        }
        .pickerStyle(.radioGroup)
        LabeledContent {
          ProgressView(value: 0.6).frame(width: 160)
        } label: {
          Text(verbatim: "Progress")
        }
        LabeledContent {
          Slider(value: .constant(0.6)).tint(Style.brand).frame(width: 160)
        } label: {
          Text(verbatim: "Slider")
        }
        HStack {
          Button {
          } label: {
            Text(verbatim: "Prominent")
          }
          .buttonStyle(.borderedProminent)
          Button {
          } label: {
            Text(verbatim: "Default")
          }
          .keyboardShortcut(.defaultAction)
        }
      }
    }
    .formStyle(.grouped)
  }
}

/// 截图自检：一块纸色的底（不挂层，里面的滚动条照自己的 draw 画）
private final class PaperFill: NSView {
  let color: NSColor

  init(color: NSColor) {
    self.color = color
    super.init(frame: .zero)
  }

  required init?(coder: NSCoder) { nil }

  override func draw(_ dirtyRect: NSRect) {
    color.setFill()
    dirtyRect.fill()
  }
}

/// 截图自检：有标题栏的窗口摆在屏外（系统默认会把它挪回屏幕里）
private final class OffscreenTitledWindow: NSWindow {
  override func constrainFrameRect(_ frameRect: NSRect, to screen: NSScreen?) -> NSRect {
    frameRect
  }
}

/// 截图自检：8 种纸色一排——纸上写名字（墨）、一行次要的字、顶上色条、角上圆点
private struct NotePaperProbe: View {
  var body: some View {
    HStack(spacing: 10) {
      ForEach(Array(NotePaper.all.enumerated()), id: \.offset) { _, paper in
        VStack(alignment: .leading, spacing: 6) {
          paper.strip.frame(height: 3)
          VStack(alignment: .leading, spacing: 6) {
            HStack(spacing: 6) {
              NoteDot(paper: paper)
              NoteDot(paper: paper, size: 18)
              Image(nsImage: paper.swatch())
            }
            Text(paper.name).font(.system(size: 15, weight: .semibold)).foregroundStyle(paper.ink)
            Text("买菜 milk 123").font(.system(size: 13)).foregroundStyle(paper.ink)
            Text("改于 今天 09:12").font(.system(size: 11)).foregroundStyle(paper.secondaryInk)
          }
          .padding(.horizontal, 8)
          Spacer(minLength: 0)
        }
        .frame(width: 98, height: 118)
        .background(paper.paper)
      }
    }
    .frame(maxWidth: .infinity, maxHeight: .infinity)
  }
}

/// 截图自检：菜单栏上的两种图标。上面一条 24 pt 高的「菜单栏」里 1:1 摆着单色（模板图，跟着深浅着色）和彩色，
/// 下面放大 5 倍看像素（不插值）
private struct StatusIconProbe: View {
  var body: some View {
    VStack(alignment: .leading, spacing: 10) {
      HStack(spacing: 0) {
        ForEach(StatusItem.IconStyle.allCases) { style in
          Image(nsImage: style.image).frame(width: 24, height: 24)
        }
        // 菜单栏收纳开着：小箭头画在猫左边（收着 ‹、露着 ›）
        ForEach(StatusItem.IconStyle.allCases) { style in
          Image(nsImage: StatusItem.arrowImage(icon: style.image, collapsed: true))
            .padding(.leading, 10)
          Image(nsImage: StatusItem.arrowImage(icon: style.image, collapsed: false))
            .padding(.leading, 10)
        }
        Text("9月29日 周二 10:24").font(.system(size: 13)).padding(.leading, 8)
      }
      .padding(.horizontal, 6)
      .frame(maxWidth: .infinity, alignment: .leading)
      .background(.bar)
      HStack(alignment: .bottom, spacing: 16) {
        ForEach(StatusItem.IconStyle.allCases) { style in
          Image(nsImage: style.image).resizable().interpolation(.none)
            .frame(width: style.image.size.width * 5, height: style.image.size.height * 5)
        }
      }
      .padding(.horizontal, 12)
    }
  }
}

/// 截图自检：挂进窗口后晚一拍把焦点给窗口的主输入框（同 OverlayPanel.present()），看翻译原文框的焦点环
private struct InitialFocusProbe: NSViewRepresentable {
  func makeNSView(context: Context) -> Probe { Probe() }
  func updateNSView(_ view: Probe, context: Context) {}

  final class Probe: NSView {
    override func viewDidMoveToWindow() {
      super.viewDidMoveToWindow()
      // 用 run loop 延后（测试在主队列里嵌套跑 run loop，Task 等不到）
      perform(#selector(focus), with: nil, afterDelay: 0)
    }

    @objc private func focus() {
      window?.makeFirstResponder(window?.initialFirstResponder)
    }
  }
}

// MARK: - 转文字（插件，2026-12-03 第 2 批）

extension SnapshotProbeTests {
  /// 文字稿窗口的几种样子（转好、在放第三段并查找、转到一半、排队、要下载模型、没声音、「听起来是英文」；第 4 批的纠错、
  /// 总结页）和设置页，
  /// 浅深各一张，图以 transcribe- 开头：-only-testing:'KittyToolsTests/SnapshotProbeTests/transcribe()'
  @Test(.enabled(if: directory != nil)) func transcribe() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    let center = TranscribeCenter(
      dataDirectory: URL.temporaryDirectory.appending(path: "kitty-snap"))
    let lines: [(Double, String)] = [
      (0, "鲁迅小说集呐喊一件小事此次 Librevox录音由公众所有。"),
      (9, "我从乡下跑到京城里。一转眼已经六年了，期间二闻目睹的所谓国家大事算起来也很不少，但在我心里都不留什么痕迹。"),
      (27, "老实说便是叫我一天比一天的看不起人。但有一件小事却与我有意义，将我从坏脾气里脱开，使我至今忘记不得。"),
      (41, "这是民国六年的冬天，大北风刮得阵猛，我因为生计关系不得不一早在路上走。一路几乎遇不见人好容易才固定了一辆人力车叫他拉到 S门去"),
      (56, "不一会北风小了，路上浮沉早已刮尽，剩下一条洁白的大道来车夫也跑得更快。"),
    ]
    let segments = lines.enumerated().map { i, line in
      Transcript.Segment(
        start: line.0, end: i + 1 < lines.count ? lines[i + 1].0 : 70, text: line.1)
    }
    func document(_ state: TranscriptDocument.State) -> TranscriptDocument {
      let doc = TranscriptDocument(
        media: URL(fileURLWithPath: "/tmp/录音 2026-12-03 10.21.07.m4a"))
      doc.state = state
      doc.locale = Locale(identifier: "zh_CN")
      if state == .ready {
        doc.transcript = Transcript(
          locale: "zh_CN", segments: segments, duration: 263, created: .now, summary: nil)
        doc.saved = URL(fileURLWithPath: "/tmp/录音 2026-12-03 10.21.07.md")
      }
      return doc
    }
    let size = NSSize(width: 720, height: 560)
    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      try snapshot(
        TranscriptView(document: document(.ready), center: center), size: size, dark: dark,
        to: "\(out)/transcribe-ready\(suffix).png")
      let playing = document(.ready)
      playing.now = 30
      playing.query = "坏脾气"
      try snapshot(
        TranscriptView(document: playing, center: center), size: size, dark: dark,
        to: "\(out)/transcribe-playing-find\(suffix).png")
      let running = document(.running(0.37))
      running.partial = Array(segments.prefix(2))
      try snapshot(
        TranscriptView(document: running, center: center), size: size, dark: dark,
        to: "\(out)/transcribe-running\(suffix).png")
      try snapshot(
        TranscriptView(
          document: document(.needsDownload(Locale(identifier: "ja_JP"))), center: center),
        size: size, dark: dark, to: "\(out)/transcribe-download\(suffix).png")
      try snapshot(
        TranscriptView(document: document(.failed(.noAudio)), center: center), size: size,
        dark: dark, to: "\(out)/transcribe-noaudio\(suffix).png")
      try snapshot(
        TranscriptView(document: document(.queued(2)), center: center), size: size, dark: dark,
        to: "\(out)/transcribe-queued\(suffix).png")
      let suggested = document(.ready)
      suggested.suggestion = Locale(identifier: "en_US")
      try snapshot(
        TranscriptView(document: suggested, center: center), size: size, dark: dark,
        to: "\(out)/transcribe-suggestion\(suffix).png")
      // 第 4 批：纠错改过的两段（画线、横幅）、正在纠错、总结页的空着 / 出字中 / 出完 / 出错
      let corrected = document(.ready)
      for (i, text) in [
        (1, "我从乡下跑到京城里。一转眼已经六年了，期间耳闻目睹的所谓国家大事算起来也很不少，但在我心里都不留什么痕迹。"),
        (3, "这是民国六年的冬天，大北风刮得正猛，我因为生计关系不得不一早在路上走。一路几乎遇不见人，好容易才雇定了一辆人力车，叫他拉到S门去。"),
      ] {
        corrected.originals[i] = segments[i]
        corrected.transcript?.segments[i].text = text
      }
      try snapshot(
        TranscriptView(document: corrected, center: center), size: size, dark: dark,
        to: "\(out)/transcribe-corrected\(suffix).png")
      // 第 6 批：翻译过的两段，原文下面对照译文
      let translated = document(.ready)
      translated.transcript?.segments[0].translation =
        "Lu Xun's story collection Call to Arms: A Small Incident. This LibriVox recording is in the public domain."
      translated.transcript?.segments[1].translation =
        "I came from the countryside to the capital, and six years have passed in a blink."
      try snapshot(
        TranscriptView(document: translated, center: center), size: size, dark: dark,
        to: "\(out)/transcribe-translated\(suffix).png")
      let correcting = document(.ready)
      correcting.aiWork = .correcting(done: 1, total: 3)
      try snapshot(
        TranscriptView(document: correcting, center: center), size: size, dark: dark,
        to: "\(out)/transcribe-correcting\(suffix).png")
      let empty = document(.ready)
      empty.page = .summary
      try snapshot(
        TranscriptView(document: empty, center: center), size: size, dark: dark,
        to: "\(out)/transcribe-summary-empty\(suffix).png")
      let summary = """
        **一句话**
        作者讲一件小事：车夫扶起摔倒的老女人，让他惭愧、也给了他勇气。

        **要点**
        - 进京六年，所谓国家大事在心里都没留下痕迹
        - 冬天一早坐人力车，车把带倒了一个老女人
        - 作者怪她多事，车夫却扶她去巡警分驻所
        - 这件小事让作者至今惭愧，催他自新
        """
      let streaming = document(.ready)
      streaming.page = .summary
      streaming.aiWork = .summarizing
      streaming.summaryDraft = String(summary.prefix(60))
      try snapshot(
        TranscriptView(document: streaming, center: center), size: size, dark: dark,
        to: "\(out)/transcribe-summary-streaming\(suffix).png")
      let done = document(.ready)
      done.page = .summary
      done.transcript?.summary = summary
      done.summaryUntil = 7200
      try snapshot(
        TranscriptView(document: done, center: center), size: size, dark: dark,
        to: "\(out)/transcribe-summary\(suffix).png")
      let failed = document(.ready)
      failed.page = .summary
      failed.aiFailure = (.summarize, "请先在设置里填写 API Key")
      try snapshot(
        TranscriptView(document: failed, center: center), size: size, dark: dark,
        to: "\(out)/transcribe-summary-failed\(suffix).png")
      // 第 5 批：边录边转的字幕窗（两路都录：标「我」「对方」，最后一行是草稿）；真的窗口底下是深色玻璃，这里垫深色底
      if #available(macOS 26, *) {
        let live = LiveTranscriber(sources: [.microphone, .system])
        var mine = Transcript.Segment(start: 0, end: 3, text: "我们先看一下上周的数据，主要是留存和转化。")
        mine.speaker = LiveTranscriber.speaker(.microphone)
        var theirs = Transcript.Segment(
          start: 3.5, end: 7, text: "好的，我这边已经整理好了，马上发到群里，大家可以先看第二页。")
        theirs.speaker = LiveTranscriber.speaker(.system)
        live.insert(mine)
        live.insert(theirs)
        live.drafts[.microphone] = "那我们先从留存率开始说"
        try snapshot(
          LiveCaptionView(live: live) {}.background(Color(nsColor: Style.HUD.solidFill)),
          size: LiveCaptions.panelSize, dark: true, to: "\(out)/transcribe-live\(suffix).png")
      }
      try snapshot(
        TranscribeTab(center: center, hotKeys: HotKeyCenter()),
        size: NSSize(width: 620, height: 880), dark: dark,
        to: "\(out)/transcribe-settings\(suffix).png")
    }
  }

  /// 按住说话（转文字插件，2026-12-19，Transcribe/HoldToTalk.swift）。单独一个测试函数，图以 hold- 开头：
  ///   -only-testing:'KittyToolsTests/SnapshotProbeTests/holdToTalk()'
  /// 出：设置 › 转文字整页（按住说话关着；开着按右 ⌘；开着、选了录组合（录制框显示注入的 ⌃⌥D）；开着、缺麦克风和辅助功能授权两行；
  /// 开着、改错字也开着（开关下面橙字说先发给大模型），浅 / 深色）、刘海岛上
  /// 「正在听…」带实时的字（刘海屏、没刘海的胶囊）、松开后「正在出字…」、安全输入挡着的那条、页头演示的几步（按着、松开出字、关着、录的组合）
  @Test(.enabled(if: directory != nil)) func holdToTalk() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    var suites: [String] = []
    defer { for name in suites { UserDefaults.standard.removePersistentDomain(forName: name) } }
    func prefs(_ values: [String: Any]) throws -> UserDefaults {
      let name = "kitty-snapshot-hold-\(UUID().uuidString)"
      let defaults = try #require(UserDefaults(suiteName: name))
      suites.append(name)
      for (key, value) in values { defaults.set(value, forKey: key) }
      return defaults
    }
    let combo = HotKey(keyCode: kVK_ANSI_D, modifiers: controlKey | optionKey)
    let comboText = try #require(String(data: JSONEncoder().encode(combo), encoding: .utf8))
    let off = try prefs([:])
    let on = try prefs([Prefs.holdToTalk: true])
    let shortcut = try prefs([
      Prefs.holdToTalk: true, Prefs.holdToTalkKey: HoldToTalkKey.shortcut.rawValue,
      Prefs.holdToTalkShortcut: comboText,
    ])
    let shift = try prefs([Prefs.holdToTalk: true, Prefs.holdToTalkKey: "rightShift"])
    let correct = try prefs([Prefs.holdToTalk: true, Prefs.transcribeLiveCorrect: true])
    let center = TranscribeCenter(
      dataDirectory: URL.temporaryDirectory.appending(path: "kitty-snap"))
    let pages: [(String, UserDefaults, Bool)] = [
      ("hold-settings-off", off, true), ("hold-settings-on", on, true),
      ("hold-settings-shortcut", shortcut, true), ("hold-settings-permissions", shift, false),
      ("hold-settings-correct", correct, true),
    ]
    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      for (name, defaults, granted) in pages {
        try snapshot(
          TranscribeTab(center: center, hotKeys: HotKeyCenter(), granted: { _ in granted })
            .settingsDefaults(defaults),
          size: NSSize(width: 620, height: 1180), dark: dark, to: "\(out)/\(name)\(suffix).png")
      }
    }
    // 刘海岛
    func listening(_ title: LocalizedStringResource, _ detail: String?) -> Island.Content {
      var content = Island.Content(
        title: title, detail: detail.map { "\($0)" }, tone: .progress, symbol: HoldToTalk.symbol,
        leading: .tone)
      content.keepsOpen = true
      return content
    }
    let notch = Island.Geometry.notch(width: 200, height: 32)
    let islands: [(String, Island.Content, Island.Geometry)] = [
      ("hold-island-start", listening(HoldToTalk.listening, nil), notch),
      (
        "hold-island-listening",
        listening(HoldToTalk.listening, HoldToTalkGesture.tail("明天下午三点在三楼会议室开周会，记得带上上周的数据")),
        notch
      ),
      (
        "hold-island-capsule",
        listening(HoldToTalk.listening, HoldToTalkGesture.tail("Let's move the review to Friday")),
        .capsule(menuBar: 24)
      ),
      ("hold-island-finishing", listening(HoldToTalk.finishing, "…带上上周的数据"), notch),
      (
        "hold-island-secure",
        .init(
          title: "安全输入开着，按住说话用不了", detail: "在那个 App 的网页上点一下就会放掉", tone: .warning,
          symbol: "lock.fill", leading: .tone), notch
      ),
    ]
    for (name, content, geometry) in islands {
      try snapshot(
        IslandView(island: Island(showing: content, geometry: geometry)),
        size: geometry.windowSize, dark: false, to: "\(out)/\(name).png")
    }
  }

  /// 别的程序推上岛的提示（issue #78，Shell/PublicLinks.swift）。单独一个测试函数，几秒，图以 external- 开头：
  ///   -only-testing:'KittyToolsTests/SnapshotProbeTests/externalNotices()'
  /// 出：命令行发来的成功（收着）、某个 App 发来的警告（悬停展开：说明、「打开 github.com」、最下面「来自「终端」」+「不再接收」）、
  /// 第一次问「允许 / 不允许」（两个按钮一开始就露着）、没有刘海的屏上展开的出错（深色）；等着你点的提问（external-question-）；
  /// 挂着的活动（external-activity-）；
  /// 设置 › 通用 › 其他 App 发来的提示
  /// （关着空名单、开着两个来源，浅 / 深色）和通用页「提示」那一组里的推进行
  @Test(.enabled(if: directory != nil)) func externalNotices() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    let notch = Island.Geometry.notch(width: 200, height: 32)
    let terminal = NSWorkspace.shared.icon(forFile: "/System/Applications/Utilities/Terminal.app")
    func content(
      _ title: String, _ detail: String?, _ tone: Island.Tone, icon: NSImage?, origin: String?
    ) -> Island.Content {
      var content = Island.Content(
        title: "\(title)", detail: detail.map { "\($0)" }, tone: tone,
        symbol: Island.symbol(for: tone), leading: .source(icon))
      content.origin = Island.Origin(name: origin, key: "k")
      return content
    }
    var ask = Island.Content(
      title: Self.key("「终端」想显示提示"), tone: .info, symbol: "bell.badge.fill",
      leading: .source(NSApp.applicationIconImage))
    ask.isPinned = true
    var askButtons = Island.Content(
      title: "「\("终端")」想用按钮问你", tone: .info, symbol: "bell.badge.fill",
      leading: .source(NSApp.applicationIconImage))
    askButtons.isPinned = true
    let states: [(String, Island.Content, Island.Geometry, [String], Bool, Bool)] = [
      (
        "external-cli", content("构建完成", "frontend 编译耗时 12 s", .success, icon: nil, origin: nil),
        notch, [], false, false
      ),
      (
        "external-expanded",
        content(
          "等你确认", "会话「日常」请求执行终端命令 rm -rf build/，在终端里按 y 继续", .warning, icon: terminal,
          origin: "终端"), notch, ["打开 github.com"], true, false
      ),
      ("external-ask", ask, notch, ["允许", "不允许"], false, false),
      ("external-ask-buttons", askButtons, notch, ["允许", "不允许"], false, false),
      (
        "external-short",
        content(
          "note", nil, .info,
          icon: NSWorkspace.shared.icon(forFile: "/System/Applications/Notes.app"), origin: "Notes"),
        notch, [], true, false
      ),
      (
        "external-capsule-dark",
        content("测试没过", "3 个失败：NotifyLinkTests、SyncTests、OCRTests", .error, icon: nil, origin: nil),
        .capsule(menuBar: 24), [], true, true
      ),
    ]
    for (name, shown, geometry, titles, expanded, dark) in states {
      let island = Island(
        showing: shown, geometry: geometry, actions: titles.map { Island.Action(Self.key($0)) {} },
        expanded: expanded)
      try snapshot(
        IslandView(island: island), size: geometry.windowSize, dark: dark, to: "\(out)/\(name).png")
    }
    // 等着你点的提问（issue #113）：一行按钮、长按钮一个一行、说明最长的（80 字标题 + 300 字）、命令行来的、没有刘海的屏
    func question(_ title: String, _ body: String?, app: String?) -> Island.Content {
      var content = Island.Content(
        title: app.map { "「\($0)」在问你" } ?? "命令行程序在问你", tone: .info,
        symbol: "questionmark.bubble.fill", leading: .source(app == nil ? nil : terminal))
      content.question = Island.Question(id: UUID(), title: title, body: body)
      content.origin = Island.Origin(name: app, key: "k")
      content.isPinned = true
      return content
    }
    let push = question("运行这条命令？", "git push --force origin main", app: "终端")
    let longest = question(
      String(repeating: "这一问的标题写得很长", count: 8),
      "一\n二\n三\n四\n五\n" + String(repeating: "说明也写到了上限，", count: 32) + "完。",
      app: "终端")
    for (name, shown, titles, geometry, dark) in [
      ("external-question", push, ["允许一次", "这次会话都允许", "拒绝"], notch, false),
      (
        "external-question-column", push,
        ["允许运行这一条命令一次", "这次会话里都允许它", "拒绝，我自己来改一改"], notch, false
      ),
      (
        "external-question-longest", longest,
        ["允许运行这一条命令一次", "这次会话里都允许它", "拒绝，我自己来改一改"], notch, false
      ),
      (
        "external-question-longest-capsule", longest,
        ["允许运行这一条命令一次", "这次会话里都允许它", "拒绝，我自己来改一改"], .capsule(menuBar: 24), false
      ),
      (
        "external-question-cli", question("Deploy to production?", nil, app: nil), ["Yes", "No"],
        notch, false
      ),
      ("external-question-capsule-dark", push, ["允许", "拒绝"], .capsule(menuBar: 24), true),
    ] as [(String, Island.Content, [String], Island.Geometry, Bool)] {
      let island = Island(
        showing: shown, geometry: geometry, actions: titles.map { Island.Action("\($0)") {} },
        expanded: true)
      try snapshot(
        IslandView(island: island), size: geometry.windowSize, dark: dark, to: "\(out)/\(name).png")
    }
    // 挂着的活动（issue #112）：刘海两边、展开的卡片（带进度 + App 图标 + 打开；命令行说不出进度的）、没有刘海的屏
    func running(_ title: String, _ detail: String?, _ progress: Double?, app: String?)
      -> Island.Activity
    {
      var activity = Island.Activity(
        id: "external", kind: .external, title: title, detail: detail,
        symbol: Island.symbol(for: .progress), trailing: progress.map { .fraction($0) } ?? .none,
        actions: (app == nil ? [] : [Island.Action(Self.key("打开「终端」"), opens: true) {}])
          + [Island.Action("移除") {}])
      activity.origin = Island.Origin(name: app, key: "k")
      activity.icon = app == nil ? nil : terminal
      return activity
    }
    let task = running("正在部署", "第 3 步，共 5 步：上传静态文件", 0.62, app: "终端")
    let plain = running("Backup", nil, nil, app: nil)
    let waiting = running("正在部署", nil, nil, app: "终端")
    let counted = running("Backup", nil, 0.62, app: nil)
    // 左耳（issue #125）：有图标有进度、有图标没进度、没图标有进度、都没有；没有刘海的主显示器上画出来的那种（24 高）
    let drawn = Island.Geometry.notch(width: Island.drawnNotchWidth, height: 24)
    for (name, activity, geometry, opens, dark) in [
      ("external-activity-wings", task, notch, false, false),
      ("external-activity-wings-icon", waiting, notch, false, false),
      ("external-activity-wings-ring", counted, notch, false, false),
      ("external-activity-wings-plain", plain, notch, false, false),
      ("external-activity-drawn", task, drawn, false, false),
      ("external-activity-drawn-icon", waiting, drawn, false, false),
      ("external-activity-drawn-ring", counted, drawn, false, false),
      ("external-activity-card", task, notch, true, false),
      ("external-activity-card-plain", plain, notch, true, false),
      ("external-activity-capsule-dark", task, .capsule(menuBar: 24), true, true),
    ] as [(String, Island.Activity, Island.Geometry, Bool, Bool)] {
      let island = Island(showing: nil, geometry: geometry, activities: [activity])
      if opens { island.expand(activity.id) }
      try snapshot(
        IslandView(island: island), size: geometry.windowSize, dark: dark, to: "\(out)/\(name).png")
    }
    // 几种真的图标（亮的、近黑的、铺满画布不留白的方块）× 两种刘海高 × 没进度 / 0 / 刚过一半 / 满，1x、2x 各一张
    let solid = NSImage(size: NSSize(width: 256, height: 256), flipped: false) { rect in
      NSColor.systemTeal.setFill()
      rect.fill()
      return true
    }
    let icons =
      ["System Settings", "Notes", "Utilities/Terminal", "Stocks"].map {
        NSWorkspace.shared.icon(forFile: "/System/Applications/\($0).app")
      } + [solid]
    let marks = VStack(spacing: 0) {
      ForEach([32, 24], id: \.self) { (height: CGFloat) in
        ForEach(icons.indices, id: \.self) { index in
          HStack(spacing: 0) {
            ForEach([nil, 0, 0.62, 1], id: \.self) { (progress: Double?) in
              IslandSourceMark(
                icon: icons[index], progress: progress, tint: Style.brand, height: height
              )
              .frame(width: Island.wing, height: height)
            }
          }
        }
      }
    }
    .background(.black).environment(\.colorScheme, .dark)
    // 不用 ImageRenderer：它挑的是图标的另一份（留白多一些），和屏上的不一样
    let host = NSHostingView(rootView: marks)
    host.frame = NSRect(origin: .zero, size: host.fittingSize)
    // 放进一扇不排上来的窗口：不在窗口里时按 1x 取图
    let window = NSWindow(
      contentRect: host.frame, styleMask: .borderless, backing: .buffered, defer: false)
    window.contentView = host
    host.layoutSubtreeIfNeeded()
    for scale in [1, 2] where Self.wants("external-activity-marks") {
      let bitmap = try #require(
        NSBitmapImageRep(
          bitmapDataPlanes: nil, pixelsWide: Int(host.bounds.width) * scale,
          pixelsHigh: Int(host.bounds.height) * scale, bitsPerSample: 8, samplesPerPixel: 4,
          hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0,
          bitsPerPixel: 0))
      bitmap.size = host.bounds.size
      host.cacheDisplay(in: host.bounds, to: bitmap)
      try #require(bitmap.representation(using: .png, properties: [:]))
        .write(to: URL(filePath: "\(out)/external-activity-marks@\(scale)x.png"))
    }
    let suite = TestDefaults.name("kitty-snapshot")
    let prefs = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    try snapshot(
      NavigationStack { ExternalNoticesPage() }.settingsDefaults(prefs),
      size: NSSize(width: 640, height: 620), dark: false, to: "\(out)/external-settings-off.png")
    prefs.set(true, forKey: Prefs.externalNotices)
    prefs.set(
      PublicLinks.encode([
        .init(
          key: "cli", name: nil, path: nil, allowed: true, asks: true,
          lastSeen: .now.addingTimeInterval(-180)),
        .init(
          key: "team:X:com.apple.Terminal", name: "终端",
          path: "/System/Applications/Utilities/Terminal.app", allowed: false,
          lastSeen: .now.addingTimeInterval(-7200)),
        .init(
          key: "app:com.example.edges@/Applications/Trackpad Edges.app", name: "Trackpad Edges",
          path: "/Applications/Trackpad Edges.app", allowed: true,
          lastSeen: .now.addingTimeInterval(-86400 * 3)),
      ]), forKey: Prefs.externalSources)
    for dark in [false, true] {
      try snapshot(
        NavigationStack { ExternalNoticesPage() }.settingsDefaults(prefs),
        size: NSSize(width: 640, height: 720), dark: dark,
        to: "\(out)/external-settings\(dark ? "-dark" : "").png")
    }
    for dark in [false, true] {
      try snapshot(
        NavigationStack { ExternalNoticesPage(showsExamples: true) }.settingsDefaults(prefs),
        size: NSSize(width: 640, height: 1780), dark: dark,
        to: "\(out)/external-settings-examples\(dark ? "-dark" : "").png")
    }
    try snapshot(
      GeneralTab().settingsDefaults(prefs), size: NSSize(width: 640, height: 900), dark: false,
      to: "\(out)/external-general.png")
  }
}

// MARK: - 修剪录屏（第七轮体检 N5）

extension SnapshotProbeTests {
  /// 修剪窗口和截图历史里录屏那一条的「修剪…」，浅深各一张，图以 video-trim- 开头，几秒：
  ///   -only-testing:'KittyToolsTests/SnapshotProbeTests/videoTrim()'
  /// 窗口是一扇摆在屏外的有标题栏的窗口（不当 key、不激活），视频是临时目录里现写的一段噪点；系统的修剪条不截
  /// （见 renderTrimWindow：AVKit 的控件会写偏好）。
  /// 截图历史：选中一条录屏，右边那一列的操作里有「修剪…」
  @MainActor @Test(.enabled(if: directory != nil)) func videoTrim() async throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    let folder = FileManager.default.temporaryDirectory.appending(path: "kitty-trim-shot-\(UUID())")
    try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: folder) }
    try FileManager.default.createDirectory(
      at: folder.appending(path: "Movies"), withIntermediateDirectories: true)
    let video = folder.appending(path: "Movies/录屏 2026-12-08 10.24.31.mp4")
    try await VideoExportTests.writeNoise(to: video, width: 1280, height: 720, frames: 90)
    for dark in [false, true] {
      try renderTrimWindow(
        video, dark: dark, to: "\(out)/video-trim-window\(dark ? "-dark" : "").png")
    }

    let root = folder.appending(path: "history")
    let history = try ShotHistory(
      db: Database(path: ":memory:"), directory: root.appending(path: "shots"))
    let model = ShotHistoryModel(history: history)
    let item = ShotHistory.Item(
      id: UUID(), kind: .video, createdAt: .now, pixelSize: CGSize(width: 1280, height: 720),
      scale: 2, source: "Safari", savedPath: video.path, filePath: video.path)
    let picture = try ScreenshotTests.render(["▶︎ 0:03"])
    _ = await ShotThumbnails.shared.image(for: item) { picture }
    defer { ShotThumbnails.shared.forget(item.id) }
    history.seed([item])
    model.selection = item.id
    for dark in [false, true] {
      try snapshot(
        ShotHistoryView(model: model), size: NSSize(width: 900, height: 600), dark: dark,
        to: "\(out)/video-trim-history\(dark ? "-dark" : "").png")
    }
  }

  /// 修剪窗口摆在屏外截（同步：在主队列里转 run loop，async 函数里不许）。
  /// **不截系统的修剪条**：AVKit 的播放控件一进修剪就往宿主（= Dev 版）的偏好里写它自己的键
  /// （AVDesktopPlaybackControlsController…，2026-12-08 实测 md5 变了；评审实测只建控件、不进修剪不写），mac-native §4
  /// 不许截图自检写用户的偏好，收尾再删也不行。
  /// 所以这里把控件关掉（controlsStyle = .none）、不进修剪，只截窗口和标题这些我们自己的部分；修剪条是系统画的，看真机
  private func renderTrimWindow(_ video: URL, dark: Bool, to path: String) throws {
    guard Self.wants(path) else { return }
    let trim = VideoTrimWindow(
      video, item: AVPlayerItem(url: video), pixels: CGSize(width: 1280, height: 720),
      duration: CMTime(value: 3, timescale: 1), window: OffscreenTitledWindow()
    ) { _ in }
    trim.playerView.controlsStyle = .none
    let window = trim.window
    window.appearance = NSAppearance(named: dark ? .darkAqua : .aqua)
    window.setFrameOrigin(NSPoint(x: -20000, y: -20000))
    window.orderFront(nil)
    defer { window.orderOut(nil) }
    #expect(window.screen == nil)  // 没被挪进屏幕里
    for _ in 0..<5 { RunLoop.main.run(until: Date.now.addingTimeInterval(0.1)) }
    let frame = try #require(window.contentView?.superview)
    let bitmap = try #require(frame.bitmapImageRepForCachingDisplay(in: frame.bounds))
    frame.cacheDisplay(in: frame.bounds, to: bitmap)
    try #require(bitmap.representation(using: .png, properties: [:])).write(to: URL(filePath: path))
  }
}

/// 截图自检：一块壁纸 + 一条假的菜单栏（24 高，浅 / 深），刘海岛摆在上面（画出来的刘海在菜单栏正中）
private struct IslandMenuBarStage<Content: View>: View {
  let dark: Bool
  @ViewBuilder let content: Content

  var body: some View {
    let chinese = Locale.current.language.languageCode == .chinese
    ZStack(alignment: .top) {
      LinearGradient(
        colors: dark
          ? [Color(red: 0.13, green: 0.15, blue: 0.24), Color(red: 0.27, green: 0.18, blue: 0.28)]
          : [Color(red: 0.62, green: 0.71, blue: 0.98), Color(red: 0.96, green: 0.73, blue: 0.82)],
        startPoint: .topLeading, endPoint: .bottomTrailing)
      HStack(spacing: 14) {
        Text(verbatim: "Safari").fontWeight(.semibold)
        Text(verbatim: chinese ? "文件" : "File")
        Text(verbatim: chinese ? "编辑" : "Edit")
        Spacer()
        Image(systemName: "wifi")
        Text(verbatim: "14:20")
      }
      .font(.system(size: 13))
      .foregroundStyle(dark ? Color.white : Color.black)
      .padding(.horizontal, 12)
      .frame(height: 24)
      .background(dark ? Color.black.opacity(0.35) : Color.white.opacity(0.7))
      content
    }
  }
}

// MARK: - 剪贴板的粘贴队列（第七轮体检 N9）

extension SnapshotProbeTests {
  /// 粘贴队列，图以 paste-queue- 开头，十几秒：
  ///   -only-testing:'KittyToolsTests/SnapshotProbeTests/pasteQueue()'
  /// 出：剪贴板多选三条时的 ⌘K（第一节里「排成队列」）、刘海岛上那一条（开始时的说明、「粘贴队列 2 / 5」收着和展开，都带「停止」）、
  /// 菜单栏图标右下角的角标（放大 4 倍：剩 4 条、剩 12 条、同时有新版本的圆点、和暂停 / 小锁比着看谁露）、设置 › 快捷键最上面那一节
  /// （「粘贴下一条」那一行和下面的灰字）；浅深
  @Test(.enabled(if: directory != nil)) func pasteQueue() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    let dir = FileManager.default.temporaryDirectory.appending(path: UUID().uuidString)
    try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: dir) }
    let store = try ClipboardStore(
      db: Database(path: ":memory:"), images: ImageStore(directory: dir))
    let chinese = Locale.current.language.languageCode == .chinese
    let texts =
      chinese
      ? ["张三", "zhangsan@example.com", "上海市徐汇区漕溪北路 88 号", "13800138000", "收件人信息"]
      : [
        "Jane Doe", "jane@example.com", "1 Infinite Loop, Cupertino", "(408) 555-0100",
        "Shipping info",
      ]
    for (index, text) in texts.enumerated() {
      var item = ClipItem(
        kind: .text, sourceName: "Safari", sourceBundleID: "com.apple.Safari",
        copiedAt: Date.now.addingTimeInterval(-Double(60 * (index + 1))))
      item.text = text
      store.record(item)
    }
    // ⌘K：勾了最上面三条
    let model = ClipboardPanelModel(store: store)
    for dark in [false, true] {
      model.reset()
      model.showsHistory = true
      model.showsSnippets = true
      model.multiSelection = Set(model.visibleItems.prefix(3).map(\.id))
      model.showsActions = true
      try snapshot(
        ClipboardPanelView(model: model),
        size: NSSize(
          width: ClipboardPanelView.width, height: ClipboardPanelView.height(for: model)),
        dark: dark, to: "\(out)/paste-queue-actions\(dark ? "-dark" : "").png")
    }
    // 刘海岛：开始时那一条（说明怎么用）、排到第 2 条（收着、展开）
    let entries = texts.map { text in
      let item = NSPasteboardItem()
      item.setString(text, forType: .string)
      return PasteQueue.Entry(items: [item], title: text)
    }
    var queue = PasteQueue(entries, written: 0)
    let start = queue.notice(hint: "每按一次 ⌘V 粘一条，粘完自动换下一条")
    _ = queue.paste()
    _ = queue.settle(changeCount: 0)
    let notch = Island.Geometry.notch(width: 200, height: 32)
    for dark in [false, true] {
      for (name, content, expanded) in [
        ("start", start, false), ("second", queue.notice(), false),
        ("second-expanded", queue.notice(), true),
      ] {
        let island = Island(
          showing: content, geometry: notch, actions: [Island.Action("停止") {}],
          expanded: expanded)
        try snapshot(
          IslandView(island: island), size: notch.windowSize, dark: dark,
          to: "\(out)/paste-queue-island-\(name)\(dark ? "-dark" : "").png")
      }
    }
    // 菜单栏图标的角标
    for dark in [false, true] {
      let path = "\(out)/paste-queue-badge\(dark ? "-dark" : "").png"
      try renderMenuBarBadges(dark: dark, to: path)
    }
    // 设置 › 快捷键最上面那一节
    let hotKeys = HotKeyCenter()
    for dark in [false, true] {
      try snapshot(
        HotkeysTab(center: hotKeys), size: NSSize(width: 590, height: 400), dark: dark,
        to: "\(out)/paste-queue-hotkeys\(dark ? "-dark" : "").png")
    }
  }

  /// 菜单栏图标右下角的几种角标并排（真的 BadgeDot，位置用 StatusItem 的 pauseFrame / badgeFrame），整张放大 4 倍画
  private func renderMenuBarBadges(dark: Bool, to path: String) throws {
    let cell = NSSize(width: 32, height: 24)
    let zoom: CGFloat = 4
    let states: [(corner: BadgeDot.Kind?, text: String, update: Bool)] = [
      (.queue, "4", false), (.queue, "12", false), (.queue, "3", true), (.paused, "", false),
      (.lock, "", false),
    ]
    let small = NSRect(
      x: 0, y: 0, width: cell.width * CGFloat(states.count), height: cell.height)
    let canvas = NSView(
      frame: NSRect(x: 0, y: 0, width: small.width * zoom, height: small.height * zoom))
    canvas.bounds = small
    let bar = NSBox(frame: small)
    bar.boxType = .custom
    bar.borderWidth = 0
    bar.fillColor =
      dark ? NSColor(white: 0.16, alpha: 1) : NSColor(white: 0.93, alpha: 1)
    canvas.addSubview(bar)
    let icon = StatusItem.colorIcon.size
    for (index, state) in states.enumerated() {
      let bounds = NSRect(
        x: cell.width * CGFloat(index), y: 0, width: cell.width, height: cell.height)
      let image = NSImageView(
        frame: NSRect(
          x: bounds.midX - icon.width / 2, y: bounds.midY - icon.height / 2, width: icon.width,
          height: icon.height))
      image.image = StatusItem.colorIcon
      canvas.addSubview(image)
      let local = NSRect(origin: .zero, size: cell)
      if let corner = state.corner {
        let dot = BadgeDot(corner)
        dot.text = state.text
        dot.frame = StatusItem.pauseFrame(icon: icon, in: local, flipped: false)
          .offsetBy(dx: bounds.minX, dy: 0)
        canvas.addSubview(dot)
      }
      if state.update {
        let dot = BadgeDot(.update)
        dot.frame = StatusItem.badgeFrame(icon: icon, in: local, flipped: false)
          .offsetBy(dx: bounds.minX, dy: 0)
        canvas.addSubview(dot)
      }
    }
    let window = NSWindow(
      contentRect: NSRect(origin: NSPoint(x: -20000, y: -20000), size: canvas.frame.size),
      styleMask: [.borderless], backing: .buffered, defer: false)
    window.appearance = NSAppearance(named: dark ? .darkAqua : .aqua)
    window.contentView = canvas
    window.orderFront(nil)
    for _ in 0..<3 { RunLoop.main.run(until: Date.now.addingTimeInterval(0.1)) }
    let bitmap = try #require(canvas.bitmapImageRepForCachingDisplay(in: canvas.bounds))
    canvas.cacheDisplay(in: canvas.bounds, to: bitmap)
    try #require(bitmap.representation(using: .png, properties: [:])).write(to: URL(filePath: path))
    window.orderOut(nil)
  }

  /// 设置的演示（2026-12-16 第 0 批）留下的：整行大卡（ThumbnailRow.Layout.largeCards）和行尾的试听钮（ⓘ 里的小舞台、
  /// 它们共用的部件 2026-12-21 删了），浅 / 深各一份，英文跑 -testLanguage en -testRegion US：
  /// -only-testing:'KittyToolsTests/SnapshotProbeTests/settingsDemosFoundation()'
  @Test(.enabled(if: directory != nil)) func settingsDemosFoundation() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()

    let cards = Form {
      Section {
        ThumbnailRow(
          title: Self.key("面板样式"),
          caption: Self.key("屏幕上方的列表"),
          info: Self.key("卡片样式固定在屏幕底部、横跨整块屏幕，「面板位置」「面板大小」只管列表。"),
          layout: .largeCards,
          options: ["list", "cards"],
          name: PanelStyleRow.name,
          selection: .constant("list")
        ) { style in
          LargeCardDesk {
            if style == "cards" {
              VStack {
                Spacer(minLength: 0)
                HStack(spacing: 4) {
                  ForEach([Color.blue, .green, .orange, .purple], id: \.self) { band in
                    VStack(spacing: 0) {
                      band.frame(height: 5)
                      Color(white: 0.94)
                    }
                    .frame(height: 22)
                    .clipShape(RoundedRectangle(cornerRadius: 2.5, style: .continuous))
                  }
                }
                .padding(4)
                .background(ThumbnailBlock(radius: 4))
                .padding(.horizontal, 10)
                .padding(.bottom, 5)
              }
            } else {
              VStack(alignment: .leading, spacing: 4) {
                ForEach(0..<4, id: \.self) { index in
                  Capsule()
                    .fill(index == 0 ? Style.brand.opacity(0.6) : Color(white: 0.72))
                    .frame(width: index == 0 ? 52 : 42, height: 3)
                }
              }
              .padding(8)
              .frame(width: 78, height: 46, alignment: .topLeading)
              .background(ThumbnailBlock(radius: 5))
            }
          }
        }
        SettingRow(
          title: Self.key("截图时播放快门声"),
          info: Self.key("拷贝、存储、钉图时响；还要 系统设置 › 声音 里的「播放用户界面音效」开着。截图翻译、识字不出声。")
        ) {
          AuditionButton(enabled: true) {}
          Toggle(String(localized: "截图时播放快门声"), isOn: .constant(true))
            .toggleStyle(.accentSwitch)
        }
      }
    }
    .formStyle(.grouped)
    .frame(width: 520, height: 260)

    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      try snapshot(
        cards, size: NSSize(width: 520, height: 260), dark: dark,
        to: "\(out)/demo-large-cards\(suffix).png")
    }
  }
}
