// 设置 › 通用 › 其他 App 发来的提示（issue #78，拍板第 11 项；放在「提示」那一组下面，因为岛上的提示不要刘海岛插件）：
// 总开关、提示音（网址里带 sound 的才响；选单同提醒详情页：系统的、个人「声音」文件夹的、自己选的文件，ReminderSound）、
// 来源名单（允许 / 不允许，右键移除 = 下次发来时再问）、网址怎么写和一条能拷贝的例子，下面默认收起的「更多例子」：终端、Claude Code、
// Codex、快捷指令和别的 App 各一段能拷贝的（2026-12-13 用户要的；网址方案跟着装的这一份走，拷过去就能用）。
// 开关和名单是这台 Mac 自己的（Prefs.externalNotices / externalSources，不注册默认值：不导出、不同步，也不归「恢复默认」管）。
// 以后 #59 的 run/<动作> 也进这一页。收到网址以后的事在 Shell/PublicLinks.swift。
// 页头下面钉着一块演示（2026-12-17「设置的演示」第 7 批，ExternalNoticesDemo）：总开关、提示音、来源名单里的每一个、怎么发，
// 停在哪一行演哪一段；提示音那一行另有试听（真的放选的那一声）。

import SwiftUI

struct ExternalNoticesPage: View {
  @AppStorage(Prefs.externalNotices) private var isOn = false
  @AppStorage(Prefs.externalSources) private var sourcesData: Data?
  /// 响哪一声：nil = 玻璃（同提醒的默认），空串 = 不响
  @AppStorage(Prefs.externalSound) private var sound: String?
  /// 个人「声音」文件夹里的、自己选过的文件（页面出现时读一次）
  @State private var sounds: (library: [ReminderSound.Choice], files: [ReminderSound.Choice])?
  @State private var soundProblem: String?
  /// 选了「选择文件…」又取消：选单要回到原来那一项
  @State private var pickerReset = 0
  private static let chooseFile = "\u{0}choose"
  /// 「更多例子」开没开（默认收起；截图自检摆成开着的）
  @State private var showsExamples: Bool
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  /// 页头下面那块演示（「设置的演示」第 7 批）
  @State private var demo = ExternalNoticesDemoFocus()

  init(showsExamples: Bool = false) {
    _showsExamples = State(initialValue: showsExamples)
  }

  /// 推进行行尾、页头那一句：关 / 开 / 允许了几个
  static func value(isOn: Bool, sourcesData: Data?) -> LocalizedStringResource {
    guard isOn else { return "关" }
    let allowed = PublicLinks.decode(sourcesData).filter(\.allowed).count
    if allowed == 0 { return "开" }
    return "允许了 \(allowed) 个"
  }

  /// 页上那条能拷贝的例子（网址方案跟着 Debug / Release 走）
  static var example: String {
    "open -g \"\(PublicLinks.scheme)://notify?title=Build%20done&level=success&sound=1\""
  }

  /// 「更多例子」里的一条：标题、一句说明、能拷贝的那段（单测查里面的网址拆得开、Claude Code 那段是合法的 JSON）
  struct Example: Identifiable {
    let id: String
    let title: LocalizedStringResource
    let note: LocalizedStringResource
    let code: String
  }

  /// 四条例子：终端和脚本、Claude Code 的 hooks（等你确认时带上它说的话：jq 把 message 编成网址，macOS 15 起系统自带 jq）、
  /// Codex 的 notify（JSON 会接在最后一个参数上，sh -c 包一层让 open 不把它当文件）、快捷指令和别的 App 的「打开 URL」
  static func examples(scheme: String) -> [Example] {
    let notify = "\(scheme)://notify"
    return [
      Example(
        id: "shell", title: "终端和脚本", note: "在命令行、Shell 脚本里跑这一行；-g 让终端留在前台",
        code: "open -g \"\(notify)?title=Build%20done&body=12%20s&level=success&sound=1\""),
      Example(
        id: "claude", title: "Claude Code",
        note: "并进 ~/.claude/settings.json：等你确认时带上它说的话，每一轮跑完再发一条",
        code: """
          {
            "hooks": {
              "Notification": [{ "hooks": [{ "type": "command",
                "command": "m=$(jq -r '.message // \\"Claude Code\\" | @uri'); open -g \\"\(notify)?title=Claude%20Code&body=$m&level=warning&sound=1\\"" }] }],
              "Stop": [{ "hooks": [{ "type": "command",
                "command": "open -g '\(notify)?title=Claude%20Code&body=Done&level=success'" }] }]
            }
          }
          """),
      Example(
        id: "codex", title: "Codex", note: "加进 ~/.codex/config.toml：每一轮跑完发一条",
        code:
          "notify = [\"sh\", \"-c\", \"open -g '\(notify)?title=Codex&body=Turn%20done&level=success'\", \"notify\"]"
      ),
      Example(
        id: "url", title: "快捷指令和别的 App", note: "在「打开 URL」这类动作里填这个网址；第一次发来时会问一次",
        code: "\(notify)?title=Hello&body=From%20Shortcuts"),
    ]
  }

