// 设置 › 转文字页头下面的演示（2026-12-17「设置的演示」第 9 批，mac-whisker/settings.md「设置的演示」）。几段：
// - 识别语言：左边一段声波（有人在说话），右边文字稿一行行出来；中文、日文、韩文画成一格格方块字，别的画成长短不一的词；
// - 转一个文件：左边一个录音文件，右边它所在的文件夹里，旁边长出一份同名的文字稿、字一行行填进去；
// - 词表：文字稿里有一个词认错了（橙色、底下波浪线），交给大模型照词表的写法改成对的（强调色）；词表空着时字是灰的、不改；
// - 边录边出字：录着（菜单栏一个红点），屏幕底下一条字幕一段段长出来，「我」「对方」两种颜色；关着时没有字幕、字是灰的；
// - 说完让大模型改错字：字幕里认错的那个词说完一句就被改对；关着（或者边录边出字、按住说话都关着）时留着错的、字是灰的；
// - 按住说话（2026-12-19）：左边最下面一排键（⌘ 空格 ⌘ 那样），设的那一个按下去、亮起强调色，下面声波跳；右边一扇窗口的输入框，
//   按着时刘海上垂下一小条「正在听」，松开后那一行字打进输入框；关着时键不亮、什么都不出。录的组合画成那几个键帽。
// 打开这一页先演一遍「转一个文件」，停在哪一行演哪一段，改了演一遍。图里不写字：字都画成灰条、方块。
// 一切是摆出来的：不识别、不录、不发给大模型、不写偏好。舞台外框、小屏幕和「停在哪一行」是几块演示共用的（Settings/DemoStage.swift）。

import SwiftUI

enum TranscribeDemoScene: Hashable {
  case language, open, glossary, live, liveCorrect, holdToTalk

  /// 介绍页一直轮着演的
  static let sample: [Self] = [.open, .live, .liveCorrect, .holdToTalk]
}

typealias TranscribeDemoFocus = DemoFocus<TranscribeDemoScene>

/// 舞台此刻的样子
struct TranscribeDemoFrame: Equatable {
  /// 出来了几行字（文字稿、字幕）
  var lines = 0
  /// 声波跳到哪一拍
  var talk = 0
  /// 认错的那个词改对了
  var fixed = false
  /// 文字稿那份文件出来了（转一个文件）
  var file = false
  /// 按住说话那个键按着
  var held = false

  static func still(_ scene: TranscribeDemoScene) -> Self {
    switch scene {
    case .language: Self(lines: 3, talk: 2)
    case .open: Self(lines: 3, file: true)
    case .glossary, .liveCorrect: Self(lines: 2, talk: 2, fixed: true)
    case .live: Self(lines: 2, talk: 2)
    case .holdToTalk: Self(lines: 1)
    }
  }
}

struct TranscribeDemo: View {
  /// 截图自检：摆一段的某一步（不演）
  let staged: (scene: TranscribeDemoScene, frame: TranscribeDemoFrame)?
  /// 介绍页：照一组例子演（边录边出字、跟着改当成开着）
  var sample = false
  @Environment(TranscribeDemoFocus.self) private var focus: TranscribeDemoFocus?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(\.appearsActive) private var appearsActive
  @AppStorage(Prefs.transcribeLanguage) private var language = ""
  @AppStorage(Prefs.translateFirst) private var translateFirst = Lang.zhHans.rawValue
  @AppStorage(Prefs.transcribeGlossary) private var glossary = ""
  @AppStorage(Prefs.transcribeLive) private var storedLive = false
  @AppStorage(Prefs.transcribeLiveCorrect) private var storedCorrect = false
  @AppStorage(Prefs.holdToTalk) private var storedHold = false
  @AppStorage(Prefs.holdToTalkKey) private var storedKey = HoldToTalkKey.rightCommand.rawValue
  @AppStorage(Prefs.holdToTalkShortcut) private var storedShortcut = ""
  @State private var shown: TranscribeDemoScene
  @State private var frame: TranscribeDemoFrame

  init(
    staged: (scene: TranscribeDemoScene, frame: TranscribeDemoFrame)? = nil, sample: Bool = false
  ) {
    self.staged = staged
    self.sample = sample
    _shown = State(initialValue: staged?.scene ?? .open)
    _frame = State(initialValue: staged?.frame ?? .still(.open))
  }

  private var live: Bool { sample || storedLive }
  private var hold: Bool { sample || storedHold }
  /// 改错字要边录边出字或按住说话开着（设置页那一行跟着变灰）
  private var correct: Bool { (live || hold) && (sample || storedCorrect) }

