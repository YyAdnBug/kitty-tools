// 设置 › 快捷键在右边演示窗格里的画面（2026-12-18 右侧窗格推到全部页，骨架在 SettingsDemoPane.swift，共用小件在 PaneParts.swift）。
// 画按下组合键以后出现的那块东西：右下角一排键帽（照这一行现在的键），按下去，画面换成它打开的那一块——剪贴板、启动器、翻译浮窗、
// 便签、主界面直接借那几页窗格里写实的画面（ClipboardPane / LauncherPane / TranslatePane / NotesPane / GeneralPane，没停在行上的
// 样子）；截图、录屏那几个是框选的样子；别的是一块带它图标和名字的小面板。停在哪一行：
// - 每个全局快捷键（.paneRow(.hotkeysPanels, detail: 动作)）：按它的键 → 打开它
// - 截图时：标注工具 / 出图和操作（每一行 detail 是 ShotKey）：框住一块，按那个键 → 工具栏上换到那个工具、框里画一笔；
//   钉图那一类：截好的那块浮起来钉在屏幕上；别的出图键：截好的那块旁边一句结果
// - 输密码时加按 ⌃（过程）：别的 App 的密码框拿着键盘，按 ⌥C 没反应；开着时加按 ⌃ 照样打开
// - 面板里的按键：速查表那扇窗口
// - 鼠标按键（detail 是 MouseButton.key）：一只鼠标，按那颗键 → 设的动作
// - 在这些 App 里停用：名单里的 App 在前台，按快捷键交给它
// 一切是摆出来的：不发键、不读真的鼠标、不写偏好；键帽照偏好现读（同录制框）。

import SwiftUI

struct HotkeysPane: View {
  let item: SettingsItem?
  /// 全局快捷键那几行是 HotKeyAction 的 rawValue，截图时的几行是 ShotKey 的 rawValue，鼠标按键是 MouseButton.key
  let detail: String?
  /// 过程类演到第几步（SettingsPaneCard 给；不是过程的行一直是 0）
  let step: Int
  @AppStorage(Prefs.hotkeysSecureInputFallback) private var secureInputFallback = true
  @AppStorage(Prefs.mouseButtonBindings) private var mouseText = ""
  @AppStorage(Prefs.homeHidden) private var homeHidden = ""
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  /// 画面里能被指的几块
  enum Spot: Hashable { case keys, shot, toolbar, password, sheet, mouse, blocked }

  private static let size = SettingsPaneCard.picture

  /// 这一页停着时画哪一样
  private enum Scene {
    case global(HotKeyAction)
    case shot(ShotKey)
    case secure, sheet, blocked
    case mouse(MouseButton)
  }

  private static func scene(_ item: SettingsItem?, detail: String?) -> Scene {
    switch item {
    case .hotkeysPanels?:
      if let action = detail.flatMap(HotKeyAction.init(rawValue:)) { return .global(action) }
      return .sheet
    case .hotkeysShotTools?: return .shot(detail.flatMap(ShotKey.init(rawValue:)) ?? .rectangle)
    case .hotkeysShotOutput?: return .shot(detail.flatMap(ShotKey.init(rawValue:)) ?? .pin)
    case .hotkeysSecureInput?: return .secure
    case .hotkeysMouse?: return .mouse(detail.flatMap(MouseButton.init(key:)) ?? Self.middle)
    case .hotkeysBlocked?: return .blocked
    default: return .global(Self.rest)
    }
  }

  /// 没停在哪一行时：第一节第一个快捷键（剪贴板）
  private static var rest: HotKeyAction { HotKeyAction.sections.first?.actions.first ?? .clipboard }
  private static let middle = MouseButton(number: 3)!

  // MARK: 每一行怎么讲

