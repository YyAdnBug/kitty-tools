// 设置 › 启动器「脚本命令」和「命令」两节（2026-11-07 拍板 A1 A2 B5 C3 E2，PLAN §10「脚本命令」；真机反馈后收紧：
// 那张 40 行的表、写法说明、查找路径都挪进推进去的详情页，这一页只留几行）。
// 「脚本命令」：总开关（默认开）、「怎么写脚本」（推进 ScriptGuidePage）、「让 AI 来写」（第二轮 A2：复制给 AI 的写法说明、
// 把 AI 给的脚本从剪贴板新建——同样先看一眼全文再存）、脚本文件夹（新建脚本——第三轮 D2 先出小表单 NewScriptSheet / 在访达中打开）、
// 一个自己的脚本都没有时一行「还没有自己的脚本」带「用例子新建」（查天气，建好就能跑），
// 另加的文件夹（只读、能移除）和「添加文件夹…」、把脚本文件拖进来导入（先看一眼全文，写明以你的身份运行、能用本 App 已有的
// 授权，点「导入」才复制进默认文件夹）、读不成的脚本和原因（橙字）。
// 「命令和别名」一行（LauncherCommandsRow）推进 LauncherCommandsPage（那张名称 / 别名 / 启用的表），行里写各有几条、关了几条。
// 设置改版（2026-11-18）起「脚本命令」这一节在 设置 › 启动器 › 脚本命令 子页里，「命令和别名」那一行留在启动器页外面。
// 选文件夹的面板挂成设置窗上的表单（同全局同步的「选择文件夹…」）。

import SwiftUI
import UniformTypeIdentifiers

struct ScriptsSection: View {
  let library: ScriptLibrary?
  @AppStorage(Prefs.launcherScripts) private var scriptsOn = true
  @AppStorage(Prefs.scriptFolders) private var foldersText = ""
  @Environment(SettingsNavigation.self) private var navigation: SettingsNavigation?
  @Environment(Island.self) private var island: Island?
  /// 拖进来、等着看一眼再导入的那个
  @State private var pending: Candidate?
  @State private var isTargeted = false

  struct Candidate: Identifiable {
    /// 拖进来的文件；从剪贴板新建的是 nil
    let url: URL?
    /// 存进脚本文件夹时的文件名
    let name: String
    /// 看的和存的是同一份（第三轮评审：不再回头复制源文件——链接、预览开着时被换掉的文件都绕不过去）
    let reading: ScriptReading
    var id: String { url?.path(percentEncoded: false) ?? "clipboard:" + name }

    /// 名字里带 .template.（社区惯例：要先填值的模板）：能导入，但填好、改了名字才会列出来
    var isTemplate: Bool { name.contains(".template.") }

    /// 读成一条命令（模板按去掉 .template. 的名字读，才看得出能不能跑）；nil = 第一行不是 #!，不是脚本
    var parsed: Result<ScriptCommand, ScriptCommand.Problem>? {
      ScriptCommand.parse(reading.text, path: "/脚本/" + name.replacing(".template.", with: "."))
    }

    /// 存好之后岛上那一句：接下来怎么用（读不成的、模板不会列在启动器里）
    var nextStep: String {
      if isTemplate { return String(localized: "填好里面要填的值、把名字里的 .template. 去掉，才会列在启动器里") }
      switch parsed {
      case .success(let script)?:
        return script.keyword.map { String(localized: "在启动器里输 \($0) 试试") }
          ?? String(localized: "在启动器里按名字找它")
      case .failure(let problem)?: return String(localized: "现在还跑不了：\(problem.text)；改好就能用")
      case nil: return ""
      }
    }
  }

