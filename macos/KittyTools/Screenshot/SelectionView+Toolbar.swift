// 框选遮罩的工具栏和样式托盘（第五轮体检 H1 从 SelectionView.swift 拆出）：建条、摆在哪、改键和提示、字号 / 存储 / 比例菜单、吸管、一键打码、尺寸输入、Esc 的先后。

import AppKit
import Carbon.HIToolbox

extension SelectionView {
  // MARK: 工具栏

  func makeBars() {
    let toolbar = EditorToolbar()
    toolbar.onRightClick = { [unowned self] item in offerRebind(item) }
    toolbar.onClick = { [unowned self] item in
      finishSizeEditing(commit: true)  // 输入着尺寸点了栏：先按输入的改选区再出图
      // 点开着菜单的那颗 ▾ 是收起它（closesMenu），别先收掉
      if ![.saveMenu, .recognizeMenu, .translateMenu, .paste, .pasteMenu].contains(item) {
        hudMenu?.dismiss()
      }
      switch item {
      case .tool(let tool): choose(tool)
      case .undo: undo()
      case .redo: redo()
      case .output(let action): output(action)
      case .scroll: startScroll()
      case .record: switchToRecording()
      case .saveMenu: toggleSaveMenu()
      case .recognizeMenu: toggleRecognizeMenu()
      case .translateMenu: toggleTranslateMenu()
      case .paste: pasteToApp()
      case .pasteMenu: togglePasteMenu()
      case .cancel: cancel()
      // 截图框选的工具栏里没有裁剪（调选区就是裁剪）、没有「完成」（那是从截图历史改标注时的）
      case .crop, .done: break
      }
    }
    let styleBar = StyleBar()
    styleBar.onColor = { [unowned self] color in
      restyle {
        $0.color = color
        $0.custom = nil
      }
    }
    styleBar.onEyedropper = { [unowned self] in beginPickingColor() }
    styleBar.onWeight = { [unowned self] weight in
      restyle {
        $0.pick(weight)
      }
    }
    styleBar.onOption = { [unowned self] option in restyle { $0.option = option } }
    styleBar.onDash = { [unowned self] dotted in restyle { $0.toggleDash(dotted: dotted) } }
    styleBar.onMore = { [unowned self] button in toggleStylePanel(from: button) }
    styleBar.onFontStep = { [unowned self] step in restyle { $0 = $0.stepped(step, for: .text) } }
    styleBar.onFontMenu = { [unowned self] button in toggleFontMenu(from: button) }
    styleBar.onNumber = { [unowned self] delta in renumberSelected(by: delta) }
    styleBar.onAutoRedact = { [unowned self] in autoRedact() }
    // ponytail: macOS 26 上工具栏（两段已在同一个玻璃容器里）、样式托盘、HUD 菜单、尺寸胶囊是各自独立的玻璃兄弟视图，
    // 违反「相邻的玻璃放进同一个 NSGlassEffectContainerView」（玻璃互相取样不到，托盘离工具栏只有 6 pt，颜色会不一致）。
    // 升级路径：SelectionView 里建一个铺满的容器，四者都挂进它的 contentView（改挂载层级和 z 序，要 26 实机验证）
    for bar in [toolbar, styleBar] as [NSView] {
      bar.isHidden = true
      addSubview(bar)
    }
    self.toolbar = toolbar
    self.styleBar = styleBar
    refreshModes()
  }

  /// 识字、翻译按钮跟着现在的方式换图标 / 名字（▾ 里换了、框选开始时）
  func refreshModes() {
    toolbar?.setModes(
      picksText: styleDefaults.bool(forKey: Prefs.screenshotPicksText),
      overlays: styleDefaults.bool(forKey: Prefs.translateScreenshotOverlay))
    let target = ShotPaste.preferred(in: styleDefaults)
    toolbar?.setPasteTarget(name: target?.localizedName, icon: target?.icon)
  }

  /// 录屏：录制条放在截图工具栏的位置（toolbarPlacement），同样从选区那条边长出来、拖动选区时淡出
  func makeRecordBar() {
    let bar = RecordBar(defaults: styleDefaults)
    bar.onClick = { [unowned self] item in
      finishSizeEditing(commit: true)  // 输入着尺寸点了 ●：先按输入的改选区再开录
      hudMenu?.dismiss()
      switch item {
      case .cancel: session.finish(nil)
      case .start: startRecording()
      // 摄像头：偏好录制条记好了，小窗按它出 / 收
      case .camera: syncCamera()
      case .gif, .systemAudio, .microphone, .clicks, .keys, .captions: break  // 开关录制条自己记偏好
      }
    }
    bar.isHidden = true
    addSubview(bar)
    recordBar = bar
  }

  /// 录制条摆在哪（视图坐标）：录制条外侧没有样式托盘，不用给它留地方；拖过就按拖到的地方（同工具栏，按 R 切过来时接着用
  /// 工具栏拖到的位置；开录后录制 HUD 接在那里，startRecording 把位置交出去）。placeBars 摆它，syncCamera 让小窗让开它
  /// （拖选区时录制条淡出、位置不更新，按这里现算的才跟得上）
  func recordBarPlacement(_ bar: RecordBar, selection: CGRect) -> (
    origin: CGPoint, edge: PopView.Edge, anchorX: CGFloat
  ) {
    toolbarOrigin.map {
      Self.draggedToolbar($0, size: bar.frame.size, selection: selection, in: bounds)
    }
      ?? Self.toolbarPlacement(
        size: bar.frame.size, selection: selection, in: bounds, tray: 0,
        alignRight: Prefs.toolbarAlignsRight(styleDefaults))
  }

