// 刘海岛跳动条的高低怎么算（2026-12-30，纯函数，不碰系统）：一段声音 → 五段频率各有多响（AudioBands，在声音的线程上算）
// → 五根条各多高（BarLevels，一拍一次）。听声音、开关在 AudioLevels.swift。

import Foundation

/// 五个带通滤波器（RBJ 的二阶带通，峰值增益 1），一个样本五段一起算（SIMD，后三格空着）。
/// 不用 FFT：条只有五根，要的是「低音来了、镲响了」，不要频谱；这样也不用攒窗口、不多占内存，在声音的线程上不分配
nonisolated struct AudioBands {
  /// 每一段的中心（Hz）：底鼓、贝斯、人声、咬字、镲
  static let centers = SIMD8<Float>(90, 240, 650, 1700, 4500, 0, 0, 0)

  private var gain = SIMD8<Float>.zero
  private var a1 = SIMD8<Float>.zero
  private var a2 = SIMD8<Float>.zero
  private var z1 = SIMD8<Float>.zero
  private var z2 = SIMD8<Float>.zero
  private var sum = SIMD8<Float>.zero
  private var count = 0

  init(sampleRate: Double) {
    for band in 0..<5 {
      // 采样率低得离谱（通话用的蓝牙麦 8 kHz）时别越过一半，不然滤波器会发散
      let center = min(Double(Self.centers[band]), sampleRate * 0.4)
      let angle = 2 * Double.pi * center / sampleRate
      let alpha = sin(angle) / (2 * 0.9)
      gain[band] = Float(alpha / (1 + alpha))
      a1[band] = Float(-2 * cos(angle) / (1 + alpha))
      a2[band] = Float((1 - alpha) / (1 + alpha))
    }
  }

  mutating func feed(_ samples: UnsafeBufferPointer<Float>) {
    for sample in samples {
      let input = gain * sample
      let output = input + z1
      z1 = z2 - a1 * output
      z2 = -input - a2 * output
      sum += output * output
    }
    count += samples.count
  }

  /// 上次取走以来每一段的响度（均方根）；一个样本都没有、全是零时都是 0
  mutating func take() -> SIMD8<Float> {
    defer {
      sum = .zero
      count = 0
    }
    guard count > 0 else { return .zero }
    // 送来过坏样本（非数、无穷大）：滤波器里留着它，之后全是坏的——清掉重来
    guard sum.sum().isFinite else {
      z1 = .zero
      z2 = .zero
      return .zero
    }
    return (sum / Float(count)).squareRoot()
  }
}

/// 五段响度 → 五根条各多高（占最高的几成）。每一段只和自己最近最响的时候比：轻的歌、音量小的歌一样跳，低音重的歌也不会只有中间那根动
nonisolated struct BarLevels {
  /// 从左到右各看哪一段：低音在正中、越高越靠边，中间高两头矮的样子就出来了
  private static let order = [3, 1, 0, 2, 4]
  /// 每根最高、最矮到几成
  private static let ceiling: [Float] = [0.66, 0.86, 1, 0.82, 0.6]
  private static let bottom: Float = 0.18
  /// 比最近最响的轻多少分贝就落到底
  private static let range: Float = 14
  /// 「最近最响」一拍降多少（20 拍一秒：约 2.5 秒降一半）；底线约 −54 dB，再轻的不放大（底噪）
  private static let fade: Float = 0.986
  private static let floor: Float = 0.002
  /// 往下落一拍最多落多少：上得快、下得慢
  private static let fall: Float = 0.2

  private var peak = SIMD8<Float>(repeating: Self.floor)
  private var level = SIMD8<Float>.zero

  mutating func step(_ loudness: SIMD8<Float>) -> [CGFloat] {
    peak = pointwiseMax(
      pointwiseMax(peak * Self.fade, loudness), SIMD8(repeating: Self.floor))
    for band in 0..<5 {
      let below = -20 * log10(max(loudness[band], 1e-6) / peak[band])
      level[band] = max(1 - below / Self.range, level[band] - Self.fall, 0)
    }
    return zip(Self.order, Self.ceiling).map { band, top in
      CGFloat(Self.bottom + (top - Self.bottom) * level[band])
    }
  }
}
