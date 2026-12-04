// 文字稿窗口的界面（插件「转文字」第 2 批，拍板 T5 / T6 / E1 / T3 / R2）：系统皮肤的正经窗口（mac-whisker「系统」），
// 上面一条播放条，下面按识别器给的段落列文字稿、每段前一个时间（点它从那里放，播到哪段亮哪段，中性的选中灰底）。
// 工具栏：语言（换了就重转）、音轨（文件有两条以上时）、导出（拷贝全文 / TXT / Markdown / SRT / VTT）、重新转；⌘F 查找（搜索框）。
// 转的时候段落边转边出来，顶上一条进度、能停；模型没装时问一句再下载；没转成的说原因、能重转。
// 拖音频 / 视频文件进来：另开一扇窗口转它。

import AppKit
import SwiftUI
import UniformTypeIdentifiers

struct TranscriptView: View {
  @Bindable var document: TranscriptDocument
  let center: TranscribeCenter
  @State private var languages: [Locale] = []
  @State private var copied = false
  /// 光标在不在查找框里：在的话空格让给它（键快捷键比输入框先看到键）
  @FocusState private var searching: Bool

  var body: some View {
    VStack(spacing: 0) {
      player
        .background(shortcuts)
      Divider()
      if let suggestion = document.suggestion { suggestionBar(suggestion) }
      content
      Divider()
      footer
    }
    .frame(minWidth: 520, minHeight: 380)
    .toolbar { toolbar }
    .searchable(text: $document.query, placement: .toolbar, prompt: "在文字稿里查找")
    .searchFocused($searching)
    .dropDestination(for: URL.self) { urls, _ in
      let media = urls.filter { TranscribeCenter.canOpen($0) }
      guard !media.isEmpty else { return false }
      center.open(media)
      return true
    }
    .task {
      guard #available(macOS 26, *) else { return }
      languages = await Transcriber.languages()
    }
  }

  // MARK: - 快捷键

  /// 窗口里的键，挂在看不见的按钮上（同截图历史窗口）：空格播放 / 暂停（在查找框里打字时让开），⌘F 到查找框
  private var shortcuts: some View {
    Group {
      Button("播放 / 暂停") { document.playOrPause() }
        .keyboardShortcut(.space, modifiers: [])
        .disabled(searching)
      Button("查找") { searching = true }.keyboardShortcut("f")
    }
    .opacity(0)
    .frame(width: 0, height: 0)
    .accessibilityHidden(true)
  }

  // MARK: - 播放条

  private var player: some View {
    HStack(spacing: 10) {
      Button {
        document.playOrPause()
      } label: {
        Image(systemName: document.isPlaying ? "pause.fill" : "play.fill")
          .font(.system(size: 12, weight: .semibold))
          .foregroundStyle(Style.onBrand)
          .frame(width: 28, height: 28)
          .background(Circle().fill(Style.brand))
      }
      .buttonStyle(.plain)
      .accessibilityLabel(document.isPlaying ? "暂停" : "播放")
      Text(
        "\(Transcript.stamp(document.now)) / \(Transcript.stamp(max(document.duration, document.now)))"
      )
      .font(.system(size: 12).monospacedDigit())
      .foregroundStyle(.secondary)
      Spacer(minLength: 0)
      if let locale = document.locale {
        Text(TranscribeCenter.languageName(locale))
          .font(.system(size: 12))
          .foregroundStyle(.secondary)
          .lineLimit(1)
          .truncationMode(.tail)
      }
    }
    .padding(.horizontal, 14)
    .padding(.vertical, 8)
  }

  // MARK: - 「听起来是英文」

  private func suggestionBar(_ locale: Locale) -> some View {
    let name = TranscribeCenter.languageName(locale)
    return HStack(spacing: 10) {
      Image(systemName: "character.bubble").foregroundStyle(Style.brandInk)
      Text("听起来是\(name)").font(.system(size: 12.5))
      Spacer(minLength: 0)
      Button("用\(name)重新转") { center.retranscribe(document, locale: locale) }
        .buttonStyle(.borderedProminent)
        .tint(Style.brand)
        .controlSize(.small)
      Button {
        document.suggestion = nil
      } label: {
        Image(systemName: "xmark").font(.system(size: 10, weight: .semibold))
      }
      .buttonStyle(.plain)
      .foregroundStyle(.secondary)
      .accessibilityLabel("不用")
    }
    .padding(.horizontal, 14)
    .padding(.vertical, 7)
    .background(Style.controlFill)
  }

  // MARK: - 内容

