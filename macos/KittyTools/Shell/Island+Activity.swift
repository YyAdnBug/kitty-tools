// 刘海岛的活动（刘海岛扩展 B1–B3、C4；第五轮体检 H1 从 Island.swift 拆出）：开始 / 结束一个活动、展开成卡片、耳朵露不露，慢的进行中提示缩进耳朵。

import AppKit
import SwiftUI

extension Island {
  // MARK: 活动

  /// 耳朵上露的那一个（拍板 B2）
  var activity: Activity? { Activity.top(activities) }

  /// 同时露的第二件（只有记号，见 IslandActivity 文件头）
  var second: Activity? { Activity.second(activities) }

  /// 耳朵比平时往左多伸多少：第二件事在左耳外面另占一格时是那一格；没有第二件、它在空着的右耳上是 0
  var slot: CGFloat {
    second != nil && activity.map { $0.trailing != .none } == true ? Self.slotWidth : 0
  }

  /// 指针在这个横坐标上（耳朵露着、shape 是形体）归哪一件：第二件事那一格（或者它占着的右耳）归它，别处归最要紧的
  func activity(at x: CGFloat, in shape: CGRect) -> Activity? {
    guard let second else { return activity }
    let grow = isPeeking ? Self.wingPeekGrow : 0
    let onSecond = slot > 0 ? x < shape.minX + slot + grow : x > shape.maxX - Self.wing - grow
    return onSecond ? second : activity
  }

  /// 卡片展开着的那个活动
  var cardActivity: Activity? { activities.first { $0.id == expandedActivity } }

  /// 开始 / 更新一个活动（同一个 id 再来一次 = 原地换，开始的时刻不变）。刘海屏上收起时挂到耳朵上；
  /// 它的卡片正展开着就原地换内容和按钮
  func setActivity(_ activity: Activity) {
    guard hasExtras else { return }
    var next = activity
    if let index = activities.firstIndex(where: { $0.id == activity.id }) {
      next.started = activities[index].started
      activities[index] = next
    } else {
      activities.append(next)
    }
    if expandedActivity == next.id, content != nil {
      // 别的程序的更新把按钮换了：正要点下去的那一下不算（同换上新内容）
      if next.kind == .external, next.actions.map(\.title) != actions.map(\.title) {
        changedAt = .now
      }
      content = next.content
      actions = next.actions
      buttonsChanged()
    }
    refreshWings()
  }

  /// 活动结束：它的卡片正展开着就收起；没有活动了耳朵缩回刘海
  func endActivity(_ id: String) {
    guard activities.contains(where: { $0.id == id }) else { return }
    // 它的卡片（或者它的一瞥）正出着：先收（内容清掉），再把活动拿走——反过来有一拍「内容还在、活动没了」，会闪出
    // 一条普通样式的行；一瞥留着的话指针移上去会展开成普通卡片
    if expandedActivity == id || glancing == id, content != nil { dismiss() }
    activities.removeAll { $0.id == id }
    if expandedActivity == id { expandedActivity = nil }
    refreshWings()
  }

  /// 点耳朵、停在耳朵上：那一件展开成卡片（同悬停展开的样子），收起后回到耳朵。指针就停在岛上、没有鼠标移动来报：当它在
  /// 岛上，不然窗口不接鼠标、卡片照没人看的提示 2 秒就收
  func expandWing(_ activity: Activity?) {
    guard let activity else { return }
    expand(activity.id)
    if !isStaged { hover(true) }
  }

  /// 某个活动展开成卡片（耳朵、菜单栏那一项都走这里）
  func expand(_ id: String) {
    guard let activity = activities.first(where: { $0.id == id }) else { return }
    hoverExpand?.cancel()
    hoverExpand = nil
    haptic()
    isPeeking = false
    turnedAt = .now
    // 「是它的卡片」和内容在同一个事务里换（apply 的说明）
    apply(activity.content, actions: activity.actions, quiet: true, card: activity.id)
    withAnimation(Self.resize) { isExpanded = true }
  }

  /// 耳朵该不该露：有活动、有家（摆出来的岛看给的几何）。没开着别的时当场长出 / 缩回；开着提示、那一张时只改标记，
  /// 它们收起时（dismiss）照这个缩回耳朵
  func refreshWings() {
    let wanted = activity != nil && canShowWings
    syncEchoes()
    if !isStaged { menuItem.show(IslandMenuItem.pick(activities, wings: canShowWings)) }
    guard wanted != isShowingWings else { return }
    if wanted, !isOpen, !isStaged { showWindow(on: home?.screen) }
    withAnimation(wanted ? Self.grow : Style.Motion.retract.animation()) {
      isShowingWings = wanted
    }
    guard !wanted, !isOpen, !isStaged else { return }
    Task { [weak self] in
      try? await Task.sleep(for: Self.retractTime)
      guard let self, !self.isOpen, !self.isPeeking, !self.isShowingWings, !self.isShowingIdleNotch
      else { return }
      self.window?.orderOut(nil)
    }
  }

