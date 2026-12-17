// 设置 › 状态屏 › 某个状态（详情页，从列表推进来；同 SearchEngineDetail / TranslateServiceDetail 的形式）：
// 页头 40 pt 图标 + 标题 + 摘要（在表单外面，和列表页的页头同一个位置），下面分组表单：标题、说明、图标（一格「无」+ 16 个表情）、样式（分段；
// 不遮屏多一行「鼠标和触控板也拦」，告示、透出多一行「显示时间」（issue #61），下面一块
// 预览：StatusScreenView.swift 的 StatusPreview，真的画面缩小，表情会动）、电源、自动结束，最后是删除（至少留一个；
// 自己加的、改过的先确认）。
// 改动即时写回偏好里的 JSON 列表（和 StatusScreenTab 读写同一个键），存之前过 StatusPreset.sanitized。
// 输入框绑的是一份草稿：存进偏好的标题 / 说明去了首尾空白、截到上限，边打边收拾会吃掉正在打的空格；标题删光了重打时
// 留着原来的标题（空标题存不下）。有问题（没标题、超长）时页头的摘要换成橙色说明，不拦着改。
// 工具栏「‹ 返回」/ ⌘[ 回列表（SettingsBackButton）。这里没有「进入」「试一下」：进入会拦住键盘鼠标。
// 演示（2026-12-17「设置的演示」第 8 批，画法在 StatusScreenDemo.swift）：「样式」是整行四张大卡、「电源」三张小缩略图；标题、说明、
// 鼠标和触控板也拦、显示时间、自动结束行尾 ⓘ 里演一遍；图标那一行中间的预览一直放选中的表情（原来就有）。

import SwiftUI

struct StatusPresetDetail: View {
  let id: String
  /// 截图自检传一份固定的列表：只画，不读不写偏好。正常使用是 nil = 偏好里那份
  var fixed: [StatusPreset]?
  @AppStorage(Prefs.statusScreenPresets) private var data: Data?
  @Environment(\.dismiss) private var dismiss
  /// 正在改的这一份（输入框里的原样）；nil = 还没改过，用存着的
  @State private var draft: StatusPreset?
  @State private var confirmsDelete = false

  static var deleteMessage: String { String(localized: "自己加的、改过的状态删掉就找不回来了。") }

  var body: some View {
    let list = fixed ?? StatusPreset.decode(data)
    // 删掉之后、退回列表之前的这一帧没有这一条：什么都不画
    if let stored = list.first(where: { $0.id == id }) {
      form(editing: draft ?? stored, stored: stored, isOnly: list.count <= 1)
        .navigationTitle(stored.displayTitle)
        .toolbar { SettingsBackButton { dismiss() } }
    }
  }

  private func form(editing: StatusPreset, stored: StatusPreset, isOnly: Bool) -> some View {
    let binding = Binding {
      editing
    } set: {
      draft = $0
      save($0)
    }
    return VStack(spacing: 0) {
      DetailHeader(
        title: "\(stored.displayTitle)", status: "\(editing.problem ?? stored.summary)",
        isProblem: editing.problem != nil, showsIcon: true
      ) {
        StatusPresetIcon(symbol: stored.symbol, size: 40)
      }
      fields(binding, editing: editing, stored: stored, isOnly: isOnly)
    }
    .confirmationDialog("删除「\(stored.displayTitle)」？", isPresented: $confirmsDelete) {
      Button("删除", role: .destructive, action: delete)
    } message: {
      Text(Self.deleteMessage)
    }
  }

