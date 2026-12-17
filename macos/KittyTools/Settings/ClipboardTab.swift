// 设置 › 剪贴板（2026-11-18 设置改版 S4）：外面是常用的——保留普通历史（一行按时间，体检 A4）与普通图片占用；怎么粘贴（单击直接
// 粘贴、默认纯文本）；隐私（敏感文本、自动清空（退出 / 锁屏两个开关合成一个选单，S6）、立即清空）；不记录的 App（按 bundle ID
// 精确匹配，体检 A11）。面板位置、透镜、图片行、链接预览在第一组、页头预览的底下（2026-12-10 手测反馈：原来在「高级…」里，
// 表单盖着预览、换了看不见；表单里自带的示意图又占了表单一半多）——预览画的就是这四样。「高级…」：面板大小、图片里的文字。
// 片段展开的两节 2026-12-05 跟着片段挪到 设置 › 片段（SnippetsTab）。
// 「设置的演示」第 2 批（2026-12-17，ClipboardDemos.swift）：页头那块舞台停在别的行上时换成那一行的画面（时间轴、容量条、名单、
// 单击粘贴、纯文本、敏感文本），「高级…」的面板大小、识别文字在 ⓘ 里演。
// 上限类设置改了立即生效（执行一次清理）；会删掉东西时先问（第四轮体检 E4，取消就不改）。控件分工（Whisker §6）：
// > 5 项弹出菜单、3–5 项单选（选项字长、英文横排放不下的用弹出菜单）。排除的 App 跟着偏好走：同步 / 导入换了列表，开着的
// 页面跟上，改的时候也从偏好现读（E19）。
import SwiftUI
import UniformTypeIdentifiers

struct ClipboardTab: View {
  @Environment(SettingsPageSession.self) private var session: SettingsPageSession?
  let store: ClipboardStore
  /// 截图自检直接画「高级…」表单（sheet 画不进屏外截图）
  var drawsAdvanced = false
  @AppStorage(Prefs.clipboardRetentionDays) private var retentionDays = 7
  @AppStorage(Prefs.clipboardImageBudgetMB) private var imageBudgetMB = 512
  @AppStorage(Prefs.clipboardShowPreview) private var showPreview = true
  @AppStorage(Prefs.clipboardImageRows) private var imageRows = true
  @AppStorage(Prefs.clipboardLinkPreview) private var linkPreview = true
  @AppStorage(Prefs.clipboardPasteOnClick) private var pasteOnClick = false
  @AppStorage(Prefs.clipboardPanelPosition) private var panelPosition = "top"
  @AppStorage(Prefs.clipboardStyle) private var panelStyle = "list"
  @AppStorage(Prefs.clipboardListTabs) private var listTabs = false
  @AppStorage(Prefs.clipboardPastePlain) private var pastePlain = false
  @AppStorage(Prefs.clipboardImageOCR) private var imageOCR = true
  @AppStorage(Prefs.clipboardBlockSensitive) private var blockSensitive = true
  @AppStorage(Prefs.clipboardClearOnQuit) private var clearOnQuit = false
  @AppStorage(Prefs.clipboardClearOnLock) private var clearOnLock = false
  /// 排除的 App（显示用的一份；偏好变了跟着换，改的时候从偏好现读，见 changeExcluded）
  @State private var excluded = Self.storedExcluded
  @State private var excludedSelection: String?
  @State private var confirmClear = false
  /// 改短保留天数 / 改小图片占用会删掉东西：先问，确认了才改（E4）
  @State private var limitChange: LimitChange?
  /// 确认框收起后让两个选项重建一次：取消时值没改，但弹出菜单可能已经停在点的那一项上
  @State private var limitPickers = 0
  @State private var previewFocus = PreviewFocus()
  @Environment(Island.self) private var island: Island?

  var body: some View {
    // 实时预览钉在页头下面（2026-12-09 设置焕新 A2）：照现在的位置、透镜、图片行画面板
    VStack(spacing: 0) {
      PreviewStage(still: .clipboardPanel).pinned().gatedPreview(by: .clipboard)
      form
    }
    .environment(previewFocus)
    .advancedSheet(.clipboard, inline: drawsAdvanced) { advanced }
  }

