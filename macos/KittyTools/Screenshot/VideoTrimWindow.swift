// 修剪录屏的小窗（第七轮体检 N5，对标 CleanShot 自带的编辑器、⌘⇧5 录完的缩略图能直接修剪；原来「修剪」是交给
// QuickTime Player 打开，产品体检 N2）：视频卡、晾衣绳、截图历史的「修剪…」开它。一扇普通窗口（同截图历史窗口的打开 /
// 关闭：进程序坞、关掉时 leaveDockIfNoWindows），里面只有 AVKit 的 AVPlayerView，打开就进系统自带的修剪条
// （beginTrimming：拖两头选留下的一段，↩ 修剪、Esc 取消，按钮和快捷键都是系统画的）。按了「修剪」、真剪掉了东西才把留下的
// 那一段交出去（trimmed）；导出、进度岛、记进历史在 VideoJob.trim（同转 GIF、压缩），这里只管选。
// 同一个文件再点一次只把开着的那扇带到前面。不剪中间、不拼几段、不改分辨率（推荐范围）。

import AVKit
import AppKit

@MainActor final class VideoTrimWindow: NSObject, NSWindowDelegate {
  /// 开着的（按文件）
  private static var open: [URL: VideoTrimWindow] = [:]

  let window: NSWindow
  let playerView = AVPlayerView()
  private let url: URL
  private let duration: CMTime
  private let trimmed: (CMTimeRange) -> Void
  /// 选完了（修剪 / 取消 / 关窗口）：之后再来的回调不认
  private var finished = false

  /// 窗口内容最大多大、最小多小（点）：按画面比例缩进最大的那块；太窄放不下修剪条的两个按钮和时间
  nonisolated static let maxContent = CGSize(width: 800, height: 500)
  nonisolated static let minContent = CGSize(width: 520, height: 260)

  /// 打开 url 的修剪窗口。读不了（文件不在了、打不开、没有画面）时 notice 说一句、不开窗口；trimmed：选好留下的那一段
  /// （真剪掉了东西才调，没动两头、按了取消、关掉窗口都不调）
  static func show(
    _ url: URL, notice: @escaping (String) -> Void, trimmed: @escaping (CMTimeRange) -> Void
  ) {
    if let opened = open[url] { return opened.present() }
    // 这一段正在转 GIF / 压缩 / 修剪：选好了也开不了工，先说一声、不开窗口
    if VideoJob.isRunning(url) { return notice(String(localized: "这一段还没做完")) }
    Task {
      let asset = AVURLAsset(url: url)
      guard (try? await asset.load(.isPlayable)) == true,
        let track = try? await asset.loadTracks(withMediaType: .video).first,
        let pixels = try? await track.load(.naturalSize),
        let duration = try? await asset.load(.duration), duration.seconds > 0
      else { return notice(String(localized: "这段录屏打不开")) }
      if let opened = open[url] { return opened.present() }  // 读的这一会儿又点了一次
      let trim = VideoTrimWindow(
        url, item: AVPlayerItem(asset: asset), pixels: pixels, duration: duration,
        trimmed: trimmed)
      open[url] = trim
      trim.present()
      guard await trim.begin() else {
        trim.window.close()
        return notice(String(localized: "这段录屏修剪不了"))
      }
    }
  }

  /// window：截图自检传一扇摆在屏外的（平时新建一扇）
  init(
    _ url: URL, item: AVPlayerItem, pixels: CGSize, duration: CMTime,
    window: NSWindow = NSWindow(), trimmed: @escaping (CMTimeRange) -> Void
  ) {
    self.url = url
    self.duration = duration
    self.trimmed = trimmed
    self.window = window
    window.styleMask = [.titled, .closable, .miniaturizable, .resizable]
    window.title = String(localized: "修剪「\(url.deletingPathExtension().lastPathComponent)」")
    window.isReleasedWhenClosed = false
    window.collectionBehavior = [.fullScreenAuxiliary]
    playerView.player = AVPlayer(playerItem: item)
    playerView.controlsStyle = .inline
    playerView.showsFullScreenToggleButton = false
    window.contentView = playerView
    window.setContentSize(Self.contentSize(for: pixels))
    window.contentMinSize = Self.minContent
    window.center()
    super.init()
    window.delegate = self
  }

