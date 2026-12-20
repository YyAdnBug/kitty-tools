// 设置 › 录制在右边演示窗格里的画面（2026-12-18 推到全部页；骨架在 SettingsDemoPane.swift，共用小件在 PaneParts.swift，
// 访达窗口、视频卡的样子借截图页的 ScreenshotPaneFinder / ScreenshotPaneVideo）。一小块写实的桌面，一扇文稿开着「产品周会纪要」。
// 按行分三种场景（同一种场景里扫过只是那一圈挪）：
// - 录屏（没停在哪一行、清晰度、倒数、显示光标、显示按键时、按键）：被录的那一块外面一圈强调色边框，底下深色录制 HUD
//   （● 计时 ｜ 系统声音、麦克风照录制条上的开关 ｜ 暂停 ｜ 放弃、强调色的停止），画面里的指针和点按圈（录制条开着「显示点按」时）、
//   底部的按键胶囊（开着「显示按键」时；只显示快捷键时打字不进画面）。倒数停在行上循环演 3、2、1 再录（倒数时边框是虚线），
//   按键循环演 ↩ 开始 → 录着 → 再按录屏的快捷键停止、视频卡落到角落；清晰度是角落那张视频卡和它的大小
// - 录音（来源、麦克风）：屏幕底部的录音控制条——待录时两个来源开关照选的亮着，录着时计时、电平和下面一行用的麦克风
// - 保存到：访达里那个文件夹，录完的视频排在最前面、选中着，角落的视频卡上一枚文件夹名
// 一切是摆出来的：不录、不开麦克风、不读设备列表（麦克风的名字是摆的）、不写偏好。

import SwiftUI
import UniformTypeIdentifiers

struct RecordPane: View {
  let item: SettingsItem?
  let step: Int
  @AppStorage(Prefs.screenRecordCountdown) private var countdown = 3
  @AppStorage(Prefs.screenRecordShowsCursor) private var showsCursor = true
  @AppStorage(Prefs.screenRecordSharpness) private var sharpness = ScreenRecorder.Sharpness.original
  @AppStorage(Prefs.screenRecordKeysShortcutsOnly) private var shortcutsOnly = false
  @AppStorage(Prefs.screenRecordSystemAudio) private var systemAudio = true
  @AppStorage(Prefs.screenRecordMicrophone) private var microphone = false
  @AppStorage(Prefs.screenRecordShowsClicks) private var showsClicks = false
  @AppStorage(Prefs.screenRecordShowsKeys) private var showsKeys = false
  @AppStorage(Prefs.audioRecordSource) private var audioSource = AudioRecorder.Source.microphone
  @AppStorage(Prefs.screenRecordMicrophoneDevice) private var microphoneDevice: String?
  @AppStorage(Prefs.screenshotSaveDirectory) private var savedDirectory: String?
  @AppStorage(Prefs.screenshotSaveDirectoryName) private var savedName: String?
  @AppStorage(HotKeyAction.screenRecord.prefsKey) private var recordKey: Data?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  enum Spot: Hashable {
    case region, hud, pointer, keys, card, sources, mic, folder, shortcut
  }

  private static let size = SettingsPaneCard.picture

  // MARK: 每一行怎么讲