  @ViewBuilder private var content: some View {
    switch document.state {
    case .loading:
      ProgressView().controlSize(.small).frame(maxWidth: .infinity, maxHeight: .infinity)
    case .queued(let n):
      message("排在第 \(n) 个，前面的转完就开始", symbol: "clock")
    case .downloading(let fraction):
      VStack(spacing: 10) {
        ProgressView(value: fraction).frame(width: 220)
        Text("正在下载语言模型 \(Int(fraction * 100))%").foregroundStyle(.secondary)
      }
      .frame(maxWidth: .infinity, maxHeight: .infinity)
    case .needsDownload(let locale):
      needsDownload(locale)
    case .failed(let failure):
      failed(failure)
    case .running(let fraction):
      VStack(spacing: 0) {
        HStack(spacing: 10) {
          ProgressView(value: fraction).frame(maxWidth: 240)
          Text("正在转文字 \(Int((fraction * 100).rounded()))%")
            .font(.system(size: 12).monospacedDigit())
            .foregroundStyle(.secondary)
          Spacer(minLength: 0)
          Button("停止") { center.cancelCurrent() }.controlSize(.small)
        }
        .padding(.horizontal, 14)
        .padding(.vertical, 8)
        Divider()
        segmentList
      }
    case .ready:
      segmentList
    }
  }

  private var segmentList: some View {
    let current = document.currentIndex
    let matches = document.matches.map(Set.init)
    return ScrollViewReader { proxy in
      ScrollView {
        LazyVStack(alignment: .leading, spacing: 2) {
          ForEach(Array(document.segments.enumerated()), id: \.offset) { index, segment in
            SegmentRow(
              segment: segment, query: document.query, isCurrent: index == current,
              dimmed: matches.map { !$0.contains(index) } ?? false
            ) {
              document.play(from: segment.start)
            }
            .id(index)
          }
        }
        .padding(.horizontal, 10)
        .padding(.vertical, 10)
      }
      .onChange(of: current) { _, index in
        guard let index, document.isPlaying else { return }
        withAnimation(.smooth(duration: 0.24)) { proxy.scrollTo(index, anchor: .center) }
      }
      .onChange(of: document.matches?.first) { _, first in
        guard let first else { return }
        proxy.scrollTo(first, anchor: .top)
      }
    }
  }

  private func message(_ text: LocalizedStringResource, symbol: String) -> some View {
    VStack(spacing: 10) {
      Image(systemName: symbol).font(.system(size: 28, weight: .light)).foregroundStyle(.secondary)
      Text(text).foregroundStyle(.secondary).multilineTextAlignment(.center)
    }
    .padding(24)
    .frame(maxWidth: .infinity, maxHeight: .infinity)
  }

  private func needsDownload(_ locale: Locale) -> some View {
    let name = TranscribeCenter.languageName(locale)
    return VStack(spacing: 12) {
      Image(systemName: "arrow.down.circle").font(.system(size: 28, weight: .light))
        .foregroundStyle(.secondary)
      Text("要从 Apple 下载「\(name)」的语言模型").font(.system(size: 14, weight: .medium))
      Text("模型由系统下载和更新，不占这个 App 的空间；识别在这台 Mac 上做，录音不上传。")
        .font(.system(size: 12))
        .foregroundStyle(.secondary)
        .multilineTextAlignment(.center)
        .frame(maxWidth: 340)
      HStack(spacing: 8) {
        Button("下载") { center.download(locale, for: document) }
          .buttonStyle(.borderedProminent)
          .tint(Style.brand)
        languageMenu
      }
    }
    .padding(24)
    .frame(maxWidth: .infinity, maxHeight: .infinity)
  }

  private func failed(_ failure: Transcriber.Failure) -> some View {
    VStack(spacing: 12) {
      Image(systemName: failure == .cancelled ? "stop.circle" : "exclamationmark.triangle")
        .font(.system(size: 28, weight: .light))
        .foregroundStyle(.secondary)
      Text(TranscribeCenter.reason(failure)).multilineTextAlignment(.center)
      if failure != .unavailable, failure != .noAudio, failure != .unreadable {
        Button("重新转") { center.retranscribe(document) }
          .buttonStyle(.borderedProminent)
          .tint(Style.brand)
      }
    }
    .padding(24)
    .frame(maxWidth: .infinity, maxHeight: .infinity)
  }

  // MARK: - 底栏

  private var footer: some View {
    HStack(spacing: 8) {
      Image(systemName: "lock").font(.system(size: 10)).foregroundStyle(.tertiary)
      Text("本机识别，录音不上传")
        .font(.system(size: 11))
        .foregroundStyle(.tertiary)
      Spacer(minLength: 0)
      if let saved = document.saved {
        Button {
          NSWorkspace.shared.activateFileViewerSelecting([saved])
        } label: {
          Label(saved.lastPathComponent, systemImage: "doc.text")
            .font(.system(size: 11))
            .lineLimit(1)
            .truncationMode(.middle)
        }
        .buttonStyle(.plain)
        .foregroundStyle(.secondary)
        .help("在访达中显示")
      }
    }
    .padding(.horizontal, 14)
    .padding(.vertical, 6)
  }

  // MARK: - 工具栏