  /// 按住的是哪个键（介绍页按默认的右 ⌘）
  private var holdKey: HoldToTalkKey { sample ? .rightCommand : HoldToTalkKey.stored(storedKey) }

  /// 录的组合（没录是 nil）
  private var shortcut: HotKey? { HoldToTalk.shortcut(from: storedShortcut) }

  /// 识别用哪种语言（「跟翻译的第一语言」时是它）
  private var locale: Locale { Locale(identifier: language.isEmpty ? translateFirst : language) }

  /// 中文、日文、韩文画成方块字
  private var blocky: Bool {
    ["zh", "ja", "ko"].contains(locale.language.languageCode?.identifier ?? "")
  }

  /// 词表的第一个词
  private var term: String? {
    glossary.split(whereSeparator: \.isNewline)
      .map { $0.trimmingCharacters(in: .whitespaces) }
      .first { !$0.isEmpty }
  }

  /// 认错的词改不改：词表那一段看词表，跟着改那一段看开关
  private func fixes(_ scene: TranscribeDemoScene) -> Bool {
    switch scene {
    case .glossary: term != nil
    case .liveCorrect: correct
    default: false
    }
  }

  private var play: TranscribeDemoFocus.Play {
    let values = [
      language, translateFirst, glossary, "\(live)", "\(correct)", "\(hold)", storedKey,
      storedShortcut,
    ]
    if let staged {
      return .init(
        scenes: [staged.scene], loops: false, token: nil, values: values, animates: false)
    }
    return focus?.now(rest: .open, values: values, canAnimate: !reduceMotion && appearsActive)
      ?? .init(scenes: [.open], loops: false, token: nil, values: values, animates: false)
  }

  var body: some View {
    DemoStage(caption: caption) {
      device
    } screen: {
      DemoDesk(window: 0) { size in screen(size) }
    }
    .task(id: play) {
      await TranscribeDemoFocus.run(
        play, focus: focus,
        still: { scene in
          withTransaction(.instant) {
            shown = scene
            var still = staged?.frame ?? .still(scene)
            if staged == nil, !fixes(scene) { still.fixed = false }
            frame = still
          }
        },
        cycle: { scene in await cycle(scene) })
    }
  }

  // MARK: 一行字

  private var caption: Text {
    switch shown {
    case .language:
      return .demoCaption(
        String(localized: "按「\(TranscribeCenter.languageName(locale))」识别"),
        result: String(localized: "出文字稿"))
    case .open:
      return .demoCaption(String(localized: "选一个录音"), result: String(localized: "旁边出文字稿"))
    case .glossary:
      guard let term else { return .demoCaption(String(localized: "词表"), result: nil) }
      return .demoCaption(
        String(localized: "词表里有「\(term)」"), result: String(localized: "照这个写法改"))
    case .live:
      return .demoCaption(
        String(localized: "边录边出字"), result: live ? String(localized: "屏幕底下出字幕") : nil,
        unset: .off)
    case .liveCorrect:
      return .demoCaption(
        String(localized: "说完一句"), result: correct ? String(localized: "大模型改错字") : nil,
        unset: .off)
    case .holdToTalk:
      // 中文和键名之间留空格：「按住右边的 ⌘ 说话」「按住 ⌃⌥D 说话」
      let title =
        holdKey != .shortcut
        ? String(localized: "按住\(holdKey.title) 说话")
        : shortcut.map { String(localized: "按住 \($0.display) 说话") }
          ?? String(
            localized: "transcribe.holdShortcut", defaultValue: "按住快捷键说话",
            comment: "演示：按住说话选了录组合、还没录的时候")
      return .demoCaption(
        title, result: hold ? String(localized: "松开就打出字") : nil,
        unset: .off)
    }
  }

  // MARK: 左边

  @ViewBuilder private var device: some View {
    switch shown {
    case .open:
      audioFile
    case .glossary:
      wordList
    case .holdToTalk:
      VStack(spacing: 10) {
        holdKeys
        wave.scaleEffect(0.6).frame(height: 30)
      }
    default:
      wave
    }
  }

