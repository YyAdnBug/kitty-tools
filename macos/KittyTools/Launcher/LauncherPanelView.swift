// 启动器根视图（Whisker 设计语言，mac-whisker §6 启动器）：56 pt 大搜索框；单行 40 pt 结果（24 pt 图标 / 种类色块，
// 标题 14 medium 后面紧跟灰色副标题，右侧写类型；文件搜索的结果按 Spotlight 类型取图标、右侧写扩展名；网址 / 书签 /
// 历史 / 网页搜索行是网站图标（SiteIcons，没有才用家族色块，体检 D6），系统设置面板是系统设置的 App 图标），
// 空查询时带「收藏」「常用」、文件搜索只输关键词时带「最近打开和下载的文件」分组标题；计算结果是 64 pt 的大数字卡；
// 路径模式的第一行（面包屑）固定在列表上面、不跟着滚（pinnedRow，2026-12-31）；
// 一块中性高亮在行间滑动（键盘 snap、连发不动画、点选 glide）；没选中的行悬停铺 fill.hover（HoverTracker，体检 B37）；
// 选中的内置动作右侧多一组全局快捷键键帽（N10）；按住修饰键时选中行的副标题换成替代动作，按住 ⌘ 150 ms 后类型依次
// 换成 ⌘1–9 键帽（从第一条看得见的行起编，第五轮体检 U9）；系统命令上了膛（清倒废纸篓、全部退出、强制退出的第一下）时
// 选中行副标题换成 systemRed 的「再按 ↩ …」。
// 文件、文件夹的行能拖到别的 App（issue #114，RowPress + ClipDrag，勾着的一起拖）。
// 行上右键是和 ⌘K 同一份动作（ActionContextMenu，体检 C8），VoiceOver 另有主动作、⌘↩、复制、收藏、移除几个动作。
// 底栏 36（N8，对标 Raycast）：左边选中项的种类（16 pt 家族色块 + 种类名；收藏、移除常用时换成就地提示，移除带
// 「撤销 ⌘Z」），右边「主动作 ↩」（品牌粉实心键帽）·「操作 ⌘K」，都能点；⌘K 动作菜单（共用 ActionMenu）锚在右下，
// 开着时面板至少高到放得下它。没有图钉、齿轮（⌘, 照样开设置）。有新版本时左边种类后面常驻「更新到 x」（UpdateBarHint）。
// 面板高度随行数伸缩（带动画），顶边不动。空搜索框里一行都没有时（没收藏、没用过、系统也没记过用哪些 App，或关了「列出常用」）只剩搜索框（isBare）。
// 状态和操作都在 LauncherModel。⌘Y 快速查看的预览卡（LauncherQuickLookView）也在这里。
// 脚本命令（2026-11-07）：行图标是头部写的 emoji / SF 符号 / 图片，没写是命令家族紫的 terminal 色块，右侧「脚本」；
// 从网上下载的脚本第一次跑之前，列表换成它的全文（ScriptReviewView：等宽字、能滚，上面一句写明以用户的身份运行、
// 能用本 App 已有的授权），底栏「运行 ↩」「返回 Esc」；全文输出的脚本跑起来后列表换成输出那一页（同一个 ScriptPageView），
// 底栏「粘贴 ↩」「复制 ⌘C」「重跑 ⌘R」「返回 Esc」（还在跑时只有「停止 Esc」；第三轮：边跑边显示、认终端颜色）。列表脚本的结果行同脚本的图标、右侧「脚本」；
// 就地设快捷键（2026-12-24，LauncherHotKeyPage）：⌘K「设置快捷键…」把列表换成那一行 + 录制框，一出来就开始录；底栏「返回 Esc」，
// 撞了键时多一个「改给这个 ↩」。
// 第三轮：结果写了 url / path 的右侧「网址」「文件」，自己写了图标的用它，文件没写图标的用它在访达里的图标。

import AppKit
import SwiftUI
import UniformTypeIdentifiers

struct LauncherPanelView: View {
  @Bindable var model: LauncherModel
  /// 拖下边定的最多几行（W2，0 = 默认）
  @AppStorage(Prefs.launcherPanelRows) private var rows = 0.0
  @AppStorage(Prefs.launcherRomanInput) private var romanInput = false
  /// 有新版本时底栏常驻「更新到 x」：只剩搜索框的时候也留着底栏
  @Environment(Updater.self) private var updater: Updater?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  /// 按住 ⌘ 超过 150 ms：类型标签换成键帽
  @State private var showsShortcuts = false
  /// 拖一行出去时 +1：各行去掉悬停底（见 LauncherRow.hoverReset）
  @State private var hoverReset = 0
  /// 最近一次显示键帽时从第几行起编（U9）：只在键帽显示着时跟上 model.shortcutBase，松开 ⌘ 时不清——键帽照这个编号
  /// 淡出，不先跳回 ⌘(index+1)、淡出的错开也按它算
  @State private var shortcutBase = 0
  /// 列表的滚动位置：选中跟随滚动按前缀和算目标 y（RevealsSelection），不按行 id 滚
  @State private var position = ScrollPosition()

  static let searchHeight: CGFloat = 56
  static let rowHeight: CGFloat = 40
  static let calcHeight: CGFloat = 64
  static let groupHeight: CGFloat = 28
  static let barHeight: CGFloat = 36
  /// 列表四周内缩（面板圆角 16 − 6 = 高亮的圆角 10，同心）
  static let inset: CGFloat = 6
  /// 多出半行，让人看得出下面还能滚（动作菜单同样）
  static let visibleRows = 8.5
  /// 拖下边能定的行数（W2）：按半行吸附，露半行提示下面还有
  static let rowRange = 6.5...14.5
  /// 看脚本全文那一页的高度（不含搜索栏和底栏）
  static let reviewHeight: CGFloat = 320
  /// 录快捷键那一页的高度：四周内缩 + 那一行 + 录制框那一行（下面的提示最多两行）
  static let hotKeyHeight: CGFloat = 104

  /// 现在是哪一页：结果列表、脚本确认页、脚本输出页、录快捷键
  private var pagePhase: Int {
    model.review != nil ? 1 : model.output != nil ? 2 : model.hotKeyEdit != nil ? 3 : 0
  }

  var body: some View {
    VStack(spacing: 0) {
      searchBar.frame(height: Self.searchHeight)
      if !bare { Hairline() }
      if let error = model.error {
        Label(error, systemImage: "exclamationmark.triangle.fill")
          .font(.system(size: 12))
          .foregroundStyle(Color(nsColor: .systemRed))
          .frame(maxWidth: .infinity, minHeight: 28, alignment: .leading)
          .padding(.horizontal, 16)
          .transition(.opacity)
      }
      if let review = model.review {
        ScriptPageView(
          title: review.script.title,
          subtitle: (review.script.path as NSString).abbreviatingWithTildeInPath,
          note: String(
            localized: "这个脚本是从网上下载的，第一次运行前先看一眼。它会以你的身份运行，能用 Kitty Tools 已有的辅助功能、屏幕录制、完全磁盘访问授权。"),
          noteColor: Color(nsColor: .systemOrange), text: review.text,
          placeholder: String(localized: "正在读取…"),
          warning: review.reading?.problem.map { String(localized: "\($0)不能在这里运行，用编辑器打开看完再说。") },
          label: String(localized: "脚本全文"), scroll: model.pageScroll
        )
        .frame(height: Self.reviewHeight)
      } else if let output = model.output {
        ScriptPageView(
          title: output.script.title,
          subtitle: output.isRunning
            ? String(localized: "正在运行…")
            : output.failure == nil ? String(localized: "运行完了") : String(localized: "没有跑成"),
          since: output.isRunning ? output.startedAt : nil,
          note: output.failure, noteColor: Color(nsColor: .systemRed),
          text: nil, styled: output.styled.characters.isEmpty ? nil : output.styled,
          placeholder: output.isRunning ? String(localized: "正在运行…") : String(localized: "（没有输出）"),
          // 10 万字 = LauncherModel.outputDisplayLimit（改了它这句一起改）
          warning: output.isCut ? String(localized: "只显示了前 10 万字；粘贴、复制的是全部。") : nil,
          label: String(localized: "脚本输出"), scroll: model.pageScroll, follows: true
        )
        .frame(height: Self.reviewHeight)
      } else if let edit = model.hotKeyEdit, let hotKeys = model.hotKeys {
        LauncherHotKeyPage(
          edit: edit, center: hotKeys, note: $model.hotKeyNote, onBack: model.closeHotKeyEdit
        )
        .frame(height: Self.hotKeyHeight)
      } else if showsNoResults {
        Text(model.emptyText)
          .font(.system(size: 13))
          .foregroundStyle(.secondary)
          .frame(maxWidth: .infinity, minHeight: Self.rowHeight + 12)
      } else {
        if model.pinnedRows > 0 { pinnedRow }
        if model.results.count > model.pinnedRows { list }
      }
      Spacer(minLength: 0)
      if !bare { bar }
    }
    // 结果列表 ↔ 脚本的确认页 / 输出页：交叉淡变（2026-12-09 设置焕新 5b A2）；输出一行行冒出来时这个值不变，照旧瞬时
    .animation(Style.Motion.settle.animation(reduced: reduceMotion), value: pagePhase)
    // 「打不开 X」那一行出现时展开；每次搜索清掉它时照旧瞬时（打字是热路径，5b C7）
    .animation(
      model.error == nil ? nil : Style.Motion.settle.animation(reduced: reduceMotion),
      value: model.error
    )
    .overlay(alignment: .bottomTrailing) { actionMenu }
    .onChange(of: Self.height(for: model, rows: rows, update: hasUpdate), initial: true) {
      _, height in
      model.resize(height)
    }
    .onModifierKeysChanged(mask: [.command, .option, .control]) { _, keys in
      model.alternate =
        keys.contains(.command)
        ? .command : keys.contains(.option) ? .option : keys.contains(.control) ? .control : .none
    }
    .task(id: model.alternate == .command) {
      guard model.alternate == .command else {
        showsShortcuts = false
        return
      }
      try? await Task.sleep(for: .milliseconds(150))
      if !Task.isCancelled {
        shortcutBase = model.shortcutBase
        showsShortcuts = true
      }
    }
    // 按住 ⌘ 时滚了列表：编号跟着第一条看得见的行走（没按住时不读，滚动不重画）
    .onChange(of: showsShortcuts ? model.shortcutBase : nil) { _, base in
      if let base { shortcutBase = base }
    }
  }