  var body: some View {
    Section {
      SettingRow(
        title: "启用脚本命令", subtitle: "每个脚本是启动器里的一条命令",
        info: "从网上下载的脚本，第一次运行前会先给你看一眼全文。Kitty Tools 自带的大功能（便签、刘海岛这些）是插件，在 设置 › 插件 里添加。"
      ) {
        Toggle("启用脚本命令", isOn: $scriptsOn)
          .toggleStyle(.accentSwitch)
      }
      // 拨过开关、新建过脚本，「新」就算看过了（光点进这一页不算；WhatsNew）
      .onChange(of: scriptsOn) { touchNew() }
      // 停在哪一行，子页头下面那块舞台演哪一段（「设置的演示」第 2 批，LauncherDemos.swift）
      .previews(.launcher(.scripts))
      .settingsAnchor(.launcherScriptsEnabled)
      Group {
        // 子页里再推一层：path 两项（启动器 › 脚本命令 › 怎么写脚本）
        SettingsPushRow(
          title: "怎么写脚本", symbol: "book.fill", color: Style.Family.command,
          detail: "三步上手、开头几行怎么写、结果给谁，带一个能直接用的例子"
        ) {
          navigation?.path = [SettingsSubpage.launcherScripts.route, ScriptGuidePage.route]
        }
        .previews(.launcher(.scriptsGuide))
        .settingsAnchor(.launcherScriptsGuide)
        SettingRow(
          title: "让 AI 来写", subtitle: "把写法说明给 AI，再从剪贴板新建",
          info: "把写法说明贴给你常用的 AI、在最后写上想做什么；它给的脚本复制下来，点「从剪贴板新建」。"
        ) {
          Button("复制写法说明", action: copyGuide)
          Button("从剪贴板新建", action: newFromClipboard)
        }
        .previews(.launcher(.scriptsAI))
        .settingsAnchor(.launcherScriptsAI)
        LabeledContent {
          HStack {
            Button("新建脚本", action: newScript)
            Button("在访达中打开") {
              NSWorkspace.shared.open(ScriptLibrary.ensureDefaultFolder())
            }
          }
        } label: {
          Text("脚本文件夹")
          Text(
            (ScriptLibrary.defaultFolder.path(percentEncoded: false) as NSString)
              .abbreviatingWithTildeInPath
          )
          .lineLimit(1)
          .truncationMode(.middle)
        }
        .previews(.launcher(.scriptsFolder))
        .settingsAnchor(.launcherScriptsFolder)
        if library?.hasNoOwnScripts == true {
          SettingRow(
            title: "还没有自己的脚本", subtitle: "用查天气的例子新建一个",
            info: "建好在启动器里输「tq 空格 北京」就能跑；或者点上面的「新建脚本」选好语言和结果方式。"
          ) {
            Button("用例子新建") {
              touchNew()
              library?.newExample(island: island)
            }
          }
        }
        ForEach(addedFolders, id: \.self) { folder in
          LabeledContent {
            Button("移除") {
              ScriptLibrary.removeFolder(folder)
              library?.refresh()
            }
          } label: {
            Text(folder.lastPathComponent)
            Text((folder.path(percentEncoded: false) as NSString).abbreviatingWithTildeInPath)
              .lineLimit(1)
              .truncationMode(.middle)
          }
        }
        SettingRow(
          title: "其他文件夹", subtitle: "几台 Mac 共用的脚本文件夹，只读",
          info: "比如放在 iCloud 云盘里的；不往里写。"
        ) {
          Button("添加文件夹…", action: addFolder)
        }
        .previews(.launcher(.scriptsOtherFolders))
        .settingsAnchor(.launcherScriptsOtherFolders)
        dropZone
          .previews(.launcher(.scriptsImport))
        ForEach(library?.problems ?? [], id: \.path) { problem in
          LabeledContent {
            Button("在访达中显示") {
              NSWorkspace.shared.activateFileViewerSelecting([URL(filePath: problem.path)])
            }
          } label: {
            Text((problem.path as NSString).lastPathComponent)
            Text(problem.problem.text).foregroundStyle(Color(nsColor: .systemOrange))
          }
        }
      }
      .disabled(!scriptsOn)
    } footer: {
      SectionFootnote("脚本以你的身份运行、能用 Kitty Tools 已有的授权，只放信得过的。")
    }
    .sheet(item: $pending) { candidate in
      ScriptImportSheet(candidate: candidate) {
        pending = nil
      } confirm: {
        pending = nil
        guard let url = ScriptLibrary.save(candidate.reading.data, name: candidate.name) else {
          island?.show("没存上「\(candidate.name)」", detail: "脚本文件夹写不进去", tone: .error)
          return
        }
        library?.refresh()
        island?.show(
          "已存成「\(url.lastPathComponent)」", detail: "\(candidate.nextStep)", actions: [.reveal(url)])
      }
      .appAccent()
    }
  }

