// 设置 › 通用「导出与导入」（2026-10-07；文件格式、校验和合并规则在 Storage/SettingsArchive.swift）：一行两个按钮。
// 导出… = 一张表单：勾选类别（设置、快捷键、翻译服务、网页搜索，和留下的文字：片段与收藏、生词本、便签；没有内容的那一类
// 不勾也勾不了，便签这次用不了时也是）；要带翻译服务的密钥就再勾一项、设一个密码（至少 8 位，输两遍）→ 存储面板。
// 导入… = 打开面板选文件 → 读出来查过 → 一张表单：文件里有哪几类就列哪几类、勾选要导入的；翻译服务下面列出它们会连到的
// 自己填的地址（别人给的文件里，名字叫 OpenAI 的服务连的不一定是 OpenAI）；文件带密钥时给一个密码框（不填就不导入密钥）；
// 会让历史保留得更少、隐私保护变弱时橙字先说 → 写偏好、合并两张列表、存密钥，再让运行中的东西跟上（applied）。
// 结果用刘海岛说；读不出来的文件也用刘海岛说，不开表单。两个系统面板开着时，对应的按钮 / 表单先停用（不然面板还没关，
// 表单上已经改了勾选，写出去的却是改之前的那份）。
// 每天自动备份（2026-10-08，Storage/SettingsBackup.swift）：同一组里多三行——开关（默认开）、已有的备份 +「从备份恢复」
// （菜单里列出有哪几份，选一份走同一张导入表单）、「另存一份到」（再选一个文件夹，每天那份也存过去）。导入前会先把现在的
// 存一份（开着自动备份时）：导入改掉的设置和快捷键照它换得回去——导入加进来的服务、链接、片段、生词不会因此删掉，
// 所以界面上只说「设置和快捷键能换回去」，不说「能撤销」。

import AppKit
import SwiftUI
import UniformTypeIdentifiers

/// 导出 / 导入要用到的运行中的东西（AppDelegate 给；截图自检给一份不写偏好的）
struct SettingsTransfer {
  let services: TranslateServiceStore
  /// 片段、收藏和收藏夹从它读、往它并
  let clipboard: ClipboardStore
  /// 生词本（收藏的翻译）
  let history: HistoryStore
  /// 便签仓库，用的时候现取（它在启动的最后才开，设置窗可能建得更早）；nil = 便签这次用不了（NotesRecovery）：
  /// 导出不带这一类，导入时跳过
  var notes: () -> NoteStore? = { nil }
  /// 导入写完偏好之后让运行中的东西跟上（AppDelegate.settingsImported）；返回按新上限清掉了几条剪贴板历史
  var applied: () -> Int = { 0 }
  /// 自动备份放在哪（数据目录的 backups/）；nil = 没接自动备份，那几行不显示（截图自检的大多数状态）
  var backupFolder: URL?
  /// 导入动手之前把现在的存一份（开着自动备份时才存，AppDelegate.snapshotBeforeImport）；存不成就抛原因，导入不做
  var snapshot: () throws -> Void = {}
  /// 现在就看一眼要不要备份：刚打开开关、刚选了另存的文件夹（AppDelegate.backupSettingsIfDue；今天已有的不重写）
  var backupNow: () async -> Void = {}
}

/// 通用页最后一组：说明 +「导出…」「导入…」
struct TransferSection: View {
  let transfer: SettingsTransfer
  @Environment(Island.self) private var island: Island?
  /// 点「导出…」那一刻读的；有值就开导出表单
  @State private var outgoing: Draft?
  /// 选好、读出来查过的文件；有值就开导入表单
  @State private var incoming: Draft?
  /// 打开面板开着：两个按钮先停用（不出第二个面板）
  @State private var isChoosing = false
  /// 每天自动备份（默认开）、本机那份上次没备成的原因：都不注册默认值（Prefs），初值写在这里
  @AppStorage(Prefs.settingsBackupEnabled) private var backsUp = true
  @AppStorage(Prefs.settingsBackupProblem) private var backupProblem: String?
  /// 已有的备份（新的在前）：出现时、窗口回到前面时、写了新的一份（SettingsBackup.changed）重新列
  @State private var copies: [SettingsBackup.Copy] = []

  /// 一张表单要的东西。用 sheet(item:)：收起的动画期间内容还在（isPresented + 可选值的写法，一收起内容就先空了）
  private struct Draft: Identifiable {
    let id = UUID()
    let archive: SettingsArchive
    /// 导入：从哪份备份来的（「10 月 7 日（昨天）的自动备份」）；nil = 用户自己选的文件
    var origin: String?
    /// 导出：这些服务在钥匙串里的密钥（账户名 → 值）
    var secrets: [String: String] = [:]
    /// 导出：不进文件的图片、文件类收藏各有几条（表单里说一声）
    var skippedImages = 0
    var skippedFiles = 0
  }

