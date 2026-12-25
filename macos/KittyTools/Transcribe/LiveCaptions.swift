// 边录边转的一次（插件「转文字」第 5 批，拍板 L1 / A2，PLAN §10「转文字」）：录屏、录音开始时 AppDelegate 建一个（录制条或
// 设置 › 转文字打开了「边录边出字」、添加了转文字插件、这台 Mac 支持、至少录一路声音），录制结束时交回录下的文件：等识别收尾，
// 把文字稿存成文件旁边的同名 .md（点「转文字」直接打开，不用再转）。放弃、取消的录制不存。识别本身在 LiveTranscriber。
// 字幕窗：真正开始写的那一刻出现在被录的屏底部、录制 HUD 上面，一块深色 HUD（录制 HUD 同一个皮肤：26 是深色液态玻璃），
// 最近三句，白字定稿、灰字草稿，两路都录时前面标「我」「对方」。普通 NSPanel 实例（mac-overlay-panel §1 不子类化）：
// 状态栏层级、不激活本 App、不当 key、能拖、所有桌面都在；不进录像（录屏的过滤器排除本 App 的窗口，它不在例外里；只录声音时
// 整个本 App 都排除）；悬停出 ✕，只关字幕窗，照录照转。语言模型没装、这台 Mac 认不了这种语言时这次不出字，岛上说一声。

import AppKit
import OSLog
import SwiftUI

final class LiveCaptions {
  /// 这次录制要不要边录边转
  static func wanted(_ defaults: UserDefaults = .standard) -> Bool {
    Feature.transcribe.isOn && Transcriber.isAvailable
      && defaults.bool(forKey: Prefs.transcribeLive)
  }

  /// 交给录制那边的口子（开始写时顺带把字幕窗摆出来）
  private(set) var hooks: LiveHooks!
  /// LiveTranscriber（macOS 26 的类型，存成 AnyObject：存储属性不能按系统版本标）
  private let transcriber: AnyObject
  private let island: Island?
  private let screen: NSScreen?
  /// 翻译服务列表（打开了边录边改时从里面挑大模型，同纠错、总结）
  private let services: [TranslateService]
  private var panel: NSPanel?
  private var started = false
  /// 开识别的那一步（登记语言、开分析器，零点几秒）：录完时先等它，不然后开起来的那一路没人收尾
  private var starting: Task<Void, Never>?
  private var closedByUser = false
  /// 插件移除了（stop）：之后才开始写的（录屏倒数、等麦克风授权框时移除的）不再开识别、摆字幕窗，开不起来也不出岛
  private var stopped = false

  /// 一路声音都不录、系统不支持时 nil。screen：字幕窗摆在哪块屏（被录的那块；录音是鼠标所在的屏）
  init?(
    microphone: Bool, system: Bool, screen: NSScreen?, island: Island?,
    services: [TranslateService]
  ) {
    guard #available(macOS 26, *), microphone || system else { return nil }
    var sources = Set<LiveTranscriber.Source>()
    if microphone { sources.insert(.microphone) }
    if system { sources.insert(.system) }
    let live = LiveTranscriber(sources: sources)
    transcriber = live
    self.island = island
    self.screen = screen
    self.services = services
    let base = live.hooks
    hooks = LiveHooks(
      listen: base.listen,
      span: { [weak self] recording in
        base.span(recording)
        if recording { self?.begin() }
      }, lanes: base.lanes)
  }

  /// 第一次开始写：开识别、摆字幕窗。开不了（语言模型没装……）岛上说一声、收起字幕窗，录制照常
  private func begin() {
    guard #available(macOS 26, *), !started, !stopped, let live = transcriber as? LiveTranscriber,
      live.hasLanes
    else { return }
    started = true
    showPanel(live)
    // 边录边改（A1，默认关）：每句定稿交给翻译里第一个启用的大模型；出错岛上说一声，这次不再发
    let defaults = UserDefaults.standard
    if defaults.bool(forKey: Prefs.transcribeLiveCorrect) {
      live.correction = .init(
        service: TranscriptAI.services(services)[0],
        glossary: TranscriptAI.glossary(defaults.string(forKey: Prefs.transcribeGlossary) ?? ""))
      live.onCorrectionFailed = { [weak self] message in
        self?.island?.show(
          "边录边改停了", detail: "\(message)", tone: .warning, symbol: TranscribeCenter.symbol)
      }
    }
    starting = Task {
      do {
        try await live.start(locale: TranscribeCenter.defaultLocale())
      } catch {
        // 开了一半的那一路也停掉：岛上说没出字，录完就不该再存一份
        live.cancel()
        panel?.orderOut(nil)
        panel = nil
        guard !stopped else { return }  // 插件移除了：不用再说没出字
        let failure = error as? Transcriber.Failure ?? .failed(error.localizedDescription)
        island?.show(
          "这次没能边录边出字", detail: "\(Self.reason(failure))", tone: .warning,
          symbol: TranscribeCenter.symbol)
      }
    }
  }

  static func reason(_ failure: Transcriber.Failure) -> String {
    switch failure {
    case .needsDownload:
      // 第七轮体检 U8：设置里现在能直接下（原来只能先转一个文件、按提示下）
      String(localized: "这种语言的模型还没下载：到 设置 › 转文字 里下载")
    default: TranscribeCenter.reason(failure)
    }
  }

