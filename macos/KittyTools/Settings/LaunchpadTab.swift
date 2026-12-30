// 设置 › 启动台（第八族，SPEC R10；2026-10-18）。四组：
// 「启动台」——怎么打开它：快捷键（没有默认键）、独立程序坞图标、触发角（选一个屏幕角，鼠标推到那里停一下打开，默认关）、滚轮翻页方向、滚轮平滑翻页，再一行按键速查
//   （产品体检 A4，2026-11-27：添加插件后落到这一页，第一组就是入口；触发角原来单独一组）；
// 「排列」——一页几列几行（变少时挤不下的顺到下一页开头、页边界不动，岛上能撤销；E12）、顶上一排常用的 App（默认关）、
//   推进去的「隐藏的 App」（LaunchpadHiddenPage，issue #44）；
// 「触控板」——手势 关闭 / 四指捏合 / 五指捏合、灵敏度三档，页脚说清怎么认（系统的开着时让给系统、唤醒后自己接上）；
//   系统的捏合手势还开着时给一行提示：macOS 26 给「复制命令」让用户自己在终端里关，其他版本给「打开触控板设置」（只读系统设置，不改）；
//   私有框架加载不了时这一行灰掉写明；
// 「排列数据」——从系统旧启动台导入（确认，导入前留一份可撤销）、恢复默认排列、撤销上一次导入或恢复默认（改行列数挤过的也算）。
// 「屏幕角」「触控板手势」另带读屏提示说怎么做。
// 页头由 SettingsRoot 画（家族色薄荷绿）。布局本身不在这里改，拖动、文件夹、抖动删 App 全在面板里（R4–R6）。

import AppKit
import SwiftUI

struct LaunchpadTab: View {
  /// 恢复默认排列（这里二次确认后调它）
  var resetDefault: () -> Void = {}
  /// 撤销上一次导入 / 恢复默认 / 改行列数
  var undo: () -> Void = {}
  var canUndo: () -> Bool = { false }
  /// 行列数变了（参数是改之前的）：变少时把挤不下的顺到下一页开头并存盘
  var reflow: (LaunchpadGrid) -> Void = { _ in }
  /// 关掉了「允许留空位」：把已有的空格补上
  var closeGaps: () -> Void = {}
  /// 从系统旧启动台重新导入（这里二次确认后调它）
  var importSystem: () -> Void = {}
  /// 捏合开关 / 灵敏度变了、触发角变了：重新起停监听
  var pinchChanged: () -> Void = {}
  var cornerChanged: () -> Void = {}
  /// 私有框架在这台 Mac 上能不能用
  var pinchAvailable: () -> Bool = { true }
  /// 系统的捏合手势还开着没有（每次出现读一次）
  var systemPinchOn: () -> Bool = { false }
  /// 打开系统设置 › 触控板 › 更多手势
  var openTrackpadSettings: () -> Void = {}
  /// macOS 26：复制关掉系统应用程序捏合的命令（岛上说一声已复制）
  var copyPinchCommand: () -> Void = {}

  /// 功能开关（Feature，和 设置 › 通用 › 功能 那一行同一个偏好）
  @AppStorage(Feature.launchpad.prefsKey) private var enabled = true
  @AppStorage(Prefs.launchpadColumns) private var columns = 7
  @AppStorage(Prefs.launchpadRows) private var rows = 5
  @AppStorage(Prefs.launchpadPinchGesture) private var gesture = PinchFingers.four.rawValue
  @AppStorage(Prefs.launchpadPinchSense) private var pinchSense = PinchRecognizer.Sensitivity
    .standard.rawValue
  @AppStorage(Prefs.launchpadCorner) private var corner = LaunchpadCornerOption.off.rawValue
  /// 「上一次」的那份排法存在偏好里（LaunchpadUndo）：读它只为导入、恢复、撤销之后按钮立刻跟着变（第四轮体检 E19；
  /// 闭包不可观察），能不能撤仍以 canUndo 为准
  @AppStorage(Prefs.launchpadUndoLayout) private var undoLayout: String?
  @State private var systemPinch = false
  @AppStorage(Prefs.launchpadSmoothPaging) private var smoothPaging = false
  @AppStorage(Prefs.launchpadWheelReversed) private var wheelReversed = false
  @AppStorage(Prefs.launchpadKeepsGaps) private var keepsGaps = false
  @AppStorage(Prefs.launchpadF4) private var opensWithF4 = false
  @AppStorage(Prefs.launchpadFrequentRow) private var frequentRow = false
  @AppStorage(Prefs.launchpadHiddenApps) private var hiddenText = ""
  /// 推进去的「隐藏的 App」在 navigation.path（主菜单「返回」也要读写它）
  @Environment(SettingsNavigation.self) private var navigation
  /// 第一组的快捷键录制框（AppDelegate 挂进环境；截图自检没挂就不画这一行）
  @Environment(HotKeyCenter.self) private var center: HotKeyCenter?