  var body: some View {
    Section {
      LabeledContent {
        HStack(spacing: 8) {
          InfoButton(
            "设置、快捷键、翻译服务、网页搜索、片段和文字收藏、生词本、便签存成一个文件。普通历史、图片和文件类的收藏不在文件里；截图的存储文件夹、登录时打开和系统权限要在新电脑上重新设。",
            about: "设置与数据")
          Button("导出…") {
            let (services, clipboard) = (transfer.services.services, transfer.clipboard)
            let retained = clipboard.items.filter(\.isRetained)
            outgoing = Draft(
              archive: .capture(
                services: services, clips: clipboard.items, groups: clipboard.groups,
                words: transfer.history.search("", favoritesOnly: true, limit: 0),
                notes: transfer.notes()?.exportable),
              secrets: SettingsArchive.secrets(of: services),
              skippedImages: retained.count { $0.kind == .image },
              skippedFiles: retained.count { $0.kind == .file })
          }
          .sheet(item: $outgoing) {
            ExportSheet(
              archive: $0.archive, secrets: $0.secrets, island: island,
              skippedImages: $0.skippedImages, skippedFiles: $0.skippedFiles
            )
            .appAccent()
          }
          Button("导入…", action: chooseFile)
            .sheet(item: $incoming) {
              ImportSheet(
                archive: $0.archive, transfer: transfer, island: island, origin: $0.origin
              )
              .appAccent()
            }
        }
        .disabled(isChoosing)
      } label: {
        Text("设置与数据")
        Text("存成一个文件，换电脑、重装后导回来")
      }
      .demoHover(BackupDemoScene.transfer)
      .settingsAnchor(.generalTransfer)
      if transfer.backupFolder != nil { backupRows }
    } header: {
      Text("导出与导入")
    }
    .onAppear(perform: reload)
    .onSettingsBecameKey(perform: reload)
    .onReceive(NotificationCenter.default.publisher(for: SettingsBackup.changed)) { _ in reload() }
  }

  /// 每天自动备份的三行：开关、已有的备份 +「从备份恢复」、另存一份到（关着时不显示）
  @ViewBuilder private var backupRows: some View {
    SettingRow(
      title: "每天自动备份", subtitle: "每天在这台 Mac 上存一份，留 \(SettingsBackup.keepDaily) 份",
      info: "导入前也会先存一份，设置和快捷键导错了能换回去。不含密钥。"
    ) {
      Toggle("每天自动备份", isOn: $backsUp.revealsRows)
        .toggleStyle(.accentSwitch)
    }
    .onChange(of: backsUp) { _, isOn in if isOn { backupNow() } }
    .demoHover(BackupDemoScene.backup)
    .settingsAnchor(.generalBackup)
    LabeledContent {
      // 选一份走导入表单：设置、快捷键整类换回那天的样子，片段、收藏、生词只把没有的加回来
      Menu("从备份恢复") {
        ForEach(copies) { copy in
          Button(SettingsBackup.title(of: copy)) { restore(copy) }
        }
      }
      .fixedSize()
      .disabled(copies.isEmpty || isChoosing)
    } label: {
      Text("已有的备份")
      Text(SettingsBackup.summary(of: copies))
      if backsUp, let backupProblem {
        Text(backupProblem).foregroundStyle(Color(nsColor: .systemOrange))
      }
    }
    .demoHover(BackupDemoScene.restore)
    .settingsAnchor(.generalRestore)
    if backsUp {
      BackupFolderRow(chosen: backupNow)
        .demoHover(BackupDemoScene.mirror)
        .settingsAnchor(.generalMirror)
    }
  }

  private func reload() {
    copies = transfer.backupFolder.map { SettingsBackup.list(in: $0) } ?? []
  }

  /// 现在就备份一次（今天已有的不重写）；写了新的会发 SettingsBackup.changed，上面接到了重新列
  private func backupNow() {
    Task { await transfer.backupNow() }
  }

  /// 从一份备份恢复 = 读出来、开导入表单；读不出来的用刘海岛说
  private func restore(_ copy: SettingsBackup.Copy) {
    do {
      let archive = try SettingsArchive.read(contentsOf: copy.url)
      incoming = Draft(archive: archive, origin: SettingsBackup.source(of: copy))
    } catch {
      island?.show(
        "没有恢复",
        detail: "\((error as? SettingsArchive.Failure)?.message ?? error.localizedDescription)",
        tone: .error)
    }
  }

