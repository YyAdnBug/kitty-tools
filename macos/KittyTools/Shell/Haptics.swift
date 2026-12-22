// 触控板触感「跨过门槛的那一下」（2026-12-09 手感第二轮 G1，拍板页「手感第二轮」）：角落缩略图拉过甩走的门槛、
// 启动台要建文件夹（合成底板长出来）、钉图缩放卡在 100%。设置 › 通用 › 高级「触控板触感」（Prefs.haptics，默认开）开着才打；
// 截图框选的吸附另走系统的对齐过滤器（SelectionView，第一批 F1），刘海岛的触感也跟着它（Island.haptic，AppDelegate.applyIslandFeel）。
// 只在能感应压力的触控板上有，鼠标上什么都没有

import AppKit

enum Haptics {
  static func tap(_ pattern: NSHapticFeedbackManager.FeedbackPattern = .alignment) {
    guard UserDefaults.standard.bool(forKey: Prefs.haptics) else { return }
    NSHapticFeedbackManager.defaultPerformer.perform(pattern, performanceTime: .now)
  }
}
