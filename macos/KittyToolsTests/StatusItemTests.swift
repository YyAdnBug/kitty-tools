import AppKit
import SwiftUI
import Testing

@testable import KittyTools

/// 第 9 批：菜单栏图标可隐藏（M1）、可选彩色（M2；2026-12-08 删过单色，没发布，12-12 恢复、默认单色）；第四轮体检 U12①：只有真的
/// ⌃点才弹菜单。不建真的 StatusItem（会往菜单栏里插一个图标），只测偏好默认值、样式 → 图片、彩色图标的出图和启动器里的「退出」；
/// 不写用户的偏好
struct StatusItemTests {
  /// 默认显示、单色（只读注册域）；没存过、认不得的样式都回落单色。主界面的单色（homeIconStyle）不再注册
  @Test func prefsDefaultToVisibleTemplate() {
    Prefs.registerDefaults()
    let registered = UserDefaults.standard.volatileDomain(forName: UserDefaults.registrationDomain)
    #expect(registered[Prefs.statusItemVisible] as? Bool == true)
    #expect(registered[Prefs.statusItemStyle] as? String == "template")
    #expect(registered["homeIconStyle"] == nil)
    #expect(StatusItem.IconStyle(pref: nil) == .template)
    #expect(StatusItem.IconStyle(pref: "rainbow") == .template)
    #expect(StatusItem.IconStyle(pref: "color") == .color)
    #expect(StatusItem.IconStyle.allCases.map(\.title) == ["单色", "彩色"])
  }

  /// 单色是模板图（跟着菜单栏反色）；彩色不是模板、16 pt 正方形、@1x / @2x 两张；读屏名都是 Kitty Tools
  @Test func styleImages() throws {
    let template = StatusItem.IconStyle.template.image
    #expect(template.isTemplate && template.accessibilityDescription == "Kitty Tools")
    #expect(template.size == NSSize(width: 22, height: 16))
    let color = StatusItem.IconStyle.color.image
    #expect(color === StatusItem.colorIcon)
    #expect(!color.isTemplate && color.accessibilityDescription == "Kitty Tools")
    #expect(color.size == NSSize(width: 16, height: 16))
    // 资源目录给的是 NSCGImageRep，同一倍率不止一张（实测 16、16、32、32）：看有哪几种像素宽
    #expect(Set(color.representations.map(\.pixelsWide)) == [16, 32])
  }

  /// 右键菜单顶落在菜单栏下面（2026-12-21）：27.3 刘海屏上图标窗口 24 高、上下居中（数是本机辅助功能量的），
  /// 不能按图标下沿算；15–26 刘海屏图标铺满菜单栏、普通屏菜单栏 24 高时还是图标下沿往下 5；自动隐藏时靠安全区兜
  @Test func menuTopClearsTheMenuBar() {
    let top = StatusItem.menuTop(icon:screen:visible:safeTop:)
    let notch = NSRect(x: 0, y: 0, width: 1710, height: 1112)
    let visible = NSRect(x: 0, y: 86, width: 1710, height: 988)
    let icon27 = NSRect(x: 1258, y: 1081, width: 48, height: 24)
    #expect(top(icon27, notch, visible, 37.5) == 1069)
    #expect(top(icon27, notch, notch, 37.5) == 1069.5)
    let icon26 = NSRect(x: 1258, y: 1075, width: 48, height: 37)
    #expect(top(icon26, notch, visible, 37.5) == 1069)
    let plain = NSRect(x: 0, y: 0, width: 1920, height: 1080)
    let plainIcon = NSRect(x: 1600, y: 1056, width: 40, height: 24)
    #expect(top(plainIcon, plain, NSRect(x: 0, y: 0, width: 1920, height: 1056), 0) == 1051)
  }

