// 设置 › 便签的演示（2026-12-17「设置的演示」最后一批，mac-whisker/settings.md「设置的演示」）。
// 便签页原来没有舞台：页头下面钉一块（NotesDemo）——左边手上的东西（字号的四颗键、行距的三颗键、写 # 的那颗键和开关、快捷键、
// 「打开全部便签…」那颗按钮），下面一行「怎么做 → 会怎样」，右边一小块屏幕：
// - 正文字号 / 行距 / Markdown 样式：一张便签正文的样张，字号、行距照设置；Markdown 开着时 # 标题、**粗体**、列表画成样式
//   （光标那一行露出标记），关着时符号原样留着。没停在哪一行上时画的就是它（这三样现在的样子）
// - 全部便签：按设了的键（没设时点「打开全部便签…」）→ 全部便签窗口出来
// - 便签的按键：按快速记一条的键 → 屏幕上方出来一条；⌘1 → 记成新便签、飞进屏幕边上那叠
// - 导出为 Markdown / 从 Markdown 导入：一叠便签和一个文件夹，.md 文件沿弧线飞出去 / 飞进来（这两段不画小屏幕）
// 「屏幕边缘」子页原来钉着 PreviewStage(still: .notesDeck)（PagePreviews 的 NoteDeckSketch）：停在下面这些行上时舞台换成
// 这一行的画面（PreviewScene.notes），一步步演，离开 0.3 s 回到那叠——显示器（两块屏，那叠在哪块上）、一直展开、不显示药丸、
// 悬停预览、悬停即打开、盖在全屏 App 上、便签大小（也是一排缩略图，NoteSizeThumbnail）。
// 一切是摆出来的：不读真的便签、显示器、全屏状态，不发键、不写偏好；每一段读它那一行的偏好，改了当场变。

import SwiftUI

// MARK: 便签页

enum NotesDemoScene: Hashable {
  case fontSize, lineSpacing, markdown, openAll, keys, exportMarkdown, importMarkdown
}

typealias NotesDemoFocus = DemoFocus<NotesDemoScene>

/// 舞台此刻的样子
struct NotesDemoFrame: Equatable {
  /// 0 = 起始，1 = 手上那一下（换一档、按键、点按钮）/ 文件飞着，2 = 结果；便签的按键另有 3 = 按 ⌘1、4 = 记成新便签
  var beat = 2

  /// 静止帧：样张那三段是换好的样子，别的是结果
  static func still(_ scene: NotesDemoScene) -> Self {
    switch scene {
    case .fontSize, .lineSpacing, .markdown: Self(beat: 1)
    default: Self(beat: 2)
    }
  }
}

struct NotesDemo: View {
  /// 截图自检：摆一段的某一样（不演）
  let staged: (scene: NotesDemoScene, frame: NotesDemoFrame)?
  @Environment(NotesDemoFocus.self) private var focus: NotesDemoFocus?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(\.appearsActive) private var appearsActive
  @AppStorage(Prefs.notesFontSize) private var storedFontSize = 15
  @AppStorage(Prefs.notesLineSpacing) private var spacing = NoteStyles.Spacing.standard
  @AppStorage(Prefs.notesMarkdown) private var markdown = true
  @AppStorage(Prefs.notesDeckEdge) private var edge = NoteDeckOptions.Edge.right
  @AppStorage(HotKeyAction.noteAll.prefsKey) private var allKey: Data?
  @AppStorage(HotKeyAction.noteCapture.prefsKey) private var captureKey: Data?
  @State private var shown: NotesDemoScene
  @State private var frame: NotesDemoFrame

  init(staged: (scene: NotesDemoScene, frame: NotesDemoFrame)? = nil) {
    self.staged = staged
    _shown = State(initialValue: staged?.scene ?? .markdown)
    _frame = State(initialValue: staged?.frame ?? .still(.markdown))
  }

  private var play: NotesDemoFocus.Play {
    let values = [
      "\(fontSize)", spacing.rawValue, "\(markdown)", edge.rawValue, allKeys.joined(),
      captureKeys.joined(),
    ]
    if let staged {
      return .init(
        scenes: [staged.scene], loops: false, token: nil, values: values, animates: false)
    }
    return focus?.now(rest: .markdown, values: values, canAnimate: !reduceMotion && appearsActive)
      ?? .init(scenes: [.markdown], loops: false, token: nil, values: values, animates: false)
  }

  var body: some View {
    Group {
      switch shown {
      case .exportMarkdown, .importMarkdown:
        DemoStageShell {
          StagePlainCanvas(caption: caption) {
            NotesTransferSketch(importing: shown == .importMarkdown, beat: frame.beat)
          }
        }
      default:
        DemoStage(caption: caption) {
          device
            .animation(Style.Motion.snap.curve, value: frame.beat)
        } screen: {
          DemoDesk(window: 0) { size in
            screen(size)
              .frame(width: size.width, height: size.height)
          }
        }
      }
    }
    // 改一项时从原来的样子滑到新的样子
    .animation(
      Style.Motion.settle.curve, value: ["\(fontSize)", spacing.rawValue, "\(markdown)"]
    )
    .task(id: play) {
      await NotesDemoFocus.run(
        play, focus: focus,
        still: { scene in
          withTransaction(.instant) {
            shown = scene
            frame = staged?.frame ?? .still(scene)
          }
        },
        cycle: { scene in await cycle(scene) })
    }
  }

  // MARK: 读设置

