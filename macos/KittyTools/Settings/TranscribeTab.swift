// 设置 › 转文字（插件，2026-12-03 拍板页「全部按推荐」，PLAN §10「转文字」）。页头由 SettingsRoot 画（录制的家族色）。
// 「语言」——识别用哪种语言：默认跟翻译的第一语言（T3），能选别的；没装的语言第一次转时问一句再下载（R2）。选的语言没装时
//   下面多一行「下载」（第七轮体检 U8：边录边出字不会问，原来没地方下），进度在刘海岛上；它跟着「识别语言」那一行，不另登记。
// 「文字稿」——转一个文件（音频、视频都行），文字稿存在它旁边的同名 .md（T7）。
// 「大模型」——纠错、总结用哪个服务（翻译服务里第一个启用的大模型，S1；这里只显示）和词表（A3）。最后「关于这个插件」。
// 「边录边转」——录屏、录音时边录边出字（第 5 批，L1；和录制条上的开关是同一个偏好）。
// 演示（2026-12-18 改右侧窗格）：设置窗右边一栏画录音旁边的文字稿、边录边出的字幕（TranscribePane.swift，骨架
// SettingsDemoPane.swift），停在哪一行就指它管的那一块；窗口窄了窗格收起，页头退回一条矮的（SettingsPaneStrip）。
// 插件介绍页也由窗格画。

import AppKit
import SwiftUI
import UniformTypeIdentifiers

struct TranscribeTab: View {
  let center: TranscribeCenter
  @AppStorage(Prefs.transcribeLanguage) private var language = ""
  /// 识别语言选「跟翻译的第一语言」时跟它（翻译那边改了，「要下载」那一行跟着重新看）
  @AppStorage(Prefs.translateFirst) private var translateFirst = Lang.zhHans.rawValue
  @AppStorage(Prefs.transcribeGlossary) private var glossary = ""
  @AppStorage(Prefs.transcribeLive) private var live = false
  @AppStorage(Prefs.transcribeLiveCorrect) private var liveCorrect = false
  /// 打开「录着时让大模型跟着改」前的那一问（A1：说清楚文字会一段段发出去）
  @State private var confirmingCorrect = false
  @State private var languages: [Locale] = []
  @State private var installed: Set<String> = []
  /// 选的语言（解析成系统认的那种）没装模型时是它
  @State private var missing: Locale?

  var body: some View {
    // 演示在右边的窗格里；窗格收着时页头这一条（同一张卡横着摆）
    VStack(spacing: 0) {
      SettingsPaneStrip(page: .transcribe)
      form
    }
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
        .settingsAnchor(.transcribeOpen)
      } header: {
        Text("文字稿")
      }
      Section {
        Toggle(isOn: $live) {
          Text("录屏、录音时边录边出字")
          Text("屏幕底部出字，录完就是文字稿，存在录下的文件旁边。系统声音和麦克风都录时分开标「我」「对方」。录屏的录制条上也能开关")
        }
        .settingsAnchor(.transcribeLive)
        Toggle(
          isOn: Binding(
            get: { liveCorrect },
            set: { on in
              if on { confirmingCorrect = true } else { liveCorrect = false }
            })
        ) {
          Text("录着时让大模型跟着改")
          Text("每说完一句就交给大模型改错字，录完的文字稿就是改过的；改过的字照样标出来、能撤回")
        }
        .disabled(!live)
        .settingsAnchor(.transcribeLiveCorrect)
      } header: {
        Text("边录边转")
      }
      Section {
        LabeledContent {
          Text(TranscriptAI.services(center.translateServices())[0].displayName)
            .foregroundStyle(.secondary)
        } label: {
          Text("纠错和总结用")
          Text("翻译服务里第一个启用的大模型，文字稿窗口里能临时换。文字稿会发给它，录音不上传")
        }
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
        .settingsAnchor(.transcribeGlossary)
      } header: {
        Text("大模型")
      }
      PluginAboutSection(plugin: .transcribe)
    }
    .formStyle(.grouped)
    .alert("录着时把文字发给大模型？", isPresented: $confirmingCorrect) {
      Button("打开") { liveCorrect = true }
      Button("取消", role: .cancel) {}
    } message: {
      Text(
        "每说完一句，文字就发给「\(TranscriptAI.services(center.translateServices())[0].displayName)」，录到的是别人的话也一样。录音本身不上传。"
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