  /// 选文件、读出来查过再开表单；读不出来的用刘海岛说
  private func chooseFile() {
    let panel = NSOpenPanel()
    panel.allowedContentTypes = [.json]
    panel.message = String(localized: "选一个 Kitty Tools 导出的设置文件")
    panel.prompt = String(localized: "选取")
    isChoosing = true
    panel.begin { response in
      isChoosing = false
      guard response == .OK, let url = panel.url else { return }
      do {
        let archive = try SettingsArchive.read(contentsOf: url)
        guard !archive.sections.isEmpty else {
          island?.show("没有导入", detail: "文件里没有可导入的内容", tone: .warning)
          return
        }
        incoming = Draft(archive: archive)
      } catch {
        island?.show(
          "没有导入",
          detail: "\((error as? SettingsArchive.Failure)?.message ?? error.localizedDescription)",
          tone: .error)
      }
    }
  }
}

/// 导出表单：勾选类别、要不要带密钥（带就设密码），「导出…」开存储面板；存好了才收起
struct ExportSheet: View {
  let archive: SettingsArchive
  /// 这些服务在钥匙串里的密钥（账户名 → 值）
  let secrets: [String: String]
  let island: Island?
  /// 不进文件的图片、文件类收藏各有几条
  let skippedImages: Int
  let skippedFiles: Int
  @State private var sections: Set<SettingsArchive.Section>
  @State private var includesSecrets: Bool
  @State private var password = ""
  @State private var confirmation = ""
  /// 存储面板开着：表单先停用（要写的内容开面板前就定了，这时再改勾选、点取消都不该有反应）
  @State private var isSaving = false
  @Environment(\.dismiss) private var dismiss

  /// includesSecrets：截图自检直接摆出勾了「包含密钥」的样子
  init(
    archive: SettingsArchive, secrets: [String: String], island: Island?, skippedImages: Int = 0,
    skippedFiles: Int = 0, includesSecrets: Bool = false
  ) {
    self.archive = archive
    self.secrets = secrets
    self.island = island
    self.skippedImages = skippedImages
    self.skippedFiles = skippedFiles
    // 没有内容的那一类一开始就不勾（勾选框也停用）
    _sections = State(
      initialValue: Set(SettingsArchive.Section.allCases.filter { !Self.isEmpty($0, in: archive) }))
    _includesSecrets = State(initialValue: includesSecrets)
  }

  /// 片段与收藏、生词本、便签可能一条都没有（便签这次不可用时也算）：没东西可导出
  private static func isEmpty(_ section: SettingsArchive.Section, in archive: SettingsArchive)
    -> Bool
  {
    switch section {
    case .clips: (archive.clips ?? []).isEmpty && (archive.clipGroups ?? []).isEmpty
    case .vocabulary: (archive.vocabulary ?? []).isEmpty
    case .notes: (archive.notes ?? []).isEmpty
    default: false
    }
  }

  var body: some View {
    TransferForm(
      symbol: "square.and.arrow.up", title: "导出设置与数据", detail: "勾选要写进文件的内容。",
      action: "导出…", canAct: canExport, act: export
    ) {
      // 勾上的几类飞进文件、带密钥时上锁（「设置的演示」第 7 批）
      TransferPreview(
        sections: SettingsArchive.Section.allCases, chosen: sections, sealed: sealsSecrets)
      ForEach(SettingsArchive.Section.allCases) { section in
        Toggle(isOn: isSelected(section, in: $sections)) {
          TransferLabel(title: section.titleResource, detail: detail(of: section))
        }
        .disabled(Self.isEmpty(section, in: archive))
      }
      Hairline()
      Toggle(isOn: $includesSecrets) {
        TransferLabel(title: "包含翻译服务的密钥", detail: secretsDetail)
      }
      .disabled(!canIncludeSecrets)
      if sealsSecrets {
        VStack(alignment: .leading, spacing: 6) {
          SecureField(
            "密码", text: $password,
            prompt: Text("密码（至少 \(SettingsArchive.minPasswordLength) 位）"))
          SecureField("再输一次", text: $confirmation, prompt: Text("再输一次"))
          Text(passwordProblem ?? String(localized: "密码不会存在任何地方；忘了的话，重新导出一份就行。"))
            .font(.caption)
            .foregroundStyle(
              passwordProblem == nil
                ? Color(nsColor: .secondaryLabelColor) : Color(nsColor: .systemOrange))
        }
        .labelsHidden()
        .textFieldStyle(.roundedBorder)
        .padding(.leading, TransferLabel.indent)
      }
    }
    .disabled(isSaving)
  }

  /// 这次要不要把密钥封进文件
  private var sealsSecrets: Bool { includesSecrets && canIncludeSecrets }

  private var canIncludeSecrets: Bool { sections.contains(.services) && !secrets.isEmpty }

  private var canExport: Bool {
    !sections.isEmpty
      && (!sealsSecrets
        || (password.count >= SettingsArchive.minPasswordLength && password == confirmation))
  }

  private var passwordProblem: String? {
    if !password.isEmpty, password.count < SettingsArchive.minPasswordLength {
      return String(localized: "密码至少 \(SettingsArchive.minPasswordLength) 位")
    }
    if !confirmation.isEmpty, confirmation != password {
      return String(localized: "两次输入的密码不一样")
    }
    return nil
  }

