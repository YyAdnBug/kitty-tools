// 主界面里原地展开的端口、IP 两页（2026-11-28 issue #60 第 4 批，拍板页 https://claude.ai/artifact/FvRu14zBBJzBvuATUdknG4 C4–C6）。
// 放到主界面的「查看端口占用」「IP 地址」两格点了不跳启动器：主界面原地换成一页列表（控制中心点开一个模块的那种），顶上「‹ 端口」，
// ‹ / Esc / ← 回到格子。不做悬停展开：主界面是网格，鼠标从一格划到另一格会一个个弹开。
// 端口那一页：按进程分组（Processes.listeners：名字、PID、内存、项目目录，下面一排端口胶囊），点胶囊拷贝「localhost:端口」；
// 行尾「结束」是危险色文字，点一下上膛成危险色底的「再点一次结束」，3 秒不点退回去；先 SIGTERM，1.5 秒后刷新时还在就换成「强制结束」
// （SIGKILL）；程序坞里的 App 是「退出」/「强制退出」。只在这一页开着时每 2 秒读一遍（ps + lsof，进程外，一次约 35 ms），回到格子、
// 面板收起就停。IP 那一页：本机的几个 + 外网（同启动器 ip，外网只在打开时问一次），点一行拷贝。
// 键盘：↑↓ 选行、↩ 拷贝、⌘⌫ 结束（上膛同点按钮）、Esc / ← 回去。

import AppKit
import Carbon.HIToolbox
import SwiftUI

enum HomeDetail {
  enum Kind: Equatable {
    case ports, ip

    /// 哪两格原地展开（命令表的编号）
    init?(command id: String) {
      switch id {
      case "builtin:port": self = .ports
      case "builtin:ip": self = .ip
      default: return nil
      }
    }

    var title: LocalizedStringResource {
      switch self {
      case .ports: "端口"
      case .ip: "IP 地址"
      }
    }
  }

  /// IP 那一页的一行（同启动器 ip 的行）
  struct Address: Equatable, Identifiable {
    let id: String
    let title: String
    let subtitle: String
    /// 能拷贝的地址；没有的（正在查询、没查到）点了不拷
    let payload: String?

    init(_ item: LauncherItem) {
      id = item.target
      title = item.title
      subtitle = item.subtitle
      payload = item.payload
    }

    init(id: String, title: String, subtitle: String, payload: String?) {
      self.id = id
      self.title = title
      self.subtitle = subtitle
      self.payload = payload
    }
  }

  enum Key: Equatable { case up, down, copy, end, back }

  static let headerHeight: CGFloat = 36
  static let portRowHeight: CGFloat = 62
  static let addressRowHeight: CGFloat = 42
  /// 超过这么多行就在里面滚
  static let maxRows = 7

  static func rowHeight(_ kind: Kind) -> CGFloat {
    kind == .ports ? portRowHeight : addressRowHeight
  }

  /// 这一页的面板高（纯函数）：顶上一行 + 行（至少一行的位置：正在读取 / 没有）+ 底栏
  static func height(_ kind: Kind, rows: Int) -> CGFloat {
    Home.top + headerHeight + CGFloat(max(1, min(rows, maxRows))) * rowHeight(kind) + Home.bottom
      + Home.barHeight
  }

  /// 这一页的按键（纯函数）；nil = 不管
  static func key(code: Int, modifiers: NSEvent.ModifierFlags) -> Key? {
    let mods = modifiers.intersection([.command, .control, .option, .shift])
    if mods == .command, code == kVK_Delete { return .end }
    guard mods.isDisjoint(with: [.command, .control, .option]) else { return nil }
    switch code {
    case kVK_UpArrow: return .up
    case kVK_DownArrow: return .down
    case kVK_Return, kVK_ANSI_KeypadEnter: return .copy
    case kVK_Escape, kVK_LeftArrow: return .back
    default: return nil
    }
  }

  /// 端口拷贝成什么
  static func address(_ port: Int) -> String { "localhost:\(port)" }

  /// 结束了多久还在才算「没退出」、换成强制
  static let stubbornAfter: TimeInterval = 1.5
}

extension HomeModel {
  var detailRowCount: Int { detail == .ports ? listeners.count : addresses.count }