  /// 按住说话的键：修饰键画最下面一排（左右各一个、中间空格），设的那一边按下去；录的组合画那几个键帽
  @ViewBuilder private var holdKeys: some View {
    let lit = frame.held && hold
    if holdKey == .shortcut {
      DemoKeyCombo(
        keys: shortcut.map { Self.symbols($0.display) } ?? ["⌃", "⌥", "?"], held: frame.held,
        lit: lit)
    } else {
      let symbol = holdKey.symbol
      HStack(spacing: 5) {
        DemoKey { keyLabel(symbol) }
        DemoKey { Color.clear.frame(width: 70, height: 28) }
        DemoKey(held: frame.held, lit: lit) { keyLabel(symbol) }
      }
    }
  }

  private func keyLabel(_ symbol: String) -> some View {
    Text(verbatim: symbol).font(.system(size: 15)).frame(width: 34, height: 28)
  }

  /// 「⌃⌥D」拆成一个个键帽上的字
  static func symbols(_ display: String) -> [String] {
    display.map(String.init)
  }

  /// 一段声波：说着话时一根根跳
  private var wave: some View {
    HStack(spacing: 3.5) {
      ForEach(0..<11, id: \.self) { index in
        let height = Self.waveHeight(index, beat: frame.talk)
        Capsule(style: .circular)
          .fill(frame.talk > 0 ? Style.brand : Color.secondary.opacity(0.5))
          .frame(width: 4, height: height)
      }
    }
    .frame(height: 50)
    .animation(Style.Motion.settle.curve, value: frame.talk)
  }

  /// 第几根在第几拍多高（摆出来的起伏）
  static func waveHeight(_ index: Int, beat: Int) -> CGFloat {
    guard beat > 0 else { return 6 }
    let pattern: [CGFloat] = [12, 26, 40, 22, 34, 46, 30, 18, 38, 24, 14]
    return pattern[(index + beat * 3) % pattern.count]
  }

  /// 一个录音文件：白纸上一道声波
  private var audioFile: some View {
    ZStack {
      RoundedRectangle(cornerRadius: 5, style: .continuous).fill(Color.white)
        .overlay(
          RoundedRectangle(cornerRadius: 5, style: .continuous)
            .strokeBorder(Color.black.opacity(0.2), lineWidth: 0.5))
      Image(systemName: "waveform")
        .font(.system(size: 20, weight: .semibold))
        .foregroundStyle(Style.Family.screenshot)
    }
    .frame(width: 46, height: 58)
  }

  /// 词表：几行，第一行（那个词）是强调色；空着时三行灰
  private var wordList: some View {
    VStack(alignment: .leading, spacing: 7) {
      ForEach(0..<3, id: \.self) { index in
        HStack(spacing: 6) {
          Circle().fill(index == 0 && term != nil ? Style.brand : Color.secondary.opacity(0.4))
            .frame(width: 5, height: 5)
          Capsule()
            .fill(index == 0 && term != nil ? Style.brand : Color.primary.opacity(0.18))
            .frame(width: [44, 32, 38][index], height: 4)
        }
      }
    }
    .padding(12)
    .background(ThumbnailBlock(radius: 6))
  }

  // MARK: 右边

  @ViewBuilder private func screen(_ size: CGSize) -> some View {
    switch shown {
    case .language, .glossary:
      transcript(lines: 4)
        .frame(width: min(220, size.width - 40), height: size.height - 22)
        .position(x: size.width / 2, y: size.height / 2 + 4)
    case .open:
      folder(size)
    case .live, .liveCorrect:
      recording(size)
    case .holdToTalk:
      typing(size)
    }
  }

  /// 按住说话：一扇窗口里一个输入框，按着时刘海垂下一小条「正在听」（声波），松开后字打进输入框
  private func typing(_ size: CGSize) -> some View {
    ZStack(alignment: .topLeading) {
      ThumbnailBlock(radius: 4)
        .frame(width: size.width * 0.66, height: size.height * 0.56)
        .position(x: size.width / 2, y: size.height * 0.56)
      HStack(spacing: 0) {
        TranscribeDemoLine(blocky: blocky, seed: 2).opacity(frame.lines > 0 ? 1 : 0)
        Rectangle().fill(Style.brand).frame(width: 1, height: 9)
        Spacer(minLength: 0)
      }
      .padding(.horizontal, 6)
      .frame(width: size.width * 0.54, height: 16)
      .background(
        RoundedRectangle(cornerRadius: 3, style: .continuous).fill(Color.white)
          .overlay(
            RoundedRectangle(cornerRadius: 3, style: .continuous)
              .strokeBorder(Style.brand.opacity(0.6), lineWidth: 1))
      )
      .position(x: size.width / 2, y: size.height * 0.6)
      // 刘海垂下来的那一小条
      Capsule(style: .continuous).fill(Color.black)
        .frame(width: 58, height: 12)
        .overlay {
          HStack(spacing: 4) {
            Image(systemName: HoldToTalk.symbol).font(.system(size: 6, weight: .bold))
              .foregroundStyle(Style.brand)
            HStack(spacing: 1.5) {
              ForEach(0..<6, id: \.self) { index in
                Capsule().fill(Color.white.opacity(0.8))
                  .frame(width: 2, height: Self.waveHeight(index, beat: frame.talk) / 6)
              }
            }
          }
        }
        .position(x: size.width / 2, y: 8)
        .opacity(frame.held && hold ? 1 : 0)
    }
    .animation(Style.Motion.settle.curve, value: frame.lines)
    .animation(Style.Motion.pop.curve, value: frame.held)
    .animation(Style.Motion.settle.curve, value: frame.talk)
  }