  /// 显示并激活（同截图历史窗口）
  func present() {
    NSApp.setActivationPolicy(.regular)
    window.makeKeyAndOrderFront(nil)
    NSApp.activate()
    if !NSApp.isActive { NSApp.activate(ignoringOtherApps: true) }
  }

  /// 等播放项准备好（canBeginTrimming：本地文件一般几十毫秒）再进修剪条。返回 false = 5 秒还进不了（读得了却剪不了）；
  /// 这一会儿窗口被关掉了也算进了（什么都不用说）。
  /// ponytail: 每 50 ms 看一眼，不挂 KVO（AVPlayerItem.status 的观察要处理线程和 Sendable，等这一下用不着）
  func begin() async -> Bool {
    var waited = 0
    while !playerView.canBeginTrimming, !finished, waited < 100 {
      try? await Task.sleep(for: .milliseconds(50))
      waited += 1
    }
    if finished { return true }
    guard playerView.canBeginTrimming else { return false }
    startTrimming()
    return true
  }

  /// 进修剪条。用带回调的那个、不 await（评审实测：只关窗口时系统不回调，await 的那个任务就一直挂着、拿着这扇窗口；
  /// 放掉 player 时系统用「取消」回调一次——windowWillClose 里正好放掉，所以关窗口也会走到 finish）。
  /// 点「修剪」时回调在主线程上、两头的时刻已经设好；没标主线程隔离，投回主线程再读（中间不会变）
  private func startTrimming() {
    playerView.beginTrimming { [weak self] result in
      Task { @MainActor in self?.finish(result) }
    }
  }

  /// 按了「修剪」/「取消」：真剪掉了东西才交出去，窗口关掉
  private func finish(_ result: AVPlayerViewTrimResult) {
    guard !finished, let item = playerView.player?.currentItem else { return }
    let range =
      result == .okButton
      ? Self.kept(
        start: item.reversePlaybackEndTime, end: item.forwardPlaybackEndTime, duration: duration)
      : nil
    window.close()
    if let range { trimmed(range) }
  }

  func windowWillClose(_ notification: Notification) {
    finished = true
    playerView.player?.pause()
    playerView.player = nil
    if Self.open[url] === self { Self.open[url] = nil }
    NSApp.leaveDockIfNoWindows(closing: window)
  }

  /// 修剪条选完留下哪一段（纯函数，配单测）：起点是播放项的 reversePlaybackEndTime、终点是 forwardPlaybackEndTime（系统的
  /// 修剪条把两头记在这两个上；没设过的是无效时刻 = 开头 / 结尾），夹进整段。两头都没动（差不到 1/60 秒）、或者剩下的
  /// 不到 1/60 秒的是 nil（当取消：不导出一份一样的）
  nonisolated static func kept(start: CMTime, end: CMTime, duration: CMTime) -> CMTimeRange? {
    let slack = CMTime(value: 1, timescale: 60)
    let from = start.isNumeric ? min(max(start, .zero), duration) : .zero
    let to = end.isNumeric ? min(max(end, from), duration) : duration
    guard to - from >= slack, from >= slack || duration - to >= slack else { return nil }
    return CMTimeRange(start: from, end: to)
  }

  /// 窗口内容多大（纯函数，配单测）：画面按比例缩进 maxContent（不放大），再不小于 minContent（多出来的是黑边）
  nonisolated static func contentSize(for pixels: CGSize) -> CGSize {
    guard pixels.width > 0, pixels.height > 0 else { return maxContent }
    let fit = min(1, maxContent.width / pixels.width, maxContent.height / pixels.height)
    return CGSize(
      width: max(minContent.width, (pixels.width * fit).rounded()),
      height: max(minContent.height, (pixels.height * fit).rounded()))
  }
}
