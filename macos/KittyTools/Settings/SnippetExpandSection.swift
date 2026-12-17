// 设置 › 片段里片段展开的两节（2026-11-22 拍板页 https://claude.ai/artifact/PNApPJNxAgNG36JcSC1q1B；11-24 用户「没必要做成插件，
// 直接在剪贴板历史里加」：原来的插件页拆成这两节放进剪贴板页，PLAN §10「片段展开」；2026-12-05 片段成了单独的功能，两节跟着
// 挪到 设置 › 片段，SnippetsTab）。行为在 SnippetExpand/。
// - SnippetExpandSection（外面，「启用片段」下面）：开关「打关键词展开片段」（默认开：没有片段设关键词时根本不听键盘；ⓘ 说清只在
//   内存里留最近十几个字）；开着时设了关键词的片段一行一条（关键词等宽字 + 片段的叫法，只读，关键词在剪贴板面板里设）；没有
//   辅助功能授权时一行「去授权」；页脚橙字说这会儿为什么不展开（授权有却听不到键盘、有关键词重复、有 App 开着安全输入）。
//   产品体检 B4（2026-11-27）：最后一行「新建片段…」，点一行片段也能编辑——都是打开剪贴板面板、切到片段、弹出面板里现成的
//   编辑框（AppDelegate.editSnippet），不在设置窗里另写一个编辑器。「新建片段…」不跟着展开开关藏（2026-12-05：这一页就是片段的）
//   最上面一块演示（2026-12-09，SnippetExpandDemo）：滚到看得见时演一遍打关键词展开，停在开关那一行上一直演，拨开关演一遍。
// - SnippetExcludedSection（「高级…」里）：「在这些 App 里不展开片段」——同「不记录」那张名单的样子（AppListRow、「＋ −」、⌫ 删除），
//   默认是那几个密码管理器；改的时候从偏好现读（同 E19）

import SwiftUI

struct SnippetExpandSection: View {
  let store: ClipboardStore
  /// 截图自检传 nil（不建拦截）
  var expander: SnippetExpander?
  /// 新建（nil）/ 编辑一条片段：AppDelegate 打开剪贴板面板里的编辑框（B4）；截图自检不接
  var editSnippet: (UUID?) -> Void = { _ in }
  /// 截图自检传固定的；正常是 nil = 现读
  private let fixedTrusted: Bool?
  private let fixedSecure: HotKeyCenter.SecureInputBlock??

  @AppStorage(Prefs.clipboardSnippetExpand) private var expands = true
  /// 「新」（WhatsNew）：截图自检里没有设置窗的导航，就不挂
  @Environment(SettingsNavigation.self) private var navigation: SettingsNavigation?
  @State private var trusted = Permissions.isAccessibilityTrusted
  /// 开着的安全输入（没开 nil）：出现时、设置窗当 key 时现读
  @State private var secure: HotKeyCenter.SecureInputBlock?
  /// 最上面那块演示
  @State private var demo = SnippetExpandDemoFocus()

  init(
    store: ClipboardStore, expander: SnippetExpander? = nil,
    editSnippet: @escaping (UUID?) -> Void = { _ in }, trusted: Bool? = nil,
    secure: HotKeyCenter.SecureInputBlock?? = nil
  ) {
    self.store = store
    self.expander = expander
    self.editSnippet = editSnippet
    fixedTrusted = trusted
    fixedSecure = secure
  }

  /// 「新」挂在哪一行、拨过算看过（WhatsNew.Entry 的 section 就是这一行的标题）
  static let title: LocalizedStringResource = "打关键词展开片段"