  var body: some View {
    let sources = PublicLinks.decode(sourcesData)
    SubpageForm(
      subpage: .generalExternal, status: Self.value(isOn: isOn, sourcesData: sourcesData),
      stage: AnyView(ExternalNoticesDemo())
    ) {
      Section {
        SettingRow(
          title: "接收其他 App 发来的提示",
          subtitle: "脚本、AI 工具跑完、出错、等你确认时，能把提示推到屏幕顶上",
          info: "每个 App 第一次发来时先问你；浏览器打开的不接收；专注模式开着时只记下、不弹出。"
        ) {
          Toggle("接收其他 App 发来的提示", isOn: $isOn)
            .toggleStyle(.accentSwitch)
        }
        .demoHover(ExternalNoticesDemoScene.receive)
        .settingsAnchor(.generalExternalNotices)
        soundPicker
          .demoHover(ExternalNoticesDemoScene.sound)
      }
      Section {
        if sources.isEmpty {
          Text("还没有程序发来过提示")
            .foregroundStyle(.secondary)
        } else {
          ForEach(sources) { row($0).demoHover(ExternalNoticesDemoScene.source($0.key)) }
        }
      } header: {
        Text(
          LocalizedStringResource("external.sources", defaultValue: "来源", comment: "发提示的那些 App 的列表")
        )
      } footer: {
        if !sources.isEmpty { SectionFootnote("关掉的不再显示；右键移除，下次发来时再问。") }
      }
      Section {
        LabeledContent {
          Button("拷贝") { Paster.write(string: Self.example, record: true) }
        } label: {
          Text(verbatim: Self.example)
            .font(.system(.callout, design: .monospaced))
            .textSelection(.enabled)
          Text(
            "title 必填；可选 body、level（info / success / warning / error）、duration（2–30 秒）、sound（1 响上面选的声音，也可以写一个声音的名字）、openUrl（点一下打开的网页）、bundleId（点一下切到的 App）"
          )
        }
        .demoHover(ExternalNoticesDemoScene.format)
        Button {
          withAnimation(Style.Motion.settle.animation(reduced: reduceMotion)) {
            showsExamples.toggle()
          }
        } label: {
          HStack {
            Text("更多例子")
            Spacer()
            Image(systemName: "chevron.right")
              .foregroundStyle(.secondary)
              .rotationEffect(.degrees(showsExamples ? 90 : 0))
          }
          .contentShape(.rect)
        }
        .buttonStyle(.plain)
        if showsExamples {
          ForEach(Self.examples(scheme: PublicLinks.scheme)) { example in
            VStack(alignment: .leading, spacing: 6) {
              HStack(alignment: .firstTextBaseline) {
                VStack(alignment: .leading, spacing: 2) {
                  Text(example.title)
                  Text(example.note)
                    .font(.callout)
                    .foregroundStyle(.secondary)
                    .fixedSize(horizontal: false, vertical: true)
                }
                Spacer()
                Button("拷贝") { Paster.write(string: example.code, record: true) }
              }
              Text(verbatim: example.code)
                .font(.system(size: 11, design: .monospaced))
                .textSelection(.enabled)
                .frame(maxWidth: .infinity, alignment: .leading)
                .padding(8)
                .background(
                  Style.hoverFill, in: .rect(cornerRadius: Style.Radius.card, style: .continuous))
            }
            .padding(.vertical, 4)
          }
        }
      } header: {
        Text("怎么发")
          .settingsAnchor(.generalExternalFormat)
      }
    }
    .environment(demo)
    .onAppear { demo.play([.receive]) }
    // 改了一行：不停在那一行上时也演一遍
    .onChange(of: isOn) { demo.changed(.receive) }
    .onChange(of: sound) { demo.changed(.sound) }
  }