  private var showsNoResults: Bool { !model.isShowingRecent && model.results.isEmpty }
  private var hasUpdate: Bool { updater?.available != nil }
  private var bare: Bool { Self.isBare(model, update: hasUpdate) }

  /// 只剩搜索框（issue #2）：空搜索框里一行都没有，底栏这时没有能「运行 / 操作」的东西，连同上面的发丝线收掉。
  /// 有错误、底栏的就地提示、动作菜单、更新提示（update）时照旧
  static func isBare(_ model: LauncherModel, update: Bool) -> Bool {
    model.isShowingRecent && model.results.isEmpty && model.error == nil && model.notice == nil
      && !model.showsActions && !update && model.review == nil && model.output == nil
      && model.hotKeyEdit == nil
  }

  /// 行高：高亮的位置和面板高度都按它的前缀和算
  private func rowHeight(_ item: LauncherItem) -> CGFloat { Self.rowHeight(item) }

  static func rowHeight(_ item: LauncherItem) -> CGFloat {
    item.kind == .calculation ? calcHeight : rowHeight
  }

  /// 第 row 行的顶在列表里的位置：它和它前面的分组标题 + 前面各行的高（固定在列表上面的不算）
  static func offset(ofRow row: Int, in model: LauncherModel) -> CGFloat {
    CGFloat(model.groups.count { $0.row <= row }) * groupHeight
      + model.results.prefix(row).dropFirst(model.pinnedRows).map(rowHeight).reduce(0, +)
  }

  /// 第一条看得见的行（露出一半以上才算；纯函数，配单测）：top 是滚动区可见部分的顶在内容里的位置。
  /// ⌘1 对的就是它（第五轮体检 U9）；固定在列表上面的那一行不编号
  static func firstVisibleRow(top: CGFloat, in model: LauncherModel) -> Int {
    var y = inset
    let groups = model.groups
    for (row, item) in model.results.enumerated().dropFirst(model.pinnedRows) {
      if groups.contains(where: { $0.row == row }) { y += groupHeight }
      let height = rowHeight(item)
      if y + height / 2 > top { return row }
      y += height
    }
    return model.pinnedRows
  }

  /// 选中跟随滚动要露出来的区间（滚动内容坐标，含四周内缩）：第 row 行；它是一组的第一行时连分组标题一起。
  /// 固定着的那一行一直看得见：给列表的顶（换了文件夹时回到顶上）
  static func span(ofRow row: Int, in model: LauncherModel) -> ClosedRange<CGFloat>? {
    guard model.results.indices.contains(row) else { return nil }
    if row < model.pinnedRows { return inset...inset }
    let top = inset + offset(ofRow: row, in: model)
    let header = model.groups.contains { $0.row == row } ? groupHeight : 0
    return top - header...top + rowHeight(model.results[row])
  }

  /// 面板高度 = 搜索栏 + 发丝线 +（错误）+ 列表（分组标题各 28 + 最多 8.5 行）+ 底栏；⌘K 菜单开着时至少放得下它；
  /// 只剩搜索框（isBare）时就是搜索栏那么高
  /// rows：设置里拖出来的最多几行（0 = 默认 8.5）
  /// 拖下边时面板能多高（W2）：列表 6.5 到 14.5 行
  static func heightRange(for model: LauncherModel) -> ClosedRange<CGFloat> {
    let chrome = listChrome(for: model)
    return chrome + rowRange.lowerBound * rowHeight...chrome + rowRange.upperBound * rowHeight
  }

  /// 拖到这么高对应最多几行：按半行吸附，夹在 rowRange 里（纯函数，配单测）
  static func rows(forHeight height: CGFloat, model: LauncherModel) -> Double {
    let rows = Double((height - listChrome(for: model)) / rowHeight)
    return min(max((rows - 0.5).rounded() + 0.5, rowRange.lowerBound), rowRange.upperBound)
  }

  /// 面板里除了行以外的高度：搜索栏、发丝线、错误、列表上下内缩、分组标题、底栏；
  /// 有固定着的那一行、下面还有列表时，再加它自己的上下内缩和下面的发丝线
  private static func listChrome(for model: LauncherModel) -> CGFloat {
    searchHeight + 0.5 + barHeight + (model.error != nil ? 28 : 0) + inset * 2
      + CGFloat(model.groups.count) * groupHeight
      + (model.pinnedRows > 0 && model.results.count > 1 ? inset * 2 + 0.5 : 0)
  }

  static func height(for model: LauncherModel, rows limit: Double = 0, update: Bool = false)
    -> CGFloat
  {
    if isBare(model, update: update) { return searchHeight }
    if model.review != nil || model.output != nil {
      return searchHeight + 0.5 + reviewHeight + barHeight
    }
    if model.hotKeyEdit != nil {
      return searchHeight + 0.5 + (model.error != nil ? 28 : 0) + hotKeyHeight + barHeight
    }
    var height = searchHeight + 0.5 + barHeight
    if model.results.isEmpty {
      if model.error != nil { height += 28 }
      if !model.isShowingRecent { height += rowHeight + 12 }
    } else {
      let heights = model.results.map(rowHeight)
      let full = Int(limit > 0 ? limit : visibleRows)
      var rows = heights.prefix(full).reduce(0, +)
      if heights.count > full { rows += heights[full] / 2 }
      height = listChrome(for: model) + rows
    }
    // 菜单画在面板里、锚在底栏上方 4 pt，离搜索栏至少 8 pt；按没过滤的动作算，边打字过滤面板不跳。
    // 菜单高 = 行和分节线（最多 8.5 行高）+ 上下内缩各 5
    if model.showsActions {
      let menu = ActionMenu.height(model.actions, maxRows: visibleRows) + 10
      height = max(height, searchHeight + 0.5 + 8 + menu + 4 + barHeight)
    }
    return height
  }

  /// 线头（符号定宽）和左右内边距在 SearchLine 里，和剪贴板的搜索线是同一个
  private var searchBar: some View {
    SearchLine(symbol: model.showsActions ? "command" : "magnifyingglass") {
      // ⌘K 菜单开着时，搜索框改成过滤动作
      CommandTextField(
        text: model.showsActions ? $model.actionQuery : $model.query,
        placeholder: model.showsActions
          ? String(localized: "搜索操作") : String(localized: "搜索 App、算式；空格开头搜文件"), fontSize: 20,
        romanOnly: romanInput, onCommand: model.handleCommand)
    }
  }

  /// 固定在列表上面的那一行（路径模式的面包屑，2026-12-31）：滚到哪都看得见、点得到，照旧能选中；下面有东西时一条线隔开
  private var pinnedRow: some View {
    VStack(spacing: 0) {
      ForEach(model.results.prefix(model.pinnedRows), id: \.rowID) { item in
        resultRow(item, at: 0, checked: Set(model.checked))
      }
      .background(alignment: .topLeading) { if model.selection == 0 { highlight } }
      .padding(Self.inset)
      if model.results.count > model.pinnedRows { Hairline() }
    }
  }