  private var form: some View {
    // 关着时（Feature）变灰的是「怎么记、面板怎么样」；保留多久、退出 / 锁屏清空、立即清空这些管已有数据的照常能改
    Form {
      Section {
        // 改这一族的快捷键：跳到快捷键页那一节（产品体检 B5）；关着时快捷键页没有这一节
        HotKeysLink(feature: .clipboard).gated(by: .clipboard)
        // 面板样式（issue #88）：列表 / 屏幕底部一排卡片；选卡片时只管列表的几行（位置、原地展开、列表里的图片）变灰
        PanelStyleRow(title: "面板样式", style: $panelStyle)
          .previews(.clipboardPanel)
          .gated(by: .clipboard)
          .settingsAnchor(.clipboardStyle)
        // 页头预览画的就是这四样：放在它底下，换的时候看得见面板挪过去、变样子，停在哪一行上都演面板弹出来
        Group {
          PanelPositionRow(
            title: "面板位置", info: "屏幕上方是鼠标所在屏幕的上方正中，跟随鼠标是光标旁边，上次位置是上次拖到的地方。",
            position: $panelPosition
          )
          .disabled(panelStyle == "cards")
          .previews(.clipboardPanel)
          .settingsAnchor(.clipboardPanelPosition)
          // 收藏做成看得见、点得到的按钮（2026-12-16 用户要的，又要默认不变）：卡片样式的顶栏一直有这一排
          SettingRow(
            title: "搜索框右边显示收藏和收藏夹", subtitle: "点一下切换，不用按 Tab 筛选",
            info:
              "一排是全部、收藏、各个收藏夹和片段，放不下的收进「更多」；⇧Tab、⌘← ⌘→ 也能换。关着时收藏和收藏夹照旧按 Tab 筛选，⇧Tab 在全部、收藏、片段之间换。卡片样式的顶栏一直有这一排。"
          ) {
            Toggle("搜索框右边显示收藏和收藏夹", isOn: $listTabs)
              .toggleStyle(.accentSwitch)
          }
          .disabled(panelStyle == "cards")
          // 停在这一行：开着演点星星、点文件夹，关着演按 Tab 轮着筛（「设置的演示」第 2 批）
          .previews(.clipboard(.listTabs))
          .settingsAnchor(.clipboardListTabs)
          SettingRow(
            title: "选中时原地展开预览", info: "关掉就是纯列表，一屏多露出几行。"
          ) {
            Toggle("选中时原地展开预览", isOn: $showPreview)
              .toggleStyle(.accentSwitch)
          }
          .disabled(panelStyle == "cards")
          .previews(.clipboardPanel)
          .settingsAnchor(.clipboardLens)
          SettingRow(
            title: "列表里直接显示图片", subtitle: "图片条目显示成一张小图，选中时原地放大",
            info: "关掉就和别的条目一样，行首一个小方块，一屏多露出几行。"
          ) {
            Toggle("列表里直接显示图片", isOn: $imageRows)
              .toggleStyle(.accentSwitch)
          }
          .disabled(panelStyle == "cards")
          .previews(.clipboardPanel)
          .settingsAnchor(.clipboardImageRows)
          SettingRow(
            title: "链接显示网页标题和图片", subtitle: "选中链接时联网读取", info: "本机、内网和带登录令牌的网址不读。"
          ) {
            Toggle("链接显示网页标题和图片", isOn: $linkPreview)
              .toggleStyle(.accentSwitch)
          }
          .previews(.clipboardPanel)
          .settingsAnchor(.clipboardLinkPreview)
        }
        .gated(by: .clipboard)
      }
      Section {
        SettingRow(title: "保留普通历史", info: "收藏和片段一直留着，不算在里面。") {
          Picker("保留普通历史", selection: limited(.days)) {
            ForEach(Prefs.clipboardRetentionChoices, id: \.self) {
              Text(Self.retentionTitle($0)).tag($0)
            }
          }
        }
        // 两个弹出菜单是同一节里挨着的兄弟：id 要各不相同，同一个值的话 SwiftUI 当成同一个视图、第二行画成第一行
        .id("days-\(limitPickers)")
        .previews(.clipboard(.retention))
        .settingsAnchor(.clipboardRetention)
        SettingRow(title: "图片最多占用", info: "只算普通历史里的图片，收藏的不算。") {
          Picker("图片最多占用", selection: limited(.imageMB)) {
            ForEach(Self.imageBudgetChoices, id: \.0) {
              Text($0.1).tag($0.0)
            }
          }
        }
        .id("imageMB-\(limitPickers)")
        .previews(.clipboard(.images))
        .settingsAnchor(.clipboardImageBudget)
        LabeledContent("图片当前占用", value: imageUsage)
          .previews(.clipboard(.images))
          .settingsAnchor(.clipboardImageUsage)
      } header: {
        Text("历史")
      }
      // 第一屏以下的晚一帧建（LaterSections）：默认大小的窗口里看得见的是页头预览、第一组和「历史」
      LaterSections {
        Section("粘贴") {
          SettingRow(
            title: "单击条目直接粘贴",
            info: "想先看内容用 ↑↓；⌘ 单击、⇧ 单击照常多选。"
          ) {
            Toggle("单击条目直接粘贴", isOn: $pasteOnClick)
              .toggleStyle(.accentSwitch)
          }
          .previews(.clipboard(.pasteOnClick))
          .settingsAnchor(.clipboardPasteOnClick)
          SettingRow(
            title: "默认粘贴为纯文本", subtitle: "↩ 粘贴纯文本，⌥↩ 保留格式", info: "文字的格式总是记下来。"
          ) {
            Toggle("默认粘贴为纯文本", isOn: $pastePlain)
              .toggleStyle(.accentSwitch)
          }
          .previews(.clipboard(.pastePlain))
          .settingsAnchor(.clipboardPastePlain)
        }
        .gated(by: .clipboard)
        Section("隐私") {
          Toggle("不记录疑似密钥和银行卡号", isOn: $blockSensitive)
            .gated(by: .clipboard)
            .previews(.clipboard(.sensitive))
            .settingsAnchor(.clipboardBlockSensitive)
          Picker(selection: autoClear) {
            ForEach(AutoClear.allCases, id: \.self) { Text(plain: $0.title).tag($0) }
          } label: {
            Text("自动清空普通历史")
            Text("收藏和片段不清")
          }
          .previews(.clipboard(.autoClear))
          .settingsAnchor(.clipboardAutoClear)
          DangerButton("立即清空普通历史…") { confirmClear = true }
            .previews(.clipboard(.clearNow))
            .settingsAnchor(.clipboardClearNow)
        }
      }
      LaterSections(2) {
        Section {
          excludedList
            .previews(.clipboard(.excluded))
        } header: {
          InfoHeader("不记录这些 App 里的复制", info: "密码管理器通常会自己标记「不要记录」，这里只是兜底。")
            .previews(.clipboard(.excluded))
            .settingsAnchor(.clipboardExcludedApps)
            .listEditing {
              ListEditBar(
                removeTitle: "移除所选的 App", canRemove: excludedSelection != nil,
                remove: removeSelected
              ) {
                Menu {
                  Menu("正在运行的 App") {
                    ForEach(AppListRow.runningApps, id: \.bundleID) { app in
                      Button(app.name) { add(app.bundleID) }.disabled(
                        excluded.contains(app.bundleID))
                    }
                  }
                  Button("选择 App…", action: chooseApps)
                } label: {
                  Image(systemName: "plus")
                }
                .menuStyle(.borderlessButton)
                .menuIndicator(.hidden)
                .help("添加 App")
              }
            }
        }
        .gated(by: .clipboard)
        Section {
        } footer: {
          AdvancedButton(page: .clipboard)
        }
      }
    }
    .formStyle(.grouped)
    .settingsScrollTarget()
    .buildsLaterSections(batches: 2)
    .onChange(of: imageOCR) {
      if session?.active != false { store.recognizePendingImages() }
    }
    // 同步、导入落下了新的排除列表：页面跟上（异步序列在主线程上接：偏好不一定是在主线程上改的）。
    // object 不填：UserDefaults 不是 Sendable，填 .standard 会报警告；别的偏好域发来的也只是多比一次
    .onSettingsDefaultsChange {
      let stored = Self.storedExcluded
      if stored != excluded { excluded = stored }
    }
    .confirmationDialog(
      limitChange.map(Self.title) ?? "", isPresented: confirmsLimit, titleVisibility: .visible,
      presenting: limitChange
    ) { change in
      Button("删除", role: .destructive) {
        set(change.field, change.value)
        pruned(store.enforceLimits())
      }
      Button("取消", role: .cancel) {}
    } message: { change in
      Text(Self.pruneWarning(items: change.items, images: change.images))
    }
    .confirmationDialog("清空所有普通历史？", isPresented: $confirmClear) {
      Button("清空", role: .destructive) {
        ClipboardPanelModel.announceCleared(store.clearOrdinary(), island: island)
      }
    } message: {
      Text("收藏和片段会保留")
    }
  }

