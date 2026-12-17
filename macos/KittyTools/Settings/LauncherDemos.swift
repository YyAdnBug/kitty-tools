// 设置 › 启动器的演示（2026-12-17「设置的演示」第 2 批，mac-whisker/settings.md「设置的演示」）。
// 启动器页只有一块舞台——页头下面钉着的 PreviewStage（静止时画面板出现在哪）；脚本命令子页也钉一块（SubpageForm(preview:)）。
// 停在下面这些行上时舞台换成这一行的画面（PreviewScene.launcher），一步步演，离开 0.3 s 回到静止帧：
// - 空搜索框里列出常用（开着时收藏下面列出常用，关着只列收藏）、搜索快捷指令、浏览器书签与历史（读每家开没开书签 / 浏览历史）
// - 文件搜索（权限对比：允许了搜得到这几个文件夹里的文件）、应用别名、网页搜索与快捷链接、命令和别名、启动器里的按键（⌘K）
// - 脚本命令（打关键词跑脚本、岛上看结果；子页里：怎么写、让 AI 来写、脚本文件夹、其他文件夹、拖进来导入）
// 「高级…」和详情页的放进行尾 ⓘ 的弹出框（D7）：呼出时切到英文输入法、清空使用记录、兜底搜索（网页搜索页和每一条的详情页）、
// 命令表右键的「在主界面显示」（命令和别名页的页头）；新建脚本的小表单里「结果给谁」「用什么写」是表单里一小块现画的预览。
// 一切是摆出来的：不读真的 App、书签、脚本和授权，不写偏好；每一段读它那一行的偏好，改了当场变。

import SwiftUI

/// 启动器页（含脚本命令子页）停在哪一行时舞台换成什么（PreviewScene.launcher）
enum LauncherPreview: Hashable {
  case frequent, shortcuts, browsers, fileSearch, aliases, webSearch, scripts, commands, keys
  case scriptsGuide, scriptsAI, scriptsFolder, scriptsOtherFolders, scriptsImport

  /// 一共几步（最后一步 = 静止帧）
  var last: Int {
    switch self {
    case .frequent, .fileSearch, .scriptsFolder, .scriptsOtherFolders: 1
    default: 2
    }
  }

  /// 走完这一步停多久（毫秒）
  func delay(after step: Int) -> Int { step == 1 && last > 1 ? 1100 : 1600 }
}

/// 几段里摆出来的启动器的行（行首色块同启动器里的种类色）
enum LauncherRows {
  static let app = SketchPanel.Row(tile: Style.Family.translate, symbol: "message.fill", width: 0.4)
  static let command = SketchPanel.Row(
    tile: Style.Family.command, symbol: "terminal.fill", width: 0.5)
  static let search = SketchPanel.Row(
    tile: Style.Family.search, symbol: "magnifyingglass", width: 0.45)
  static let favorite = SketchPanel.Row(
    tile: Style.Family.clipboard, symbol: "doc.on.clipboard.fill", width: 0.42, badge: "star.fill")
  static let favorite2 = SketchPanel.Row(
    tile: Style.Family.translate, symbol: "text.bubble.fill", width: 0.32, badge: "star.fill")
  static let frequent = SketchPanel.Row(
    tile: Style.Family.screenshot, symbol: "camera.fill", width: 0.36)
  static let frequent2 = SketchPanel.Row(tile: Style.Family.url, symbol: "globe", width: 0.5)
  static let shortcut = SketchPanel.Row(
    tile: Style.Family.screenshot, symbol: "square.stack.3d.up.fill", width: 0.45)
  static let bookmark = SketchPanel.Row(tile: Style.Family.url, symbol: "bookmark.fill", width: 0.5)
  static let bookmark2 = SketchPanel.Row(
    tile: Style.Family.url, symbol: "bookmark.fill", width: 0.36)
  static let history = SketchPanel.Row(
    tile: Style.Family.general, symbol: "clock.fill", width: 0.44)
  static let script = SketchPanel.Row(
    tile: Style.Family.command, symbol: "terminal.fill", width: 0.42)
  static let sharedScript = SketchPanel.Row(
    tile: Style.Family.command, symbol: "terminal.fill", width: 0.4, badge: "lock.fill")
  static let sharedScript2 = SketchPanel.Row(
    tile: Style.Family.command, symbol: "terminal.fill", width: 0.3, badge: "lock.fill")
  static let lock = SketchPanel.Row(tile: Style.Family.general, symbol: "lock.fill", width: 0.3)
}