  /// 存着的字号（不在档位里的按标准算，同 Prefs.notesFontSize(_:)）
  private var fontSize: Int {
    Prefs.notesFontSizeChoices.contains(storedFontSize) ? storedFontSize : 15
  }

  /// 换档那一段从哪一档换过来：前一档（选的是最小的那档就从后一档）
  private static func neighbor<Value: Equatable>(of value: Value, in choices: [Value]) -> Value {
    let index = choices.firstIndex(of: value) ?? 0
    return choices[index > 0 ? index - 1 : min(1, choices.count - 1)]
  }

  /// 样张此刻的字号、行距、画不画成样式
  private var sampleSize: Int {
    shown == .fontSize && frame.beat == 0
      ? Self.neighbor(of: fontSize, in: Prefs.notesFontSizeChoices) : fontSize
  }

  private var sampleSpacing: NoteStyles.Spacing {
    shown == .lineSpacing && frame.beat == 0
      ? Self.neighbor(of: spacing, in: NoteStyles.Spacing.allCases) : spacing
  }

  private var sampleStyled: Bool { markdown && !(shown == .markdown && frame.beat == 0) }

  /// 全部便签、快速记一条现在的键（改过的照改过的；没设是空的）
  private var allKeys: [String] {
    KeyCombo.caps(
      HotKey.stored(allKey, fallback: HotKeyAction.noteAll.defaultHotKey)?.display ?? "")
  }

  private var captureKeys: [String] {
    KeyCombo.caps(
      HotKey.stored(captureKey, fallback: HotKeyAction.noteCapture.defaultHotKey)?.display ?? "")
  }

  /// 字号那一档的名字（同设置页那一排）
  static func fontName(_ size: Int) -> String {
    switch size {
    case 13: String(localized: "小")
    case 17: String(localized: "大")
    case 20: String(localized: "特大")
    default: String(localized: "标准")
    }
  }

  // MARK: 说明

  private var caption: Text {
    switch shown {
    case .fontSize:
      return .demoCaption(
        String(localized: "选「\(Self.fontName(fontSize))」"), result: String(localized: "所有便签的正文跟着变"))
    case .lineSpacing:
      return .demoCaption(
        String(localized: "选「\(spacing.title)」"), result: String(localized: "所有便签的行距跟着变"))
    case .markdown:
      return .demoCaption(
        String(localized: "写 # ** -"),
        result: markdown ? String(localized: "直接显示成样式") : String(localized: "符号原样留着"))
    case .openAll:
      return allKeys.isEmpty
        ? .demoCaption(String(localized: "点「打开全部便签…」"), result: String(localized: "打开窗口"))
        : .demoCaption(
          String(localized: "按 \(allKeys.joined())"), result: String(localized: "打开全部便签"))
    case .keys:
      if frame.beat >= 3 {
        return .demoCaption(
          String(localized: "按 ⌘1"),
          result: String(
            localized: "notes.demo.newNote", defaultValue: "记成新便签",
            comment: "设置演示的说明：按 ⌘1 → 记成新便签（快速记一条里那一项的英文是 New note）"))
      }
      return captureKeys.isEmpty
        ? .demoCaption(String(localized: "快速记一条"), result: nil)
        : .demoCaption(
          String(localized: "按 \(captureKeys.joined())"), result: String(localized: "快速记一条"))
    case .exportMarkdown:
      return .demoCaption(String(localized: "导出"), result: String(localized: "每条一个 .md 文件"))
    case .importMarkdown:
      return .demoCaption(String(localized: "导入 .md 文件"), result: String(localized: "每个变成一条便签"))
    }
  }

  // MARK: 左边

  @ViewBuilder private var device: some View {
    switch shown {
    case .fontSize:
      // 四档：键帽上一个 A，越往右越大；样张此刻那一档亮
      HStack(spacing: 5) {
        ForEach(Array(Prefs.notesFontSizeChoices.enumerated()), id: \.offset) { index, size in
          DemoKey(held: frame.beat == 1 && size == fontSize, lit: size == sampleSize) {
            Text(verbatim: "A")
              .font(.system(size: [9, 11, 13.5, 16][index], weight: .medium, design: .rounded))
              .frame(width: 30, height: 30)
          }
        }
      }
    case .lineSpacing:
      // 三档：键帽上三道线，行距越来越宽
      HStack(spacing: 6) {
        ForEach(NoteStyles.Spacing.allCases, id: \.self) { option in
          DemoKey(held: frame.beat == 1 && option == spacing, lit: option == sampleSpacing) {
            VStack(spacing: (option.multiple - 1) * 10) {
              ForEach(0..<3, id: \.self) { _ in
                Capsule().frame(width: 16, height: 2)
              }
            }
            .frame(width: 34, height: 30)
          }
        }
      }
    case .markdown:
      HStack(spacing: 12) {
        DemoKey(held: frame.beat == 1, lit: markdown && frame.beat >= 1) {
          Text(verbatim: "#")
            .font(.system(size: 15, weight: .semibold, design: .rounded))
            .frame(width: 32, height: 32)
        }
        DemoToggleIndicator(isOn: markdown)
      }
    case .openAll:
      if allKeys.isEmpty {
        openButton
      } else {
        DemoKeyCombo(keys: allKeys, held: frame.beat == 1, lit: frame.beat >= 1)
      }
    case .keys:
      if frame.beat >= 3 {
        DemoKeyCombo(keys: ["⌘", "1"], held: frame.beat == 3, lit: true)
      } else if captureKeys.isEmpty {
        DemoKey(held: frame.beat == 1, lit: false) {
          Image(systemName: "keyboard")
            .font(.system(size: 16, weight: .medium))
            .frame(width: 44, height: 32)
        }
      } else {
        DemoKeyCombo(keys: captureKeys, held: frame.beat == 1, lit: frame.beat >= 1)
      }
    case .exportMarkdown, .importMarkdown:
      EmptyView()
    }
  }