  /// 录屏的摄像头小窗（2026-12-19）：录制条上开着摄像头、这块屏有确定的选区时摆到选区右下角、跟着走（压着录制条就抬到它上面；
  /// 按 H 藏起录制条时不用让）；哪块屏都没有选区了先藏起来；关了摄像头就收。会话没给小窗（单测、截图自检）时什么都不做
  func syncCamera() {
    guard mode == .record, session.camera != nil else { return }
    let on = RecordCamera.isOn(styleDefaults)
    if on, isAdjusting, let selection, let window {
      let bar = recordBar.flatMap { bar -> CGRect? in
        guard !barsHidden else { return nil }
        let origin = recordBarPlacement(bar, selection: selection).origin
        return CGRect(origin: origin, size: bar.frame.size).offsetBy(
          dx: window.frame.minX, dy: window.frame.minY)
      }
      session.showCamera(
        region: selection.offsetBy(dx: window.frame.minX, dy: window.frame.minY),
        visible: window.screen?.visibleFrame ?? window.frame, avoid: bar.map { [$0] } ?? [])
    } else if !on || !session.views.contains(where: { $0.isAdjusting && $0.selection != nil }) {
      session.hideCamera(closing: !on)
    }
  }

  /// 工具栏在选区下方 10 pt，水平按设置 › 截图「工具栏位置」靠右（右边线对齐选区右边线）或居中；样式托盘锚在当前工具
  /// （或选中标注的工具、输入中的文字）按钮外侧 6 pt，水平以按钮为中心（夹在屏内 10 pt），换工具时 settle 滑过去。
  /// 出现 / 收起都带动画（PopView.setShown）。拖过工具栏（toolbarOrigin）就按拖到的地方摆；按 H 藏起时（barsHidden）
  /// 调用方传 showing false。录屏只有录制条，位置同工具栏（不能拖）
  func placeBars(showing: Bool) {
    let alignRight = Prefs.toolbarAlignsRight(styleDefaults)
    if let recordBar {
      guard showing, let selection else {
        recordBar.grow(false)
        hudMenu?.dismiss()
        return
      }
      let (origin, edge, anchorX) = recordBarPlacement(recordBar, selection: selection)
      if recordBar.frame.origin != origin { recordBar.setFrameOrigin(origin) }
      return recordBar.grow(true, from: edge, anchorX: anchorX)
    }
    guard let toolbar, let styleBar else { return }
    guard showing, let selection else {
      loggedToolbar = nil
      toolbar.grow(false)
      styleBar.setShown(false)
      hudMenu?.dismiss()
      return
    }
    // 输入文字时重做钮灰掉：点它会先收下文字（记一步、清空重做），什么也重做不了（⇧⌘Z 归输入框自己）
    toolbar.update(
      tool: tool, canUndo: !undoStack.isEmpty, canRedo: !redoStack.isEmpty && editor == nil,
      picking: pickingText)
    // 拖过就按拖到的地方（issue #65），否则贴着选区
    let (origin, edge, anchorX) =
      toolbarOrigin.map {
        Self.draggedToolbar($0, size: toolbar.frame.size, selection: selection, in: bounds)
      }
      ?? Self.toolbarPlacement(
        size: toolbar.frame.size, selection: selection, in: bounds, alignRight: alignRight)
    let moved = toolbar.frame.origin != origin
    if moved { toolbar.setFrameOrigin(origin) }
    toolbar.grow(true, from: edge, anchorX: anchorX)
    // 每次露出来、挪了记一行：「截图不出工具栏」这类问题要看它摆到了哪、多大、在不在屏里
    let shown = CGRect(origin: origin, size: toolbar.frame.size)
    if loggedToolbar != shown {
      loggedToolbar = shown
      let place =
        toolbarOrigin != nil
        ? "dragged"
        : shown.maxY <= selection.minY
          ? "below" : shown.minY >= selection.maxY ? "above" : "inside"
      Log.screenshot.info(
        "工具栏 → \(place) (\(Int(shown.minX)), \(Int(shown.minY))) \(Int(shown.width))×\(Int(shown.height))\(bounds.contains(shown) ? "" : " · 出了屏幕")\(toolbar.isHidden ? " · 隐藏着" : "")"
      )
    }
    let owner: Annotation.Tool? = editor != nil ? .text : selected?.tool ?? tool
    guard let owner else { return styleBar.setShown(false) }
    styleBar.update(tool: owner, style: shownStyle, number: selectedCounterNumber)
    let button = toolbar.toolButtonFrame(owner).offsetBy(dx: origin.x, dy: origin.y)
    let size = styleBar.preferredSize
    // 托盘跟着栏横向夹：栏在选区里（上下都放不下）就夹在选区里、离四边 8 pt，不压能拖的边；栏在选区旁边就夹在那一侧，
    // 不伸进选区；否则（或那一块放不下托盘）夹在屏内 10 pt
    let bar = CGRect(origin: origin, size: toolbar.frame.size)
    let screen = bounds.insetBy(dx: 10, dy: 0)
    var lane = screen
    if bar.minY >= selection.minY, bar.minY < selection.maxY {
      if bar.maxX <= selection.minX {
        lane = CGRect(
          x: screen.minX, y: 0, width: max(0, selection.minX - 10 - screen.minX), height: 1)
      } else if bar.minX >= selection.maxX {
        lane = CGRect(
          x: selection.maxX + 10, y: 0, width: max(0, screen.maxX - selection.maxX - 10), height: 1)
      } else {
        lane = selection.insetBy(dx: 8, dy: 8)
      }
    }
    if lane.width < size.width { lane = screen }
    let x = max(lane.minX, min(button.midX - size.width / 2, lane.maxX - size.width)).rounded()
    // 栏在选区下方就往下叠，在上方 / 选区里就往上叠；叠不下换另一边
    let below = origin.y - 6 - size.height
    let above = origin.y + toolbar.frame.height + 6
    var y = edge == .top ? below : above
    if y < bounds.minY || y + size.height > bounds.maxY { y = edge == .top ? above : below }
    styleBar.move(
      to: CGRect(x: x, y: y, width: size.width, height: size.height),
      animated: styleBar.isShown && !moved)
    styleBar.setShown(true, anchorX: button.midX - x, growingFrom: y < origin.y ? .top : .bottom)
  }

