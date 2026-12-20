// 设置 › 录制「高级…」里行尾 ⓘ 的小舞台（2026-12-17「设置的演示」第 4 批，mac-whisker/settings.md「设置的演示」）：
// 帧率（30 / 60 顺不顺 + 文件大小条）、编码（H.264 / HEVC 文件大小 + 哪里放得了）、按快捷键后立即开始录音（马上录 / 先出控制条
// 点 ● 才录）。外面的行 2026-12-18 起在右边的演示窗格里（RecordPane.swift）。
// 一切是摆出来的：不录屏、不开麦克风、不写偏好；每一段读它那一行的偏好，改了当场变。

import SwiftUI

/// 录好的一段视频：深色底、播放三角、左上一个红点（同文件夹落入里的视频卡）
private struct RecordedVideoCard: View {
  var body: some View {
    let shape = RoundedRectangle(cornerRadius: 3, style: .continuous)
    ZStack {
      shape.fill(Color(white: 0.16))
      Image(systemName: "play.fill")
        .font(.system(size: 9))
        .foregroundStyle(.white)
        .offset(Style.opticalOffset("play.fill", size: 9))
      Circle().fill(Color(nsColor: .systemRed)).frame(width: 4.5, height: 4.5)
        .offset(x: -15, y: -7)
    }
    .frame(width: 44, height: 24)
    .shotCard(shape)
  }
}

// MARK: ⓘ 弹出框里的（「高级…」）

/// 帧率：同一个滑过去的小球，30 fps 隔得开、看着跳，60 fps 密、看着顺；底下文件大小条，选着的那一边亮
struct FrameRateDemo: View {
  let fps: Int
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 1, staged: staged) { step in
      let caption: Text =
        fps == 60
        ? .demoCaption("60 fps", result: String(localized: "更顺，文件大一半"))
        : .demoCaption("30 fps", result: String(localized: "文件小，快的画面稍跳"))
      StagePlainCanvas(caption: caption) {
        DemoCompareFrame(
          selected: fps == 60 ? .right : .left, leftMeter: step >= 1 ? 0.5 : 0.05,
          rightMeter: step >= 1 ? 0.78 : 0.05
        ) {
          trail(count: 4, shown: step >= 1)
        } right: {
          trail(count: 8, shown: step >= 1)
        }
      }
    }
  }

  /// 小球滑过去留下的几帧：越早的越淡
  private func trail(count: Int, shown: Bool) -> some View {
    let span: CGFloat = 70
    return ZStack(alignment: .leading) {
      ForEach(0..<count, id: \.self) { index in
        Circle()
          .fill(
            Style.brand.opacity(index == count - 1 ? 1 : 0.15 + 0.5 * Double(index) / Double(count))
          )
          .frame(width: 10, height: 10)
          .offset(x: span * CGFloat(index) / CGFloat(count - 1))
          .opacity(shown || index == 0 ? 1 : 0)
      }
    }
    .frame(width: span + 10, height: 14, alignment: .leading)
  }
}

/// 编码：同一段视频，H.264 文件大一些、哪里都放得了；HEVC 小三分之一左右、旧设备可能放不了（那一台淡掉）
struct CodecDemo: View {
  let hevc: Bool
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 1, staged: staged) { step in
      let caption: Text =
        hevc
        ? .demoCaption("HEVC", result: String(localized: "小三分之一，旧设备可能放不了"))
        : .demoCaption(
          "H.264",
          result: String(
            localized: "record.demo.playsEverywhere", defaultValue: "哪里都能放",
            comment: "设置演示的说明：H.264 → 哪里都能放"))
      StagePlainCanvas(caption: caption) {
        DemoCompareFrame(
          selected: hevc ? .right : .left, leftMeter: step >= 1 ? 0.8 : 0.05,
          rightMeter: step >= 1 ? 0.54 : 0.05
        ) {
          sample(oldDevicePlays: true)
        } right: {
          sample(oldDevicePlays: false)
        }
      }
    }
  }

  private func sample(oldDevicePlays: Bool) -> some View {
    HStack(spacing: 8) {
      RecordedVideoCard()
      HStack(spacing: 4) {
        ForEach(["desktopcomputer", "iphone", "tv"].indices, id: \.self) { index in
          let plays = oldDevicePlays || index < 2
          Image(systemName: ["desktopcomputer", "iphone", "tv"][index])
            .font(.system(size: 10))
            .foregroundStyle(plays ? AnyShapeStyle(.secondary) : AnyShapeStyle(.quaternary))
            .overlay(alignment: .bottomTrailing) {
              Image(systemName: plays ? "checkmark.circle.fill" : "xmark.circle.fill")
                .font(.system(size: 6))
                .foregroundStyle(Color(nsColor: plays ? .systemGreen : .systemOrange))
                .offset(x: 3, y: 2)
            }
        }
      }
    }
  }
}