  /// 文字稿窗口：一行行出来；第二行里有一个认错的词（词表、跟着改那两段）
  private func transcript(lines total: Int) -> some View {
    VStack(alignment: .leading, spacing: 7) {
      ForEach(0..<total, id: \.self) { line in
        TranscribeDemoLine(
          blocky: blocky, seed: line, mistake: shown == .glossary && line == 1, fixed: frame.fixed
        )
        .opacity(line < frame.lines ? 1 : 0)
      }
      Spacer(minLength: 0)
    }
    .padding(10)
    .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
    .background(ThumbnailBlock(radius: 5))
    .animation(Style.Motion.settle.curve, value: frame.lines)
    .animation(Style.Motion.pop.curve, value: frame.fixed)
  }

  /// 转一个文件：文件夹里那个录音，旁边长出一份文字稿
  private func folder(_ size: CGSize) -> some View {
    ZStack(alignment: .topLeading) {
      ThumbnailBlock(radius: 4)
        .frame(width: size.width - 30, height: size.height - 22)
        .position(x: size.width / 2, y: size.height / 2 + 4)
      audioFile.scaleEffect(0.6).position(x: 60, y: size.height / 2 + 4)
      Image(systemName: "arrow.right")
        .font(.system(size: 10, weight: .semibold))
        .foregroundStyle(frame.file ? Style.brand : Color.secondary)
        .position(x: 100, y: size.height / 2 + 4)
      VStack(alignment: .leading, spacing: 5) {
        ForEach(0..<4, id: \.self) { line in
          Capsule().fill(Color.black.opacity(line == 0 ? 0.3 : 0.15))
            .frame(width: [40, 52, 46, 30][line], height: 3)
            .opacity(line < frame.lines ? 1 : 0)
        }
        Spacer(minLength: 0)
      }
      .padding(8)
      .frame(width: 70, height: 60, alignment: .topLeading)
      .background(
        RoundedRectangle(cornerRadius: 5, style: .continuous).fill(Color.white)
          .overlay(
            RoundedRectangle(cornerRadius: 5, style: .continuous)
              .strokeBorder(Color.black.opacity(0.2), lineWidth: 0.5))
      )
      .scaleEffect(frame.file ? 1 : 0.7)
      .opacity(frame.file ? 1 : 0)
      .position(x: 150, y: size.height / 2 + 4)
    }
    .animation(Style.Motion.pop.curve, value: frame.file)
    .animation(Style.Motion.settle.curve, value: frame.lines)
  }

  /// 录着：菜单栏一个红点，一扇窗口；屏幕底下一条字幕（关着没有），「我」强调色、「对方」灰。
  /// 改错字那一段：边录边出字关着、按住说话开着时也画字幕（演的是「说完一句改对」）
  private func recording(_ size: CGSize) -> some View {
    let shows = live || (shown == .liveCorrect && correct)
    return ZStack(alignment: .topLeading) {
      ThumbnailBlock(radius: 4)
        .frame(width: size.width * 0.6, height: size.height * 0.5)
        .position(x: size.width / 2, y: size.height * 0.42)
      Circle().fill(Color(nsColor: .systemRed)).frame(width: 5, height: 5)
        .position(x: size.width - 14, y: 3.5)
      if shows {
        VStack(alignment: .leading, spacing: 4) {
          ForEach(0..<2, id: \.self) { line in
            HStack(spacing: 5) {
              Circle().fill(line == 0 ? Style.brand : Color.white.opacity(0.55))
                .frame(width: 5, height: 5)
              TranscribeDemoLine(
                blocky: blocky, seed: line + 5, mistake: shown == .liveCorrect && line == 0,
                fixed: frame.fixed, light: true)
            }
            .opacity(line < frame.lines ? 1 : 0)
          }
        }
        .padding(.horizontal, 10)
        .padding(.vertical, 6)
        .frame(width: size.width * 0.72, alignment: .leading)
        .background(Color.black.opacity(0.72), in: RoundedRectangle(cornerRadius: 6))
        .position(x: size.width / 2, y: size.height - 18)
        .animation(Style.Motion.settle.curve, value: frame.lines)
        .animation(Style.Motion.pop.curve, value: frame.fixed)
      }
    }
  }