  private func fields(
    _ binding: Binding<StatusPreset>, editing: StatusPreset, stored: StatusPreset, isOnly: Bool
  ) -> some View {
    Form {
      Section {
        // 没改过的自带状态显示翻好的（「清洁屏幕」在英文界面是 Clean Screen），不动它就照存的中文留着（D6：只翻显示）
        SettingRow(title: "标题", info: "告示正中的大字，菜单栏、启动器里列的也是它。") {
          TextField(
            "标题",
            text: Binding {
              editing.displayTitle
            } set: { text in
              guard text != editing.displayTitle else { return }
              binding.wrappedValue.title = text
            }, prompt: Text("如 马上回来")
          )
          .frame(maxWidth: 260)
        } demo: {
          StatusTextDemo(line: .title)
        }
        SettingRow(title: "说明", info: "写在标题下面一行，字小一点。") {
          TextField(
            "说明",
            text: Binding {
              editing.displayDetail ?? ""
            } set: { text in
              guard text != (editing.displayDetail ?? "") else { return }
              binding.wrappedValue.detail = text
            }, prompt: Text("可不填")
          )
          .frame(maxWidth: 260)
        } demo: {
          StatusTextDemo(line: .detail)
        }
        SymbolGrid(selection: binding.symbol)
      } footer: {
        SectionFootnote(
          "标题最多 \(StatusPreset.maxTitle) 个字，说明最多 \(StatusPreset.maxDetail) 个字。")
      }
      Section {
        // 「设置的演示」第 8 批：四张大卡（这一页最要紧的样子）
        ThumbnailRow(
          title: "样式", caption: "\(editing.styleExplanation)", layout: .largeCards,
          options: StatusPreset.Look.allCases, name: { $0.title }, selection: binding.style
        ) { StatusLookThumbnail(look: $0, symbol: editing.symbol) }
        // 不遮屏才分拦不拦鼠标（issue #60 B2）：键盘一直拦；关掉时鼠标能用，按住胶囊或从菜单栏退出
        if editing.style == .clear {
          SettingRow(title: "鼠标和触控板也拦", info: "键盘一直拦着。关掉时鼠标照常能点，用它按住顶上的胶囊两秒就退出。") {
            Toggle("鼠标和触控板也拦", isOn: binding.blocksPointer)
              .toggleStyle(.accentSwitch)
          } demo: {
            StatusPointerDemo(blocks: editing.blocksPointer)
          }
        }
        // 告示下面那行「几点开始 · 已经多久」（issue #61：不想让人看出离开了多久）；熄屏、不遮屏本来就没有
        if editing.style.hasClock {
          SettingRow(
            title: "显示时间", subtitle: "几点开始、过了多久；定了自动结束的是还剩多久",
            info: "不想让人看出离开了多久，就关掉。"
          ) {
            Toggle("显示时间", isOn: binding.showsTime)
              .toggleStyle(.accentSwitch)
          } demo: {
            StatusClockDemo(shows: editing.showsTime)
          }
        }
        StatusPreview(preset: stored, animated: true)
      }
      Section {
        // 「设置的演示」第 8 批：三张小缩略图（月亮 / 咖啡杯 / 太阳）
        ThumbnailRow(
          title: "电源", caption: Self.powerCaption(editing.power),
          options: StatusPreset.Power.allCases, name: { $0.title }, selection: binding.power
        ) { StatusPowerThumbnail(power: $0) }
        // 横排单选包进 LabeledContent：贴着右边线；ⓘ 里演倒数走完告示收起
        LabeledContent {
          HStack(spacing: 8) {
            InfoButton("过了这么久自己退出状态屏，不用按住 Esc。", about: "自动结束") {
              StatusAutoEndDemo(minutes: editing.autoEndMinutes)
            }
            Picker("自动结束", selection: binding.autoEndMinutes) {
              ForEach(StatusPreset.autoEndChoices, id: \.self) {
                Text(StatusPreset.autoEndTitle($0)).tag($0)
              }
            }
            .pickerStyle(.radioGroup)
            .horizontalRadioGroupLayout()
            .labelsHidden()
            .fixedSize()
          }
        } label: {
          Text("自动结束")
        }
      } footer: {
        SectionFootnote("电源只管闲置的时候：屏幕锁定后照常熄灭，合上盖子照样睡眠。屏幕常亮时电脑也不睡眠。")
      }
      Section {
        DangerButton(stored.isPristine ? "删除" : "删除…") {
          if stored.isPristine { delete() } else { confirmsDelete = true }
        }
        .disabled(isOnly)
      } footer: {
        if isOnly { SectionFootnote("至少留一个状态。") }
      }
    }
    .formStyle(.grouped)
  }

  /// 「电源」名字下面那句（跟着选项换）
  static func powerCaption(_ power: StatusPreset.Power) -> LocalizedStringResource {
    switch power {
    case .normal: "闲着时照常熄屏、睡眠"
    case .awake: "屏幕可以熄，电脑不睡眠"
    case .displayOn: "屏幕一直亮着"
    }
  }

  private func delete() {
    dismiss()
    guard fixed == nil else { return }
    data = StatusPreset.encoded(StatusPreset.removing(id, from: StatusPreset.decode(data)))
  }

