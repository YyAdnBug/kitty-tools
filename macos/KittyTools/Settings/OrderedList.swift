// 设置里的有序列表（翻译服务、网页搜索、状态屏的状态，N12；对标 Bob 服务页 / 系统设置「互联网账户」「登录项」）共用的零件：
// 组标题右边的「+」「−」（2026-12-16 拍板 5，原来是列表下面的一条）、列表高度（有几行多高，不在列表里滚）、选中绑定（单击推进、键盘选中）、
// 详情页的页头（40 pt 图标 + 名称 + 状态，放在表单外面、和列表页的页头同一个位置）。
// 分组页脚的说明小字是 SectionFootnote（SettingsWindow.swift，所有设置页共用）。
// 列表本身（List + .onMove 拖动排序、右键菜单与无障碍动作里的上移 / 下移）在各自的 Tab 里。

import SwiftUI

enum OrderedList {
  /// 一行的高度（24 pt 图标、名称 13 + 状态 11 两行，上下各留 4）
  static let rowHeight: CGFloat = 36

  /// 列表区的高度：有几行就多高，整块跟着表单一起滚，列表自己不滚（`orderedListFrame`）。
  /// 别再封顶让它在里面滚：嵌在分组表单里的 List 系统不让滚（macOS 15 实测：没有滚动条，滚轮、scrollRowToVisible
  /// 都不动，写不写 scrollDisabled(false) 一样），封顶之后的行就够不着了（2026-10-03 用户报「新增了列表看不到、
  /// 无法滚动」：原来超过 10 行想在列表里滚，第 11 行起一直看不到）
  static func height(rows: Int) -> CGFloat {
    CGFloat(max(rows, 1)) * rowHeight
  }

  /// 列表的选中绑定：鼠标单击一行 = 推进详情页（N12），↑↓ 只选中（给「−」和 ⌫ 用），↩ 走 primaryAction。
  /// List 在松开鼠标时才改选中（拖动排序、点行里的开关都不改），所以按当前事件是不是 leftMouseUp 区分点击和键盘。
  /// 点击不留选中：留着的话从详情页回来再点同一行，选中没变、setter 不来，就推不进去了
  static func selection(_ selection: Binding<String?>, open: @escaping (String) -> Void)
    -> Binding<String?>
  {
    Binding {
      selection.wrappedValue
    } set: { id in
      if let id, id != selection.wrappedValue, NSApp.currentEvent?.type == .leftMouseUp {
        selection.wrappedValue = nil
        open(id)
      } else {
        selection.wrappedValue = id
      }
    }
  }

  /// 状态副标题的颜色：缺配置时橙色（Whisker §3 配置 / 密钥问题的语义色），否则 secondary
  static func statusStyle(isProblem: Bool) -> Color {
    isProblem ? Color(nsColor: .systemOrange) : Color(nsColor: .secondaryLabelColor)
  }
}

extension View {
  /// 有序列表的排法（三处共用）：有几行就多高、自己不滚（`OrderedList.height`）。还没画过的行系统按最小行高
  /// （默认 24）估高度：给成真实行高，不然列表重建后（从详情页回来）还在可见区上面的行按 24 算，表格比外框矮、
  /// 最后一行下面空出一截，往上滚时下面的行还会跟着跳
  func orderedListFrame(rows: Int) -> some View {
    scrollDisabled(true)
      .environment(\.defaultMinListRowHeight, OrderedList.rowHeight)
      .frame(height: OrderedList.height(rows: rows))
  }
}

/// 列表的「+」「−」，挂在组标题右边（`listEditing`；2026-12-16 拍板 5：原来是列表下面系统样式的一条，挪上来省一行，
/// 列表长的时候不用滚到底才加；系统设置里两种都有，HIG 不规定放哪）。add 是按钮或菜单，只放图标。
/// removeTitle 是 nil 时没有「−」：点一行就推进详情页的列表（提醒、翻译服务、网页搜索、状态屏的状态）鼠标点不出选中，
/// 「−」对鼠标一直是灰的；删除在详情页底部、右键、↑↓ 选中后 ⌫。点一行是选中的名单（App、文件夹、名字）「+ −」并排
struct ListEditBar<Add: View>: View {
  var removeTitle: LocalizedStringResource?
  var canRemove = false
  var remove: () -> Void = {}
  @ViewBuilder let add: Add

  var body: some View {
    // 每格 24 × 20，13 pt medium（同原来列表下面那一条）
    let cell = CGSize(width: 24, height: 20)
    HStack(spacing: 0) {
      add
        .frame(width: cell.width, height: cell.height)
      if let removeTitle {
        Divider().frame(height: 14)
        Button(removeTitle, systemImage: "minus", action: remove)
          .labelStyle(.iconOnly)
          .frame(width: cell.width, height: cell.height)
          .disabled(!canRemove)
          .help(Text(plain: removeTitle))
      }
    }
    .buttonStyle(.borderless)
    .font(.system(size: Style.FontSize.body, weight: .medium))
    .fixedSize()
  }
}

extension View {
  /// 组标题右边挂列表的「+ −」（拍板 5）：标题（InfoHeader / Text，锚点照旧挂在它上面）靠左、按钮贴右。
  /// 读屏和 Tab 键先到标题右边的「+」再进列表
  func listEditing<Bar: View>(@ViewBuilder _ bar: () -> Bar) -> some View {
    HStack(spacing: 8) {
      self
      Spacer(minLength: 8)
      bar()
    }
  }
}

/// 推进去的页（子页、详情页）的页头：一句状态（body；缺配置时橙色）+ 行尾的按钮，和列表页的页头 PageHeader 同一个位置
/// （pageHeaderInsets）。**名字不画**（2026-12-16 用户「title 重复了，只保留顶部的」：名字在工具栏里），只给读屏；
/// 色块只在 showsIcon 时画——这一项自己的图（翻译服务的标志、提醒和状态的表情、网页搜索的网站图标、插件的图标），
/// 子页那种家族色块不画（推进行上已经有）。放在表单外面：`VStack(spacing: 0) { DetailHeader; Form }`。
/// trailing：行尾的按钮（还没存的新提醒的「添加」，产品体检 C4；网页搜索的「+」）；没有的用不带它的那个 init
struct DetailHeader<Icon: View, Trailing: View>: View {
  /// 用户起的名字、别处算好的字传 "\(x)"（TRANSLATION.md 二）
  let title: LocalizedStringResource
  let status: LocalizedStringResource
  var isProblem = false
  var showsIcon = false
  @ViewBuilder let icon: Icon
  @ViewBuilder var trailing: Trailing

  var body: some View {
    HStack(spacing: 12) {
      HStack(spacing: 12) {
        if showsIcon { icon }
        Text(plain: status)
          .font(.body)
          .foregroundStyle(OrderedList.statusStyle(isProblem: isProblem))
          .lineLimit(2)
          .truncationMode(.tail)
        Spacer(minLength: 0)
      }
      .accessibilityElement(children: .ignore)
      .accessibilityLabel(Text(plain: title))
      .accessibilityValue(Text(plain: status))
      .accessibilityAddTraits(.isHeader)
      trailing
    }
    .pageHeaderInsets()
  }
}

extension DetailHeader where Trailing == EmptyView {
  init(
    title: LocalizedStringResource, status: LocalizedStringResource, isProblem: Bool = false,
    showsIcon: Bool = false, @ViewBuilder icon: () -> Icon
  ) {
    self.init(
      title: title, status: status, isProblem: isProblem, showsIcon: showsIcon, icon: icon,
      trailing: { EmptyView() })
  }
}