  static func point(_ item: SettingsItem?) -> PanePoint {
    switch item {
    case .recordSharpness?:
      PanePoint(spot: Spot.card, tag: "录好的视频", note: "原始和屏幕一样清楚；标准在高分屏上宽高各减半，文件小一半、小字糊一些。")
    case .recordCountdown?:
      PanePoint(
        spot: Spot.hud, tag: "倒数", note: "点开始录制后先数几秒再录，倒数不进文件；点数字马上开始。",
        beats: [700, 700, 700, 2200])
    case .recordCursor?:
      PanePoint(
        spot: Spot.pointer, tag: "指针", note: "录下来的画面里有没有鼠标指针；录制条开着「显示点按」时，点一下画一个圈。")
    case .recordKeysShown?:
      PanePoint(
        spot: Spot.keys, tag: "按键胶囊", note: "录制条开着「显示按键」时，按的键出现在画面底部；只显示快捷键时打字不进画面。")
    case .recordAudioSource?:
      PanePoint(spot: Spot.sources, tag: "录哪一路", note: "录音录麦克风、电脑里放出来的声音，或者两样一起；控制条上也能切。")
    case .recordSaveFolder?:
      PanePoint(
        spot: Spot.folder, tag: "保存到", note: "录完的文件存进这个文件夹，和截图的「快速保存到」是同一个。", beats: [900, 2200])
    case .recordMicrophone?:
      PanePoint(spot: Spot.mic, tag: "用的麦克风", note: "录屏、录音都用它；选的那个没接着时用系统默认的输入。")
    case .recordKeys?:
      PanePoint(
        spot: Spot.shortcut, tag: "按的键", note: "框好区域按 ↩ 开始，再按一次录屏的快捷键停止；Esc 取消。",
        beats: [1000, 1400, 2000])
    default:
      PanePoint(title: "录制现在的样子", note: "停在左边任意一行上，这里就指给你看它管的是哪一块。")
    }
  }

  // MARK: 画面

  private enum Scene { case screen, audio, saved }

  private var scene: Scene {
    switch item {
    case .recordAudioSource?, .recordMicrophone?: .audio
    case .recordSaveFolder?: .saved
    default: .screen
    }
  }

  var body: some View {
    ZStack(alignment: .topLeading) {
      PaneDesk()
      document.offset(x: 14, y: 16)
      switch scene {
      case .screen: screenScene
      case .audio: audioBar
      case .saved: savedScene
      }
    }
    .frame(width: Self.size.width, height: Self.size.height, alignment: .topLeading)
    .clipped()
    .animation(reduceMotion ? nil : Style.Motion.settle.curve, value: changes)
    .accessibilityHidden(true)
  }

  private var changes: [String] {
    [
      "\(countdown)", "\(showsCursor)", sharpness.rawValue, "\(shortcutsOnly)",
      "\(systemAudio)", "\(microphone)", "\(showsClicks)", "\(showsKeys)", audioSource.rawValue,
      microphoneDevice ?? "-", savedDirectory ?? "-",
    ]
  }

  /// 被录的那一扇文稿：周会纪要（标题、三条）
  private var document: some View {
    PaneWindow(title: Text("产品周会纪要"), size: CGSize(width: 214, height: 118)) {
      VStack(alignment: .leading, spacing: 4) {
        Text("产品周会纪要").font(.system(size: 9, weight: .bold))
        Text("1. 首页改版下周三上线").font(.system(size: 6.5))
        Text("2. 搜索框挪到顶上").font(.system(size: 6.5))
        Text("3. 录屏教程放进帮助中心").font(.system(size: 6.5))
        Text("负责人：林晓、周明").font(.system(size: 6)).foregroundStyle(.secondary)
      }
      .foregroundStyle(Color(nsColor: .textColor))
      .lineLimit(1)
      .padding(8)
    }
  }

  // MARK: 录屏

  /// 被录的那一块
  private static let region = CGRect(x: 10, y: 12, width: 222, height: 126)

  /// 这一步在录屏的哪个阶段：框好了还没开始 / 倒数 / 录着 / 停了
  private enum Stage {
    case ready
    case counting(Int)
    case recording, stopped
  }

  private var stage: Stage {
    switch item {
    case .recordCountdown?:
      guard countdown > 0, step < 3 else { return .recording }
      return .counting(max(countdown - step * (countdown > 3 ? 2 : 1), 1))
    case .recordKeys?:
      return step == 0 ? .ready : step == 1 ? .recording : .stopped
    case .recordSharpness?: return .stopped
    default: return .recording
    }
  }