  /// 「打开全部便签…」那颗按钮（不写字：一道字）和点它的指针
  private var openButton: some View {
    let pressed = frame.beat == 1
    return RoundedRectangle(cornerRadius: 6, style: .continuous)
      .fill(Color(nsColor: pressed ? .unemphasizedSelectedContentBackgroundColor : .controlColor))
      .shadow(color: .black.opacity(0.2), radius: 0.5, y: 0.5)
      .overlay {
        Capsule().fill(Color.primary.opacity(0.45)).frame(width: 52, height: 3)
      }
      .frame(width: 92, height: 24)
      .overlay(alignment: .bottomTrailing) {
        DemoPointer()
          .scaleEffect(pressed ? 0.85 : 1, anchor: .topLeading)
          .offset(x: 2, y: 12)
      }
  }

  // MARK: 小屏幕

  @ViewBuilder private func screen(_ size: CGSize) -> some View {
    switch shown {
    case .fontSize, .lineSpacing, .markdown:
      NoteSampleSketch(fontSize: sampleSize, spacing: sampleSpacing, styled: sampleStyled)
        .animation(Style.Motion.settle.curve, value: frame.beat)
    case .openAll:
      AllNotesWindowSketch()
        .scaleEffect(frame.beat >= 2 ? 1 : 0.94)
        .opacity(frame.beat >= 2 ? 1 : 0)
        .animation(Style.Motion.pop.curve, value: frame.beat)
    case .keys:
      captureScreen(size)
    case .exportMarkdown, .importMarkdown:
      EmptyView()
    }
  }

  /// 快速记一条：屏幕上方出来一条（打了一行字），⌘1 后它缩小飞进屏幕边上那叠、那叠最上面多一张
  private func captureScreen(_ size: CGSize) -> some View {
    let left = edge == .left
    let shownBar = frame.beat >= 2
    let filed = frame.beat >= 4
    return ZStack(alignment: left ? .leading : .trailing) {
      // 正在用的那个 App 的窗口（摆在中间，不和边上那叠叠在一起）
      ThumbnailBlock(radius: 4)
        .frame(width: min(size.width - 80, 150), height: 54)
        .offset(y: 10)
        .frame(maxWidth: .infinity)
      // 屏幕边上那叠（新的那张在最上面，记好了才出来、描一圈）
      VStack(spacing: 3) {
        ForEach(0..<3, id: \.self) { index in
          RoundedRectangle(cornerRadius: 2, style: .continuous)
            .fill(NoteDeckSketch.papers[index])
            .frame(width: 20, height: 8)
            .overlay {
              if index == 0 {
                RoundedRectangle(cornerRadius: 2, style: .continuous)
                  .strokeBorder(Style.brand, lineWidth: 1.2)
              }
            }
            .opacity(index == 0 && !filed ? 0 : 1)
            .scaleEffect(index == 0 && !filed ? 0.6 : 1)
            .shadow(color: .black.opacity(0.15), radius: 1, y: 0.5)
        }
      }
      .padding(.horizontal, 3)
      // 快速记一条那一条
      CaptureBarSketch()
        .scaleEffect(filed ? 0.2 : (shownBar ? 1 : 0.94))
        .opacity(filed || !shownBar ? 0 : 1)
        .offset(
          x: filed ? (left ? -size.width / 2 + 20 : size.width / 2 - 20) : 0,
          y: filed ? 0 : -size.height / 2 + 24
        )
        .frame(maxWidth: .infinity)
    }
    .animation(
      filed ? Style.Motion.island.curve : Style.Motion.pop.curve, value: frame.beat)
  }

  // MARK: 演

  private func cycle(_ scene: NotesDemoScene) async {
    let pause = NotesDemoFocus.pause
    withTransaction(.instant) {
      shown = scene
      frame = NotesDemoFrame(beat: 0)
    }
    guard await pause(700) else { return }
    switch scene {
    case .fontSize, .lineSpacing, .markdown:
      frame.beat = 1
      guard await pause(2400) else { return }
    case .openAll:
      frame.beat = 1
      guard await pause(450) else { return }
      frame.beat = 2
      guard await pause(2200) else { return }
    case .keys:
      // 没设快速记一条的键：只演 ⌘1 记成新便签（先摆出那一条）
      frame.beat = 1
      guard await pause(450) else { return }
      frame.beat = 2
      guard await pause(1200) else { return }
      frame.beat = 3
      guard await pause(450) else { return }
      frame.beat = 4
      guard await pause(1800) else { return }
    case .exportMarkdown, .importMarkdown:
      frame.beat = 1
      guard await pause(1300) else { return }
      frame.beat = 2
      guard await pause(1800) else { return }
    }
    _ = await pause(400)
  }
}

/// 一张便签正文的样张：标题、粗体、两条列表、几行正文；字号、行距照设置。styled（Markdown 样式开着）时 # ** - 画成样式，
/// 光标所在的粗体那一行照样露出标记（淡一点）；关着时符号原样留着。图里的字只有这几个 Markdown 符号
struct NoteSampleSketch: View {
  let fontSize: Int
  let spacing: NoteStyles.Spacing
  let styled: Bool
  var size = CGSize(width: 156, height: 86)