/// 舞台上启动器那几段画什么（PreviewStage 给 step；静止帧 = 最后一步）
struct LauncherPreviewSketch: View {
  let scene: LauncherPreview
  let step: Int
  @AppStorage(Prefs.launcherShowsFrequent) private var showsFrequent = true
  @AppStorage(Prefs.launcherShortcuts) private var searchesShortcuts = true
  @AppStorage(Prefs.launcherBrowserBookmarks) private var bookmarkIDs = Prefs.defaultBookmarkIDs
  @AppStorage(Prefs.launcherBrowserHistory) private var historyIDs = ""
  @AppStorage(Prefs.launcherScripts) private var scriptsOn = true

  private var bookmarks: Bool { !Browsers.ids(bookmarkIDs).isEmpty }
  /// 浏览历史只在那一家书签也开着时才搜（设置页里「也搜浏览历史」缩在书签下面）
  private var history: Bool {
    let on = Browsers.ids(bookmarkIDs)
    return Browsers.ids(historyIDs).contains { on.contains($0) }
  }

  var body: some View {
    Group {
      switch scene {
      case .frequent: frequentStage
      case .shortcuts: shortcutsStage
      case .browsers: browsersStage
      case .fileSearch: fileSearchStage
      case .aliases: aliasesStage
      case .webSearch: webSearchStage
      case .scripts: scriptsStage
      case .commands: commandsStage
      case .keys: keysStage
      case .scriptsGuide: guideStage
      case .scriptsAI: aiStage
      case .scriptsFolder: folderStage
      case .scriptsOtherFolders: otherFoldersStage
      case .scriptsImport: importStage
      }
    }
    .animation(
      Style.Motion.settle.curve,
      value: ["\(showsFrequent)", "\(searchesShortcuts)", bookmarkIDs, historyIDs, "\(scriptsOn)"])
  }

  /// 面板在舞台上方正中（上沿 9）
  nonisolated private static func top(_ stage: CGSize, rows: Int, x: CGFloat = 0.5) -> CGPoint {
    CGPoint(x: max(stage.width * x, 100), y: 9 + SketchPanel.height(rows: rows) / 2)
  }

  private static func caption(_ text: Text) -> some View {
    StageCaption(text: text).stageSpot { CGPoint(x: $0.width / 2, y: $0.height - 10) }
  }

  /// 打字、出结果、按 ↩ 之后的样子：面板在上方，开出来的东西在右边（网页、App 的窗口），面板收走
  private func searchStage(
    query: String? = nil, keyword: String? = nil, typed: Bool = false, rows: [SketchPanel.Row],
    opens: Opens?, caption: Text
  ) -> some View {
    let opened = opens != nil && step >= 2
    return StagePlace {
      SketchPanel(
        query: step >= 1 ? query : nil, keyword: step >= 1 ? keyword : nil,
        typed: step >= 1 && typed, rows: step >= 1 ? rows : [], slots: 3, width: 180
      )
      .opacity(opened ? 0 : 1)
      .scaleEffect(opened ? 0.96 : 1)
      .stageSpot { Self.top($0, rows: 3) }
      if opened, let opens {
        Group {
          switch opens {
          case .window(let color): SketchWindow(bar: color)
          case .island(let symbol): SketchIslandLine(symbol: symbol)
          case .lock: SketchLocked()
          }
        }
        .transition(.scale(scale: 0.92).combined(with: .opacity))
        .stageSpot { size in
          switch opens {
          case .window: CGPoint(x: size.width / 2, y: 52)
          case .island: CGPoint(x: size.width / 2, y: 16)
          case .lock: CGPoint(x: size.width / 2, y: size.height / 2)
          }
        }
      }
      Self.caption(caption)
    }
  }

  /// 按 ↩ 之后开出来什么（stageSpot 在排版时读它：nonisolated）
  nonisolated enum Opens {
    /// 一扇窗口（标题栏的颜色）：App、网页
    case window(Color)
    /// 刘海下面一条结果
    case island(String)
    /// 锁屏
    case lock
  }

  private var frequentStage: some View {
    let rows =
      showsFrequent
      ? [
        LauncherRows.favorite, LauncherRows.favorite2, LauncherRows.frequent,
        LauncherRows.frequent2,
      ]
      : [LauncherRows.favorite, LauncherRows.favorite2]
    let caption: Text = .demoCaption(
      String(localized: "空搜索框"),
      result: showsFrequent ? String(localized: "收藏下面列出常用") : String(localized: "只列收藏"))
    return StagePlace {
      SketchPanel(rows: step >= 1 ? rows : [], selected: nil, slots: 4, width: 180)
        .stageSpot { Self.top($0, rows: 4) }
      Self.caption(caption)
    }
  }