  /// 工具栏放哪、从哪条边长出来：选区下方 10 pt（从顶边长出），放不下放上方，再放不下、选区旁边放得下就放旁边（issue #65），
  /// 都放不下放进选区底部（后三种从底边长出）；
  /// 「放得下」连栏外侧的样式托盘（tray，6 + 34；录制条没有托盘传 0）一起算：托盘在栏外放不下只能翻到栏里侧，压住选区的边、
  /// 那段边就拖不动了。
  /// 水平（夹在屏内 10 pt）：alignRight 时栏的右边线对齐选区右边线（2026-11-05 拍板：从左上往右下拖完，✓ 就在鼠标旁边），
  /// 放进选区时往里收 10 pt（不压右边那条能拖的边和角手柄）；否则以选区为中心。选区是鼠标给的小数点，取整到整点，
  /// 栏里的图标和描边才不发糊。
  /// anchorX：长出来的那一点（栏自身坐标）。居中是中点；靠右对着选区右边的角，栏被屏幕顶住够不着时取栏上离角最近的点
  static func toolbarPlacement(
    size: CGSize, selection: CGRect, in bounds: CGRect, tray: CGFloat = 6 + StyleBar.height,
    alignRight: Bool = false
  ) -> (origin: CGPoint, edge: PopView.Edge, anchorX: CGFloat) {
    let margin: CGFloat = 10
    func left(_ x: CGFloat) -> CGFloat {
      max(bounds.minX + margin, min(x, bounds.maxX - size.width - margin)).rounded()
    }
    func placed(_ x: CGFloat, _ y: CGFloat, _ edge: PopView.Edge) -> (
      CGPoint, PopView.Edge, CGFloat
    ) {
      let anchorX = alignRight ? min(max(selection.maxX - x, 0), size.width) : size.width / 2
      return (CGPoint(x: x, y: y), edge, anchorX)
    }
    let x = left(alignRight ? selection.maxX - size.width : selection.midX - size.width / 2)
    let below = (selection.minY - margin - size.height).rounded()
    if below - tray >= bounds.minY { return placed(x, below, .top) }
    let above = (selection.maxY + margin).rounded()
    if above + size.height + tray <= bounds.maxY { return placed(x, above, .bottom) }
    // 上下都放不下、旁边放得下整条（issue #65：外接屏上半屏宽的窗口、竖长的聊天窗口）：放到选区旁边、和选区底边对齐，
    // 不进选区；靠右先试右边，居中先试空得多的那边。长出来的点对着离选区近的那头
    let room = (left: selection.minX - bounds.minX, right: bounds.maxX - selection.maxX)
    let bottom = max(selection.minY, bounds.minY + margin).rounded()
    for right in alignRight || room.right >= room.left ? [true, false] : [false, true]
    where (right ? room.right : room.left) >= size.width + 2 * margin {
      let sideX = right ? selection.maxX + margin : selection.minX - margin - size.width
      return (CGPoint(x: sideX.rounded(), y: bottom), .bottom, right ? 0 : size.width)
    }
    let inside = alignRight ? left(selection.maxX - margin - size.width) : x
    return placed(inside, (selection.minY + margin).rounded(), .bottom)
  }

  /// 拖过的工具栏（issue #65）：左下角夹在屏内 10 pt（不压整屏选区贴着屏幕边的那条能拖的边）、取整到整点；样式托盘照
  /// toolbarPlacement 的规矩叠在离选区远的那一侧（栏在选区中线下面就往下叠），长出来的点是中点。纯函数，配单测
  static func draggedToolbar(
    _ origin: CGPoint, size: CGSize, selection: CGRect, in bounds: CGRect
  ) -> (origin: CGPoint, edge: PopView.Edge, anchorX: CGFloat) {
    let margin: CGFloat = 10
    let x = max(bounds.minX + margin, min(origin.x, bounds.maxX - margin - size.width))
    let y = max(bounds.minY + margin, min(origin.y, bounds.maxY - margin - size.height))
    let placed = CGPoint(x: x.rounded(), y: y.rounded())
    return (placed, placed.y + size.height / 2 < selection.midY ? .top : .bottom, size.width / 2)
  }

  /// H（issue #65）：藏起 / 叫回工具栏、样式托盘和尺寸胶囊，选区的框和手柄留着；藏着时快捷键照常。藏的那一下顶上说一句
  /// 怎么叫回来（键清除了就不说键）
  func toggleBars() {
    finishSizeEditing(commit: true)
    hudMenu?.dismiss()
    barsHidden.toggle()
    Log.screenshot.info(barsHidden ? "按 H 藏起工具栏" : "按 H 叫回工具栏")
    guard barsHidden else { return announce(String(localized: "工具栏已显示")) }
    let back =
      ShotKey.hideBars.label.map { String(localized: "按 \($0) 显示工具栏") }
      ?? String(localized: "工具栏已隐藏")
    flashHint([back])
    announce(back)
  }