  private var screenScene: some View {
    let region = Self.region
    let stage = stage
    let live: Bool = {
      if case .stopped = stage { return false }
      return true
    }()
    let dashed: Bool = {
      switch stage {
      case .ready, .counting: return true
      default: return false
      }
    }()
    return ZStack(alignment: .topLeading) {
      if live {
        Rectangle()
          .strokeBorder(
            Style.brand, style: StrokeStyle(lineWidth: 1.2, dash: dashed ? [3, 2] : [])
          )
          .frame(width: region.width + 4, height: region.height + 4)
          .paneSpot(Spot.region, also: [Spot.hud, Spot.shortcut])
          .offset(x: region.minX - 2, y: region.minY - 2)
        pointer
        if showsKeys || item == .recordKeysShown { keyCapsule }
        hud(stage)
          .frame(width: region.maxX, alignment: .trailing)
          .offset(y: region.maxY + 5)
          .transition(.opacity.combined(with: .scale(scale: 0.94, anchor: .top)))
      } else {
        videoCard(badge: nil).transition(.offset(x: -50, y: -60).combined(with: .opacity))
      }
      if item == .recordKeys { keysStrip(stage) }
    }
  }

  /// 画面里的指针（显示光标关着时指着这一行画虚线）和点按圈（开着「显示点按」时；停在显示光标上也画，给这一行看清点在哪）
  private var pointer: some View {
    let spot = CGPoint(x: 92, y: 62)
    // 圈和指针摆在一块 15 × 22 里（圈的正中是指针的尖），整块描圈、整块挪到点按的地方
    return ZStack(alignment: .topLeading) {
      if showsClicks || item == .recordCursor {
        ZStack {
          Circle().fill(Style.brand.mix(with: .white, by: 0.3).opacity(0.5))
          Circle().strokeBorder(Style.brand, lineWidth: 1.2)
          Circle().strokeBorder(.white, lineWidth: 0.8).padding(-1).shadow(
            color: .black.opacity(0.25), radius: 1)
        }
        .frame(width: 15, height: 15)
      }
      if showsCursor {
        StageCursor().offset(x: 6.5, y: 6.5)
          .transition(.opacity)
      } else if item == .recordCursor {
        PaneGhost(radius: 4).frame(width: 12, height: 16).offset(x: 4.5, y: 4.5)
      }
    }
    .frame(width: 18, height: 22, alignment: .topLeading)
    .paneSpot(Spot.pointer)
    .offset(x: spot.x - 7.5, y: spot.y - 7.5)
  }

  /// 底部的按键胶囊：全部按键时打的字和快捷键都在，只显示快捷键时只有 ⌘S
  private var keyCapsule: some View {
    HStack(spacing: 4) {
      if !shortcutsOnly {
        ForEach(["H", "I", "⇧1"], id: \.self) { key in Text(verbatim: key) }
          .transition(.opacity)
      }
      Text(verbatim: "⌘S")
    }
    .font(.system(size: 8, weight: .semibold, design: .rounded))
    .foregroundStyle(Color(nsColor: Style.HUD.text))
    .padding(.horizontal, 7)
    .frame(height: 15)
    .background(Color(nsColor: Style.HUD.solidFill), in: Capsule())
    .paneSpot(Spot.keys)
    .frame(width: Self.region.width)
    .offset(x: Self.region.minX, y: Self.region.maxY - 24)
  }