  private var shortcutsStage: some View {
    searchStage(
      typed: true, rows: searchesShortcuts ? [LauncherRows.shortcut] : [],
      opens: searchesShortcuts ? .island("checkmark.circle.fill") : nil,
      caption: .demoCaption(
        String(localized: "打快捷指令的名字"),
        result: searchesShortcuts ? String(localized: "直接运行") : nil, unset: .off))
  }

  private var browsersStage: some View {
    let rows =
      bookmarks
      ? (history
        ? [LauncherRows.bookmark, LauncherRows.history, LauncherRows.bookmark2]
        : [LauncherRows.bookmark, LauncherRows.bookmark2])
      : []
    let caption: Text =
      !bookmarks
      ? .demoCaption(String(localized: "搜书签和浏览历史"), result: nil, unset: .off)
      : .demoCaption(
        String(localized: "打网页的名字"),
        result: history ? String(localized: "列出书签和去过的网页") : String(localized: "列出书签"))
    return searchStage(
      typed: true, rows: rows, opens: bookmarks ? .window(Style.Family.url) : nil, caption: caption)
  }

  private var fileSearchStage: some View {
    StagePlainCanvas(
      caption: .demoCaption(
        String(localized: "允许访问这些文件夹"), result: String(localized: "搜得到里面的文件"))
    ) {
      DemoPermissionCompare {
        DemoFileSearchStub(hasAccess: true).opacity(step >= 1 ? 1 : 0.2)
      } denied: {
        DemoFileSearchStub(hasAccess: false)
      }
      .frame(maxWidth: 360)
    }
  }

  private var aliasesStage: some View {
    searchStage(
      query: "wx", rows: [LauncherRows.app], opens: .window(Style.Family.translate),
      caption: .demoCaption(String(localized: "打别名 wx"), result: String(localized: "打开这个 App")))
  }

  private var webSearchStage: some View {
    searchStage(
      query: "kitty", keyword: "g", rows: [LauncherRows.search],
      opens: .window(Style.Family.search),
      caption: .demoCaption(String(localized: "打关键词 空格 内容"), result: String(localized: "用这个网站搜")))
  }

  private var scriptsStage: some View {
    searchStage(
      query: "tq", rows: scriptsOn ? [LauncherRows.script] : [],
      opens: scriptsOn ? .island("cloud.sun.fill") : nil,
      caption: .demoCaption(
        String(localized: "打脚本的关键词"), result: scriptsOn ? String(localized: "跑脚本，岛上看结果") : nil,
        unset: .off))
  }

  private var commandsStage: some View {
    searchStage(
      query: "lock", rows: [LauncherRows.lock], opens: .lock,
      caption: .demoCaption(String(localized: "打别名 lock"), result: String(localized: "锁屏")))
  }

  /// ⌘K：面板右下角长出操作菜单
  private var keysStage: some View {
    StagePlace {
      DemoKeyCombo(keys: ["⌘", "K"], held: step == 1, lit: step == 1)
        .scaleEffect(0.85)
        .stageSpot { CGPoint(x: max($0.width / 2 - 160, 44), y: 48) }
      SketchPanel(
        rows: [LauncherRows.app, LauncherRows.command, LauncherRows.search], slots: 3, width: 180
      )
      .stageSpot { Self.top($0, rows: 3) }
      if step >= 1 {
        SketchActionMenu(selected: step >= 2 ? 1 : 0)
          .transition(.scale(scale: 0.6, anchor: .topLeading).combined(with: .opacity))
          .stageSpot { size in
            let panel = Self.top(size, rows: 3)
            return CGPoint(x: panel.x + 90 + 8, y: panel.y + 14)
          }
      }
      Self.caption(.demoCaption(String(localized: "按 ⌘K"), result: String(localized: "看全部操作")))
    }
  }

  // MARK: 脚本命令子页