  var body: some View {
    let items = keyworded
    let duplicates = SnippetKeyword.duplicates(items.compactMap(\.keyword))
    let isTrusted = fixedTrusted ?? trusted
    Section {
      // 滚到看得见时先演一遍
      SnippetExpandDemo()
        .onAppear { demo.play([.expand]) }
      SettingRow(
        title: Self.title, subtitle: "在任何 App 里打出片段的关键词，换成片段的内容",
        info:
          "关键词在面板里设：新建片段时填上，已有的片段在 ⌘K 里选「关键词…」。打完关键词的最后一个字就展开，前面紧挨着字母或数字时不展开；密码框里、输入法正在打拼音时不展开。只在内存里留最近打的十几个字用来比对，不存盘、不上传、不写进日志；没有片段设关键词时完全不听键盘。",
        isNew: navigation.map { WhatsNew.marks(section: Self.title, of: .snippets, in: $0.fresh) }
          ?? false
      ) {
        Toggle(Self.title, isOn: $expands.revealsRows)
          .toggleStyle(.accentSwitch)
      }
      .demoHover(SnippetExpandDemoScene.expand)
      .settingsAnchor(.snippetsExpand)
      .onChange(of: expands) {
        WhatsNew.touch(section: Self.title, of: .snippets)
        demo.changed(.expand)
      }
      if expands {
        if !isTrusted {
          LabeledContent {
            // 问过一次之后系统不再弹框：照 grant 打开系统设置（第七轮体检 U1，同第五轮 U11）
            Button("去授权") { Permissions.grant(.accessibility) }
          } label: {
            Text("没有辅助功能授权")
            Text("给了才能认出打的关键词、换成片段")
          }
        }
        // 点一行：在剪贴板面板里编辑这条（不是推进设置里的页，所以不画 ›）
        ForEach(items) { item in
          Button {
            editSnippet(item.id)
          } label: {
            LabeledContent {
              HStack(spacing: 6) {
                if duplicates.contains(item.keyword ?? "") {
                  // 「重复」在提醒里是 Repeat：显式 key
                  Text(String(localized: "snippetExpand.duplicate", defaultValue: "重复"))
                    .foregroundStyle(Color(nsColor: .systemOrange))
                }
                Text(verbatim: SnippetKeyword.title(note: item.note, text: item.text))
                  .lineLimit(1)
                  .truncationMode(.tail)
                  .foregroundStyle(.secondary)
              }
            } label: {
              Text(verbatim: item.keyword ?? "")
                .font(.body.monospaced())
            }
            .contentShape(.rect)
          }
          .buttonStyle(.plain)
          .help("在面板里编辑")
        }
      }
      LabeledContent {
        Button("新建片段…") { editSnippet(nil) }
      } label: {
        if expands, items.isEmpty { Text("还没有片段设关键词").foregroundStyle(.secondary) }
      }
    } header: {
      // 「关键词」在输入框上是单数（Keyword）：节标题显式 key 分开
      Text(
        LocalizedStringResource("snippets.keywords", defaultValue: "关键词", comment: "设置 › 片段的节标题"))
    } footer: {
      if expands,
        let warning = Self.warning(
          secure: secure, duplicated: !duplicates.isEmpty,
          failed: isTrusted && expander?.status == .failed)
      {
        Text(verbatim: warning)
          .font(.caption)
          .foregroundStyle(Color(nsColor: .systemOrange))
          .frame(maxWidth: .infinity, alignment: .leading)
          .padding(.horizontal, 10)
      }
    }
    .environment(demo)
    .onAppear { refresh() }
    // 从系统设置授权回来、设置窗再当 key：刷新授权和安全输入；授权刚给了的话拦截这会儿接上
    .onSettingsBecameKey {
      refresh()
      expander?.refresh()
    }
  }

  private func refresh() {
    trusted = Permissions.isAccessibilityTrusted
    secure = fixedSecure ?? HotKeyCenter.SecureInputBlock.current()
  }

  /// 设了关键词的片段（关键词排序）
  private var keyworded: [ClipItem] {
    store.items.filter { $0.isSnippet && $0.keyword != nil }
      .sorted { ($0.keyword ?? "") < ($1.keyword ?? "") }
  }

