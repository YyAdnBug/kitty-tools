// 菜单栏收纳的面板（PLAN §10「菜单栏收纳」第 3 批）：收起的图标排在菜单栏下面的一块面板里，永远不会被刘海挡住。
// - 一组一组排：自己起的分组在前，然后「收起」「始终隐藏」（MenuBarSections.panelGroups）；一行 5 格，格子是真图标（截到过的，
//   MenuBarIcons）或 App 图标 + 名字 + 右上角的字母。
// - 点一格 = 它真的菜单（先放出那个 App、等画出来再按，MenuBarTidy.open）；右键 = 它的右键菜单；方向键挪、↩ / 空格打开、
//   按字母直达、Esc 收起。键盘在面板里一个不可见的 NSView 上收（同主界面 Home 的 KeyView）。
// - 面板是 Panel 皮肤的 OverlayPanel（mac-whisker），用时建、收起后放掉（TransientPanel），点外面收起。

import AppKit
import Carbon.HIToolbox
import SwiftUI

@MainActor @Observable final class MenuBarPanelModel {
  /// 面板里的一个图标
  struct Item: Identifiable, Equatable {
    /// 「bundle id#序号」（同 MenuBarIcons.key）
    let id: String
    let bundleID: String
    /// 这个 App 的第几个图标（从左到右）
    let index: Int
    let name: String
    var hint: Character?
  }

  struct Group: Identifiable, Equatable {
    let id: String
    let title: String
    let items: [Item]
  }

  var groups: [Group] = []
  var images: [String: CGImage] = [:]
  var selection: String?
  /// 点了一格（showMenu = 右键）
  @ObservationIgnored var onOpen: (Item, Bool) -> Void = { _, _ in }
  @ObservationIgnored var onSettings: () -> Void = {}

  /// 键盘挪选中、打开都按这个先后
  var flat: [Item] { groups.flatMap(\.items) }

  /// 方向键：每组从新的一行开始，上下按真的行走（同主界面）
  func move(_ direction: Home.Move) {
    let items = flat
    var rows: [[Int]] = []
    var start = 0
    for group in groups {
      let indices = Array(start..<start + group.items.count)
      start += group.items.count
      rows += stride(from: 0, to: indices.count, by: MenuBarPanelLayout.columns).map {
        Array(indices[$0..<min($0 + MenuBarPanelLayout.columns, indices.count)])
      }
    }
    let current = items.firstIndex { $0.id == selection }
    guard let next = Home.moved(current, direction, rows: rows) else { return }
    selection = items[next].id
  }

  func openSelected() {
    guard let item = flat.first(where: { $0.id == selection }) ?? flat.first else { return }
    onOpen(item, false)
  }

  // MARK: 搜索（第 4 批 D9）

  /// 搜的字：nil = 没在搜（按 / 或 ⌘F 进来，Esc 清空、再按退出）。键盘在面板的 KeyView 上，不经输入法：中文按拼音、首字母搜
  var query: String?
  var results: [LauncherItem] = []
  var resultSelection: String?
  @ObservationIgnored var search: (String) -> [LauncherItem] = { _ in [] }
  /// ↩ / 点了一行：它的目标（MenuBarSearch.target）
  @ObservationIgnored var onRun: (String) -> Void = { _ in }
  /// 进出搜索、结果条数变了：面板换高度
  @ObservationIgnored var onResize: () -> Void = {}
  /// 上一次在搜索里打字 / 删字的时刻（开机以来的秒数；进出搜索不算）
  @ObservationIgnored private var typedAt: TimeInterval = 0
  /// 刚打过字：结果条数变了时面板高度直接到位、不做动画（同启动器 LauncherModel.isTyping；2026-12-11）
  var isTyping: Bool { LauncherModel.isTyping(typedAt, now: ProcessInfo.processInfo.systemUptime) }

  func startSearch() { setQuery("") }

  func type(_ text: String) { setQuery((query ?? "") + text) }

  func deleteBackward() {
    guard let query, !query.isEmpty else { return }
    setQuery(String(query.dropLast()))
  }

  /// Esc：有字先清空，空着就退出搜索
  func cancelSearch() {
    if query?.isEmpty == false { return setQuery("") }
    query = nil
    results = []
    resultSelection = nil
    onResize()
  }

  func moveResult(_ step: Int) {
    guard !results.isEmpty else { return }
    let current = results.firstIndex { $0.id == resultSelection } ?? -step
    resultSelection = results[max(0, min(results.count - 1, current + step))].id
  }

