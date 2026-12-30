// 刘海岛的活动（2026-11-13，刘海岛扩展 B1–B3）：耳朵上露哪一个、读数怎么写，和岛在有活动时的几种状态。
// 用摆出来的岛（Island(showing:…)）：从头到尾不建窗口。

import AppKit
import Foundation
import SwiftUI
import Testing

@testable import KittyTools

@MainActor
struct IslandActivityTests {
  private let notch = Island.Geometry.notch(width: 212, height: 37.5)

  private func activity(
    _ id: String, _ kind: Island.Activity.Kind, started: Date = .now,
    trailing: Island.Activity.Trailing = .none, actions: [Island.Action] = []
  ) -> Island.Activity {
    Island.Activity(
      id: id, kind: kind, title: id, symbol: "circle.fill", trailing: trailing, actions: actions,
      started: started)
  }

  /// 「所有显示器」的副本：每块屏一份、跟着活动走、不接鼠标、不越出屏幕顶边；真的岛就在那块屏上时透明；那块屏没了就关掉。
  /// 两个「家」都摆在这块屏上，副本从头到尾是透明的，屏幕上看不见
  @Test func echoesMirrorTheRestingIsland() throws {
    let screen = try #require(NSScreen.screens.first)
    let homes = [180.0, 212].map {
      Island.Home(
        screen: screen, geometry: .notch(width: $0, height: 30), drawn: $0 == 180)
    }
    let island = Island()
    island.display = .all
    island.homes = homes
    island.home = homes[0]
    island.placedAtHome = true
    island.activities = [activity("录屏", .record)]
    island.syncEchoes()
    #expect(island.echoes.count == 2)
    for echo in island.echoes {
      let window = try #require(echo.window)
      #expect(echo.isStaged && echo.isShowingWings && echo.activity?.id == "录屏")
      #expect(window.isVisible && window.alphaValue == 0 && window.ignoresMouseEvents)
      #expect(window.frame.maxY == screen.frame.maxY)
    }
    // 再对一遍不重建
    let kept = island.echoes.map(ObjectIdentifier.init)
    island.activities = []
    island.syncEchoes()
    #expect(island.echoes.map(ObjectIdentifier.init) == kept)
    #expect(island.echoes.allSatisfy { !$0.isShowingWings })
    let windows = island.echoes.compactMap(\.window)
    island.homes = [homes[0]]
    island.syncEchoes()
    #expect(island.echoes.isEmpty && windows.allSatisfy { !$0.isVisible })
  }

