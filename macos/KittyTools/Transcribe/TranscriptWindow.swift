// 文字稿窗口本体（插件「转文字」第 2 批，拍板 T5「独立窗口」）：一扇正经窗口（同截图历史、全部便签窗口：记住大小位置、
// 开着时进程序坞、关掉时 leaveDockIfNoWindows），一个文件一扇。界面在 TranscriptView.swift。
// 窗口里的键：⌘F 查找、⌘C 拷贝选中的字（系统的）、空格播放 / 暂停（不在输入框里时）、⌘W 关。

import AppKit
import SwiftUI

@MainActor final class TranscriptWindow: NSObject, NSWindowDelegate {
  let window: NSWindow
  let document: TranscriptDocument
  var onClose: () -> Void = {}

  init(document: TranscriptDocument, center: TranscribeCenter) {
    self.document = document
    window = NSWindow(
      contentViewController: .windowContent(TranscriptView(document: document, center: center)))
    window.title = document.title
    window.representedURL = document.media
    window.styleMask = [.titled, .closable, .miniaturizable, .resizable, .fullSizeContentView]
    window.toolbarStyle = .unified
    window.isReleasedWhenClosed = false
    window.collectionBehavior = [.fullScreenAuxiliary]
    window.setContentSize(NSSize(width: 720, height: 640))
    window.contentMinSize = NSSize(width: 520, height: 380)
    super.init()
    window.delegate = self
    // 几扇窗口共用一份大小位置（第一扇记着它）；同时开着的后几扇往右下错开，别叠在一起
    if !window.setFrameUsingName("Transcript") { window.center() }
    if !window.setFrameAutosaveName("Transcript"), let key = NSApp.keyWindow {
      window.setFrameTopLeftPoint(NSPoint(x: key.frame.minX + 24, y: key.frame.maxY - 24))
    }
  }

  func show() {
    NSApp.setActivationPolicy(.regular)
    window.makeKeyAndOrderFront(nil)
    NSApp.activate()
    if !NSApp.isActive { NSApp.activate(ignoringOtherApps: true) }
  }

  func windowWillClose(_ notification: Notification) {
    NSApp.leaveDockIfNoWindows(closing: window)
    onClose()
  }
}