  static func point(_ item: SettingsItem?, detail: String?) -> PanePoint {
    switch scene(item, detail: detail) {
    case .global(let action):
      var point = PanePoint(
        title: action.titleResource, spot: Spot.keys, tag: "快捷键",
        note: "还没设键：点右边的录制框按下新组合；右键这一行可以选在不在主界面显示。", beats: [700, 250, 2200])
      if let keys = action.hotKey?.display {
        point.note = "在任何 App 里按 \(keys) 打开它；右键这一行可以选在不在主界面显示。"
      }
      // 没停在哪一行时只摆打开以后的样子，不演（平时静止）
      if item == nil {
        point.title = "快捷键现在的样子"
        point.beats = []
      }
      return point
    case .shot(let key):
      var point = PanePoint(
        title: "\(key.title)", spot: Spot.shot, tag: "截好的这块", note: "只在截图框选和标注里有效，单个键也行。",
        beats: [700, 250, 2000])
      if key.tool != nil {
        point.spot = Spot.toolbar
        point.tag = "标注工具"
      }
      return point
    case .secure:
      return PanePoint(
        spot: Spot.password, tag: "密码框", note: "别的 App 在输密码时，只带 ⌥ 的快捷键加按 ⌃ 照样能用。",
        beats: [700, 900, 300, 2000])
    case .sheet:
      return PanePoint(spot: Spot.sheet, tag: "速查表", note: "剪贴板、启动器、翻译浮窗和截图里按什么键，都在速查表里。")
    case .mouse(let button):
      return PanePoint(
        title: "\(button.display)", spot: Spot.mouse, tag: "鼠标",
        note: "按一下就做设的动作，在所有 App 里都归 Kitty Tools；左右键不能设。", beats: [700, 250, 2000])
    case .blocked:
      return PanePoint(
        spot: Spot.blocked, tag: "名单里的 App", note: "名单里的 App 在前台时，快捷键交给它；也可以只停其中几个。",
        beats: [700, 300, 2000])
    }
  }

  // MARK: 画面

  var body: some View {
    let scene = Self.scene(item, detail: detail)
    ZStack(alignment: .topLeading) {
      switch scene {
      case .global(let action): globalScene(action)
      case .shot(let key): shotScene(key)
      case .secure: secureScene
      case .sheet: sheetScene
      case .mouse(let button): mouseScene(button)
      case .blocked: blockedScene
      }
    }
    .frame(width: Self.size.width, height: Self.size.height, alignment: .topLeading)
    .clipped()
    .animation(
      reduceMotion ? nil : Style.Motion.settle.curve,
      value: ["\(secureInputFallback)", mouseText, homeHidden]
    )
    .accessibilityHidden(true)
  }

  /// 按下去了（键帽沉一下）、打开了；没停在哪一行时摆打开以后的样子
  private var pressed: Bool { item != nil && step == 1 }
  private var opened: Bool { item == nil || step >= 2 }

  // MARK: 全局快捷键

  private func globalScene(_ action: HotKeyAction) -> some View {
    let caps = action.hotKey.map { KeyCombo.caps($0.display) } ?? []
    return ZStack(alignment: .topLeading) {
      // 没设键的（全部便签、主界面…）也画它打开的样子：从菜单栏、启动器也能打开
      if opened {
        result(action).transition(.opacity)
      } else {
        PaneDesk()
      }
      keyStrip(caps).offset(x: Self.size.width - 8 - stripWidth(caps), y: Self.size.height - 28)
    }
  }