  // MARK: 演

  private func cycle(_ scene: TranscribeDemoScene) async {
    let pause = TranscribeDemoFocus.pause
    withTransaction(.instant) {
      shown = scene
      frame = TranscribeDemoFrame()
    }
    guard await pause(400) else { return }
    switch scene {
    case .open:
      frame.file = true
      guard await pause(500) else { return }
      for line in 1...4 {
        frame.lines = line
        guard await pause(380) else { return }
      }
      guard await pause(1300) else { return }
    case .language, .glossary:
      for line in 1...4 {
        frame.talk = line
        frame.lines = line
        guard await pause(450) else { return }
      }
      frame.talk = 0
      if scene == .glossary && fixes(scene) {
        guard await pause(700) else { return }
        frame.fixed = true
      }
      guard await pause(1500) else { return }
    case .holdToTalk:
      frame.held = true
      guard hold else {
        guard await pause(900) else { return }
        frame.held = false
        guard await pause(1500) else { return }
        break
      }
      for beat in 1...5 {
        frame.talk = beat
        guard await pause(280) else { return }
      }
      frame.held = false
      frame.talk = 0
      guard await pause(350) else { return }
      frame.lines = 1
      guard await pause(1700) else { return }
    case .live, .liveCorrect:
      for line in 1...2 {
        frame.lines = line
        for beat in 1...3 {
          frame.talk = beat + line
          guard await pause(300) else { return }
        }
      }
      frame.talk = 0
      if scene == .liveCorrect && fixes(scene) {
        guard await pause(500) else { return }
        frame.fixed = true
      }
      guard await pause(1500) else { return }
    }
    _ = await pause(400)
  }
}

/// 文字稿里的一行：方块字（一格格一样宽）或长短不一的词；mistake 的那个词认错了（橙、波浪线），fixed 后改成对的（强调色）
struct TranscribeDemoLine: View {
  let blocky: Bool
  let seed: Int
  var mistake = false
  var fixed = false
  /// 深底上（字幕）
  var light = false

  var body: some View {
    let ink = light ? Color.white.opacity(0.75) : Color.black.opacity(0.22)
    let widths: [CGFloat] = Self.words(seed)
    HStack(spacing: blocky ? 1.5 : 3) {
      ForEach(widths.indices, id: \.self) { index in
        let wrong = mistake && index == 2
        let color = wrong ? (fixed ? Style.brand : Color(nsColor: .systemOrange)) : ink
        Group {
          if blocky {
            HStack(spacing: 1.5) {
              ForEach(0..<max(1, Int(widths[index] / 6)), id: \.self) { _ in
                RoundedRectangle(cornerRadius: 0.8, style: .continuous).fill(color)
                  .frame(width: 4.5, height: 4.5)
              }
            }
          } else {
            Capsule().fill(color).frame(width: widths[index], height: 3.5)
          }
        }
        .overlay(alignment: .bottom) {
          if wrong && !fixed {
            TranscribeDemoSquiggle()
              .stroke(Color(nsColor: .systemOrange), lineWidth: 0.8)
              .frame(height: 2.5)
              .offset(y: 3.5)
          }
        }
      }
    }
  }

  /// 一行里几个词多宽（摆出来的）
  static func words(_ seed: Int) -> [CGFloat] {
    let all: [CGFloat] = [14, 22, 18, 10, 26, 12, 20, 16, 24, 8]
    return (0..<5).map { all[(seed * 3 + $0) % all.count] }
  }
}

/// 认错的词底下那道波浪线（拼写检查的样子）
nonisolated struct TranscribeDemoSquiggle: Shape {
  func path(in rect: CGRect) -> Path {
    var path = Path()
    let step: CGFloat = 2
    var x = rect.minX
    path.move(to: CGPoint(x: x, y: rect.midY))
    var up = true
    while x < rect.maxX {
      x += step
      path.addLine(to: CGPoint(x: min(x, rect.maxX), y: up ? rect.minY : rect.maxY))
      up.toggle()
    }
    return path
  }
}
