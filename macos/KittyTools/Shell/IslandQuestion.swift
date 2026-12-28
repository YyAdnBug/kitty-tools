// 岛上「别的程序在问你」的那张卡（issue #113 第二步，PLAN §10「外部的提问」）：第一行是 Kitty 写的「「X」在问你」，那个程序的字从
// 第二行起、整段露着不截断；按钮单独一行，全是灰的（Kitty 不替你推荐哪个），第一个在最右（同别的卡片）；最下面写清点了会怎样。
// 和 Kitty 自己的问法（图标是 Kitty 的、标题后面跟着白底的「允许」）一眼分得开。一出来就是展开的样子，指针移上去不变。

import AppKit
import SwiftUI

extension Island {
  /// 别的程序问的那一句（PublicLinks+Ask）；id：两句一模一样的也是两张卡
  struct Question: Equatable {
    let id: UUID
    let title: String
    let body: String?
  }

  /// 问题刚出来（或者被别的提示盖过又回来）多久之内按钮点了不算：那一下多半是冲着原来在那儿的东西去的
  static let questionGuard = Duration.seconds(1)
  /// 按钮那一行最多多宽（卡片最宽 460，左右各 18）
  private static let buttonRoom = maxWidth - 36

  /// 几个按钮一行放不放得下（纯函数）；放不下就一个一行
  static func fitsRow(_ buttons: [String]) -> Bool {
    let font = NSFont.systemFont(ofSize: 12, weight: .semibold)
    let widths = buttons.map {
      ($0 as NSString).size(withAttributes: [.font: font]).width.rounded(.up) + 20
    }
    return widths.reduce(0, +) + CGFloat(max(buttons.count - 1, 0)) * 8 <= buttonRoom
  }

  /// 标题和说明在卡片里放不放得下（纯函数）：字数有上限，可有的字符一个就占几十个字的地方（U+FDFD）、满篇表情也更高，
  /// 会把按钮挤出窗口。300 = 窗口（boardHeight + 72）减去按钮竖排时别的几行；写满上限的中文是 288
  static func fitsCard(_ title: String, _ body: String?) -> Bool {
    let heights = [(title, NSFont.Weight.semibold), (body ?? "", .regular)].map { text, weight in
      NSAttributedString(
        string: text, attributes: [.font: NSFont.systemFont(ofSize: 13, weight: weight)]
      ).boundingRect(
        with: CGSize(width: buttonRoom - 32, height: .greatestFiniteMagnitude),
        options: [.usesLineFragmentOrigin, .usesFontLeading]
      ).height
    }
    return heights.reduce(0, +) <= 300
  }
}

/// 卡片里第一行以下的部分
struct IslandQuestion: View {
  let island: Island
  let question: Island.Question
  /// 头 1 秒按钮是淡的（点了不算在 Island.perform 里挡）；摆出来的岛直接是能点的样子
  @State private var isReady: Bool

  init(island: Island, question: Island.Question) {
    self.island = island
    self.question = question
    _isReady = State(initialValue: island.isStaged)
  }

  var body: some View {
    VStack(alignment: .leading, spacing: 0) {
      VStack(alignment: .leading, spacing: 3) {
        Text(question.title)
          .font(.system(size: 13, weight: .semibold))
          .foregroundStyle(.white.opacity(0.95))
        if let body = question.body {
          Text(body)
            .font(.system(size: 13))
            .foregroundStyle(.white.opacity(0.7))
        }
      }
      .fixedSize(horizontal: false, vertical: true)
      .padding(.leading, 32)
      .padding(.bottom, 12)
      let row =
        Island.fitsRow(island.actions.map(\.title))
        ? AnyLayout(HStackLayout(spacing: 8))
        : AnyLayout(VStackLayout(alignment: .trailing, spacing: 6))
      row { buttons }
        .frame(maxWidth: .infinity, alignment: .trailing)
        .opacity(isReady ? 1 : 0.4)
        .animation(.easeOut(duration: Style.fadeIn), value: isReady)
        .padding(.bottom, 12)
    }
    .task {
      try? await Task.sleep(for: Island.questionGuard)
      if !Task.isCancelled { isReady = true }
    }
  }

  /// 一行时第一个在最右、一列时第一个在最上：键盘的 ←→ 按一行的样子走（Island.buttonStep）
  @ViewBuilder private var buttons: some View {
    let numbered = Array(island.actions.enumerated())
    ForEach(
      Island.fitsRow(island.actions.map(\.title)) ? numbered.reversed() : numbered, id: \.offset
    ) {
      index, action in
      IslandButton(
        title: action.title, prominent: false, selected: island.buttonSelection == index
      ) { island.perform(action) }
    }
  }
}