  /// 拍板 B2：录制 > 长任务进度 > 保持唤醒 > 提醒倒数；同一类后开始的先
  @Test func topPicksMostImportantThenLatest() {
    let early = Date(timeIntervalSince1970: 1000)
    let late = Date(timeIntervalSince1970: 2000)
    #expect(Island.Activity.top([]) == nil)
    #expect(
      Island.Activity.top([
        activity("提醒", .reminder, started: late), activity("压缩", .progress, started: early),
        activity("唤醒", .awake, started: late),
      ])?.id == "压缩")
    #expect(
      Island.Activity.top([
        activity("录屏", .record, started: early), activity("压缩", .progress, started: late),
      ])?.id == "录屏")
    #expect(
      Island.Activity.top([
        activity("早", .progress, started: early), activity("晚", .progress, started: late),
      ])?.id == "晚")
  }

  /// 同时露的第二件：剩下的里面最要紧的；专注模式、不上耳朵的不算
  @Test func secondIsTheNextMostImportant() {
    let record = activity("录屏", .record)
    let media = activity("音乐", .media)
    let focus = activity("勿扰", .focus)
    #expect(Island.Activity.second([record]) == nil)
    #expect(Island.Activity.second([media, record])?.id == "音乐")
    #expect(Island.Activity.second([media, record, activity("提醒", .reminder)])?.id == "提醒")
    #expect(Island.Activity.second([media, focus]) == nil)
    #expect(Island.Activity.second([focus, media, record])?.id == "音乐")
    var paused = media
    paused.onWings = false
    #expect(Island.Activity.second([paused, record]) == nil)
  }

  /// 第二件事露在哪：最要紧的那件右耳有读数就在左耳外面另占一格，右耳空着就在右耳；停在它上面归它，别处归最要紧的
  @Test func secondSeat() {
    let island = Island(showing: nil, geometry: notch)
    let media = activity("音乐", .media)
    var record = activity("录屏", .record, trailing: .elapsed(since: .now))
    island.setActivity(record)
    #expect(island.slot == 0)
    island.setActivity(media)
    #expect(island.slot == Island.slotWidth)
    // 形体 600–832：左边多一格
    let shape = CGRect(x: 600, y: 0, width: 202 + Island.slotWidth, height: 32)
    #expect(island.activity(at: 610, in: shape)?.id == "音乐")
    #expect(island.activity(at: 640, in: shape)?.id == "录屏")
    #expect(island.activity(at: 825, in: shape)?.id == "录屏")
    #expect(
      Island.hoverExpands(pointerX: 660, shape: shape, onMedia: false, slot: 30, notch: false))
    #expect(!Island.hoverExpands(pointerX: 660, shape: shape, onMedia: false, notch: false))
    record.trailing = .none
    island.setActivity(record)
    #expect(island.slot == 0)
    #expect(island.activity(at: 610, in: shape)?.id == "录屏")
    #expect(island.activity(at: 825, in: shape)?.id == "音乐")
    // 点它展开的是它的卡片，再往下滑接着轮
    island.expandWing(island.second)
    #expect(island.cardActivity?.id == "音乐")
    island.dismiss()
    island.endActivity("录屏")
    #expect(island.second == nil && island.activity?.id == "音乐")
  }

  /// 右耳的字：计时同录制 HUD，倒数往上取整、到 0 停住，百分比取整、夹在 0…100
  @Test func readings() {
    let now = Date(timeIntervalSince1970: 10_000)
    let reading = { Island.Activity.reading($0, now: now) }
    #expect(reading(.elapsed(since: now.addingTimeInterval(-42))) == "0:42")
    #expect(reading(.elapsed(since: now.addingTimeInterval(-3723))) == "1:02:03")
    #expect(reading(.elapsed(since: now.addingTimeInterval(5))) == "0:00")
    #expect(reading(.countdown(to: now.addingTimeInterval(581.2))) == "9:42")
    #expect(reading(.countdown(to: now.addingTimeInterval(-3))) == "0:00")
    // 最后 1 分钟变色：到 0 之后、别的读数不算
    let closing = {
      Island.Activity.isClosing(.countdown(to: now.addingTimeInterval($0)), now: now)
    }
    #expect(closing(60) && closing(0.5) && !closing(60.5) && !closing(0) && !closing(-3))
    #expect(!Island.Activity.isClosing(.elapsed(since: now), now: now))
    #expect(reading(.fraction(0.376)) == "37%")
    #expect(reading(.fraction(1.4)) == "100%")
    #expect(reading(.text("1 小时")) == "1 小时")
    #expect(reading(.none) == nil)
    #expect(activity("a", .record, trailing: .elapsed(since: now)).ticks)
    #expect(!activity("a", .progress, trailing: .fraction(0.3)).ticks)
  }

  /// 耳朵上的字（2026-11-16）：倒数一小时以上写「N小时」（往下取整），10 分钟以上写「N分」（往上取整，2026-11-17 拍板 C1），
  /// 最后 10 分钟按秒倒数；正计时、百分比不变。字号按排出来的宽度挑：11 pt 放不下 36 pt 的耳朵才缩到 10 pt
  @Test func wingReadings() {
    let now = Date(timeIntervalSince1970: 10_000)
    let wing = { Island.Activity.wingReading($0, now: now) }
    #expect(wing(.countdown(to: now.addingTimeInterval(4 * 3600 + 3599))) == "4小时")
    #expect(wing(.countdown(to: now.addingTimeInterval(3600))) == "1小时")
    #expect(wing(.countdown(to: now.addingTimeInterval(3599))) == "60分")
    #expect(wing(.countdown(to: now.addingTimeInterval(2520))) == "42分")
    #expect(wing(.countdown(to: now.addingTimeInterval(600.5))) == "11分")
    #expect(wing(.countdown(to: now.addingTimeInterval(600))) == "10:00")
    #expect(wing(.countdown(to: now.addingTimeInterval(581.2))) == "9:42")
    #expect(wing(.countdown(to: now.addingTimeInterval(15 * 3600))) == "15小时")
    #expect(wing(.elapsed(since: now.addingTimeInterval(-3723))) == "1:02:03")
    #expect(wing(.fraction(0.376)) == "37%")
    // 精确的那份（卡片、菜单栏、读屏）不变
    #expect(
      Island.Activity.reading(.countdown(to: now.addingTimeInterval(3600)), now: now) == "1:00:00")
    let size = { IslandWings.font(for: $0).pointSize }
    #expect(size("59:59") == 11 && size("4小时") == 11 && size("42分") == 11 && size("0:42") == 11)
    #expect(size("15小时") == 10 && size("1:02:03") == 10)
    #expect(
      TickerView.measure("15小时", font: IslandWings.font(for: "15小时")).size.width <= Island.wing)
  }

  /// 左耳画什么（issue #125）：有图标的一直是图标、进度套在外面；没有图标的照旧是一圈进度或符号。读屏最后念来自谁
  @Test func sourceIconMarks() {
    var task = activity("部署", .external)
    #expect(task.mark == .symbol)
    for value in [0, 0.5, 1] {
      task.trailing = .fraction(value)
      task.icon = nil
      #expect(task.mark == .ring(value))
      task.icon = NSImage()
      #expect(task.mark == .icon(progress: value))
    }
    task.trailing = .none
    #expect(task.mark == .icon(progress: nil))
    // 自家的不变
    #expect(activity("压缩", .progress, trailing: .fraction(0.3)).mark == .ring(0.3))
    #expect(activity("录屏", .record, trailing: .elapsed(since: .now)).mark == .symbol)
    // 刘海 32–38 高：圈 24；画出来的刘海跟着菜单栏缩，上下至少各留 2
    #expect([37.5, 32, 28, 24, 22].map(IslandSourceMark.diameter) == [24, 24, 24, 20, 18])

    task.trailing = .fraction(0.5)
    #expect(task.spoken(now: .now) == "部署，50%")
    task.origin = Island.Origin(name: "Kettu", key: "k")
    #expect(task.spoken(now: .now) == "部署，50%，来自「Kettu」")
    task.origin = Island.Origin(name: nil, key: "cli")
    task.trailing = .none
    #expect(task.spoken(now: .now) == "部署，来自命令行")
  }

  /// 刘海屏：有活动就露耳朵，全结束就收；同一个编号再来一次原地换、开始的时刻不变
  @Test func wingsFollowActivities() {
    let island = Island(showing: nil, geometry: notch)
    #expect(!island.isShowingWings)
    let started = Date(timeIntervalSince1970: 1000)
    island.setActivity(activity("录屏", .record, started: started))
    #expect(island.isShowingWings && island.activity?.id == "录屏")
    var renamed = activity("录屏", .record)
    renamed.title = "录屏已暂停"
    island.setActivity(renamed)
    #expect(island.activities.count == 1 && island.activities[0].title == "录屏已暂停")
    #expect(island.activities[0].started == started)
    island.endActivity("录屏")
    #expect(!island.isShowingWings && island.activities.isEmpty)
  }

  /// 刘海岛插件没添加（2026-11-13 插件化 P1b）：活动不收、耳朵不露；移除时挂着的活动全收掉，进行中的提示不缩进耳朵
  @Test func extrasFollowPlugin() {
    let island = Island(showing: nil, geometry: notch)
    island.setActivity(activity("录屏", .record))
    #expect(island.isShowingWings)
    island.hasExtras = false
    #expect(island.activities.isEmpty && !island.isShowingWings)
    island.setActivity(activity("倒数", .reminder))
    #expect(island.activities.isEmpty && !island.isShowingWings)
    island.hasExtras = true
    island.setActivity(activity("倒数", .reminder))
    #expect(island.activities.count == 1)
  }

  /// 移除刘海岛插件时，缩进耳朵的进行中换回挂着的提示，之后的进度照常改它（评审 4：不然一直到结果出来都看不见、停不了）
  @Test func removingPluginBringsProgressBack() throws {
    let island = Island(showing: nil, geometry: notch)
    island.show("正在压缩", detail: "1%", tone: .progress)
    let shown = try #require(island.content)
    island.collapseProgress(shown)
    #expect(island.activities.count == 1)
    island.hasExtras = false
    #expect(island.activities.isEmpty)
    #expect(island.content?.title == "正在压缩" && island.content?.tone == .progress)
    island.progress("正在压缩", detail: "50%", fraction: 0.5)
    #expect(island.content?.detail == "50%" && island.content?.fraction == 0.5)
  }

  /// 没有刘海的屏不挂耳朵（H1：放菜单栏）；活动照样记着，那一张里列得出来
  @Test func capsuleScreensHaveNoWings() {
    let island = Island(showing: nil, geometry: .capsule(menuBar: 24))
    island.setActivity(activity("压缩", .progress, trailing: .fraction(0.4)))
    #expect(!island.isShowingWings && island.activities.count == 1)
  }

  /// 点耳朵展开成卡片（带活动的按钮）；收起后回到耳朵；它更新时卡片原地换，结束时收起
  @Test func tapExpandsTheActivityCard() {
    var stopped = false
    let stop = Island.Action("停止") { stopped = true }
    let island = Island(
      showing: nil, geometry: notch,
      activities: [activity("录屏", .record, actions: [stop])])
    #expect(island.isShowingWings)
    island.tapped()
    #expect(island.content?.title == "录屏" && island.isExpanded && island.isOpen)
    #expect(island.actions.map(\.title) == ["停止"])
    var paused = activity("录屏", .record, actions: [stop])
    paused.title = "录屏已暂停"
    island.setActivity(paused)
    #expect(island.content?.title == "录屏已暂停")
    island.dismiss()
    #expect(island.content == nil && island.isShowingWings)
    // 再展开、活动结束：卡片收起、耳朵也收
    island.tapped()
    #expect(island.content != nil)
    island.endActivity("录屏")
    #expect(island.content == nil && !island.isShowingWings)
    #expect(!stopped)
  }

  /// 慢的长任务（刘海岛扩展 C4）：进行中的提示缩进耳朵后跟着进度走（按钮跟过去）；结果来了、做完自己收（dismiss(ifShowing:)）都收掉
  @Test func progressCollapsesIntoWings() throws {
    let island = Island(showing: nil, geometry: notch)
    island.show(
      "正在压缩", detail: "12%", tone: .progress, fraction: 0.12, actions: [Island.Action("停止") {}])
    let shown = try #require(island.content)
    island.collapseProgress(shown)
    #expect(island.content == nil && island.isShowingWings)
    #expect(island.activity?.id == Island.progressID("正在压缩"))
    #expect(island.activity?.actions.map(\.title) == ["停止"])
    island.progress("正在压缩", detail: "40%", fraction: 0.4)
    #expect(island.activity?.trailing == .fraction(0.4) && island.activity?.detail == "40%")
    island.show("已压缩")
    #expect(island.activities.isEmpty && island.content?.title == "已压缩")
    // 做完没有结果岛、调用方自己收的
    island.dismiss()
    island.show("正在导出", tone: .progress)
    island.collapseProgress(try #require(island.content))
    #expect(island.activity?.trailing == Island.Activity.Trailing.none)
    island.dismiss(ifShowing: "正在导出")
    #expect(island.activities.isEmpty && !island.isShowingWings)
  }

  /// 没有刘海屏：进行中的照旧挂着（菜单栏那一项是下一批）
  @Test func progressStaysWithoutNotch() throws {
    let island = Island(showing: nil, geometry: .capsule(menuBar: 24))
    island.show("正在压缩", tone: .progress)
    island.collapseProgress(try #require(island.content))
    #expect(island.content?.title == "正在压缩" && island.activities.isEmpty)
  }

  /// 没有刘海屏时菜单栏里挂哪个（H1）：挂得了耳朵时不挂；最要紧的是录制时不挂（它有自己的停止项）
  @Test func menuItemPicksNonRecordingTop() {
    let record = activity("录屏", .record)
    let countdown = activity("喝水", .reminder, trailing: .countdown(to: .now))
    #expect(IslandMenuItem.pick([countdown], wings: true) == nil)
    #expect(IslandMenuItem.pick([countdown], wings: false)?.id == "喝水")
    #expect(IslandMenuItem.pick([record, countdown], wings: false) == nil)
    #expect(IslandMenuItem.pick([], wings: false) == nil)
  }

  /// 两指往下滑 = 点刘海（G1）；「点刘海叫出那一张」关着（G2）时不响应，快捷键照样开
  @Test func swipeDownFollowsNotchSetting() {
    let island = Island(showing: nil, geometry: notch)
    island.respondsToNotch = false
    island.swipeDown()
    #expect(!island.isBoardOpen)
    island.toggleBoard()
    #expect(island.isBoardOpen)
    island.toggleBoard()
    island.respondsToNotch = true
    island.swipeDown()
    #expect(island.isBoardOpen)
    // 开着提示时不抢
    island.toggleBoard()
    island.show("已复制")
    island.swipeDown()
    #expect(!island.isBoardOpen)
  }

  /// 一个刘海只有一张面（2026-11-14）：有活动时点刘海 / 往下滑开的是最要紧那个活动的卡片，再往下滑轮到下一个活动、
  /// 最后是那一张，那一张上再往下滑回到第一个；没有活动时直接是那一张。别的提示开着时不轮
  @Test func openingAndRotating() {
    let record = activity("录屏", .record)
    let timer = activity("喝水", .reminder)
    let island = Island(showing: nil, geometry: notch, activities: [timer, record])
    island.swipeDown()
    #expect(island.cardActivity?.id == "录屏" && island.content != nil && !island.isBoardOpen)
    island.swipeDown()
    #expect(island.cardActivity?.id == "喝水" && !island.isBoardOpen)
    island.swipeDown()
    #expect(island.isBoardOpen && island.cardActivity == nil && island.content == nil)
    island.swipeDown()
    #expect(island.cardActivity?.id == "录屏" && !island.isBoardOpen)
    // 活动中途结束了：从剩下的接着轮
    island.endActivity("录屏")
    #expect(island.content == nil)
    island.openTop()
    #expect(island.cardActivity?.id == "喝水")
    island.rotate()
    #expect(island.isBoardOpen)
    island.toggleBoard()
    // 别的提示开着：不轮、不开
    island.show("已复制")
    island.swipeDown()
    island.rotate()
    #expect(island.content?.title == "已复制" && !island.isBoardOpen)
    // 没有活动：打开就是那一张；那一张上再往下滑不动
    let idle = Island(showing: nil, geometry: notch)
    idle.openTop()
    #expect(idle.isBoardOpen)
    idle.swipeDown()
    #expect(idle.isBoardOpen)
    // 卡片开着时用快捷键叫出那一张：卡片的标记清掉；卡片开着、有排着的提示时活动结束：换上排着的那条
    let keyed = Island(showing: nil, geometry: notch, activities: [record])
    keyed.tapped()
    keyed.toggleBoard(byKeyboard: false)
    #expect(keyed.isBoardOpen && keyed.cardActivity == nil)
    // 只有暂停了一阵的正在播放（不上耳朵）：打开是那一张，从那一张往下滑轮得到它
    var paused = activity("音乐", .media)
    paused.onWings = false
    let quiet = Island(showing: nil, geometry: notch, activities: [paused])
    quiet.openTop()
    #expect(quiet.isBoardOpen)
    quiet.swipeDown()
    #expect(quiet.cardActivity?.id == "音乐")
    // 设置里关了「点刘海打开」：往下滑不开、也不轮
    let off = Island(showing: nil, geometry: notch, activities: [record])
    off.respondsToNotch = false
    off.swipeDown()
    #expect(off.content == nil)
    off.tapped()
    off.swipeDown()
    #expect(off.cardActivity?.id == "录屏" && !off.isBoardOpen)
    // 刚换过面的 0.8 秒里不轮（悬停刚把卡片展开，那一下点击才到）
    let start = ContinuousClock.now
    #expect(Island.canTurn(since: nil, now: start))
    #expect(!Island.canTurn(since: start, now: start + .milliseconds(300)))
    #expect(Island.canTurn(since: start, now: start + .milliseconds(800)))
    // 点在刘海上该做什么
    #expect(Island.notchClick(hasContent: false, boardOpen: false, cardOpen: false) == .open)
    #expect(Island.notchClick(hasContent: false, boardOpen: true, cardOpen: false) == .closeBoard)
    #expect(Island.notchClick(hasContent: true, boardOpen: false, cardOpen: true) == .rotate)
    #expect(Island.notchClick(hasContent: true, boardOpen: false, cardOpen: false) == .ignore)
  }

  /// 渐进模糊的蒙版：贴着形体的边全糊，到 spread 正好是 0（外沿不能留一点点糊：那是一道看得见的边），中间单调变淡；
  /// 画得出来、大小对
  @Test func backdropMask() throws {
    #expect(IslandBackdrop.falloff(0) == 1 && IslandBackdrop.falloff(IslandBackdrop.spread) == 0)
    #expect(
      IslandBackdrop.falloff(IslandBackdrop.spread * 2) == 0 && IslandBackdrop.falloff(-5) == 1)
    // 整圈差不多一样糊：半个 spread 处还有一大半，最外面一小段才淡掉（一路往外只减不增）
    let half = IslandBackdrop.falloff(IslandBackdrop.spread / 2)
    #expect(half > 0.6 && half < 1)
    let steps = stride(from: 0, through: IslandBackdrop.spread, by: 4).map(IslandBackdrop.falloff)
    #expect(zip(steps, steps.dropFirst()).allSatisfy { $0 > $1 })
    // 画布按 spread 留边（spread 调了这条测试不用跟着改）：形体 120 × 80，顶边贴着顶（刘海屏），左右和底下各留
    // spread + 20
    let margin = IslandBackdrop.spread + 20
    let size = CGSize(width: 120 + margin * 2, height: 80 + margin)
    let mask = try #require(
      IslandBackdrop.mask(
        size: size, shape: CGRect(x: margin, y: margin, width: 120, height: 80), corner: 24,
        flatTop: true, scale: 2))
    let (wide, tall) = (Int(size.width * 2), Int(size.height * 2))
    #expect(mask.width == wide && mask.height == tall)
    let data = try #require(mask.dataProvider?.data as Data?)
    func alpha(_ x: Int, _ y: Int) -> UInt8 { data[y * mask.bytesPerRow + x * 4 + 3] }
    // 形体正中不透明；离形体的边远过 spread 的地方（左下角、正下方的底边）全透明
    #expect(alpha(wide / 2, 80) == 255 && alpha(2, tall - 3) == 0 && alpha(wide / 2, tall - 1) == 0)
    // 上下没画反（位图第 0 行是图像的顶）：刘海屏的形体顶边贴着顶、顶上不晕，所以正上方不透明
    #expect(alpha(wide / 2, 0) == 255)
    // 形体底边往下半个 spread：半透明
    let midway = alpha(wide / 2, 160 + Int(IslandBackdrop.spread))
    #expect(midway > 0 && midway < 255)
    // fadeTop：最上面那一段往上渐隐到 0（没有刘海的屏上那一圈被窗口上沿切掉时用），别处不变
    let faded = try #require(
      IslandBackdrop.mask(
        size: CGSize(width: 200, height: 120), shape: CGRect(x: 40, y: 20, width: 120, height: 98),
        corner: 18, flatTop: false, scale: 1, fadeTop: 16))
    let pixels = try #require(faded.dataProvider?.data as Data?)
    func faint(_ x: Int, _ y: Int) -> UInt8 { pixels[y * faded.bytesPerRow + x * 4 + 3] }
    #expect(faint(100, 0) < 20 && faint(100, 60) == 255 && faint(100, 8) > faint(100, 2))
    #expect(
      IslandBackdrop.mask(size: .zero, shape: .zero, corner: 0, flatTop: false, scale: 2) == nil)
  }

  /// 提示照旧从刘海长出来（盖住耳朵），收起后还是耳朵；那一张同样
  @Test func noticesAndBoardReturnToWings() {
    let island = Island(showing: nil, geometry: notch, activities: [activity("录屏", .record)])
    island.show("已复制")
    #expect(island.content?.title == "已复制" && island.isShowingWings)
    island.dismiss()
    #expect(island.content == nil && island.isShowingWings)
    island.toggleBoard()
    #expect(island.isBoardOpen)
    island.toggleBoard()
    #expect(!island.isBoardOpen && island.isShowingWings)
  }
}