  private var addedFolders: [URL] {
    _ = foldersText  // 跟着偏好变
    return ScriptLibrary.addedFolders
  }

  /// 「复制写法说明」：给 AI 的那一份（ScriptAIGuide）
  private func copyGuide() {
    Paster.write(string: ScriptAIGuide.text, record: true)
    island?.show("已复制脚本写法说明", detail: "贴给你常用的 AI，在最后一段写上想做什么")
  }

  /// 「从剪贴板新建」：剪贴板里是一整个脚本（#! 开头，带不带 ``` 都行）就先给看全文，点了才存
  private func newFromClipboard() {
    touchNew()
    guard let raw = NSPasteboard.general.string(forType: .string),
      let text = ScriptLibrary.scriptText(fromClipboard: raw)
    else {
      island?.show(
        "剪贴板里不是脚本", detail: "要第一行是 #! 的一整个脚本：先把 AI 给的脚本复制下来", tone: .warning)
      return
    }
    pending = Candidate(
      url: nil, name: ScriptLibrary.suggestedName(for: text),
      reading: ScriptReading(Data(text.utf8)))
  }

  /// 「新建脚本」：先出小表单（第三轮 D2，挂在设置窗根上），建好用编辑器打开，岛上说接下来怎么做（AppDelegate）
  private func newScript() {
    touchNew()
    navigation?.showsNewScript = true
  }

  private func touchNew() { WhatsNew.touch(section: "脚本命令", of: .launcher) }

  /// 拖脚本文件进来：先看一眼再导入（一次一个；拖了几个只看第一个）。键盘、读屏用右边的「选择文件…」（第三轮评审）
  private var dropZone: some View {
    HStack(spacing: 8) {
      Image(systemName: "square.and.arrow.down").accessibilityHidden(true)
      Text("把别人给的脚本文件拖到这里导入（导入前先看一眼全文）")
        .accessibilityLabel("把脚本文件拖到这里导入")
      Spacer(minLength: 8)
      Button("选择文件…", action: chooseFile)
        .controlSize(.small)
        .foregroundStyle(.primary)
    }
    .padding(.horizontal, 10)
    .font(.system(size: 12))
    .foregroundStyle(isTargeted ? AnyShapeStyle(Style.brandInk) : AnyShapeStyle(.secondary))
    .frame(maxWidth: .infinity, minHeight: 34)
    .background {
      RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous)
        .strokeBorder(
          isTargeted ? AnyShapeStyle(Style.brand) : AnyShapeStyle(.separator),
          style: StrokeStyle(lineWidth: 1, dash: [4, 3]))
    }
    .dropDestination(for: URL.self) { urls, _ in
      guard let url = urls.first(where: \.isFileURL) else { return false }
      review(url)
      return true
    } isTargeted: {
      isTargeted = $0
    }
    .accessibilityElement(children: .contain)
    .settingsAnchor(.launcherScriptsImport)
  }

  /// 读一个要导入的文件、出「先看一眼」那张表单
  private func review(_ url: URL) {
    Task {
      let read = await ScriptRunner.read(url.path(percentEncoded: false))
      // 点开头的是隐藏文件、存进去不会列出来：存的时候去掉开头的点
      let name = String(url.lastPathComponent.drop { $0 == "." })
      pending = Candidate(
        url: url, name: name.isEmpty ? String(localized: "导入的脚本.sh") : name, reading: read)
    }
  }

  /// 「选择文件…」：挂在设置窗上的选文件面板，选好同拖进来
  private func chooseFile() {
    let panel = NSOpenPanel()
    panel.canChooseFiles = true
    panel.canChooseDirectories = false
    panel.allowsMultipleSelection = false
    panel.prompt = String(localized: "导入")
    panel.message = String(localized: "选一个别人给的脚本文件，导入前先看一眼全文")
    let done: (NSApplication.ModalResponse) -> Void = { response in
      guard response == .OK, let url = panel.url else { return }
      review(url)
    }
    if let window = NSApp.keyWindow {
      panel.beginSheetModal(for: window, completionHandler: done)
    } else {
      FilePanel.begin(panel, completion: done)
    }
  }

  /// 「添加文件夹…」：挂在设置窗上的选文件夹面板
  private func addFolder() {
    let panel = NSOpenPanel()
    panel.canChooseFiles = false
    panel.canChooseDirectories = true
    panel.allowsMultipleSelection = false
    panel.prompt = String(localized: "添加")
    panel.message = String(localized: "选一个放脚本的文件夹（只读，不往里写）")
    let done: (NSApplication.ModalResponse) -> Void = { response in
      guard response == .OK, let url = panel.url else { return }
      ScriptLibrary.addFolder(url)
      library?.refresh()
    }
    if let window = NSApp.keyWindow {
      panel.beginSheetModal(for: window, completionHandler: done)
    } else {
      FilePanel.begin(panel, completion: done)
    }
  }
}