  /// 「高级…」表单：面板大小、图片里的文字（透镜、图片行、链接预览、位置在页上，预览画的就是它们）
  @ViewBuilder private var advanced: some View {
    Section("面板") {
      PanelSizeRow(
        detail: "拖面板的边改大小", info: "拖左右两边改宽度，拖下边改最多显示几行。",
        widthKey: Prefs.clipboardPanelWidth,
        heightKey: Prefs.clipboardPanelRows, defaultWidth: Style.listPanelWidth,
        demo: AnyView(PanelSizeDemo(kind: .clipboard))
      )
      // 卡片样式横跨屏幕、高度固定，不看这里（issue #88）
      .disabled(panelStyle == "cards")
      .settingsAnchor(.clipboardPanelSize)
    }
    .gated(by: .clipboard)
    Section("内容") {
      // ⓘ 里演搜图里的字找到这张图（「设置的演示」第 2 批，D7）
      SettingRow(
        title: "识别图片中的文字，用于搜索", info: "图片进历史后在这台 Mac 上识别里面的文字，搜索时也搜它；不上传。"
      ) {
        Toggle("识别图片中的文字，用于搜索", isOn: $imageOCR)
          .toggleStyle(.accentSwitch)
      } demo: {
        ClipboardOCRDemo(on: imageOCR)
      }
      .settingsAnchor(.clipboardOCR)
    }
    .gated(by: .clipboard)
  }