/// 耳朵上那一项多久推一次（设置焕新 B6）：倒数 10 分钟以上就在换字的那一刻推，最后 10 分钟和正计时每秒，锁着不推
@MainActor
struct WingScheduleTests {
  @Test func pushesWhenTheWingTextChanges() {
    let end = Date(timeIntervalSinceReferenceDate: 100_000)
    func next(_ remaining: Double) -> Double {
      end.timeIntervalSince(WingSchedule.after(end.addingTimeInterval(-remaining), end: end))
    }
    // 还剩 25 分：下一次在还剩 24 分整的那一刻（耳朵从「25分」换成「24分」）
    #expect(next(1500) == 1440)
    #expect(next(1440) == 1380)
    #expect(next(1439.5) == 1380)
    // 过了 10 分钟那条线就走秒
    #expect(next(601) == 600)
    #expect(next(600) == 599)
    #expect(next(30) == 29)
    // 每次推的时刻上耳朵的字真的变了：推之前一刻和推的那一刻字不一样
    let now = end.addingTimeInterval(-1500)
    let pushed = WingSchedule.after(now, end: end)
    let before = Island.Activity.wingReading(
      .countdown(to: end), now: pushed.addingTimeInterval(-0.5))
    #expect(before != Island.Activity.wingReading(.countdown(to: end), now: pushed))
    // 正计时每秒
    let start = Date(timeIntervalSinceReferenceDate: 5)
    #expect(WingSchedule.after(start, end: nil) == start.addingTimeInterval(1))
  }

  @Test func pausedYieldsOnlyNow() {
    let start = Date(timeIntervalSinceReferenceDate: 0)
    let paused = Array(WingSchedule(end: nil, paused: true).entries(from: start, mode: .normal))
    #expect(paused == [start])
    let running = WingSchedule(end: nil, paused: false).entries(from: start, mode: .normal)
    #expect(Array(running.prefix(3)) == [start, start + 1, start + 2])
  }
}
