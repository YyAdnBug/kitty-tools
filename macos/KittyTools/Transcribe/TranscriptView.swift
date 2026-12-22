// 文字稿窗口的界面（插件「转文字」第 2 批，拍板 T5 / T6 / E1 / T3 / R2）：系统皮肤的正经窗口（mac-whisker「系统」），
// 上面一条播放条，下面按识别器给的段落列文字稿、每段前一个时间（点它从那里放，播到哪段亮哪段，中性的选中灰底）。
// 工具栏：语言（换了就重转）、音轨（文件有两条以上时）、导出（拷贝全文 / TXT / Markdown / SRT / VTT）、重新转；⌘F 查找（搜索框）。
// 转的时候段落边转边出来，顶上一条进度、能停；模型没装时问一句再下载；没转成的说原因、能重转。
// 拖音频 / 视频文件进来：另开一扇窗口转它。
// 第 4 批（S1–S3）：工具栏中间「文字稿 | 总结」两页；「纠错」逐组改、改过的字标品牌色下划线（悬停看原来的），
// 改完一条横幅「撤回」；总结页流式出字、能拷贝、重新总结；启用了几个大模型时工具栏能临时换一个。
// 重新转、换语言、换音轨都走 confirmRetranscribe：会丢掉总结、译文、纠错时先问（第七轮体检 E3）。

import AppKit
import SwiftUI
import UniformTypeIdentifiers