  /// 「自动清空普通历史」（设置改版 S6：原来退出时、锁屏时两个开关）：读写的照旧是那两个键，只写变了的那个
  enum AutoClear: CaseIterable {
    case never, onQuit, onLock, both

    init(quit: Bool, lock: Bool) {
      self = quit ? (lock ? .both : .onQuit) : (lock ? .onLock : .never)
    }

    var quit: Bool { self == .onQuit || self == .both }
    var lock: Bool { self == .onLock || self == .both }

    var title: LocalizedStringResource {
      switch self {
      case .never: "从不"
      case .onQuit: "退出 App 时"
      case .onLock: "锁屏时"
      case .both: "退出或锁屏时"
      }
    }

    /// 从 old 换成这一项要写哪几个键（没变的不写：写进持久域的话，同步会当成本机刚改的发出去）
    func writes(from old: AutoClear) -> [(key: String, value: Bool)] {
      [(Prefs.clipboardClearOnQuit, quit, old.quit), (Prefs.clipboardClearOnLock, lock, old.lock)]
        .filter { $0.1 != $0.2 }.map { ($0.0, $0.1) }
    }
  }

  private var autoClear: Binding<AutoClear> {
    Binding {
      AutoClear(quit: clearOnQuit, lock: clearOnLock)
    } set: { choice in
      // 经 @AppStorage 写（截图自检给的临时偏好域也认）
      for write in choice.writes(from: AutoClear(quit: clearOnQuit, lock: clearOnLock)) {
        if write.key == Prefs.clipboardClearOnQuit {
          clearOnQuit = write.value
        } else {
          clearOnLock = write.value
        }
      }
    }
  }