  /// 两个 HUD 菜单的名字（旁白读它，也用来认开着的是哪个）
  private static var saveMenuLabel: String { String(localized: "存储选项") }
  private static var recognizeMenuLabel: String { String(localized: "识字的方式") }
  private static var translateMenuLabel: String { String(localized: "翻译的方式") }
  private static var pasteMenuLabel: String { String(localized: "贴进哪个 App") }
  private static var translateOptionsLabel: String { String(localized: "语言和服务") }
  private static var rebindMenuLabel: String { String(localized: "快捷键") }
  /// 等新的键最多等多久（秒）：提示一直在，过了就当取消
  private static let rebindWait = 60.0

  /// 工具栏按钮上右键（2026-11-06 用户：截图时改快捷键更友好）：HUD 菜单「改「钉到屏幕」的快捷键…」（右边写现在的键），
  /// 不是默认的再加「恢复默认」。开着时再右键一下收起
  private func offerRebind(_ item: EditorToolbar.Item) {
    if closesMenu(Self.rebindMenuLabel) { return }
    guard let key = EditorToolbar.shotKey(for: item), let toolbar,
      let button = toolbar.button(for: item)
    else { return }
    rebindItem = item
    var entries: [HUDMenu.Entry] = [
      .init(title: String(localized: "改「\(key.title)」的快捷键…"), key: key.label) { [weak self] in
        self?.startRebind(key)
      }
    ]
    if key.key() != key.defaultKey {
      entries.append(
        .init(title: String(localized: "恢复默认"), key: key.defaultKey.display) { [weak self] in
          self?.setShotKey(key, to: key.defaultKey)
        })
    }
    present(
      HUDMenu(entries, label: Self.rebindMenuLabel),
      anchor: button.convert(button.bounds, to: self))
  }

  /// 开始等新的键：那颗钮带粉圈、旁边的提示一直在（最多 rebindWait 秒），输入着的文字、尺寸先收下（不然按键归它们）
  private func startRebind(_ key: ShotKey) {
    finishSizeEditing(commit: true)
    endEditing()
    rebinding = key
    toolbar?.setWaiting(rebindItem)
    let text = String(localized: "按下新的键给「\(key.title)」")
    announce(text)
    showRebindTip([text, String(localized: "Esc 取消")])
    Task { [weak self] in
      try? await Task.sleep(for: .seconds(Self.rebindWait))
      if let self, self.rebinding == key { self.stopRebind() }
    }
  }

  /// 不等了：粉圈、提示都收掉
  func stopRebind() {
    rebinding = nil
    toolbar?.setWaiting(nil)
    hideRebindTip()
  }

  /// 提示挂在 rebindItem 那颗钮旁边：工具栏在选区下面就挂在工具栏下面，在上面就挂在上面，那一侧放不下换另一侧；
  /// 横向对着钮、夹在屏幕里。seconds 为 nil 一直在（等着的时候）
  private func showRebindTip(_ parts: [String], seconds: Double? = nil) {
    guard let toolbar, let item = rebindItem, let button = toolbar.button(for: item) else { return }
    CATransaction.begin()
    CATransaction.setDisableActions(true)
    rebindTip.setParts(parts)
    let size = rebindTip.size
    let anchor = button.convert(button.bounds, to: self)
    let bar = toolbar.frame
    let below = bar.minY - 8 - size.height
    let above = bar.maxY + 8
    let prefersBelow = bar.midY < (selection?.midY ?? bounds.midY)
    let y =
      prefersBelow
      ? (below >= bounds.minY + 8 ? below : above)
      : (above + size.height <= bounds.maxY - 8 ? above : below)
    let x = min(
      max(anchor.midX - size.width / 2, bounds.minX + 8), bounds.maxX - 8 - size.width)
    rebindTip.place(at: CGPoint(x: x, y: y))
    let appearing = rebindTip.layer.isHidden
    rebindTip.layer.isHidden = false
    CATransaction.commit()
    if appearing, !Style.reduceMotion {
      let fade = CABasicAnimation(keyPath: "opacity")
      fade.fromValue = 0
      fade.toValue = 1
      fade.duration = Style.fadeIn
      rebindTip.layer.add(fade, forKey: "enter")
    }
    rebindTipGeneration += 1
    let generation = rebindTipGeneration
    guard let seconds else { return }
    Task { [weak self] in
      try? await Task.sleep(for: .seconds(seconds))
      guard let self, self.rebindTipGeneration == generation else { return }
      self.hideRebindTip()
    }
  }

  private func hideRebindTip() {
    rebindTipGeneration += 1
    rebindTip.layer.isHidden = true
  }

  /// 等着新的键时按了一下：Esc 取消；规矩同设置页（ShotKey.problem：固定的键、截图里重复、和全局快捷键一样的不收，
  /// 不收时接着等）
  func rebind(_ key: ShotKey, with event: NSEvent) {
    let flags = event.modifierFlags.intersection([.command, .control, .option, .shift])
    if Int(event.keyCode) == kVK_Escape, flags.isEmpty {
      rebinding = nil
      toolbar?.setWaiting(nil)
      let label = key.label ?? String(localized: "未设置")
      return showRebindTip([String(localized: "没改，还是 \(label)")], seconds: 1.5)
    }
    setShotKey(key, to: HotKey(keyCode: event.keyCode, flags: event.modifierFlags))
  }