  var body: some View {
    let scale = CGFloat(fontSize) / 15
    let row = 6.4 * scale * spacing.multiple
    let bar = 2.6 * scale
    // 字大了一行也长：每道字的长短跟着字号走（放不下的照真的那样被纸边裁掉、往下挤出纸外）
    let width = (size.width - 20) * scale
    let shape = RoundedRectangle(cornerRadius: 6, style: .continuous)
    VStack(alignment: .leading, spacing: 0) {
      line(height: styled ? row * 1.3 : row, scale: scale) {
        if styled {
          Capsule().fill(Self.ink(0.78)).frame(width: width * 0.5, height: bar * 1.8)
        } else {
          mark("#", scale: scale)
          Capsule().fill(Self.ink(0.42)).frame(width: width * 0.44, height: bar)
        }
      }
      line(height: row, scale: scale) {
        mark("**", scale: scale).opacity(styled ? 0.5 : 1)
        Capsule().fill(Self.ink(styled ? 0.72 : 0.42))
          .frame(width: width * 0.42, height: styled ? bar * 1.4 : bar)
        mark("**", scale: scale).opacity(styled ? 0.5 : 1)
        // 光标在这一行
        Rectangle().fill(Style.brand).frame(width: 1, height: row * 0.8)
      }
      ForEach([0.4, 0.3], id: \.self) { fraction in
        line(height: row, scale: scale) {
          if styled {
            Circle().fill(Self.ink(0.55)).frame(width: 2.8 * scale, height: 2.8 * scale)
              .padding(.leading, 3 * scale)
          } else {
            mark("-", scale: scale)
          }
          Capsule().fill(Self.ink(0.42)).frame(width: width * fraction, height: bar)
        }
      }
      ForEach([0.72, 0.6, 0.66], id: \.self) { fraction in
        line(height: row, scale: scale) {
          Capsule().fill(Self.ink(0.42)).frame(width: width * fraction, height: bar)
        }
      }
    }
    .padding(.horizontal, 10)
    .padding(.top, 7)
    .frame(width: size.width, height: size.height, alignment: .topLeading)
    .background(NoteDeckSketch.papers[0])
    .clipShape(shape)
    .shadow(color: .black.opacity(0.22), radius: 5, y: 2)
  }

  /// 便签纸上的字色（纸是浅色的，深浅外观都一样）
  private static func ink(_ opacity: Double) -> Color { .black.opacity(opacity) }

  private func line(height: CGFloat, scale: CGFloat, @ViewBuilder content: () -> some View)
    -> some View
  {
    HStack(spacing: 3 * scale) { content() }
      .frame(height: height, alignment: .leading)
  }

  /// 一个 Markdown 符号（# ** -）：等宽、灰一点
  private func mark(_ symbol: String, scale: CGFloat) -> some View {
    Text(verbatim: symbol)
      .font(.system(size: 7.5 * scale, weight: .bold, design: .monospaced))
      .foregroundStyle(Self.ink(0.4))
      .fixedSize()
  }
}

/// 全部便签窗口：左边一列便签、右边便签墙（几张纸色卡片）
struct AllNotesWindowSketch: View {
  var body: some View {
    HStack(spacing: 0) {
      VStack(alignment: .leading, spacing: 5) {
        HStack(spacing: 2.5) {
          ForEach(0..<3, id: \.self) { _ in Circle().fill(.black.opacity(0.16)).frame(width: 4) }
        }
        .padding(.bottom, 2)
        ForEach(0..<4, id: \.self) { index in
          Capsule()
            .fill(index == 0 ? Style.brand.opacity(0.6) : .black.opacity(0.18))
            .frame(width: index == 0 ? 24 : 18, height: 3)
        }
      }
      .padding(7)
      .frame(width: 40, alignment: .topLeading)
      .frame(maxHeight: .infinity, alignment: .top)
      .background(.black.opacity(0.05))
      VStack(spacing: 4) {
        ForEach(0..<2, id: \.self) { row in
          HStack(spacing: 4) {
            ForEach(0..<3, id: \.self) { column in
              card(NoteDeckSketch.papers[(row * 3 + column) % NoteDeckSketch.papers.count])
            }
          }
        }
      }
      .padding(7)
    }
    .frame(width: 150, height: 78)
    .background(ThumbnailBlock(radius: 5))
  }

  private func card(_ paper: Color) -> some View {
    VStack(alignment: .leading, spacing: 3) {
      Capsule().fill(.black.opacity(0.35)).frame(width: 18, height: 2)
      Capsule().fill(.black.opacity(0.18)).frame(width: 22, height: 2)
    }
    .padding(4)
    .frame(width: 30, height: 27, alignment: .topLeading)
    .background(paper, in: RoundedRectangle(cornerRadius: 3, style: .continuous))
    .shadow(color: .black.opacity(0.12), radius: 1, y: 0.5)
  }
}