struct TranscriptView: View {
  @Bindable var document: TranscriptDocument
  let center: TranscribeCenter
  @State private var languages: [Locale] = []
  @State private var copied = false
  @State private var copiedSummary = false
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
    .toolbar {
      if document.transcript != nil {
        ToolbarItem(placement: .principal) {
          Picker("显示", selection: $document.page) {
            Text("文字稿").tag(TranscriptDocument.Page.transcript)
            Text("总结").tag(TranscriptDocument.Page.summary)
          }
          .accentSegmented()
          .labelsHidden()
          .fixedSize()
        }
      }
    }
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
    // 选了具体强调色时进度条、主按钮、文字选中跟上（同全部便签、截图历史窗口）
    .appAccent()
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
      .font(.system(size: Style.FontSize.caption).monospacedDigit())
      .foregroundStyle(.secondary)
      Spacer(minLength: 0)
      if let locale = document.locale {
        Text(TranscribeCenter.languageName(locale))
          .font(.system(size: Style.FontSize.caption))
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
      Text("听起来是\(name)").font(.system(size: Style.FontSize.body))
      Spacer(minLength: 0)
      Button("用\(name)重新转") { center.confirmRetranscribe(document, locale: locale) }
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
            .font(.system(size: Style.FontSize.caption).monospacedDigit())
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
      switch document.page {
      case .transcript:
        VStack(spacing: 0) {
          aiBars(for: .correct)
          if document.aiWork == nil, document.aiFailure?.step == .translate {
            aiBars(for: .translate)
          }
          segmentList
        }
      case .summary:
        summaryPage
      }
    }
  }

  // MARK: - 纠错、总结的进度和横幅

  /// 顶上的条：正在做（进度 + 停止）、没成（原因 + 重试）、纠错改完（撤回 / 收下）
  @ViewBuilder private func aiBars(for step: TranscriptDocument.Step) -> some View {
    if let work = document.aiWork {
      HStack(spacing: 10) {
        switch work {
        case .correcting(let done, let total) where total > 0:
          ProgressView(value: Double(done), total: Double(total)).frame(maxWidth: 200)
          Text("正在纠错 \(done) / \(total)")
            .font(.system(size: Style.FontSize.caption).monospacedDigit())
            .foregroundStyle(.secondary)
        case .correcting:
          ProgressView().controlSize(.small)
          Text("正在纠错…").font(.system(size: Style.FontSize.caption)).foregroundStyle(.secondary)
        case .summarizing:
          ProgressView().controlSize(.small)
          Text("正在总结…").font(.system(size: Style.FontSize.caption)).foregroundStyle(.secondary)
        case .translating(let done, let total) where total > 0:
          ProgressView(value: Double(done), total: Double(total)).frame(maxWidth: 200)
          Text("正在翻译 \(done) / \(total)")
            .font(.system(size: Style.FontSize.caption).monospacedDigit())
            .foregroundStyle(.secondary)
        case .translating:
          ProgressView().controlSize(.small)
          Text("正在翻译…").font(.system(size: Style.FontSize.caption)).foregroundStyle(.secondary)
        case .saving:
          ProgressView().controlSize(.small)
          Text("正在存…").font(.system(size: Style.FontSize.caption)).foregroundStyle(.secondary)
        }
        Spacer(minLength: 0)
        if work != .saving {
          Button("停止") { center.stopAI(document) }.controlSize(.small)
        }
      }
      .padding(.horizontal, 14)
      .padding(.vertical, 8)
      Divider()
    } else if let failure = document.aiFailure, failure.step == step {
      HStack(spacing: 10) {
        Image(systemName: "exclamationmark.triangle.fill").foregroundStyle(
          Color(nsColor: .systemOrange))
        Text(failure.message)
          .font(.system(size: Style.FontSize.body))
          .lineLimit(2)
          .truncationMode(.tail)
        Spacer(minLength: 0)
        Button("重试") {
          switch step {
          case .correct: center.correct(document)
          case .summarize: center.summarize(document)
          case .translate: center.translate(document)
          }
        }
        .controlSize(.small)
        dismissButton { document.aiFailure = nil }
      }
      .padding(.horizontal, 14)
      .padding(.vertical, 7)
      .background(Style.controlFill)
    } else if step == .correct, !document.originals.isEmpty {
      HStack(spacing: 10) {
        Image(systemName: "text.badge.checkmark").foregroundStyle(Style.brandInk)
        Text("改了 \(document.originals.count) 段，改过的字画了线，指着能看原来的")
          .font(.system(size: Style.FontSize.body))
          .lineLimit(1)
          .truncationMode(.tail)
        Spacer(minLength: 0)
        Button("撤回") { center.undoCorrection(document) }.controlSize(.small)
        dismissButton { center.acceptCorrections(document) }
          .help("收下这些改动")
      }
      .padding(.horizontal, 14)
      .padding(.vertical, 7)
      .background(Style.controlFill)
    }
  }

  private func dismissButton(_ action: @escaping () -> Void) -> some View {
    Button(action: action) {
      Image(systemName: "xmark").font(.system(size: 10, weight: .semibold))
    }
    .buttonStyle(.plain)
    .foregroundStyle(.secondary)
    .accessibilityLabel("关闭")
  }

  // MARK: - 总结页

  @ViewBuilder private var summaryPage: some View {
    let text = document.summaryDraft ?? document.transcript?.summary ?? ""
    VStack(spacing: 0) {
      aiBars(for: .summarize)
      if text.isEmpty, document.aiWork == nil {
        VStack(spacing: 12) {
          Image(systemName: "list.bullet.rectangle")
            .font(.system(size: 28, weight: .light))
            .foregroundStyle(.secondary)
          Text("整理成一句话、要点和待办").font(.system(size: Style.FontSize.title, weight: .medium))
          Text("文字稿会发给「\(center.aiService(for: document).displayName)」，录音不上传")
            .font(.system(size: Style.FontSize.body))
            .foregroundStyle(.secondary)
            .multilineTextAlignment(.center)
          Button("总结") { center.summarize(document) }
            .buttonStyle(.borderedProminent)
            .tint(Style.brand)
            .disabled(!center.canRunAI(document))
        }
        .padding(24)
        .frame(maxWidth: .infinity, maxHeight: .infinity)
      } else {
        ScrollView {
          VStack(alignment: .leading, spacing: 12) {
            Text(ProviderCardView.markdown(text))
              .font(.system(size: Style.FontSize.title))
              .lineSpacing(4)
              .textSelection(.enabled)
              .frame(maxWidth: .infinity, alignment: .leading)
            if document.aiWork == nil, let until = document.summaryUntil {
              note("文字稿太长，只总结了前 \(Transcript.stamp(until))")
            }
            if document.aiWork == nil, document.summaryTruncated {
              note("只写了前一部分：超出这个服务单次输出上限")
            }
          }
          .padding(20)
        }
        Divider()
        HStack(spacing: 8) {
          Text("由「\(center.aiService(for: document).displayName)」生成，可能有错")
            .font(.system(size: Style.FontSize.caption))
            .foregroundStyle(.tertiary)
            .lineLimit(1)
            .truncationMode(.tail)
          Spacer(minLength: 0)
          Button(copiedSummary ? "已拷贝" : "拷贝") {
            Paster.write(string: text, record: true)
            copiedSummary = true
            Task {
              try? await Task.sleep(for: .seconds(1.5))
              copiedSummary = false
            }
          }
          .disabled(document.aiWork != nil)
          Button("重新总结") { center.summarize(document) }
            .disabled(!center.canRunAI(document))
        }
        .controlSize(.small)
        .padding(.horizontal, 14)
        .padding(.vertical, 8)
      }
    }
  }

  private func note(_ text: LocalizedStringResource) -> some View {
    Text(text).font(.system(size: Style.FontSize.caption)).foregroundStyle(.secondary)
  }

  private var segmentList: some View {
    let current = document.currentIndex
    let matches = document.matches.map(Set.init)
    return ScrollViewReader { proxy in
      ScrollView {
        LazyVStack(alignment: .leading, spacing: 2) {
          ForEach(Array(document.segments.enumerated()), id: \.offset) { index, segment in
            SegmentRow(
              segment: segment, original: document.originals[index]?.text, query: document.query,
              isCurrent: index == current, dimmed: matches.map { !$0.contains(index) } ?? false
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
        withAnimation(Style.Motion.settle.curve) { proxy.scrollTo(index, anchor: .center) }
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
      Text("要从 Apple 下载「\(name)」的语言模型").font(.system(size: Style.FontSize.title, weight: .medium))
      Text("模型由系统下载和更新，不占这个 App 的空间；识别在这台 Mac 上做，录音不上传。")
        .font(.system(size: Style.FontSize.body))
        .foregroundStyle(.secondary)
        .multilineTextAlignment(.center)
        .frame(maxWidth: 340)
      HStack(spacing: 8) {
        // 显式 key：「下载」这个 key 是下载文件夹（英文 Downloads）
        Button(LocalizedStringResource("transcribe.download", defaultValue: "下载")) {
          center.download(locale, for: document)
        }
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
        Button("重新转") { center.confirmRetranscribe(document) }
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
        .font(.system(size: Style.FontSize.caption))
        .foregroundStyle(.tertiary)
      Spacer(minLength: 0)
      if let saved = document.saved {
        Button {
          NSWorkspace.shared.activateFileViewerSelecting([saved])
        } label: {
          Label(saved.lastPathComponent, systemImage: "doc.text")
            .font(.system(size: Style.FontSize.caption))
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
      if TranscriptAI.services(center.translateServices()).count > 1 { serviceMenu }
      Button {
        center.correct(document)
      } label: {
        Label("纠错", systemImage: "text.badge.checkmark")
      }
      .help("让大模型改识别错的字，改过的字标出来，能撤回")
      .disabled(!center.canRunAI(document))
      translateMenu
      exportMenu
      Button {
        center.confirmRetranscribe(document)
      } label: {
        Label("重新转", systemImage: "arrow.clockwise")
      }
      .help("重新转")
      .disabled(isBusy)
    }
  }

  private var isBusy: Bool {
    if document.aiWork != nil { return true }
    switch document.state {
    case .running, .queued, .downloading, .loading: return true
    default: return false
    }
  }

  /// 翻译（第 6 批，X1）：译成第一语言（文字稿本来就是第一语言就译成第二语言），每段下面对照；翻译过的能删掉译文
  private var translateMenu: some View {
    let target: Lang? = document.transcript.map { transcript in
      let pair = Lang.preferredPair
      return TranscriptAI.translationTarget(
        locale: transcript.locale, first: pair.first, second: pair.second)
    }
    return Menu {
      Button(target.map { String(localized: "译成\($0.title)") } ?? String(localized: "翻译")) {
        center.translate(document)
      }
      if document.hasTranslations {
        Divider()
        Button("删掉译文") { center.removeTranslations(document) }
      }
    } label: {
      Label("翻译", systemImage: "translate")
    }
    .help("每段下面对照译文，能导出双语字幕")
    .disabled(!center.canRunAI(document))
  }

  /// 纠错、总结临时换一个大模型（只在启用了两个以上时出现）
  private var serviceMenu: some View {
    Menu {
      Picker(
        "大模型",
        selection: Binding(
          get: { center.aiService(for: document).id }, set: { document.serviceID = $0 })
      ) {
        ForEach(TranscriptAI.services(center.translateServices())) { service in
          Text(service.displayName).tag(service.id)
        }
      }
      .pickerStyle(.inline)
    } label: {
      Label("大模型", systemImage: "sparkles")
    }
    .help("纠错和总结用哪个大模型")
    .disabled(document.aiWork != nil)
  }

  private var languageMenu: some View {
    Menu {
      ForEach(languages, id: \.identifier) { locale in
        Button(TranscribeCenter.languageName(locale)) {
          center.confirmRetranscribe(document, locale: locale)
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
        Button("音轨 \(n + 1)") {
          center.confirmRetranscribe(document, track: n == 0 ? .first : .number(n))
        }
      }
      Divider()
      Button("全部混在一起") { center.confirmRetranscribe(document, track: .all) }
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
      ForEach(
        TranscriptDocument.Format.allCases.filter {
          !$0.needsTranslation || document.hasTranslations
        },
        id: \.self
      ) { format in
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
  /// 纠错前的字（这段改过时）：改过的字画线，悬停看原来的
  let original: String?
  let query: String
  let isCurrent: Bool
  let dimmed: Bool
  let play: () -> Void

  var body: some View {
    HStack(alignment: .firstTextBaseline, spacing: 10) {
      Button(action: play) {
        Text(Transcript.stamp(segment.start))
          .font(.system(size: Style.FontSize.code, design: .monospaced))
          .foregroundStyle(isCurrent ? AnyShapeStyle(Style.brandInk) : AnyShapeStyle(.secondary))
          .frame(width: 52, alignment: .leading)
      }
      .buttonStyle(.plain)
      .help("从这里播放")
      .accessibilityLabel("从 \(Transcript.stamp(segment.start)) 播放")
      if let speaker = segment.speaker {
        Text(verbatim: speaker)
          .font(.system(size: Style.FontSize.caption, weight: .medium))
          .foregroundStyle(.secondary)
          .lineLimit(1)
          .frame(minWidth: 28, alignment: .leading)
      }
      VStack(alignment: .leading, spacing: 4) {
        Text(highlighted)
          .font(.system(size: Style.FontSize.title))
          .lineSpacing(3)
          .textSelection(.enabled)
          .help(original.map { String(localized: "纠错前：\($0)") } ?? "")
        if let translation = segment.translation {
          Text(verbatim: translation)
            .font(.system(size: Style.FontSize.body))
            .lineSpacing(2)
            .foregroundStyle(.secondary)
            .textSelection(.enabled)
        }
      }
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

  /// 纠错改过的字画品牌色的线，查找的字在这段里标出来
  private var highlighted: AttributedString {
    var text = AttributedString(segment.text)
    if let original {
      let characters = text.characters
      for range in TranscriptAI.inserted(from: original, to: segment.text)
      where range.upperBound <= characters.count {
        let lower = characters.index(characters.startIndex, offsetBy: range.lowerBound)
        let upper = characters.index(characters.startIndex, offsetBy: range.upperBound)
        text[lower..<upper].underlineStyle = Text.LineStyle(pattern: .solid, color: Style.brand)
        text[lower..<upper].foregroundColor = Style.brandInk
      }
    }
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