  private func save(_ draft: StatusPreset) {
    guard fixed == nil else { return }
    data = StatusPreset.encoded(StatusPreset.updating(StatusPreset.decode(data), with: draft))
  }
}

/// 图标格子：一格「无」+ StatusEmoji.choices 的表情（静止画面）+ 最后一格「其他表情」，一行 7 个；选中的外面一圈强调色
/// （同通用页的外观缩略图）。深色外观下颜色很深的那两个表情（开会、黑猫）的格子换成浅底（StatusEmoji.plated）。
/// 「其他表情」打开系统的表情面板，挑哪个都行（静态，StatusEmoji.isCustom）；挑过的那一格就画它。提醒的详情页也用它（ReminderDetail）。
/// 整个是一行「图标」：标题在左上（和别的行一样），格子靠右，中间空着的那一大块是预览（2026-11-04 用户要看得出动画是什么，
/// 又说「左边位置大，放大居中」）——放大放选中的那个的动画、下面写它的名字（EmojiPreview），在空着的那块里居中。2026-11-05 用户
/// 「选择后就自动播放动画，不要 hover」：预览只跟着选中的走、一直在播，鼠标停在格子上不换。格子本身一直是静止画面
/// （2026-11-17 起包里只带自带的状态和示例提醒用的几个，别的动画第一次用到时才下：没下好的格子画缩略图，选上了预览会去下）
struct SymbolGrid: View {
  @Binding var selection: String
  @Environment(\.colorScheme) private var scheme
  /// 点一下「系统表情」+1：让看不见的接收框拿到焦点、打开系统的表情面板
  @State private var opensPicker = 0
  /// 「动画表情」的气泡开着
  @State private var showsAnimated = false

  private static let cell: CGFloat = 28
  private static let ring: CGFloat = 2

  var body: some View {
    HStack(alignment: .top, spacing: 12) {
      Text("图标")
      EmojiPreview(symbol: selection)
        .frame(maxWidth: .infinity, maxHeight: .infinity)  // 标题和格子之间那一块里居中
      grid
    }
  }

  private var grid: some View {
    let _ = EmojiPack.shared.generation  // 选上的那个下好了换成它的静止画面
    let column = GridItem(.fixed(Self.cell + Self.ring * 2), spacing: 4)
    return LazyVGrid(columns: Array(repeating: column, count: 7), spacing: 4) {
      ForEach([""] + StatusEmoji.ids, id: \.self) { cell($0) }
      animatedCell
      customCell
    }
    .fixedSize()
    // 选中圈往外露：最右一列格子自己的右边贴着同组控件的右边线（同通用页的外观缩略图）
    .padding(.trailing, -Self.ring)
    .accessibilityElement(children: .contain)
    .accessibilityLabel("图标")
  }

  private func cell(_ symbol: String) -> some View {
    let selected = StatusEmoji.canonical(selection) == symbol
    return Button {
      selection = symbol
    } label: {
      Group {
        // 没下好动画的（包里没带的格子只在选上时才下）画缩略图，格子这么小看不出差别
        if let still = StatusEmoji.still(symbol) ?? StatusEmoji.thumbnail(symbol) {
          Image(decorative: still, scale: 1)
            .resizable()
            .interpolation(.high)
            .frame(width: Self.cell - 6, height: Self.cell - 6)
        } else {
          // 英文「None」比格子宽：缩到放得下（中文「无」放得下，不缩）
          Text("无").font(.system(size: 12, weight: .medium)).lineLimit(1).minimumScaleFactor(0.7)
        }
      }
      .foregroundStyle(selected ? .primary : .secondary)
      .frame(width: Self.cell, height: Self.cell)
      .background(
        StatusEmoji.needsPlate(symbol, dark: scheme == .dark)
          ? Color(white: StatusEmoji.plateWhite) : Style.controlFill,
        in: RoundedRectangle(cornerRadius: Style.Radius.control, style: .continuous)
      )
      .padding(Self.ring)
      .overlay {
        if selected {
          RoundedRectangle(cornerRadius: Style.Radius.control + Self.ring, style: .continuous)
            .strokeBorder(Style.brand, lineWidth: Self.ring)
            .transition(.opacity)
        }
      }
      .contentShape(.rect)
    }
    .buttonStyle(.plain)
    .animation(.easeOut(duration: Style.fadeIn), value: selected)
    // 旁白读表情的中文名（「举手」「闹钟」…），「无」那一格读它的字
    .accessibilityLabel(StatusEmoji.name(symbol) ?? String(localized: "无"))
    .help(StatusEmoji.name(symbol) ?? String(localized: "不要图标"))
    .accessibilityAddTraits(selected ? .isSelected : [])
  }