  func runResult() {
    guard let row = results.first(where: { $0.id == resultSelection }) ?? results.first else {
      return
    }
    onRun(row.target)
  }

  private func setQuery(_ text: String) {
    let count = results.count
    let wasSearching = query != nil
    if wasSearching { typedAt = ProcessInfo.processInfo.systemUptime }
    query = text
    results = text.trimmingCharacters(in: .whitespaces).isEmpty ? [] : search(text)
    resultSelection = results.first?.id
    if !wasSearching || results.count != count { onResize() }
  }

  /// 按了一个字母：有这个字母的那一格就打开；true = 接住了
  func open(hint: Character) -> Bool {
    guard let item = flat.first(where: { $0.hint == hint }) else { return false }
    onOpen(item, false)
    return true
  }
}

/// 面板的尺寸（纯函数，单测锁住）
enum MenuBarPanelLayout {
  static let columns = 5
  static let width: CGFloat = 420
  static let tile = CGSize(width: 74, height: 64)
  static let gap: CGFloat = 6
  static let title: CGFloat = 22
  static let footer: CGFloat = 30
  static let inset: CGFloat = 12
  static let empty: CGFloat = 96
  static let field: CGFloat = 30
  static let row: CGFloat = 36

  /// 搜索时的高：搜索框 + 结果几行（至少留一行放提示）+ 底下一行
  static func searchHeight(rows: Int) -> CGFloat {
    inset * 2 + field + 6 + CGFloat(max(rows, 1)) * row + footer
  }

  /// 高：每组一个标题 + 几行格子，底下一行说明；没有图标时只一块空状态
  static func height(itemsPerGroup: [Int]) -> CGFloat {
    let groups = itemsPerGroup.filter { $0 > 0 }
    guard !groups.isEmpty else { return inset * 2 + empty }
    let rows = groups.map { ($0 + columns - 1) / columns }
    let tiles = rows.map { CGFloat($0) * tile.height + CGFloat(max(0, $0 - 1)) * gap }
    return inset * 2 + CGFloat(groups.count) * title + tiles.reduce(0, +)
      + CGFloat(groups.count - 1) * 8 + footer
  }
}

struct MenuBarPanelView: View {
  let model: MenuBarPanelModel

  var body: some View {
    VStack(alignment: .leading, spacing: 0) {
      if let query = model.query {
        searching(query)
      } else if model.groups.isEmpty {
        empty
      } else {
        VStack(alignment: .leading, spacing: 8) {
          ForEach(model.groups) { group in
            VStack(alignment: .leading, spacing: 0) {
              Text(verbatim: group.title)
                .font(.system(size: 12, weight: .semibold))
                .foregroundStyle(.secondary)
                .frame(height: MenuBarPanelLayout.title, alignment: .leading)
              LazyVGrid(
                columns: Array(
                  repeating: GridItem(
                    .fixed(MenuBarPanelLayout.tile.width), spacing: MenuBarPanelLayout.gap),
                  count: MenuBarPanelLayout.columns),
                alignment: .leading, spacing: MenuBarPanelLayout.gap
              ) {
                ForEach(group.items) { item in
                  MenuBarPanelTile(
                    item: item, image: model.images[item.id], selected: model.selection == item.id
                  ) { showMenu in
                    model.onOpen(item, showMenu)
                  }
                }
              }
            }
          }
        }
      }
      Spacer(minLength: 0)
      // 空着时没什么可点，不说
      if model.query != nil {
        Text("↩ 打开，Esc 退出搜索")
          .font(.system(size: 11))
          .foregroundStyle(.tertiary)
          .lineLimit(1)
          .frame(height: MenuBarPanelLayout.footer, alignment: .bottom)
      } else if !model.groups.isEmpty {
        Text("点一个是它真的菜单，右键是它的右键菜单；按字母直达，/ 搜索")
          .font(.system(size: 11))
          .foregroundStyle(.tertiary)
          .lineLimit(1)
          .frame(height: MenuBarPanelLayout.footer, alignment: .bottom)
      }
    }
    .padding(MenuBarPanelLayout.inset)
    .frame(width: MenuBarPanelLayout.width)
    .background(MenuBarPanelKeys(model: model))
  }