/// 快速记一条：屏幕上方一条材质面板，左边一小张便签、打了一行字、光标
struct CaptureBarSketch: View {
  var body: some View {
    let shape = RoundedRectangle(cornerRadius: 7, style: .continuous)
    HStack(spacing: 6) {
      RoundedRectangle(cornerRadius: 2, style: .continuous)
        .fill(NoteDeckSketch.papers[0])
        .frame(width: 10, height: 10)
      Capsule().fill(Color.primary.opacity(0.45)).frame(width: 58, height: 3)
      Rectangle().fill(Style.brand).frame(width: 1, height: 10)
      Spacer(minLength: 0)
    }
    .padding(.horizontal, 8)
    .frame(width: 132, height: 24)
    .background(.regularMaterial, in: shape)
    .overlay(shape.hairlineBorder())
    .shadow(color: .black.opacity(0.2), radius: 5, y: 2)
  }
}

/// 导出 / 导入：左边一叠便签、右边一个文件夹，三张 .md 文件沿着虚线的弧飞过去（导出从便签飞进文件夹，导入反过来）；
/// 落下以后文件夹前面摆着那几张、带一个勾（导出）/ 文件不见了、那叠多出一张描了圈的（导入）
struct NotesTransferSketch: View {
  let importing: Bool
  /// 0 = 起始，1 = 飞着，2 = 落好了
  let beat: Int

  private static let notes = CGPoint(x: 44, y: 38)
  private static let folder = CGPoint(x: 196, y: 38)

  var body: some View {
    let landed = beat >= 2
    ZStack(alignment: .topLeading) {
      Path { path in
        path.move(to: CGPoint(x: Self.notes.x + 26, y: Self.notes.y - 6))
        path.addQuadCurve(
          to: CGPoint(x: Self.folder.x - 26, y: Self.folder.y - 6),
          control: CGPoint(x: (Self.notes.x + Self.folder.x) / 2, y: -8))
      }
      .stroke(Color.secondary.opacity(0.32), style: StrokeStyle(lineWidth: 1, dash: [3, 2.5]))
      stack(grown: importing && landed)
        .position(Self.notes)
      folderView(checked: !importing && landed)
        .position(Self.folder)
      ForEach(0..<3, id: \.self) { index in
        MarkdownFileSketch()
          .modifier(
            ArcFlight(
              progress: beat >= 1 ? 1 : 0, from: importing ? Self.folder : Self.notes,
              to: importing ? Self.notes : Self.folder, lift: 30)
          )
          // 摆在文件夹那一头时三张错开、压在文件夹前面：导出落下后留在那里，导入开始时从那里出发、落进那叠后不见
          .offset(x: CGFloat(index - 1) * 13, y: 12)
          .opacity(importing ? (beat <= 1 ? 1 : 0) : (beat >= 1 ? 1 : 0))
          .animation(Style.Motion.glide.curve.delay(Double(index) * 0.16), value: beat)
      }
    }
    .frame(width: 240, height: 70)
  }

  /// 一叠便签（三张错开；导入落下后最上面多一张、描一圈）
  private func stack(grown: Bool) -> some View {
    ZStack {
      ForEach(0..<3, id: \.self) { index in
        paper(NoteDeckSketch.papers[index + 1])
          .rotationEffect(.degrees(Double(index - 1) * 7))
          .offset(x: CGFloat(index - 1) * 4)
      }
      paper(NoteDeckSketch.papers[0])
        .overlay(
          RoundedRectangle(cornerRadius: 3, style: .continuous)
            .strokeBorder(Style.brand, lineWidth: 1.5)
        )
        .offset(y: grown ? -4 : 0)
        .scaleEffect(grown ? 1 : 0.7)
        .opacity(grown ? 1 : 0)
        .animation(Style.Motion.pop.curve, value: grown)
    }
  }

  private func paper(_ color: Color) -> some View {
    VStack(alignment: .leading, spacing: 3) {
      Capsule().fill(.black.opacity(0.38)).frame(width: 18, height: 2.5)
      Capsule().fill(.black.opacity(0.2)).frame(width: 22, height: 2)
      Capsule().fill(.black.opacity(0.2)).frame(width: 16, height: 2)
    }
    .padding(5)
    .frame(width: 34, height: 32, alignment: .topLeading)
    .background(color, in: RoundedRectangle(cornerRadius: 3, style: .continuous))
    .shadow(color: .black.opacity(0.18), radius: 1.5, y: 1)
  }

  private func folderView(checked: Bool) -> some View {
    // 勾挂在右上角（前面摆着落下的那几张）
    ZStack(alignment: .topTrailing) {
      Image(systemName: "folder.fill")
        .font(.system(size: 34))
        .symbolRenderingMode(.hierarchical)
        .foregroundStyle(Color(nsColor: .systemBlue))
        .scaleEffect(checked ? 1.06 : 1)
      if checked {
        Image(systemName: "checkmark.circle.fill")
          .font(.system(size: 12))
          .foregroundStyle(Style.brand)
          .background(Circle().fill(Color(nsColor: .controlBackgroundColor)).padding(1))
          .offset(x: 5, y: -4)
          .transition(.scale.combined(with: .opacity))
      }
    }
    .animation(Style.Motion.pop.curve, value: checked)
  }
}

/// 一个 .md 文件：白纸、角上一个 #、两道字
struct MarkdownFileSketch: View {
  var body: some View {
    VStack(alignment: .leading, spacing: 2.5) {
      Text(verbatim: "#")
        .font(.system(size: 7, weight: .heavy, design: .monospaced))
        .foregroundStyle(Style.brand)
      Capsule().fill(.black.opacity(0.25)).frame(width: 11, height: 1.5)
      Capsule().fill(.black.opacity(0.18)).frame(width: 8, height: 1.5)
    }
    .padding(3)
    .frame(width: 18, height: 22, alignment: .topLeading)
    .background(ThumbnailBlock(radius: 2.5))
  }
}