  /// 展开一页：端口那一页开着时每 2 秒读一遍；IP 那一页本机的当场列、外网问一次
  func open(_ kind: HomeDetail.Kind) {
    refresher?.cancel()
    detail = kind
    detailSelection = nil
    // 格子换成了列表，鼠标移出那一格的事件不会来：悬停底清掉，回到格子时不留在原来那一格上
    hovered = nil
    armed = nil
    stubborn = []
    ended = [:]
    detailNotice = nil
    listeners = []
    addresses = []
    loading = true
    switch kind {
    case .ports:
      refresher = Task { [weak self] in
        while !Task.isCancelled {
          guard let load = self?.loadPorts else { return }
          // 「过了一会儿还在」按开始读的那一刻算（ps 在前、读工作目录的 lsof 最多再卡 2 秒）
          let started = Date.now
          let snapshot = await load()
          guard let self, !Task.isCancelled, detail == .ports else { return }
          if let snapshot {
            apply(Processes.listeners(snapshot), now: started)
          } else {
            loading = false
          }
          try? await Task.sleep(for: .seconds(2))
        }
      }
    case .ip:
      let local = IPAddresses.localItems().map(HomeDetail.Address.init)
      addresses =
        local
        + IPAddresses.publicItems([.domestic: .pending, .overseas: .pending]).map(
          HomeDetail.Address.init)
      loading = false
      refresher = Task { [weak self] in
        async let domestic = IPAddresses.lookUp(.domestic)
        async let overseas = IPAddresses.lookUp(.overseas)
        let (inside, outside) = await (domestic, overseas)
        guard let self, !Task.isCancelled, detail == .ip else { return }
        let lookups: [IPAddresses.Service: IPAddresses.Lookup] = [
          .domestic: inside.map { .found($0) } ?? .failed,
          .overseas: outside.map { .found($0) } ?? .failed,
        ]
        // 选中跟着那一行走（按 id），不按第几行
        let selected = detailSelection.flatMap {
          addresses.indices.contains($0) ? addresses[$0].id : nil
        }
        addresses = local + IPAddresses.publicItems(lookups).map(HomeDetail.Address.init)
        detailSelection = selected.flatMap { id in addresses.firstIndex { $0.id == id } }
        resized()
      }
    }
    resized()
  }

  /// 回到格子（‹、Esc、面板收起）：停掉刷新
  func closeDetail() {
    guard detail != nil else { return }
    refresher?.cancel()
    armTimer?.cancel()
    noticeTimer?.cancel()
    detail = nil
    listeners = []
    addresses = []
    armed = nil
    resized()
  }

  /// 读回来一遍：结束过、过了一会儿还在的换成「强制结束」；上膛的那个不在了就退膛；选中跟着那个进程走（按 PID，
  /// 不按第几行：行挪了位置，⌘⌫ / ↩ 不能落到别的进程上），它不在了就不选
  func apply(_ new: [Processes.Listener], now: Date = .now) {
    let alive = Set(new.map(\.entry.pid))
    ended = ended.filter { alive.contains($0.key) }
    stubborn = Set(
      ended.filter { now.timeIntervalSince($0.value) >= HomeDetail.stubbornAfter }.keys)
    if let armed, !alive.contains(armed) { self.armed = nil }
    let resizes = loading || new.count != listeners.count
    let selected = detailSelection.flatMap {
      listeners.indices.contains($0) ? listeners[$0].entry.pid : nil
    }
    listeners = new
    loading = false
    detailSelection = selected.flatMap { pid in new.firstIndex { $0.entry.pid == pid } }
    if resizes { resized() }
  }

  func handleDetail(_ key: HomeDetail.Key) {
    let count = detailRowCount
    switch key {
    case .up:
      guard count > 0 else { return }
      detailSelection = max(0, (detailSelection ?? count) - 1)
    case .down:
      guard count > 0 else { return }
      detailSelection = min(count - 1, (detailSelection ?? -1) + 1)
    case .copy:
      guard let index = detailSelection else { return }
      if detail == .ports, listeners.indices.contains(index) {
        copy(HomeDetail.address(listeners[index].ports[0]))
      } else if detail == .ip, addresses.indices.contains(index),
        let payload = addresses[index].payload
      {
        copy(payload)
      }
    case .end:
      guard detail == .ports, let index = detailSelection, listeners.indices.contains(index) else {
        return
      }
      end(listeners[index])
    case .back: closeDetail()
    }
  }