  /// 页脚的橙字：授权有却听不到键盘、有关键词重复（同步来的、导入的可能撞上）、有 App 开着安全输入（纯函数，配单测）
  static func warning(
    secure: HotKeyCenter.SecureInputBlock?, duplicated: Bool = false, failed: Bool = false
  ) -> String? {
    var lines: [String] = []
    if failed {
      lines.append(
        String(
          localized: "授权显示给了，却听不到键盘：到 系统设置 › \(Permissions.privacyPane) › 辅助功能 里把它关掉再打开。"))
    }
    if duplicated {
      lines.append(String(localized: "有片段的关键词重复：打出来时用最近用过的那条。在面板里给其中一条换个关键词。"))
    }
    if let secure {
      lines.append(
        secure.holder.map {
          secure.likely
            ? String(localized: "多半是「\($0)」开着安全输入，这会儿哪里都不展开：\(secure.advice)。")
            : String(localized: "「\($0)」开着安全输入，这会儿哪里都不展开：\(secure.advice)。")
        } ?? String(localized: "有 App 开着安全输入，这会儿哪里都不展开：\(secure.advice)。"))
    }
    return lines.isEmpty ? nil : lines.joined(separator: "\n")
  }
}

/// 「高级…」里的「在这些 App 里不展开片段」
struct SnippetExcludedSection: View {
  @State private var selection: String?
  @State private var excluded = Self.stored

  var body: some View {
    Section {
      List(selection: $selection) {
        if excluded.isEmpty {
          Text("在所有 App 里都展开").foregroundStyle(.secondary)
        }
        ForEach(excluded, id: \.self) { AppListRow(bundleID: $0).tag($0) }
      }
      .listStyle(.plain)
      .scrollContentBackground(.hidden)
      .orderedListFrame(rows: excluded.count)
      .onDeleteCommand(perform: removeSelected)
    } header: {
      // ⓘ 里演普通 App 展开、名单里的 App 关键词原样留着（「设置的演示」第 2 批，D7）
      InfoHeader(
        "在这些 App 里不展开片段",
        info: "列表里的 App 在前台时，打关键词照原样留着。密码框不用放进来：输密码时系统不让任何程序看到按键。默认放着几个密码管理器。"
      ) {
        SnippetExcludedDemo()
      }
      .settingsAnchor(.snippetsExcluded)
      .listEditing {
        ListEditBar(removeTitle: "移除所选的 App", canRemove: selection != nil, remove: removeSelected) {
          Menu {
            Menu("正在运行的 App") {
              ForEach(AppListRow.runningApps, id: \.bundleID) { app in
                Button(app.name) { add(app.bundleID) }
                  .disabled(excluded.contains(app.bundleID))
              }
            }
            Button("选择 App…") {
              AppListRow.chooseApps(prompt: "不展开片段", message: "选择的 App 在前台时，打关键词不展开")
                .forEach(add)
            }
          } label: {
            Image(systemName: "plus")
          }
          .menuStyle(.borderlessButton)
          .menuIndicator(.hidden)
          .help("添加 App")
        }
      }
    }
    // 同步、导入落下了新的名单：页面跟上（偏好里是字符串数组，@AppStorage 存不了，自己读）
    .task {
      for await _ in NotificationCenter.default.notifications(
        named: UserDefaults.didChangeNotification)
      where Self.stored != excluded {
        excluded = Self.stored
      }
    }
  }

  private static var stored: [String] {
    UserDefaults.standard.stringArray(forKey: Prefs.clipboardSnippetExcluded) ?? []
  }

  /// 改名单都从偏好里现读的那份改（同剪贴板「不记录」，第四轮体检 E19）：页面上的这份可能还没跟上刚同步来的
  private func add(_ bundleID: String) {
    let stored = Self.stored
    guard !stored.contains(bundleID) else {
      excluded = stored
      return
    }
    save(stored + [bundleID])
  }

  private func removeSelected() {
    guard let selection else { return }
    save(Self.stored.filter { $0 != selection })
    self.selection = nil
  }

  private func save(_ list: [String]) {
    excluded = list
    UserDefaults.standard.set(list, forKey: Prefs.clipboardSnippetExcluded)
  }
}