/// 沿一道弧从 from 飞到 to（左上原点、按视图中心算）：飞着的每一帧照进度重算位置（只插两头会走直线）。
/// nonisolated：动画的中间值是系统插的，不保证在主线程上设（mac-native §3，同 IslandView 的 EdgeRide）
nonisolated struct ArcFlight: ViewModifier, Animatable {
  var progress: Double
  let from: CGPoint
  let to: CGPoint
  /// 弧顶比两头高多少
  let lift: CGFloat

  var animatableData: Double {
    get { progress }
    set { progress = newValue }
  }

  @MainActor func body(content: Content) -> some View {
    let t = CGFloat(progress)
    content
      .position(
        x: from.x + (to.x - from.x) * t,
        y: from.y + (to.y - from.y) * t - lift * 4 * t * (1 - t))
  }
}

// MARK: 屏幕边缘子页

/// 「屏幕边缘」子页停在哪一行时舞台换成什么（PreviewScene.notes）
enum NotesPreview: Hashable {
  case display, alwaysFanned, hidesPill, preview, opensOnHover, overFullScreen, noteSize

  /// 一共几步（最后一步 = 静止帧）
  var last: Int {
    switch self {
    case .display: 1
    case .opensOnHover: 3
    default: 2
    }
  }

  /// 走完这一步停多久（毫秒）：指针挪过去那几步短一点，最后一步看清楚
  func delay(after step: Int) -> Int {
    step < last ? 900 : 1800
  }

  /// 走到这一步时便签可能打开（PreviewStage 换成便签滑出来的那条曲线）
  func opens(at step: Int) -> Bool {
    step >= 2 && (self == .noteSize || self == .opensOnHover || self == .preview)
  }
}

/// 舞台上「屏幕边缘」那几段画什么（PreviewStage 给 step；静止帧 = 最后一步）。那叠用 NoteDeckSketch（同静止时那块），
/// 指针、说明摆在小桌面上
struct NotesPreviewSketch: View {
  let scene: NotesPreview
  let step: Int
  @AppStorage(Prefs.notesDeckEdge) private var edge = NoteDeckOptions.Edge.right
  @AppStorage(Prefs.notesDeckStyle) private var style = NoteDeckOptions.TabStyle.tabs
  @AppStorage(Prefs.notesDeckSize) private var size = NoteDeckOptions.Size.standard
  @AppStorage(Prefs.notesDeckDisplay) private var display = NoteDeckOptions.DisplayMode.main
  @AppStorage(Prefs.notesDeckChosenDisplay) private var chosen = ""
  @AppStorage(Prefs.notesDeckAlwaysFanned) private var alwaysFanned = false
  @AppStorage(Prefs.notesDeckHidesPill) private var hidesPill = false
  @AppStorage(Prefs.notesDeckPreview) private var showsPreview = true
  @AppStorage(Prefs.notesDeckOpensOnHover) private var opensOnHover = false
  @AppStorage(Prefs.notesDeckOverFullScreen) private var overFullScreen = false
  @AppStorage(Prefs.notesDeckNoteSize) private var noteSize = NoteDeckOptions.NoteSize.medium
  @Environment(\.colorScheme) private var colorScheme

  /// 那叠占舞台上面多高（下面留给说明）
  nonisolated private static let deckHeight: CGFloat = 104

  var body: some View {
    Group {
      switch scene {
      case .display: displayStage
      case .overFullScreen: fullScreenStage
      default: deckStage
      }
    }
    .animation(
      Style.Motion.settle.curve,
      value: [
        edge.rawValue, style.rawValue, size.rawValue, display.rawValue, chosen, "\(alwaysFanned)",
        "\(hidesPill)", "\(showsPreview)", "\(opensOnHover)", "\(overFullScreen)",
        noteSize.rawValue,
      ])
  }

  // MARK: 那叠的几段

  /// 指针在哪：舞台中间，靠在边上，停在第几张标签上
  nonisolated private enum Pointer: Equatable {
    case away, edge
    case tab(Int)

    /// 停在第几张标签上（别的是 nil）
    var tab: Int? {
      if case .tab(let index) = self { index } else { nil }
    }
  }

  /// 一段某一步的样子：那叠第几步、指针、按没按下去、停着那张冒不冒预览
  private struct Pose {
    var deck = 1
    var pointer = Pointer.away
    var pressed = false
    var peek = false
  }

  private var pose: Pose {
    switch scene {
    case .alwaysFanned:
      // 指针从标签上移开：一直展开的照样排着，不然收回去
      return Pose(deck: step >= 2 ? 0 : 1, pointer: step == 0 ? .tab(1) : .away)
    case .hidesPill:
      // 指针靠到边上（药丸 / 空着的边）才扇开
      return Pose(deck: step >= 2 ? 1 : 0, pointer: step == 0 ? .away : .edge)
    case .preview:
      return Pose(
        deck: step >= 2 && opensOnHover ? 2 : 1, pointer: step == 0 ? .away : .tab(0),
        peek: step >= 2 && showsPreview && !opensOnHover)
    case .opensOnHover:
      // 开着：停一下就打开；关着：停着（有预览就冒预览），点一下才打开
      let opened = opensOnHover ? step >= 2 : step >= 3
      return Pose(
        deck: opened ? 2 : 1, pointer: step == 0 ? .away : .tab(0),
        pressed: !opensOnHover && step == 3, peek: !opened && step == 2 && showsPreview)
    case .noteSize:
      return Pose(
        deck: step >= 2 ? 2 : 1, pointer: step == 0 ? .away : .tab(0), pressed: step == 1)
    case .display, .overFullScreen:
      return Pose()
    }
  }