/// 设置里推进一页的那种行：标题（+ 一行小字）+ 行尾的现在的状态 + 右边 ›（整行能点）。设置改版 S1 起推进子页的行只写
/// 行尾状态（短：中文 10 个字、英文 18 个字符以内，长的写成小字），一串摘要的（功能、插件、应用别名……）照旧写小字
struct SettingsPushRow: View {
  /// 别处算好的字（一句摘要）传 "\(x)"（TRANSLATION.md 二）
  let title: LocalizedStringResource
  /// 行首的彩色色块（2026-12-09 设置焕新 A4：推进去的是一组东西，带图标标「这是谁」；就地改的开关、选单不带）
  let symbol: String
  let color: Color
  /// 三元式先在外面算成 LocalizedStringResource 再传（可选参数里直接写，抽字时第二个分支会漏掉）
  var detail: LocalizedStringResource? = nil
  /// 名字后面挂「新」（WhatsNew）
  var isNew = false
  /// 行尾的状态（「开着 · 右边」「2 分钟前」「缺 1 项」）
  var value: LocalizedStringResource? = nil
  /// 状态是要处理的问题：橙字（同有序列表的状态副标题）
  var valueIsProblem = false
  /// 行尾的键帽（只读：功能页第一组「快捷键 ›」那一行带这一族主快捷键，产品体检 B5）
  var keys: String? = nil
  let action: () -> Void

  var body: some View {
    Button(action: action) {
      LabeledContent {
        HStack(spacing: 6) {
          if let value {
            Text(plain: value)
              .foregroundStyle(OrderedList.statusStyle(isProblem: valueIsProblem))
              .lineLimit(1)
          }
          if let keys { KeyCombo(keys) }
          // 同可排序列表里推进的那种箭头（翻译服务、网页搜索、提醒）
          Image(systemName: "chevron.forward")
            .foregroundStyle(.tertiary)
            .accessibilityHidden(true)
        }
      } label: {
        // 同权限行、插件行：24 pt 色块 + 名字和一句小字（11 pt，和系统画的行副标题同一个字号）
        HStack(spacing: 10) {
          KindTile(symbol: symbol, color: color, size: 24)
            .accessibilityHidden(true)
          VStack(alignment: .leading, spacing: 1) {
            HStack(spacing: 6) {
              Text(plain: title)
              if isNew { NewTag() }
            }
            if let detail {
              Text(plain: detail).font(.subheadline).foregroundStyle(.secondary)
            }
          }
        }
      }
      .contentShape(.rect)
    }
    .buttonStyle(.plain)
    // 读屏：行尾的状态读成值（「权限，缺 1 项」）
    .accessibilityValue(value.map { String(localized: $0) } ?? keys ?? "")
    .accessibilityHint("打开「\(String(localized: title))」")
  }
}

extension SettingsPushRow {
  /// 推进到一个子页：名字和色块都是子页自己的
  init(
    subpage: SettingsSubpage, detail: LocalizedStringResource? = nil, isNew: Bool = false,
    value: LocalizedStringResource? = nil, valueIsProblem: Bool = false,
    action: @escaping () -> Void
  ) {
    self.init(
      title: subpage.title, symbol: subpage.symbol, color: subpage.color, detail: detail,
      isNew: isNew, value: value, valueIsProblem: valueIsProblem, action: action)
  }
}

/// 导入之前看一眼：名字、写明会以你的身份运行、整段脚本（等宽字，能滚、能选）；「导入」才复制进默认文件夹
private struct ScriptImportSheet: View {
  let candidate: ScriptsSection.Candidate
  let cancel: () -> Void
  let confirm: () -> Void