  private func setShotKey(_ key: ShotKey, to hotKey: HotKey) {
    if let problem = ShotKey.problem(with: hotKey, for: key) {
      NSSound.beep()
      announce(problem)
      // 从右键菜单「恢复默认」来的（没在等）不接着等
      if rebinding == key {
        showRebindTip([problem, String(localized: "换一个键"), String(localized: "Esc 取消")])
      } else {
        showRebindTip([problem], seconds: 2.5)
      }
      return
    }
    rebinding = nil
    toolbar?.setWaiting(nil)
    key.set(hotKey)
    toolbar?.refreshTips()
    let done = String(localized: "「\(key.title)」的快捷键改成了 \(hotKey.display)")
    announce(done)
    showRebindTip([done], seconds: 1.8)
  }
  private static var ratioMenuLabel: String { String(localized: "比例") }

  /// 托盘上字号的数字：HUD 菜单列字号档位（勾着现在的），锚在数字下方；开着时再点一下收起
  private func toggleFontMenu(from button: NSView) {
    if closesMenu(HUDMenu.fontMenuLabel) { return }
    present(
      .fontSizes(current: shownStyle.textSize) { [weak self] size in
        self?.restyle { $0.fontSize = size }
      }, anchor: button.convert(button.bounds, to: self))
  }

  /// 「更多样式」：任意颜色、不透明度、粗细；开着时再点一下收起
  private func toggleStylePanel(from button: NSView) {
    if closesMenu(StylePanel.menuLabel) { return }
    guard let tool = editor != nil ? .text : selected?.tool ?? tool else { return }
    present(
      StylePanel(tool: tool, style: shownStyle) { [weak self] live, change in
        self?.applyStyle(live: live, change)
      }, anchor: button.convert(button.bounds, to: self))
  }

  /// 吸管：放大镜跟着鼠标出来（中心像素的色值在信息卡上），单击取色
  private func beginPickingColor() {
    hudMenu?.dismiss()
    guard annotates, isAdjusting, !isDraggingAnnotation else { return }
    endEditing()
    pickingColor = true
    flashHint([String(localized: "单击取色"), String(localized: "Esc 取消")])
    announce(String(localized: "单击取色"))
    refresh()
    refreshCursor()
  }

  /// 取放大镜中心那一点的颜色，作用于选中的标注 / 当前工具（同点色点）
  func pickColor() {
    pickingColor = false
    if let sampled, let rgb = Int(sampled.hex.dropFirst(), radix: 16) {
      restyle { $0.custom = rgb }
      announce(String(localized: "已取色 \(sampled.hex)"))
    }
    refresh()
    refreshCursor()
  }

  /// 选中的序号的编号（托盘出「编号 − n +」）；选中的不是序号、正在输入文字时 nil
  private var selectedCounterNumber: Int? {
    guard editor == nil, case .counter(let number, _)? = selected?.shape else { return nil }
    return number
  }

  /// 一键打码（拍板 C5）：选区里识字，手机号、邮箱、银行卡号、身份证号、密钥各加一块打码（托盘上打码现在的样式），
  /// 一起记一步撤销。识字在主线程外（0.2–0.6 s），回来时选区变了就作废
  private func autoRedact() {
    hudMenu?.dismiss()
    guard annotates, isAdjusting, !redacting, !translating, !isDraggingAnnotation, let selection
    else { return }
    let source = image
    let pixels = RegionSelector.pixelRect(
      selection, viewSize: bounds.size,
      imageSize: CGSize(width: source.width, height: source.height))
    guard let crop = source.cropping(to: pixels) else { return }
    let style = shownStyle
    redacting = true
    announce(String(localized: "正在找要打码的内容"))
    Task { [weak self] in
      let boxes = await OCR.redactionBoxes(in: crop)
      // 正拖着标注就等松手再落：中途改了列表，松手记的那一步撤销会把打码一起撤掉（⌥ 单击没拖开还会整个丢掉）
      while self?.isDraggingAnnotation == true { try? await Task.sleep(for: .milliseconds(50)) }
      guard let self else { return }
      redacting = false
      // 选区挪了、会话结束了、图换成了译文图：位置对不上，作废
      guard isAdjusting, self.selection == selection, image === source else { return }
      let areas = Redaction.areas(boxes ?? [], in: selection, existing: annotations)
      guard !areas.isEmpty else {
        let reason = boxes == nil ? String(localized: "识字失败，没有打码") : String(localized: "没找到要打码的内容")
        flashHint([reason])
        announce(reason)
        return
      }
      commit(annotations + areas.map { Annotation(shape: .mosaic($0), style: style) })
      selectedAnnotation = nil
      refresh()
      announce(String(localized: "已打码 \(areas.count) 处"))
    }
  }

  /// 选中的序号编号加减 delta（记一步撤销；之后新放的照旧是现有最大 + 1）
  private func renumberSelected(by delta: Int) {
    hudMenu?.dismiss()
    guard !isDraggingAnnotation, let number = selectedCounterNumber, let selected,
      let index = annotations.firstIndex(where: { $0.id == selected.id })
    else { return }
    var next = annotations
    next[index] = selected.renumbered(number + delta)
    commit(next)
    refresh()
    if let shown = selectedCounterNumber { announce(String(localized: "编号 \(shown)")) }
  }