  /// 「图片最多占用」的档位（MB → 名字；0 = 不限）。256 MB 是 issue #19 加的（2026-11-13，想少占点空间），
  /// 六项起换成弹出菜单（Whisker §6）
  static let imageBudgetChoices = [
    (256, "256 MB"), (512, "512 MB"), (1024, "1 GB"), (2048, "2 GB"), (5120, "5 GB"),
    (0, String(localized: "不限")),
  ]

  /// 两个上限：保留天数、图片占用（MB）
  private enum LimitField { case days, imageMB }

  /// 要改的那一项、新值和改了会删掉几条（其中几张图片）
  private struct LimitChange: Equatable {
    var field: LimitField
    var value: Int
    var items: Int
    var images: Int
  }

  private func limit(_ field: LimitField) -> Int {
    field == .days ? retentionDays : imageBudgetMB
  }

  /// 只写变了的那一项：没动的那项写进持久域的话，同步会把它当成本机刚改的发出去、盖掉另一台的设置
  private func set(_ field: LimitField, _ value: Int) {
    if field == .days { retentionDays = value } else { imageBudgetMB = value }
  }

  /// 两个上限选项的绑定：改到会删掉东西的那一档先不写偏好，记下来问（E4）；不会删的照旧直接生效。
  /// 和清理同一套条件干跑（ClipboardStore.pruneCount），收藏、片段、还能 ⌘Z 的不算
  private func limited(_ field: LimitField) -> Binding<Int> {
    Binding {
      limit(field)
    } set: { value in
      guard value != limit(field) else { return }
      let count = store.pruneCount(
        .init(
          days: field == .days ? value : retentionDays,
          imageMB: field == .imageMB ? value : imageBudgetMB))
      guard count.items > 0 else { return set(field, value) }
      limitChange = LimitChange(
        field: field, value: value, items: count.items, images: count.images)
    }
  }

  /// 确认框以任何方式收起（删除、取消、Esc）都让两个选项重建一次：取消时值没改，弹出菜单却可能停在点的那一项上
  private var confirmsLimit: Binding<Bool> {
    Binding {
      limitChange != nil
    } set: {
      guard !$0 else { return }
      limitChange = nil
      limitPickers += 1
    }
  }

  /// 确认框的标题：「保留普通历史改成「1 天」？」「图片最多占用改成「512 MB」？」
  private static func title(_ change: LimitChange) -> String {
    switch change.field {
    case .days: String(localized: "保留普通历史改成「\(retentionTitle(change.value))」？")
    case .imageMB:
      String(
        localized:
          "图片最多占用改成「\(imageBudgetChoices.first { $0.0 == change.value }?.1 ?? "\(change.value) MB")」？"
      )
    }
  }

  /// 改上限前的确认里那句：会删掉几条普通历史（其中几张图片），收藏和片段不受影响
  static func pruneWarning(items: Int, images: Int) -> String {
    switch images {
    case 0: String(localized: "会删掉 \(items) 条普通历史，收藏和片段不受影响。")
    case items: String(localized: "会删掉 \(images) 张普通历史里的图片，收藏和片段不受影响。")
    default: String(localized: "会删掉 \(items) 条普通历史（其中 \(images) 张图片），收藏和片段不受影响。")
    }
  }

  /// 「保留普通历史」的档位名：1 天 / 1 周 / 1 个月 / 3 个月 / 1 年 / 永久
  static func retentionTitle(_ days: Int) -> String {
    switch days {
    case 0: String(localized: "永久")
    case 7: String(localized: "1 周")
    case 30: String(localized: "1 个月")
    case 90: String(localized: "3 个月")
    case 365: String(localized: "1 年")
    default: String(localized: "\(days) 天")
    }
  }

  /// 上限改小、当场删掉的条目在设置页上看不出来：用刘海说一声
  private func pruned(_ count: Int) {
    guard count > 0 else { return }
    island?.show(
      "已按新上限清理 \(count) 条", detail: "收藏和片段不受影响", tone: .info, symbol: "trash.circle.fill")
  }

  /// 「普通 X · 留下的 Y」：只有普通的算进「图片最多占用」（体检 B2）
  private var imageUsage: String {
    let usage = store.imageUsage
    let ordinary = usage.ordinary.formatted(.byteCount(style: .file))
    return String(
      localized: "普通 \(ordinary) · 留下的 \(usage.retained.formatted(.byteCount(style: .file)))")
  }