  private var list: some View {
    ScrollView {
      LazyVStack(spacing: 0) {
        let groups = model.groups
        let checked = Set(model.checked)
        ForEach(
          Array(model.results.enumerated().dropFirst(model.pinnedRows)), id: \.element.rowID
        ) { index, item in
          if let group = groups.first(where: { $0.row == index }) {
            groupHeader(group)
          }
          resultRow(item, at: index, checked: checked)
        }
      }
      .background(alignment: .topLeading) {
        if model.selection >= model.pinnedRows { highlight }
      }
      .padding(Self.inset)
    }
    .scrollIndicators(.automatic)
    // ⌘1–9 从第一条看得见的行起编（U9）：记下滚到哪了；列表被空状态换掉时回顶（新建的列表从顶上开始）
    .onScrollGeometryChange(for: CGFloat.self) {
      $0.visibleRect.minY
    } action: { _, top in
      model.listTop = top
    }
    .onDisappear { model.listTop = 0 }
    // 选中跟随滚动（共用 ListReveal，第 10 批）：选中换了、或结果换了都重新露出选中行。新结果时选中回到第 0 行，
    // 露出第 0 行（连分组标题）就是回到顶部；文件结果后续批次保留了用户选的那行时露出那行。上下都留一格内缩
    .modifier(
      RevealsSelection(
        position: $position, key: RevealKey(selection: model.selection, results: model.results),
        motion: model.selectionMotion, coveredTop: Self.inset, inset: Self.inset
      ) { Self.span(ofRow: model.selection, in: model) }
    )
  }

  /// 一行结果：样子、点按 / 拖出去、右键、读屏的动作。checked：勾着的（多选时，拍板 3A：能勾的行首一个勾选圆，
  /// 不能勾的留同样宽的空位，图标还是一条竖线）
  private func resultRow(_ item: LauncherItem, at index: Int, checked: Set<String>) -> some View {
    let isSelected = index == model.selection
    let row = LauncherRow(
      item: item, number: index - shortcutBase,
      showsShortcut: showsShortcuts && (0..<9).contains(index - shortcutBase),
      isSelected: isSelected, isArmed: model.isArmed(item),
      alternate: isSelected ? model.alternateSubtitle(for: item) : nil,
      hotKey: isSelected ? item.hotKeyAction.flatMap(model.boundHotKey)?.display : nil,
      check: checked.isEmpty
        ? nil
        : !model.isCheckable(item)
          ? .blank : checked.contains(item.id) ? .checked : .unchecked,
      hoverReset: hoverReset, go: model.goToPath, toggleHidden: model.togglePathHidden
    )
    .frame(height: rowHeight(item))
    .contentShape(.rect)
    return Group {
      if model.isPathRow(item) {
        // 文件、文件夹能拖到别的 App（issue #114）：按钮把按下整个接走、拖不出去，换成 RowPress，点按照旧；
        // 读屏的「按钮」和「按下」自己补
        row
          .modifier(
            RowPress(bounds: CGSize(width: .infinity, height: rowHeight(item))) {
              beginDrag(item)
            } click: {
              model.click(item)
            }
          )
          .accessibilityAddTraits(.isButton)
          .accessibilityAction { model.click(item) }
      } else {
        Button {
          model.click(item)
        } label: {
          row
        }
        .buttonStyle(.plain)
      }
    }
    // 右键和 ⌘K 同一份动作（体检 C8）；包成视图：菜单打开时才算，不在每次画行时建一遍
    .contextMenu { ActionContextMenu { model.contextActions(for: item) } }
    .accessibilityActions { accessibilityActions(for: item) }
  }

  /// 拖一行（勾着的一起）到别的 App：东西和「拷贝文件」写进剪贴板的同一份，只给拷贝（ClipDrag）；
  /// 拖着的时候面板留着，放成了才收
  private func beginDrag(_ item: LauncherItem) {
    let files = model.dragged(from: item).map { URL(filePath: $0.target) }
    hoverReset += 1
    ClipDrag.begin(Paster.items(files: files), previews: [Self.dragPreview(item)]) { [model] in
      model.didDrop(item)
    }
  }

  /// 指针下的预览：这一行的图标 + 标题（同剪贴板的行）；勾了几个时 AppKit 自己标个数
  static func dragPreview(_ item: LauncherItem, colorScheme: ColorScheme? = nil) -> NSImage? {
    ClipDrag.preview(item.title, colorScheme: colorScheme) {
      Image(nsImage: LauncherIcons.known(item.target, type: item.contentType))
        .resizable().frame(width: 24, height: 24)
    }
  }

  /// 分组标题：高度必须正好是 groupHeight（高亮和面板高度都按它算）。缩进 10 = 行内边距（和行图标同一条左边线），
  /// 贴底留 2；翻译历史的分组标题同样的摆法（HistoryView.header）
  private func groupHeader(_ group: LauncherModel.Group) -> some View {
    Text(group.title)
      .font(.system(size: 11, weight: .semibold))
      .foregroundStyle(Style.metaText)
      .padding(.leading, 10)
      .padding(.bottom, 2)
      .frame(
        maxWidth: .infinity, minHeight: Self.groupHeight, maxHeight: Self.groupHeight,
        alignment: .bottomLeading
      )
      .accessibilityAddTraits(.isHeader)
  }

  /// VoiceOver 的动作（体检 B37）：按一下行只是选中，这里给直接执行的；和 ⌘K 调的是同一批方法
  @ViewBuilder private func accessibilityActions(for item: LauncherItem) -> some View {
    Button(String(localized: model.primaryAction(for: item).title)) { model.execute(item) }
    if let secondary = model.commandReturnAction(for: item) {
      Button(String(localized: secondary.title)) { model.commandReturn(item) }
    }
    if let copy = model.copyTitle(for: item) {
      Button(String(localized: copy)) { model.copy(item) }
    }
    if model.canFavorite(item) {
      Button(model.isFavorite(item) ? "取消收藏" : "加入收藏") { model.toggleFavorite(item) }
    }
    if model.isCommon(item) {
      Button("从常用中移除") { model.forget(item) }
    }
  }