/// 按快捷键后立即开始录音：开着时按下去马上录（红点、计时）；关着时先出控制条，点 ● 才开始
struct StartsImmediatelyDemo: View {
  let on: Bool
  var staged: Int? = nil
  /// 录音的快捷键（默认没有：那就画一个麦克风键帽，代表菜单栏、启动器里的「录音」）
  @AppStorage(HotKeyAction.audioRecord.prefsKey) private var audioKey: Data?

  var body: some View {
    DemoStepper(last: 2, staged: staged) { step in
      let key = HotKey.stored(audioKey, fallback: HotKeyAction.audioRecord.defaultHotKey)?.display
      let caption: Text =
        on
        ? .demoCaption(String(localized: "开始录音"), result: String(localized: "马上开始录"))
        : .demoCaption(String(localized: "开始录音"), result: String(localized: "先出控制条，点 ● 才录"))
      let recording = step >= 1 && (on || step >= 2)
      StagePlainCanvas(caption: caption) {
        HStack(spacing: 18) {
          if let key {
            DemoKeyCombo(keys: [key], held: step == 1, lit: step == 1).scaleEffect(0.85)
          } else {
            DemoKey(held: step == 1, lit: step == 1) {
              Image(systemName: "mic.fill").font(.system(size: 12, weight: .semibold))
                .frame(width: 30, height: 28)
            }
          }
          AudioBarSketch(recording: recording, clicking: !on && step >= 2)
            .opacity(step >= 1 ? 1 : 0)
            .scaleEffect(step >= 1 ? 1 : 0.9)
        }
      }
    }
  }
}

/// 录音控制条：没开始时中间一个大 ●（待录），录着时红点 + 计时 + 跳着的电平
private struct AudioBarSketch: View {
  let recording: Bool
  /// 指针点着 ●（关着「立即开始」时第二步）
  var clicking = false

  var body: some View {
    HStack(spacing: 8) {
      Image(systemName: "mic.fill").font(.system(size: 9, weight: .semibold))
        .foregroundStyle(.white.opacity(0.85))
      if recording {
        Circle().fill(Color(nsColor: .systemRed)).frame(width: 6, height: 6)
        Text(verbatim: "0:03").font(.system(size: 9, weight: .medium).monospacedDigit())
          .foregroundStyle(.white)
        HStack(spacing: 2) {
          ForEach([5.0, 9, 6, 11, 7, 4].indices, id: \.self) { index in
            RoundedRectangle(cornerRadius: 1, style: .circular).fill(.white.opacity(0.85))
              .frame(width: 2, height: [5.0, 9, 6, 11, 7, 4][index])
          }
        }
      } else {
        Capsule().fill(.white.opacity(0.35)).frame(width: 40, height: 2)
      }
      ZStack {
        Circle().strokeBorder(.white.opacity(0.9), lineWidth: 1.5)
        if recording {
          RoundedRectangle(cornerRadius: 1.5, style: .continuous).fill(Color(nsColor: .systemRed))
            .frame(width: 7, height: 7)
        } else {
          Circle().fill(Color(nsColor: .systemRed)).padding(3)
        }
      }
      .frame(width: 18, height: 18)
      .overlay(alignment: .bottomTrailing) {
        if clicking { StageCursor().offset(x: 6, y: 8) }
      }
    }
    .padding(.horizontal, 10)
    .frame(height: 28)
    .background(.black.opacity(0.78), in: Capsule())
  }
}