  private func detail(of section: SettingsArchive.Section) -> String {
    switch section {
    case .preferences:
      let count = archive.preferences?.count ?? 0
      return count == 0
        ? String(localized: "各页的选项都还是默认值") : String(localized: "各页里改过的 \(count) 项，其余是默认值")
    case .hotkeys:
      let count = archive.hotkeys?.count ?? 0
      return count == 0
        ? String(localized: "都还是默认的组合") : String(localized: "改过的 \(count) 个，其余是默认的组合")
    case .services:
      return String(localized: "\(archive.translateServices?.count ?? 0) 个服务的名称、地址、模型和开关")
    case .engines: return String(localized: "\(archive.searchEngines?.count ?? 0) 条")
    case .clips:
      let (count, groups) = (archive.clips?.count ?? 0, archive.clipGroups?.count ?? 0)
      let kept =
        count == 0 && groups == 0
        ? String(localized: "还没有片段或文字类的收藏")
        : groups > 0
          ? String(localized: "\(count) 条文字、\(groups) 个收藏夹，原样写进文件（不加密、不带格式）")
          : String(localized: "\(count) 条文字，原样写进文件（不加密、不带格式）")
      let skipped = [
        skippedImages > 0 ? String(localized: "\(skippedImages) 张图片") : nil,
        skippedFiles > 0 ? String(localized: "\(skippedFiles) 个文件") : nil,
      ].compactMap { $0 }
      return skipped.isEmpty
        ? kept
        : [kept, String(localized: "另有 \(skipped.joinedAsList())类的收藏不在文件里")].joinedAsClauses()
    case .vocabulary:
      let count = archive.vocabulary?.count ?? 0
      return count == 0
        ? String(localized: "还没有收藏的翻译") : String(localized: "\(count) 条收藏的翻译，原样写进文件（不加密）")
    case .notes:
      guard let notes = archive.notes else { return String(localized: "便签这次用不了，不带这一类") }
      return notes.isEmpty
        ? String(localized: "还没有便签")
        : String(localized: "\(notes.count) 条便签的文字，原样写进文件（不加密）；图片和「最近删除」里的不带")
    }
  }

  private var secretsDetail: String {
    if !sections.contains(.services) { return String(localized: "要先勾选「翻译服务」") }
    if secrets.isEmpty { return String(localized: "这些服务还没有存密钥") }
    return String(localized: "勾上后设一个密码，密钥加密后写进文件，导入时输同一个密码；不勾就只导出服务，不带密钥")
  }

  /// 开存储面板；存好了收起表单、刘海岛说一声，取消就留在表单上
  private func export() {
    var archive = archive.keeping(sections)
    let data: Data
    do {
      if sealsSecrets { try archive.seal(secrets, password: password) }
      data = try archive.encoded()
    } catch {
      island?.show("导出失败", detail: "\(error.localizedDescription)", tone: .error)
      return
    }
    // 导入时不肯全收的就别写出去（条数、大小超了；要有几千条收藏、上千万字才到得了）
    if let problem = archive.exportProblem(encodedSize: data.count) {
      island?.show("没有导出", detail: "\(problem)", tone: .error)
      return
    }
    let panel = NSSavePanel()
    panel.allowedContentTypes = [.json]
    panel.nameFieldStringValue = SettingsArchive.fileName()
    isSaving = true
    panel.begin { response in
      isSaving = false
      guard response == .OK, let url = panel.url else { return }
      do {
        try data.write(to: url, options: .atomic)
        Log.storage.info(
          "导出设置：\(archive.sections.map { "\($0)" }.joined(separator: ",")) · \(data.count >> 10) KB\(sealsSecrets ? " · 带密钥" : "")"
        )
        dismiss()
        island?.show(
          "已导出", detail: "\(url.lastPathComponent)", symbol: "square.and.arrow.up.circle.fill",
          actions: [.reveal(url)])
      } catch {
        island?.show("导出失败", detail: "\(error.localizedDescription)", tone: .error)
      }
    }
  }
}

/// 导入表单：文件里有哪几类、勾选要导入的；带密钥的文件给一个密码框
struct ImportSheet: View {
  let archive: SettingsArchive
  let transfer: SettingsTransfer
  let island: Island?
  @State private var sections: Set<SettingsArchive.Section>
  @State private var password = ""
  /// 密码不对这类：写在密码框下面，表单不收
  @State private var problem: String?
  /// 导入前的自动备份没存成：写在最下面，表单不收（这时什么都还没写）
  @State private var failure: String?
  /// 开着自动备份：导入前会先把现在的存一份（Prefs 里不注册默认值，初值写在这里）
  @AppStorage(Prefs.settingsBackupEnabled) private var backsUp = true
  /// 从哪份备份恢复（「10 月 7 日（昨天）的自动备份」）；nil = 用户自己选的文件
  let origin: String?
  @Environment(\.dismiss) private var dismiss