  /// 一块中性高亮，按前缀和定位，在行间滑动（不用 matchedGeometryEffect：LazyVStack 回收行时会跳）
  @ViewBuilder private var highlight: some View {
    if let selected = model.selectedItem {
      let offset = Self.offset(ofRow: model.selection, in: model)
      let height = rowHeight(selected)
      let shape = RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous)
      shape
        .fill(Style.selectedFill)
        .overlay { shape.contrastSelectionBorder() }
        .frame(height: height)
        .offset(y: offset)
        .animation(model.selectionMotion.animation(reduced: reduceMotion), value: model.selection)
        .animation(nil, value: model.results)
      // ⌘Y 预览从选中行长出来：按同样的前缀和报它在窗口里的位置，只报列表可见区里的部分（滚出去的不当起点）；
      // 按选中项换一个新视图，一出现就报终点位置（同剪贴板的透镜）
      Color.clear
        .frame(height: height)
        .onGeometryChange(for: CGRect.self) { proxy in
          let global = proxy.frame(in: .global)
          let visible = CGRect(origin: .zero, size: proxy.size)
            .intersection(proxy.bounds(of: .scrollView) ?? .infinite)
          return visible.isEmpty ? .null : visible.offsetBy(dx: global.minX, dy: global.minY)
        } action: { rect in
          model.rowFrame = rect.isNull ? nil : (selected.id, rect)
        }
        .offset(y: offset)
        .onDisappear { if model.rowFrame?.id == selected.id { model.rowFrame = nil } }
        .id(selected.id)
    }
  }

  /// ⌘K 动作菜单：从右下角放大出来（转场在 ActionMenu 里），锚在底栏「操作 ⌘K」的上方、右缘对着 ⌘K 键帽
  /// （= 底栏的右内边距 16）。空结果用 ActionMenu 默认的「没有匹配的操作」。
  /// 要撑高面板时是瞬间长高（AppDelegate 的 resize 在菜单开着时不动画），菜单一出来就在最终位置
  private var actionMenu: some View {
    ZStack(alignment: .bottomTrailing) {
      if model.showsActions {
        ActionMenu(
          items: model.filteredActions, selection: model.actionSelection,
          maxRows: Self.visibleRows, onHover: { model.actionSelection = $0 }, onRun: model.run
        )
        .padding(.trailing, 16)
        .padding(.bottom, Self.barHeight + 4)
      }
    }
    .animation(
      Style.Motion.snap.animation(reduced: reduceMotion) ?? .easeOut(duration: Style.fadeIn),
      value: model.showsActions)
  }

  /// 底栏（N8）：左边选中项的种类（有就地提示时换成提示），右边主动作 ↩ 和「操作 ⌘K」，都能点（字用 primary；种类名是
  /// 状态，secondary：mac-whisker §3「面板里共用的几件」），两个按钮之间不画竖线（同剪贴板）。没有选中项时空着
  /// （有新版本时只剩「更新到 x」）
  private var bar: some View {
    HStack(spacing: 12) {
      if model.review != nil {
        reviewBar
      } else if let output = model.output {
        outputBar(output)
      } else if model.hotKeyEdit != nil {
        hotKeyBar
      } else {
        resultBar
      }
    }
    .animation(Style.Motion.settle.animation(reduced: reduceMotion), value: model.notice)
    .font(.system(size: 12))
    .lineLimit(1)
    .buttonStyle(.plain)
    // 左右 16 = 列表四周内缩 6 + 行内边距 10：和行图标、行右缘共用左右边线
    .padding(.horizontal, 16)
    .frame(height: Self.barHeight)
    .overlay(alignment: .top) { Hairline() }
  }

  /// 看脚本全文时的底栏：左边写这是什么，右边「运行 ↩」「返回 Esc」
  @ViewBuilder private var reviewBar: some View {
    HStack(spacing: 10) {
      KindTile(
        symbol: "exclamationmark.shield.fill", color: Color(nsColor: .systemOrange), size: 16
      )
      .frame(width: 24)
      Text("从网上下载的脚本").foregroundStyle(.secondary)
    }
    .accessibilityElement(children: .combine)
    Spacer(minLength: 8)
    // 读到之前、看不全、藏着字符时按了也不跑：画成不能点的（mac-whisker §3「状态」）
    let runnable = model.review.map { $0.isRunnable && $0.isSettled } == true
    Button(action: model.approveReview) {
      HStack(spacing: 6) {
        Text("运行")
        KeyCap("↩", primary: runnable).accessibilityHidden(true)
      }
    }
    .disabled(!runnable)
    .opacity(runnable ? 1 : Style.disabledOpacity)
    .accessibilityLabel("运行")
    Button(action: model.cancelReview) {
      HStack(spacing: 6) {
        Text("返回")
        KeyCap("Esc")
      }
    }
    .accessibilityLabel("返回")
  }

  /// 全文输出那一页的底栏：跑完是「粘贴 ↩」「复制 ⌘C」「返回 Esc」，还在跑时只有「停止 Esc」
  @ViewBuilder private func outputBar(_ output: LauncherModel.ScriptOutput) -> some View {
    HStack(spacing: 10) {
      KindTile(symbol: "terminal.fill", color: Style.Family.command, size: 16)
        .frame(width: 24)
      Text("脚本输出").foregroundStyle(.secondary)
    }
    .accessibilityElement(children: .combine)
    Spacer(minLength: 8)
    if output.isRunning {
      Button(action: model.closeOutput) {
        HStack(spacing: 6) {
          Text("停止")
          KeyCap("Esc")
        }
      }
      .accessibilityLabel("停止")
    } else {
      if !output.text.isEmpty {
        Button(action: model.pasteOutput) {
          HStack(spacing: 6) {
            Text("粘贴")
            KeyCap("↩", primary: true).accessibilityHidden(true)
          }
        }
        .accessibilityLabel("粘贴")
        Button(action: model.copyOutput) {
          HStack(spacing: 6) {
            Text("复制")
            KeyCap("⌘C")
          }
        }
        .accessibilityLabel("复制")
      }
      if model.canRerunOutput {
        Button(action: model.rerunOutput) {
          HStack(spacing: 6) {
            Text("重跑")
            KeyCap("⌘R")
          }
        }
        .accessibilityLabel("重跑")
      }
      Button(action: model.closeOutput) {
        HStack(spacing: 6) {
          Text("返回")
          KeyCap("Esc")
        }
      }
      .accessibilityLabel("返回")
    }
  }

  /// 录快捷键那一页的底栏：撞了键时「改给这个 ↩」，「返回 Esc」
  @ViewBuilder private var hotKeyBar: some View {
    HStack(spacing: 10) {
      KindTile(symbol: "keyboard", color: Style.Family.keyboard, size: 16)
        .frame(width: 24)
      Text("设置快捷键").foregroundStyle(.secondary)
    }
    .accessibilityElement(children: .combine)
    Spacer(minLength: 8)
    if let reassign = model.hotKeyNote?.reassign {
      Button(action: reassign) {
        HStack(spacing: 6) {
          Text("改给这个")
          KeyCap("↩", primary: true).accessibilityHidden(true)
        }
      }
      .accessibilityLabel("改给这个")
    }
    Button(action: model.closeHotKeyEdit) {
      HStack(spacing: 6) {
        Text("返回")
        KeyCap("Esc")
      }
    }
    .accessibilityLabel("返回")
  }

  @ViewBuilder private var resultBar: some View {
    if let notice = model.notice {
      BarNoticeView(notice: notice, undo: model.undoForget)
        .transition(reduceMotion ? .opacity : AnyTransition(.blurReplace))
        .id(notice)
    }
    let checkedCount = model.checkedItems.count
    if checkedCount > 0, model.notice == nil {
      // 多选：左边「已选 N 个」（只算看得见的勾），「取消 Esc」
      HStack(spacing: 12) {
        Text("已选 \(checkedCount) 个").foregroundStyle(.secondary).lineLimit(1)
        Button {
          model.checked = []
        } label: {
          HStack(spacing: 6) {
            Text("取消").lineLimit(1)
            KeyCap("Esc")
          }
          .contentShape(.rect)
        }
        .accessibilityLabel("取消多选")
      }
      .transition(reduceMotion ? .opacity : AnyTransition(.blurReplace))
    } else if let selected = model.selectedItem, model.notice == nil {
      // 色块放进和行图标一样宽的格子、间距同行：中心对上结果行的图标那一列，字对上行的标题（产品体检 V7）
      HStack(spacing: 10) {
        KindTile(symbol: selected.familySymbol, color: selected.familyColor, size: 16)
          .frame(width: 24)
        Text(selected.kindTitle).foregroundStyle(.secondary)
      }
      .accessibilityElement(children: .combine)
      .transition(reduceMotion ? .opacity : AnyTransition(.blurReplace))
    }
    // 有新版本：种类后面常驻「更新到 x」（没有选中项时也在）；就地提示出来时让开
    if model.notice == nil { UpdateBarHint { model.hidePanel() } }
    Spacer(minLength: 8)
    if checkedCount > 0 {
      let primary = String(localized: model.checkedPrimaryTitle)
      Button(action: { model.runChecked() }) {
        HStack(spacing: 6) {
          Text(primary)
          KeyCap("↩", primary: true).accessibilityHidden(true)
        }
      }
      .accessibilityLabel(primary)
      Button(action: model.toggleActions) {
        HStack(spacing: 6) {
          Text("操作")
          KeyCap("⌘K")
        }
      }
      .accessibilityLabel("操作")
    } else if let selected = model.selectedItem {
      let primary = String(localized: model.primaryAction(for: selected).title)
      // 等着再按一次确认、强制退出：字和 ↩ 键帽换危险色（mac-whisker §3「危险色」）
      let danger = model.isDangerous(selected, commandKey: false)
      // 参数没填够：↩ 只响提示音，不画成该按的主按钮（只提示键位，同 secondary 的那种）
      let inert = model.isMissingArguments(selected)
      Button {
        model.execute(selected)
      } label: {
        HStack(spacing: 6) {
          Text(primary)
            .foregroundStyle(
              danger
                ? AnyShapeStyle(Style.danger)
                : inert ? AnyShapeStyle(.secondary) : AnyShapeStyle(.foreground))
          KeyCap("↩", primary: !inert, danger: danger).accessibilityHidden(true)
        }
      }
      .accessibilityLabel(primary)
      Button(action: model.toggleActions) {
        HStack(spacing: 6) {
          Text("操作")
          KeyCap("⌘K")
        }
      }
      .accessibilityLabel("操作")
    }
  }
}