  /// 录制 HUD：倒数时 [3 秒后开始 ｜ ✕ 取消]；录着时 [● 0:12 ｜ 系统声音 麦克风 ｜ ⏸ ｜ ✕ ■]；框好还没开始时是录制条
  /// [系统声音 麦克风 显示点按 显示按键 ｜ 取消 ● 开始录制]
  @ViewBuilder private func hud(_ stage: Stage) -> some View {
    switch stage {
    case .counting(let seconds):
      hudBar {
        Text(verbatim: "\(seconds)").font(.system(size: 9, weight: .bold, design: .rounded))
          .contentTransition(.opacity)  // 不用 numericText：窗格循环演，字形缓存只涨不回（Whisker §8）
        Text("秒后开始").font(.system(size: 6))
        hudSeparator
        Image(systemName: "xmark").font(.system(size: 5.5, weight: .bold))
        Text("取消").font(.system(size: 6))
      }
      .paneSpot(Spot.hud, also: [Spot.shortcut])
    case .ready:
      hudBar {
        sound("speaker.wave.2.fill", "speaker.slash.fill", on: systemAudio)
        sound("mic.fill", "mic.slash.fill", on: microphone)
        sound("cursorarrow.click.2", "cursorarrow", on: showsClicks)
        sound("keyboard.fill", "keyboard", on: showsKeys)
        hudSeparator
        Text("取消").font(.system(size: 6))
        Image(systemName: "circle.fill").font(.system(size: 5))
          .foregroundStyle(Color(nsColor: .systemRed))
          .frame(width: 10, height: 10)
          .overlay(Circle().strokeBorder(.white.opacity(0.9), lineWidth: 0.8))
      }
      .paneSpot(Spot.hud, also: [Spot.shortcut])
    default:
      hudBar {
        Circle().fill(Color(nsColor: .systemRed)).frame(width: 4, height: 4)
        Text(verbatim: "0:12").font(.system(size: 7, weight: .medium).monospacedDigit())
        if systemAudio || microphone {
          hudSeparator
          sound("speaker.wave.2.fill", "speaker.slash.fill", on: systemAudio)
          sound("mic.fill", "mic.slash.fill", on: microphone)
        }
        hudSeparator
        Image(systemName: "pause.fill").font(.system(size: 5.5))
        hudSeparator
        Image(systemName: "xmark").font(.system(size: 5.5, weight: .bold))
        Image(systemName: "stop.fill").font(.system(size: 4.5))
          .foregroundStyle(Color(nsColor: Style.Shot.onAccent))
          .frame(width: 10, height: 10)
          .background(Circle().fill(Color(nsColor: Style.Shot.accent)))
      }
      .paneSpot(Spot.hud, also: [Spot.shortcut])
    }
  }

  private func sound(_ on: String, _ off: String, on isOn: Bool) -> some View {
    Image(systemName: isOn ? on : off).font(.system(size: 5.5, weight: .semibold))
      .foregroundStyle(
        isOn ? Color(nsColor: Style.Shot.accent) : Color(nsColor: Style.HUD.tertiaryText)
      )
      .frame(width: 8)
  }

  private func hudBar(@ViewBuilder _ content: () -> some View) -> some View {
    HStack(spacing: 3.5) { content() }
      .foregroundStyle(Color(nsColor: Style.HUD.text))
      .lineLimit(1)
      .fixedSize()
      .padding(.horizontal, 6)
      .frame(height: 15)
      .background(
        Color(nsColor: Style.HUD.fill), in: RoundedRectangle(cornerRadius: 5.5, style: .continuous)
      )
      .overlay(
        RoundedRectangle(cornerRadius: 5.5, style: .continuous)
          .strokeBorder(Color(nsColor: Style.HUD.innerStroke), lineWidth: 0.4)
      )
      .shadow(color: .black.opacity(0.3), radius: 2, y: 1)
  }

  private var hudSeparator: some View {
    Rectangle().fill(Color(nsColor: Style.HUD.separator)).frame(width: 0.5, height: 7)
  }

  /// 按键（过程）：左下角演到哪一步哪个键按下去：↩ 开始 → 再按录屏的快捷键停止
  private func keysStrip(_ stage: Stage) -> some View {
    let stop = HotKey.stored(recordKey, fallback: HotKeyAction.screenRecord.defaultHotKey)?.display
    let ready: Bool = {
      if case .ready = stage { return true }
      return false
    }()
    let stopped: Bool = {
      if case .stopped = stage { return true }
      return false
    }()
    return HStack(spacing: 6) {
      keyChip(key: "↩", title: Text("开始录"), on: ready)
      if let stop { keyChip(key: stop, title: Text("停止"), on: stopped) }
      keyChip(key: "Esc", title: Text("取消"), on: false)
    }
    .paneSpot(Spot.shortcut)
    .offset(x: 8, y: Self.size.height - 26)
  }

