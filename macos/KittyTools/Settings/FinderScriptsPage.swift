// 设置 › 访达右键 › 自己的脚本（issue #126，2026-12-31）：从「右键菜单」里那一行推进来。写了 @kitty.finder 的脚本一行一个（图标、名字、
// 什么时候出、开关、编辑），「新建右键脚本」打开新建脚本的小表单（选好了用在访达右键）。开关和启动器「命令和别名」存在一起
// （Prefs.launcherCommandsOff），脚本文件夹、写法说明也是启动器那一份——这里只列右键用的。脚本命令、启动器关着时橙字说明。

import SwiftUI

struct FinderScriptsPage: View {
  static let route = "page:finder-scripts"
  let library: ScriptLibrary?
  @AppStorage(Prefs.launcherCommandsOff) private var offText = ""
  @AppStorage(Prefs.launcherScripts) private var scriptsOn = true
  @Environment(\.dismiss) private var dismiss
  @Environment(SettingsNavigation.self) private var navigation: SettingsNavigation?
  @Environment(Island.self) private var island: Island?

  var body: some View {
    let scripts = library?.finderScripts ?? []
    VStack(spacing: 0) {
      DetailHeader(title: "自己的脚本", status: "在访达里右键就能对选中的东西跑") {
        KindTile(symbol: "terminal.fill", color: Style.Family.finderMenu, size: 40)
      }
      Form {
        if !scriptsOn {
          Section {
            LabeledContent {
              Button("去打开") {
                navigation?.page = .launcher
                navigation?.path = [SettingsSubpage.launcherScripts.route]
              }
            } label: {
              Text("「脚本命令」关着，右键里不出这些脚本")
                .foregroundStyle(.orange)
            }
          }
        }
        Section {
          if scripts.isEmpty {
            Text("还没有右键用的脚本").foregroundStyle(.secondary)
          }
          ForEach(scripts, id: \.path) { script in
            ScriptRow(script: script, isOn: isOn(script))
          }
          HStack {
            Button("新建右键脚本") {
              navigation?.newScriptForFinder = true
              navigation?.showsNewScript = true
            }
            Button("打开脚本文件夹") {
              NSWorkspace.shared.open(ScriptLibrary.ensureDefaultFolder())
            }
            Spacer()
            Button("复制写法说明") {
              Paster.write(string: ScriptAIGuide.text, record: true)
              island?.show("已复制脚本写法说明", detail: "贴给你常用的 AI，在最后一段写上想做什么")
            }
          }
          .disabled(!scriptsOn)
        } header: {
          InfoHeader(
            "右键里的脚本",
            info:
              "脚本开头加一行「# @kitty.finder」就列在访达右键里、不再进启动器。后面能写什么时候出：files 选中文件时，folders 选中文件夹时，blank 在空白处，或者几个扩展名（png jpg）；不写就都出。"
          )
        } footer: {
          SectionFootnote("选中的东西按顺序交给脚本（$1、$2…），在它们所在的文件夹里跑；选中一个文件夹时就在它里面跑。脚本以你的身份运行，只放信得过的。")
        }
      }
      .formStyle(.grouped)
      .gated(by: .finderMenu)
    }
    .navigationTitle("自己的脚本")
    .toolbar { SettingsBackButton { dismiss() } }
    .onAppear { library?.refresh() }
  }

  private func isOn(_ script: ScriptCommand) -> Binding<Bool> {
    let id = LauncherCommands.scriptID(script)
    return Binding {
      LauncherCommands.Settings(aliasesText: "", offText: offText).isOn(id)
    } set: { on in
      var settings = LauncherCommands.Settings(aliasesText: "", offText: offText)
      settings.set(on, for: id)
      offText = settings.offText
    }
  }

  /// 「右键菜单」里那一行的小字
  static func summary(_ scripts: [ScriptCommand], offText: String) -> String {
    let settings = LauncherCommands.Settings(aliasesText: "", offText: offText)
    let on = scripts.filter { settings.isOn(LauncherCommands.scriptID($0)) }
    guard !scripts.isEmpty else { return String(localized: "还没有：自己写一个，或者让 AI 写") }
    return on.isEmpty
      ? String(localized: "都关着") : on.prefix(4).map(\.title).joinedAsList()
  }

  /// 什么时候出：一句话
  static func when(_ words: [String]) -> String {
    if words.isEmpty { return String(localized: "右键哪里都出") }
    let extensions = words.filter { !["files", "folders", "blank"].contains($0) }
    var parts: [String] = []
    if words.contains("files") {
      parts.append(String(localized: "选中文件时"))
    } else if !extensions.isEmpty {
      parts.append(String(localized: "选中 \(extensions.joinedAsList()) 时"))
    }
    if words.contains("folders") { parts.append(String(localized: "选中文件夹时")) }
    if words.contains("blank") { parts.append(String(localized: "在空白处")) }
    return parts.joinedAsList()
  }
}

private struct ScriptRow: View {
  let script: ScriptCommand
  @Binding var isOn: Bool

  var body: some View {
    LabeledContent {
      HStack(spacing: 8) {
        Button("编辑") { ScriptLibrary.edit(script.path) }
        Button("在访达中显示") {
          NSWorkspace.shared.activateFileViewerSelecting([URL(filePath: script.path)])
        }
        Toggle("在右键里显示「\(script.title)」", isOn: $isOn)
          .toggleStyle(.accentSwitch)
          .labelsHidden()
      }
    } label: {
      Text(verbatim: script.title)
        .lineLimit(1)
        .truncationMode(.tail)
      Text(verbatim: FinderScriptsPage.when(script.finder ?? []))
    }
  }
}