  private var deckStage: some View {
    let pose = pose
    let edge = edge
    let style = style
    let size = size
    let pointer = pose.pointer
    return StagePlace {
      NoteDeckSketch(
        edge: edge, style: style, size: size, step: pose.deck, alwaysFanned: alwaysFanned,
        hidesPill: hidesPill, noteSize: noteSize,
        hovered: pose.deck < 2 ? pointer.tab : nil, peek: pose.peek
      )
      .frame(height: Self.deckHeight)
      .stageSpot { CGPoint(x: $0.width / 2, y: Self.deckHeight / 2) }
      StageCursor()
        .scaleEffect(pose.pressed ? 0.85 : 1, anchor: .topLeading)
        .stageSpot { stage in
          let tip = Self.tip(pointer, edge: edge, style: style, size: size, in: stage)
          return CGPoint(x: tip.x + 5, y: tip.y + 7)
        }
      StageCaption(text: caption).stageSpot { CGPoint(x: $0.width / 2, y: $0.height - 10) }
    }
  }

  /// 指针尖在哪（舞台的 stageSpot 在排版时调：nonisolated）
  nonisolated private static func tip(
    _ pointer: Pointer, edge: NoteDeckOptions.Edge, style: NoteDeckOptions.TabStyle,
    size: NoteDeckOptions.Size, in stage: CGSize
  ) -> CGPoint {
    let leading = edge == .left
    switch pointer {
    case .away:
      return CGPoint(x: stage.width * (leading ? 0.62 : 0.38), y: 64)
    case .edge:
      return CGPoint(x: leading ? 6 : stage.width - 8, y: deckHeight / 2 + 4)
    case .tab(let index):
      // 停着的那张往外探 3 点；指针尖落在它靠里的那一半上
      let width = NoteDeckSketch.tabWidth(style, size: size)
      let x = leading ? 4 + 3 + width * 0.55 : stage.width - 4 - 3 - width * 0.55
      return CGPoint(x: x, y: deckHeight / 2 + NoteDeckSketch.tabOffset(index, size: size))
    }
  }

  // MARK: 显示器

  /// 两块屏（左边笔记本是主显示器，底下有程序坞；右边一台外接的）：那叠出现在选的那块（或每块）的边上
  private var displayStage: some View {
    let onMain = display != .chosen
    let onOther = display != .main
    return StagePlace {
      screen(width: 116, height: 66, deck: onMain, dock: true)
        .overlay(alignment: .bottom) {
          Capsule().fill(Color(white: 0.55)).frame(width: 132, height: 3).offset(y: 5)
        }
        .stageSpot { CGPoint(x: $0.width / 2 - 70, y: 48) }
      screen(width: 108, height: 62, deck: onOther, dock: false)
        .overlay(alignment: .bottom) {
          VStack(spacing: 0) {
            Rectangle().fill(Color(white: 0.55)).frame(width: 4, height: 8)
            Capsule().fill(Color(white: 0.55)).frame(width: 26, height: 2.5)
          }
          .offset(y: 10.5)
        }
        .stageSpot { CGPoint(x: $0.width / 2 + 70, y: 44) }
      StageCaption(text: caption).stageSpot { CGPoint(x: $0.width / 2, y: $0.height - 10) }
    }
  }