  private func keyChip(key: String, title: Text, on: Bool) -> some View {
    HStack(spacing: 2.5) {
      PaneKey(text: key, primary: on, pressed: on)
      title.font(.system(size: 6, weight: on ? .semibold : .regular))
        .foregroundStyle(.white.opacity(on ? 0.95 : 0.75))
    }
    .fixedSize()
    .padding(.horizontal, 4)
    .frame(height: 14)
    .background(Color(nsColor: Style.HUD.fill), in: Capsule())
  }

  /// 角落的视频卡：录好的那一段（文稿那一帧缩小、时长）；清晰度这一行下面一行写分辨率和大小，存好时一枚文件夹名
  private func videoCard(badge: String?) -> some View {
    let shape = RoundedRectangle(cornerRadius: 4, style: .continuous)
    let standard = sharpness == .standard
    return VStack(alignment: .trailing, spacing: 3) {
      ZStack {
        document.scaleEffect(0.34).frame(width: 214 * 0.34, height: 118 * 0.34)
          .opacity(standard ? 0.8 : 1)
        Image(systemName: "play.fill").font(.system(size: 6, weight: .bold))
          .foregroundStyle(Color(nsColor: Style.HUD.text))
          .frame(width: 12, height: 12)
          .background(Color(nsColor: Style.HUD.fill), in: Circle())
        Text(verbatim: "0:12").font(.system(size: 5, weight: .semibold).monospacedDigit())
          .foregroundStyle(Color(nsColor: Style.HUD.text))
          .padding(.horizontal, 2.5).frame(height: 7)
          .background(Color(nsColor: Style.HUD.fill), in: Capsule())
          .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .bottomLeading)
          .padding(2.5)
      }
      .frame(width: 72, height: 40)
      .background(Color(white: 0.2))
      .shotCard(shape)
      .overlay(alignment: .topTrailing) {
        if let badge {
          Label {
            Text(verbatim: badge)
          } icon: {
            Image(systemName: "folder.fill")
          }
          .font(.system(size: 5.5, weight: .semibold))
          .lineLimit(1)
          .fixedSize()
          .foregroundStyle(Color(nsColor: Style.Shot.onAccent))
          .padding(.horizontal, 4)
          .frame(height: 10)
          .background(Capsule().fill(Color(nsColor: Style.Shot.accent)))
          .offset(x: 5, y: -5)
          .transition(.scale(scale: 0.4).combined(with: .opacity))
        }
      }
      if item == .recordSharpness {
        Group {
          if standard {
            Text(verbatim: "1440 × 900 · \((38_000_000).formatted(.byteCount(style: .file)))")
          } else {
            Text(verbatim: "2880 × 1800 · \((86_000_000).formatted(.byteCount(style: .file)))")
          }
        }
        .font(.system(size: 6, weight: .medium).monospacedDigit())
        .foregroundStyle(.white)
        .padding(.horizontal, 4)
        .frame(height: 11)
        .background(Color(nsColor: Style.HUD.fill), in: Capsule())
        .transition(.opacity)
      }
    }
    .paneSpot(Spot.card, also: [Spot.shortcut, Spot.folder])
    .frame(width: Self.size.width - 8, alignment: .trailing)
    .offset(y: Self.size.height - (item == .recordSharpness ? 62 : 48))
  }

  // MARK: 录音

  /// 屏幕底部的录音控制条：待录（来源）时两个来源开关照选的亮着 ｜ ✕ ●；录着（麦克风）时 ● 计时 + 电平、下面一行用的麦克风 ｜ ⏸ ｜ ✕ ■
  private var audioBar: some View {
    Group {
      if item == .recordAudioSource {
        hudBar {
          HStack(spacing: 3) {
            sourceChip(
              "speaker.wave.2.fill", off: "speaker.slash.fill", on: audioSource != .microphone)
            sourceChip("mic.fill", off: "mic.slash.fill", on: audioSource != .system)
          }
          .paneSpot(Spot.sources)
          hudSeparator
          Image(systemName: "xmark").font(.system(size: 5.5, weight: .bold))
          Image(systemName: "circle.fill").font(.system(size: 6))
            .foregroundStyle(Color(nsColor: .systemRed))
            .frame(width: 11, height: 11)
            .overlay(Circle().strokeBorder(.white.opacity(0.9), lineWidth: 0.8))
        }
      } else {
        hudBar {
          VStack(alignment: .leading, spacing: 1) {
            HStack(spacing: 3) {
              Circle().fill(Color(nsColor: .systemRed)).frame(width: 4, height: 4)
              Text(verbatim: "0:42").font(.system(size: 7, weight: .medium).monospacedDigit())
              HStack(spacing: 1) {
                ForEach(Self.levels.indices, id: \.self) { index in
                  Capsule().fill(Color(nsColor: Style.HUD.text)).frame(
                    width: 1.2, height: Self.levels[index])
                }
              }
            }
            Group {
              if microphoneDevice == nil {
                Text("MacBook Pro 麦克风")
              } else {
                Text("USB 麦克风")
              }
            }
            .font(.system(size: 5))
            .foregroundStyle(Color(nsColor: Style.HUD.secondaryText))
            .paneSpot(Spot.mic)
          }
          hudSeparator
          Image(systemName: "pause.fill").font(.system(size: 5.5))
          hudSeparator
          Image(systemName: "xmark").font(.system(size: 5.5, weight: .bold))
          Image(systemName: "stop.fill").font(.system(size: 4.5))
            .foregroundStyle(Color(nsColor: Style.Shot.onAccent))
            .frame(width: 10, height: 10)
            .background(Circle().fill(Color(nsColor: Style.Shot.accent)))
        }
        .frame(height: 22)
      }
    }
    .frame(width: Self.size.width)
    .offset(y: Self.size.height - 36)
  }

  private static let levels: [CGFloat] = [3, 5, 8, 4, 7, 9, 5, 3]

  private func sourceChip(_ symbol: String, off: String, on: Bool) -> some View {
    Image(systemName: on ? symbol : off)
      .font(.system(size: 6, weight: .semibold))
      .foregroundStyle(
        on ? Color(nsColor: Style.Shot.accent) : Color(nsColor: Style.HUD.tertiaryText)
      )
      .frame(width: 12, height: 11)
      .background(
        RoundedRectangle(cornerRadius: 3).fill(
          on ? Color(nsColor: Style.HUD.selectedFill) : Color(nsColor: Style.HUD.chipFill)))
  }

  // MARK: 保存到

  /// 文件夹叫什么（同截图页快速保存到：选过的名字，没选过是系统截屏的位置，都没有是桌面）
  private var folderName: String {
    if let name = SaveFolderName.of(directory: savedDirectory, name: savedName) { return name }
    if let path = UserDefaults(suiteName: "com.apple.screencapture")?.string(forKey: "location") {
      return (path as NSString).lastPathComponent
    }
    return String(localized: "桌面")
  }

  private var savedScene: some View {
    let saved = step >= 1
    return ZStack(alignment: .topLeading) {
      ScreenshotPaneFinder(
        folder: folderName,
        rows: (saved ? [(UTType.mpeg4Movie, Text("录屏 2026-12-18 10.24.mp4"))] : [])
          + [
            (.mpeg4Audio, Text("录音 2026-12-18 09.10.m4a")),
            (.png, Text("截图 2026-12-17 18.02.png")),
          ],
        selected: saved ? 0 : nil
      )
      .paneSpot(Spot.folder)
      .offset(x: 12, y: 74)
      if saved {
        videoCard(badge: folderName).transition(.opacity)
      } else {
        hud(.recording)
          .frame(width: Self.region.maxX, alignment: .trailing)
          .offset(y: Self.region.maxY + 5)
      }
    }
  }
}
