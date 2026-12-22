// 窗口切换器的设置（设置 › 程序坞预览 › 切换窗口 ›「外观与窗口」；2026-12-15 拍板页 https://claude.ai/artifact/CH6mvPSgZDrQa9mTbeXpFz
// 全部按推荐，对着 AltTab 的外观 / 控制 / 例外几页补齐）：每次打开切换器读一次偏好、之后都传值。键和注册的默认值在 Prefs
// （dockPreviewSwitcher*），都是设置、跟着导出走；没存过的、认不出的值按默认算（导入的文件、手改的偏好都可能带进怪值）。

import Foundation

nonisolated struct SwitcherOptions: Equatable, Sendable {
  /// 样式（第 2 批）：缩略图（默认）/ App 图标（一排大图标，选中那扇的标题写在下面；不截图）/ 标题列表（一列小图标 + 标题；不截图）
  enum Look: String, CaseIterable, Sendable {
    case thumbnails, icons, titles
  }

  /// 出现前等多久（毫秒）：快速按一下就松开时面板不闪出来
  static let delayChoices = [0, 100, 200]

  /// 缩略图多大：自动 = 窗口少放大、多了缩小（从大那一档起缩，最小到程序坞预览的下限）；小中大是定的，排不下才缩
  enum Size: String, CaseIterable, Sendable {
    case auto, small, medium, large

    /// 缩略图从多高起排（点）
    var height: CGFloat {
      switch self {
      case .small: 100
      case .medium: 140
      case .auto, .large: 200
      }
    }

    /// App 图标样式：图标多大（点；自动从大那一档起缩）
    var iconSide: CGFloat {
      switch self {
      case .small: 48
      case .medium: 64
      case .auto, .large: 96
      }
    }

    /// 标题列表：行首图标多大、一行多宽、字多大（自动同中）
    var titleIcon: CGFloat {
      switch self {
      case .small: 16
      case .auto, .medium: 20
      case .large: 28
      }
    }
    var rowWidth: CGFloat {
      switch self {
      case .small: 340
      case .auto, .medium: 420
      case .large: 540
      }
    }
    var titleFont: CGFloat {
      switch self {
      case .small: Style.FontSize.caption
      case .auto, .medium: Style.FontSize.body
      case .large: Style.FontSize.title
      }
    }
  }

  /// 松开修饰键后：切过去（默认）/ 面板一直开着，↩ 或点一张才切
  enum Release: String, CaseIterable, Sendable {
    case focus, stay
  }

  /// 面板出在哪块屏：鼠标所在的 / 前台窗口所在的 / 主屏
  enum Screen: String, CaseIterable, Sendable {
    case mouse, front, main
  }

  /// 最小化的和隐藏的（App 被 ⌘H）窗口：列出来、排在最后（默认）、不列
  enum Tucked: String, CaseIterable, Sendable {
    case show, last, hide
  }

  /// 排法：最近用过（默认）/ 按 App 分组（同一 App 的挨着，App 之间按最近用过）
  enum Order: String, CaseIterable, Sendable {
    case recent, app
  }

  var look = Look.thumbnails
  var size = Size.auto
  /// App 图标样式里同一个 App 合成一格（默认关）
  var merges = false
  /// 缩略图卡片下面写不写窗口标题（默认写）
  var showsTitles = true
  /// 卡片上的角标（已最小化、已隐藏、在别的桌面、没有窗口）显不显示（默认显示）
  var showsBadges = true
  /// 出现前等多久（毫秒，delayChoices 里的一档；默认 0）
  var delay = 0
  /// 预览所选窗口（第 3 批，默认关）：选中的那扇在原来的位置盖一层全尺寸的图
  var preview = false
  var release = Release.focus
  var screen = Screen.mouse
  /// 列不列别的桌面上的
  var otherSpaces = true
  /// 列不列别的屏幕上的（面板出在的那块之外）
  var otherScreens = true
  var tucked = Tucked.last
  /// 列不列没有窗口的 App（选中就打开它）
  var windowless = false
  var order = Order.recent
  /// 不列这些 App（bundle id）
  var excluded: Set<String> = []

  static var current: SwitcherOptions { SwitcherOptions(UserDefaults.standard) }

  init() {}

  init(_ defaults: UserDefaults) {
    func pick<T: RawRepresentable<String>>(_ key: String, _ fallback: T) -> T {
      defaults.string(forKey: key).flatMap(T.init(rawValue:)) ?? fallback
    }
    look = pick(Prefs.dockPreviewSwitcherLook, .thumbnails)
    size = pick(Prefs.dockPreviewSwitcherSize, .auto)
    merges = defaults.object(forKey: Prefs.dockPreviewSwitcherMerges) as? Bool ?? false
    showsTitles = defaults.object(forKey: Prefs.dockPreviewSwitcherTitles) as? Bool ?? true
    showsBadges = defaults.object(forKey: Prefs.dockPreviewSwitcherBadges) as? Bool ?? true
    let delay = defaults.object(forKey: Prefs.dockPreviewSwitcherDelay) as? Int ?? 0
    self.delay = Self.delayChoices.contains(delay) ? delay : 0
    preview = defaults.object(forKey: Prefs.dockPreviewSwitcherPreview) as? Bool ?? false
    release = pick(Prefs.dockPreviewSwitcherRelease, .focus)
    screen = pick(Prefs.dockPreviewSwitcherScreen, .mouse)
    tucked = pick(Prefs.dockPreviewSwitcherTucked, .last)
    order = pick(Prefs.dockPreviewSwitcherOrder, .recent)
    otherSpaces = defaults.object(forKey: Prefs.dockPreviewSwitcherSpaces) as? Bool ?? true
    otherScreens = defaults.object(forKey: Prefs.dockPreviewSwitcherScreens) as? Bool ?? true
    windowless = defaults.object(forKey: Prefs.dockPreviewSwitcherWindowless) as? Bool ?? false
    excluded = Set(defaults.stringArray(forKey: Prefs.dockPreviewSwitcherExcluded) ?? [])
  }
}