  /// 右下角一排键帽：照这一行现在的键；没设键时一个问号
  private func keyStrip(_ caps: [String]) -> some View {
    HStack(spacing: 2) {
      if caps.isEmpty {
        PaneKey(text: "?")
        Text("未设置").font(.system(size: 7)).foregroundStyle(.secondary).padding(.leading, 2)
      } else {
        ForEach(Array(caps.enumerated()), id: \.offset) { _, cap in
          PaneKey(text: cap, primary: opened, pressed: pressed)
        }
      }
    }
    .padding(4)
    .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 5, style: .continuous))
    .overlay(RoundedRectangle(cornerRadius: 5, style: .continuous).hairlineBorder())
    .shadow(color: .black.opacity(0.2), radius: 4, y: 2)
    // 按的键一直看得清：指着截图里那一块时也不淡
    .paneSpot(Spot.keys, also: [Spot.shot, Spot.toolbar])
  }

  /// 键帽那一条大概多宽（摆在右下角用）
  private func stripWidth(_ caps: [String]) -> CGFloat {
    caps.isEmpty ? 52 : CGFloat(caps.count) * 14 + CGFloat(caps.map(\.count).reduce(0, +)) * 3 + 8
  }

  /// 这个动作打开的那一块：有窗格画面的借过来（没停在行上的样子；里面不另淡、不另描），截图录屏是框选，别的是一块小面板
  @ViewBuilder private func result(_ action: HotKeyAction) -> some View {
    Group {
      switch action {
      case .clipboard, .pasteNext, .snippets: ClipboardPane(item: nil, step: 0)
      case .launcher: LauncherPane(item: nil, detail: nil, step: 0)
      case .selectionTranslate, .inputTranslate, .translateReplace:
        TranslatePane(item: nil, detail: nil, step: 0)
      case .screenshotTranslate: TranslatePane(item: .translateOverlay, detail: nil, step: 0)
      case .noteCapture, .noteFromSelection: NotesPane(item: .notesKeys, step: 2)
      case .noteAll: NotesPane(item: .notesOpenAll, step: 0)
      case .noteDeck, .noteNew: NotesPane(item: nil, step: 0)
      case .home: GeneralPane(item: nil, detail: nil, step: 0)
      case .screenshot, .screenshotLastRegion, .delayedScreenshot, .recognizeText, .screenRecord:
        selection(record: action == .screenRecord)
      default: generic(action)
      }
    }
    .environment(\.paneSpot, nil)
  }

  /// 框选：四周压暗，中间框住一块（四角白点），截图是尺寸胶囊，录屏是红色的录制钮
  private func selection(record: Bool) -> some View {
    let frame = CGRect(x: 40, y: 34, width: 150, height: 92)
    return ZStack(alignment: .topLeading) {
      PaneDesk()
      photoWindow.offset(x: 30, y: 24)
      Self.dimmed(around: frame)
      Rectangle().strokeBorder(.white, lineWidth: 1)
        .frame(width: frame.width, height: frame.height)
        .overlay {
          ZStack {
            ForEach(0..<4, id: \.self) { corner in
              Circle().fill(.white).frame(width: 4, height: 4)
                .frame(
                  maxWidth: .infinity, maxHeight: .infinity,
                  alignment: [.topLeading, .topTrailing, .bottomLeading, .bottomTrailing][corner])
            }
          }
          .padding(-2)
        }
        .offset(x: frame.minX, y: frame.minY)
      HStack(spacing: 3) {
        if record {
          Circle().fill(Color(nsColor: .systemRed)).frame(width: 7, height: 7)
          Text("录屏").font(.system(size: 7, weight: .semibold))
        } else {
          Text(verbatim: "1280 × 786").font(.system(size: 7, weight: .medium)).monospacedDigit()
        }
      }
      .foregroundStyle(.white)
      .padding(.horizontal, 5)
      .frame(height: 13)
      .background(Color.black.opacity(0.7), in: Capsule())
      .offset(x: frame.minX, y: frame.maxY + 5)
    }
  }

  /// 被框的那扇窗口：一张风景照
  private var photoWindow: some View {
    PaneWindow(title: Text(verbatim: "IMG_2048.HEIC"), size: CGSize(width: 180, height: 118)) {
      PanePhoto()
    }
  }

  /// 框外压暗
  static func dimmed(around frame: CGRect) -> some View {
    Color.black.opacity(0.32)
      .mask {
        Rectangle().overlay(alignment: .topLeading) {
          Rectangle().frame(width: frame.width, height: frame.height)
            .offset(x: frame.minX, y: frame.minY)
            .blendMode(.destinationOut)
        }
        .compositingGroup()
      }
      .frame(width: size.width, height: size.height)
  }

  /// 别的动作：屏幕中间一块小面板，它的色块和名字
  private func generic(_ action: HotKeyAction) -> some View {
    ZStack {
      PaneDesk()
      HStack(spacing: 8) {
        KindTile(symbol: action.symbol, color: action.color, size: 26)
        VStack(alignment: .leading, spacing: 3) {
          Text(verbatim: action.rowTitle).font(.system(size: 9, weight: .semibold)).lineLimit(1)
          if let feature = action.feature {
            Text(verbatim: feature.title).font(.system(size: 7.5)).foregroundStyle(.secondary)
          }
        }
      }
      .padding(10)
      .frame(width: 156, alignment: .leading)
      .background(
        Color(nsColor: .windowBackgroundColor),
        in: RoundedRectangle(cornerRadius: 10, style: .continuous)
      )
      .overlay(RoundedRectangle(cornerRadius: 10, style: .continuous).hairlineBorder())
      .shadow(color: .black.opacity(0.25), radius: 8, y: 3)
      .offset(y: -10)
    }
  }

  // MARK: 截图时

  private func shotScene(_ key: ShotKey) -> some View {
    let frame = CGRect(x: 30, y: 28, width: 132, height: 84)
    let pinned = key == .pin && opened
    let caps = key.label.map(KeyCombo.caps) ?? []
    return ZStack(alignment: .topLeading) {
      PaneDesk()
      photoWindow.offset(x: 18, y: 20)
      if !pinned { Self.dimmed(around: frame) }
      ZStack(alignment: .topLeading) {
        Color.clear
        if opened, let tool = key.tool { mark(tool, in: frame.size) }
      }
      .frame(width: frame.width, height: frame.height)
      .overlay(Rectangle().strokeBorder(.white, lineWidth: pinned ? 0 : 1))
      .background {
        if pinned { PanePhoto().offset(x: -12, y: -21) }
      }
      .clipShape(RoundedRectangle(cornerRadius: pinned ? 4 : 0, style: .continuous))
      .shadow(color: .black.opacity(pinned ? 0.35 : 0), radius: 8, y: 4)
      .overlay(alignment: .topTrailing) {
        if pinned {
          Image(systemName: "pin.fill").font(.system(size: 8, weight: .semibold))
            .foregroundStyle(Style.brand).offset(x: 3, y: -4)
        }
      }
      .scaleEffect(pinned ? 0.92 : 1)
      .paneSpot(Spot.shot)
      .offset(x: frame.minX + (pinned ? 30 : 0), y: frame.minY + (pinned ? -6 : 0))
      if !pinned {
        toolbar(key).offset(x: frame.minX, y: frame.maxY + 5)
      }
      if opened, key.tool == nil, !pinned {
        outputToast(key).offset(x: frame.minX + 6, y: frame.minY + 6)
      }
      keyStrip(caps).offset(x: Self.size.width - 8 - stripWidth(caps), y: Self.size.height - 28)
    }
  }

  /// 截图工具栏：七样工具 | 钉图、存储、拷贝；按的那个键对应的那一格亮
  private func toolbar(_ key: ShotKey) -> some View {
    let tools: [ShotKey] = [.rectangle, .ellipse, .arrow, .pen, .text, .counter, .mosaic]
    let shown = tools.contains(key) || key.tool == nil ? tools : Array(tools.prefix(6)) + [key]
    return HStack(spacing: 2) {
      ForEach(shown, id: \.self) { toolButton($0, lit: $0 == key && opened) }
      Rectangle().fill(.primary.opacity(0.15)).frame(width: 0.5, height: 10).padding(.horizontal, 1)
      ForEach([ShotKey.pin, .save, .copy], id: \.self) { toolButton($0, lit: $0 == key && opened) }
    }
    .padding(3)
    .background(
      Color(nsColor: .windowBackgroundColor),
      in: RoundedRectangle(cornerRadius: 5, style: .continuous)
    )
    .overlay(RoundedRectangle(cornerRadius: 5, style: .continuous).hairlineBorder())
    .shadow(color: .black.opacity(0.2), radius: 4, y: 2)
    .paneSpot(Spot.toolbar)
  }

  private func toolButton(_ key: ShotKey, lit: Bool) -> some View {
    Image(systemName: key.symbol).font(.system(size: 7, weight: .medium))
      .foregroundStyle(
        lit ? AnyShapeStyle(Style.onBrand) : AnyShapeStyle(Color(nsColor: .labelColor).opacity(0.7))
      )
      .frame(width: 12, height: 11)
      .background(
        lit ? Style.brand : .clear, in: RoundedRectangle(cornerRadius: 3, style: .continuous))
  }

  /// 按了标注工具的键：框里画一笔（强调色）
  @ViewBuilder private func mark(_ tool: Annotation.Tool, in size: CGSize) -> some View {
    let red = Color(nsColor: .systemRed)
    switch tool {
    case .rectangle:
      RoundedRectangle(cornerRadius: 1.5).strokeBorder(red, lineWidth: 1.8)
        .frame(width: 56, height: 30).offset(x: 40, y: 26)
    case .ellipse:
      Ellipse().strokeBorder(red, lineWidth: 1.8).frame(width: 56, height: 32).offset(x: 40, y: 24)
    case .highlighter:
      Capsule().fill(Color(nsColor: .systemYellow).opacity(0.5)).frame(width: 70, height: 9)
        .offset(x: 30, y: 38)
    case .text:
      Text("看这里").font(.system(size: 11, weight: .bold)).foregroundStyle(red).offset(x: 40, y: 30)
    case .counter:
      Text(verbatim: "1").font(.system(size: 8, weight: .bold)).foregroundStyle(.white)
        .frame(width: 14, height: 14).background(red, in: Circle()).offset(x: 56, y: 32)
    case .mosaic:
      Image(systemName: "checkerboard.rectangle").font(.system(size: 26)).foregroundStyle(.gray)
        .offset(x: 50, y: 24)
    default:
      Image(systemName: tool.symbol).font(.system(size: 28, weight: .semibold))
        .foregroundStyle(red).offset(x: 48, y: 22)
    }
  }

  /// 出图的键：截好的那块里一句结果（已拷贝、已存储、识字…）
  private func outputToast(_ key: ShotKey) -> some View {
    HStack(spacing: 3) {
      Image(systemName: key.symbol).font(.system(size: 7, weight: .semibold))
      Text(verbatim: key.title).font(.system(size: 7.5, weight: .medium)).lineLimit(1)
    }
    .foregroundStyle(.white)
    .padding(.horizontal, 6)
    .frame(height: 15)
    .background(Color.black.opacity(0.65), in: Capsule())
    .transition(.opacity)
  }

  // MARK: 输密码时加按 ⌃

  /// 第 1 步按 ⌥C 没反应（打叉）；第 2 步加按 ⌃；第 3 步开着时剪贴板面板出来，关着照样打叉
  private var secureScene: some View {
    let withControl = step >= 2
    let caps = withControl ? ["⌃", "⌥", "C"] : ["⌥", "C"]
    let works = withControl && secureInputFallback && step >= 3
    let refused = step == 1 || (withControl && !secureInputFallback && step >= 3)
    return ZStack(alignment: .topLeading) {
      PaneDesk()
      loginWindow.offset(x: 14, y: 22)
      if works {
        miniPanel.offset(x: 122, y: 34).transition(.scale(scale: 0.92).combined(with: .opacity))
      }
      HStack(spacing: 2) {
        ForEach(Array(caps.enumerated()), id: \.offset) { _, cap in
          PaneKey(text: cap, primary: works, pressed: step == 1 || step == 2)
        }
      }
      .padding(4)
      .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 5, style: .continuous))
      .overlay(RoundedRectangle(cornerRadius: 5, style: .continuous).hairlineBorder())
      .overlay(alignment: .topTrailing) {
        if refused {
          Image(systemName: "xmark.circle.fill").font(.system(size: 10, weight: .semibold))
            .foregroundStyle(Color(nsColor: .systemOrange))
            .background(Circle().fill(Color(nsColor: .controlBackgroundColor)).padding(-1))
            .offset(x: 5, y: -5)
            .transition(.scale.combined(with: .opacity))
        }
      }
      .offset(x: Self.size.width - 70, y: Self.size.height - 28)
    }
  }

  /// 别的 App 的登录窗口：用户名、密码框拿着键盘（锁 + 几个圆点）
  private var loginWindow: some View {
    PaneWindow(title: Text("登录"), size: CGSize(width: 150, height: 104)) {
      VStack(alignment: .leading, spacing: 6) {
        Text(verbatim: "lin@example.com").font(.system(size: 7.5))
          .padding(.horizontal, 5)
          .frame(maxWidth: .infinity, minHeight: 15, alignment: .leading)
          .background(Style.inputFill, in: RoundedRectangle(cornerRadius: 3, style: .continuous))
        HStack(spacing: 4) {
          Image(systemName: "lock.fill").font(.system(size: 7)).foregroundStyle(.secondary)
          Text(verbatim: "••••••••").font(.system(size: 8))
          Rectangle().fill(Style.brand).frame(width: 1, height: 9)
          Spacer(minLength: 0)
        }
        .padding(.horizontal, 5)
        .frame(maxWidth: .infinity, minHeight: 15, alignment: .leading)
        .background(Style.inputFill, in: RoundedRectangle(cornerRadius: 3, style: .continuous))
        .overlay(
          RoundedRectangle(cornerRadius: 3, style: .continuous).strokeBorder(
            Color(nsColor: .keyboardFocusIndicatorColor), lineWidth: 1.2)
        )
        .paneSpot(Spot.password)
      }
      .padding(10)
    }
  }

  /// 一块小小的剪贴板面板（输密码时加按 ⌃ 打开的）
  private var miniPanel: some View {
    VStack(alignment: .leading, spacing: 3) {
      HStack(spacing: 4) {
        Image(systemName: "magnifyingglass").font(.system(size: 7))
        Text("搜索剪贴板").font(.system(size: 7))
      }
      .foregroundStyle(.tertiary)
      miniRow(Text("下周三上午 10 点评审会议"), bundle: "com.apple.Notes", symbol: "note.text")
      miniRow(Text("收到，我晚点看一下"), bundle: "com.apple.MobileSMS", symbol: "message.fill")
    }
    .padding(7)
    .frame(width: 120, alignment: .leading)
    .background(
      Color(nsColor: .windowBackgroundColor),
      in: RoundedRectangle(cornerRadius: 8, style: .continuous)
    )
    .overlay(RoundedRectangle(cornerRadius: 8, style: .continuous).hairlineBorder())
    .shadow(color: .black.opacity(0.25), radius: 7, y: 3)
  }

  private func miniRow(_ text: Text, bundle: String, symbol: String) -> some View {
    HStack(spacing: 4) {
      PaneAppIcon(bundle: bundle, symbol: symbol, color: .gray).frame(width: 10, height: 10)
      text.font(.system(size: 7.5)).lineLimit(1)
    }
  }

  // MARK: 速查表

  /// 速查表那扇窗口：几族面板里的键
  private var sheetScene: some View {
    ZStack(alignment: .topLeading) {
      PaneDesk()
      PaneWindow(title: Text("全部快捷键"), size: CGSize(width: 222, height: 150)) {
        HStack(alignment: .top, spacing: 10) {
          VStack(alignment: .leading, spacing: 8) {
            sheetGroup(
              "剪贴板", color: Style.Family.clipboard,
              entries: [("↩", "粘贴"), ("⌘K", "操作"), ("⌘Y", "预览")])
            sheetGroup(
              "启动器", color: Style.Family.command, entries: [("⌘K", "操作"), ("⌘1", "打开第一个")])
          }
          VStack(alignment: .leading, spacing: 8) {
            sheetGroup(
              "翻译浮窗", color: Style.Family.translate,
              entries: [("↩", "翻译"), ("⌘1", "复制"), ("⌘Y", "历史")])
            sheetGroup("截图", color: Style.Family.screenshot, entries: [("↩", "拷贝"), ("Esc", "退出")])
          }
        }
        .padding(9)
        .paneSpot(Spot.sheet)
      }
      .offset(x: 17, y: 20)
    }
  }

  private func sheetGroup(
    _ title: LocalizedStringResource, color: Color, entries: [(String, LocalizedStringResource)]
  ) -> some View {
    VStack(alignment: .leading, spacing: 3) {
      HStack(spacing: 3) {
        RoundedRectangle(cornerRadius: 2).fill(color).frame(width: 6, height: 6)
        Text(plain: title).font(.system(size: 7.5, weight: .semibold))
      }
      ForEach(Array(entries.enumerated()), id: \.offset) { _, entry in
        HStack(spacing: 4) {
          PaneKey(text: entry.0)
          Text(plain: entry.1).font(.system(size: 7)).foregroundStyle(.secondary).lineLimit(1)
        }
      }
    }
  }

  // MARK: 鼠标按键

  private func mouseScene(_ button: MouseButton) -> some View {
    let target = MouseButtonBindings(text: mouseText)[button]
    return ZStack(alignment: .topLeading) {
      Group {
        if opened, case .action(let action)? = target {
          result(action).transition(.opacity)
        } else if opened, case .command? = target {
          LauncherPane(item: nil, detail: nil, step: 0).environment(\.paneSpot, nil)
            .transition(.opacity)
        } else {
          PaneDesk()
        }
      }
      mouse(button, lit: pressed || (opened && target != nil))
        .offset(x: Self.size.width - 50, y: Self.size.height - 66)
      if target == nil {
        Text("没设动作").font(.system(size: 7, weight: .medium)).foregroundStyle(.secondary)
          .padding(.horizontal, 5)
          .frame(height: 13)
          .background(.regularMaterial, in: Capsule())
          .offset(x: Self.size.width - 104, y: Self.size.height - 20)
      }
    }
  }

  /// 一只鼠标：中键（滚轮）、左边两颗侧键；按的那颗亮强调色
  private func mouse(_ button: MouseButton, lit: Bool) -> some View {
    let shape = RoundedRectangle(cornerRadius: 17, style: .circular)
    func fill(_ number: Int) -> Color {
      lit && button.number == number ? Style.brand : Color(nsColor: .tertiaryLabelColor)
    }
    return ZStack(alignment: .top) {
      shape.fill(Color(nsColor: .controlBackgroundColor))
        .overlay(shape.strokeBorder(Color(nsColor: .secondaryLabelColor), lineWidth: 1.2))
        .overlay(alignment: .top) {
          Rectangle().fill(Color(nsColor: .tertiaryLabelColor)).frame(width: 1, height: 20)
        }
      Capsule().fill(fill(3)).frame(width: 5, height: 11).padding(.top, 7)
      VStack(spacing: 2) {
        ForEach([5, 4], id: \.self) { number in
          RoundedRectangle(cornerRadius: 1.5).fill(fill(number)).frame(width: 4, height: 9)
        }
      }
      .offset(x: -18, y: 24)
      if button.number > 5 {
        Circle().fill(fill(button.number)).frame(width: 5, height: 5).offset(y: 40)
      }
    }
    .frame(width: 36, height: 58)
    .shadow(color: .black.opacity(0.2), radius: 4, y: 2)
    .paneSpot(Spot.mouse)
  }

  // MARK: 在这些 App 里停用

  /// 名单里的 App（名单空着时摆国际象棋）在前台：按快捷键交给它，Kitty Tools 不响应
  private var blockedScene: some View {
    let bundle = HotKeyBlock.list(HotKeyBlock.stored).first?.bundleID ?? "com.apple.Chess"
    let name = AppIcons.name(for: bundle) ?? String(localized: "国际象棋")
    let caps = HotKeyAction.launcher.hotKey.map { KeyCombo.caps($0.display) } ?? ["⌥", "Space"]
    return ZStack(alignment: .topLeading) {
      PaneDesk()
      PaneWindow(title: Text(verbatim: name), size: CGSize(width: 180, height: 118)) {
        ZStack {
          Color(nsColor: .controlBackgroundColor)
          PaneAppIcon(bundle: bundle, symbol: "app.fill", color: .gray).frame(width: 44, height: 44)
        }
      }
      .paneSpot(Spot.blocked)
      .offset(x: 18, y: 22)
      HStack(spacing: 2) {
        ForEach(Array(caps.enumerated()), id: \.offset) { _, cap in
          PaneKey(text: cap, pressed: pressed)
        }
      }
      .padding(4)
      .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 5, style: .continuous))
      .overlay(RoundedRectangle(cornerRadius: 5, style: .continuous).hairlineBorder())
      .offset(x: Self.size.width - 8 - stripWidth(caps), y: Self.size.height - 28)
      if opened {
        HStack(spacing: 3) {
          Image(systemName: "arrow.turn.down.left").font(.system(size: 7, weight: .semibold))
          Text("交给「\(name)」").font(.system(size: 7.5, weight: .medium)).lineLimit(1)
        }
        .padding(.horizontal, 6)
        .frame(height: 15)
        .background(.regularMaterial, in: Capsule())
        .overlay(Capsule().hairlineBorder())
        .offset(x: 18, y: Self.size.height - 30)
        .transition(.opacity)
      }
    }
  }
}
