// 录屏叠加摄像头（2026-12-19 拍板 R1–R2，RecordCamera）：小窗的默认位置（区域里的右下角、整屏躲开程序坞、区域太小时夹进
// 可见区、压着录制条 / HUD / 按键胶囊就抬上去）、拖出屏幕夹回来（多屏、在屏外时挑最近的那块）、换大小按中心、悬停控件放
// 下面 / 放不下放上面；三档直径和偏好；窗口层级不进截图冻结帧和录屏白名单（窗口号由 ScreenRecorder 并进例外）；录制条、
// 录制 HUD 上的摄像头开关；生命周期（框选交回什么收 / 留、录屏停的那一刻还在、收尾才收、授权被拒写回关）。
// 都不开摄像头（授权注入成 .denied，start 不碰硬件）；要露出来的小窗摆在屏幕外 (-20000, -20000)，不出现在用户的屏幕上。真摄像头、授权弹框、录进视频的样子、拖动和悬停的手感真机看（HANDTEST「录屏叠加摄像头」）；
// 样子在 ScreenshotSnapshotTests.renderRecordCamera。

import AVFoundation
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

  /// 整屏录制、程序坞藏着时录制条进了选区底部右边：小窗抬到录制条上面 24；按键胶囊横着压到也抬；抬了又压着别的再抬
  @Test func defaultFrameLiftsOverWhatItWouldCover() {
    let screen = CGRect(x: 0, y: 0, width: 1440, height: 900)
    let visible = CGRect(x: 0, y: 4, width: 1440, height: 871)  // 程序坞藏着
    // 录制条贴着选区右边、离底 10（toolbarPlacement 放进选区时）
    let bar = CGRect(x: 1440 - 10 - 334, y: 14, width: 334, height: 40)
    let lifted = RecordCamera.defaultFrame(
      diameter: 180, region: screen, visible: visible, avoid: [bar])
    #expect(lifted == CGRect(x: 1440 - 24 - 180, y: bar.maxY + 24, width: 180, height: 180))
    // 不压着就不动
    let left = CGRect(x: 10, y: 14, width: 334, height: 40)
    #expect(
      RecordCamera.defaultFrame(diameter: 180, region: screen, visible: visible, avoid: [left])
        .minY == 28)
    // 区域录制：按键胶囊（底边上方 32、高 46、居中、最宽 640）横着压到小窗——抬到胶囊上面
    let region = CGRect(x: 200, y: 200, width: 800, height: 500)
    let keys = InputOverlay.keysFrame(
      width: .greatestFiniteMagnitude, bottom: region.minY + 32, in: region)
    let overKeys = RecordCamera.defaultFrame(
      diameter: 180, region: region, visible: visible, avoid: [keys])
    #expect(overKeys.minY == keys.maxY + 24 && !overKeys.intersects(keys))
    // 宽区域：胶囊在正中、横向碰不到右下角的小窗，不抬
    let wide = CGRect(x: 0, y: 100, width: 1440, height: 700)
    let wideKeys = InputOverlay.keysFrame(
      width: .greatestFiniteMagnitude, bottom: wide.minY + 32, in: wide)
    #expect(
      RecordCamera.defaultFrame(diameter: 180, region: wide, visible: visible, avoid: [wideKeys])
        .minY == wide.minY + 24)
    // 两块叠着要让：抬过下面那块又压着上面那块，再抬
    let upper = CGRect(x: 1100, y: 100, width: 300, height: 40)
    let chained = RecordCamera.defaultFrame(
      diameter: 180, region: screen, visible: visible, avoid: [bar, upper])
    #expect(chained.minY == upper.maxY + 24)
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

  // MARK: 生命周期

  /// 屏幕外的一块区域和它的「可见区」：小窗摆在那里，露出来也不在用户的屏幕上
  static let offscreen = CGRect(x: -20000, y: -20000, width: 800, height: 500)

  /// 1x 屏上换大小（三档、走弹簧的中间几拍）显示周期转得出来、占位图标一直在正中、占三分之一（同钉图 issue #6：
  /// 原来在 layout() 里把占位摆到 0.34 倍边长的小数点上，1x 上被吸到整点、layout() 又摆回去，约束反复失效）
  @Test func bubbleLaysOutOnOneXScreens() throws {
    let bubble = CameraBubble(frame: CGRect(x: 0, y: 0, width: 120, height: 120))
    let window = OneXWindow(
      contentRect: CGRect(x: -20000, y: -20000, width: 120, height: 120), styleMask: .borderless,
      backing: .buffered, defer: false)
    window.isReleasedWhenClosed = false
    window.contentView = bubble
    window.orderFrontRegardless()
    defer { window.orderOut(nil) }
    let placeholder = try #require(bubble.subviews.first { $0 is NSImageView })
    for diameter in [120, 141.3, 163.7, 176.9, 180, 207.1, 239.4, 255.8, 260, 233.3, 151.7, 120] {
      window.setFrame(
        CGRect(x: -20000, y: -20000, width: diameter, height: diameter), display: true)
      bubble.needsLayout = true
      RunLoop.main.run(until: .now + 0.05)
      let frame = placeholder.frame
      #expect(abs(frame.midX - bubble.bounds.midX) <= 0.5, "\(diameter)：横向居中")
      #expect(abs(frame.midY - bubble.bounds.midY) <= 0.5, "\(diameter)：竖向居中")
      #expect(abs(frame.width - diameter * 0.32) <= 1, "\(diameter)：占三分之一")
    }
  }

  /// 授权注入成 .denied 的小窗（start 不碰摄像头），偏好在临时域
  static func camera() throws -> (RecordCamera, UserDefaults, String) {
    let suite = TestDefaults.name("kitty-test-camera-life")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defaults.set(true, forKey: Prefs.screenRecordCamera)
    let camera = RecordCamera(defaults: defaults)
    camera.authorization = { .denied }
    return (camera, defaults, suite)
  }

  /// 没授权：开不起来（.noAccess）、小窗照样出来画占位；旁白能换大小、关掉；关掉 = 收、偏好写回关
  @Test func placeholderAndAccessibilityActions() throws {
    let (camera, defaults, suite) = try Self.camera()
    defer { TestDefaults.remove(suite) }
    defer { camera.close() }
    #expect(camera.start() == .noAccess && !camera.isShown)
    camera.follow(region: Self.offscreen, visible: Self.offscreen)
    #expect(camera.isShown && !camera.isLive && camera.windowID != nil)
    let window = try #require(
      NSApp.windows.first { ScreenCapture.windowID($0.windowNumber) == camera.windowID })
    let bubble = try #require(window.contentView as? CameraBubble)
    let actions = bubble.accessibilityCustomActions() ?? []
    #expect(actions.map(\.name) == ["小号", "中号", "大号", "关掉摄像头"])
    _ = actions[2].handler?()
    #expect(RecordCamera.size(defaults) == .large)
    _ = actions[3].handler?()
    #expect(!camera.isShown && !RecordCamera.isOn(defaults))
  }

  /// 框选交回开录：小窗留给录屏；取消、拷色值：收掉
  @Test func sessionKeepsTheBubbleOnlyForRecording() async throws {
    for (outcome, keeps) in [
      (RegionSelector.Outcome?.none, false), (.color("#FFFFFF"), false),
      (.record(Self.offscreen), true),
    ] {
      let (camera, _, suite) = try Self.camera()
      defer { TestDefaults.remove(suite) }
      let session = SelectionSession(mode: .record)
      session.camera = camera
      session.showCamera(region: Self.offscreen, visible: Self.offscreen)
      #expect(camera.isShown)
      _ = await withCheckedContinuation { continuation in
        session.continuation = continuation
        session.finish(outcome)
      }
      #expect(camera.isShown == keeps)
      camera.close()
    }
  }

  /// 没摆过小窗的框选（录屏中截图）交回什么都不碰别处的小窗
  @Test func sessionLeavesSomeoneElsesBubble() async throws {
    let (camera, _, suite) = try Self.camera()
    defer { TestDefaults.remove(suite) }
    defer { camera.close() }
    camera.follow(region: Self.offscreen, visible: Self.offscreen)
    let session = SelectionSession(mode: .capture)
    session.camera = camera
    _ = await withCheckedContinuation { continuation in
      session.continuation = continuation
      session.finish(nil)
    }
    #expect(camera.isShown)
  }

  /// 录屏：小窗的窗口号在过滤器的例外里；停的那一刻（hideChrome）还在，收尾（tearDown，文件写完）才收
  @Test func recorderKeepsTheBubbleUntilTearDown() throws {
    let (camera, defaults, suite) = try Self.camera()
    defer { TestDefaults.remove(suite) }
    defer { camera.close() }
    let screen = try #require(NSScreen.screens.first).frame
    let recorder = try #require(
      ScreenRecorder(
        region: CGRect(x: screen.minX + 100, y: screen.minY + 100, width: 320, height: 200),
        directory: FileManager.default.temporaryDirectory, defaults: defaults, camera: camera
      ) { _ in })
    camera.follow(region: Self.offscreen, visible: Self.offscreen)
    let id = try #require(camera.windowID)
    #expect(recorder.exceptedOwnWindows().contains(id))
    recorder.hideChrome()
    #expect(camera.isShown)
    recorder.tearDown()
    #expect(!camera.isShown)
    #expect(!recorder.exceptedOwnWindows().contains(id))
  }

  /// 开录前的授权：被拒 = 不带、偏好写回关、收尾时开系统设置（cameraDenied）；等框时点了小窗的 ✕ = 允许了也不开回来、偏好
  /// 不动；有授权却开不起来（这里是小窗自己读到的授权不对）= 不带、偏好不动（不是「没有摄像头」）；录制条上关着 = 不问
  @Test func recorderPermissionSteps() async throws {
    let screen = try #require(NSScreen.screens.first).frame
    func recorder(_ status: AVAuthorizationStatus, on: Bool = true) throws -> (
      ScreenRecorder, RecordCamera, UserDefaults, String
    ) {
      let (camera, defaults, suite) = try Self.camera()
      defaults.set(on, forKey: Prefs.screenRecordCamera)
      let recorder = try #require(
        ScreenRecorder(
          region: CGRect(x: screen.minX + 100, y: screen.minY + 100, width: 320, height: 200),
          directory: FileManager.default.temporaryDirectory, defaults: defaults, camera: camera
        ) { _ in })
      recorder.cameraStatus = { status }
      return (recorder, camera, defaults, suite)
    }
    let (denied, deniedCamera, deniedDefaults, deniedSuite) = try recorder(.denied)
    defer { TestDefaults.remove(deniedSuite) }
    let refused = await denied.cameraAllowed(withoutMicrophone: false)
    #expect(!refused.on && refused.refused && denied.cameraDenied)
    #expect(!RecordCamera.isOn(deniedDefaults) && !deniedCamera.isShown)

    let (asking, askingCamera, askingDefaults, askingSuite) = try recorder(.notDetermined)
    defer { TestDefaults.remove(askingSuite) }
    asking.requestCamera = {
      askingDefaults.set(false, forKey: Prefs.screenRecordCamera)  // 框开着时点了 ✕
      return true
    }
    let dropped = await asking.cameraAllowed(withoutMicrophone: false)
    #expect(!dropped.on && !dropped.refused && !asking.cameraDenied && !askingCamera.isShown)

    let (busy, busyCamera, busyDefaults, busySuite) = try recorder(.authorized)
    defer { TestDefaults.remove(busySuite) }
    let failed = await busy.cameraAllowed(withoutMicrophone: false)
    #expect(!failed.on && !failed.refused && RecordCamera.isOn(busyDefaults) && !busyCamera.isShown)

    let (off, _, _, offSuite) = try recorder(.denied, on: false)
    defer { TestDefaults.remove(offSuite) }
    let unused = await off.cameraAllowed(withoutMicrophone: false)
    #expect(!unused.on && !unused.refused && !off.cameraDenied)
  }
}

/// 假装在 1x 屏上
private final class OneXWindow: NSWindow {
  override var backingScaleFactor: CGFloat { 1 }
}