  /// 怎么写脚本：开头几行（#!、@kitty.…）一亮，启动器里就多了一条命令
  private var guideStage: some View {
    StagePlace {
      SketchScript(header: step >= 1)
        .stageSpot { CGPoint(x: max($0.width * 0.28, 70), y: 50) }
      Image(systemName: "arrow.right").font(.system(size: 12, weight: .bold))
        .foregroundStyle(step >= 2 ? Style.brand : .secondary)
        .stageSpot { CGPoint(x: $0.width * 0.45, y: 50) }
      SketchPanel(
        query: step >= 2 ? "hello" : nil, rows: step >= 2 ? [LauncherRows.script] : [], slots: 2
      )
      .stageSpot {
        CGPoint(x: min($0.width * 0.68, $0.width - 90), y: 9 + SketchPanel.height(rows: 2) / 2 + 12)
      }
      Self.caption(
        .demoCaption(String(localized: "开头写几行"), result: String(localized: "成了启动器里的一条命令")))
    }
  }

  /// 让 AI 来写：写法说明递给 AI（对话气泡），它写好的脚本落进脚本文件夹
  private var aiStage: some View {
    StagePlace {
      SketchScript(header: false, plain: true)
        .scaleEffect(step >= 1 ? 0.5 : 0.8)
        .opacity(step >= 1 ? 0 : 1)
        .stageSpot { size in
          step >= 1
            ? CGPoint(x: size.width * 0.42, y: 50) : CGPoint(x: max(size.width * 0.2, 50), y: 50)
        }
      Image(systemName: "sparkles")
        .font(.system(size: 16, weight: .semibold))
        .foregroundStyle(step >= 1 ? Style.onBrand : Style.brand)
        .frame(width: 46, height: 34)
        .background(
          RoundedRectangle(cornerRadius: 12, style: .continuous)
            .fill(step >= 1 ? Style.brand : Style.brand.opacity(0.15))
        )
        .stageSpot { CGPoint(x: $0.width * 0.42, y: 50) }
      SketchScript(header: true)
        .scaleEffect(step >= 2 ? 0.45 : 0.6)
        .opacity(step == 1 ? 1 : 0)
        .stageSpot { size in
          step >= 2 ? CGPoint(x: size.width * 0.72, y: 52) : CGPoint(x: size.width * 0.57, y: 44)
        }
      SketchFolder(landed: step >= 2)
        .stageSpot { CGPoint(x: $0.width * 0.72, y: 50) }
      Self.caption(
        .demoCaption(String(localized: "写法说明给 AI"), result: String(localized: "它写的脚本存进来")))
    }
  }

  private var folderStage: some View {
    StagePlainCanvas(
      caption: .demoCaption(String(localized: "新建脚本"), result: String(localized: "存进脚本文件夹"))
    ) {
      DemoFolderDrop(artifact: .document, progress: step >= 1 ? 1 : 0).frame(maxWidth: 360)
    }
  }

  /// 其他文件夹：云盘里共用的脚本文件夹，每台 Mac 的启动器里都列出（只读，带锁）
  private var otherFoldersStage: some View {
    StagePlainCanvas(
      caption: .demoCaption(String(localized: "共用文件夹里的脚本"), result: String(localized: "每台 Mac 都列出"))
    ) {
      HStack(spacing: 22) {
        Image(systemName: "folder.fill")
          .font(.system(size: 34))
          .symbolRenderingMode(.hierarchical)
          .foregroundStyle(Color(nsColor: .systemBlue))
          .overlay(alignment: .bottomTrailing) {
            Image(systemName: "icloud.fill").font(.system(size: 12))
              .foregroundStyle(Style.brand)
              .background(Circle().fill(Color(nsColor: .controlBackgroundColor)).padding(-2))
              .offset(x: 4, y: 3)
          }
        Image(systemName: "arrow.right").font(.system(size: 12, weight: .bold))
          .foregroundStyle(step >= 1 ? Style.brand : .secondary)
        SketchPanel(
          rows: step >= 1 ? [LauncherRows.sharedScript, LauncherRows.sharedScript2] : [],
          selected: nil, slots: 2, width: 150)
      }
    }
  }

