// 设置 › 片段在右边演示窗格里的画面（2026-12-18 右侧窗格推到全部页，骨架在 SettingsDemoPane.swift，共用小件在 PaneParts.swift）。
// 一小块写实的桌面，一扇写信的窗口（邮件的真图标）：正文里一个字一个字打出片段的关键词「;addr」，打完最后一个字那一下整段换成
// 片段的内容（一行收件地址）、淡淡闪一下（同真的：打完关键词就展开）；关着「打关键词展开片段」时关键词原样留着。
// 右下角一小块剪贴板面板里的片段那一条（关键词等宽字 + 片段的叫法），表示关键词是在面板里给片段设的。
// 一切是摆出来的：不读用户存的片段、不发键、不写偏好。

import SwiftUI

struct SnippetsPane: View {
  let item: SettingsItem?
  /// 过程类演到第几步（SettingsPaneCard 给；不是过程的行一直是 0）
  let step: Int
  @AppStorage(Prefs.clipboardSnippetExpand) private var expands = true
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  /// 画面里能被指的几块
  enum Spot: Hashable { case typed, snippet }

  /// 摆出来的关键词（不翻：关键词就是打的字）
  static let keyword = ";addr"

  private static let size = SettingsPaneCard.picture

  static func point(_ item: SettingsItem?) -> PanePoint {
    switch item {
    case .snippetsExpand?:
      PanePoint(
        spot: Spot.typed, tag: "打关键词的地方", note: "在任何 App 里打出片段的关键词，打完最后一个字就换成片段的内容。",
        beats: [600, 220, 220, 220, 220, 220, 2200])
    default:
      PanePoint(title: "片段现在的样子", note: "停在左边任意一行上，这里就指给你看它管的是哪一块。")
    }
  }

  /// 第几步打到第几个字（0 = 还没打；关键词打完之后再一步是展开）
  private var typed: Int {
    item == .snippetsExpand ? min(step, Self.keyword.count) : Self.keyword.count
  }

  /// 展开了：打完关键词的下一步（没停在这一行时画最后的样子）；关着时不展开
  private var expanded: Bool {
    expands && (item != .snippetsExpand || step > Self.keyword.count)
  }

  var body: some View {
    ZStack(alignment: .topLeading) {
      PaneDesk()
      mail.offset(x: 10, y: 18)
      snippetRow.offset(x: 112, y: Self.size.height - 46)
    }
    .frame(width: Self.size.width, height: Self.size.height, alignment: .topLeading)
    .clipped()
    .animation(reduceMotion ? nil : Style.Motion.settle.curve, value: expands)
    .accessibilityHidden(true)
  }

  /// 写信的窗口：收件人、主题，正文里打关键词的那一行
  private var mail: some View {
    PaneWindow(title: Text("新邮件"), size: CGSize(width: 210, height: 118)) {
      VStack(alignment: .leading, spacing: 0) {
        field("收件人：", value: "lin@example.com")
        Hairline()
        field("主题：", value: String(localized: "寄样品的地址"))
        Hairline()
        VStack(alignment: .leading, spacing: 4) {
          Text("你好，样品请寄到：").font(.system(size: 8))
          typedLine
          Text("谢谢！").font(.system(size: 8))
        }
        .padding(7)
      }
      .foregroundStyle(Color(nsColor: .textColor))
    }
    .overlay(alignment: .topTrailing) {
      PaneAppIcon(bundle: "com.apple.mail", symbol: "envelope.fill", color: .blue)
        .frame(width: 16, height: 16)
        .offset(x: 5, y: -5)
    }
  }

  private func field(_ label: LocalizedStringResource, value: String) -> some View {
    HStack(spacing: 4) {
      Text(plain: label).foregroundStyle(.secondary)
      Text(verbatim: value)
    }
    .font(.system(size: 7.5))
    .padding(.horizontal, 7)
    .frame(height: 15)
  }

  /// 打关键词的那一行：打到的几个字 + 光标；展开后是一行地址、淡淡闪一下
  private var typedLine: some View {
    let flash = expanded && item == .snippetsExpand && step == Self.keyword.count + 1
    return HStack(spacing: 0) {
      if expanded {
        Text("上海市徐汇区漕溪北路 88 号 1203 室").font(.system(size: 8))
          .padding(.horizontal, 1)
          .background(
            RoundedRectangle(cornerRadius: 2).fill(Style.brand.opacity(flash ? 0.22 : 0))
          )
          .transition(.opacity)
      } else {
        Text(verbatim: String(Self.keyword.prefix(typed)))
          .font(.system(size: 8.5, design: .monospaced))
          .foregroundStyle(expands ? Color(nsColor: .textColor) : .secondary)
      }
      Rectangle().fill(Style.brand).frame(width: 1, height: 10)
      if !expands && typed == Self.keyword.count {
        Text("关着，不展开").font(.system(size: 6.5, weight: .medium)).foregroundStyle(.secondary)
          .padding(.horizontal, 4)
          .background(Style.controlFill, in: Capsule())
          .padding(.leading, 5)
      }
    }
    .frame(height: 12)
    .paneSpot(Spot.typed)
  }

  /// 剪贴板面板里的那条片段：关键词 + 片段的叫法
  private var snippetRow: some View {
    HStack(spacing: 5) {
      Image(systemName: "text.badge.star").font(.system(size: 8))
        .foregroundStyle(Style.Family.clipboard)
      Text(verbatim: Self.keyword).font(.system(size: 8, design: .monospaced))
        .padding(.horizontal, 3)
        .background(Style.brand.opacity(0.14), in: RoundedRectangle(cornerRadius: 3))
      Text("收件地址").font(.system(size: 8)).foregroundStyle(.secondary)
      Spacer(minLength: 0)
    }
    .padding(.horizontal, 7)
    .frame(width: 134, height: 24)
    .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 7, style: .continuous))
    .overlay(RoundedRectangle(cornerRadius: 7, style: .continuous).hairlineBorder())
    .shadow(color: .black.opacity(0.2), radius: 5, y: 2)
    .paneSpot(Spot.snippet)
  }
}