  /// 本机装着的 App（启动台的目录，页面出现时在后台扫；有隐藏的才扫）：「隐藏的 App」那一行只数还装着的
  @State private var installed: Set<String>?

  /// 「隐藏的 App」那一行的状态（先算好再传：可选参数里写三元式，抽字时第二个分支会漏掉）。只数还装着的（第七轮体检 U10：
  /// 卸掉的还记在偏好里，原来算上了，和点进去看到的对不上）；目录还没扫完时先按偏好里的数
  private var hiddenValue: LocalizedStringResource {
    let hidden = Launchpad.hiddenIDs(hiddenText)
    let count = installed.map { hidden.intersection($0).count } ?? hidden.count
    return count == 0 ? "没有" : "\(count) 个 App"
  }

  /// 系统手势的开关读出来变了没有（变了才重起监听，G8；纯函数）
  nonisolated static func shouldReapply(old: Bool, new: Bool) -> Bool { old != new }
  @State private var confirmsReset = false
  @State private var confirmsImport = false

  var body: some View {
    NavigationStack(path: Bindable(navigation).path) {
      VStack(spacing: 0) {
        PageHeader(page: .launchpad)
        form
      }
      .navigationTitle(SettingsPage.launchpad.title)
      .navigationDestination(for: String.self) { id in
        Group {
          if id == LaunchpadHiddenPage.route { LaunchpadHiddenPage() }
        }
      }
    }
  }