  /// 拖脚本文件进来：落到虚线框里，先出一张看全文的单子，点了才导入
  private var importStage: some View {
    StagePlace {
      RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous)
        .strokeBorder(
          step >= 1 ? Style.brand : Color.secondary.opacity(0.5),
          style: StrokeStyle(lineWidth: 1, dash: [4, 3])
        )
        .frame(width: 150, height: 70)
        .opacity(step >= 2 ? 0 : 1)
        .stageSpot { CGPoint(x: $0.width * 0.6, y: 50) }
      if step >= 2 {
        SketchReview()
          .transition(.scale(scale: 0.9).combined(with: .opacity))
          .stageSpot { CGPoint(x: $0.width * 0.6, y: 50) }
      }
      SketchScript(header: false, plain: true)
        .scaleEffect(0.7)
        .overlay(alignment: .bottomTrailing) { StageCursor().offset(x: -6, y: -2) }
        .opacity(step >= 2 ? 0 : 1)
        .stageSpot { size in
          step >= 1
            ? CGPoint(x: size.width * 0.6, y: 50) : CGPoint(x: max(size.width * 0.25, 60), y: 54)
        }
      Self.caption(
        .demoCaption(String(localized: "拖进脚本文件"), result: String(localized: "看过全文再导入")))
    }
  }
}

/// 一扇窗口（App、网页）：标题栏一条颜色，下面几块
private struct SketchWindow: View {
  let bar: Color

  var body: some View {
    VStack(alignment: .leading, spacing: 5) {
      bar.opacity(0.85).frame(height: 8)
      VStack(alignment: .leading, spacing: 4) {
        Capsule().fill(.black.opacity(0.22)).frame(width: 70, height: 3)
        Capsule().fill(.black.opacity(0.14)).frame(width: 90, height: 3)
        Capsule().fill(.black.opacity(0.14)).frame(width: 56, height: 3)
      }
      .padding(.horizontal, 8)
      Spacer(minLength: 0)
    }
    .frame(width: 130, height: 72)
    .background(ThumbnailBlock(radius: 5))
    .clipShape(RoundedRectangle(cornerRadius: 5, style: .continuous))
  }
}

/// 锁屏：整块暗下去，正中一把锁
private struct SketchLocked: View {
  var body: some View {
    ZStack {
      Color.black.opacity(0.55)
      Image(systemName: "lock.fill").font(.system(size: 18, weight: .semibold)).foregroundStyle(
        .white)
    }
  }
}

/// ⌘K 的操作菜单：几行，选中的一条高亮
private struct SketchActionMenu: View {
  let selected: Int

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: 7, style: .continuous)
    VStack(alignment: .leading, spacing: 2) {
      ForEach(0..<4, id: \.self) { index in
        HStack(spacing: 4) {
          Circle().fill(.primary.opacity(0.3)).frame(width: 5)
          Capsule().fill(.primary.opacity(0.24)).frame(width: [40, 30, 46, 26][index], height: 3)
          Spacer(minLength: 0)
        }
        .padding(.horizontal, 4)
        .frame(height: 11)
        .background {
          if index == selected {
            RoundedRectangle(cornerRadius: 3, style: .continuous).fill(Style.selectedFill)
          }
        }
      }
    }
    .padding(4)
    .frame(width: 72)
    .background(.regularMaterial, in: shape)
    .overlay(shape.hairlineBorder())
    .shadow(color: .black.opacity(0.2), radius: 5, y: 2)
  }
}

/// 一个脚本文件：开头几行（header 亮着时那几行垫强调色），下面几道正文
struct SketchScript: View {
  var header: Bool
  /// 写法说明（不是脚本）：只有几道字
  var plain = false

  var body: some View {
    VStack(alignment: .leading, spacing: 4) {
      if plain {
        ForEach([0.8, 0.6, 0.7, 0.5], id: \.self) { width in
          Capsule().fill(.black.opacity(0.2)).frame(width: 60 * width, height: 3)
        }
      } else {
        VStack(alignment: .leading, spacing: 3) {
          HStack(spacing: 3) {
            Text(verbatim: "#!").font(.system(size: 7, weight: .bold, design: .monospaced))
            Capsule().fill(.black.opacity(0.35)).frame(width: 30, height: 2.5)
          }
          ForEach([34.0, 26.0], id: \.self) { width in
            HStack(spacing: 3) {
              Text(verbatim: "@").font(.system(size: 7, weight: .bold, design: .monospaced))
              Capsule().fill(Style.brand.opacity(0.8)).frame(width: width, height: 2.5)
            }
          }
        }
        .foregroundStyle(.black.opacity(0.7))
        .padding(3)
        .background(
          RoundedRectangle(cornerRadius: 3, style: .continuous)
            .fill(Style.brand.opacity(header ? 0.18 : 0)))
        Capsule().fill(.black.opacity(0.16)).frame(width: 44, height: 2.5).padding(.leading, 3)
        Capsule().fill(.black.opacity(0.16)).frame(width: 34, height: 2.5).padding(.leading, 3)
      }
    }
    .padding(7)
    .frame(width: 76, height: 62, alignment: .topLeading)
    .background(ThumbnailBlock(radius: 5))
  }
}