  /// 「结束」：第一下上膛（3 秒不点退回去），第二下才做；过了一会儿还在的这一下是强制。按住 ⌘⌫ 的自动连发、三击的
  /// 第三下不算第二下（同启动器的上膛，LauncherModel.isContinuation）
  func end(_ listener: Processes.Listener) {
    // 系统服务没有「结束」（⌘⌫ 也不行，Processes.Entry.isService）
    guard !listener.entry.isService else { return }
    let pid = listener.entry.pid
    if armed == pid, LauncherModel.isContinuation { return }
    guard armed == pid else {
      armed = pid
      armTimer?.cancel()
      armTimer = Task { [weak self] in
        try? await Task.sleep(for: .seconds(3))
        guard !Task.isCancelled, let self, armed == pid else { return }
        armed = nil
      }
      return
    }
    armed = nil
    let force = stubborn.contains(pid)
    endProcess(listener.entry, force)
    // 1.5 秒里又点了两下「结束」不把计时往后推（不然一直换不成强制）
    if !force { ended[pid] = ended[pid] ?? .now }
    stubborn.remove(pid)
  }

  /// 拷贝（本 App 生成的新文字：同时记进剪贴板历史）；底栏左边「已复制」1.5 秒
  func copy(_ text: String) {
    Paster.write(string: text, record: true)
    detailNotice = "已复制"
    noticeTimer?.cancel()
    noticeTimer = Task { [weak self] in
      try? await Task.sleep(for: .seconds(1.5))
      guard !Task.isCancelled else { return }
      self?.detailNotice = nil
    }
  }
}

/// 展开的那一页：顶上「‹ 端口」，中间行（多了在里面滚），底栏
struct HomeDetailView: View {
  let model: HomeModel
  let kind: HomeDetail.Kind
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  var body: some View {
    VStack(spacing: 0) {
      header
      rows
        .padding(.horizontal, Home.inset)
        .padding(.top, Home.top)
        .padding(.bottom, Home.bottom)
        .animation(Style.Motion.settle.animation(reduced: reduceMotion), value: hasRows)
      bar
        .animation(
          Style.Motion.snap.animation(reduced: reduceMotion) ?? Style.Curve.fadeIn,
          value: model.detailNotice != nil)
    }
  }

  private var header: some View {
    HStack(spacing: 4) {
      Button {
        model.closeDetail()
      } label: {
        Image(systemName: "chevron.left").font(.system(size: 12, weight: .semibold))
          .frame(width: 22, height: 22)
          .contentShape(.rect)
      }
      .buttonStyle(.plain)
      .foregroundStyle(.secondary)
      .help("返回（Esc）")
      .accessibilityLabel("返回")
      Text(kind.title).font(.system(size: Style.FontSize.body, weight: .semibold))
      Spacer(minLength: 0)
    }
    .padding(.horizontal, 10)
    .frame(height: HomeDetail.headerHeight)
    .overlay(alignment: .bottom) { Hairline() }
  }

