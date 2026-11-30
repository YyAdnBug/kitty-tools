// 底栏左边的就地提示（mac-whisker §6 剪贴板 / 启动器）：剪贴板面板和启动器共用同一种提示和画法——
// 「✓ 已复制」（systemGreen 圆底上的白对勾）/「⚠ 只复制了第 1 条」（只染三角）/「已删除 N 条 · 撤销 ⌘Z」；提示的字都是 secondary
// （撤销是 brandInk 文字按钮）。带撤销的停 5 秒，其余 1.6 秒；计时和播报在各自的 model 里（焦点一直在搜索框，要主动播报）。
// 「⚠ 刚才有 1 条疑似密钥或卡号没有记录 · 设置…」（剪贴板面板呼出时说一次，产品体检 D8）：同 warning 只染三角，要读一会儿、
// 可能要点，停 5 秒。
// 另有 UpdateBarHint：有新版本时两个面板底栏里常驻的「更新到 x」。

import SwiftUI

/// 字收的是能本地化的（调用处的字面量会被抽进目录），建的时候按当前语言取好；用户的数据传 "\(x)"
struct BarNotice: Hashable {
  enum Kind: Hashable {
    case message
    /// 没做全（如「只复制了第 1 条」）：不带成功的绿色对勾
    case warning
    /// 后面跟「撤销 ⌘Z」
    case undo
    /// 没做的事要用户知道（剪贴板没记下来的复制，D8）：同 warning；settings 时后面跟「设置…」
    case notice(settings: Bool)
  }

  let kind: Kind
  let text: String

  static func message(_ text: LocalizedStringResource) -> Self {
    Self(kind: .message, text: String(localized: text))
  }

  static func warning(_ text: LocalizedStringResource) -> Self {
    Self(kind: .warning, text: String(localized: text))
  }

  static func undo(_ text: LocalizedStringResource) -> Self {
    Self(kind: .undo, text: String(localized: text))
  }

  static func notice(_ text: String, settings: Bool) -> Self {
    Self(kind: .notice(settings: settings), text: text)
  }

  /// 停多久：带撤销的、要读一会儿的 5 秒，其余 1.6 秒
  var seconds: Double {
    switch kind {
    case .undo, .notice: 5
    default: 1.6
    }
  }
}

/// 有新版本时底栏里常驻的「更新到 x」（剪贴板面板、启动器共用，2026-10-06；对标 Alfred 窗口底部的小提示）：跟在左边的
/// 条数 / 种类后面，就地提示出来时让开；点了先收起面板，再下载安装、装好自动重新打开（同菜单栏菜单顶上那一项，符号也是
/// 同一个；进度和失败原因在刘海岛上）。Updater 从环境里取：没给（单测、多数截图自检）、没有新版本或跳过了这一版
/// （X11）时什么都不画
struct UpdateBarHint: View {
  /// 收起所在的面板
  let dismiss: () -> Void
  @Environment(Updater.self) private var updater: Updater?

  var body: some View {
    if let updater, let release = updater.nudge {
      if let obstacle = updater.obstacle {
        // 这份 App 原地换不了（第五轮体检 E10）：改成去发布页，悬停写原因
        Button {
          dismiss()
          updater.openPage(release)
        } label: {
          Label("到发布页下载 \(release.version)", systemImage: "arrow.down.circle.fill")
            .lineLimit(1)
            .foregroundStyle(Style.brandInk)
            .contentShape(.rect)
        }
        .pointerStyle(.link)
        .help(obstacle.reason)
        .accessibilityHint(obstacle.reason)
      } else {
        Button {
          dismiss()
          Task { await updater.install() }
        } label: {
          Label("更新到 \(release.version)", systemImage: "arrow.down.circle.fill")
            .foregroundStyle(Style.brandInk)
            .contentShape(.rect)
        }
        .pointerStyle(.link)
        .help("有新版本：下载并安装 \(release.version)，装好自动重新打开")
        .accessibilityHint("有新版本，下载安装后自动重新打开")
      }
    }
  }
}

struct BarNoticeView: View {
  let notice: BarNotice
  /// 点「撤销」
  let undo: () -> Void
  /// 点「设置…」（notice(settings: true)）
  var settings: () -> Void = {}

  var body: some View {
    let text = notice.text
    switch notice.kind {
    case .message:
      // 只染图标：白对勾、systemGreen 圆底（palette 的两层；以前两层都给了绿，对勾和圆底融成一个实心绿点）。
      // 字不上色（绿字在浅色底上对比度不够，同下面的 warning），用 secondary：就地提示是状态、不是能点的动作
      // （mac-whisker §3「面板里共用的几件」）。写明而不靠继承：剪贴板的底栏整条默认 secondary，启动器的没有这个默认，
      // 不写的话同一条提示在两块面板上深浅不一样
      Label {
        Text(text).foregroundStyle(.secondary)
      } icon: {
        Image(systemName: "checkmark.circle.fill")
          .symbolRenderingMode(.palette)
          .foregroundStyle(.white, Color(nsColor: .systemGreen))
      }
      .symbolEffect(.bounce, value: text)
    case .warning:
      // 只染三角：橙字在浅色底上对比度不够，字不上色、同样用 secondary
      Label {
        Text(text).foregroundStyle(.secondary)
      } icon: {
        Image(systemName: "exclamationmark.triangle.fill")
          .foregroundStyle(Color(nsColor: .systemOrange))
      }
    case .notice(let opensSettings):
      HStack(spacing: 8) {
        Label {
          Text(text).foregroundStyle(.secondary).lineLimit(1).truncationMode(.tail)
        } icon: {
          Image(systemName: "exclamationmark.triangle.fill")
            .foregroundStyle(Color(nsColor: .systemOrange))
        }
        if opensSettings {
          Text("·").foregroundStyle(.tertiary)
          Button(action: settings) {
            Text("设置…").foregroundStyle(Style.brandInk)
          }
          .pointerStyle(.link)
          .accessibilityHint(text)
        }
      }
    case .undo:
      HStack(spacing: 8) {
        Text(text).foregroundStyle(.secondary)
        Text("·").foregroundStyle(.tertiary)
        Button(action: undo) {
          HStack(spacing: 6) {
            Text("撤销").foregroundStyle(Style.brandInk)
            KeyCap("⌘Z")
          }
        }
        .pointerStyle(.link)
        .accessibilityLabel("撤销")
        .accessibilityHint(text)
      }
    }
  }
}