/// 一个文件夹：东西落进来时弹一下、右下角一个勾
private struct SketchFolder: View {
  let landed: Bool

  var body: some View {
    Image(systemName: "folder.fill")
      .font(.system(size: 34))
      .symbolRenderingMode(.hierarchical)
      .foregroundStyle(Color(nsColor: .systemBlue))
      .scaleEffect(landed ? 1.08 : 1)
      .overlay(alignment: .bottomTrailing) {
        if landed {
          Image(systemName: "checkmark.circle.fill").font(.system(size: 12))
            .foregroundStyle(Style.brand)
            .background(Circle().fill(Color(nsColor: .controlBackgroundColor)).padding(1))
            .offset(x: 3, y: 2)
            .transition(.scale.combined(with: .opacity))
        }
      }
      .animation(Style.Motion.pop.curve, value: landed)
  }
}

/// 导入前看一眼的那张单子：几道等宽的正文、右下角一个强调色的按钮
private struct SketchReview: View {
  var body: some View {
    let shape = RoundedRectangle(cornerRadius: 8, style: .continuous)
    VStack(alignment: .leading, spacing: 4) {
      Capsule().fill(.primary.opacity(0.4)).frame(width: 70, height: 3.5)
      VStack(alignment: .leading, spacing: 3) {
        ForEach([60.0, 80.0, 50.0], id: \.self) { width in
          Capsule().fill(.primary.opacity(0.18)).frame(width: width, height: 2.5)
        }
      }
      .padding(5)
      .frame(maxWidth: .infinity, alignment: .leading)
      .background(Style.hoverFill, in: RoundedRectangle(cornerRadius: 4, style: .continuous))
      HStack {
        Spacer()
        Capsule().fill(Style.brand).frame(width: 30, height: 9)
      }
    }
    .padding(8)
    .frame(width: 150, height: 74)
    .background(.regularMaterial, in: shape)
    .overlay(shape.hairlineBorder())
    .shadow(color: .black.opacity(0.18), radius: 5, y: 2)
  }
}

// MARK: ⓘ 弹出框里的（「高级…」、详情页）

/// 呼出时切到英文输入法：菜单栏右边的输入法标记，启动器出来时换成英文、收起后换回来；关着时还在拼音、打字先出候选
struct RomanInputDemo: View {
  let on: Bool
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 2, staged: staged) { step in
      let open = step == 1
      let caption: Text = .demoCaption(
        String(localized: "呼出启动器"), result: on ? String(localized: "切到英文，离开恢复") : nil, unset: .off)
      VStack(spacing: 6) {
        DemoDesk(window: 0, menuBar: 12) { size in
          ZStack(alignment: .topLeading) {
            // 菜单栏右边的输入法标记
            Text(verbatim: open && on ? "A" : "拼")
              .font(.system(size: 8.5, weight: .semibold))
              .foregroundStyle(.white)
              .frame(width: 15, height: 11)
              .background(.black.opacity(0.75), in: RoundedRectangle(cornerRadius: 2.5))
              .position(x: size.width - 16, y: 6.5)
            SketchPanel(query: open ? "ni" : nil, rows: [], slots: 1, width: 130)
              .overlay(alignment: .bottomLeading) {
                // 拼音输入法开着：打的字先出一排候选
                if open && !on {
                  HStack(spacing: 4) {
                    ForEach(0..<4, id: \.self) { _ in
                      Capsule().fill(.primary.opacity(0.35)).frame(width: 10, height: 3)
                    }
                  }
                  .padding(.horizontal, 6)
                  .frame(height: 12)
                  .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 3))
                  .offset(x: 20, y: 8)
                }
              }
              .opacity(open ? 1 : 0)
              .position(x: size.width / 2, y: 34)
          }
        }
        .clipShape(RoundedRectangle(cornerRadius: 6, style: .continuous))
        .padding(.horizontal, 10)
        caption.font(.caption).lineLimit(1).minimumScaleFactor(0.85)
      }
      .padding(.vertical, 8)
    }
  }
}

/// 清空使用记录：用过的（常用）都落进废纸篓，带星的收藏留着
struct ClearUsageDemo: View {
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 1, staged: staged) { step in
      DemoCanvas(caption: "清空 → 常用从头学，收藏不动") {
        DemoTimeline(
          entries: ClipboardPreviewSketch.entries(dropping: 6, starred: [1, 4]),
          shift: step >= 1 ? 1 : 0, showsCutoff: false)
      }
    }
  }
}