  @ViewBuilder private var rows: some View {
    let height =
      CGFloat(max(1, min(model.detailRowCount, HomeDetail.maxRows)))
      * HomeDetail.rowHeight(kind)
    if model.detailRowCount == 0 {
      Text(model.loading ? Self.loadingText : Self.emptyText(kind))
        .font(.system(size: Style.FontSize.body))
        .foregroundStyle(.secondary)
        .frame(maxWidth: .infinity, minHeight: height)
    } else {
      // 键盘选到看不见的行时滚过去（不然 ⌘⌫ 结束的是一个看不见的进程）
      ScrollViewReader { proxy in
        ScrollView {
          VStack(spacing: 0) {
            if kind == .ports {
              ForEach(Array(model.listeners.enumerated()), id: \.element.id) { index, listener in
                PortRow(model: model, listener: listener, index: index)
              }
            } else {
              ForEach(Array(model.addresses.enumerated()), id: \.element.id) { index, address in
                AddressRow(model: model, address: address, index: index)
              }
            }
          }
          // 选中的高亮是整列底下一块，滑过去（同别处的列表；2026-12-09 设置焕新 5b C1，原来每行自己画、一下子跳）
          .background(alignment: .top) {
            if let index = model.detailSelection {
              RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous)
                .fill(Style.selectedFill)
                .frame(height: HomeDetail.rowHeight(kind))
                .offset(y: CGFloat(index) * HomeDetail.rowHeight(kind))
                .transition(.opacity)
            }
          }
          .animation(
            Style.Motion.snap.animation(reduced: reduceMotion), value: model.detailSelection)
        }
        .scrollDisabled(model.detailRowCount <= HomeDetail.maxRows)
        .onChange(of: model.detailSelection) { _, index in
          guard let index else { return }
          if kind == .ports, model.listeners.indices.contains(index) {
            proxy.scrollTo(model.listeners[index].id)
          } else if kind == .ip, model.addresses.indices.contains(index) {
            proxy.scrollTo(model.addresses[index].id)
          }
        }
      }
      .frame(height: height)
    }
  }

  /// 「正在读取…」↔ 行：只在空 ↔ 有之间交叉淡变（第一次读到；之后每 2 秒刷新照旧瞬时，5b C2）
  private var hasRows: Bool { model.detailRowCount > 0 }

  static let loadingText: LocalizedStringResource = "正在读取…"

  static func emptyText(_ kind: HomeDetail.Kind) -> LocalizedStringResource {
    if kind == .ports { return "没有在听的端口" }
    return "没有连上网络"
  }

  /// 底栏：左边「已复制」，右边能点的「拷贝 ↩」「结束 ⌘⌫」（端口那一页）、「返回 Esc」
  private var bar: some View {
    HStack(spacing: 12) {
      if let notice = model.detailNotice {
        Label {
          Text(notice)
        } icon: {
          Image(systemName: "checkmark.circle.fill").foregroundStyle(.green)
        }
        .foregroundStyle(.secondary)
        // 同剪贴板、启动器底栏的就地提示（5b C3）
        .transition(reduceMotion ? .opacity : AnyTransition(.blurReplace))
      }
      Spacer(minLength: 8)
      if let index = model.detailSelection {
        barButton("拷贝", key: "↩") { model.handleDetail(.copy) }
        if kind == .ports, model.listeners.indices.contains(index) {
          // 危险色只给强制和上了膛的那一下（mac-whisker §3「危险色」：不带强制的结束 / 退出不算）
          let pid = model.listeners[index].entry.pid
          let armed = model.armed == pid
          barButton(
            "结束", key: "⌘⌫", danger: armed || model.stubborn.contains(pid), filled: armed
          ) { model.handleDetail(.end) }
        }
      }
      barButton("返回", key: "Esc") { model.closeDetail() }
    }
    .font(.system(size: Style.FontSize.caption))
    .lineLimit(1)
    .buttonStyle(.plain)
    .padding(.horizontal, 16)
    .frame(height: Home.barHeight)
    .overlay(alignment: .top) { Hairline() }
  }

  private func barButton(
    _ title: LocalizedStringResource, key: String, danger: Bool = false, filled: Bool = false,
    action: @escaping () -> Void
  ) -> some View {
    Button(action: action) {
      HStack(spacing: 6) {
        Text(title).foregroundStyle(danger ? Style.danger : .primary)
        KeyCap(key, danger: filled).accessibilityHidden(true)
      }
      .contentShape(.rect)
    }
  }
}

/// 端口那一页的一行：名字、PID · 内存、项目目录、一排端口胶囊（点了拷贝），行尾「结束」
private struct PortRow: View {
  let model: HomeModel
  let listener: Processes.Listener
  let index: Int

