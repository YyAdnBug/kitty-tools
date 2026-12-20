// 设置 › 访达右键「高级…」里三行 ⓘ 弹出框的小舞台（2026-12-17「设置的演示」第 9 批，mac-whisker/settings.md「设置的演示」）：
// 模板文件夹（一个文件飞进去，「新建文件 ▸」里多一行）、在访达里 ⌘X ⌘V（文件挪过去，关着时没反应）、解压后移到废纸篓。
// 访达右键页外面的行 2026-12-18 起在右边的演示窗格里（FinderMenuPane.swift）。前面两样小件（一个文件、一张右键菜单）是它们共用的。
// 一切是摆出来的：不读访达、不碰文件、不写偏好。

import SwiftUI

// MARK: 共用的小件

/// 一个文件：白纸、上面一道颜色
struct FinderDemoFile: View {
  let color: Color

  var body: some View {
    let width: CGFloat = 15
    VStack(spacing: 2) {
      color.frame(height: 3)
      Capsule().fill(Color.black.opacity(0.18)).frame(height: 1.5).padding(.horizontal, 2)
      Capsule().fill(Color.black.opacity(0.12)).frame(height: 1.5).padding(.horizontal, 2)
      Spacer(minLength: 0)
    }
    .frame(width: width, height: width * 1.25)
    .background(Color.white)
    .clipShape(RoundedRectangle(cornerRadius: 2, style: .continuous))
    .overlay(
      RoundedRectangle(cornerRadius: 2, style: .continuous)
        .strokeBorder(Color.black.opacity(0.2), lineWidth: 0.5))
  }
}

/// 一张右键菜单：一行一个彩色方块 + 灰条，亮的那一行铺系统菜单的选中色
struct FinderDemoMenu: View {
  /// 菜单里的一行：彩色方块 + 一条灰的「字」
  struct Row {
    var tint: Color
    var width: CGFloat
  }

  let rows: [Row]
  let highlighted: Int?

  var body: some View {
    VStack(alignment: .leading, spacing: 0) {
      ForEach(rows.indices, id: \.self) { index in
        let row = rows[index]
        let lit = index == highlighted
        HStack(spacing: 4) {
          RoundedRectangle(cornerRadius: 2, style: .continuous).fill(row.tint)
            .frame(width: 7, height: 7)
          Capsule().fill(lit ? Color.white.opacity(0.9) : Color.primary.opacity(0.3))
            .frame(width: row.width, height: 2.5)
          Spacer(minLength: 2)
        }
        .padding(.horizontal, 4)
        .frame(width: 76, height: 11)
        .background {
          if lit {
            RoundedRectangle(cornerRadius: 2.5, style: .continuous)
              .fill(Color(nsColor: .selectedContentBackgroundColor))
          }
        }
      }
    }
    .padding(2.5)
    .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 4, style: .continuous))
    .overlay(
      RoundedRectangle(cornerRadius: 4, style: .continuous)
        .strokeBorder(Color.primary.opacity(0.14), lineWidth: 0.5)
    )
    .shadow(color: .black.opacity(0.18), radius: 3, y: 1)
  }
}

// MARK: 「高级…」里的 ⓘ 演示

/// 模板文件夹：一个文件飞进模板文件夹 →「新建文件 ▸」的子菜单里多一行（亮着）
struct FinderTemplateDemo: View {
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 2, staged: staged) { step in
      DemoCanvas(caption: "放进模板文件夹 → 新建文件里多一项") {
        HStack(spacing: 6) {
          DemoFolderDrop(progress: step >= 1 ? 1 : 0.15)
            .frame(width: 180)
          FinderDemoMenu(
            rows: [
              .init(tint: Color(nsColor: .systemBlue), width: 30),
              .init(tint: Color(nsColor: .systemGreen), width: 24),
            ] + (step >= 2 ? [.init(tint: Color(nsColor: .systemOrange), width: 34)] : []),
            highlighted: step >= 2 ? 2 : nil
          )
          .animation(Style.Motion.settle.curve, value: step)
        }
      }
    }
  }
}

/// 在访达里 ⌘X、⌘V：开着时左边窗口里的文件按 ⌘X 变淡（剪下来），右边窗口按 ⌘V 它挪过去；关着时 ⌘X 没反应，文件留在原地
struct FinderKeysDemo: View {
  let on: Bool
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 2, staged: staged) { step in
      DemoCanvas(caption: caption, captionTone: on ? .primary : .secondary) {
        HStack(spacing: 14) {
          DemoKeyCombo(keys: ["⌘", step >= 2 ? "V" : "X"], held: step >= 1, lit: on && step >= 1)
          HStack(spacing: 8) {
            pane(has: !(on && step >= 2), cut: on && step == 1)
            Image(systemName: "arrow.right")
              .font(.system(size: 10, weight: .semibold))
              .foregroundStyle(on ? Style.brand : Color.secondary)
            pane(has: on && step >= 2, cut: false)
          }
        }
        .animation(Style.Motion.glide.curve, value: step)
      }
    }
  }

  /// 三目里的两个字只有第一个抽得进目录（TRANSLATION.md 二）：分开写
  private var caption: LocalizedStringResource {
    if on { return "⌘X 再 ⌘V → 文件挪过来" }
    return "⌘X 再 ⌘V · 关着"
  }

  /// 一扇小窗口：里面有没有那个文件、剪下来时变淡
  private func pane(has: Bool, cut: Bool) -> some View {
    ZStack {
      ThumbnailBlock(radius: 4)
      FinderDemoFile(color: Color(nsColor: .systemBlue))
        .opacity(has ? (cut ? 0.4 : 1) : 0)
    }
    .frame(width: 46, height: 40)
  }
}

/// 解压后把压缩包移到废纸篓：压缩包解出一个文件夹；开着时压缩包再飞进废纸篓，关着时留在原地
struct FinderTrashAfterExtractDemo: View {
  let on: Bool
  var staged: Int? = nil

  private var caption: LocalizedStringResource {
    if on { return "解压好了 → 压缩包进废纸篓" }
    return "解压好了 → 压缩包留着"
  }

  var body: some View {
    DemoStepper(last: 2, staged: staged) { step in
      DemoCanvas(caption: caption) {
        HStack(spacing: 16) {
          KindTile(symbol: "doc.zipper", color: FinderMenuItem.compress.tint, size: 28)
            .scaleEffect(on && step >= 2 ? 0.4 : 1)
            .offset(x: on && step >= 2 ? 120 : 0, y: on && step >= 2 ? 6 : 0)
            .opacity(on && step >= 2 ? 0 : 1)
          Image(systemName: "folder.fill")
            .font(.system(size: 28))
            .foregroundStyle(Color(nsColor: .systemBlue))
            .scaleEffect(step >= 1 ? 1 : 0.6)
            .opacity(step >= 1 ? 1 : 0)
          Image(systemName: on && step >= 2 ? "trash.fill" : "trash")
            .font(.system(size: 24))
            .foregroundStyle(.secondary)
            .scaleEffect(on && step >= 2 ? 1.08 : 1)
        }
        .animation(Style.Motion.glide.curve, value: step)
      }
    }
  }
}
