// 录屏叠加摄像头（2026-12-19 拍板 R1–R2，RecordCamera）：小窗的默认位置（区域里的右下角、整屏躲开程序坞、区域太小时夹进
// 可见区）、拖出屏幕夹回来（多屏、在屏外时挑最近的那块）、换大小按中心、悬停控件放下面 / 放不下放上面；三档直径和偏好；
// 窗口层级不进截图冻结帧和录屏白名单（窗口号由 ScreenRecorder 并进例外）；录制条、录制 HUD 上的摄像头开关。
// 都不开摄像头、不显示小窗。真摄像头、授权弹框、录进视频的样子、拖动和悬停的手感真机看（HANDTEST「录屏叠加摄像头」）；
// 样子在 ScreenshotSnapshotTests.renderRecordCamera。

import AppKit
import Testing

@testable import KittyTools

@MainActor
struct RecordCameraTests {
  static let screen = CGRect(x: 0, y: 0, width: 1440, height: 900)
  /// 菜单栏 25、程序坞 70
  static let visible = CGRect(x: 0, y: 70, width: 1440, height: 805)

  @Test func defaultFrameSitsInTheRegionsBottomRightCorner() {
    let frame = { (region: CGRect, size: RecordCamera.Size) in
      RecordCamera.defaultFrame(diameter: size.diameter, region: region, visible: Self.visible)
    }
    // 区域录制：区域里的右下角，离右边、底边各 24
    let region = CGRect(x: 200, y: 200, width: 800, height: 500)
    #expect(frame(region, .medium) == CGRect(x: 1000 - 24 - 180, y: 224, width: 180, height: 180))
    #expect(frame(region, .small) == CGRect(x: 1000 - 24 - 120, y: 224, width: 120, height: 120))
    #expect(frame(region, .large) == CGRect(x: 1000 - 24 - 260, y: 224, width: 260, height: 260))
    // 整屏：可见区的右下角（躲开程序坞）
    #expect(
      frame(Self.screen, .medium) == CGRect(x: 1440 - 24 - 180, y: 94, width: 180, height: 180))
    // 区域压着程序坞：按露在可见区里的那一块算
    let overDock = CGRect(x: 100, y: 0, width: 600, height: 400)
    #expect(frame(overDock, .medium).minY == 94)
    // 半点的选区：取整
    let half = CGRect(x: 200.5, y: 200.5, width: 400, height: 300)
    let rounded = frame(half, .medium)
    #expect(rounded.minX == rounded.minX.rounded() && rounded.minY == rounded.minY.rounded())
  }

  /// 区域比小窗还小：右下角对齐、往左上伸出去；伸出可见区的夹回来（整个小窗都在屏里）
  @Test func tinyRegionsStillKeepTheBubbleOnScreen() {
    let tiny = CGRect(x: 300, y: 300, width: 100, height: 80)
    let frame = RecordCamera.defaultFrame(diameter: 180, region: tiny, visible: Self.visible)
    #expect(frame.maxX == tiny.maxX - 24 && frame.minY == tiny.minY + 24)
    let corner = CGRect(x: 0, y: 70, width: 100, height: 80)
    let clamped = RecordCamera.defaultFrame(diameter: 180, region: corner, visible: Self.visible)
    #expect(Self.visible.contains(clamped))
    #expect(clamped.minX == 0)
  }

  @Test func droppingOutsideAScreenClampsBack() {
    let right = CGRect(x: 1440, y: -200, width: 1920, height: 1080)
    let screens = [Self.screen, right]
    let clamped = { RecordCamera.clamped($0, screens: screens) }
    // 在屏里：不动
    let inside = CGRect(x: 600, y: 300, width: 180, height: 180)
    #expect(clamped(inside) == inside)
    // 伸出主屏底边：夹回主屏（中心还在主屏上）
    #expect(clamped(CGRect(x: 600, y: -60, width: 180, height: 180)).minY == 0)
    // 中心在副屏：整个夹进副屏
    let straddle = CGRect(x: 1400, y: 300, width: 180, height: 180)
    #expect(clamped(straddle).minX == 1440)
    // 中心不在任何屏上（主屏上面、副屏左边那块空白）：挑离中心最近的那块
    let above = CGRect(x: 600, y: 950, width: 180, height: 180)
    #expect(clamped(above) == CGRect(x: 600, y: 720, width: 180, height: 180))
    // 没有屏（不该有）：原样
    #expect(RecordCamera.clamped(inside, screens: []) == inside)
  }

  @Test func resizingKeepsTheCenter() {
    let frame = CGRect(x: 600, y: 300, width: 180, height: 180)
    #expect(
      RecordCamera.resized(frame, to: 260) == CGRect(x: 560, y: 260, width: 260, height: 260))
    #expect(
      RecordCamera.resized(frame, to: 120) == CGRect(x: 630, y: 330, width: 120, height: 120))
  }

  /// 悬停控件：小窗正下方居中、隔 8；贴着屏幕底的放上面；左右夹进屏
  @Test func controlsGoBelowOrAbove() {
    let size = CGSize(width: 154, height: 40)
    let bubble = CGRect(x: 600, y: 300, width: 180, height: 180)
    #expect(
      RecordCamera.controlsOrigin(size: size, bubble: bubble, screen: Self.screen)
        == CGPoint(x: 613, y: 252))
    let low = CGRect(x: 600, y: 10, width: 180, height: 180)
    #expect(
      RecordCamera.controlsOrigin(size: size, bubble: low, screen: Self.screen)
        == CGPoint(x: 613, y: 198))
    let left = CGRect(x: 0, y: 300, width: 120, height: 120)
    #expect(RecordCamera.controlsOrigin(size: size, bubble: left, screen: Self.screen).x == 0)
  }

  /// 三档直径、默认中号；偏好里不认识的值按中号
  @Test func sizesAndPreference() throws {
    #expect(RecordCamera.Size.allCases.map(\.diameter) == [120, 180, 260])
    let suite = TestDefaults.name("kitty-test-camera")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    #expect(RecordCamera.size(defaults) == .medium && !RecordCamera.isOn(defaults))
    defaults.set("large", forKey: Prefs.screenRecordCameraSize)
    #expect(RecordCamera.size(defaults) == .large)
    defaults.set("huge", forKey: Prefs.screenRecordCameraSize)
    #expect(RecordCamera.size(defaults) == .medium)
    // 注册的默认值：关、中号（跟着设置导出走）
    #expect(Prefs.defaults[Prefs.screenRecordCamera] as? Bool == false)
    #expect(Prefs.defaults[Prefs.screenRecordCameraSize] as? String == "medium")
  }

  /// 小窗的层级在状态栏以上：截图冻结帧不收、录屏白名单不列（录进画面靠 ScreenRecorder 并进例外）
  @Test func bubbleIsNotInTheOwnWindowLists() {
    let own = [
      ScreenCapture.OwnWindow(
        id: 42, className: "NSPanel", level: RecordCamera.level.rawValue, isVisible: true, alpha: 1)
    ]
    #expect(ScreenCapture.keptOwnWindows(own).isEmpty)
    #expect(ScreenCapture.recordedOwnWindows(own).isEmpty)
  }

  /// 录制条：摄像头开关跟着偏好画、点了写偏好；栏宽和 RecordBar.width 一样（录制 HUD 按它对齐）
  @Test func recordBarToggle() throws {
    let suite = TestDefaults.name("kitty-test-camera-bar")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    let bar = RecordBar(defaults: defaults)
    #expect(bar.frame.width == RecordBar.width)
    let button = try #require(bar.button(for: .camera))
    #expect(button.accessibilityLabel() == "摄像头：关")
    button.performClick(nil)
    #expect(RecordCamera.isOn(defaults))
    #expect(button.accessibilityLabel()?.hasPrefix("摄像头：开") == true)
    // GIF 开着时摄像头照常能点（GIF 只是没有声音）
    defaults.set(true, forKey: Prefs.screenRecordGIF)
    bar.defaults = defaults
    #expect(button.isEnabled)
  }

  /// 录制 HUD：录屏才有摄像头开关（给了 camera），换开关不改宽度
  @Test func hudToggle() throws {
    let plain = RecordingHUD(state: .recording(3), stopKey: nil)
    #expect(plain.button(for: .camera) == nil)
    let hud = RecordingHUD(state: .recording(3), stopKey: nil, camera: false)
    let button = try #require(hud.button(for: .camera))
    #expect(button.accessibilityLabel() == "摄像头：关")
    let width = hud.frame.width
    #expect(width == plain.frame.width + 34)
    hud.setCamera(true, animated: false)
    #expect(button.accessibilityLabel()?.hasPrefix("摄像头：开") == true)
    #expect(hud.frame.width == width)
    // 录音的 HUD 没有
    let audio = RecordingHUD(state: .recording(3), stopKey: nil, medium: .audio)
    #expect(audio.button(for: .camera) == nil)
  }
}