  /// 画出来的刘海空闲时画不画：设置打开、家是画出来的刘海（插件没添加、主显示器全屏、菜单栏自动隐藏时没有这样的家）。
  /// 同 refreshWings：没开着别的时当场长出 / 缩回，开着提示、那一张时只改标记，它们收起时（dismiss）照这个留在家里
  func refreshIdleNotch() {
    guard !isStaged else { return }
    syncEchoes()
    let wanted = keepsIdleNotch && home?.drawn == true
    guard wanted != isShowingIdleNotch else { return }
    if wanted, !isOpen, !isPeeking { showWindow(on: home?.screen) }
    withAnimation(wanted ? Self.grow : Style.Motion.retract.animation()) {
      isShowingIdleNotch = wanted
    }
    guard !wanted, !isOpen else { return }
    Task { [weak self] in
      try? await Task.sleep(for: Self.retractTime)
      guard let self, !self.isOpen, !self.isPeeking, !self.isShowingWings, !self.isShowingIdleNotch
      else { return }
      self.window?.orderOut(nil)
    }
  }

  /// 耳朵这一刻看得见：露着、岛没因为刘海屏上的全屏 App 藏起来（录制的停止项看它，ScreenRecorder.followWings）
  var wingsVisible: Bool { isShowingWings && !hidesNow }

  /// 挂得了耳朵：有家（摆出来的岛看给的几何）
  private var canShowWings: Bool {
    if isStaged {
      if case .notch = geometry { true } else { false }
    } else {
      home != nil
    }
  }

  // MARK: 慢的长任务缩进耳朵（刘海岛扩展 C4）

  /// 进行中的提示挂满这么久还没做完，缩回耳朵
  static let progressCollapse = Duration.seconds(3)
  /// 缩进耳朵的进行中多久没有新进度就收掉（同原来进行中提示的 60 s 兜底）
  static let progressExpiry = Duration.seconds(60)

  /// 缩进耳朵的进行中那个活动的编号：key 分开不同的句子（译文可能撞），取出来的字分开同一句插了不同的值
  static func progressID(_ title: LocalizedStringResource) -> String {
    "progress:" + title.key + "\u{1F}" + String(localized: title)
  }

  /// 进行中的提示出来了：挂满 3 秒还是它（指针不在上面）就缩进耳朵；指针在上面就等它离开
  func collapseLater(_ title: LocalizedStringResource) {
    collapseTask?.cancel()
    guard hasExtras else { return }
    collapseTask = Task { [weak self] in
      try? await Task.sleep(for: Self.progressCollapse)
      while !Task.isCancelled {
        guard let self, let content = self.content, content.tone == .progress,
          content.source == title
        else { return }
        if !self.isHovered, !self.isBoardOpen, !self.holdsKeyboard {
          return self.collapseProgress(content)
        }
        try? await Task.sleep(for: .seconds(1))
      }
    }
  }

  /// 把正显示着的进行中提示换成耳朵上的活动（左一圈进度、右百分比；说不出做到哪的只有记号），按钮（停止）跟过去，
  /// 提示收起、缩回耳朵。没有刘海屏时照旧挂着（菜单栏那一项是第 1-3 批）
  func collapseProgress(_ content: Content) {
    guard hasExtras, canShowWings, self.content == content else { return }
    setActivity(
      Activity(
        id: Self.progressID(content.source), kind: .progress, title: content.title,
        detail: content.detail, symbol: content.symbol,
        trailing: content.fraction.map { .fraction($0) } ?? .none, actions: actions,
        source: content.source))
    expireProgressLater()
    dismiss()
  }

  /// 缩进耳朵的进行中都收掉（结果来了）
  func endProgress() {
    for activity in activities where activity.kind == .progress { endActivity(activity.id) }
    expiryTask?.cancel()
  }

  func expireProgressLater() {
    expiryTask?.cancel()
    expiryTask = Task { [weak self] in
      try? await Task.sleep(for: Self.progressExpiry)
      if !Task.isCancelled { self?.endProgress() }
    }
  }
}