  private var form: some View {
    // 关着时（Feature）变灰；「排列数据」里的导入、恢复、撤销管的是存着的排法，照常能用
    Form {
      Section {
        Group {
          if let center {
            HotKeyRow(target: .global(.launchpad), center: center, label: HotKeyRow.pluginLabel)
          }
          SettingRow(
            title: "F4 打开启动台",
            subtitle: WindowServer.canReplaceSystemKeys ? "系统搜索照旧用 ⌘空格 打开" : "这台 Mac 上用不了",
            info:
              "Apple 键盘的 F4 上印着放大镜或启动台图标，本来打开系统搜索；退出 Kitty Tools 时还给系统。系统设置 › 键盘 里把 F1、F2 用作标准功能键时，按 fn+F4。别的键盘上的 F4，直接在上面的快捷键里录。"
          ) {
            Toggle("F4 打开启动台", isOn: $opensWithF4)
              .toggleStyle(.accentSwitch)
              .disabled(!WindowServer.canReplaceSystemKeys)
          }
          .settingsAnchor(.launchpadF4)
          LaunchpadDockRow()
          cornerRows
          Picker(selection: $wheelReversed) {
            Text("和别的 App 一样").tag(false)
            Text("和别的 App 相反").tag(true)
          } label: {
            Text("滚轮翻页方向")
            Text("只管上下拨鼠标滚轮，触控板不变")
          }
          .settingsAnchor(.launchpadWheelDirection)
          Toggle(isOn: $smoothPaging) {
            Text("滚轮平滑翻页")
            Text("连续滚动时平滑过渡，仍然一格一页")
          }
          .settingsAnchor(.launchpadSmoothPaging)
        }
        .gated(by: .launchpad)
        LabeledContent {
          ShortcutsButton()
        } label: {
          Text("启动台的按键")
          Text("打开 / 收起、翻页、搜索、文件夹里按什么键")
        }
        .settingsAnchor(.launchpadKeys)
      } header: {
        InfoHeader("启动台", info: "现有的「启动器」是搜索框，和启动台是两个东西：名字、设置、快捷键都分开。")
      }
      Group {
        Section {
          LabeledContent {
            HStack(spacing: 8) {
              Text("\(columns) 列")
                .monospacedDigit()
                .foregroundStyle(.secondary)
              Stepper("一页几列", value: $columns, in: Prefs.launchpadColumnChoices)
                .labelsHidden()
            }
          } label: {
            Text("一页几列")
            Text("改少了，每页挤不下的顺到下一页开头")
          }
          .settingsAnchor(.launchpadColumns)
          LabeledContent {
            HStack(spacing: 8) {
              Text("\(rows) 行")
                .monospacedDigit()
                .foregroundStyle(.secondary)
              Stepper("一页几行", value: $rows, in: Prefs.launchpadRowChoices)
                .labelsHidden()
            }
          } label: {
            Text("一页几行")
            Text("大屏可以多放几行")
          }
          .settingsAnchor(.launchpadRows)
          Toggle(isOn: $keepsGaps) {
            Text("允许留空位")
            Text("图标拖到哪一格就留在哪一格，别的不往前补")
          }
          .settingsAnchor(.launchpadGaps)
          Toggle(isOn: $frequentRow) {
            Text("顶上一排常用的 App")
            Text("按这段时间用得多的排，网格往下让一排")
          }
          .settingsAnchor(.launchpadFrequent)
          SettingsPushRow(
            title: "隐藏的 App", symbol: "eye.slash.fill", color: Style.Family.launchpad,
            value: hiddenValue
          ) {
            navigation.path = [LaunchpadHiddenPage.route]
          }
          .settingsAnchor(.launchpadHidden)
          .task(id: hiddenText.isEmpty) {
            guard !hiddenText.isEmpty, installed == nil else { return }
            let scanned = await LaunchpadCatalog.loadInBackground()
            guard !Task.isCancelled else { return }
            installed = Set(scanned.map(\.id))
          }
        } header: {
          InfoHeader("排列", info: "新装的 App 自动追加到最后一页末尾；卸掉的从布局里拿掉。拖动排序、建文件夹、删 App 都在启动台里做。")
        }
        pinchSection
      }
      .gated(by: .launchpad)
      Section {
        LabeledContent {
          Button {
            confirmsImport = true
          } label: {
            Text(
              LocalizedStringResource(
                "launchpad.reimport", defaultValue: "从系统启动台重新导入…",
                comment: "短说法：设置 › 启动台「从系统启动台导入」那一行右边的按钮（行名里已经说了从哪导）"))
          }
        } label: {
          Text("从系统启动台导入")
          Text("页、文件夹、顺序照旧；卸掉的跳过")
        }
        .settingsAnchor(.launchpadImport)
        LabeledContent {
          Button("恢复默认排列…") { confirmsReset = true }
        } label: {
          Text("恢复默认排列")
          Text("系统 App 在前、其余按名字排")
        }
        .settingsAnchor(.launchpadReset)
        LabeledContent {
          Button(action: undo) {
            Text(
              LocalizedStringResource(
                "launchpad.undoButton", defaultValue: "撤销上一次导入或恢复默认",
                comment: "短说法：设置 › 启动台「撤销上一次导入或恢复默认」那一行右边的按钮（行名已经说了撤销什么）"))
          }
          .disabled(undoLayout == nil || !canUndo())
        } label: {
          Text("撤销上一次导入或恢复默认")
          Text("换回导入、恢复默认、改行列数或关掉留空位之前的样子，只能用一次")
        }
      } header: {
        Text("排列数据")
      }
      PluginAboutSection(plugin: .launchpad)
    }
    .onAppear {
      systemPinch = systemPinchOn()
      pinchChanged()
    }
    .onSettingsBecameKey {
      // 用户照提示去系统设置关掉再回来：读到状态**变了**才重起监听（F13）。只在设置窗自己成为 key 时读（F3），
      // 没变就别动——重起会把正在捏的那一下清掉（G8）
      let next = systemPinchOn()
      guard Self.shouldReapply(old: systemPinch, new: next) else { return }
      systemPinch = next
      pinchChanged()
    }
    .onChange(of: columns) { old, _ in
      reflow(LaunchpadGrid(columns: old, rows: rows))
    }
    .onChange(of: rows) { old, _ in
      reflow(LaunchpadGrid(columns: columns, rows: old))
    }
    .onChange(of: keepsGaps) {
      if !keepsGaps { closeGaps() }
    }
    .onChange(of: enabled) { pinchChanged() }
    .onChange(of: gesture) {
      pinchChanged()
    }
    .onChange(of: pinchSense) {
      pinchChanged()
    }
    .onChange(of: corner) {
      cornerChanged()
    }
    .confirmationDialog("恢复默认排列？", isPresented: $confirmsReset) {
      Button("恢复", role: .destructive, action: resetDefault)
    } message: {
      Text("现在的排法会被换掉；之后可以在「撤销上一次导入或恢复默认」里换回来一次。App 本身不受影响。")
    }
    .confirmationDialog("从系统启动台重新导入？", isPresented: $confirmsImport) {
      Button("导入", role: .destructive, action: importSystem)
    } message: {
      Text("现在的排法会被换掉；之后可以在「撤销上一次导入或恢复默认」里换回来一次。库里已经卸掉的 App 跳过。")
    }
    // macOS 上 Form 在有的容器里会取 columns 样式（标签右对齐一列、说明和标题挤成一行），
    // 和别的设置页（grouped：标题 + 说明堆叠、控件靠右）不一致——显式定成 grouped
    .formStyle(.grouped)
    .settingsScrollTarget()
  }