  /// 一块屏：黑边框里一小块桌面、菜单栏；有那叠时边上一列小标签（第 1 步滑进来）
  private func screen(width: CGFloat, height: CGFloat, deck: Bool, dock: Bool) -> some View {
    let shape = RoundedRectangle(cornerRadius: 4, style: .continuous)
    let leading = edge == .left
    let shown = deck && step >= 1
    return ZStack(alignment: leading ? .leading : .trailing) {
      ThumbnailDesk { EmptyView() }
      if dock {
        RoundedRectangle(cornerRadius: 2, style: .continuous)
          .fill(.white.opacity(0.45))
          .frame(width: 44, height: 6)
          .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .bottom)
          .padding(.bottom, 3)
      }
      VStack(spacing: 2.5) {
        ForEach(0..<3, id: \.self) { index in
          RoundedRectangle(cornerRadius: 1.5, style: .continuous)
            .fill(NoteDeckSketch.papers[index])
            .frame(width: style == .tabs ? 16 : 7, height: 6)
            .shadow(color: .black.opacity(0.15), radius: 0.8, y: 0.4)
        }
      }
      .padding(.horizontal, 5)
      .opacity(shown ? 1 : 0)
      .offset(x: shown ? 0 : (leading ? -12 : 12))
    }
    .frame(width: width, height: height)
    .clipShape(shape)
    // 黑边框：深色外观里浅一点，不然和深色壁纸混在一起
    .overlay(shape.strokeBorder(Color(white: colorScheme == .dark ? 0.55 : 0.18), lineWidth: 3))
  }

  // MARK: 盖在全屏 App 上

  /// 一扇窗口铺满整块屏（菜单栏也盖住）；开着时那叠照样在边上、指针靠过去扇开，关着时边上什么都没有
  private var fullScreenStage: some View {
    let full = step >= 1
    let deck = !full || overFullScreen
    let edge = edge
    return StagePlace {
      VStack(alignment: .leading, spacing: 5) {
        Capsule().fill(.black.opacity(0.3)).frame(width: 60, height: 3)
        Capsule().fill(.black.opacity(0.16)).frame(width: 90, height: 3)
        Capsule().fill(.black.opacity(0.16)).frame(width: 74, height: 3)
      }
      .padding(10)
      .frame(
        maxWidth: full ? .infinity : 150, maxHeight: full ? .infinity : 62, alignment: .topLeading
      )
      .background(ThumbnailBlock(radius: full ? 0 : 4))
      .stageSpot {
        full ? CGPoint(x: $0.width / 2, y: $0.height / 2) : CGPoint(x: $0.width * 0.42, y: 52)
      }
      NoteDeckSketch(
        edge: edge, style: style, size: size, step: step >= 2 ? 1 : 0, alwaysFanned: alwaysFanned,
        hidesPill: hidesPill
      )
      .opacity(deck ? 1 : 0)
      .frame(height: Self.deckHeight)
      .stageSpot { CGPoint(x: $0.width / 2, y: Self.deckHeight / 2) }
      StageCursor()
        .stageSpot { stage in
          let tip = Self.tip(
            step >= 2 ? .edge : .away, edge: edge, style: .tabs, size: .standard, in: stage)
          return CGPoint(x: tip.x + 5, y: tip.y + 7)
        }
      StageCaption(text: caption).stageSpot { CGPoint(x: $0.width / 2, y: $0.height - 10) }
    }
  }

  // MARK: 说明

  private var caption: Text {
    switch scene {
    case .display:
      let result =
        switch display {
        case .main: String(localized: "只在主显示器上")
        case .all: String(localized: "每块屏上都有一叠")
        case .chosen: String(localized: "只在「\(chosen)」上")
        }
      return .demoCaption(String(localized: "接着两块屏"), result: result)
    case .alwaysFanned:
      let result =
        alwaysFanned
        ? String(localized: "标签一直排在边上")
        : (hidesPill ? String(localized: "收起来，边上什么都不画") : String(localized: "收成一颗药丸"))
      return .demoCaption(String(localized: "鼠标移开"), result: result)
    case .hidesPill:
      if alwaysFanned {
        return Text("一直展开时用不上").foregroundStyle(.secondary)
      }
      return hidesPill
        ? .demoCaption(String(localized: "鼠标靠到空着的边上"), result: String(localized: "照样展开"))
        : .demoCaption(String(localized: "鼠标靠到药丸上"), result: String(localized: "展开标签"))
    case .preview:
      let result =
        opensOnHover
        ? String(localized: "直接打开")
        : (showsPreview ? String(localized: "显示开头几行") : String(localized: "不显示预览"))
      return .demoCaption(String(localized: "停在标签上"), result: result)
    case .opensOnHover:
      return opensOnHover
        ? .demoCaption(String(localized: "停在标签上"), result: String(localized: "直接打开"))
        : .demoCaption(String(localized: "点一下标签"), result: String(localized: "才打开"))
    case .overFullScreen:
      return .demoCaption(
        String(localized: "别的 App 全屏时"),
        result: overFullScreen ? String(localized: "边上照样有便签") : String(localized: "边上不出便签"))
    case .noteSize:
      return .demoCaption(
        String(localized: "点开一张标签"),
        result: String(localized: "便签开成「\(NotesTab.noteSizeName(noteSize))」"))
    }
  }
}

// MARK: 缩略图

/// 便签大小：屏幕边上一列小标签，旁边打开的那张便签小 / 中 / 大 / 特大（贴在哪边照「位置」）
struct NoteSizeThumbnail: View {
  let size: NoteDeckOptions.NoteSize
  var edge = NoteDeckOptions.Edge.right

  var body: some View {
    let note: CGSize =
      switch size {
      case .small: CGSize(width: 20, height: 15)
      case .medium: CGSize(width: 25, height: 19)
      case .large: CGSize(width: 31, height: 24)
      case .extraLarge: CGSize(width: 38, height: 30)
      }
    ThumbnailDesk {
      HStack(spacing: 2) {
        if edge == .right {
          Spacer(minLength: 0)
          paper(note)
          tabs
        } else {
          tabs
          paper(note)
          Spacer(minLength: 0)
        }
      }
      .padding(.horizontal, 2)
      .frame(width: ThumbnailMetrics.size.width, height: ThumbnailMetrics.size.height)
      .offset(y: 2)
    }
  }

  private var tabs: some View {
    VStack(spacing: 2) {
      ForEach(0..<3, id: \.self) { index in
        RoundedRectangle(cornerRadius: 1, style: .continuous)
          .fill(NoteDeckSketch.papers[index])
          .frame(width: 9, height: 4)
      }
    }
  }

  private func paper(_ note: CGSize) -> some View {
    VStack(alignment: .leading, spacing: 2) {
      Capsule().fill(.black.opacity(0.35)).frame(width: note.width * 0.5, height: 1.2)
      Capsule().fill(.black.opacity(0.18)).frame(width: note.width * 0.65, height: 1.2)
    }
    .padding(3)
    .frame(width: note.width, height: note.height, alignment: .topLeading)
    .background(NoteDeckSketch.papers[0], in: RoundedRectangle(cornerRadius: 2, style: .continuous))
    .shadow(color: .black.opacity(0.18), radius: 1, y: 0.5)
  }
}