  /// 搜索：一行搜的字，下面对上的图标和记下来的菜单项（同启动器的行：App 图标、标题、上级菜单）
  private func searching(_ query: String) -> some View {
    VStack(alignment: .leading, spacing: 6) {
      HStack(spacing: 6) {
        Image(systemName: "magnifyingglass").foregroundStyle(.secondary)
        if query.isEmpty {
          Text("搜索图标和打开过的菜单项").foregroundStyle(.tertiary)
        } else {
          Text(verbatim: query)
        }
        Spacer(minLength: 0)
      }
      .font(.system(size: 13))
      .padding(.horizontal, 8)
      .frame(height: MenuBarPanelLayout.field)
      .background(
        RoundedRectangle(cornerRadius: Style.Radius.control, style: .continuous)
          .fill(Style.controlFill))
      if model.results.isEmpty {
        Text(query.isEmpty ? "拼音、首字母都认" : "没有对上的；菜单里的项要先从这里打开过一次")
          .font(.system(size: 12))
          .foregroundStyle(.secondary)
          .frame(height: MenuBarPanelLayout.row)
      } else {
        VStack(spacing: 0) {
          ForEach(model.results, id: \.id) { row in
            MenuBarPanelResult(row: row, selected: model.resultSelection == row.id) {
              model.onRun(row.target)
            }
          }
        }
      }
    }
  }

  private var empty: some View {
    VStack(spacing: 8) {
      Image(systemName: MenuBarTidy.symbol)
        .font(.system(size: 22))
        .foregroundStyle(.secondary)
      Text("没有收起的图标")
        .font(.system(size: 13, weight: .medium))
      Button("在设置里挑要收起的 App…") { model.onSettings() }
        .buttonStyle(.link)
        .font(.system(size: 12))
    }
    .frame(maxWidth: .infinity)
    .frame(height: MenuBarPanelLayout.empty)
  }
}

/// 搜索结果的一行：App 图标、标题、副标题（「菜单栏图标」或「App › 上级菜单」）
private struct MenuBarPanelResult: View {
  let row: LauncherItem
  let selected: Bool
  let run: () -> Void
  @State private var hovered = false

  var body: some View {
    Button(action: run) {
      HStack(spacing: 8) {
        if let path = row.payload, let icon = LauncherIcons.icon(for: path) {
          Image(nsImage: icon).resizable().frame(width: 20, height: 20)
        } else {
          Image(systemName: MenuBarTidy.symbol).frame(width: 20, height: 20)
        }
        VStack(alignment: .leading, spacing: 1) {
          Text(verbatim: row.title).font(.system(size: 13)).lineLimit(1)
          Text(verbatim: row.subtitle).font(.system(size: 11)).foregroundStyle(.secondary)
            .lineLimit(1).truncationMode(.middle)
        }
        Spacer(minLength: 0)
      }
      .padding(.horizontal, 8)
      .frame(height: MenuBarPanelLayout.row)
      .background(
        RoundedRectangle(cornerRadius: Style.Radius.control, style: .continuous)
          .fill(selected || hovered ? Style.selectedFill : .clear)
      )
      .contentShape(Rectangle())
    }
    .buttonStyle(.plain)
    .onHover { hovered = $0 }
  }
}

/// 一格：真图标（截到过的，摆在一小块菜单栏色的底上）或 App 图标，名字，右上角的字母
private struct MenuBarPanelTile: View {
  let item: MenuBarPanelModel.Item
  let image: CGImage?
  let selected: Bool
  let open: (Bool) -> Void
  @State private var hovered = false

  var body: some View {
    VStack(spacing: 4) {
      ZStack {
        RoundedRectangle(cornerRadius: Style.Radius.control, style: .continuous)
          .fill(Style.controlFill)
          .frame(width: 44, height: 30)
        if let image {
          // 缩进格子里（带字、带曲线的图标有一百多点宽；截图和这块屏的比例也可能不一样）
          Image(decorative: image, scale: 2)
            .resizable()
            .interpolation(.high)
            .scaledToFit()
            .frame(maxWidth: 40, maxHeight: 26)
            .clipped()
        } else if let icon = Self.appIcon(item.bundleID) {
          Image(nsImage: icon).resizable().frame(width: 22, height: 22)
        } else {
          Image(systemName: "app.dashed").foregroundStyle(.secondary)
        }
      }
      .overlay(alignment: .topTrailing) {
        if let hint = item.hint {
          Text(verbatim: String(hint))
            .font(.system(size: 9, weight: .bold, design: .rounded))
            .foregroundStyle(Color(nsColor: .windowBackgroundColor))
            .padding(.horizontal, 3)
            .background(Capsule().fill(.primary.opacity(0.75)))
            .offset(x: 6, y: -5)
        }
      }
      Text(verbatim: item.name)
        .font(.system(size: 11))
        .lineLimit(1)
        .truncationMode(.tail)
    }
    .frame(width: MenuBarPanelLayout.tile.width, height: MenuBarPanelLayout.tile.height)
    .background(
      RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous)
        .fill(selected || hovered ? Style.selectedFill : .clear)
    )
    .contentShape(Rectangle())
    .overlay(TileClicks(open: open))
    .onHover { hovered = $0 }
    .accessibilityElement(children: .ignore)
    .accessibilityLabel(Text(verbatim: item.name))
    .accessibilityAddTraits(.isButton)
    .accessibilityAction { open(false) }
    .accessibilityAction(named: Text("显示菜单")) { open(true) }
  }

  static func appIcon(_ bundle: String) -> NSImage? {
    if let running = NSRunningApplication.runningApplications(withBundleIdentifier: bundle).first?
      .icon
    {
      return running
    }
    return NSWorkspace.shared.urlForApplication(withBundleIdentifier: bundle).map {
      NSWorkspace.shared.icon(forFile: $0.path)
    }
  }
}