  // MARK: 排除的 App

  /// App 列表（图标 + 名字），不排序；选中后「−」或 ⌫ 移除
  private var excludedList: some View {
    List(selection: $excludedSelection) {
      if excluded.isEmpty {
        Text("没有排除的 App").foregroundStyle(.secondary)
      }
      ForEach(excluded, id: \.self) { AppListRow(bundleID: $0).tag($0) }
    }
    .listStyle(.plain)
    .scrollContentBackground(.hidden)
    .orderedListFrame(rows: excluded.count)
    .onDeleteCommand(perform: removeSelected)
  }

  private static var storedExcluded: [String] {
    UserDefaults.standard.stringArray(forKey: Prefs.clipboardExcludedBundleIDs) ?? []
  }

  /// 改排除列表：从偏好现读再改、写回（页面上那份可能还没跟上同步刚落下的，拿它整张写回会盖掉另一台加的 App，E19）
  private func changeExcluded(_ change: (inout [String]) -> Void) {
    var list = Self.storedExcluded
    change(&list)
    UserDefaults.standard.set(list, forKey: Prefs.clipboardExcludedBundleIDs)
    excluded = list
  }

  private func add(_ bundleID: String) {
    changeExcluded { list in
      if !list.contains(bundleID) { list.append(bundleID) }
    }
  }

  private func removeSelected() {
    guard let id = excludedSelection else { return }
    changeExcluded { $0.removeAll { $0 == id } }
    excludedSelection = nil
  }

  /// 从「应用程序」里选（可多选），按 App 包的 bundle ID 加进来
  private func chooseApps() {
    AppListRow.chooseApps(prompt: "不记录", message: "选择的 App 里复制的内容不进剪贴板历史").forEach(add)
  }
}

/// App 列表的一行（剪贴板的排除列表、访达右键的「用 App 打开」、快捷键的停用名单）：16 pt App 图标 + 名字；本机找不到这个 App 时显示 bundle ID（secondary）
struct AppListRow: View {
  let bundleID: String

  var body: some View {
    let name = AppIcons.name(for: bundleID)
    HStack(spacing: 8) {
      if let icon = AppIcons.icon(for: bundleID) {
        Image(nsImage: icon).resizable().frame(width: 16, height: 16)
      } else {
        Image(systemName: "app.dashed").foregroundStyle(.tertiary).frame(width: 16)
      }
      Text(name ?? bundleID)
        .foregroundStyle(name == nil ? .secondary : .primary)
        .lineLimit(1)
        .truncationMode(.middle)
      Spacer(minLength: 0)
    }
    .frame(height: OrderedList.rowHeight - 8)
    .help(bundleID)
    .accessibilityElement(children: .combine)
  }

  /// 正在运行的普通 App（有程序坞图标的），按名称排序（三张 App 列表的「＋」菜单共用）
  nonisolated static var runningApps: [(bundleID: String, name: String)] {
    NSWorkspace.shared.runningApplications
      .filter { $0.activationPolicy == .regular && $0 != .current }
      .compactMap { app in app.bundleIdentifier.map { ($0, app.localizedName ?? $0) } }
      .sorted { $0.name.localizedStandardCompare($1.name) == .orderedAscending }
  }

  /// 从「应用程序」里选（可多选），返回选中的 App 包的 bundle ID
  static func chooseApps(prompt: LocalizedStringResource, message: LocalizedStringResource)
    -> [String]
  {
    let panel = NSOpenPanel()
    panel.directoryURL = URL(filePath: "/Applications")
    panel.allowedContentTypes = [.applicationBundle]
    panel.allowsMultipleSelection = true
    panel.prompt = String(localized: prompt)
    panel.message = String(localized: message)
    guard panel.runModal() == .OK else { return [] }
    return panel.urls.compactMap { Bundle(url: $0)?.bundleIdentifier }
  }
}

/// 卡片样式的示意（设置页钉着的预览，issue #88）：顶栏（搜索框 + 粉色的「全部」）+ 一排带色带的小卡，第一张选中
struct ClipShelfSketch: View {
  static let height: CGFloat = 40