  init(
    archive: SettingsArchive, transfer: SettingsTransfer, island: Island?, origin: String? = nil
  ) {
    self.archive = archive
    self.transfer = transfer
    self.island = island
    self.origin = origin
    _sections = State(initialValue: Set(archive.sections))
  }

  /// 页头那句话：文件是哪来的 + 不能撤销；开着自动备份时再说动手前会存一份、它能把什么换回去
  /// （只有设置和快捷键：两张列表和数据是合并进来的，照备份再导一遍也不会把加进来的删掉）
  private var headline: String {
    let version = archive.version
    let source =
      origin.map { String(localized: "\($0)（Kitty Tools \(version)）。") }
      ?? String(
        localized:
          "Kitty Tools \(version) 在 \(archive.exportedAt.formatted(date: .long, time: .shortened)) 导出的文件。"
      )
    let backs = transfer.backupFolder != nil && backsUp
    let tail =
      switch (origin == nil, backs) {
      case (true, true):
        String(localized: "导入不能撤销；动手之前会先把现在的存一份，设置和快捷键可以用「从备份恢复」换回去。")
      case (true, false): String(localized: "导入不能撤销。")
      case (false, true):
        String(localized: "恢复不能撤销；动手之前会先把现在的存一份，设置和快捷键可以用「从备份恢复」换回去。")
      case (false, false): String(localized: "恢复不能撤销。")
      }
    return String(
      localized: "transfer.headline", defaultValue: "\(source)\(tail)",
      comment: "导入表单页头：文件是哪来的 + 不能撤销（两句话；英文中间要空格）")
  }

  var body: some View {
    TransferForm(
      symbol: origin == nil ? "square.and.arrow.down" : "clock.arrow.circlepath",
      title: origin == nil ? "导入设置与数据" : "从备份恢复", detail: "\(headline)",
      action: origin == nil ? "导入" : "恢复", canAct: !sections.isEmpty, act: importSelected
    ) {
      // 勾上的几类从文件飞进这台 Mac（「设置的演示」第 7 批）
      TransferPreview(sections: archive.sections, chosen: sections, importing: true)
      ForEach(archive.sections) { section in
        Toggle(isOn: isSelected(section, in: $sections)) {
          TransferLabel(title: section.titleResource, detail: detail(of: section))
        }
        if section == .services, sections.contains(.services) { hostList }
      }
      if archive.secrets != nil, sections.contains(.services) {
        Hairline()
        VStack(alignment: .leading, spacing: 6) {
          Text("文件里带着加密的密钥")
          SecureField("导出时设的密码", text: $password, prompt: Text("导出时设的密码"))
            .labelsHidden()
            .textFieldStyle(.roundedBorder)
            .onChange(of: password) { problem = nil }
          Text(problem ?? String(localized: "不填就只导入服务，不导入密钥。"))
            .font(.caption)
            .foregroundStyle(
              problem == nil
                ? Color(nsColor: .secondaryLabelColor) : Color(nsColor: .systemOrange))
        }
      }
      if sections.contains(.preferences), archive.keepsLessHistory() {
        Text(
          origin == nil
            ? "导入后历史会保留得比现在少（保留时间、图片上限、翻译历史条数变小，或者退出、锁屏时清空），超出的普通历史会被清理；收藏和片段不动。"
            : "恢复后历史会保留得比现在少（保留时间、图片上限、翻译历史条数变小，或者退出、锁屏时清空），超出的普通历史会被清理；收藏和片段不动。"
        )
        .font(.caption)
        .foregroundStyle(Color(nsColor: .systemOrange))
        .fixedSize(horizontal: false, vertical: true)
      }
      if sections.contains(.preferences), !privacyLosses.isEmpty {
        let losses = privacyLosses.joinedAsClauses()
        Text(origin == nil ? "导入后隐私保护会比现在弱：\(losses)。" : "恢复后隐私保护会比现在弱：\(losses)。")
          .font(.caption)
          .foregroundStyle(Color(nsColor: .systemOrange))
          .fixedSize(horizontal: false, vertical: true)
      }
      // 会添加的插件（插件页改版 F1）：有添加了就要、这台还没给的授权时用橙字（给过的、查不了的不算）
      if sections.contains(.preferences), !addedPlugins.isEmpty {
        let names = addedPlugins.map(\.title).joinedAsList()
        let needsAccess = addedPlugins.contains { plugin in
          plugin.pluginPermissions.contains { $0.option == nil && $0.kind.isGranted == false }
        }
        Text(
          needsAccess
            ? (origin == nil
              ? "导入后会添加插件：\(names)。其中有的这台 Mac 还没给授权，导入后到它自己的设置页里打开。"
              : "恢复后会添加插件：\(names)。其中有的这台 Mac 还没给授权，恢复后到它自己的设置页里打开。")
            : (origin == nil ? "导入后会添加插件：\(names)。" : "恢复后会添加插件：\(names)。")
        )
        .font(.caption)
        .foregroundStyle(
          needsAccess ? Color(nsColor: .systemOrange) : Color(nsColor: .secondaryLabelColor)
        )
        .fixedSize(horizontal: false, vertical: true)
      }
      // 自己的备份不用提醒「信不信得过」
      if origin == nil {
        Text("只导入自己导出的、或信得过的人给的文件：设置会照文件改；翻译服务和网页搜索的地址也照文件里的，要翻译的文字、密钥和搜索的内容会发到那里；快捷链接能打开任意网址和文件。")
          .font(.caption)
          .foregroundStyle(.secondary)
          .fixedSize(horizontal: false, vertical: true)
      }
      if let failure {
        Text(failure)
          .font(.caption)
          .foregroundStyle(Color(nsColor: .systemOrange))
          .fixedSize(horizontal: false, vertical: true)
      }
    }
  }