  /// 提示音：不响 ｜ 系统的 ｜ 个人「声音」文件夹里的、自己选过的 ｜（这台 Mac 上没有的那个）｜ 选择文件…（同提醒详情页的选单）
  private var soundPicker: some View {
    let current = sound ?? Reminder.defaultChime
    let mine = (sounds?.library ?? []) + (sounds?.files ?? [])
    let known = Set(Reminder.chimes.map(\.name) + mine.map(\.id) + [""])
    let missing = sounds != nil && !known.contains(current)
    let picker = Picker(
      selection: Binding {
        current
      } set: { id in
        if id == Self.chooseFile {
          pickerReset += 1
          chooseSound()
        } else {
          sound = id
          soundProblem = nil
          if !id.isEmpty { ReminderSound.play(id, preview: true) }  // 选了就试听一声
        }
      }
    ) {
      Text("不响").tag("")
      Divider()
      ForEach(Reminder.chimes, id: \.name) { Text($0.title).tag($0.name) }
      if !mine.isEmpty || missing { Divider() }
      ForEach(mine, id: \.id) { Text($0.title).tag($0.id) }
      if missing {
        Text("\(ReminderSound.title(of: current))（这台 Mac 上没有）").tag(current)
      }
      Divider()
      Text("选择文件…").tag(Self.chooseFile)
      if sounds == nil, !current.isEmpty, !Reminder.chimes.contains(where: { $0.name == current }) {
        Text(ReminderSound.title(of: current)).tag(current)  // 还没读文件夹的这一帧
      }
    } label: {
      Text("提示音")
    }
    .labelsHidden()
    .fixedSize()
    .id(pickerReset)
    // 喇叭 + 试听（「设置的演示」声音一类）：真的放选的那一声；「不响」时停用
    return LabeledContent {
      HStack(spacing: 8) {
        DemoAuditionButton(enabled: !current.isEmpty) { ReminderSound.play(current, preview: true) }
        picker
      }
    } label: {
      Text("提示音")
      if let soundProblem {
        Text(soundProblem).foregroundStyle(Color(nsColor: .systemOrange))
      } else {
        Text("网址里带 sound=1 的提示才响")
      }
    }
    .task { sounds = ReminderSound.choices() }
    .onDisappear { ReminderSound.stopPreview() }
    .settingsAnchor(.generalExternalSound)
  }

  /// 「选择文件…」：拷一份进数据目录（同提醒的，ReminderSound.importFile），选上、试听
  private func chooseSound() {
    let panel = NSOpenPanel()
    panel.canChooseFiles = true
    panel.canChooseDirectories = false
    panel.allowsMultipleSelection = false
    panel.allowedContentTypes = ReminderSound.contentTypes
    panel.prompt = String(localized: "选择")
    panel.message = String(
      localized: "选一个短音频（20 MB 以内），提示出来时最多放 \(Int(PublicLinks.soundLimit)) 秒")
    let chosen: (NSApplication.ModalResponse) -> Void = { response in
      guard response == .OK, let url = panel.url else { return }
      do throws(ReminderSound.ImportError) {
        let id = try ReminderSound.importFile(url)
        sound = id
        soundProblem = nil
        sounds = ReminderSound.choices()
        ReminderSound.play(id, preview: true)
      } catch {
        soundProblem = error.message
      }
    }
    if let window = NSApp.keyWindow {
      panel.beginSheetModal(for: window, completionHandler: chosen)
    } else {
      panel.begin(completionHandler: chosen)
    }
  }

  private func row(_ source: PublicLinks.Source) -> some View {
    Toggle(
      isOn: Binding(
        get: { source.allowed },
        set: { allowed in
          var sources = PublicLinks.decode(sourcesData)
          guard let index = sources.firstIndex(where: { $0.key == source.key }) else { return }
          sources[index].allowed = allowed
          sourcesData = PublicLinks.encode(sources)
        })
    ) {
      HStack(spacing: 8) {
        Group {
          if let path = source.path {
            Image(nsImage: NSWorkspace.shared.icon(forFile: path))
              .resizable()
          } else {
            Image(systemName: "apple.terminal.fill")
              .foregroundStyle(.secondary)
          }
        }
        .frame(width: 20, height: 20)
        .accessibilityHidden(true)
        VStack(alignment: .leading, spacing: 1) {
          if let name = source.name { Text(verbatim: name) } else { Text("命令行") }
          Text("上次：\(source.lastSeen, format: .relative(presentation: .named))")
            .font(.subheadline)
            .foregroundStyle(.secondary)
          // 没有认得出的团队签名的（名字、图标谁都能起）：把它在哪也写出来
          if source.isUnsigned, let path = source.path {
            Text(verbatim: (path as NSString).abbreviatingWithTildeInPath)
              .font(.caption)
              .foregroundStyle(.tertiary)
              .lineLimit(1)
              .truncationMode(.middle)
          }
        }
      }
    }
    .toggleStyle(.accentSwitch)
    .contextMenu {
      Button("移除") {
        sourcesData = PublicLinks.encode(
          PublicLinks.decode(sourcesData).filter { $0.key != source.key })
      }
    }
  }
}