  /// 触发角（第一组里）：在画出来的屏幕上点一个角，再点一下关掉；那个角也设了系统的触发角时下面一行橙字
  @ViewBuilder private var cornerRows: some View {
    LabeledContent {
      HStack(spacing: 10) {
        Text((LaunchpadCornerOption(rawValue: corner) ?? .off).title).foregroundStyle(.secondary)
        CornerMap(
          title: "屏幕角", selected: FingerGesture.Corner(rawValue: corner), clears: true
        ) {
          corner = corner == $0.rawValue ? LaunchpadCornerOption.off.rawValue : $0.rawValue
        }
      }
    } label: {
      Text("屏幕角")
      Text("鼠标推到角上停一下打开")
    }
    .accessibilityHint(Text("把指针推到选的那个屏幕角上停一下，打开启动台"))
    .settingsAnchor(.launchpadCorner)
    if let option = LaunchpadCornerOption(rawValue: corner),
      option != .off, LaunchpadCorner.systemCornerIsOn(option)
    {
      LabeledContent {
        Button("打开系统设置") {
          SettingsPaths.open(.system("com.apple.Desktop-Settings.extension"), in: nil)
        }
      } label: {
        Text("这个角被系统的触发角占着").foregroundStyle(.orange)
        Text("在页底的「触发角…」里把它关掉，启动台才会响应")
      }
    }
  }