  private var privacyLosses: [String] { archive.privacyLosses() }
  private var addedPlugins: [Feature] { archive.addedPlugins() }

  /// 「翻译服务」下面：文件里的服务会连到的自己填的地址，一行一个（太长的掐头留尾：要看的是结尾的域名）；
  /// 多于 8 个放进定高的框里滚，不省略——省略了，藏在后面的那个就没人看得到
  @ViewBuilder private var hostList: some View {
    let hosts = archive.customHosts
    if !hosts.isEmpty {
      let lines = VStack(alignment: .leading, spacing: 1) {
        ForEach(hosts, id: \.self) { Text($0).lineLimit(1).truncationMode(.head) }
      }
      .frame(maxWidth: .infinity, alignment: .leading)
      VStack(alignment: .leading, spacing: 2) {
        Text("要翻译的文字和密钥会发到这些地址（共 \(hosts.count) 个）：")
        if hosts.count > 8 {
          ScrollView { lines }.frame(height: 126)
        } else {
          lines
        }
      }
      .font(.caption)
      .foregroundStyle(.secondary)
      .padding(.leading, TransferLabel.indent)
    }
  }

  private func detail(of section: SettingsArchive.Section) -> String {
    switch section {
    case .preferences:
      String(localized: "换成文件里的样子：改过的 \(archive.preferences?.count ?? 0) 项照文件，其余回到默认值")
    case .hotkeys:
      String(localized: "换成文件里的样子：改过的 \(archive.hotkeys?.count ?? 0) 个照文件，其余回到默认的组合")
    case .services:
      String(localized: "\(archive.translateServices?.count ?? 0) 个：已有的按文件更新，没有的加上；现在的服务不会删")
    case .engines:
      String(localized: "\(archive.searchEngines?.count ?? 0) 条：已有的按文件更新，没有的加上；现在的不会删")
    case .clips:
      String(localized: "\(archive.clips?.count ?? 0) 条文字：同样的文字不重复加，只补上收藏、片段和收藏夹；现在的不会删")
    case .vocabulary:
      String(localized: "\(archive.vocabulary?.count ?? 0) 条：已有的不重复加；现在的不会删")
    case .notes:
      transfer.notes() == nil
        ? String(localized: "便签这次用不了，这一类会跳过")
        : String(localized: "\(archive.notes?.count ?? 0) 条：没有的加上；两边都有的留改得晚的，换下来的那一版进「最近删除」")
    }
  }

  /// 密码不对就停在表单上（这时什么都还没写）；导入完让运行中的东西跟上，刘海岛说导入了哪几类
  private func importSelected() {
    let outcome: SettingsArchive.Outcome
    failure = nil
    do {
      // 密码对了、动手之前先把现在的存一份（开着自动备份时）
      outcome = try archive.install(
        sections, password: password, services: transfer.services,
        clipboard: transfer.clipboard, history: transfer.history, noteStore: transfer.notes(),
        beforeWriting: transfer.snapshot)
    } catch SettingsArchive.Failure.backupFailed(let reason) {
      failure = SettingsArchive.Failure.backupFailed(reason).message
      return
    } catch {
      problem = (error as? SettingsArchive.Failure)?.message ?? error.localizedDescription
      return
    }
    let pruned = transfer.applied()
    dismiss()
    let chosen = archive.sections.filter(sections.contains)
    Log.storage.info(
      "\(origin != nil ? "从备份恢复" : "导入设置")：\(chosen.map { "\($0)" }.joined(separator: ","))\(outcome.notesSkipped ? " · 便签这次跳过" : "")\(outcome.notesUnsaved ? " · 便签没存上" : "")"
    )
    let summary = Self.summary(
      chosen, outcome: outcome,
      // 清理每次都做（和复制时一样）；只有这次改了上限才归到导入头上说
      pruned: sections.contains(.preferences) ? pruned : 0)
    island?.show(
      "\(Self.title(chosen, outcome: outcome, restoring: origin != nil))",
      detail: "\(summary)",
      // 便签没导入（这次用不了）、并进来了没存上：别的照常导了，换成警告的颜色提个醒
      tone: outcome.notesSkipped || outcome.notesUnsaved ? .warning : .success,
      symbol: "square.and.arrow.down")
  }

