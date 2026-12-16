// 框选遮罩里的「在图上选字」（2026-12-16 拍板，用户：识字能切换成在截图上直接选想拷贝的字）：设置 › 截图「识字」或工具栏
// 识字旁的 ▾ 选了「在图上选字」时，按识字（O）不收遮罩——用系统的实况文本认选区里的字（叠上标注、打过码的那张，同识字并拷贝），
// 认的时候选区上扫光（同就地翻译），认出来挂一层 ImageAnalysisOverlayView 把字标出来：字上拖动选字、双击选词，⌘A 全选，
// ⌘C / ↩ / ✓ 拷贝选中的（没选就拷全部）并结束截图，岛上说「已复制」（AppDelegate.copyPickedText）。
// 选字时选区、标注不动（手柄藏起，选区里空白处的按下只清掉选中的字），点到选区外先退出选字、这一下照常；Esc 先清选中的字、
// 再按退出选字；动选区、换工具、撤销、打码、翻译、再按一次识字都退出。认不出字（只有二维码、系统的服务坏了交回空的）、出错时
// 照旧走识字并拷贝（扫码、Vision 兜底、岛上说结果）。右键 / ⌃ 点选字层换成 HUD 菜单（NSMenu 开在遮罩下面，见 HUDMenu）。
// 写法同钉图选字（PinPanel）：分流靠代理（按在字上才归选字层），按键一律归遮罩。

import AppKit
import Carbon.HIToolbox
import VisionKit

extension SelectionView: ImageAnalysisOverlayViewDelegate {
  /// 识字（O、识字钮）现在是不是在图上选字：设置选了、这台 Mac 认得了实况文本
  var picksText: Bool {
    styleDefaults.bool(forKey: Prefs.screenshotPicksText) && LiveText.isSupported
  }

  /// 识字按钮 / O（选了在图上选字时）：进 / 出选字
  func togglePickingText() {
    guard pickingText else { return startPickingText() }
    stopPickingText()
    announce(String(localized: "已退出选字"))
  }

  /// 认选区里的字：选区上扫光，认出来挂选字层；认不出字、出错时照旧识字并拷贝（这一下收起遮罩）
  func startPickingText() {
    guard annotates, isAdjusting, !pickingText, !isDraggingAnnotation, let selection else { return }
    // 正在就地翻译、一键打码：图还要变，等它落下再认（不默不作声）
    guard !redacting, !translating else { return NSSound.beep() }
    hudMenu?.dismiss()
    finishSizeEditing(commit: true)
    endEditing()
    pickingColor = false
    tool = nil
    selectedAnnotation = nil
    let pixels = RegionSelector.pixelRect(
      selection, viewSize: bounds.size, imageSize: CGSize(width: image.width, height: image.height))
    // 认的是出图时那一张（叠上标注；打码遮住的号码认不出来，同识字并拷贝）
    guard
      let rendered = Annotation.render(
        annotations, over: image, pixelRect: pixels, viewSize: bounds.size)
    else { return }
    pickingText = true
    refresh()
    refreshCursor()
    announce(String(localized: "正在认字"))
    textTask = Task { [weak self] in
      let analysis = try? await LiveText.analysis(of: rendered)
      guard let self, !Task.isCancelled, pickingText, self.selection == selection else { return }
      textTask = nil
      guard let analysis, analysis.hasResults(for: .text) else {
        // 没有可选的字：照旧识字并拷贝（有码拷码；实况文本的服务坏了时 Vision 再认一遍，第七轮体检 E7）
        stopPickingText()
        return output(.recognize, picking: false)
      }
      attachText(analysis)
    }
  }

  private func attachText(_ analysis: ImageAnalysis) {
    guard let selection, let annotationCanvas else { return }
    let layer = ImageAnalysisOverlayView()
    // 和裁出来认字的那张像素对齐（pixelRect 取整到像素）
    layer.frame = pixelAligned(selection)
    layer.delegate = self
    layer.preferredInteractionTypes = .textSelection
    layer.isSupplementaryInterfaceHidden = true  // 系统角上那颗「实况文本」钮不要
    layer.analysis = analysis
    layer.selectableItemsHighlighted = true  // 认出的字标出来
    // 在标注上面（字标在最上头）、选区描边和提示下面；不接事件的那几层（Canvas）不挡它
    addSubview(layer, positioned: .above, relativeTo: annotationCanvas)
    textLayer = layer
    refresh()
    refreshCursor()
    let parts = [
      String(localized: "拖动选字"), String(localized: "⌘C 拷贝"), String(localized: "没选就拷全部"),
      String(localized: "Esc 退出选字"),
    ]
    flashHint(parts)
    announce(parts.joined(separator: Island.comma))
  }