/// 脚本的一整页（启动器里原地换掉列表）：从网上下载的脚本第一次跑之前的全文（拍板 B5），全文输出的脚本的输出（B1）。
/// 标题和一行小字、可选的一句提示（橙色 / 红字）、等宽字的正文（能滚、能选，↑↓ / PageUp / PageDown 跟着模型的
/// pageScroll 滚：焦点一直在搜索框里）；正文没有时写 placeholder。输出边跑边长时（follows）正文跟着最后一行走，
/// 往上翻了就不跟、翻回底部再跟（第三轮 A1）
private struct ScriptPageView: View {
  let title: String
  let subtitle: String
  /// 跑着的：小字后面接「已 12 秒」
  var since: Date?
  let note: String?
  let noteColor: Color
  let text: String?
  /// 认了颜色的正文（输出那一页，ScriptTerminal）；有它就不用 text
  var styled: AttributedString?
  let placeholder: String
  /// 正文上面一句橙色的（没显示全、藏着字符、输出只显示了一部分）
  var warning: String?
  /// 正文的读屏名
  let label: String
  let scroll: LauncherModel.PageScroll
  /// 正文变长时，原来在底部就跟到新的底部
  var follows = false
  @State private var position = ScrollPosition(edge: .top)
  @State private var geometry: ScrollGeometry?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  /// 面板收起、被挡住时计时不走（脚本照样跑；2026-12-09 设置焕新 5b E6）
  @State private var visible = true

  var body: some View {
    VStack(alignment: .leading, spacing: 10) {
      VStack(alignment: .leading, spacing: 2) {
        Text(title).font(.system(size: 14, weight: .medium)).lineLimit(1)
        Group {
          if let since {
            // 一秒换一次的普通文字（不做数字滚动的过渡，开销很小）；面板收起、被挡住时停
            TimelineView(.animation(minimumInterval: 1, paused: !visible)) { context in
              Text(subtitle + " " + Self.elapsed(context.date.timeIntervalSince(since)))
            }
            .background(WindowVisibility(visible: $visible))
          } else {
            Text(subtitle)
          }
        }
        .font(.system(size: 12))
        .foregroundStyle(.secondary)
        .lineLimit(1)
        .truncationMode(.middle)
      }
      if let note {
        Text(note)
          .font(.system(size: 12))
          .foregroundStyle(noteColor)
          .fixedSize(horizontal: false, vertical: true)
      }
      // 限制（没看全、藏着字符）不是错误、也不是危险操作：同设置页的提醒用橙色（mac-whisker §3）
      if let warning {
        Text(warning)
          .font(.system(size: 12))
          .foregroundStyle(Color(nsColor: .systemOrange))
          .fixedSize(horizontal: false, vertical: true)
      }
      ScrollView {
        Group {
          if let styled { Text(styled) } else { Text(text ?? placeholder) }
        }
        .font(.system(size: 12, design: .monospaced))
        .lineSpacing(2)
        .foregroundStyle(text == nil && styled == nil ? .secondary : .primary)
        .textSelection(.enabled)
        .frame(maxWidth: .infinity, alignment: .topLeading)
        .padding(10)
      }
      .scrollPosition($position)
      .onScrollGeometryChange(for: ScrollGeometry.self) {
        $0
      } action: { old, new in
        geometry = new
        // 正文长了、之前停在底部（差 4 pt 以内）：跟到新的底部
        if follows, new.contentSize.height > old.contentSize.height,
          old.contentOffset.y >= old.contentSize.height - old.containerSize.height - 4
        {
          position.scrollTo(edge: .bottom)
        }
      }
      .onChange(of: scroll) { _, scroll in move(scroll.step) }
      .background(Style.hoverFill, in: .rect(cornerRadius: Style.Radius.card, style: .continuous))
      .accessibilityLabel(text == nil && styled == nil ? placeholder : label)
    }
    .padding(.horizontal, 16)
    .padding(.vertical, 12)
  }

  /// 「已 12 秒」「已 2 分 5 秒」
  static func elapsed(_ interval: TimeInterval) -> String {
    let seconds = max(Int(interval), 0)
    return seconds < 60
      ? String(localized: "已 \(seconds) 秒")
      : String(localized: "已 \(seconds / 60) 分 \(seconds % 60) 秒")
  }

  /// ±1 一小段（三行），±2 一屏（留一行接上）
  private func move(_ step: Int) {
    guard let geometry, step != 0 else { return }
    let page = max(geometry.containerSize.height - 24, 48)
    let delta = (abs(step) == 1 ? 48 : page) * (step < 0 ? -1 : 1)
    let bottom = max(geometry.contentSize.height - geometry.containerSize.height, 0)
    let target = min(max(geometry.contentOffset.y + delta, 0), bottom)
    withAnimation(reduceMotion ? nil : Style.Curve.scroll) { position.scrollTo(y: target) }
  }
}

/// ⌘Y 快速查看（体检 C7）：选中文件的 Quick Look 预览（和剪贴板 ⌘Y 大卡同一个单文件视图 QuickLookFile），
/// 浮层从选中行长出来、⌘Y / Esc 缩回；跟着启动器里的选中项换文件，选中的不是文件时写一句话
struct LauncherQuickLookView: View {
  let model: LauncherModel

  var body: some View {
    if model.showsQuickLookContent, let url = model.quickLookURL {
      QuickLookFile(url: url)
        .clipShape(.rect(cornerRadius: Style.Radius.card, style: .continuous))
        .padding(6)
    } else if model.showsQuickLookContent {
      Text("没有可预览的文件")
        .font(.system(size: 13))
        .foregroundStyle(.secondary)
        .frame(maxWidth: .infinity, maxHeight: .infinity)
    }
  }
}

/// 就地设快捷键那一页：那一行原样（不能点），下面一句话 + 录制框。按键都归录制框；离开这一页由模型停掉它（HotKeyEdit.session）
private struct LauncherHotKeyPage: View {
  let edit: LauncherModel.HotKeyEdit
  let center: HotKeyCenter
  @Binding var note: HotKeyNote?
  let onBack: () -> Void

  var body: some View {
    VStack(spacing: 0) {
      LauncherRow(
        item: edit.item, number: 0, showsShortcut: false, isSelected: true, isArmed: false,
        alternate: nil, hotKey: nil, hoverReset: 0
      )
      .frame(height: LauncherPanelView.rowHeight)
      HStack(spacing: 12) {
        // 「改给这个」在底栏（键盘按 ↩），这里只写和谁撞了
        Text(problem ?? String(localized: "在哪个 App 里按下它都管用"))
          .font(.system(size: 12))
          .foregroundStyle(
            problem == nil
              ? AnyShapeStyle(.secondary) : AnyShapeStyle(Color(nsColor: .systemOrange))
          )
          .lineLimit(3)
          .frame(maxWidth: .infinity, alignment: .leading)
        HotKeyRecorder(target: edit.target, center: center, message: $note, onEscape: onBack)
          .environment(edit.session)
      }
      .padding(.horizontal, 10)
      .frame(maxHeight: .infinity)
    }
    .padding(LauncherPanelView.inset)
  }

  /// 录制时的提示，再是录上了却没注册上的原因
  private var problem: String? {
    if let note { return note.text }
    return switch edit.target {
    case .global(let action): center.failureMessage(for: action)
    case .command(let id, _): center.failureMessage(forCommand: id)
    default: nil
    }
  }
}

private struct LauncherRow: View {
  let item: LauncherItem
  /// ⌘N 的 N − 1：从第一条看得见的行起编（U9）；看不见数字的行可能是负的
  let number: Int
  let showsShortcut: Bool
  let isSelected: Bool
  /// 不可撤销的系统命令等着再按一次：副标题（确认提示）用危险色（Style.danger，和 macOS 的破坏性按钮同色）
  let isArmed: Bool
  /// 按住修饰键时的替代动作说明（只有选中行有）：换掉副标题，计算结果换掉算式
  let alternate: String?
  /// 选中的内置动作当前的全局快捷键（N10，没设就是 nil）
  let hotKey: String?
  /// 多选（拍板 3A，同剪贴板面板）时行首那一格；nil = 不在多选
  var check: CheckMark? = nil
  /// 变了就去掉悬停底：拖着的时候追踪区不发「移出」，放成了面板直接收走，不清的话再呼出时底色还画在那一行（列表留着，拍板 1A）
  let hoverReset: Int
  /// 路径模式：点面包屑的一截、文件夹行尾的箭头（搜索框换成它）；点那只眼睛
  var go: (String) -> Void = { _ in }
  var toggleHidden: () -> Void = {}

  enum CheckMark {
    case unchecked, checked
    /// 这一行不能勾：留同样宽的空位，图标还是一条竖线
    case blank
  }
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  /// 悬停（没选中的行铺 fill.hover，0.10 s 淡入；浮层不激活本 App，SwiftUI 的 onHover 不可靠，用 HoverTracker）
  @State private var hovered = false

