// 系统的实况文本（VisionKit）：钉图上选字、截图框选里的「在图上选字」（2026-12-16）、拷贝图中文字（接起来开着、或 Vision 还没
// 准备好时，PR #45）共用一个识别器。
// 识别在系统服务 mediaanalysisd 里跑，本进程只多几 MB（Vision 进程内 +100 MB 上下）。
// 这个服务坏了的时候对任何图都几十毫秒交回空的（第七轮体检 E7 本机实测）：拷贝图中文字遇到空的、Vision 又已经准备好时
// 再用 Vision 认一遍（AppDelegate.fastTextForCopy；没准备好时照旧算没字，不为没字的图现编模型）；钉图上选字不退
// （选不出字就是没有可选的，不另起 Vision）。

import CoreGraphics
import ImageIO
import VisionKit

/// ponytail: 语种跟系统默认（实测给提示两头难：只给中英会整行丢韩文，不给时粗体中文标题偶尔认成拉丁字母，Vision 也一样）。
/// 没有超时：系统服务一直不答时拷贝图中文字一直挂着「识别中…」，碰上了再加「几秒没回就退回 Vision」
@MainActor enum LiveText {
  private static let analyzer = ImageAnalyzer()

  /// 这台 Mac 认得了实况文本（截图工具栏识字旁的 ▾、在图上选字看它；不用到处 import VisionKit）。
  /// 问一次就记住：ImageAnalyzer.isSupported 每问一次都要跨进程问一遍系统服务（测试宿主里每次都打一行 XPC 日志），
  /// 每次框选建工具栏都要问；机器支不支持运行中不会变
  static let isSupported = ImageAnalyzer.isSupported

  static func analysis(of image: CGImage) async throws -> ImageAnalysis? {
    guard isSupported else { return nil }
    return try await analyzer.analyze(
      image, orientation: .up, configuration: ImageAnalyzer.Configuration([.text]))
  }
}