  /// 退出选字（动选区、换工具、撤销、翻译、回到待选、会话收了）：停掉认字、摘掉选字层，手柄回来
  func stopPickingText() {
    guard pickingText else { return }
    pickingText = false
    textTask?.cancel()
    textTask = nil
    if let textLayer {
      // 选过字时按键归选字层里的视图：摘掉之前还给遮罩（Esc、↩、工具键）
      if let responder = window?.firstResponder as? NSView, responder.isDescendant(of: textLayer) {
        window?.makeFirstResponder(self)
      }
      textLayer.removeFromSuperview()
      self.textLayer = nil
    }
    refresh()
    refreshCursor()
  }

  /// 要拷的字：选中的；没选中时认出的全部（系统按段接好）
  var pickedText: String? {
    guard let textLayer else { return nil }
    let text = textLayer.hasActiveTextSelection ? textLayer.selectedText : textLayer.text
    let trimmed = text.trimmingCharacters(in: .whitespacesAndNewlines)
    return trimmed.isEmpty ? nil : trimmed
  }

  /// ⌘C、↩、✓、菜单的「拷贝」：拷走选中的字（没选就全部）并结束截图；还在认字时只提示
  func copyPickedText() {
    guard let selection, let window else { return }
    guard let text = pickedText else {
      NSSound.beep()
      return flashHint([String(localized: "正在认字，稍等")])
    }
    session.finish(
      .text(text, frame: selection.offsetBy(dx: window.frame.minX, dy: window.frame.minY)))
  }

  /// ⌘A、菜单的「全选」
  func selectAllText() {
    guard let textLayer else { return NSSound.beep() }
    let text = textLayer.text
    textLayer.selectedRanges = [text.startIndex..<text.endIndex]
  }

  /// Esc：有选中的字先清掉，再按退出选字
  func escapePickingText() {
    if let textLayer, textLayer.hasActiveTextSelection {
      textLayer.resetSelection()
    } else {
      togglePickingText()
    }
  }

  /// 选区里（选字层上没字的地方、边上一圈）的按下：清掉选中的字，不挪选区、不拖边
  func pressInsidePickedText(_ point: CGPoint) -> Bool {
    guard pickingText, let selection, selection.insetBy(dx: -8, dy: -8).contains(point) else {
      return false
    }
    textLayer?.resetSelection()
    return true
  }

  /// 选字层上的右键 / ⌃ 点：HUD 菜单「拷贝选中的文字（或全部）/ 全选 / 退出选字」，开在按下的地方
  func showTextMenu(at point: CGPoint) {
    guard textLayer != nil else { return }
    let selected = textLayer?.hasActiveTextSelection == true
    present(
      HUDMenu(
        [
          .init(
            title: selected ? String(localized: "拷贝选中的文字") : String(localized: "拷贝全部文字"),
            key: "⌘C"
          ) { [weak self] in self?.copyPickedText() },
          .init(title: String(localized: "全选"), key: "⌘A") { [weak self] in self?.selectAllText() },
          .init(title: String(localized: "退出选字"), key: "Esc") { [weak self] in
            self?.togglePickingText()
          },
        ], label: String(localized: "选字")),
      anchor: CGRect(origin: point, size: .zero))
  }

  /// 光标：字上是 I 形，别处箭头（选字时不拖边、不挪选区）。选字层的坐标是左上原点（钉图选字探针实测）
  func pickTextCursor(at point: CGPoint) -> NSCursor {
    guard let textLayer, textLayer.frame.contains(point) else { return .arrow }
    let local = convert(point, to: textLayer)
    return textLayer.hasText(at: CGPoint(x: local.x, y: textLayer.bounds.height - local.y))
      ? .iBeam : .arrow
  }

  // MARK: 选字层的代理

  /// 按在字上才归选字层；别处落回遮罩（选区里空白处只清选中的字，见 pressInsidePickedText）
  func overlayView(
    _ overlayView: ImageAnalysisOverlayView, shouldBeginAt point: CGPoint,
    forAnalysisType analysisType: ImageAnalysisOverlayView.InteractionTypes
  ) -> Bool {
    guard pickingText, overlayView.hasText(at: point) else { return false }
    hudMenu?.dismiss()
    return true
  }

  /// 按键一律归遮罩（⌘C、⌘A、↩、Esc 见 SelectionView+Keyboard）
  func overlayView(
    _ overlayView: ImageAnalysisOverlayView, shouldHandleKeyDownEvent event: NSEvent
  ) -> Bool { false }

  /// 系统的菜单开在遮罩下面看不见，右键已经在 hitTest 里归了遮罩；漏过来的也不给系统那份
  func overlayView(
    _ overlayView: ImageAnalysisOverlayView, updatedMenuFor menu: NSMenu, for event: NSEvent,
    at point: CGPoint
  ) -> NSMenu { NSMenu() }
}