  var body: some View {
    HStack(spacing: 10) {
      if let check {
        Image(systemName: check == .checked ? "checkmark.circle.fill" : "circle")
          .font(.system(size: 15))
          .foregroundStyle(check == .checked ? Style.brand : .secondary)
          .contentTransition(.symbolEffect(.replace))
          .opacity(check == .blank ? 0 : 1)
          .accessibilityHidden(true)
      }
      // 隐藏的项淡一点（同访达）
      icon.opacity(isHidden ? 0.5 : 1)
      if item.kind == .calculation {
        if let alternate {
          Text(alternate).font(.system(size: 13)).lineLimit(1)
        } else {
          Text(item.target)
            .font(.system(size: 13, design: .monospaced))
            .foregroundStyle(.secondary)
            .lineLimit(1)
        }
        Image(systemName: "arrow.right")
          .font(.system(size: 11, weight: .semibold))
          .foregroundStyle(.tertiary)
        // 大字按千分位分组、单位换算带单位（体检 D11）；粘贴的是不分组的 payload
        // 换字只淡入淡出、不用 numericText / interpolate：那两种每变一次都逐帧重画变形、带模糊的字，画出来的字形位图
        // 留在系统的字形缓存里不还，用得越多常驻内存越高（2026-12-09 泄漏探针，mac-whisker §8）
        Text(item.title)
          .font(.system(size: 28, weight: .semibold, design: .rounded))
          .monospacedDigit()
          .contentTransition(.opacity)
          .lineLimit(1)
          .minimumScaleFactor(0.5)
          .animation(Style.Motion.snap.animation(reduced: reduceMotion), value: item.title)
      } else if case .current = item.pathRole {
        PathCrumbs(crumbs: PathBrowser.crumbs(of: item.target), title: item.title, go: go)
        if let alternate {
          Text(alternate).font(.system(size: 13)).lineLimit(1)
        }
      } else {
        // port 的标题是端口号、ip 的是地址：等宽数字，后面的副标题才成一列
        (item.isPort || item.kind == .ip ? Text(item.title).monospacedDigit() : Text(item.title))
          .font(.system(size: 14, weight: .medium))
          .foregroundStyle(isHidden ? .secondary : .primary)
          .lineLimit(1)
          .layoutPriority(1)
        if let subtitle = alternate ?? (item.subtitle.isEmpty ? nil : item.subtitle) {
          Text(subtitle)
            .font(.system(size: 13))
            .foregroundStyle(
              isArmed
                ? AnyShapeStyle(Style.danger)
                : alternate == nil ? AnyShapeStyle(.secondary) : AnyShapeStyle(.primary)
            )
            .lineLimit(1)
            .truncationMode(.middle)
            // 长标题把它挤到只剩半个字时至少留出「历…」那么宽（U9）
            .frame(minWidth: 44, alignment: .leading)
        }
      }
      Spacer(minLength: 8)
      // 行尾的快捷键和类型标签不被压缩（U9：长网页标题会把它们挤没），挤的是标题和副标题
      if let hotKey, !showsShortcut {
        KeyCombo(hotKey).fixedSize().accessibilityLabel("快捷键 \(hotKey)")
      }
      kind.fixedSize()
    }
    .padding(.horizontal, 10)
    .frame(maxHeight: .infinity)
    .background(
      check == .checked
        ? Style.brand.opacity(0.14) : hovered && !isSelected ? Style.hoverFill : .clear,
      in: .rect(cornerRadius: Style.Radius.card, style: .continuous)
    )
    .background {
      HoverTracker { inside in withAnimation(Style.Curve.hover) { hovered = inside } }
    }
    .onChange(of: hoverReset) { hovered = false }
    .accessibilityElement(children: .combine)
    .accessibilityAddTraits(isSelected ? .isSelected : [])
    .accessibilityValue(check == .checked ? String(localized: "已勾选") : "")
  }

  @ViewBuilder private var icon: some View {
    if let emoji = item.presetEmoji {
      // 状态屏的状态、提醒：它的表情（静止画面）；没选的是家族色块
      StatusPresetIcon(symbol: emoji)
    } else if item.contentType?.conforms(to: .volume) == true {
      // 宗卷（eject 列出来的）：磁盘色块，不读宗卷本身取图标（按类型取是个文件夹，读宗卷可能要授权）
      KindTile(symbol: item.tileSymbol, color: item.familyColor)
    } else if item.kind == .path, item.contentType?.conforms(to: .application) != false {
      // 路径的行里的 App、不知道类型的（收藏、常用还原出来的）：按路径取图标，在主线程外读
      PathIcon(path: item.target, type: item.contentType)
    } else if let type = item.contentType {
      Image(nsImage: LauncherIcons.icon(for: type)).resizable().frame(width: 24, height: 24)
    } else if item.kind == .app || item.kind == .path,
      let image = LauncherIcons.icon(for: item.target)
    {
      Image(nsImage: image).resizable().frame(width: 24, height: 24)
    } else if let path = item.process?.app?.path, let image = LauncherIcons.icon(for: path) {
      // port 列的程序坞 App：它自己的图标（列的时候已经从 NSRunningApplication 放进缓存，不读 App 包）
      Image(nsImage: image).resizable().frame(width: 24, height: 24)
    } else if let path = item.menuItem?.appPath, let image = LauncherIcons.icon(for: path) {
      // 前台 App 的菜单项（N3）：那个 App 的图标
      Image(nsImage: image).resizable().frame(width: 24, height: 24)
    } else if [.menuBarItem, .window].contains(item.kind), let path = item.payload,
      let image = LauncherIcons.icon(for: path)
    {
      // 菜单栏图标 / 它菜单里的项（菜单栏收纳 D9）：那个 App 的图标
      Image(nsImage: image).resizable().frame(width: 24, height: 24)
    } else if item.isSettingsPane,
      let image = LauncherIcons.icon(for: AppCatalog.systemSettingsPath)
    {
      Image(nsImage: image).resizable().frame(width: 24, height: 24)
    } else if let icon = item.scriptIcon {
      ScriptIconView(
        icon: icon, fallback: KindTile(symbol: item.tileSymbol, color: item.familyColor))
    } else if item.kind == .url || item.kind == .search, let host = SiteIcons.host(of: item.target)
    {
      SiteIcon(host: host, fallback: KindTile(symbol: item.tileSymbol, color: item.familyColor))
    } else {
      KindTile(symbol: item.tileSymbol, color: item.familyColor)
    }
  }

  private var isHidden: Bool { item.pathRole == .entry(hidden: true) }

  /// 右侧平时是什么：类型；路径模式里是能点的——面包屑那一行是隐藏项的眼睛，文件夹是进去的箭头，文件空着（图标已经说了）
  @ViewBuilder private var typeLabel: some View {
    switch item.pathRole {
    case .current(let showsHidden):
      if let showsHidden {
        PathButton(
          name: showsHidden
            ? String(localized: "不列隐藏的项目（⇧⌘.）") : String(localized: "列出隐藏的项目（⇧⌘.）"),
          action: toggleHidden
        ) {
          Image(systemName: showsHidden ? "eye" : "eye.slash")
            .font(.system(size: 13))
            .contentTransition(.symbolEffect(.replace))
            .frame(width: 28)
        }
        .padding(.trailing, -6)
      }
    case .entry:
      if item.contentType == .folder, let inside = item.completion {
        PathButton(name: String(localized: "进入（Tab）"), action: { go(inside) }) {
          Image(systemName: "chevron.right")
            .font(.system(size: 11, weight: .semibold))
            .frame(width: 28)
        }
        .padding(.trailing, -6)
      }
    case nil: Text(item.kindTitle)
    }
  }

  /// 右侧：类型标签；按住 ⌘ 时依次换成 ⌘1–9 键帽（每行错开 15 ms）
  private var kind: some View {
    ZStack(alignment: .trailing) {
      typeLabel
        .font(.system(size: 12))
        .foregroundStyle(Style.metaText)
        .opacity(showsShortcut ? 0 : 1)
      KeyCap("⌘\(number + 1)")
        .opacity(showsShortcut ? 1 : 0)
        .scaleEffect(showsShortcut ? 1 : 0.9)
    }
    .animation(
      reduceMotion
        ? Style.Curve.fadeIn : Style.Curve.fadeIn.delay(Double(max(number, 0)) * 0.015),
      value: showsShortcut)
  }
}

/// 路径模式第一行的面包屑：点哪一截就去哪一级，最后一截（粗体）是现在这个文件夹。放不下时从前面省，「…」去省掉的最后一级
private struct PathCrumbs: View {
  let crumbs: [PathBrowser.Crumb]
  /// 最后一截写的名字（根目录是磁盘名）
  let title: String
  let go: (String) -> Void