  /// 菜单栏收纳的小箭头画在猫左边、同一张图里（2026-12-12 照 Ice）：单色时整张是模板图、彩色时不是；宽 = 箭头一格 + 间隔 + 猫
  @Test func arrowImageSitsLeftOfIcon() {
    for style in StatusItem.IconStyle.allCases {
      let image = StatusItem.arrowImage(icon: style.image, collapsed: true)
      #expect(image.isTemplate == (style == .template))
      #expect(
        image.size.width == StatusItem.arrowWidth + StatusItem.arrowGap + style.image.size.width)
      #expect(image.size.height >= style.image.size.height)
    }
  }

  /// 点在哪算小箭头：图居中摆在按钮里，箭头那一格（连左边的留白、再多半个间隔）算箭头，往右是猫
  @Test func arrowHitTest() {
    let bounds = NSRect(x: 0, y: 0, width: 46, height: 24)
    let width = StatusItem.arrowWidth + StatusItem.arrowGap + 22
    let left = bounds.midX - width / 2
    #expect(StatusItem.hitsArrow(x: 0, bounds: bounds, imageWidth: width))
    #expect(
      StatusItem.hitsArrow(x: left + StatusItem.arrowWidth, bounds: bounds, imageWidth: width))
    #expect(
      !StatusItem.hitsArrow(
        x: left + StatusItem.arrowWidth + StatusItem.arrowGap, bounds: bounds, imageWidth: width))
    #expect(!StatusItem.hitsArrow(x: bounds.maxX - 1, bounds: bounds, imageWidth: width))
  }

  /// 彩色小图（菜单栏 16 pt、设置侧栏「关于」那一行 20 pt）是平面 App 图标的主体：四角透明（画布留白没带进来），一圈边上
  /// 没有烘焙阴影的黑；左边中间是粉底，下半中间是奶油色卡片，上半中间是黑猫（不是 16 / 32 px 那两张手调简化版：那两张四周
  /// 还有留白）。读的是 brand-icons.swift 出的资源 ColorIcon16 / 20，不是 NSApp.applicationIconImage——26 起那张跟着系统的
  /// 图标风格（深色 / 着色 / 透明）变色，这里不该看这台机器的设置（2026-11-24 美化 V6）
  @Test func colorIconIsTheWholeAppIcon() throws {
    let about = try #require(NSImage(named: "ColorIcon20"))
    #expect(about.size == NSSize(width: 20, height: 20))
    for image in [StatusItem.colorIcon, about] {
      let rep = try #require(Self.bitmaps(image).max { $0.pixelsWide < $1.pixelsWide })
      let side = rep.pixelsWide
      #expect(side == Int(image.size.width) * 2 && rep.pixelsHigh == side)
      let pixel = { (x: Int, y: Int) in rep.colorAt(x: x, y: y)?.usingColorSpace(.sRGB) }
      let last = side - 1
      for (x, y) in [(0, 0), (last, 0), (0, last), (last, last)] {
        #expect((pixel(x, y)?.alphaComponent ?? 1) < 0.05, "角 \(x),\(y) / \(side)")
      }
      for index in 0..<side {
        for (x, y) in [(index, 0), (index, last), (0, index), (last, index)] {
          guard let color = pixel(x, y), color.alphaComponent > 0.1 else { continue }
          #expect(color.redComponent > 0.55, "边 \(x),\(y) / \(side)")
        }
      }
      // 下面的坐标按 32 px 那张定，40 px 的按比例换
      let at = { (x: Int, y: Int) in pixel(x * side / 32, y * side / 32) }
      let pink = try #require(at(1, 14))
      #expect(pink.redComponent > 0.85 && pink.greenComponent < 0.6 && pink.blueComponent < 0.7)
      let cream = try #require(at(16, 27))
      #expect(cream.redComponent > 0.9 && cream.greenComponent > 0.85 && cream.blueComponent > 0.8)
      let cat = try #require(at(16, 11))
      #expect(cat.redComponent < 0.35 && cat.greenComponent < 0.3)
    }
  }

  /// 图的各倍率位图：资源目录里的图不是 NSBitmapImageRep，经 TIFF 转一遍（各倍率按原像素出）
  private static func bitmaps(_ image: NSImage) -> [NSBitmapImageRep] {
    guard let tiff = image.tiffRepresentation else { return [] }
    return NSBitmapImageRep.imageReps(with: tiff).compactMap { $0 as? NSBitmapImageRep }
  }

  /// 什么时候弹菜单（U12①）：当前事件是鼠标事件时——右键、左键点并带 ⌃；读屏「按下」、键盘导航（当前事件是按键，
  /// 读屏的组合键带 ⌃）是左键的意思（开主界面）。当前事件不是鼠标事件（macOS 27 的菜单栏在进程外）时看此刻：
  /// 鼠标键按着、⌃ 也按着才算 ⌃点
  @Test func onlyRealControlClicksShowTheMenu() {
    func menu(
      _ type: NSEvent.EventType?, _ flags: NSEvent.ModifierFlags, pressed: Int = 0,
      held: NSEvent.ModifierFlags = []
    ) -> Bool {
      StatusItem.showsMenu(type: type, flags: flags, pressedButtons: pressed, held: held)
    }
    #expect(menu(.rightMouseUp, []))
    #expect(menu(.rightMouseDown, .control))
    #expect(menu(.leftMouseUp, .control))
    #expect(menu(.leftMouseDown, [.control, .option]))
    #expect(!menu(.leftMouseUp, []))
    // 鼠标事件以事件上的修饰键为准，不看此刻
    #expect(!menu(.leftMouseUp, [], pressed: 1, held: .control))
    // 读屏 / 键盘：鼠标键没按着，⌃ 按着也不算
    #expect(!menu(.keyDown, [.control, .option], held: [.control, .option]))
    #expect(!menu(nil, .control, held: .control))
    // 拿不到那一下点击：此刻鼠标键和 ⌃ 都按着才算
    #expect(menu(.appKitDefined, [], pressed: 1, held: .control))
    #expect(menu(nil, [], pressed: 1, held: [.control]))
    #expect(!menu(nil, [], pressed: 1, held: []))
    #expect(!menu(.systemDefined, [], pressed: 0, held: .control))
  }

  /// 启动器内置动作最后是「退出 Kitty Tools」（菜单栏图标隐藏时只剩这里能退出），符号 power、通用家族灰
  /// 「有新版本」的小圆点压在图标右上角、不出按钮：两种图标（22 × 16 剪影、16 × 16 彩色）、按钮翻不翻转都一样
  @Test func updateBadgeSitsOnIconCorner() {
    let bounds = NSRect(x: 0, y: 0, width: 24, height: 22)
    for icon in [NSSize(width: 22, height: 16), NSSize(width: 16, height: 16)] {
      let flipped = StatusItem.badgeFrame(icon: icon, in: bounds, flipped: true)
      let upright = StatusItem.badgeFrame(icon: icon, in: bounds, flipped: false)
      #expect(bounds.contains(flipped) && bounds.contains(upright))
      #expect(flipped.size == NSSize(width: 6, height: 6) && flipped.minX == upright.minX)
      #expect(flipped.midX > bounds.midX + icon.width / 2 - 6)
      // 上边：翻转坐标里 y 小，不翻转时 y 大
      #expect(flipped.midY < bounds.midY && upright.midY > bounds.midY)
      // 暂停角标（X13）在右下角：和圆点同一条竖线附近、不出按钮、和圆点不重叠
      let pause = StatusItem.pauseFrame(icon: icon, in: bounds, flipped: true)
      let pauseUp = StatusItem.pauseFrame(icon: icon, in: bounds, flipped: false)
      #expect(bounds.contains(pause) && bounds.contains(pauseUp))
      #expect(pause.midY > bounds.midY && pauseUp.midY < bounds.midY && !pause.intersects(flipped))
    }
  }

  @Test func launcherCanQuit() throws {
    let quit = try #require(LauncherItem.actions().last)
    #expect(quit.target == "quit" && quit.title == "退出 Kitty Tools" && quit.symbol == "power")
    #expect(MenuExtra.quit.color == Style.Family.general && MenuExtra.quit.section == nil)
    #expect(
      LauncherMatch.score("quit", item: quit) > 0 && LauncherMatch.score("tuichu", item: quit) > 0)
    #expect(
      LauncherItem.actions(.init(checksUpdates: true)).suffix(2).map(\.target) == [
        "updates", "quit",
      ])
    // 图标隐藏后搜「Kitty Tools」是想回设置：App 那一行要比「退出 Kitty Tools」「关于 Kitty Tools」排得靠前
    let app = AppCatalog.item(path: "/Applications/Kitty Tools.app")
    for query in ["kitty", "kitty tools", "Kitty Tools"] {
      #expect(
        LauncherMatch.score(query, item: app) > LauncherMatch.score(query, item: quit), "\(query)")
    }
  }

  /// 「退出 Kitty Tools」↩ 不确认、不记使用：同分时排在系统命令和 App 后面——「退出」「tuichu」先是要再按一次确认的
  /// 「全部退出」，「qu」「qui」先是标题更长的 QuickTime Player（假路径，只看名字）
  @Test func quitRanksLastOnTies() throws {
    let quit = try #require(LauncherItem.actions().last)
    let quickTime = AppCatalog.item(path: "/Applications/QuickTime Player.app")
    let items = [quit, quickTime] + SystemCommands.items
    let expected = [
      ("退出", "quitall"), ("tuichu", "quitall"), ("qu", quickTime.target), ("qui", quickTime.target),
    ]
    for (query, first) in expected {
      let ranked = LauncherMatch.rank(items, query: query) { _ in (0, 0) }
      #expect(ranked.first?.target == first, "\(query)")
      #expect(ranked.contains { $0.target == "quit" }, "\(query)")
    }
  }

  /// 设置侧栏搜「菜单栏」「状态栏」「图标」「隐藏」「彩色」「单色」都能到通用页
  @Test func sidebarSearchFindsMenuBarIcon() {
    for word in ["菜单栏", "状态栏", "图标", "隐藏", "彩色", "单色"] {
      #expect(SettingsPage.general.matches(word), "\(word)")
    }
  }

  /// 第五轮体检 A4④：高亮的那一行换成模板图（跟着字反白），离开换回家族色；后来换成别的图（状态屏的表情）的不动
  @Test func highlightedMenuIconTurnsTemplate() throws {
    let menu = NSMenu()
    let item = menu.addAction("截图", symbol: "camera", color: .systemPink) {}
    let colored = try #require(item.image)
    #expect(!colored.isTemplate)
    StatusItem.highlight(item, true)
    #expect(item.image?.isTemplate == true && item.image !== colored)
    StatusItem.highlight(item, true)  // 再来一次不变
    #expect(item.image?.isTemplate == true)
    StatusItem.highlight(item, false)
    #expect(item.image === colored)
    let emoji = menu.addAction("状态", symbol: "camera", color: .systemPink) {}
    let face = NSImage(size: NSSize(width: 16, height: 16))
    emoji.image = face
    StatusItem.highlight(emoji, true)
    #expect(emoji.image === face)
    // 重建菜单时清空（StatusItem.menuNeedsUpdate）：没记着的项不动
    StatusItem.menuImages = [:]
    StatusItem.highlight(item, true)
    #expect(item.image === colored)
  }

  /// 高亮停稳后（StatusItem.settle）：这一层只有高亮着的那一项是模板图；换了高亮，旧的那项换回去；没高亮（收起、停在分隔线上）全换回
  @Test func settledHighlightLeavesOneTemplate() throws {
    let menu = NSMenu()
    let shot = menu.addAction("截图", symbol: "camera", color: .systemPink) {}
    let clip = menu.addAction("剪贴板", symbol: "doc.on.clipboard", color: .systemBlue) {}
    let colored = try #require(shot.image)
    StatusItem.settle(menu, highlighted: shot)
    #expect(shot.image?.isTemplate == true && clip.image?.isTemplate == false)
    StatusItem.settle(menu, highlighted: clip)
    #expect(shot.image === colored && clip.image?.isTemplate == true)
    StatusItem.settle(menu, highlighted: nil)
    #expect(shot.image === colored && clip.image?.isTemplate == false)
  }
}