  var body: some View {
    let reading = candidate.reading
    let script = candidate.parsed
    VStack(alignment: .leading, spacing: 12) {
      Text(candidate.url == nil ? "把剪贴板里的脚本存成「\(candidate.name)」？" : "导入「\(candidate.name)」？")
        .font(.headline)
      switch script {
      case .success(let script)?:
        if let keyword = script.keyword {
          Text("启动器里叫「\(script.title)」，关键词「\(keyword)」。")
        } else {
          Text("启动器里叫「\(script.title)」。")
        }
      case .failure(let problem)?:
        Text("这个文件现在还跑不了：\(problem.text)。导入后会列在「读不成的脚本」里，改好就能用。")
          .foregroundStyle(Color(nsColor: .systemOrange))
          .fixedSize(horizontal: false, vertical: true)
      case nil:
        Text("这个文件第一行不是 #!，不是脚本，不能导入。").foregroundStyle(Color(nsColor: .systemOrange))
      }
      if candidate.isTemplate {
        Text("名字里带 .template.：这是要先填值的模板，导入后不会列在启动器里；填好、把名字里的 .template. 去掉才会列出来。")
          .foregroundStyle(Color(nsColor: .systemOrange))
          .fixedSize(horizontal: false, vertical: true)
      }
      Text("它会以你的身份运行，能用 Kitty Tools 已有的辅助功能、屏幕录制、完全磁盘访问授权。只导入你信得过的脚本。")
        .foregroundStyle(.secondary)
        .fixedSize(horizontal: false, vertical: true)
      if let problem = reading.problem {
        Text("\(problem)不能导入。")
          .foregroundStyle(Color(nsColor: .systemOrange))
          .fixedSize(horizontal: false, vertical: true)
      }
      ScrollView {
        (reading.text.isEmpty ? Text("（空的）") : Text(verbatim: reading.text))
          .font(.system(size: 12, design: .monospaced))
          .lineSpacing(2)
          .textSelection(.enabled)
          .frame(maxWidth: .infinity, alignment: .topLeading)
          .padding(10)
      }
      .frame(height: 280)
      .background(Style.hoverFill, in: .rect(cornerRadius: Style.Radius.card, style: .continuous))
      HStack {
        Spacer()
        Button("取消", role: .cancel, action: cancel).keyboardShortcut(.cancelAction)
        Button(candidate.url == nil ? "存进脚本文件夹" : "导入", action: confirm)
          .buttonStyle(BrandButtonStyle())
          .keyboardShortcut(.defaultAction)
          .disabled(reading.problem != nil || script == nil)
      }
    }
    .padding(20)
    .frame(width: 560)
  }
}

/// 设置 › 启动器「命令和别名 ›」一行：推进那张表（LauncherCommandsPage），行里写各有几条、关了几条
struct LauncherCommandsRow: View {
  let library: ScriptLibrary?
  @AppStorage(Prefs.launcherScripts) private var scriptsOn = true
  @AppStorage(Prefs.launcherCommandsOff) private var offText = ""
  @Environment(SettingsNavigation.self) private var navigation: SettingsNavigation?

  var body: some View {
    SettingsPushRow(
      title: "命令和别名", symbol: "command", color: Style.Family.command,
      detail: "\(summary)"
    ) {
      navigation?.path = [LauncherCommandsPage.route]
    }
    .settingsAnchor(.launcherCommands)
  }

  /// 那一行的小字：各有几条、关了几条
  private var summary: String {
    let rows = LauncherCommandsSection.rows(scripts: scriptsOn ? library?.scripts ?? [] : [])
    let count = { (group: LauncherCommandsSection.Row.Group) in
      rows.filter { $0.group == group }.count
    }
    var parts: [String] = []
    if count(.mine) > 0 { parts.append(String(localized: "\(count(.mine)) 个我的脚本")) }
    if count(.bundled) > 0 { parts.append(String(localized: "\(count(.bundled)) 个自带脚本")) }
    parts += [
      String(localized: "\(count(.keyword)) 个关键词命令"), String(localized: "\(count(.system)) 个系统命令"),
    ]
    let off = LauncherCommands.Settings(aliasesText: "", offText: offText).off
    let closed = rows.filter { off.contains($0.id) }.count
    let summary = parts.joinedAsList()
    return closed > 0 ? String(localized: "\(summary)，关了 \(closed) 个") : summary
  }
}