  /// 刘海岛的标题：「已导入」/「已恢复」；勾的类别一类都没导进去（只勾了便签、便签这次用不了）时不能这么说，
  /// 换成「没有导入」/「没有恢复」
  static func title(
    _ sections: [SettingsArchive.Section], outcome: SettingsArchive.Outcome, restoring: Bool
  ) -> String {
    if outcome.notesSkipped, sections.allSatisfy({ $0 == .notes }) {
      return restoring ? String(localized: "没有恢复") : String(localized: "没有导入")
    }
    return restoring ? String(localized: "已恢复") : String(localized: "已导入")
  }

  /// 刘海岛的那一行（岛上的详情只有一行、280 pt，放得下约 22 个字）：导入了哪几类、带没带密钥，再说最要紧的一件事——
  /// 便签没导入（这次用不了；这时「便签」不算进导入了的类别）、便签并进来了但没存上盘（这时不报「新增几条」），
  /// 没有的话是按新上限清掉的历史，再没有是新增的片段 / 收藏 / 生词 / 便签。类别的名字连后面的话一共不超过 22 个字
  /// 才列名字，否则说几类
  static func summary(
    _ sections: [SettingsArchive.Section], outcome: SettingsArchive.Outcome, pruned: Int
  ) -> String {
    let sections = outcome.notesSkipped ? sections.filter { $0 != .notes } : sections
    // 一类都没导进去（只勾了便签）：标题已经是「没有导入」，这里说为什么
    guard !sections.isEmpty else {
      return outcome.notesSkipped ? String(localized: "便签这次用不了") : ""
    }
    var tail = outcome.secrets > 0 ? String(localized: "，含密钥") : ""
    let added = outcome.clipsAdded + outcome.wordsAdded + outcome.notesAdded
    if outcome.notesSkipped {
      tail += String(localized: "，便签没导入")
    } else if outcome.notesUnsaved {
      tail += String(localized: "，便签没存上")
    } else if pruned > 0 {
      tail += String(localized: "，清理了 \(pruned) 条历史")
    } else if added > 0 {
      tail += String(localized: "，新增 \(added) 条")
    }
    let names = sections.map(\.title).joinedAsList()
    // 岛上一行放得下的字数：中文约 22 个字，英文字窄、约 40 个字母
    let room = InterfaceLanguage.isEnglish ? 40 : 22
    return (names.count + tail.count <= room ? names : String(localized: "\(sections.count) 类"))
      + tail
  }
}

/// 「另存一份到」：每天那份多存一份到用户选的文件夹（云盘、移动硬盘——本机那份防不住硬盘坏和换电脑）。没选时只有「选择…」；
/// 选了显示它在访达里的名字（悬停看完整路径）+「不再另存」（已经存过去的文件不动）+「更改…」；没存成的原因橙字写在说明下面。
/// **这一行不去碰那个文件夹**（它可能在卡住的网络盘上，在主线程上问一句名字、要一个图标就能把设置窗卡住）：名字是选的那一刻
/// 取了存下的，图标用符号——所以和截图页「快速保存到」那一行（文件夹在本机，现问现取）长得不完全一样
private struct BackupFolderRow: View {
  /// 选好之后现在就存一份过去：行不行当场看得到（没存成就是下面的橙字）
  let chosen: () -> Void
  @AppStorage(Prefs.settingsBackupFolder) private var path: String?
  @AppStorage(Prefs.settingsBackupFolderName) private var name: String?
  @AppStorage(Prefs.settingsBackupFolderProblem) private var problem: String?
  /// 这台电脑的编号（那边的文件名末尾带它）：第一次往另选的文件夹存时才生成，之前是 nil
  @AppStorage(Prefs.settingsBackupID) private var installID: String?

  var body: some View {
    LabeledContent {
      HStack(spacing: 8) {
        InfoButton(info, about: "另存一份到")
        if let path {
          Label(name ?? (path as NSString).lastPathComponent, systemImage: "folder")
            .lineLimit(1)
            .truncationMode(.middle)
            .foregroundStyle(.secondary)
            .help((path as NSString).abbreviatingWithTildeInPath)
          Button("不再另存") { pick(nil) }
            .buttonStyle(.plain)
            .foregroundStyle(Style.brandInk)
            .pointerStyle(.link)
            .help("已经存过去的文件不会删")
        }
        Button(path == nil ? "选择…" : "更改…", action: choose)
      }
    } label: {
      Text("另存一份到")
      Text(plain: subtitle)
      if let problem {
        Text("今天那份没存过去：\(problem)").foregroundStyle(Color(nsColor: .systemOrange))
      }
    }
  }

