// 设置 › 通用「高级…」里两行 ⓘ 弹出框的演示（2026-12-17「设置的演示」第 7 批，mac-whisker/settings.md「设置的演示」）：触控板触感
// （框选吸到窗口边，触控板上一圈波纹）、数据目录（一份数据落进文件夹）。通用页外面和子页 2026-12-18 起改成右边的演示窗格
// （GeneralPane.swift / GeneralSubpagePane.swift）。
// 一切是摆出来的：不给触感、不碰文件、不写偏好。

import SwiftUI

// MARK: 「高级…」里的 ⓘ 演示

/// 触控板触感：左边一块框选往窗口边上拖、吸住，右边触控板上一圈波纹（关着时没有波纹）
struct GeneralHapticsDemo: View {
  let on: Bool
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 1, staged: staged) { step in
      StagePlainCanvas(
        caption: .demoCaption(
          String(localized: "框选吸到窗口边"), result: on ? String(localized: "触控板轻轻一下") : nil,
          unset: .off)
      ) {
        HStack(spacing: 16) {
          // 一扇窗口，框选的虚线框往它的右边吸
          ZStack(alignment: .topLeading) {
            VStack(spacing: 0) {
              Color.primary.opacity(0.12).frame(height: 7)
              Color(nsColor: .textBackgroundColor)
            }
            .frame(width: 52, height: 40)
            .clipShape(RoundedRectangle(cornerRadius: 4, style: .continuous))
            .overlay(
              RoundedRectangle(cornerRadius: 4, style: .continuous)
                .strokeBorder(Color(nsColor: .tertiaryLabelColor), lineWidth: 1))
            Rectangle()
              .strokeBorder(Style.brand, style: StrokeStyle(lineWidth: 1.2, dash: [3, 2]))
              // 吸住时框贴着窗口外沿（往外让 2 pt，窗口的边还看得见）
              .frame(width: step >= 1 ? 56 : 40, height: step >= 1 ? 44 : 30)
              .offset(x: step >= 1 ? -2 : 8, y: step >= 1 ? -2 : 6)
          }
          .frame(width: 80, height: 60)
          DemoHapticRipple(
            enabled: on, pulse: step >= 1 ? 0.7 : 0, size: CGSize(width: 96, height: 60))
        }
      }
    }
  }
}

/// 数据目录：一份数据飞进文件夹、落进去打个勾
struct GeneralDataFolderDemo: View {
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 1, staged: staged) { step in
      DemoCanvas(caption: "数据库、图片、备份 → 都在这里") {
        DemoFolderDrop(progress: step >= 1 ? 1 : 0.15)
      }
    }
  }
}