  var body: some View {
    ViewThatFits(in: .horizontal) {
      ForEach(crumbs.indices, id: \.self) { start in
        HStack(spacing: 0) {
          if start > 0 { crumb(crumbs[start - 1]) { Text(verbatim: "…") } }
          ForEach(crumbs[start..<(crumbs.count - 1)], id: \.query) { item in
            crumb(item) {
              if item.query == "/" { Image(systemName: "internaldrive") } else { Text(item.name) }
            }
          }
          Text(title)
            .font(.system(size: 14, weight: .semibold))
            .lineLimit(1)
            .padding(.horizontal, 5)
            .accessibilityValue("当前文件夹")
        }
      }
    }
    // 每一截的悬停底左右各多 5：字还是和下面各行的标题对齐
    .padding(.leading, -5)
  }

  private func crumb(_ item: PathBrowser.Crumb, @ViewBuilder label: () -> some View) -> some View {
    HStack(spacing: 0) {
      PathButton(
        name: item == crumbs.dropLast().last
          ? String(localized: "返回「\(item.name)」（⌘↑）") : item.query,
        action: { go(item.query) }
      ) {
        label().font(.system(size: 13)).lineLimit(1).fixedSize().padding(.horizontal, 5)
      }
      Image(systemName: "chevron.right")
        .font(.system(size: 9, weight: .semibold))
        .foregroundStyle(.tertiary)
        .accessibilityHidden(true)
    }
  }
}

/// 路径模式行里能点的小块（面包屑的一截、进文件夹的箭头、隐藏项的眼睛）：平时淡，悬停铺底、变深
private struct PathButton<Label: View>: View {
  /// 悬停提示和读屏的名字
  let name: String
  let action: () -> Void
  @ViewBuilder let label: Label
  @State private var hovered = false

  var body: some View {
    Button(action: action) {
      label
        .foregroundStyle(hovered ? .primary : .secondary)
        .frame(minHeight: 24)
        .background(
          hovered ? Style.hoverFill : .clear,
          in: .rect(cornerRadius: Style.Radius.control, style: .continuous)
        )
        .contentShape(.rect)
    }
    .buttonStyle(.plain)
    .background {
      HoverTracker { inside in withAnimation(Style.Curve.hover) { hovered = inside } }
    }
    .help(name)
    .accessibilityLabel(name)
  }
}

extension LauncherItem {
  /// 系统设置的一个面板（体检 D9）：kind 是 .url，右侧写「设置」、图标是系统设置的
  fileprivate var isSettingsPane: Bool { kind == .url && AppCatalog.isSettingsPane(target) }

  /// port 列的端口行（目标是「PID:端口」；kill 的进程行目标只有 PID）
  fileprivate var isPort: Bool { kind == .process && target.contains(":") }

  /// 「添加…插件」那一行是哪个插件的页（色块、符号取它的）
  fileprivate var pluginPage: SettingsPage? {
    Feature(rawValue: String(target.dropFirst(LauncherModel.pluginPrefix.count)))?.page
  }

  /// 设置项那一行在哪一页（色块、符号取它的，同设置窗侧栏的搜索结果；可发现性 S3）
  fileprivate var settingPage: SettingsPage? {
    SettingsItem(rawValue: String(target.dropFirst(LauncherModel.settingPrefix.count)))?.page
  }

  /// 行里种类色块的符号：内置动作用它自己的
  fileprivate var tileSymbol: String {
    switch kind {
    case .reminder: SettingsPage.reminders.symbol
    case .prompt where target.hasPrefix("reminder-"): SettingsPage.reminders.symbol
    case .prompt where target.hasPrefix(LauncherModel.pluginPrefix):
      pluginPage?.symbol ?? "puzzlepiece.extension.fill"
    case .prompt where target.hasPrefix(LauncherModel.settingPrefix):
      settingPage?.symbol ?? "gearshape.fill"
    case .prompt where target.hasPrefix(LauncherModel.awakePrefix): SettingsPage.keepAwake.symbol
    case .calculation: "equal"
    case .path where contentType?.conforms(to: .volume) == true: "externaldrive.fill"
    case .prompt where LauncherModel.accessTargets.contains(target): "lock.open.fill"
    case .prompt where target == FileSearch.spotlightTarget: "gearshape.fill"
    case .prompt where target.hasPrefix("file-"): "doc.text.magnifyingglass"
    case .prompt where target.hasPrefix("system-"):
      SystemCommands.Verb(rawValue: String(target.dropFirst("system-".count)))?.symbol ?? "power"
    case .prompt where target == "translate-fy": SettingsPage.translate.symbol
    case .prompt where target == ExchangeRates.promptTarget: "equal"
    case .prompt where target.hasPrefix(ExchangeRates.suggestionPrefix): "banknote"
    case .search, .prompt: "magnifyingglass"
    case .menuItem: "filemenu.and.selection"
    case .menuBarItem: MenuBarTidy.symbol
    case .window: "macwindow"
    default: symbol
    }
  }

  /// 底栏左边 16 pt 小色块的符号：只看种类，不看具体哪一项
  fileprivate var familySymbol: String {
    switch kind {
    case .app: "square.grid.2x2.fill"
    case .path where contentType?.conforms(to: .volume) == true: "externaldrive.fill"
    case .path: contentType?.conforms(to: .folder) == true ? "folder.fill" : "doc.fill"
    case .action: isStatusPreset ? HotKeyAction.statusScreen.symbol : "command"
    case .system: "power"
    case .translate: SettingsPage.translate.symbol
    case .url where isSettingsPane: "gearshape.fill"
    default: tileSymbol
    }
  }

  /// 功能家族色（mac-whisker §3）：行里的种类色块、底栏左边的小色块
  fileprivate var familyColor: Color {
    switch kind {
    // 内置动作按菜单栏的家族色（体检 A26）：对得上全局热键的用它的，其余用 MenuExtra 的（跟着菜单里所在那一节）
    case .action where isStatusPreset: Style.Family.statusScreen
    case .action where target.hasPrefix("scripts-"): Style.Family.command
    case .action:
      hotKeyAction?.color ?? MenuExtra(rawValue: target)?.color ?? Style.Family.general
    case .translate: Style.Family.translate
    case .prompt where target == "translate-fy": Style.Family.translate
    case .prompt where target == ExchangeRates.promptTarget: Style.Family.keyboard
    case .prompt where target.hasPrefix(ExchangeRates.suggestionPrefix): Style.Family.keyboard
    case .reminder: Style.Family.reminders
    case .prompt where target.hasPrefix("reminder-"): Style.Family.reminders
    case .prompt where target.hasPrefix(LauncherModel.pluginPrefix):
      pluginPage?.color ?? Style.Family.general
    case .prompt where target.hasPrefix(LauncherModel.settingPrefix):
      settingPage?.color ?? Style.Family.general
    case .prompt where target.hasPrefix(LauncherModel.awakePrefix): Style.Family.keepAwake
    case .system, .process, .ip, .script, .scriptResult: Style.Family.command
    case .prompt where target.hasPrefix("system-"): Style.Family.command
    case .url where isSettingsPane: Style.Family.general
    case .url: Style.Family.url
    // 配置 / 授权问题用橙色（Whisker §3 语义色）
    case .prompt where LauncherModel.accessTargets.contains(target): Color(nsColor: .systemOrange)
    case .prompt where target.hasPrefix("file-") || target == FileSearch.spotlightTarget:
      Style.Family.general
    case .search, .prompt: Style.Family.search
    case .calculation: Style.Family.keyboard
    case .clip: Style.Family.clipboard
    case .app, .path: Style.Family.general
    // 菜单项归 App 快捷键插件：它的家族色
    case .menuItem: Style.Family.keyboard
    case .menuBarItem: Style.Family.menuBarTidy
    case .window: Style.Family.dockPreview
    }
  }

