// 基于轻量级 DBNet（ch_PP-OCRv4_det fp16 CoreML，约 2.4 MB）的像素级文本检测器。
// 专门用于截图翻译原位覆盖：先把图上每一块独立的文字区域精准框出来（避免 Vision 把同一行的菜单项粘成一串、
// 或把图标并进文字里），再把每个独立框交给 Vision 认字。模型缺失或异常时返回 nil，调用方无缝退回纯 Vision。

import CoreGraphics
import CoreML
import Foundation
import Synchronization

nonisolated enum TextBoxDetector {
  private static let inputSize = 960
  private static let mean: (Float, Float, Float) = (0.485, 0.456, 0.406)
  private static let std: (Float, Float, Float) = (0.229, 0.224, 0.225)
  /// 二值化阈值略高于常规 0.3，减少紧邻文字的小图标或下拉箭头粘连
  private static let pixelThreshold: Float = 0.35
  private static let boxScoreThreshold: Float = 0.50

  private static let cache = Mutex<MLModel?>(nil)

  /// 释放常驻的 CoreML 检测模型（随 OCR.releaseModel 空闲回收）
  static func releaseModel() {
    cache.withLock { $0 = nil }
  }

  /// 检测图中所有独立文字块，返回归一化坐标矩形（原点左下，与 Vision / OCR.Line 一致），按从上到下、从左到右排序。
  /// 模型不可用或推理失败返回 nil；图里没有文字返回 []。
  static func detect(in image: CGImage) -> [CGRect]? {
    guard image.width > 0, image.height > 0, let model = loadModel() else { return nil }
    let origW = image.width
    let origH = image.height
    let scale = min(Double(inputSize) / Double(origW), Double(inputSize) / Double(origH), 1.0)
    let scaledW = max(1, Int((Double(origW) * scale).rounded()))
    let scaledH = max(1, Int((Double(origH) * scale).rounded()))

    let space = CGColorSpaceCreateDeviceRGB()
    guard
      let ctx = CGContext(
        data: nil, width: inputSize, height: inputSize, bitsPerComponent: 8,
        bytesPerRow: inputSize * 4, space: space,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue),
      let raw = ctx.data
    else { return nil }

    memset(raw, 0, inputSize * inputSize * 4)
    ctx.interpolationQuality = .high
    // CGContext 原点左下：把缩放图画到左上角 (y = inputSize - scaledH)，内存第 0 行即图像顶部
    ctx.draw(image, in: CGRect(x: 0, y: inputSize - scaledH, width: scaledW, height: scaledH))

    guard
      let array = try? MLMultiArray(
        shape: [1, 3, NSNumber(value: inputSize), NSNumber(value: inputSize)], dataType: .float32)
    else { return nil }

    let dst = array.dataPointer.assumingMemoryBound(to: Float.self)
    let src = raw.assumingMemoryBound(to: UInt8.self)
    let plane = inputSize * inputSize
    memset(dst, 0, 3 * plane * MemoryLayout<Float>.stride)
    let scaleB: Float = 1.0 / (255.0 * std.0)
    let biasB: Float = -mean.0 / std.0
    let scaleG: Float = 1.0 / (255.0 * std.1)
    let biasG: Float = -mean.1 / std.1
    let scaleR: Float = 1.0 / (255.0 * std.2)
    let biasR: Float = -mean.2 / std.2
    let dstG = dst.advanced(by: plane)
    let dstR = dst.advanced(by: 2 * plane)
    for y in 0..<scaledH {
      let rowBase = y * inputSize
      for x in 0..<scaledW {
        let idx = rowBase + x
        let p = idx * 4
        // PaddleOCR DBNet 训练输入为 BGR 顺序
        dst[idx] = Float(src[p + 2]) * scaleB + biasB
        dstG[idx] = Float(src[p + 1]) * scaleG + biasG
        dstR[idx] = Float(src[p]) * scaleR + biasR
      }
    }

    guard
      let input = try? MLDictionaryFeatureProvider(dictionary: [
        "image": MLFeatureValue(multiArray: array)
      ]),
      let output = try? model.prediction(from: input),
      let prob = output.featureValue(for: "prob")?.multiArrayValue
    else { return nil }

    let pPtr = prob.dataPointer.assumingMemoryBound(to: Float.self)
    var visited = [Bool](repeating: false, count: scaledW * scaledH)
    var queue = [Int](repeating: 0, count: 4096)
    var pixelRects: [CGRect] = []

    for y in 0..<scaledH {
      for x in 0..<scaledW {
        let idx = y * scaledW + x
        if visited[idx] { continue }
        if pPtr[y * inputSize + x] < pixelThreshold { continue }
        visited[idx] = true
        var head = 0
        var tail = 0
        queue[tail] = idx
        tail += 1
        var minX = x
        var maxX = x
        var minY = y
        var maxY = y
        var sumScore: Float = 0
        var count = 0

        while head < tail {
          let cur = queue[head]
          head += 1
          let cx = cur % scaledW
          let cy = cur / scaledW
          sumScore += pPtr[cy * inputSize + cx]
          count += 1
          if cx < minX { minX = cx }
          if cx > maxX { maxX = cx }
          if cy < minY { minY = cy }
          if cy > maxY { maxY = cy }
          // 4 邻域连通域
          if cx > 0 {
            let nIdx = cy * scaledW + (cx - 1)
            if !visited[nIdx], pPtr[cy * inputSize + (cx - 1)] >= pixelThreshold {
              visited[nIdx] = true
              if tail >= queue.count {
                queue.append(contentsOf: repeatElement(0, count: queue.count))
              }
              queue[tail] = nIdx
              tail += 1
            }
          }
          if cx + 1 < scaledW {
            let nIdx = cy * scaledW + (cx + 1)
            if !visited[nIdx], pPtr[cy * inputSize + (cx + 1)] >= pixelThreshold {
              visited[nIdx] = true
              if tail >= queue.count {
                queue.append(contentsOf: repeatElement(0, count: queue.count))
              }
              queue[tail] = nIdx
              tail += 1
            }
          }
          if cy > 0 {
            let nIdx = (cy - 1) * scaledW + cx
            if !visited[nIdx], pPtr[(cy - 1) * inputSize + cx] >= pixelThreshold {
              visited[nIdx] = true
              if tail >= queue.count {
                queue.append(contentsOf: repeatElement(0, count: queue.count))
              }
              queue[tail] = nIdx
              tail += 1
            }
          }
          if cy + 1 < scaledH {
            let nIdx = (cy + 1) * scaledW + cx
            if !visited[nIdx], pPtr[(cy + 1) * inputSize + cx] >= pixelThreshold {
              visited[nIdx] = true
              if tail >= queue.count {
                queue.append(contentsOf: repeatElement(0, count: queue.count))
              }
              queue[tail] = nIdx
              tail += 1
            }
          }
        }

        let bw = maxX - minX + 1
        let bh = maxY - minY + 1
        guard bw >= 3, bh >= 3 else { continue }
        guard sumScore / Float(count) >= boxScoreThreshold else { continue }

        // DBNet unclip 扩张：完整包住首尾字母（如 N/R）和升部顶尖，避免擦除留残影；
        // 排版字号由原图像素实测墨迹高度（inkHeight）决定，不会被略宽松的外框撑大
        let area = Double(bw * bh)
        let perim = 2.0 * Double(bw + bh)
        let base = area / max(1.0, perim)
        let dy = min(Double(bh) * 0.35, base * 0.85)
        let dx = min(Double(bh) * 0.38, base * 0.90)

        let ex0 = max(0.0, (Double(minX) - dx) / scale)
        let ey0 = max(0.0, (Double(minY) - dy) / scale)
        let ex1 = min(Double(origW), (Double(maxX + 1) + dx) / scale)
        let ey1 = min(Double(origH), (Double(maxY + 1) + dy) / scale)
        let w = ex1 - ex0
        let h = ey1 - ey0
        guard w >= 4, h >= 4 else { continue }
        pixelRects.append(CGRect(x: ex0, y: ey0, width: w, height: h))
      }
    }

    // 阅读顺序：从上到下（像素原点左上，minY 从小到大），同一视觉行内从左到右
    pixelRects.sort { a, b in
      let overlapY = min(a.maxY, b.maxY) - max(a.minY, b.minY)
      if overlapY >= 0.45 * min(a.height, b.height) {
        return a.minX < b.minX
      }
      return a.minY < b.minY
    }

    // 转为 Vision 同款的归一化左下原点坐标
    let fw = CGFloat(origW)
    let fh = CGFloat(origH)
    return pixelRects.map { r in
      CGRect(
        x: r.minX / fw,
        y: (fh - r.maxY) / fh,
        width: r.width / fw,
        height: r.height / fh)
    }
  }

  private static func loadModel() -> MLModel? {
    cache.withLock { cached in
      if let cached { return cached }
      guard
        let url = Bundle.main.url(forResource: "PPOCRv4Det", withExtension: "mlmodelc")
      else { return nil }
      let config = MLModelConfiguration()
      // 必须用 cpuOnly：在 macOS 上若 CoreML 用 .all 抢占 ANE，紧接着同进程调用 Apple Vision
      // RecognizeTextRequest 会触发 ANE 上下文切换死锁/排队长达 30–70 秒；
      // 轻量 MobileNetV3 DBNet 在 M 系列 CPU 上仅需 ~85 ms（4K 图），零 Shader 编译、绝不阻塞 Vision。
      config.computeUnits = .cpuOnly
      guard let loaded = try? MLModel(contentsOf: url, configuration: config) else { return nil }
      cached = loaded
      return loaded
    }
  }
}