  /// 录完：等识别收尾，文字稿存成文件旁边的 .md。没录下东西（取消、放弃）就不存。识别中途断了的照存、岛上说到哪为止，
  /// retranscribe：点了「重新转」（对标排查 dictation-A4）
  func finish(
    file: URL?, duration: Double, dataDirectory: URL, retranscribe: @escaping (URL) -> Void
  ) async {
    close()
    guard #available(macOS 26, *), let live = transcriber as? LiveTranscriber else { return }
    await starting?.value
    guard let file else { return live.cancel() }
    let segments = await live.finish()
    defer {
      if let reason = live.failure {
        let again = Island.Action("重新转") { retranscribe(file) }
        if segments.isEmpty {
          island?.show(
            "这次没能边录边出字", detail: "\(reason)", tone: .warning, symbol: TranscribeCenter.symbol,
            actions: [again])
        } else {
          island?.show(
            "文字稿只到 \(Transcript.stamp(min(live.reach, duration)))，后面的没转出来", detail: "\(reason)",
            tone: .warning, symbol: TranscribeCenter.symbol, actions: [again])
        }
      }
    }
    guard !segments.isEmpty, let locale = live.locale else { return }
    let transcript = Transcript(
      locale: locale.identifier,
      segments: segments.map { segment in
        var segment = segment
        segment.start = min(segment.start, duration)
        segment.end = min(max(segment.start, segment.end), duration)
        return segment
      },
      duration: duration, created: .now, summary: nil, media: file.lastPathComponent)
    do {
      _ = try await TranscriptFiles.write(
        transcript.markdown(
          title: file.deletingPathExtension().lastPathComponent,
          language: TranscribeCenter.languageName(locale)),
        for: file, dataDirectory: dataDirectory)
    } catch {
      Log.transcribe.error("边录边转的文字稿没存上：\(Log.reason(error))")
    }
  }

  /// 转文字插件移除了：收起字幕窗、停掉识别和边录边改，这次录完不存文字稿（录制照常）
  func stop() {
    stopped = true
    close()
    guard #available(macOS 26, *), let live = transcriber as? LiveTranscriber else { return }
    live.cancel()
  }

  /// 字幕窗收起（录制结束、用户点 ✕）；识别照常
  private func close() {
    panel?.orderOut(nil)
    panel = nil
  }

  // MARK: - 字幕窗

  static let panelSize = NSSize(width: 600, height: 112)

  @available(macOS 26, *)
  private func showPanel(_ live: LiveTranscriber) {
    guard panel == nil, !closedByUser else { return }
    let panel = NSPanel(
      contentRect: NSRect(origin: .zero, size: Self.panelSize),
      styleMask: [.nonactivatingPanel, .borderless], backing: .buffered, defer: false)
    panel.level = .statusBar
    panel.isFloatingPanel = true
    panel.hidesOnDeactivate = false
    panel.becomesKeyOnlyIfNeeded = true
    panel.isMovableByWindowBackground = true
    panel.isOpaque = false
    panel.backgroundColor = .clear
    panel.hasShadow = true
    panel.isReleasedWhenClosed = false
    panel.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary]
    let surface = NSView()
    let host = NSHostingView(
      rootView: LiveCaptionView(live: live) { [weak self] in
        self?.closedByUser = true
        self?.close()
      })
    host.appearance = NSAppearance(named: .darkAqua)
    host.frame = NSRect(origin: .zero, size: Self.panelSize)
    host.autoresizingMask = [.width, .height]
    surface.addSubview(host)
    let glass = Style.HUD.glass(cornerRadius: Style.Radius.panel, content: surface)
    glass.frame = NSRect(origin: .zero, size: Self.panelSize)
    panel.contentView = glass
    if let visible = (screen ?? NSScreen.main)?.visibleFrame {
      // 底部居中，在录制 HUD（离底 24、高 40）上面
      panel.setFrameOrigin(
        NSPoint(x: visible.midX - Self.panelSize.width / 2, y: visible.minY + 24 + 40 + 16))
    }
    panel.orderFrontRegardless()
    self.panel = panel
  }
}

/// 字幕窗里的字：最近三句，新的在下面；一句太长只留后面（看得到正在说的）
@available(macOS 26, *)
struct LiveCaptionView: View {
  let live: LiveTranscriber
  let close: () -> Void
  @State private var hovering = false

  var body: some View {
    let lines = live.lines(last: 3)
    ZStack(alignment: .topTrailing) {
      VStack(alignment: .leading, spacing: 5) {
        if lines.isEmpty {
          Text("在听…").foregroundStyle(Color(nsColor: Style.HUD.tertiaryText))
        }
        ForEach(lines) { line in
          HStack(alignment: .firstTextBaseline, spacing: 8) {
            if let speaker = line.speaker {
              Text(verbatim: speaker)
                .font(.system(size: 12, weight: .semibold))
                .foregroundStyle(Color(nsColor: Style.HUD.secondaryText))
                .lineLimit(1)
                .frame(minWidth: 28, alignment: .leading)
            }
            Text(verbatim: line.text)
              .foregroundStyle(
                Color(nsColor: line.isDraft ? Style.HUD.secondaryText : Style.HUD.text)
              )
              .lineLimit(2)
              .truncationMode(.head)
          }
        }
      }
      .font(.system(size: 15))
      .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .bottomLeading)
      .padding(.horizontal, 18)
      .padding(.vertical, 12)
      .animation(Style.reduceMotion ? nil : Style.Curve.captions, value: lines)
      if hovering {
        Button(action: close) {
          Image(systemName: "xmark").font(.system(size: 10, weight: .semibold))
            .frame(width: 22, height: 22)
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .foregroundStyle(Color(nsColor: Style.HUD.secondaryText))
        .padding(6)
        .help("关掉字幕（照录照转）")
        .accessibilityLabel("关掉字幕")
      }
    }
    .onHover { hovering = $0 }
  }
}