/// 一格上的左键、右键（SwiftUI 的点按不分左右键）
private struct TileClicks: NSViewRepresentable {
  let open: (Bool) -> Void

  func makeNSView(context: Context) -> ClickView { ClickView() }
  func updateNSView(_ view: ClickView, context: Context) { view.open = open }

  final class ClickView: NSView {
    var open: (Bool) -> Void = { _ in }
    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
    override func mouseUp(with event: NSEvent) {
      if bounds.contains(convert(event.locationInWindow, from: nil)) {
        open(event.modifierFlags.contains(.control))
      }
    }
    override func rightMouseUp(with event: NSEvent) { open(true) }
  }
}

/// 面板的键盘（同主界面的 KeyView：拿着第一响应者，不接鼠标）
private struct MenuBarPanelKeys: NSViewRepresentable {
  let model: MenuBarPanelModel

  func makeNSView(context: Context) -> KeyView { KeyView() }
  func updateNSView(_ view: KeyView, context: Context) { view.model = model }

  final class KeyView: NSView {
    var model: MenuBarPanelModel?

    override var acceptsFirstResponder: Bool { true }
    override func hitTest(_ point: NSPoint) -> NSView? { nil }

    override func viewDidMoveToWindow() {
      super.viewDidMoveToWindow()
      window?.initialFirstResponder = self
      window?.makeFirstResponder(self)
    }

    override func keyDown(with event: NSEvent) {
      guard let model else { return super.keyDown(with: event) }
      let modifiers = event.modifierFlags.intersection([.command, .control, .option])
      // 搜索时（第 4 批）：打的字进搜索框，空格也是字
      if model.query != nil {
        switch Int(event.keyCode) {
        case kVK_Escape: return model.cancelSearch()
        case kVK_Delete: return model.deleteBackward()
        case kVK_Return, kVK_ANSI_KeypadEnter: return model.runResult()
        case kVK_UpArrow: return model.moveResult(-1)
        case kVK_DownArrow: return model.moveResult(1)
        default:
          if modifiers.isEmpty, let text = event.characters, Self.isTyped(text) {
            return model.type(text)
          }
          return super.keyDown(with: event)
        }
      }
      // / 或 ⌘F 进搜索（按键码经 ASCII 布局认：中文标点模式下这个键打的是「、」）
      let key = HotKey.character(for: event.keyCode)?.lowercased()
      let shifted = event.modifierFlags.contains(.shift)
      if (modifiers.isEmpty && !shifted && key == "/") || (modifiers == .command && key == "f") {
        return model.startSearch()
      }
      switch Home.key(code: Int(event.keyCode), modifiers: event.modifierFlags) {
      case .cancel?: window?.cancelOperation(nil)
      case .run?: model.openSelected()
      case .move(let direction)?: model.move(direction)
      case nil:
        // 按键码经 ASCII 布局翻出字母：俄文、希腊文这类布局下也认（中文输入法本来就不经过这里）
        if let typed = Home.typed(
          HotKey.character(for: event.keyCode), modifiers: event.modifierFlags),
          let letter = typed.uppercased().first, model.open(hint: letter) == true
        {
          return
        }
        super.keyDown(with: event)
      }
    }

    /// 能打进搜索框的字：不是控制字符、方向键这类私用区
    static func isTyped(_ text: String) -> Bool {
      !text.isEmpty
        && text.unicodeScalars.allSatisfy {
          $0.value >= 0x20 && $0.value != 0x7F && !(0xF700...0xF8FF).contains($0.value)
        }
    }
  }
}