  /// 说明：没选时说为什么要选；选了说存过去的文件长什么样。两种都说清文件不加密（多半是云盘，会同步上去）
  /// 一句副标题：「文件不加密」就是那句必须先知道的（页脚只留三种的例外，写在副标题里）
  private var subtitle: LocalizedStringResource {
    guard path != nil else { return "再存一份到别处，文件不加密" }
    return "每天那份也存到这里，文件不加密"
  }

  /// 行尾 ⓘ
  private var info: LocalizedStringResource {
    guard path != nil else {
      return "再选一个文件夹（比如 iCloud 云盘里的），每天那份也存过去，硬盘坏了、换电脑时还在。片段、收藏、生词和便签原样写在里面。"
    }
    guard let installID else { return "片段、收藏、生词和便签原样写在里面。" }
    return "文件名末尾的 \(installID) 是这台 Mac 的编号，几台 Mac 可以共用一个文件夹。片段、收藏、生词和便签原样写在里面。"
  }

  /// 换文件夹（nil = 不再另存）：名字跟着换，上次没存成的原因说的是原来那个文件夹，收掉
  private func pick(_ url: URL?) {
    // 刚在面板里选的，这时候问名字不会卡
    name = url.map { FileManager.default.displayName(atPath: $0.path) }
    problem = nil
    path = url?.path
  }

  private func choose() {
    let panel = NSOpenPanel()
    panel.canChooseDirectories = true
    panel.canChooseFiles = false
    panel.canCreateDirectories = true
    if let path { panel.directoryURL = URL(filePath: path, directoryHint: .isDirectory) }
    panel.message = String(localized: "选一个文件夹，每天的自动备份也会存一份到这里")
    panel.prompt = String(localized: "选取")
    panel.begin { response in
      guard response == .OK, let url = panel.url else { return }
      pick(url)
      chosen()
    }
  }
}

/// 导出、导入两张表单（和 设置 › 通用「同步」的「连接服务器」，SyncServerForm）共用的骨架：页头（40 pt 色块 + 标题 + 一句说明）、
/// 内容、底栏「取消」+ 主按钮（↩；Esc = 取消）
struct TransferForm<Content: View>: View {
  let symbol: String
  let title: LocalizedStringResource
  let detail: LocalizedStringResource
  let action: LocalizedStringResource
  let canAct: Bool
  let act: () -> Void
  @ViewBuilder let content: Content
  @Environment(\.dismiss) private var dismiss

  var body: some View {
    VStack(alignment: .leading, spacing: 0) {
      HStack(spacing: 12) {
        KindTile(symbol: symbol, color: Style.Family.general, size: 40)
        VStack(alignment: .leading, spacing: 2) {
          Text(plain: title).font(.title2.weight(.semibold))
          Text(plain: detail).font(.callout).foregroundStyle(.secondary)
            .fixedSize(horizontal: false, vertical: true)
        }
        Spacer(minLength: 0)
      }
      .accessibilityElement(children: .combine)
      .padding(.horizontal, 20)
      .padding(.top, 18)
      .padding(.bottom, 14)
      VStack(alignment: .leading, spacing: 12) { content }
        .padding(.horizontal, 20)
        .padding(.vertical, 16)
        .frame(maxWidth: .infinity, alignment: .leading)
        .overlay(alignment: .top) { Hairline() }
      HStack(spacing: 10) {
        Spacer()
        Button("取消") { dismiss() }
          .keyboardShortcut(.cancelAction)
        Button(action, action: act)
          .buttonStyle(BrandButtonStyle())
          .keyboardShortcut(.defaultAction)
          .disabled(!canAct)
      }
      .padding(.horizontal, 20)
      .frame(height: 52)
      .overlay(alignment: .top) { Hairline() }
    }
    .frame(width: 460)
    .fixedSize(horizontal: false, vertical: true)
  }
}

/// 勾选框 ↔ 选中的类别
private func isSelected(
  _ section: SettingsArchive.Section, in sections: Binding<Set<SettingsArchive.Section>>
) -> Binding<Bool> {
  Binding {
    sections.wrappedValue.contains(section)
  } set: { isOn in
    if isOn {
      sections.wrappedValue.insert(section)
    } else {
      sections.wrappedValue.remove(section)
    }
  }
}

/// 勾选框的两行标签：名字 + 一句说明
private struct TransferLabel: View {
  let title: LocalizedStringResource
  let detail: String
  /// 勾选框的宽度 + 间距：密码框和标签的文字左对齐
  static let indent: CGFloat = 20

  var body: some View {
    VStack(alignment: .leading, spacing: 1) {
      Text(plain: title)
      Text(detail).font(.caption).foregroundStyle(.secondary)
        .fixedSize(horizontal: false, vertical: true)
    }
  }
}