/// 兜底搜索：搜不到本地的东西时，开着兜底的搜索接着列出来；「有本地结果时也显示」开着时有本地结果也列在后面。
/// 详情页（engine）演这一条在不在兜底里
struct FallbackDemo: View {
  enum Mode {
    /// 网页搜索页「有本地结果时也显示兜底搜索」
    case always(Bool)
    /// 某一条的详情页「没有本地结果时用它兜底」
    case engine(Bool)
  }

  let mode: Mode
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: last, staged: staged) { step in
      VStack(spacing: 6) {
        SketchPanel(
          query: step >= 1 ? (step >= 2 ? "note" : "xyz") : nil, rows: rows(step), slots: 3,
          width: 190
        )
        .scaleEffect(0.82)
        .frame(height: 62)
        caption(step).font(.caption).lineLimit(1).minimumScaleFactor(0.85)
      }
      .padding(.vertical, 8)
    }
  }

  private var last: Int {
    if case .always = mode { 2 } else { 1 }
  }

  /// 这一条（详情页）亮着强调色的那一行
  private static let this = SketchPanel.Row(
    tile: Style.Family.search, symbol: "magnifyingglass", width: 0.5, badge: "checkmark")

  private func rows(_ step: Int) -> [SketchPanel.Row] {
    switch (mode, step) {
    case (_, 0): []
    case (.always, 1): [LauncherRows.search, LauncherRows.search]
    case (.always(let shows), _):
      shows ? [LauncherRows.app, LauncherRows.search, LauncherRows.search] : [LauncherRows.app]
    case (.engine(let on), _): on ? [Self.this, LauncherRows.search] : [LauncherRows.search]
    }
  }

  private func caption(_ step: Int) -> Text {
    switch (mode, step) {
    case (.always(let shows), 2):
      .demoCaption(
        String(localized: "有本地结果"),
        result: shows ? String(localized: "也列兜底搜索") : String(localized: "只列本地的"))
    case (.always, _):
      .demoCaption(String(localized: "没有本地结果"), result: String(localized: "开着兜底的接着搜"))
    case (.engine(let on), _):
      .demoCaption(
        String(localized: "没有本地结果"), result: on ? String(localized: "用它搜") : nil, unset: .off)
    }
  }
}

/// 命令表右键「在主界面显示」：右键一行出菜单、勾上，主界面里多一格
struct HomePinDemo: View {
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 2, staged: staged) { step in
      DemoCanvas(caption: "右键 › 在主界面显示 → 主界面多一格") {
        HStack(spacing: 22) {
          // 命令表的一行 + 右键菜单
          HStack(spacing: 5) {
            KindTile(symbol: "lock.fill", color: Style.Family.general, size: 14)
            Capsule().fill(.primary.opacity(0.3)).frame(width: 40, height: 3)
            Spacer(minLength: 0)
            DemoToggleIndicator(isOn: true).scaleEffect(0.7)
          }
          .padding(.horizontal, 6)
          .frame(width: 110, height: 22)
          .background(Style.selectedFill, in: RoundedRectangle(cornerRadius: 5, style: .continuous))
          .overlay(alignment: .bottomTrailing) {
            if step >= 1 {
              VStack(alignment: .leading, spacing: 3) {
                HStack(spacing: 3) {
                  Image(systemName: "checkmark").font(.system(size: 6, weight: .bold))
                    .foregroundStyle(Style.brand)
                    .opacity(step >= 2 ? 1 : 0)
                  Capsule().fill(Style.brand.opacity(0.8)).frame(width: 34, height: 3)
                }
                Capsule().fill(.primary.opacity(0.24)).frame(width: 30, height: 3).padding(
                  .leading, 9)
              }
              .padding(5)
              .background(
                .regularMaterial, in: RoundedRectangle(cornerRadius: 5, style: .continuous)
              )
              .overlay(RoundedRectangle(cornerRadius: 5, style: .continuous).hairlineBorder())
              .offset(x: -14, y: 24)
              .transition(.opacity)
            }
          }
          // 主界面：一格一格
          let tiles: [(String, Color)] = [
            ("doc.on.clipboard.fill", Style.Family.clipboard),
            ("magnifyingglass", Style.Family.search),
            ("text.bubble.fill", Style.Family.translate),
            ("camera.fill", Style.Family.screenshot),
            ("record.circle", Style.Family.screenshot),
          ]
          LazyVGrid(
            columns: Array(repeating: GridItem(.fixed(20), spacing: 4), count: 3), spacing: 4
          ) {
            ForEach(tiles.indices, id: \.self) {
              KindTile(symbol: tiles[$0].0, color: tiles[$0].1, size: 18)
            }
            KindTile(symbol: "lock.fill", color: Style.Family.general, size: 18)
              .overlay(
                RoundedRectangle(cornerRadius: 5, style: .continuous)
                  .strokeBorder(Style.brand, lineWidth: 1.5).padding(-2.5)
              )
              .scaleEffect(step >= 2 ? 1 : 0.4)
              .opacity(step >= 2 ? 1 : 0)
          }
          .frame(width: 68)
          .padding(5)
          .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 7, style: .continuous))
        }
      }
    }
  }
}

