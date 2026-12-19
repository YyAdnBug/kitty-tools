// 设置 › 转文字（插件，2026-12-03 拍板页「全部按推荐」，PLAN §10「转文字」）。页头由 SettingsRoot 画（录制的家族色）。
// 「语言」——识别用哪种语言：默认跟翻译的第一语言（T3），能选别的；没装的语言第一次转时问一句再下载（R2）。选的语言没装时
//   下面多一行「下载」（第七轮体检 U8：边录边出字不会问，原来没地方下），进度在刘海岛上；它跟着「识别语言」那一行，不另登记。
// 「文字稿」——转一个文件（音频、视频都行），文字稿存在它旁边的同名 .md（T7）。
// 「边录边转」——录屏、录音时边录边出字（第 5 批，L1；和录制条上的开关是同一个偏好）。
// 「按住说话」（2026-12-19 拍板 V1–V4，Transcribe/HoldToTalk.swift）——开关（默认关；打开时要麦克风授权：没问过当场问、拒绝过
//   弹回去并打开系统设置那一页，同录制条的麦克风开关；麦克风给了、没有辅助功能再要它）、按哪个键（右边的 ⌘ ⌥ ⌃ ⇧，或者录一个组合按住），
//   打开着缺授权时那两行授权挂在下面（同刘海岛「打开开关才要」的那几项）。
// 「大模型」——纠错、总结用哪个服务（翻译服务里第一个启用的大模型，S1；这里只显示）、让大模型改错字（边录边出字、按住说话共用，
//   A1；2026-12-19 从「边录边转」挪过来：两样任一开着才能开）和词表（A3）。最后「关于这个插件」。
// 页头下面钉着一块演示（2026-12-17「设置的演示」第 9 批，TranscribeDemo）：打开先演一遍「转一个文件」，停在哪一行演哪一段，
// 改了演一遍。

import AVFoundation
import AppKit
import SwiftUI
import UniformTypeIdentifiers

struct TranscribeTab: View {
  let center: TranscribeCenter
  /// 按住说话录组合用（录制框、注册没成的原因）
  let hotKeys: HotKeyCenter
  /// 截图自检给定的：麦克风、辅助功能给没给（nil = 现查）
  var granted: ((Permissions.Kind) -> Bool)?
  @AppStorage(Prefs.transcribeLanguage) private var language = ""
  /// 识别语言选「跟翻译的第一语言」时跟它（翻译那边改了，「要下载」那一行跟着重新看）
  @AppStorage(Prefs.translateFirst) private var translateFirst = Lang.zhHans.rawValue
  @AppStorage(Prefs.transcribeGlossary) private var glossary = ""
  @AppStorage(Prefs.transcribeLive) private var live = false
  @AppStorage(Prefs.transcribeLiveCorrect) private var liveCorrect = false
  @AppStorage(Prefs.holdToTalk) private var holdToTalk = false
  @AppStorage(Prefs.holdToTalkKey) private var holdKey = HoldToTalkKey.rightCommand.rawValue
  @AppStorage(Prefs.holdToTalkShortcut) private var holdShortcut = ""
  /// 录组合时的提示（缺修饰键、重复）
  @State private var holdMessage: String?
  /// 设置窗重新当 key 时 +1：授权那两行重查（从系统设置授权回来）
  @State private var accessChecks = 0
  /// 打开「让大模型改错字」前的那一问（A1：说清楚文字会发出去）
  @State private var confirmingCorrect = false
  @State private var languages: [Locale] = []
  @State private var installed: Set<String> = []
  /// 选的语言（解析成系统认的那种）没装模型时是它
  @State private var missing: Locale?
  /// 页头下面那块演示
  @State private var demo = TranscribeDemoFocus()

  var body: some View {
    VStack(spacing: 0) {
      TranscribeDemo()
        .padding(.horizontal, 20)
        .padding(.top, 10)
        .gatedPreview(by: .transcribe)
      form
    }
    .environment(demo)
    .onAppear { demo.play([.open]) }
    // 改了一行：不停在那一行上时也演一遍
    .onChange(of: language) { demo.changed(.language) }
    .onChange(of: glossary) { demo.changed(.glossary) }
    .onChange(of: live) { demo.changed(.live) }
    .onChange(of: liveCorrect) { demo.changed(.liveCorrect) }
    .onChange(of: holdToTalk) { demo.changed(.holdToTalk) }
    .onChange(of: holdKey) { demo.changed(.holdToTalk) }
    .onSettingsBecameKey { accessChecks += 1 }
  }