  @ViewBuilder
  private var pinchSection: some View {
    let off = gesture == PinchFingers.off.rawValue
    Section {
      if pinchAvailable() {
        Picker(selection: $gesture) {
          ForEach(PinchFingers.allCases, id: \.rawValue) { fingers in
            Text(fingers.title).tag(fingers.rawValue)
          }
        } label: {
          Text("触控板手势")
          Text("捏合打开，张开收起；多个触控板都认")
        }
        .accentSegmented()
        .disabled(!enabled)
        .accessibilityHint(Text("拇指和另外几根手指一起在触控板上往中间捏，打开启动台；张开收起"))
        .settingsAnchor(.launchpadPinch)
        Picker(selection: $pinchSense) {
          ForEach(PinchRecognizer.Sensitivity.allCases, id: \.rawValue) { level in
            Text(level.title).tag(level.rawValue)
          }
        } label: {
          Text("灵敏度")
          Text("越松越容易捏出来")
        }
        .accentSegmented()
        .disabled(!enabled || off)
        if systemPinch, !off {
          if TrackpadSystemGesture.usesDockPinchSetting {
            LabeledContent {
              Button("复制命令") { copyPinchCommand() }
            } label: {
              Text("系统的应用程序捏合还开着")
                .foregroundStyle(.orange)
              Text(
                "这时捏合会打开系统自己的应用程序视图。macOS 26 的系统设置里没有单独关它的那一行：复制下面的命令，粘贴到「终端」里运行（程序坞会重启一下，「显示桌面」不受影响），再回来"
              )
            }
            Text(TrackpadSystemGesture.disableSpotlightCommand)
              .font(.system(.caption, design: .monospaced))
              .foregroundStyle(.secondary)
              .textSelection(.enabled)
          } else {
            LabeledContent {
              Button("打开触控板设置") { openTrackpadSettings() }
            } label: {
              Text("系统的捏合手势还开着")
                .foregroundStyle(.orange)
              Text(
                "这时捏合交给系统。系统设置 › 触控板 › 更多手势 里的「App」和「显示桌面」共用这一个手势，开着哪一行都算：把两行都关掉，再回来"
              )
            }
          }
        }
      } else {
        LabeledContent {
          Text("用不了").foregroundStyle(.secondary)
        } label: {
          Text("触控板手势")
          Text("这台 Mac 上用不了（系统改了触控板的接口）：用快捷键或触发角打开")
        }
      }
    } header: {
      if pinchAvailable() {
        InfoHeader("触控板", info: pinchInfo)
      } else {
        Text("触控板")
      }
    }
  }

  /// 「触控板」组标题的 ⓘ：系统的捏合开着时怎么回事 + 四指 / 五指怎么认（原来的页脚）
  private var pinchInfo: LocalizedStringResource {
    let systemHelp =
      TrackpadSystemGesture.usesDockPinchSetting
      ? String(
        localized:
          "系统的应用程序捏合开着时（macOS 26 默认开着、系统设置里没有开关），捏合交给系统，启动台不响应；关掉之后马上由 Kitty 自己读触控板来认。"
      )
      : String(
        localized:
          "系统设置 › 触控板 › 更多手势 里的「App」或「显示桌面」开着时（两行共用系统的这一个捏合手势），捏合交给系统，启动台不响应；两行都关掉之后马上由 Kitty 自己读触控板来认。"
      )
    return
      "\(systemHelp)四指捏合四根、五根手指都认（同系统），捏的时候多碰到一根也接着认；五指只认五根，和四指的横扫（切换桌面、调度中心）完全错开，不容易误开。Mac 从睡眠中唤醒后会自动重新接上触控板，不用重启。"
  }
}

/// 图标归程序坞管，用户可以直接拖出去。设置窗重新获得焦点时再看一次。
private struct LaunchpadDockRow: View {
  @State private var installed = false
  @State private var confirming = false
  @State private var adding = false
  @State private var result: LaunchpadDock.Result?

  var body: some View {
    LabeledContent {
      if installed {
        Label("已添加", systemImage: "checkmark").foregroundStyle(.secondary)
      } else {
        Button("添加到程序坞…") { confirming = true }
          .disabled(adding || !LaunchAtLogin.isInstalled)
      }
    } label: {
      Text("启动台图标")
      if !LaunchAtLogin.isInstalled {
        Text("先将 Kitty Tools 移到「应用程序」")
      } else if result == .failed {
        Text("添加失败，请检查程序坞是否允许更改")
      } else if result == .needsLogin {
        Text("下次登录时生效")
      } else if installed {
        Text("点一下打开，再点一下收起")
      } else {
        Text("隐藏主程序图标后也能用")
      }
    }
    .settingsAnchor(.launchpadDock)
    .onAppear { installed = LaunchpadDock.installed() }
    .onSettingsBecameKey { installed = LaunchpadDock.installed() }
    .confirmationDialog("将启动台添加到程序坞？", isPresented: $confirming) {
      Button("添加并重启程序坞") {
        adding = true
        Task {
          result = await LaunchpadDock.add()
          installed = LaunchpadDock.installed()
          adding = false
        }
      }
    } message: {
      Text("程序坞会短暂消失。以后可以直接把启动台图标拖出程序坞。")
    }
  }
}