  /// 行右侧的类型、底栏左边的种类名、键盘换选中时的播报（显式 key：「提醒」「翻译」「设置」这些短词在别处是页名，
  /// 英文是复数 / 别的说法）
  var kindTitle: String {
    switch kind {
    case .app: String(localized: "launcher.kind.app", defaultValue: "应用", comment: "启动器行右侧的类型")
    case .path where contentType?.conforms(to: .volume) == true:
      String(localized: "launcher.kind.volume", defaultValue: "宗卷", comment: "启动器行右侧的类型")
    case .path:
      contentType.map { FileSearch.kindTitle(path: target, contentType: $0.identifier) }
        ?? String(localized: "launcher.kind.file", defaultValue: "文件", comment: "启动器行右侧的类型")
    case .action:
      isStatusPreset
        ? HotKeyAction.statusScreen.title
        : String(localized: "launcher.kind.command", defaultValue: "命令", comment: "启动器行右侧的类型")
    case .system:
      String(localized: "launcher.kind.system", defaultValue: "系统", comment: "启动器行右侧的类型")
    case .prompt where target.hasPrefix("system-"):
      String(localized: "launcher.kind.system", defaultValue: "系统", comment: "启动器行右侧的类型")
    case .translate:
      String(localized: "launcher.kind.translate", defaultValue: "翻译", comment: "启动器行右侧的类型")
    case .prompt where target == "translate-fy":
      String(localized: "launcher.kind.translate", defaultValue: "翻译", comment: "启动器行右侧的类型")
    // Kitty 自己的设置项（可发现性 S3）和系统设置的页同一个词
    case .url where isSettingsPane, .prompt where target == FileSearch.spotlightTarget,
      .prompt where target.hasPrefix(LauncherModel.settingPrefix):
      String(localized: "launcher.kind.settings", defaultValue: "设置", comment: "启动器行右侧的类型")
    case .url: String(localized: "launcher.kind.url", defaultValue: "网址", comment: "启动器行右侧的类型")
    case .prompt where LauncherModel.accessTargets.contains(target):
      String(localized: "launcher.kind.access", defaultValue: "授权", comment: "启动器行右侧的类型")
    case .prompt where target == ExchangeRates.promptTarget:
      String(localized: "launcher.kind.rates", defaultValue: "汇率", comment: "启动器行右侧的类型")
    case .prompt where target.hasPrefix(ExchangeRates.suggestionPrefix):
      String(localized: "launcher.kind.currency", defaultValue: "货币", comment: "启动器行右侧的类型")
    case .prompt where target.hasPrefix("reminder-"):
      String(localized: "launcher.kind.reminder", defaultValue: "提醒", comment: "启动器行右侧的类型")
    case .prompt where target.hasPrefix(LauncherModel.pluginPrefix):
      String(localized: "launcher.kind.plugin", defaultValue: "插件", comment: "启动器行右侧的类型")
    case .prompt where target.hasPrefix(LauncherModel.awakePrefix):
      String(localized: "launcher.kind.keepAwake", defaultValue: "保持唤醒", comment: "启动器行右侧的类型")
    case .prompt where target.hasPrefix(LauncherModel.choicePrefix):
      String(localized: "launcher.kind.option", defaultValue: "选项", comment: "启动器行右侧的类型")
    case .search, .prompt:
      String(localized: "launcher.kind.search", defaultValue: "搜索", comment: "启动器行右侧的类型")
    // 计算卡不显示副标题：汇率换算的副标题（「人民币 · 11-03 汇率」，ExchangeRates）写在这里，别的是空的
    case .calculation:
      subtitle.isEmpty
        ? String(localized: "launcher.kind.calculation", defaultValue: "计算", comment: "启动器行右侧的类型")
        : subtitle
    case .clip where isSnippetsClip:
      String(localized: "launcher.kind.snippets", defaultValue: "片段", comment: "启动器行右侧的类型")
    case .clip:
      String(localized: "launcher.kind.clipboard", defaultValue: "剪贴板", comment: "启动器行右侧的类型")
    case .process:
      String(localized: "launcher.kind.process", defaultValue: "进程", comment: "启动器行右侧的类型")
    case .ip: String(localized: "launcher.kind.network", defaultValue: "网络", comment: "启动器行右侧的类型")
    case .reminder:
      String(localized: "launcher.kind.reminder", defaultValue: "提醒", comment: "启动器行右侧的类型")
    // 列表结果写了 url / path 的：同网址行、文件行（↩ 打开写在底栏的主动作上，第三轮 B1）
    case .scriptResult:
      switch opens {
      case .url: String(localized: "launcher.kind.url", defaultValue: "网址", comment: "启动器行右侧的类型")
      case .file: String(localized: "launcher.kind.file", defaultValue: "文件", comment: "启动器行右侧的类型")
      case nil: String(localized: "launcher.kind.script", defaultValue: "脚本", comment: "启动器行右侧的类型")
      }
    case .script:
      String(localized: "launcher.kind.script", defaultValue: "脚本", comment: "启动器行右侧的类型")
    case .menuItem:
      String(localized: "launcher.kind.menuItem", defaultValue: "菜单项", comment: "启动器行右侧的类型")
    case .menuBarItem where target.contains("\n"):
      String(localized: "launcher.kind.menuItem", defaultValue: "菜单项", comment: "启动器行右侧的类型")
    case .menuBarItem:
      String(localized: "菜单栏图标")
    case .window:
      String(localized: "launcher.kind.window", defaultValue: "窗口", comment: "启动器行右侧的类型")
    }
  }
}

/// App / 文件图标（按路径缓存，面板每次重绘不重复读）
enum LauncherIcons {
  /// 不是 private：内存探针（MemoryProbeTests）要清空它，量清掉后回落多少
  static let cache = NSCache<NSString, NSImage>()

  /// 文件搜索的结果按类型取：不碰文件本身（桌面 / 文稿 / 下载里的文件读图标可能弹授权框）
  static func icon(for type: UTType) -> NSImage {
    let key = "type:" + type.identifier as NSString
    if let cached = cache.object(forKey: key) { return cached }
    let image = NSWorkspace.shared.icon(for: type)
    cache.setObject(image, forKey: key)
    return image
  }

  /// 已经拿到的图标（正在运行的 App 从 NSRunningApplication 取）：放进缓存，行里就不按路径读文件
  static func remember(_ image: NSImage, for path: String) {
    cache.setObject(image, forKey: path as NSString)
  }

  /// 重扫 App 目录时清掉 App 路径的项：升级换了图标的、卸掉的不再一直显示旧的（第三轮体检 B3）
  static func forget(_ paths: [String]) {
    for path in paths { cache.removeObject(forKey: path as NSString) }
  }

  static func icon(for path: String) -> NSImage? {
    if let cached = cache.object(forKey: path as NSString) { return cached }
    guard FileManager.default.fileExists(atPath: path) else { return nil }
    let image = NSWorkspace.shared.icon(forFile: path)
    cache.setObject(image, forKey: path as NSString)
    return image
  }

  /// 不读文件就给得出的：读过的那个文件自己的图标，没读过是类型图标（没有类型是普通文件的）
  static func known(_ path: String, type: UTType?) -> NSImage {
    cache.object(forKey: path as NSString) ?? icon(for: type ?? .data)
  }

  /// 按路径取图标，在主线程外读（路径可能在卡住的网络盘上，2026-11-18）；不在了是 nil
  static func load(_ path: String) async -> NSImage? {
    if let cached = cache.object(forKey: path as NSString) { return cached }
    guard let picture = await render(path) else { return nil }
    let image = NSImage(cgImage: picture, size: NSSize(width: 24, height: 24))
    cache.setObject(image, forKey: path as NSString)
    return image
  }

  /// 主线程外读一个文件的图标、画成 48 像素见方（24 点 × 2 倍屏）。NSWorkspace 的取图标文档写明哪个线程都能调
  /// （启动台在后台画图标同理；mac-native §3「缩略图」一类）
  @concurrent nonisolated static func render(_ path: String) async -> CGImage? {
    guard FileManager.default.fileExists(atPath: path) else { return nil }
    var rect = CGRect(x: 0, y: 0, width: 48, height: 48)
    return NSWorkspace.shared.icon(forFile: path).cgImage(
      forProposedRect: &rect, context: nil, hints: nil)
  }
}

/// 按路径取的图标：先放类型图标（没有类型是普通文件的），主线程外读到了再换上
private struct PathIcon: View {
  let path: String
  let type: UTType?
  @State private var loaded: (path: String, image: NSImage)?

  var body: some View {
    let image = loaded?.path == path ? loaded?.image : nil
    Image(nsImage: image ?? LauncherIcons.known(path, type: type))
      .resizable().frame(width: 24, height: 24)
      .task(id: path) {
        if let image = await LauncherIcons.load(path) { loaded = (path, image) }
      }
  }
}

/// 选中跟随滚动的触发值：选中的行号或结果列表变了
private struct RevealKey: Equatable {
  let selection: Int
  let results: [LauncherItem]
}

extension LauncherItem {
  /// 列表里的身份：计算结果行跨按键保持同一个（id 含算式，每敲一个字都会变），结果数字才能滚动变化
  fileprivate var rowID: String { kind == .calculation ? "calculation" : id }
}