  /// 滚轮换档（拍板 O1）：调整阶段鼠标在选中的标注上（或正在输入的文字上）滚，往上大一档、往下小一档——文字是字号，
  /// 别的是三档（粗细、打码强度、聚光灯深浅）。触控板的细碎滚动攒够一格才换（同悬停认元素的 ElementFinder.step）。
  /// 连着滚的几档算一步撤销（2026-12-30；原来换三档要按三下 ⌘Z）：隔了 1 秒、中间动过别的才另起一步
  func wheelRestyle(_ event: NSEvent) -> Bool {
    guard annotates, isAdjusting, drag == nil, !sizeField.isEditing, let mouse,
      !isOverControls(mouse)
    else { return false }
    let owner: Annotation.Tool
    if let editor, editor.field.frame.contains(mouse) {
      owner = .text
    } else if editor == nil, let selected, selected.contains(mouse) {
      owner = selected.tool
    } else {
      return false
    }
    guard event.momentumPhase.isEmpty else { return true }
    if event.phase == .began { scrollPending = 0 }
    let (step, pending) = ElementFinder.step(
      deltaY: event.scrollingDeltaY, inverted: event.isDirectionInvertedFromDevice,
      precise: event.hasPreciseScrollingDeltas, pending: scrollPending)
    scrollPending = pending
    guard step != 0 else { return true }
    let merges =
      wheelRun.map { $0.annotations == annotations && event.timestamp - $0.at < 1 } ?? false
    let steps = undoStack.count
    restyle { $0 = $0.stepped(step, for: owner) }
    // 没多记一步：到头了，或者改的是正在输入的文字（本来就不单独记）
    guard undoStack.count > steps else { return true }
    if merges { undoStack.removeLast() }
    if undoStack.last == annotations {
      // 滚了一圈又滚回原样：这一步等于没改
      undoStack.removeLast()
      wheelRun = nil
    } else {
      wheelRun = (annotations, event.timestamp)
    }
    return true
  }

  /// 开着的正是这个菜单就收起（再点一下同一个按钮）；开着的是另一个时不收，由 present 换成新的（一下就开，不用点两次）
  private func closesMenu(_ label: String) -> Bool {
    guard let hudMenu, hudMenu.accessibilityLabel() == label else { return false }
    hudMenu.dismiss()
    return true
  }

  /// 保存 ▾：HUD 菜单锚在保存按钮下方；开着时再点一下收起
  private func toggleSaveMenu() {
    if closesMenu(Self.saveMenuLabel) { return }
    guard let toolbar, let body = toolbar.button(for: .output(.save)),
      let caret = toolbar.button(for: .saveMenu)
    else { return }
    present(
      HUDMenu(
        [
          .init(title: ScreenshotOutput.saveTitle, key: ShotKey.save.label ?? "") { [weak self] in
            self?.output(.save)
          },
          .init(title: String(localized: "另存为…"), key: ShotKey.saveAs.label ?? "") { [weak self] in
            self?.output(.saveAs)
          },
        ], label: Self.saveMenuLabel),
      anchor: body.convert(body.bounds, to: self).union(caret.convert(caret.bounds, to: self)))
  }

  /// 识字 ▾（2026-12-16）：两项的选单「拷贝全部文字 / 在图上选字」，勾着现在的那种、它后面写识字的键；点一项就照它做这一次，
  /// 并记成以后的方式（同 设置 › 截图「识字」）。开着时再点一下收起
  private func toggleRecognizeMenu() {
    if closesMenu(Self.recognizeMenuLabel) { return }
    guard let toolbar, let body = toolbar.button(for: .output(.recognize)),
      let caret = toolbar.button(for: .recognizeMenu)
    else { return }
    let picks = styleDefaults.bool(forKey: Prefs.screenshotPicksText)
    let key = ShotKey.recognize.label
    present(
      HUDMenu(
        [
          .init(title: String(localized: "拷贝全部文字"), key: picks ? nil : key, checked: !picks) {
            [weak self] in self?.chooseRecognize(picksText: false)
          },
          .init(title: String(localized: "在图上选字"), key: picks ? key : nil, checked: picks) {
            [weak self] in self?.chooseRecognize(picksText: true)
          },
          .init(title: String(localized: "对照原图改字…")) { [weak self] in
            self?.output(.recognize, picking: false, proofreads: true)
          },
        ], label: Self.recognizeMenuLabel),
      anchor: body.convert(body.bounds, to: self).union(caret.convert(caret.bounds, to: self)))
  }

  private func chooseRecognize(picksText: Bool) {
    styleDefaults.set(picksText, forKey: Prefs.screenshotPicksText)
    refreshModes()
    // 已经在选字时选「在图上选字」：接着选；选「拷贝全部文字」：退出选字、整段拷走
    if picksText, pickingText { return }
    stopPickingText()
    output(.recognize)
  }

  /// 翻译 ▾（2026-12-16，可发现性：用户在截图页找不到盖回原图）：两项的选单「在浮窗里看 / 盖回原图」，点一项就照它翻这一次，
  /// 并记成以后的方式（同 设置 › 翻译「截图翻译」、翻译浮窗「⋯」里的那一项）。这次框选不能就地翻时只有浮窗那一项
  private func toggleTranslateMenu() {
    if closesMenu(Self.translateMenuLabel) { return }
    guard let toolbar, let body = toolbar.button(for: .output(.translate)),
      let caret = toolbar.button(for: .translateMenu)
    else { return }
    let overlays = translatesInPlace
    var entries: [HUDMenu.Entry] = [
      .init(title: String(localized: "在浮窗里看"), checked: !overlays) { [weak self] in
        self?.chooseTranslate(overlays: false)
      }
    ]
    if translateHandler != nil {
      entries.append(
        .init(title: String(localized: "盖回原图"), checked: overlays) { [weak self] in
          self?.chooseTranslate(overlays: true)
        })
    }
    let anchor = body.convert(body.bounds, to: self).union(caret.convert(caret.bounds, to: self))
    if overlays { entries += translateOptions(anchor: anchor) }
    present(HUDMenu(entries, label: Self.translateMenuLabel), anchor: anchor)
  }

