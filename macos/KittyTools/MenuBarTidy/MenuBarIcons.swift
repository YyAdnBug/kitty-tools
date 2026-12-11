// 菜单栏收纳的面板里画真图标（PLAN §10「菜单栏收纳」D7，第 3 批）：每次展开时顺手截一条菜单栏、按图标的位置裁出来存着。
// - 27 上收着的图标系统根本不画（没有窗口、截不到），只能趁它露着时截；不为了截图另外闪一下。别家要么每次闪、要么让用户点
//   「截取收起的图标」，顺手截两样都不用。
// - 要屏幕录制授权（截图功能本来就要）；没授权、没截到过的，面板里画 App 图标。
// - 只截主屏菜单栏那一条（图标在每块屏的菜单栏上都一样）、排除本 App 自己的窗口，只留在内存里（一个图标几 KB），插件停了就扔。
// - ScreenCaptureKit 是系统的 async 接口，主线程直接 await（mac-native §3）。

import AppKit
import ScreenCaptureKit
import os

@MainActor final class MenuBarIcons {
  /// 「bundle id#序号」→ 图（序号是那个 App 的图标从左到右数第几个）
  private(set) var images: [String: CGImage] = [:]
  private var capturing = false
  /// clear 一次 +1：插件停了以后才截回来的那一张不写回去
  private var generation = 0

  static func key(_ bundle: String, _ index: Int) -> String { "\(bundle)#\(index)" }

  func clear() {
    images = [:]
    generation += 1
  }

  /// 截一条菜单栏，把这些图标裁出来记下（items：图标的主人和位置，辅助功能的坐标）。没授权、正在截、截不成都什么都不做
  func capture(_ items: [(bundle: String, frame: CGRect)]) async {
    guard !capturing, !items.isEmpty, Permissions.Kind.screenRecording.isGranted == true,
      let screen = NSScreen.screens.first, let displayID = screen.displayID
    else { return }
    capturing = true
    defer { capturing = false }
    let started = generation
    let height = max(
      NSStatusBar.system.thickness, screen.safeAreaInsets.top,
      screen.frame.maxY - screen.visibleFrame.maxY)
    do {
      let content = try await SCShareableContent.excludingDesktopWindows(
        false, onScreenWindowsOnly: true)
      guard let display = content.displays.first(where: { $0.displayID == displayID }) else {
        return
      }
      let own = content.applications.filter { $0.processID == getpid() }
      let filter = SCContentFilter(
        display: display, excludingApplications: own, exceptingWindows: [])
      let scale = CGFloat(filter.pointPixelScale)
      let configuration = SCStreamConfiguration()
      configuration.sourceRect = CGRect(x: 0, y: 0, width: screen.frame.width, height: height)
      configuration.width = Int(screen.frame.width * scale)
      configuration.height = Int(height * scale)
      configuration.showsCursor = false
      let strip = try await SCScreenshotManager.captureImage(
        contentFilter: filter, configuration: configuration)
      guard generation == started else { return }
      // 只要主屏菜单栏上的（27 上每块屏一份、别的屏上那份坐标在主屏外面），每个 App 的图标按从左到右编号
      let onPrimary = items.filter {
        $0.frame.minX >= 0 && $0.frame.maxX <= screen.frame.width && $0.frame.minY >= 0
          && $0.frame.minY < height && $0.frame.width > 0
      }
      var counts: [String: Int] = [:]
      for item in onPrimary.sorted(by: { $0.frame.minX < $1.frame.minX }) {
        let index = counts[item.bundle, default: 0]
        counts[item.bundle] = index + 1
        // 辅助功能的坐标以主屏左上角为原点，和这一条的像素一一对应（乘 scale）
        let rect = CGRect(
          x: item.frame.minX * scale, y: item.frame.minY * scale,
          width: item.frame.width * scale, height: min(item.frame.height, height) * scale
        ).integral
        guard rect.width > 0, rect.height > 0, rect.maxX <= CGFloat(strip.width),
          let image = strip.cropping(to: rect)
        else { continue }
        images[Self.key(item.bundle, index)] = image
      }
    } catch {
      Log.menuBar.error("menubar-tidy: 截菜单栏没成 \(error.localizedDescription, privacy: .public)")
    }
  }
}