  /// 倒数第二格「动画表情」：挑过动画表情包里的（自带之外的）画它的静止画面 / 缩略图，没挑过是一个闪光符号；点开动画表情的气泡
  private var animatedCell: some View {
    let _ = EmojiPack.shared.generation  // 下好了换成它的静止画面
    let current = StatusEmoji.canonical(selection)
    let pack = StatusEmoji.packID(current) != nil ? current : nil
    return Button {
      showsAnimated = true
    } label: {
      Group {
        if let pack, let image = StatusEmoji.still(pack) ?? StatusEmoji.thumbnail(pack) {
          Image(decorative: image, scale: 1)
            .resizable()
            .interpolation(.high)
            .frame(width: Self.cell - 6, height: Self.cell - 6)
        } else {
          Image(systemName: "sparkles").font(.system(size: 14, weight: .medium))
            .foregroundStyle(.secondary)
        }
      }
      .frame(width: Self.cell, height: Self.cell)
      .background(
        Style.controlFill,
        in: RoundedRectangle(cornerRadius: Style.Radius.control, style: .continuous)
      )
      .padding(Self.ring)
      .overlay {
        if pack != nil {
          RoundedRectangle(cornerRadius: Style.Radius.control + Self.ring, style: .continuous)
            .strokeBorder(Style.brand, lineWidth: Self.ring)
            .transition(.opacity)
        }
      }
      .contentShape(.rect)
    }
    .buttonStyle(.plain)
    .popover(isPresented: $showsAnimated, arrowEdge: .bottom) {
      AnimatedEmojiPicker(
        selection: selection,
        pick: {
          selection = $0
          showsAnimated = false
        },
        section: StatusEmoji.packID(current).flatMap { EmojiPack.entries[$0]?.group }
      )
      .appAccent()
    }
    .accessibilityLabel(
      pack.flatMap { StatusEmoji.name($0) }.map { String(localized: "动画表情：\($0)") }
        ?? String(localized: "动画表情")
    )
    .help("从动画表情里挑一个（会动，第一次用到时下载）")
    .accessibilityAddTraits(pack != nil ? .isSelected : [])
  }

  /// 最后一格「系统表情」：没挑过系统表情时是一个笑脸符号，挑过的画那个表情；点了都是打开系统的表情面板
  private var customCell: some View {
    // 系统表情永远按系统的样子画（2026-11-05 用户：想用系统表情的就是要系统的样子），不换成动画版
    let custom = StatusEmoji.isCustom(selection) ? selection : nil
    return Button {
      opensPicker += 1
    } label: {
      Group {
        if let custom {
          Text(custom).font(.system(size: Self.cell - 10))
        } else {
          Image(systemName: "face.smiling").font(.system(size: 14, weight: .medium))
            .foregroundStyle(.secondary)
        }
      }
      .frame(width: Self.cell, height: Self.cell)
      .background(
        Style.controlFill,
        in: RoundedRectangle(cornerRadius: Style.Radius.control, style: .continuous)
      )
      .padding(Self.ring)
      .overlay {
        if custom != nil {
          RoundedRectangle(cornerRadius: Style.Radius.control + Self.ring, style: .continuous)
            .strokeBorder(Style.brand, lineWidth: Self.ring)
            .transition(.opacity)
        }
      }
      .overlay(alignment: .bottomTrailing) {
        // 系统表情原样存那个字
        EmojiCatcher(trigger: opensPicker) { selection = $0 }
          .frame(width: 1, height: 1)
          .allowsHitTesting(false)  // 点格子是按按钮，不是点进这个输入框
      }
      .contentShape(.rect)
    }
    .buttonStyle(.plain)
    .animation(.easeOut(duration: Style.fadeIn), value: custom)
    .accessibilityLabel(
      custom.map { String(localized: "系统表情：\($0)") } ?? String(localized: "系统表情")
    )
    .help("从系统表情里挑一个（按系统的样子画，不会动）")
    .accessibilityAddTraits(custom != nil ? .isSelected : [])
  }
}