/// 新建脚本小表单里那一块：左边脚本文件（用什么写：开头那一行），右边跑完结果去哪（结果给谁）
struct ScriptModePreview: View {
  let mode: ScriptCommand.Mode
  let language: ScriptLibrary.Language
  var staged: Int? = nil

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous)
    DemoStepper(last: 1, staged: staged) { step in
      VStack(spacing: 6) {
        HStack(spacing: 16) {
          file
          Image(systemName: "arrow.right").font(.system(size: 11, weight: .bold))
            .foregroundStyle(step >= 1 ? Style.brand : .secondary)
          result.opacity(step >= 1 ? 1 : 0).scaleEffect(step >= 1 ? 1 : 0.92)
            .frame(width: 140, height: 56)
        }
        .frame(maxHeight: .infinity)
        Text.demoCaption(String(localized: "跑脚本"), result: NewScriptSheet.modeTitle(mode))
          .font(.caption).lineLimit(1).minimumScaleFactor(0.85)
      }
      .padding(.vertical, 8)
    }
    .frame(height: 104)
    .frame(maxWidth: .infinity)
    .background(Color(nsColor: .controlBackgroundColor), in: shape)
    .overlay(shape.hairlineBorder())
    .accessibilityHidden(true)
  }

  /// 脚本文件：用什么写的符号 + 开头那一行
  private var file: some View {
    VStack(alignment: .leading, spacing: 4) {
      Image(systemName: Self.symbol(language)).font(.system(size: 12, weight: .semibold))
        .foregroundStyle(Style.Family.command)
      Text(verbatim: language.shebang)
        .font(.system(size: 6.5, design: .monospaced))
        .foregroundStyle(.black.opacity(0.7))
        .lineLimit(1)
        .truncationMode(.middle)
      Capsule().fill(.black.opacity(0.16)).frame(width: 40, height: 2.5)
      Capsule().fill(.black.opacity(0.16)).frame(width: 30, height: 2.5)
    }
    .padding(7)
    .frame(width: 90, height: 56, alignment: .topLeading)
    .background(ThumbnailBlock(radius: 5))
  }

  static func symbol(_ language: ScriptLibrary.Language) -> String {
    switch language {
    case .zsh: "terminal.fill"
    case .javascript: "curlybraces"
    case .applescript: "applescript.fill"
    case .python: "chevron.left.forwardslash.chevron.right"
    }
  }

  @ViewBuilder private var result: some View {
    switch mode {
    case .island: SketchIslandLine(symbol: "checkmark.circle.fill")
    case .paste: SketchDocument(pasted: .plain, size: CGSize(width: 100, height: 56))
    case .copy:
      Image(systemName: "doc.on.clipboard.fill").font(.system(size: 22))
        .foregroundStyle(Style.Family.clipboard)
    case .full:
      SketchPanel(query: "tq", rows: [], slots: 2, width: 130)
        .overlay(alignment: .topLeading) {
          VStack(alignment: .leading, spacing: 3) {
            ForEach([70.0, 90.0, 56.0, 80.0], id: \.self) { width in
              Capsule().fill(.primary.opacity(0.3)).frame(width: width, height: 2.5)
            }
          }
          .padding(.top, 24)
          .padding(.leading, 10)
        }
        .scaleEffect(0.8)
    case .list:
      SketchPanel(
        query: "tq", rows: [LauncherRows.script, LauncherRows.script], slots: 2, width: 130
      )
      .scaleEffect(0.8)
    case .none:
      Image(systemName: "checkmark.circle").font(.system(size: 20))
        .foregroundStyle(.secondary)
    }
  }
}