  @ToolbarContentBuilder private var toolbar: some ToolbarContent {
    ToolbarItemGroup(placement: .primaryAction) {
      languageMenu
      if document.trackCount > 1 { trackMenu }
      exportMenu
      Button {
        center.retranscribe(document)
      } label: {
        Label("重新转", systemImage: "arrow.clockwise")
      }
      .help("重新转")
      .disabled(isBusy)
    }
  }

  private var isBusy: Bool {
    switch document.state {
    case .running, .queued, .downloading, .loading: true
    default: false
    }
  }

  private var languageMenu: some View {
    Menu {
      ForEach(languages, id: \.identifier) { locale in
        Button(TranscribeCenter.languageName(locale)) {
          center.retranscribe(document, locale: locale)
        }
      }
    } label: {
      Label("语言", systemImage: "globe")
    }
    .help("换一种语言重新转")
    .disabled(isBusy || languages.isEmpty)
  }

  private var trackMenu: some View {
    Menu {
      ForEach(0..<document.trackCount, id: \.self) { n in
        Button("音轨 \(n + 1)") { center.retranscribe(document, track: n == 0 ? .first : .number(n)) }
      }
      Divider()
      Button("全部混在一起") { center.retranscribe(document, track: .all) }
    } label: {
      Label("音轨", systemImage: "waveform")
    }
    .help("这个文件有几条音轨：换一条重新转")
    .disabled(isBusy)
  }

  private var exportMenu: some View {
    Menu {
      Button(copied ? "已拷贝" : "拷贝全文") { copyAll() }
      Divider()
      ForEach(TranscriptDocument.Format.allCases, id: \.self) { format in
        Button(String(localized: format.title)) { export(format) }
      }
    } label: {
      Label("导出", systemImage: "square.and.arrow.up")
    }
    .help("拷贝全文，或存成文字、字幕")
    .disabled(document.transcript == nil)
  }

  private func copyAll() {
    guard let text = document.transcript?.plainText else { return }
    Paster.write(string: text, record: true)
    copied = true
    Task {
      try? await Task.sleep(for: .seconds(1.5))
      copied = false
    }
  }

  private func export(_ format: TranscriptDocument.Format) {
    let language = document.locale.map(TranscribeCenter.languageName) ?? ""
    guard let text = document.exported(format, language: language) else { return }
    let panel = NSSavePanel()
    panel.canCreateDirectories = true
    panel.nameFieldStringValue = "\(document.title).\(format.fileExtension)"
    panel.directoryURL = document.media.deletingLastPathComponent()
    if let type = UTType(filenameExtension: format.fileExtension) {
      panel.allowedContentTypes = [type]
    }
    Task {
      guard await FilePanel.begin(panel) == .OK, let url = panel.url else { return }
      do {
        try await TranscriptFiles.export(text, to: url)
      } catch {
        center.island?.show("没能存上", detail: "\(error.localizedDescription)", tone: .error)
      }
    }
  }
}

/// 一段：前面的时间（点它从那里放），后面的字（能选中拷贝）；正在放的这段灰底，查找时没有的段变淡、找到的字标出来
private struct SegmentRow: View {
  let segment: Transcript.Segment
  let query: String
  let isCurrent: Bool
  let dimmed: Bool
  let play: () -> Void

  var body: some View {
    HStack(alignment: .firstTextBaseline, spacing: 10) {
      Button(action: play) {
        Text(Transcript.stamp(segment.start))
          .font(.system(size: 12, design: .monospaced))
          .foregroundStyle(isCurrent ? AnyShapeStyle(Style.brandInk) : AnyShapeStyle(.secondary))
          .frame(width: 52, alignment: .leading)
      }
      .buttonStyle(.plain)
      .help("从这里播放")
      .accessibilityLabel("从 \(Transcript.stamp(segment.start)) 播放")
      Text(highlighted)
        .font(.system(size: 14))
        .lineSpacing(3)
        .textSelection(.enabled)
        .frame(maxWidth: .infinity, alignment: .leading)
    }
    .padding(.horizontal, 8)
    .padding(.vertical, 6)
    .background(
      RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous)
        .fill(isCurrent ? Style.selectedFill : .clear)
    )
    .opacity(dimmed ? 0.35 : 1)
  }

  /// 查找的字在这段里标出来
  private var highlighted: AttributedString {
    var text = AttributedString(segment.text)
    let q = query.trimmingCharacters(in: .whitespaces)
    guard !q.isEmpty else { return text }
    var searchStart = text.startIndex
    while let range = text[searchStart...].range(of: q, options: .caseInsensitive) {
      text[range].backgroundColor = Style.brand.opacity(0.28)
      searchStart = range.upperBound
    }
    return text
  }
}

extension TranscribeCenter {
  /// 能不能转：音频、视频（按扩展名认的类型）
  static func canOpen(_ url: URL) -> Bool {
    guard url.isFileURL, let type = UTType(filenameExtension: url.pathExtension) else {
      return false
    }
    return type.conforms(to: .audiovisualContent)
  }
}
