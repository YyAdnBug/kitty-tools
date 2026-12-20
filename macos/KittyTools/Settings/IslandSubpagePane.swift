// 设置 › 刘海岛六个子页的行在右边演示窗格里怎么讲（IslandPane 的 extension；画面和外面那一页在 IslandPane.swift）：
// - 正在播放：刘海两边的耳朵（封面、跳动条）、换歌时垂下的歌名、展开的播放卡片（收藏、跳动条和进度条）、切到「音乐」时收起
// - 日程与月历：两边倒数的日程、开始的那一刻（照常 / 边框 / 全屏卡）、响一声和整点报时的喇叭、那一张里的月历（日子、今天的日程），
//   「选择日历」里的每一个日历
// - 音量与亮度：刘海两边那一条（细条、百分比）、停多久收回（停在行上循环演按一下音量键）；关着时是系统自己的音量提示
// - 专注模式、系统提示：停在行上循环演那件事发生、岛上冒出来的那一条（关着时那里一圈虚线）
// 快捷动作子页（一排里的每一个）在外面那一页的 point 里。

import SwiftUI

extension IslandPane {
  static func subpagePoint(_ item: SettingsItem?, detail: String?) -> PanePoint? {
    if calendar(detail) != nil {
      return PanePoint(
        title: "选择日历", spot: Spot.agenda, tag: "这个日历的日程",
        note: "关掉的日历，它的日程不列在月历旁边，也不在刘海上倒数。")
    }
    switch item {
    // MARK: 正在播放
    case .islandNowPlaying?:
      return PanePoint(
        spot: Spot.island, tag: "正在播放", note: "音乐、播客、浏览器里的视频都认，挂在刘海两边；点开能暂停、切歌、拖进度。")
    case .islandTrackPeek?:
      return PanePoint(
        spot: Spot.island, tag: "歌名", note: "换歌时从刘海垂下一小条歌名和艺人，约 2 秒收回。", beats: [1100, 2600])
    case .islandMediaColor?:
      return PanePoint(spot: Spot.bars, tag: "跳动条和进度条", note: "跟着每首歌封面的颜色，或者用强调色、一律白色。")
    case .islandMusicFavorite?:
      return PanePoint(spot: Spot.heart, tag: "收藏", note: "放「音乐」时播放卡片上一颗心，点了收藏这首。")
    case .islandHidesWhenActive?:
      return PanePoint(
        spot: Spot.island, tag: "正在播放", note: "切到正在放歌的那个 App 时刘海两边先收起，切走再出来。",
        beats: [1100, 2000])
    // MARK: 日程与月历
    case .islandNextEvent?:
      return PanePoint(
        spot: Spot.island, tag: "下一个日程", note: "开始前在刘海两边倒数，开始后再留 5 分钟；点开能加入会议。")
    case .islandNextEventLead?:
      return PanePoint(spot: Spot.island, tag: "倒数", note: "开会前这么多分钟，刘海两边开始倒数。")
    case .islandEventAlert?:
      return PanePoint(
        spot: Spot.alert, tag: "开始的那一刻", note: "照常是刘海上倒数；边框是屏幕四边亮一圈，全屏是每块屏一张卡，都能直接加入会议。")
    case .islandEventChime?:
      return PanePoint(spot: Spot.sound, tag: "响一声", note: "刘海上倒数的那个日程开始时响一声。")
    case .islandHourlyChime?:
      return PanePoint(spot: Spot.sound, tag: "整点", note: "每到整点响一声轻的；专注模式、开会、录屏录音时不响。")
    case .islandCalendar?:
      return PanePoint(spot: Spot.month, tag: "月历", note: "点刘海打开时，快捷动作下面多一块月历；点它打开「日历」。")
    case .islandCalendarDots?:
      return PanePoint(spot: Spot.grid, tag: "有日程的日子", note: "月历上有日程的那几天，数字下面一个小点。")
    case .islandCalendarColors?:
      return PanePoint(spot: Spot.agenda, tag: "日历的颜色", note: "日程前面的图标用它所在日历的颜色；关着一律用强调色。")
    case .islandShowDeclined?:
      return PanePoint(spot: Spot.agenda, tag: "已拒绝的日程", note: "拒绝了的、取消了的日程也倒数、也列在月历旁边。")
    // MARK: 音量与亮度
    case .islandKeyLevels?:
      return PanePoint(
        spot: Spot.island, tag: "音量", note: "按音量键、亮度键时显示在刘海两边，换掉系统自己的提示。")
    case .islandLevelStay?:
      let stay = UserDefaults.standard.object(forKey: Prefs.islandLevelStay) as? Double ?? 2.2
      return PanePoint(
        spot: Spot.island, tag: "停多久", note: "按完音量键、亮度键，刘海上那一条停多久收回。",
        beats: [700, Int(stay * 1000), 900, 50])
    case .islandLevelAccent?:
      return PanePoint(spot: Spot.rightWing, tag: "细条", note: "音量、亮度的细条用强调色；关着是白色。")
    case .islandLevelPercent?:
      return PanePoint(spot: Spot.rightWing, tag: "百分比", note: "细条旁边写现在是百分之几。")
    // MARK: 专注模式
    case .islandFocus?:
      return PanePoint(
        spot: Spot.island, tag: "专注模式", note: "打开、关掉专注模式时刘海两边说一声；勿扰、睡眠、工作和自己建的都认。",
        beats: [1000, 2200])
    case .islandFocusPinned?:
      return PanePoint(
        spot: Spot.island, tag: "一直挂着", note: "开着时一直挂在刘海两边；放歌、倒数时先让给它们。",
        beats: [1300, 2200])
    case .islandFocusSleepSound?:
      return PanePoint(
        spot: Spot.sound, tag: "响一声", note: "打开睡眠模式时响一声轻的；录屏、录音时不响。", beats: [900, 2200])
    case .islandFocusWaveform?:
      return PanePoint(
        spot: Spot.rightEar, tag: "模式的图标", note: "专注模式开着、正在放歌时，刘海右边画模式的图标，不画跳动条。")
    case .islandFocusQuiet?:
      return PanePoint(
        spot: Spot.island, tag: "接上电源时", note: "这时接上电源、电量低、耳机连上、断网都不弹；10% 和音量、亮度照常。",
        beats: [1300, 2200])
    // MARK: 系统提示
    case .islandNoticePower?:
      return PanePoint(
        spot: Spot.island, tag: "电源", note: "接上、拔掉电源时，刘海两边出几秒：一句话和现在的电量。",
        beats: [900, 2400])
    case .islandNoticeBattery?:
      return PanePoint(
        spot: Spot.island, tag: "电量低", note: "没接电源时，降到 20% 和 10% 各说一次。", beats: [900, 2400])
    case .islandNoticeHeadphones?:
      return PanePoint(
        spot: Spot.island, tag: "耳机", note: "蓝牙耳机、AirPods、USB 耳机连上时出一下，蓝牙耳机带电量。",
        beats: [900, 2400])
    case .islandNoticeNetwork?:
      return PanePoint(
        spot: Spot.island, tag: "网络", note: "断了或者好了 3 秒以上才说，醒来时闪一下不算。", beats: [900, 2400])
    case .islandNoticeLowPower?:
      return PanePoint(
        spot: Spot.island, tag: "低电量模式", note: "低电量模式打开、关掉时，刘海两边出几秒。", beats: [900, 2400])
    default:
      return nil
    }
  }
}
