// 菜单栏图标的右键菜单排成什么样（2026-11-28 issue #60 第 2 批；拍板页 https://claude.ai/artifact/FvRu14zBBJzBvuATUdknG4 X1
// 定了右键改短、固定，排法照右键菜单瘦身页 https://claude.ai/artifact/CL5LA2DCDZM1VP8hpVukDV 的方案 A、R1–R5）。
// 原来右键把全部动作再列一遍（全开 32 项、约 1020 pt，比 13 英寸默认分辨率能放的还高）；主界面是全部功能一览、能藏能排，
// 右键只留常用的和开关：
// ① 正在进行的放最上面（R5）：录着时「停止录屏 / 录音」「暂停 / 继续录制」，有钉图时「隐藏 / 关闭全部钉图」，
//   排着粘贴队列时「粘贴下一条」「停止粘贴队列」（第七轮体检 N9）（有新版本时的「更新到 x…」由 AppDelegate.buildStatusMenu
//   放在更上面）；
// ② 常用（R1；2026-12-22 界面做减法 B1 起和主界面最上面一排、刘海岛那一张是同一份 Home.Layout.favorites，原来写死四个；
//   功能关着的、已经在①里的不列）；
// ③ 每一族一行（R2 R3）：多于一项的是二级菜单（= 快捷键页那一节，同名同序，最上面有的也在里面），只有一项的直接一行；
//   提醒、状态屏、保持唤醒照旧是自己的子菜单；一节里的动作都已经在最上面、又没有别的的（剪贴板与启动器）不另列；
//   「复制即译」在「翻译 ›」里打勾（R4）；
// ④ 「暂停记录剪贴板」和「在「X」中停用快捷键」一组（R4）；⑤ 设置那一组。
// 纯函数，单测锁住；画成 NSMenu 在 AppDelegate+StatusMenu。

import Foundation

enum StatusMenuLayout {
  /// 菜单里的一项
  enum Entry: Equatable {
    /// 一行动作（带它的快捷键）
    case action(HotKeyAction)
    /// 一行 MenuExtra（开关打勾、钉图、设置那一组）
    case extra(MenuExtra)
    /// 一族的二级菜单：快捷键页那一节的动作，后面接这一节里的开关（复制即译）
    case submenu(title: String, actions: [HotKeyAction], extras: [MenuExtra])
    /// 自己画子菜单的三个插件
    case reminders, statusScreen, keepAwake
    /// 在「X」中停用 / 恢复快捷键（前台是普通 App 时才画得出来）
    case hotKeyBlock
    /// 退出正在的不遮屏状态（鼠标没拦着时，issue #60 B6）
    case statusScreenExit(String)
    case separator
  }

  /// top：常用（Home.Layout.favorites）
  static func entries(_ state: LauncherItem.ActionState, top: [HotKeyAction]) -> [Entry] {
    var result: [Entry] = []
    func group(_ entries: [Entry]) {
      guard !entries.isEmpty else { return }
      if !result.isEmpty { result.append(.separator) }
      result += entries
    }
    // 在不遮屏的状态里（鼠标没拦着，键盘拦着）：菜单里只有「退出「X」」——别的动作这时用不了键盘，开了面板也白开
    if let title = state.statusExitTitle { return [.statusScreenExit(title)] }
    // ① 正在进行的
    var live: [Entry] = []
    if let recording = state.recording {
      live.append(.action(recording))
      if state.lists(.recordPause) { live.append(.action(.recordPause)) }
    }
    live += [MenuExtra.pinsToggle, .pinsClose].filter { $0.isAvailable(state) }.map(Entry.extra)
    if state.lists(.pasteNext) {
      live += [.action(.pasteNext), .extra(.stopPasteQueue)]
    }
    group(live)
    // ② 常用
    let sections = HotKeyAction.visibleSections(enabled: state.features).filter {
      $0.actions != [.home]
    }
    let visible = Set(sections.flatMap(\.actions))
    group(
      top.filter { visible.contains($0) && state.lists($0) }.map(Entry.action)
        .filter { !live.contains($0) })
    // ③ 每一族一行
    var families: [Entry] = []
    for section in sections {
      switch section.actions {
      case [.reminderNew]: families.append(.reminders)
      case [.statusScreen]: families.append(.statusScreen)
      case [.keepAwake]: families.append(.keepAwake)
      default:
        let actions = section.actions.filter(state.lists)
        // 节里的开关只剩复制即译（暂停记录剪贴板在下面那一组，钉图两项在最上面）
        let extras = [MenuExtra.copyToTranslate].filter { extra in
          section.actions.contains { $0 == extra.section }
        }
        // 只有一项不在最上面那组：单列它（一个动作的节；剪贴板与启动器里的「片段」，2026-12-05——不为它开一个把上面两项
        // 再列一遍的子菜单）。排着队时的「粘贴下一条」已经在①里，不为它把剪贴板那一节开成子菜单
        let rest = actions.filter { !top.contains($0) && $0 != .pasteNext }
        if extras.isEmpty, rest.isEmpty { continue }
        if rest.count == 1, extras.isEmpty {
          families.append(.action(rest[0]))
        } else {
          families.append(.submenu(title: section.title, actions: actions, extras: extras))
        }
      }
    }
    group(families)
    // ④ 两个开关那一组（停用快捷键那一项前台不是普通 App 时画不出来，组照样留着）
    var toggles: [Entry] = []
    // 「忽略下一次复制」在暂停记录的子菜单里（第七轮体检 U6；菜单外面不再加行）
    if state.features.contains(.clipboard) { toggles.append(.extra(.pauseClipboard)) }
    toggles.append(.hotKeyBlock)
    group(toggles)
    // ⑤ 设置那一组：速查表只在启动器里（菜单里在 设置 › 快捷键）；退出排在最后
    group(
      MenuExtra.allCases.filter {
        $0.section == nil && ![.shortcuts, .logs, .diagnostics].contains($0)
          && $0.isAvailable(state)
      }
      .map(Entry.extra))
    return result
  }
}