  var body: some View {
    let entry = listener.entry
    let selected = model.detailSelection == index
    HStack(alignment: .center, spacing: 10) {
      VStack(alignment: .leading, spacing: 3) {
        HStack(spacing: 6) {
          Text(entry.label).font(.system(size: Style.FontSize.body, weight: .semibold))
          Text(verbatim: "PID \(entry.pid) · \(entry.memory.formatted(.byteCount(style: .memory)))")
            .font(.system(size: Style.FontSize.caption)).foregroundStyle(.secondary)
        }
        .lineLimit(1)
        if let directory = listener.directory {
          Text(directory).font(.system(size: Style.FontSize.caption)).foregroundStyle(.secondary)
            .lineLimit(1).truncationMode(.middle)
        }
        HStack(spacing: 4) {
          ForEach(listener.ports, id: \.self) { port in
            Button {
              model.copy(HomeDetail.address(port))
            } label: {
              Text(verbatim: ":\(port)")
                .font(.system(size: Style.FontSize.caption, weight: .medium, design: .monospaced))
                .padding(.horizontal, 6)
                .padding(.vertical, 1)
                .background(Capsule().fill(Style.hoverFill))
                .contentShape(Capsule())
            }
            .buttonStyle(.plain)
            .help(Text("拷贝 \(HomeDetail.address(port))"))
          }
        }
      }
      Spacer(minLength: 8)
      if entry.isService {
        Text("系统服务").font(.system(size: Style.FontSize.caption)).foregroundStyle(.tertiary)
      } else {
        endButton
      }
    }
    .padding(.horizontal, 6)
    .frame(height: HomeDetail.portRowHeight)
    .contentShape(.rect)
    .onTapGesture { model.detailSelection = index }
    .accessibilityElement(children: .contain)
    .accessibilityLabel(Text(verbatim: entry.label))
    .accessibilityAddTraits(selected ? .isSelected : [])
  }

  /// 平时中性色；强制结束 / 强制退出是危险色文字，上了膛是危险色底（mac-whisker §3「危险色」两档：不带强制的结束不算危险）
  private var endButton: some View {
    let pid = listener.entry.pid
    let armed = model.armed == pid
    let force = model.stubborn.contains(pid)
    return Button {
      model.end(listener)
    } label: {
      Text(
        Self.endTitle(
          app: listener.entry.app != nil, force: model.stubborn.contains(pid), armed: armed)
      )
      .font(.system(size: Style.FontSize.caption, weight: armed ? .semibold : .regular))
      .foregroundStyle(armed ? Style.onDanger : force ? Style.danger : Color.secondary)
      .padding(.horizontal, armed ? 8 : 0)
      .padding(.vertical, 3)
      .background {
        if armed {
          Capsule().fill(Style.danger).transition(.scale(scale: 0.8).combined(with: .opacity))
        }
      }
      .contentShape(.rect)
      // 上了膛：红色胶囊弹出来，不一下子出现（5b C4）
      .animation(Style.Motion.pop.animation(), value: armed)
    }
    .buttonStyle(.plain)
    .accessibilityLabel(
      Text(
        Self.endTitle(
          app: listener.entry.app != nil, force: model.stubborn.contains(pid), armed: armed)))
  }

  /// 按钮上的字（别写成三元式：抽字会漏）
  static func endTitle(app: Bool, force: Bool, armed: Bool) -> LocalizedStringResource {
    switch (app, force, armed) {
    case (false, false, false): "结束"
    case (false, false, true): "再点一次结束"
    case (false, true, false): "强制结束"
    case (false, true, true): "再点一次强制结束"
    case (true, false, false): "退出"
    case (true, false, true): "再点一次退出"
    case (true, true, false): "强制退出"
    case (true, true, true): "再点一次强制退出"
    }
  }
}

/// IP 那一页的一行：地址、哪块网卡 / 外网；点一下拷贝
private struct AddressRow: View {
  let model: HomeModel
  let address: HomeDetail.Address
  let index: Int

  var body: some View {
    let selected = model.detailSelection == index
    HStack(spacing: 10) {
      VStack(alignment: .leading, spacing: 2) {
        Text(verbatim: address.title)
          .font(
            .system(
              size: Style.FontSize.code, weight: .semibold,
              design: address.payload == nil ? .default : .monospaced))
        Text(verbatim: address.subtitle).font(.system(size: Style.FontSize.caption))
          .foregroundStyle(.secondary)
      }
      .lineLimit(1)
      Spacer(minLength: 8)
      if address.payload != nil {
        Image(systemName: "doc.on.doc").font(.system(size: 11)).foregroundStyle(.tertiary)
      }
    }
    .padding(.horizontal, 6)
    .frame(height: HomeDetail.addressRowHeight)
    .contentShape(.rect)
    .onTapGesture {
      model.detailSelection = index
      if let payload = address.payload { model.copy(payload) }
    }
    .accessibilityElement(children: .combine)
    .accessibilityAddTraits(selected ? .isSelected : [])
  }
}
