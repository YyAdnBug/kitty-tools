// 设置 › 转文字（插件，2026-12-03 拍板页「全部按推荐」，PLAN §10「转文字」）。页头由 SettingsRoot 画（录制的家族色）。
// 「语言」——识别用哪种语言：默认跟翻译的第一语言（T3），能选别的；没装的语言第一次转时问一句再下载（R2）。
// 「文字稿」——转一个文件（音频、视频都行），文字稿存在它旁边的同名 .md（T7）。
// 「大模型」——纠错、总结用哪个服务（翻译服务里第一个启用的大模型，S1；这里只显示）和词表（A3）。最后「关于这个插件」。
// 边录边转的设置在后面几批加。

import AppKit
import SwiftUI
import UniformTypeIdentifiers

struct TranscribeTab: View {
  let center: TranscribeCenter
  @AppStorage(Prefs.transcribeLanguage) private var language = ""
  @AppStorage(Prefs.transcribeGlossary) private var glossary = ""
  @State private var languages: [Locale] = []
  @State private var installed: Set<String> = []

  var body: some View {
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
    .task {
      guard #available(macOS 26, *) else { return }
      languages = await Transcriber.languages()
      installed = Set(await Transcriber.installedLanguages().map(\.identifier))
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