/// 「图标」那一行中间的预览：120 pt 的表情（和告示上的表情差不多大）+ 名字。选中的是动画表情就把它的帧解出来一直放（一个表情的帧
/// 十几到几十 MB，换一个、离开这一页就放手；没下好先下、先垫缩略图）；减弱动态效果时不放。没选图标时什么都不画
struct EmojiPreview: View {
  let symbol: String
  @State private var frames: StatusEmoji.Frames?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  var body: some View {
    VStack(spacing: 6) {
      if !symbol.isEmpty {
        StatusEmojiView(id: symbol, frames: frames)
          .frame(width: 120, height: 120)
        Text(StatusEmoji.caption(symbol))
          .font(.callout)
          .foregroundStyle(.secondary)
          .lineLimit(1)
          .truncationMode(.tail)
      }
    }
    .accessibilityHidden(true)  // 每一格自己有名字，这里只是看的
    .task(id: symbol) {  // load 没下好会先下
      frames = nil
      guard !reduceMotion, !symbol.isEmpty, let decoded = await StatusEmoji.load(symbol),
        !Task.isCancelled
      else { return }
      frames = decoded
    }
  }
}

/// 「自动下载动画表情」（EmojiPack；设置 › 状态屏「动画」、设置 › 提醒「图标」两处，同一个偏好）
struct EmojiPackToggle: View {
  @AppStorage(Prefs.emojiPackDownloads) private var downloads = true

  static let footnote: LocalizedStringResource =
    "除了自带的状态和示例提醒用的几个，表情的动画第一次用到时从 Kitty Tools 在 GitHub 上的发布页下载（一个约 0.2 MB，不带任何个人信息），存在这台 Mac 上、最多 50 MB；没下好、没联网时先显示缩略图。"

  var body: some View {
    // 联网下载、存多少在 ⓘ 里（设置改版 S5）
    SettingRow(
      title: "自动下载动画表情", subtitle: "关掉后没下好的先显示缩略图", info: Self.footnote
    ) {
      Toggle("自动下载动画表情", isOn: $downloads)
        .toggleStyle(.accentSwitch)
    }
  }
}

/// 系统表情面板的接收框：一个看不见的 1 × 1 输入框。trigger 变了就让它拿到焦点、打开系统的表情面板（面板只往拿着焦点的
/// 输入框里插字，SwiftUI 没有直接的接口）；插进来的是表情就交出去，别的字一律清掉
private struct EmojiCatcher: NSViewRepresentable {
  let trigger: Int
  let picked: (String) -> Void

  func makeCoordinator() -> Coordinator { Coordinator() }

  func makeNSView(context: Context) -> NSTextField {
    let field = Field()
    field.isBordered = false
    field.drawsBackground = false
    field.focusRingType = .none
    field.alphaValue = 0
    field.delegate = context.coordinator
    field.setAccessibilityElement(false)
    context.coordinator.trigger = trigger
    return field
  }

  func updateNSView(_ field: NSTextField, context: Context) {
    context.coordinator.picked = picked
    guard trigger != context.coordinator.trigger else { return }
    context.coordinator.trigger = trigger
    // 视图更新的中途不换焦点：下一轮再做
    Task {
      guard field.window?.makeFirstResponder(field) == true else { return }
      NSApp.orderFrontCharacterPalette(field)
    }
  }

  /// 不进 Tab 的顺序（看不见的框接了焦点，用户只会觉得焦点没了、打的字被清掉）；代码里 makeFirstResponder 照样给得进去
  final class Field: NSTextField {
    override var canBecomeKeyView: Bool { false }
  }

  final class Coordinator: NSObject, NSTextFieldDelegate {
    var trigger = 0
    var picked: (String) -> Void = { _ in }

    func controlTextDidChange(_ note: Notification) {
      guard let field = note.object as? NSTextField else { return }
      let text = field.stringValue
      field.stringValue = ""
      guard let emoji = text.reversed().map(String.init).first(where: StatusEmoji.isCustom) else {
        return
      }
      picked(emoji)
      // 挑完把焦点交回窗口：不留在看不见的框里（旁白焦点、⌘Z 撤销到它清掉的字都会怪），结束编辑也丢掉那条撤销记录
      Task { field.window?.makeFirstResponder(nil) }
    }
  }
}