  var body: some View {
    let panel = RoundedRectangle(cornerRadius: 6, style: .continuous)
    VStack(spacing: 3) {
      HStack(spacing: 3) {
        Capsule().fill(.primary.opacity(0.12)).frame(width: 34, height: 5)
        Capsule().fill(Style.brand.opacity(0.35)).frame(width: 10, height: 5)
        Capsule().fill(.primary.opacity(0.08)).frame(width: 10, height: 5)
      }
      .frame(maxWidth: .infinity)
      GeometryReader { proxy in
        HStack(spacing: 3) {
          ForEach(0..<Int(proxy.size.width / 21), id: \.self) { index in
            VStack(spacing: 0) {
              Self.bands[index % Self.bands.count].opacity(0.7).frame(height: 5)
              // 纸同真的卡（文本底色）：深色里是深的
              Color(nsColor: .textBackgroundColor)
            }
            .frame(width: 18)
            .clipShape(RoundedRectangle(cornerRadius: 2, style: .continuous))
            .overlay(RoundedRectangle(cornerRadius: 2, style: .continuous).hairlineBorder())
            .overlay {
              if index == 0 {
                RoundedRectangle(cornerRadius: 3, style: .continuous)
                  .strokeBorder(Style.brand, lineWidth: 1).padding(-1.5)
              }
            }
          }
        }
      }
    }
    .padding(.horizontal, 5)
    .padding(.vertical, 4)
    .background(.background, in: panel)
    .overlay(panel.hairlineBorder())
    .shadow(color: .black.opacity(0.08), radius: 6, y: 2)
    .accessibilityHidden(true)
  }

  /// 几张卡的色带（来源 App 的颜色，示意；同「面板样式」的缩略图）
  private static let bands: [Color] = [.blue, .green, .orange, .purple, .teal, .pink]
}

/// 剪贴板面板的示意图（实时预览，Sleeve 式）：单列 + 一块透镜 + 底栏，跟着「选中时原地展开预览」「链接显示网页标题和图片」变——
/// 关掉透镜时选中行只是一条中性高亮（纯列表，多露出几行）；透镜里的链接有没有头图。只是线框，不画真内容
/// 剪贴板面板的示意（「高级…」里跟着开关变；设置里的悬停预览也拿它演「挤压弹开」）
struct ClipboardPanelSketch: View {
  let showsLens: Bool
  let showsLinkPreview: Bool
  /// 列表里直接显示图片：图片那一行画成一张小图（设置页钉着的预览用）
  var showsImageRow = false
  /// 搜索框右边显示收藏和收藏夹：右边一排三个小标签，第一个亮着（设置页钉着的预览用）
  var showsTabs = false
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  var body: some View {
    let panel = RoundedRectangle(cornerRadius: 12, style: .continuous)
    VStack(spacing: 0) {
      // 搜索线：放大镜 + 一枚粉色筛选标签 + 占位
      HStack(spacing: 5) {
        Image(systemName: "magnifyingglass").font(.system(size: 9, weight: .semibold))
          .foregroundStyle(.tertiary)
        Capsule().fill(Style.brand.opacity(0.22)).frame(width: 22, height: 8)
        Capsule().fill(.primary.opacity(0.12)).frame(width: 70, height: 5)
        Spacer()
        if showsTabs {
          HStack(spacing: 4) {
            ForEach(["tray.full.fill", "star.fill", "folder.fill"], id: \.self) { symbol in
              let on = symbol == "tray.full.fill"
              Image(systemName: symbol).font(.system(size: 8, weight: .bold))
                .foregroundStyle(on ? AnyShapeStyle(Style.brandInk) : AnyShapeStyle(.secondary))
                .frame(width: 22, height: 13)
                .background(on ? Style.brand.opacity(0.24) : .primary.opacity(0.07), in: Capsule())
            }
          }
          .transition(.opacity)
        }
      }
      .padding(.horizontal, 10)
      .frame(height: 22)
      Hairline()
      VStack(spacing: 0) {
        row(tile: .primary.opacity(0.14))
        lens
        row(tile: .primary.opacity(0.14))
        if showsImageRow {
          imageRow
        } else {
          row(tile: Style.Family.clipboard.opacity(0.5))
        }
        if !showsLens { row(tile: .primary.opacity(0.14)) }
        Spacer(minLength: 0)
      }
      .padding(4)
      Hairline()
      // 底栏：条数 ｜ 粘贴 [↩] · 操作 ⌘K
      HStack(spacing: 4) {
        Capsule().fill(.primary.opacity(0.12)).frame(width: 22, height: 4)
        Spacer()
        Capsule().fill(.primary.opacity(0.16)).frame(width: 14, height: 4)
        RoundedRectangle(cornerRadius: 2, style: .continuous).fill(Style.brand)
          .frame(width: 9, height: 8)
        Capsule().fill(.primary.opacity(0.16)).frame(width: 18, height: 4)
      }
      .padding(.horizontal, 8)
      .frame(height: 14)
    }
    .frame(width: 240, height: showsImageRow ? 146 : 136)
    .background(.background, in: panel)
    .overlay(panel.hairlineBorder())
    .clipShape(panel)
    .shadow(color: .black.opacity(0.08), radius: 6, y: 2)
    // 减弱动态效果：直接变（不展开、不缩放）
    .animation(reduceMotion ? nil : Style.Motion.settle.animation(), value: showsLens)
    .animation(reduceMotion ? nil : Style.Motion.settle.animation(), value: showsLinkPreview)
    .animation(reduceMotion ? nil : Style.Motion.settle.animation(), value: showsImageRow)
    .animation(reduceMotion ? nil : Style.Motion.settle.animation(), value: showsTabs)
    .padding(.vertical, 6)
    .accessibilityHidden(true)
  }