  /// 译文卡片上的「语言和服务」：开着时再点一下收起
  func toggleCardOptions(from button: NSView) {
    if closesMenu(Self.translateOptionsLabel) { return }
    let anchor = button.convert(button.bounds, to: self)
    present(
      HUDMenu(translateOptions(anchor: anchor), label: Self.translateOptionsLabel), anchor: anchor)
  }

  /// 盖回原图的两项选择（2026-12-30）：译成什么语言（只管这一次截图）、先用哪家服务（记住）；点开是下一级菜单，挂在同一个地方
  private func translateOptions(anchor: CGRect) -> [HUDMenu.Entry] {
    let services = session.translateServices().filter { !$0.kind.isDictionary }
    let preferred = services.first {
      $0.id == styleDefaults.string(forKey: Prefs.translateOverlayService)
    }
    let language = session.translateTarget?.title ?? String(localized: "自动")
    var entries: [HUDMenu.Entry] = [
      .init(title: String(localized: "译成：\(language)…")) { [weak self] in
        self?.showLanguages(Self.languages(current: self?.session.translateTarget), anchor: anchor)
      }
    ]
    if services.count > 1 {
      let name = preferred?.shortName ?? String(localized: "按设置里的顺序")
      entries.append(
        .init(title: String(localized: "服务：\(name)…")) { [weak self] in
          let choices = [(nil, String(localized: "按设置里的顺序"))] + services.map { ($0, $0.shortName) }
          self?.present(
            HUDMenu(
              choices.map { service, name in
                .init(title: name, checked: service?.id == preferred?.id) {
                  self?.chooseTranslateService(service)
                }
              }, label: Self.translateOptionsLabel), anchor: anchor)
        })
    }
    return entries
  }

  /// 语言菜单头一屏列哪几种：第一、第二语言，常用的几种，和现在选着的；别的在「更多…」里。纯函数，配单测
  static func languages(
    current: Lang?, preferred: (first: Lang, second: Lang) = Lang.preferredPair
  ) -> [Lang] {
    var listed: [Lang] = [preferred.first, preferred.second]
    for lang in [Lang.zhHans, .en, .ja, .ko, .fr, .de, .es, .ru] + [current].compactMap({ $0 })
    where !listed.contains(lang) { listed.append(lang) }
    return listed
  }

  private func showLanguages(_ listed: [Lang], anchor: CGRect, more: Bool = false) {
    let current = session.translateTarget
    let row = { [weak self] (lang: Lang?) in
      HUDMenu.Entry(title: lang?.title ?? String(localized: "自动"), checked: lang == current) {
        self?.chooseTranslateTarget(lang)
      }
    }
    var entries = (more ? [] : [row(nil)]) + listed.map(row)
    if !more {
      entries.append(
        .init(title: String(localized: "更多…")) { [weak self] in
          self?.showLanguages(
            Lang.allCases.filter { !listed.contains($0) }, anchor: anchor, more: true)
        })
    }
    present(HUDMenu(entries, label: Self.translateOptionsLabel), anchor: anchor)
  }

  private func chooseTranslateTarget(_ lang: Lang?) {
    Log.screenshot.info("截图翻译：译成 \(lang?.rawValue ?? "auto")")
    session.translateTarget = lang
    translateAgain()
  }

  private func chooseTranslateService(_ service: TranslateService?) {
    Log.screenshot.info("截图翻译：换服务 \(service.map { "\($0.kind)" } ?? "auto")")
    if let service {
      styleDefaults.set(service.id, forKey: Prefs.translateOverlayService)
    } else {
      styleDefaults.removeObject(forKey: Prefs.translateOverlayService)
    }
    translateAgain()
  }

  /// 换了语言、服务：正在翻的停掉，马上按新的翻（字不重认）
  private func translateAgain() {
    cancelTranslation()
    if translation == nil { dropTranslation() }  // 上一次只贴了一半：换回原文再来，这次没翻成也不留半截
    translateInPlace()
  }

  private func chooseTranslate(overlays: Bool) {
    styleDefaults.set(overlays, forKey: Prefs.translateScreenshotOverlay)
    refreshModes()
    output(.translate)
  }

  /// 贴进 App（V）：贴过的那个还开着就直接贴，没贴过先弹菜单选
  func pasteToApp() {
    if let id = ShotPaste.preferred(in: styleDefaults)?.bundleIdentifier {
      output(.copy, pasteInto: id)
    } else {
      togglePasteMenu()
    }
  }

  /// 贴进 App 的 ▾：能贴的 App，点一个就贴进去、记住它
  private func togglePasteMenu() {
    if closesMenu(Self.pasteMenuLabel) { return }
    guard let toolbar, !toolbar.isHidden, let body = toolbar.button(for: .paste),
      let caret = toolbar.button(for: .pasteMenu)
    else { return NSSound.beep() }
    let apps = ShotPaste.targets(owners: owners.flatMap { $0 }, in: styleDefaults)
    let preferred = ShotPaste.preferred(in: styleDefaults)?.bundleIdentifier
    guard !apps.isEmpty else { return NSSound.beep() }
    present(
      HUDMenu(
        apps.map { app in
          let id = app.bundleIdentifier ?? ""
          return HUDMenu.Entry(
            title: app.localizedName ?? id, key: id == preferred ? ShotKey.paste.label : nil,
            icon: app.icon
          ) { [weak self] in
            guard let self else { return }
            ShotPaste.remember(id, in: styleDefaults)
            output(.copy, pasteInto: id)
          }
        }, label: Self.pasteMenuLabel),
      anchor: body.convert(body.bounds, to: self).union(caret.convert(caret.bounds, to: self)))
  }