  private var form: some View {
    Form {
      Section {
        Picker(selection: $language) {
          Text("跟翻译的第一语言").tag("")
          Divider()
          ForEach(languages, id: \.identifier) { locale in
            Text(name(locale)).tag(locale.identifier)
          }
        } label: {
          Text("识别语言")
          Text("一次只认一种语言，中文里夹几个英文词用中文就行。没装的语言第一次转时会问你要不要下载")
        }
        .demoHover(TranscribeDemoScene.language)
        .settingsAnchor(.transcribeLanguage)
        if let missing {
          LabeledContent {
            Button(LocalizedStringResource("transcribe.download", defaultValue: "下载")) {
              center.installLanguage(missing)
            }
            // 同一时间只下一个；这种语言在文字稿窗口里正在下也不再开
            .disabled(center.installing != nil || center.isDownloading(missing))
          } label: {
            Text("这种语言的模型还没下载")
            Text("边录边出字前先下载好（转文件时会另外问）。由系统从 Apple 下载，进度在刘海岛上")
          }
        }
      } header: {
        Text("语言")
      }
      Section {
        LabeledContent {
          Button("选择文件…") { center.chooseFiles() }
        } label: {
          Text("转一个文件")
          Text("音频、视频都行，能一次选好几个。文字稿存在它旁边，同名的 .md")
        }
        .demoHover(TranscribeDemoScene.open)
        .settingsAnchor(.transcribeOpen)
      } header: {
        Text("文字稿")
      }
      Section {
        Toggle(isOn: $live) {
          Text("录屏、录音时边录边出字")
          Text("屏幕底部出字，录完就是文字稿，存在录下的文件旁边。系统声音和麦克风都录时分开标「我」「对方」。录屏的录制条上也能开关")
        }
        .demoHover(TranscribeDemoScene.live)
        .settingsAnchor(.transcribeLive)
      } header: {
        Text("边录边转")
      }
      if #available(macOS 26, *), Transcriber.isAvailable {
        holdSection
      }
      Section {
        LabeledContent {
          Text(TranscriptAI.services(center.translateServices())[0].displayName)
            .foregroundStyle(.secondary)
        } label: {
          Text("纠错和总结用")
          Text("翻译服务里第一个启用的大模型，文字稿窗口里能临时换。文字稿会发给它，录音不上传")
        }
        Toggle(
          isOn: Binding(
            get: { liveCorrect },
            set: { on in
              if on { confirmingCorrect = true } else { liveCorrect = false }
            })
        ) {
          Text("说完让大模型改错字")
          Text("边录边出字时每说完一句就改，改过的字在文字稿里标出来、能撤回；按住说话松开后先改再粘")
        }
        .disabled(!live && !holdToTalk)
        .demoHover(TranscribeDemoScene.liveCorrect)
        .settingsAnchor(.transcribeLiveCorrect)
        VStack(alignment: .leading, spacing: 6) {
          Text("词表")
          Text("常用的人名、产品名、术语，一行一个。纠错和总结时交给大模型，照这个写法改")
            .font(.callout)
            .foregroundStyle(.secondary)
          TextField("词表", text: $glossary, prompt: Text("SwiftUI\n张伟"), axis: .vertical)
            .labelsHidden()
            .lineLimit(3...8)
            .textFieldStyle(.roundedBorder)
        }
        .demoHover(TranscribeDemoScene.glossary)
        .settingsAnchor(.transcribeGlossary)
      } header: {
        Text("大模型")
      }
      PluginAboutSection(plugin: .transcribe)
    }
    .formStyle(.grouped)
    .alert("把说的话发给大模型？", isPresented: $confirmingCorrect) {
      Button("打开") { liveCorrect = true }
      Button("取消", role: .cancel) {}
    } message: {
      Text(
        "说完的文字会发给「\(TranscriptAI.services(center.translateServices())[0].displayName)」，录到的是别人的话也一样。录音本身不上传。"
      )
    }
    .task {
      guard #available(macOS 26, *) else { return }
      languages = await Transcriber.languages()
    }
    // 换了语言、翻译的第一语言变了、下好了一种（窗口里、这里下的都算）时重新看装没装；换得快时旧的那次回来别写状态
    .task(id: [language, translateFirst, String(center.installedGeneration)]) {
      guard #available(macOS 26, *) else { return }
      let installedNow = Set(await Transcriber.installedLanguages().map(\.identifier))
      guard !Task.isCancelled else { return }
      installed = installedNow
      let resolved = await Transcriber.locale(
        for: Locale(identifier: language.isEmpty ? translateFirst : language))
      guard !Task.isCancelled else { return }
      guard let resolved else {
        missing = nil
        return
      }
      let ready = await Transcriber.isReady(resolved)
      guard !Task.isCancelled else { return }
      missing = ready ? nil : resolved
    }
  }

  // MARK: 按住说话

  /// 按哪个键（存的认不出时按右 ⌘，同读的地方）
  private var chosenKey: HoldToTalkKey { HoldToTalkKey.stored(holdKey) }

  private var holdSection: some View {
    Section {
      Toggle(isOn: Binding(get: { holdToTalk }, set: { setHoldToTalk($0) })) {
        Text("按住一个键说话，松开就打出字")
        Text(
          "在哪个输入框里都行：按着时才开麦克风，刘海岛上跟着出字，松开粘进去、也记进剪贴板历史。按得太短、按成组合键的不算；用这个键打快捷键时，先按住它停一下再按别的键，麦克风也会开一下马上关"
        )
        // 改错字是先开的、当时只说了边录边出字：打开按住说话等于多一样东西发给大模型，写在这里（审查 12）
        if liveCorrect {
          Text("「说完让大模型改错字」开着：说完的字先发给大模型改，再粘进去")
            .foregroundStyle(Color(nsColor: .systemOrange))
        }
      }
      .demoHover(TranscribeDemoScene.holdToTalk)
      .settingsAnchor(.transcribeHoldToTalk)
      Picker(selection: Binding(get: { chosenKey }, set: { holdKey = $0.rawValue })) {
        ForEach(HoldToTalkKey.allCases.filter { $0 != .shortcut }, id: \.self) { key in
          Text(verbatim: key.title).tag(key)
        }
        Divider()
        Text(verbatim: HoldToTalkKey.shortcut.title).tag(HoldToTalkKey.shortcut)
      } label: {
        Text("按住哪个键")
        if chosenKey == .rightShift {
          Text("中文输入法里单按 ⇧ 会切中英文，按住松开时可能也切")
        }
      }
      .disabled(!holdToTalk)
      .demoHover(TranscribeDemoScene.holdToTalk)
      .settingsAnchor(.transcribeHoldKey)
      if chosenKey == .shortcut {
        LabeledContent {
          HotKeyRecorder(
            target: .holdToTalk(HoldToTalk.shortcut(from: holdShortcut)), center: hotKeys,
            message: $holdMessage)
        } label: {
          Text("快捷键")
          if let note = holdMessage ?? hotKeys.holdFailureMessage {
            Text(note).foregroundStyle(Color(nsColor: .systemOrange))
          } else {
            Text("按住这个组合说话，松开出字")
          }
        }
        .disabled(!holdToTalk)
      }
      if holdToTalk {
        let _ = accessChecks
        ForEach(missingHoldPermissions, id: \.kind) { permission in
          PluginPermissionRow(permission: permission, granted: false) {
            Permissions.grant(permission.kind)
          }
        }
      }
    } header: {
      Text("按住说话")
    }
  }

  /// 按住说话要的、这台此刻没给的授权（麦克风、辅助功能）
  private var missingHoldPermissions: [PluginPermission] {
    Feature.transcribe.pluginPermissions.filter {
      $0.option == Prefs.holdToTalk && !(granted?($0.kind) ?? ($0.kind.isGranted ?? true))
    }
  }

  /// 打开时要授权（照录制条的麦克风开关）：麦克风没问过当场问、不给就弹回去；拒绝过的弹回去并打开系统设置那一页。
  /// 麦克风给了才开，再看辅助功能（没有它听不到按键、粘不进去）：没有就当场要一次——两个系统框不叠着出
  private func setHoldToTalk(_ on: Bool) {
    guard on else {
      holdToTalk = false
      return
    }
    switch Permissions.microphoneStatus {
    case .authorized:
      enableHoldToTalk()
    case .notDetermined:
      Task { if await Permissions.requestMicrophone() { enableHoldToTalk() } }
    default:
      Permissions.Kind.microphone.openSettings()
    }
  }

  private func enableHoldToTalk() {
    holdToTalk = true
    if !Permissions.isAccessibilityTrusted { Permissions.grant(.accessibility) }
  }

  private func name(_ locale: Locale) -> String {
    let name = TranscribeCenter.languageName(locale)
    return installed.contains(locale.identifier) ? name : String(localized: "\(name)（要下载）")
  }
}

extension TranscribeCenter {
  /// 「选择文件…」：选音频、视频（能多选），一个开窗口、几个排队转
  func chooseFiles() {
    let panel = NSOpenPanel()
    panel.allowedContentTypes = [.audiovisualContent]
    panel.allowsMultipleSelection = true
    panel.canChooseDirectories = false
    panel.message = String(localized: "选要转成文字的音频或视频")
    panel.prompt = String(localized: "转文字")
    Task {
      guard await FilePanel.begin(panel) == .OK else { return }
      open(panel.urls)
    }
  }
}
