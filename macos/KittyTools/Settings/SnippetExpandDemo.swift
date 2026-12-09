// 设置 › 片段「打关键词展开片段」那一组最上面的演示（2026-12-09，「更多演示」拍板页 https://claude.ai/artifact/GRNL5yZVeeSVgzHZDJZ36R
// N3「全部按推荐」）：左边一小块键盘，打的那个键亮一下；右边一扇文档窗口里一个字一个字打出关键词，打完最后一个字那一下整段换成片段的
// 内容、淡淡闪一下（同真的：打完关键词的最后一个字就展开）。例子是摆出来的（「;addr」→ 一行地址），不读用户存的片段。
// 只占一组，不钉在页头：滚到看得见时演一遍，停在开关那一行上一直演，拨开关演一遍；开关关着时照样演，字是灰的「· 关着」。
// 舞台外框、小屏幕和「停在哪一行」是几块演示共用的（Settings/DemoStage.swift，规矩写在那里）。

import SwiftUI

/// 只有一段：打关键词
enum SnippetExpandDemoScene: Hashable {
  case expand
}

typealias SnippetExpandDemoFocus = DemoFocus<SnippetExpandDemoScene>

/// 舞台上此刻的样子
struct SnippetExpandDemoFrame: Equatable {
  /// 关键词打了几个字
  var typed = 0
  /// 正按着的那个键（亮一下）
  var key: Character?
  /// 换成片段了
  var expanded = false
  /// 换上那一下的底色（淡掉）
  var flash = false

  /// 减弱动态效果时、没停在行上时的那一张：已经换成片段
  static let still = Self(typed: SnippetExpandDemo.keyword.count, expanded: true)
}

struct SnippetExpandDemo: View {
  /// 截图自检：摆某一步（不演）
  let staged: SnippetExpandDemoFrame?
  @Environment(SnippetExpandDemoFocus.self) private var focus: SnippetExpandDemoFocus?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(\.appearsActive) private var appearsActive
  @AppStorage(Prefs.clipboardSnippetExpand) private var expands = true
  @State private var frame: SnippetExpandDemoFrame

  init(staged: SnippetExpandDemoFrame? = nil) {
    self.staged = staged
    _frame = State(initialValue: staged ?? .still)
  }

  /// 摆出来的关键词（不翻：关键词就是打的字）
  static let keyword = ";addr"
  /// 键盘上摆哪几个键（关键词的几个字在里面）
  private static let keys: [Character] = [";", "q", "w", "e", "r", "a", "s", "d", "f", "g"]

  private var play: SnippetExpandDemoFocus.Play {
    let values = ["\(expands)"]
    if staged != nil {
      return .init(scenes: [.expand], loops: false, token: nil, values: values, animates: false)
    }
    return focus?.now(rest: .expand, values: values, canAnimate: !reduceMotion && appearsActive)
      ?? .init(scenes: [.expand], loops: false, token: nil, values: values, animates: false)
  }

  var body: some View {
    DemoStage(caption: caption) {
      keyboard
    } screen: {
      DemoDesk(window: 0) { size in document(size) }
    }
    .task(id: play) {
      await SnippetExpandDemoFocus.run(
        play, focus: focus,
        still: { _ in withTransaction(.instant) { frame = staged ?? .still } },
        cycle: { _ in await cycle() })
    }
  }

  /// 「打 ;addr → 换成片段」；关着的灰字
  private var caption: Text {
    .demoCaption(
      String(localized: "打 \(Self.keyword)"),
      result: expands ? String(localized: "换成片段") : nil, unset: .off)
  }

  // MARK: 键盘

  /// 两排小键帽，正打的那个变强调色
  private var keyboard: some View {
    VStack(spacing: 4) {
      ForEach([Array(Self.keys.prefix(5)), Array(Self.keys.dropFirst(5))], id: \.self) { row in
        HStack(spacing: 4) {
          ForEach(row, id: \.self) { key in
            let hit = frame.key == key
            Text(verbatim: String(key))
              .font(.system(size: 10, weight: .medium, design: .monospaced))
              .foregroundStyle(hit ? Style.onBrand : .secondary)
              .frame(width: 20, height: 18)
              .background(
                RoundedRectangle(cornerRadius: 4, style: .continuous)
                  .fill(hit ? Style.brand : Color(nsColor: .controlColor))
              )
              .overlay(
                RoundedRectangle(cornerRadius: 4, style: .continuous)
                  .strokeBorder(Color(nsColor: .tertiaryLabelColor), lineWidth: 0.5)
              )
              .animation(Style.Curve.hover, value: hit)
          }
        }
      }
    }
  }

  // MARK: 文档

  /// 一扇文档窗口：「寄到：」后面打的关键词和光标；换上片段时那一段底色淡淡闪一下
  private func document(_ size: CGSize) -> some View {
    let typed = String(Self.keyword.prefix(frame.typed))
    return VStack(alignment: .leading, spacing: 6) {
      HStack(spacing: 0) {
        Text("寄到：")
        Text(verbatim: frame.expanded ? String(localized: "北京市朝阳区建国路 1 号") : typed)
          .padding(.horizontal, frame.expanded ? 2 : 0)
          .background(
            RoundedRectangle(cornerRadius: 2, style: .continuous)
              .fill(Style.brand.opacity(frame.flash ? 0.25 : 0))
          )
          .animation(frame.flash ? nil : Style.Curve.highlightOut, value: frame.flash)
        // 光标（不闪：一直闪是常驻动画，这里用不着）
        Rectangle().fill(Style.brand).frame(width: 1, height: 12).padding(.leading, 1)
      }
      .font(.system(size: 11))
      .foregroundStyle(Color.black.opacity(0.85))
      Capsule().fill(Color.black.opacity(0.12)).frame(width: 120, height: 5)
      Capsule().fill(Color.black.opacity(0.12)).frame(width: 90, height: 5)
    }
    .padding(10)
    .frame(width: size.width - 28, height: size.height - 28, alignment: .topLeading)
    .background(ThumbnailBlock(radius: 5))
    .position(x: size.width / 2, y: size.height / 2 + 5)
  }

  // MARK: 演

  /// 一轮：一个字一个字打出关键词（打的那个键亮一下）→ 打完最后一个字整段换成片段、闪一下 → 停一会儿从头来
  private func cycle() async {
    let pause = SnippetExpandDemoFocus.pause
    withTransaction(.instant) { frame = SnippetExpandDemoFrame() }
    guard await pause(500) else { return }
    for character in Self.keyword {
      frame.key = character
      frame.typed += 1
      guard await pause(130) else { return }
      frame.key = nil
      guard await pause(150) else { return }
    }
    if expands {
      frame.expanded = true
      frame.flash = true
      guard await pause(200) else { return }
      frame.flash = false
    }
    _ = await pause(2200)
  }
}