  private func row(tile: some ShapeStyle) -> some View {
    HStack(spacing: 5) {
      RoundedRectangle(cornerRadius: 2.5, style: .continuous).fill(tile).frame(width: 9, height: 9)
      Capsule().fill(.primary.opacity(0.12)).frame(width: 110, height: 4)
      Spacer()
      Capsule().fill(.primary.opacity(0.08)).frame(width: 26, height: 3)
    }
    .padding(.horizontal, 5)
    .frame(height: 14)
  }

  /// 列表里直接显示的图片：一张横着的小图占一行半
  private var imageRow: some View {
    HStack {
      RoundedRectangle(cornerRadius: 3, style: .continuous)
        .fill(
          LinearGradient(
            colors: [Style.Family.clipboard.opacity(0.55), Style.Family.screenshot.opacity(0.4)],
            startPoint: .topLeading, endPoint: .bottomTrailing)
        )
        .frame(width: 64, height: 20)
      Spacer()
    }
    .padding(.horizontal, 5)
    .frame(height: 24)
  }

  /// 选中行：一块中性高亮；开着透镜时在原地展开成链接预览（头图 + 标题）+ 元信息
  private var lens: some View {
    VStack(alignment: .leading, spacing: 4) {
      row(tile: Style.Family.url.opacity(0.7))
      if showsLens {
        HStack(alignment: .top, spacing: 5) {
          if showsLinkPreview {
            RoundedRectangle(cornerRadius: 2.5, style: .continuous)
              .fill(
                LinearGradient(
                  colors: [Style.Family.url.opacity(0.5), Style.Family.search.opacity(0.35)],
                  startPoint: .topLeading, endPoint: .bottomTrailing)
              )
              .frame(width: 40, height: 23)
              .transition(.opacity)
          }
          VStack(alignment: .leading, spacing: 4) {
            Capsule().fill(.primary.opacity(0.22)).frame(width: 80, height: 5)
            Capsule().fill(.primary.opacity(0.12)).frame(width: 60, height: 4)
          }
        }
        .padding(.leading, 19)
        .transition(.opacity)
        Capsule().fill(.primary.opacity(0.08)).frame(width: 70, height: 3)
          .padding(.leading, 19)
          .padding(.bottom, 4)
          .transition(.opacity)
      }
    }
    .background(Style.selectedFill, in: .rect(cornerRadius: 4, style: .continuous))
  }
}