  /// 尺寸胶囊的比例按钮：HUD 菜单（自由 / 1:1 / 4:3 / 3:2 / 16:9 / 9:16，勾着锁住的那个）；开着时再点一下收起
  func toggleRatioMenu() {
    if closesMenu(Self.ratioMenuLabel) { return }
    endEditing()
    let locked = session.lockedRatio
    present(
      HUDMenu(
        RegionSelector.ratios.map { preset in
          HUDMenu.Entry(title: preset.title, checked: preset.value == locked) { [weak self] in
            self?.lockRatio(preset.value)
          }
        }, label: Self.ratioMenuLabel),
      anchor: sizeField.convert(sizeField.ratioFrame, to: self))
  }

  /// 选了比例：立刻套到选区上（顶边和水平中心不动）并锁住，之后框选、拖边都按它；nil（自由）解锁
  private func lockRatio(_ ratio: CGFloat?) {
    session.lockedRatio = ratio
    if let ratio, let selection {
      self.selection = RegionSelector.applying(ratio, to: selection, within: bounds)
    }
    refresh()
    refreshCursor()
    announce(
      ratio.map { String(localized: "已锁定比例 \(RegionSelector.ratioTitle($0))") }
        ?? String(localized: "已解锁比例"))
  }

  /// 点了尺寸胶囊的数字：收掉菜单和输入中的文字，两个数变成输入框
  func beginSizeEditing(_ which: SizeField.Dimension) {
    hudMenu?.dismiss()
    endEditing()
    sizeField.beginEditing(which)
    refresh()
  }

  /// 收下尺寸输入：先把键盘要回来再把输入框变回数字（反过来第一响应者落到窗口上，单键快捷键全失灵）；
  /// commit 时按输入的像素改选区（左上角不动）
  func finishSizeEditing(commit: Bool) {
    guard sizeField.isEditing else { return }
    window?.makeFirstResponder(self)
    let pixels = sizeField.typedPixels
    sizeField.endEditing()
    if commit, let pixels, let selection {
      self.selection = RegionSelector.sized(
        selection, pixels: pixels,
        scale: CGSize(
          width: CGFloat(image.width) / bounds.width, height: CGFloat(image.height) / bounds.height),
        within: bounds)
    }
    refresh()
  }

  /// Esc 依次：HUD 菜单 → 吸管 → 选中的字 / 选字 → 译文卡片 → 尺寸输入 → 输入中的文字 → 选中的标注 / 点过的边 → 工具 → 取消截图（免得一下把画好的标注全丢了；
  /// 画过标注时最后这一下也要按两次，cancel）
  func escape() {
    if let hudMenu {
      hudMenu.dismiss()
    } else if pickingColor {
      pickingColor = false
      refresh()
      refreshCursor()
    } else if pickingText {
      escapePickingText()
    } else if shownBlock != nil {
      showBlock(nil)
    } else if let translationCard, !translationCard.leftovers.isEmpty {
      // 列着放不下的段的卡片先收；只有一条窄栏时不拦 Esc，照常往下走（退出截图）
      closeTranslationCard()
    } else if sizeField.isEditing {
      finishSizeEditing(commit: false)
    } else if editor != nil {
      endEditing()
    } else if selectedAnnotation != nil {
      selectedAnnotation = nil
    } else if activeHandle != nil {
      activeHandle = nil
    } else if tool != nil {
      tool = nil
      refreshCursor()
      announce(String(localized: "已收起工具"))
    } else {
      cancel()
    }
  }

  /// 退出截图（Esc 退到头、工具栏 ✕）。画过标注（不管在哪块屏，含输入着还没收下的字）时第一下只上膛（第五轮体检 E8，同长截图、
  /// 标注遮罩的两下 Esc；截图历史只记出过的图，这里丢了就找不回来）：提示音 + 顶上提示「再按一次放弃这些标注」+ 播报，
  /// 约 2 秒内再按一次（Esc、✕ 都算，哪块屏上按的都算：上膛记在几块屏共用的会话上）才放弃
  private func cancel() {
    if hasAnnotations || session.hasAnnotations(besides: self), !session.discardArm.press(at: .now)
    {
      NSSound.beep()
      flashHint([String(localized: "再按一次放弃这些标注")])
      return announce(String(localized: "再按一次放弃这些标注"))
    }
    cancelTranslation()
    session.finish(nil)
  }

  /// 同时最多开一个 HUD 菜单
  func present(_ next: HUDMenu, anchor: CGRect) {
    hudMenu?.dismiss()
    hudMenu = next
    next.onDismiss = { [weak self, weak next] in
      guard let self, self.hudMenu === next else { return }
      self.hudMenu = nil
      self.refreshCursor()
    }
    next.present(in: self, anchor: anchor)
    refresh()
  }

  /// 两条栏（录屏是录制条）和开着的菜单（按钮间隙、边距会顺着响应链落到遮罩上）
  private var bars: [NSView] {
    [toolbar as NSView?, styleBar, recordBar, hudMenu, translationCard].compactMap { $0 }
  }

  func isOverBars(_ point: CGPoint) -> Bool {
    bars.contains { !$0.isHidden && $0.frame.contains(point) }
  }

  /// 栏、菜单或能点的尺寸胶囊上：光标是箭头、边不热
  func isOverControls(_ point: CGPoint) -> Bool {
    isOverBars(point)
      || (sizeField.isInteractive && !sizeField.isHidden && sizeField.frame.contains(point))
  }

  /// 露着的栏和菜单占的地方：尺寸胶囊让开它们（sizeFieldOrigin）
  var barFrames: [CGRect] { bars.filter { !$0.isHidden }.map(\.frame) }
}
