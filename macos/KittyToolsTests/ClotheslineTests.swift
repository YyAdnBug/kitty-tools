// 晾衣绳（第十族，2026-10-26 拍板）的单测：排法（从两边往中间、中间给刘海岛留着、屏幕窄时挂得少、
// 最多 8 张）、绳子的下垂、卡片宽、菜单栏那一条、该不该滑下来 / 收起、面板的位置和坐标换算——这些是
// ClotheslineLayout 里的纯函数；第三轮体检另加：窄屏上卡片按下标配对、物理按时间走、挂之前等历史记好、
// 只让截图遮罩挡住、历史里删掉的跟着取下（Clothesline 本身，不建面板）；2026-12-14 加要停住、岛的耳朵归岛，12-17 热区改成刘海左边 / 右边。
// 不碰用户的偏好（读偏好的那一条用临时域）。

import AppKit
import Carbon.HIToolbox
import Testing

@testable import KittyTools

struct ClotheslineTests {
  /// 一张 4:3 的图
  private let photo = CGSize(width: 1600, height: 1200)

  /// 排法（拍板 C2）：第 1 张最左、第 2 张最右、第 3 张挨着第 1 张……中间那一段谁都不占
  @Test func cardsHangFromBothEndsAndLeaveTheMiddleAlone() {
    let width: CGFloat = 1512
    let gap = ClotheslineLayout.gap(notch: nil)
    let plan = ClotheslineLayout.plan(Array(repeating: photo, count: 4), width: width, gap: gap)
    #expect(plan.cards.count == 4)
    // 一、三在左边（从左往右），二、四在右边（从右往左）
    #expect(plan.cards[0].minX == ClotheslineLayout.sideInset)
    #expect(plan.cards[2].minX > plan.cards[0].minX)
    #expect(plan.cards[1].maxX == width - ClotheslineLayout.sideInset)
    #expect(plan.cards[3].maxX < plan.cards[1].maxX)
    // 中间那一段（刘海岛的位置）空着
    let hole = CGRect(
      x: (width - gap) / 2, y: 0, width: gap, height: ClotheslineLayout.panelHeight(width: width))
    #expect(plan.cards.allSatisfy { !$0.intersects(hole) })
    // 绳子两段也在中间断开，两端顶着屏幕两边
    #expect(plan.ropes.count == 2)
    #expect(plan.ropes[0].from.x == 0 && plan.ropes[1].to.x == width)
    // 四个端点都钉在面板上沿以上：看不见（2026-10-26 用户要求）
    #expect(plan.ropes.allSatisfy { $0.from.y < 0 && $0.to.y < 0 })
    #expect(plan.ropes[1].from.x - plan.ropes[0].to.x == gap)
  }

  /// 刘海屏：中间让出来的那一段至少比刘海宽（两边各 12）
  @Test func gapClearsTheNotch() {
    #expect(ClotheslineLayout.gap(notch: nil) == ClotheslineLayout.minimumGap)
    let notch = CGRect(x: 600, y: 900, width: 260, height: 38)
    #expect(ClotheslineLayout.gap(notch: notch) == 284)
  }

  /// 最多 8 张；屏幕窄时按宽度减（拍板 B3），挂不下的不出现在排好的样子里
  @Test func capacityFollowsTheScreenWidth() {
    let gap = ClotheslineLayout.gap(notch: nil)
    let twelve = Array(repeating: photo, count: 12)
    #expect(
      ClotheslineLayout.fits(twelve, width: 3008, gap: gap) == ClotheslineLayout.maxCards)
    let narrow = ClotheslineLayout.fits(twelve, width: 1280, gap: gap)
    #expect(narrow > 0 && narrow < ClotheslineLayout.maxCards)
    // 太窄了（整块屏比中间那一段还小）：一张都挂不上，也不崩
    #expect(ClotheslineLayout.plan(twelve, width: 200, gap: gap).cards.isEmpty)
  }

  /// 长截图这种细长的也只占一张卡片的宽（夹在 cardWidths 里），不会把绳子占满
  @Test func cardWidthFollowsTheImageButIsClamped() {
    #expect(ClotheslineLayout.width(of: photo) == (ClotheslineLayout.cardHeight * 4 / 3).rounded())
    #expect(
      ClotheslineLayout.width(of: CGSize(width: 1200, height: 9000))
        == ClotheslineLayout.cardWidths.lowerBound)
    #expect(
      ClotheslineLayout.width(of: CGSize(width: 5000, height: 300))
        == ClotheslineLayout.cardWidths.upperBound)
    #expect(ClotheslineLayout.width(of: .zero) == ClotheslineLayout.cardHeight)
    // 最窄的那张（长截图）悬停时右上角也放得下图钉和 ✕ 两个圆钮
    let buttons =
      2 * (ClotheslineLayout.closeSide + ClotheslineLayout.closeInset) + ClotheslineLayout.buttonGap
    #expect(ClotheslineLayout.cardWidths.lowerBound >= buttons)
  }

  /// 绳子两端固定、中间垂 restSag（绳长比跨度多出来的那一截摊成抛物线）
  @Test func ropeSagsInTheMiddle() {
    #expect(ClotheslineLayout.drop(x: 0, from: 0, to: 600) == 0)
    #expect(ClotheslineLayout.drop(x: 600, from: 0, to: 600) == 0)
    #expect(
      ClotheslineLayout.drop(x: 300, from: 0, to: 600) == ClotheslineLayout.restSag(span: 600))
    // 跨度越大垂得越深；面板高得装得下它
    #expect(ClotheslineLayout.restSag(span: 1200) > ClotheslineLayout.restSag(span: 600))
    #expect(
      ClotheslineLayout.panelHeight(width: 1512)
        > ClotheslineLayout.restSag(span: (1512 - ClotheslineLayout.minimumGap) / 2)
        + ClotheslineLayout.cardHeight)
    // 卡片跟着绳子垂下来：靠中间那张比靠边那张低
    let plan = ClotheslineLayout.plan(
      Array(repeating: photo, count: 4), width: 1512, gap: ClotheslineLayout.gap(notch: nil))
    #expect(plan.cards[2].minY > plan.cards[0].minY)
  }

  // MARK: 动作（2026-12-09 重做：静止的绳子 + 几根弹簧，ClotheslineMotion）

  /// 跑到停为止，返回走了多少秒、过程中离静止角最远多少（弧度）、绳子在 x 处最深压下去多少
  private func run(
    _ motion: inout ClotheslineMotion, card id: UUID, ropeAt x: Double = 200, limit: Double = 6
  ) -> (seconds: Double, swing: Double, dip: Double) {
    var seconds = 0.0
    var swing = 0.0
    var dip = 0.0
    let tilt = motion.cards[id]?.tilt ?? 0
    while !motion.isAtRest, seconds < limit {
      motion.advance(by: 1.0 / 60)
      seconds += 1.0 / 60
      swing = max(swing, abs((motion.angle(of: id) ?? tilt) - tilt))
      dip = max(dip, motion.ropeOffset(at: x, segment: 0, span: 0...646))
    }
    return (seconds, swing, dip)
  }

  /// 接住：卡片从正着开始摆（和飞行卡片最后一帧对得上）、往左飞来就往左摆（顺时针为正），绳子被砸下去再弹回；
  /// 摆两三下、一秒多就停，停在自己那一点小歪上——静下来以后 isAtRest，调用方据此停表（Whisker §8）
  @Test func caughtCardSwingsThenRests() {
    var motion = ClotheslineMotion()
    let id = UUID()
    let tilt = 0.02
    motion.catchCard(
      id, at: 200, target: 200, tilt: tilt, velocity: CGVector(dx: -300, dy: 300), segment: 0)
    #expect(motion.angle(of: id) == 0)
    #expect(motion.ropeOffset(at: 200, segment: 0, span: 0...646) == 0)
    #expect(!motion.isAtRest)
    motion.advance(by: 0.05)
    #expect((motion.angle(of: id) ?? 0) > 0, "往左飞来的该往左摆（顺时针）")
    let (seconds, swing, dip) = run(&motion, card: id)
    #expect(motion.isAtRest)
    #expect(seconds > 1 && seconds < 3, "摆了 \(seconds) 秒")
    // 拍板第 4 批的验收：接住后至少摆 8°；最多是 swingMax（再加上自己那一点小歪：从正着起摆）
    #expect(
      swing >= 8 * .pi / 180 && swing <= ClotheslineMotion.swingMax + tilt + 0.002,
      "最大摆幅 \(swing)")
    #expect(dip > 5 && dip <= ClotheslineMotion.dip, "绳子最深压下去 \(dip)")
    #expect(abs((motion.angle(of: id) ?? 0) - tilt) < 0.001)
    #expect(abs(motion.ropeOffset(at: 200, segment: 0, span: 0...646)) < 0.05)
    // 往右飞来往右摆；没有横向速度（不是飞过来的）也照样摆一下，只是小一点（也不小于 8°）
    var right = ClotheslineMotion()
    right.catchCard(
      id, at: 200, target: 200, tilt: 0, velocity: CGVector(dx: 300, dy: 300), segment: 0)
    right.advance(by: 0.05)
    #expect((right.angle(of: id) ?? 0) < 0)
    // 拍板的「至少 8°」对每张都成立：自己那点小歪（连夹子偏带的垂，±maxTilt）朝哪边、横向速度有多大都一样
    let half = ClotheslineLayout.maxTilt
    for tilt in [-half, 0, half] {
      for dx in [-300.0, -60, 0, 60, 300] {
        var still = ClotheslineMotion()
        still.catchCard(
          id, at: 200, target: 200, tilt: tilt, velocity: CGVector(dx: dx, dy: 0), segment: 0)
        let swing = run(&still, card: id).swing
        #expect(swing >= 8 * .pi / 180, "小歪 \(tilt)、横向 \(dx) 只摆了 \(swing * 180 / .pi)°")
      }
    }
  }

  /// 绳子的包两端钉死、只动自己那一段；取下那儿往上弹（先是负的）再回来
  @Test func ropeBumpsStayOnTheirSegment() {
    var motion = ClotheslineMotion()
    motion.release(at: 300, segment: 0)
    motion.advance(by: 0.05)
    #expect(motion.ropeOffset(at: 300, segment: 0, span: 0...646) < 0)
    #expect(motion.ropeOffset(at: 0, segment: 0, span: 0...646) == 0)  // 两端不动
    #expect(motion.ropeOffset(at: 300, segment: 1, span: 866...1512) == 0)  // 另一段不动
    for _ in 0..<600 where !motion.isAtRest { motion.advance(by: 1.0 / 60) }
    #expect(motion.isAtRest && motion.bumps.isEmpty)
  }

  /// 滑下来：受重力越掉越快，掉到位那一下整根绳子往下一沉（中间沉得最多）、挂着的卡左右交替晃，然后都停
  @Test func fallingLineLandsWithAJolt() {
    var motion = ClotheslineMotion()
    let left = UUID()
    let right = UUID()
    motion.place(left, at: 100, tilt: 0)
    motion.place(right, at: 300, tilt: 0)
    #expect(motion.isAtRest)
    motion.startFalling(from: 220)
    #expect(motion.lifted == 220 && !motion.isAtRest)
    motion.advance(by: 0.1)
    let early = 220 - motion.lifted
    motion.advance(by: 0.1)
    #expect(220 - motion.lifted - early > early, "越掉越快")
    var landed = false
    var deepest = 0.0
    var swings: [Double] = [0, 0]
    for _ in 0..<600 where !motion.isAtRest {
      motion.advance(by: 1.0 / 60)
      landed = landed || motion.lifted == 0
      deepest = max(deepest, motion.ropeOffset(at: 323, segment: 0, span: 0...646))
      if swings[0] == 0, let a = motion.angle(of: left), abs(a) > 0.001 {
        swings = [a, motion.angle(of: right) ?? 0]
      }
    }
    #expect(landed && motion.isAtRest)
    #expect(deepest > 5 && deepest <= ClotheslineMotion.sink)
    #expect(swings[0] * swings[1] < 0, "两张往两边晃")
  }

  /// 换了位置（取下一张、别的补位）：沿绳子滑过去，被带着晃一点，停在新位置；isAtRest 之后 settle 不改什么
  @Test func cardsSlideToNewPlaces() {
    var motion = ClotheslineMotion()
    let id = UUID()
    motion.place(id, at: 300, tilt: 0)
    motion.place(id, at: 150, tilt: 0)
    #expect(motion.x(of: id) == 300)
    let (_, swing, _) = run(&motion, card: id)
    #expect(abs((motion.x(of: id) ?? 0) - 150) < 0.1)
    #expect(swing > 0.005 && swing <= ClotheslineMotion.swingLimit, "滑过去被带着晃 \(swing)")
    let rested = motion
    motion.settle()
    #expect(abs((motion.x(of: id) ?? 0) - (rested.x(of: id) ?? 0)) < 0.1)
    // 只留这几张
    motion.keep(only: [])
    #expect(motion.cards.isEmpty)
  }

  /// 按真过去的时间走：一帧 1/30 秒和两帧 1/60 秒走到差不多同一个地方（帧率掉了不会摆得慢）；
  /// 卡了很久一帧最多补 maxFrame
  @Test func motionFollowsTime() {
    let id = UUID()
    var slow = ClotheslineMotion()
    slow.catchCard(
      id, at: 200, target: 200, tilt: 0, velocity: CGVector(dx: -300, dy: 300), segment: 0)
    var fast = slow
    for _ in 0..<15 { slow.advance(by: 1.0 / 30) }
    for _ in 0..<30 { fast.advance(by: 1.0 / 60) }
    #expect(abs((slow.angle(of: id) ?? 0) - (fast.angle(of: id) ?? 0)) < 1e-6)
    var stuck = ClotheslineMotion()
    stuck.startFalling(from: 1000)
    stuck.advance(by: 5)
    #expect(stuck.lifted > 1000 - ClotheslineMotion.gravity * ClotheslineMotion.maxFrame)
  }

  /// 飞到晾衣绳上的那条弹道：正好落在终点、落到时往下有速度、先冲过终点 rise 点；起点在终点上面时一样先往上再落；
  /// 横向到终点时还在动（交给绳子起摆）
  @Test func tossLandsExactlyWhileMoving() {
    let toss = FlyCard.Toss(from: CGPoint(x: 700, y: 500), to: CGPoint(x: 200, y: 80))
    let end = toss.point(at: toss.duration)
    #expect(abs(end.x - 200) < 0.001 && abs(end.y - 80) < 0.001)
    #expect(toss.point(at: 0) == CGPoint(x: 700, y: 500))
    let arrival = toss.velocity(at: toss.duration)
    #expect(arrival.dy > 0, "落到时该往下走")
    #expect(arrival.dx < -100, "落到时横向还在往左走")
    let apex = -toss.launch / toss.gravity
    #expect(abs(toss.point(at: apex).y - (80 - FlyCard.Toss.rise)) < 0.001)
    let above = FlyCard.Toss(from: CGPoint(x: 100, y: 20), to: CGPoint(x: 300, y: 80))
    let top = above.point(at: -above.launch / above.gravity)
    #expect(abs(top.y - (20 - FlyCard.Toss.rise)) < 0.001)
    #expect(abs(above.point(at: above.duration).y - 80) < 0.001)
    #expect(above.velocity(at: above.duration).dy > 0)
  }

  /// 菜单栏那一条：量得到菜单栏就是它；菜单栏自动隐藏时 visible 顶到屏幕顶边，这时按菜单栏的高往下让
  /// （面板比菜单栏高一层，贴着顶边摆会把露出来的菜单栏盖住）
  @Test func triggerStripIsTheMenuBar() {
    let screen = CGRect(x: 0, y: 0, width: 1512, height: 982)
    let visible = CGRect(x: 0, y: 32, width: 1512, height: 912)
    let strip = ClotheslineLayout.strip(screen: screen, visible: visible, menuBar: 24)
    #expect(strip == CGRect(x: 0, y: 944, width: 1512, height: 38))
    #expect(ClotheslineLayout.top(screen: screen, visible: visible, menuBar: 24) == 944)
    // 自动隐藏：按菜单栏的高让出 24 点
    let hidden = ClotheslineLayout.strip(screen: screen, visible: screen, menuBar: 24)
    #expect(hidden == CGRect(x: 0, y: 958, width: 1512, height: 24))
  }

  /// 停在菜单栏那一段上才滑下来（2026-12-14 拍板 D1；2026-12-17 改成刘海左边 / 右边那一整段，默认左边）：
  /// 岛占着的那一块（刘海、挂着活动时的耳朵）不算；没有刘海的屏按正中分左右；不用悬停时哪儿都不算
  @Test func showsBesideTheNotchButNotOnTheIsland() {
    let strip = CGRect(x: 0, y: 944, width: 1512, height: 38)
    let notch = CGRect(x: 656, y: 944, width: 200, height: 38)
    let island = CGRect(x: 600, y: 944, width: 312, height: 38)  // 刘海加两只耳朵
    func shows(
      _ x: CGFloat, _ y: CGFloat = 960, reveal: Prefs.ClotheslineReveal = .left,
      bare: Bool = false
    )
      -> Bool
    {
      ClotheslineLayout.wantsShow(
        mouse: CGPoint(x: x, y: y), strip: strip, notch: bare ? nil : notch,
        island: bare ? nil : island, reveal: reveal)
    }
    #expect(
      ClotheslineLayout.zone(strip: strip, notch: notch, reveal: .left)
        == CGRect(x: 0, y: 944, width: 656, height: 38))
    #expect(
      ClotheslineLayout.zone(strip: strip, notch: notch, reveal: .right)
        == CGRect(x: 856, y: 944, width: 656, height: 38))
    // 左边：最左头到耳朵前面都出；耳朵、刘海、右边、菜单栏下面不出
    #expect(shows(5) && shows(300) && shows(590))
    #expect(!shows(620) && !shows(756) && !shows(900) && !shows(1400) && !shows(300, 900))
    // 右边：反过来
    #expect(shows(950, reveal: .right) && shows(1500, reveal: .right))
    #expect(!shows(300, reveal: .right) && !shows(880, reveal: .right))
    // 没有刘海、也没有活动的屏：按正中分
    #expect(shows(750, bare: true) && !shows(760, bare: true))
    #expect(shows(760, reveal: .right, bare: true))
    // 整条：两头都出，岛上照旧不出
    #expect(
      shows(100, reveal: .whole) && shows(1400, reveal: .whole) && !shows(756, reveal: .whole))
    // 不用悬停
    #expect(!shows(300, reveal: .off) && !shows(1400, reveal: .off))
    #expect(ClotheslineLayout.zone(strip: strip, notch: notch, reveal: .off) == nil)
  }

  /// 「停」是真的停住：离开始停的那一点 6 点以内算停着，挪远了重新计时（原来进来 0.3 秒还在就出，划过菜单栏也出）
  @Test func restingMeansStayingPut() {
    let anchor = CGPoint(x: 700, y: 970)
    #expect(ClotheslineLayout.isResting(at: anchor, since: anchor))
    #expect(ClotheslineLayout.isResting(at: CGPoint(x: 704, y: 974), since: anchor))
    #expect(!ClotheslineLayout.isResting(at: CGPoint(x: 707, y: 970), since: anchor))
  }

  /// 晾衣绳只在原处介绍一次（界面做减法 B2）；自己选过「截完图放哪」的不介绍
  @Test func hintShowsOnce() throws {
    for (chosen, expected) in [(false, true), (true, false)] {
      let suite = "kitty-test-\(UUID().uuidString)"
      let defaults = try #require(UserDefaults(suiteName: suite))
      defer { defaults.removePersistentDomain(forName: suite) }
      if chosen { defaults.set("corner", forKey: Prefs.screenshotPlacement) }
      #expect(Clothesline.takesHint(defaults, domain: suite) == expected)
      #expect(!Clothesline.takesHint(defaults, domain: suite))
    }
  }

  /// 两个偏好是导入、同步来的，不信：认不出来的按左半边、0.3 秒；停多久夹在 0.1–3 秒里
  @Test func revealPrefsFallBack() throws {
    let suite = "kitty-test-\(UUID().uuidString)"
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { defaults.removePersistentDomain(forName: suite) }
    #expect(Prefs.defaults[Prefs.clotheslineReveal] as? String == "left")
    #expect(Prefs.defaults[Prefs.clotheslineRevealDelay] as? Double == 0.3)
    #expect(Prefs.ClotheslineReveal.current(defaults) == .left)
    // 0.11.0 存的 middle 也认不得
    defaults.set("middle", forKey: Prefs.clotheslineReveal)
    #expect(Prefs.ClotheslineReveal.current(defaults) == .left)
    defaults.set("sideways", forKey: Prefs.clotheslineReveal)
    defaults.set(60.0, forKey: Prefs.clotheslineRevealDelay)
    #expect(Prefs.ClotheslineReveal.current(defaults) == .left)
    #expect(Prefs.clotheslineRevealDelay(defaults) == .seconds(3))
    defaults.set("off", forKey: Prefs.clotheslineReveal)
    defaults.set(0.6, forKey: Prefs.clotheslineRevealDelay)
    #expect(Prefs.ClotheslineReveal.current(defaults) == .off)
    #expect(Prefs.clotheslineRevealDelay(defaults) == .milliseconds(600))
  }

  /// 收不收：在面板上、还在菜单栏那一条上都算在这儿；离开满 0.4 秒才收
  @Test func keepsOpenNearTheRopeThenLingers() {
    let panel = CGRect(x: 0, y: 800, width: 1512, height: 140)
    let strip = CGRect(x: 0, y: 944, width: 1512, height: 38)
    #expect(ClotheslineLayout.keepsOpen(mouse: CGPoint(x: 10, y: 900), panel: panel, strip: strip))
    #expect(ClotheslineLayout.keepsOpen(mouse: CGPoint(x: 10, y: 960), panel: panel, strip: strip))
    // 面板和那一条之间没有缝（面板紧贴菜单栏下沿），底下远一点就算离开了
    #expect(!ClotheslineLayout.keepsOpen(mouse: CGPoint(x: 10, y: 700), panel: panel, strip: strip))
    // #expect 里不能调 mutating 的方法（宏展开后那份是不可变的），先算出来再看
    var linger = ClotheslineLayout.Linger()
    var hides = [
      linger.update(inside: true, now: 100), linger.update(inside: false, now: 100),
      linger.update(inside: false, now: 100.3), linger.update(inside: false, now: 100.4),
    ]
    #expect(hides == [false, false, false, true])
    // 回来了就重新算
    linger = ClotheslineLayout.Linger()
    hides = [
      linger.update(inside: false, now: 200), linger.update(inside: true, now: 200.5),
      linger.update(inside: false, now: 200.5), linger.update(inside: false, now: 200.8),
    ]
    #expect(hides == [false, false, false, false])
  }

  /// 右键菜单（拍板 C3 D2）：截图是常驻缩略图那一整套 + 改标注，末尾「取下」「从历史里删掉」各一节；
  /// 存过的才有「在访达中显示」；录制的那几条没有图，只有拷贝 / 共享… / 打开 / 在访达中显示，录屏另有转成 GIF / 压缩
  /// （第四轮体检 U1，同视频卡；压缩出来的那段没有「压缩」，录音没有这两样）和修剪…（第七轮体检 N5，原来是用 QuickTime Player 修剪）
  @Test func cardMenu() {
    let shot = ShotHistory.Item(
      id: UUID(), kind: .shot, createdAt: .now, pixelSize: CGSize(width: 800, height: 600),
      scale: 2)
    #expect(
      ClotheslineModel.menu(for: shot, screenshotOn: true) == [
        [.edit, .copy, .save, .share, .upload, .pin, .history], [.keep, .unpeg], [.forget],
      ])
    var saved = shot
    saved.savedPath = "/tmp/截图.png"
    // 固定着的那张是「取消固定」（第 3 批）
    #expect(
      ClotheslineModel.menu(for: shot, kept: true, screenshotOn: true)[1] == [.unkeep, .unpeg])
    #expect(
      ClotheslineModel.menu(for: saved, screenshotOn: true) == [
        [.edit, .copy, .save, .share, .upload, .pin, .reveal, .history], [.keep, .unpeg],
        [.forget],
      ])
    var video = shot
    video.kind = .video
    video.filePath = "/tmp/录屏.mp4"
    #expect(
      ClotheslineModel.menu(for: video, screenshotOn: true, transcribeOn: false) == [
        [.copy, .share, .gif, .compress, .open, .trim, .reveal, .history], [.keep, .unpeg],
        [.forget],
      ])
    var compressed = video
    compressed.filePath = "/tmp/录屏 压缩版 2.mp4"
    #expect(
      ClotheslineModel.menu(for: compressed, screenshotOn: true, transcribeOn: false) == [
        [.copy, .share, .gif, .open, .trim, .reveal, .history], [.keep, .unpeg], [.forget],
      ])
    var audio = video
    audio.kind = .audio
    audio.filePath = "/tmp/录音.m4a"
    #expect(
      ClotheslineModel.menu(for: audio, screenshotOn: true, transcribeOn: false) == [
        [.copy, .share, .open, .reveal, .history], [.keep, .unpeg], [.forget],
      ])
    // 添加了转文字插件：录屏、录音多「转文字」，排在转成 GIF / 压缩后面（2026-12-03）
    #expect(
      ClotheslineModel.menu(for: video, screenshotOn: true, transcribeOn: true) == [
        [.copy, .share, .gif, .compress, .transcribe, .open, .trim, .reveal, .history],
        [.keep, .unpeg],
        [.forget],
      ])
    #expect(
      ClotheslineModel.menu(for: audio, screenshotOn: true, transcribeOn: true) == [
        [.copy, .share, .transcribe, .open, .reveal, .history], [.keep, .unpeg], [.forget],
      ])
    #expect(ShotHistory.canTranscribe(audio, pluginOn: true))
    #expect(!ShotHistory.canTranscribe(audio, pluginOn: false))
    var gif = video
    gif.kind = .gif
    #expect(!ShotHistory.canTranscribe(gif, pluginOn: true))
    // 名字、符号和视频卡同一份
    #expect(VideoJob.gif.title == "转成 GIF" && VideoJob.compress.title == "压缩")
    #expect(VideoJob.gif.symbol == ShelfCard.gifSymbol)
    #expect(VideoJob.compress.symbol == ShelfCard.compressSymbol)
    // 名字：同一个动作全 App 一个叫法
    #expect(
      ClotheslineModel.menu(for: shot, screenshotOn: true).flatMap { $0 }.map(\.title) == [
        "改标注", "拷贝", "存储", "共享…", "上传并拷贝链接", "钉图", "在历史里看", "固定", "取下",
        "从历史里删掉",
      ])
  }

  /// 旧的「留不留常驻缩略图」升成「截完图放哪」三选一（拍板 B1）：关过它的人是「都不要」，
  /// 没存过（= 开着）照常是角落的缩略图；新键已经有值就不动它
  @Test func placementUpgradesFromTheOldToggle() throws {
    let suite = TestDefaults.name("kitty-test")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    Prefs.migrate(defaults, domainName: suite)
    #expect(Prefs.ShotPlacement.current(defaults) == .corner)

    defaults.set(false, forKey: Prefs.screenshotShelfLegacy)
    Prefs.migrate(defaults, domainName: suite)
    #expect(Prefs.ShotPlacement.current(defaults) == Prefs.ShotPlacement.none)

    defaults.set(Prefs.ShotPlacement.clothesline.rawValue, forKey: Prefs.screenshotPlacement)
    Prefs.migrate(defaults, domainName: suite)
    #expect(Prefs.ShotPlacement.current(defaults) == .clothesline)
    // 认不出来的值按默认的角落
    defaults.set("什么", forKey: Prefs.screenshotPlacement)
    #expect(Prefs.ShotPlacement.current(defaults) == .corner)
  }

  /// 「截完图放哪」选的不是晾衣绳：这根绳子整个不开，**之前挂着的那几张也取下**
  /// （2026-10-27 用户手测：换成「角落的缩略图」之后，鼠标停到菜单栏绳子照样滑下来）
  @MainActor @Test func ropeOffWhenShotsGoElsewhere() throws {
    let root = FileManager.default.temporaryDirectory.appending(
      path: "kitty-clothesline-\(UUID().uuidString)")
    defer { try? FileManager.default.removeItem(at: root) }
    let history = try ShotHistory(
      db: Database(path: ":memory:"), directory: root.appending(path: "shots"))
    let items = (0..<2).map {
      ShotHistory.Item(
        id: UUID(), kind: .shot, createdAt: Date.now.addingTimeInterval(Double($0)),
        pixelSize: CGSize(width: 800, height: 600), scale: 2)
    }
    history.seed(items)
    let rope = Clothesline(history: history)
    // 选的是角落的缩略图：起不来，挂着的当场取下
    rope.placement = { .corner }
    rope.model.setPegged(items.map(\.id))
    rope.start()
    #expect(rope.isEmpty, "换成别的落点之后，之前挂着的还在绳子上")
    #expect(history.items.count == 2, "取下不该动历史")
    // 「都不要」也一样
    rope.placement = { Prefs.ShotPlacement.none }
    rope.model.setPegged(items.map(\.id))
    rope.start()
    #expect(rope.isEmpty)
    // 换回晾衣绳：照常起，挂上去的留着
    rope.placement = { .clothesline }
    rope.model.setPegged([items[0].id])
    rope.start()
    #expect(!rope.isEmpty)
  }

  /// 绳子只是历史的一个视图（拍板 B2）：历史里删掉的跟着没，取下只去掉「挂着」这一笔、历史不动
  @MainActor @Test func pegsFollowTheHistory() throws {
    let root = FileManager.default.temporaryDirectory.appending(
      path: "kitty-clothesline-\(UUID().uuidString)")
    defer { try? FileManager.default.removeItem(at: root) }
    let history = try ShotHistory(
      db: Database(path: ":memory:"), directory: root.appending(path: "shots"))
    let items = (0..<3).map {
      ShotHistory.Item(
        id: UUID(), kind: .shot, createdAt: Date.now.addingTimeInterval(Double($0)),
        pixelSize: CGSize(width: 800, height: 600), scale: 2)
    }
    history.seed(items)
    let model = ClotheslineModel(history: history)
    model.setPegged(items.map(\.id))
    #expect(model.items.map(\.id) == items.map(\.id))
    history.remove([items[1].id])
    #expect(model.items.map(\.id) == [items[0].id, items[2].id])
    model.setPegged([items[0].id])
    #expect(!model.isEmpty && model.items.count == 1)
    // 历史里那条还在
    #expect(history.items.contains { $0.id == items[2].id })
  }

  /// 面板贴在菜单栏下沿、铺满这块屏；卡片的面板内坐标换成屏幕坐标
  @Test func panelSitsUnderTheMenuBar() {
    let screen = CGRect(x: 0, y: 0, width: 1512, height: 982)
    let visible = CGRect(x: 0, y: 32, width: 1512, height: 912)
    let top = ClotheslineLayout.top(screen: screen, visible: visible, menuBar: 24)
    let panel = CGRect(
      x: screen.minX, y: top - ClotheslineLayout.panelHeight(width: screen.width),
      width: screen.width, height: ClotheslineLayout.panelHeight(width: screen.width))
    #expect(panel.maxY == visible.maxY)  // 不盖菜单栏
    let card = CGRect(x: 16, y: 30, width: 123, height: 92)
    let onScreen = Clothesline.screenRect(card, in: panel)
    #expect(onScreen.minX == 16)
    #expect(onScreen.maxY == panel.maxY - 30)
    #expect(onScreen.size == card.size)
  }

  // MARK: 第三轮体检

  /// 窄屏上放不下的跳过、后面小一点的还挂得上：排法带回每张卡是第几张（B9：原来按先后硬配，卡片配错了图）
  @Test func planSkipsWhatDoesNotFitAndKeepsIndices() {
    let wide = CGSize(width: 5000, height: 300)  // 夹到最宽 180
    let thin = CGSize(width: 1200, height: 9000)  // 夹到最窄 64
    // 1000 宽、中间让 220：两边各剩 346，两张 180 各占一边之后第三张哪边都放不下，第四张细的还挂得上
    let plan = ClotheslineLayout.plan([wide, wide, wide, thin], width: 1000, gap: 220)
    #expect(plan.indices == [0, 1, 3])
    #expect(plan.cards.map(\.width) == [180, 180, 64])
    // 都放得下时就是 0、1、2……
    #expect(
      ClotheslineLayout.plan([photo, photo], width: 1512, gap: 220).indices == [0, 1])
  }

  /// 同上，到绳子上：每张卡挂的是它自己那条（宽度对得上），放不下的那张不画
  @MainActor @Test func narrowScreenHangsTheRightCards() throws {
    let root = FileManager.default.temporaryDirectory.appending(
      path: "kitty-clothesline-\(UUID().uuidString)")
    defer { try? FileManager.default.removeItem(at: root) }
    let history = try ShotHistory(
      db: Database(path: ":memory:"), directory: root.appending(path: "shots"))
    let sizes = [
      CGSize(width: 5000, height: 300), CGSize(width: 5000, height: 300),
      CGSize(width: 5000, height: 300), CGSize(width: 1200, height: 9000),
    ]
    let items = sizes.enumerated().map { index, size in
      ShotHistory.Item(
        id: UUID(), kind: .shot, createdAt: Date.now.addingTimeInterval(Double(index)),
        pixelSize: size, scale: 2)
    }
    history.seed(items)
    let line = Clothesline(history: history)
    line.reducesMotion = { true }
    line.model.setPegged(items.map(\.id))
    line.layout(width: 1000, gap: 220)
    #expect(line.model.hangs.map(\.id) == [items[0].id, items[1].id, items[3].id])
    #expect(line.model.hangs.last?.rect.width == 64)
  }

  /// 挂之前等历史记好（R4 R6）：落地时编号已经有了就当场挂；还没记好就等记完再挂；没记上（历史关着）不挂。
  /// 记好 = 拿到编号、缩略图也读进了缓存（warm）：交接那一帧卡片上就有图，不先露深色底
  @MainActor @Test func pegWaitsForTheHistory() async throws {
    let id = UUID()
    var pegged: [UUID] = []
    var log: [String] = []
    // 先记好、后落地：落地那一刻当场挂（和飞行卡片交接在同一刻）
    let ready = Task<UUID?, Never> { id }
    let early = Clothesline.pegWhenRecorded(
      ready, warm: { _ in log.append("warm") },
      peg: {
        log.append("peg")
        pegged.append($0)
      })
    _ = await ready.value
    for _ in 0..<5 { await Task.yield() }
    #expect(pegged.isEmpty)  // 没落地不挂
    early()
    #expect(pegged == [id])
    #expect(log == ["warm", "peg"])
    // 缩略图还在读时落地：读完才挂
    pegged = []
    let (warming, warmed) = AsyncStream<Void>.makeStream()
    let slowWarm = Clothesline.pegWhenRecorded(
      ready, warm: { _ in for await _ in warming {} }, peg: { pegged.append($0) })
    for _ in 0..<5 { await Task.yield() }
    slowWarm()
    #expect(pegged.isEmpty, "缩略图还没进缓存就挂上了")
    warmed.finish()
    for _ in 0..<20 where pegged.isEmpty { await Task.yield() }
    #expect(pegged == [id])
    // 先落地、后记好：记完才挂
    pegged = []
    let (stream, finish) = AsyncStream<Void>.makeStream()
    let slow = Task<UUID?, Never> {
      for await _ in stream {}
      return id
    }
    let late = Clothesline.pegWhenRecorded(slow) { pegged.append($0) }
    late()
    #expect(pegged.isEmpty)
    finish.finish()
    _ = await slow.value
    for _ in 0..<20 where pegged.isEmpty { await Task.yield() }
    #expect(pegged == [id])
    // 没记上：不挂
    pegged = []
    let none = Task<UUID?, Never> { nil }
    let never = Clothesline.pegWhenRecorded(none) { pegged.append($0) }
    _ = await none.value
    for _ in 0..<5 { await Task.yield() }
    never()
    #expect(pegged.isEmpty)
  }

  /// 只有截图框选的遮罩、长截图的面板真的在屏幕上时才让开（R4：不看「这次截图还没完」那个标记）。
  /// 两样都摆在屏外 (-20000, -20000)、只 orderFront：不遮屏、不抢键盘（同 ScreenshotTests 那条）
  @MainActor @Test func onlyCaptureWindowsCoverTheLine() throws {
    let screen = try #require(NSScreen.screens.first)
    let context = try #require(
      CGContext(
        data: nil, width: 4, height: 4, bitsPerComponent: 8, bytesPerRow: 0,
        space: CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
    let overlay = SelectionOverlay(
      shot: ScreenCapture.Shot(screen: screen, image: try #require(context.makeImage())),
      session: SelectionSession(mode: .capture))
    let scroll = ScrollCapturePanel(
      region: CGRect(x: 0, y: 0, width: 300, height: 300), screen: screen)
    // 长图标注的遮罩也算：开着时绳子盖上去，双击卡片会换掉遮罩、画了一半的标注不问就没了
    let annotate = AnnotatePanel(
      contentRect: NSRect(x: -20000, y: -20000, width: 40, height: 40),
      styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
    let other = NSWindow()
    for window in [overlay, scroll] as [NSWindow] {
      window.setFrame(NSRect(x: -20000, y: -20000, width: 40, height: 40), display: false)
    }
    defer {
      overlay.orderOut(nil)
      scroll.orderOut(nil)
      annotate.orderOut(nil)
    }
    #expect(!Clothesline.isCovered(by: [overlay, scroll, annotate, other]))  // 收着的不算
    annotate.orderFrontRegardless()
    #expect(Clothesline.isCovered(by: [other, annotate]))
    annotate.orderOut(nil)
    overlay.orderFrontRegardless()
    #expect(Clothesline.isCovered(by: [other, overlay]))
    overlay.orderOut(nil)
    scroll.orderFrontRegardless()
    #expect(Clothesline.isCovered(by: [other, scroll]))
    scroll.orderOut(nil)
    #expect(!Clothesline.isCovered(by: [overlay, scroll, other]))
  }

  /// 历史里删掉的跟着取下（R10）：编号不留在「挂着」里，删光了鼠标监听拆掉
  @MainActor @Test func deletedPegsComeDown() throws {
    let root = FileManager.default.temporaryDirectory.appending(
      path: "kitty-clothesline-\(UUID().uuidString)")
    defer { try? FileManager.default.removeItem(at: root) }
    let history = try ShotHistory(
      db: Database(path: ":memory:"), directory: root.appending(path: "shots"))
    let items = (0..<2).map {
      ShotHistory.Item(
        id: UUID(), kind: .shot, createdAt: Date.now.addingTimeInterval(Double($0)),
        pixelSize: CGSize(width: 800, height: 600), scale: 2)
    }
    history.seed(items)
    let line = Clothesline(history: history)
    line.placement = { .clothesline }  // start() 要看「截完图放哪」
    history.onRemoved = { line.forget($0) }  // 同 AppDelegate 的接法
    line.model.setPegged(items.map(\.id))
    line.start()
    defer { line.stop() }
    #expect(line.isWatchingMouse)
    history.remove([items[0].id])
    #expect(line.model.pegged == [items[1].id])
    #expect(line.isWatchingMouse)
    history.remove([items[1].id])
    #expect(line.model.pegged.isEmpty)
    #expect(!line.isWatchingMouse, "挂着的全删光了，鼠标监听还装着")
  }

  /// 挂着的、固定的跨重启（2026-12-11 用户「全部保留」）：记在偏好里，新起的一根（同重新打开 App）挂回去——先后、
  /// 固定照旧，历史里已经没有的不挂；「截完图放哪」换成别的就取下、记着的清掉，换回来是空的
  @MainActor @Test func pegsSurviveRestarts() throws {
    let root = FileManager.default.temporaryDirectory.appending(
      path: "kitty-clothesline-\(UUID().uuidString)")
    let suite = TestDefaults.name("kitty-test")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer {
      try? FileManager.default.removeItem(at: root)
      TestDefaults.remove(suite)
    }
    let history = try ShotHistory(
      db: Database(path: ":memory:"), directory: root.appending(path: "shots"))
    let items = (0..<3).map {
      ShotHistory.Item(
        id: UUID(), kind: .shot, createdAt: Date.now.addingTimeInterval(Double($0)),
        pixelSize: photo, scale: 2)
    }
    history.seed(items)
    let line = Clothesline(history: history)
    line.placement = { .clothesline }
    line.memory = defaults
    line.start()
    defer { line.stop() }
    line.model.setPegged(items.map(\.id))
    line.model.setKept(items[2].id, true)
    // 退出不走 stop；关着的这段时间历史里第一张被清掉了（按天数 / 总量）
    history.remove([items[0].id])
    let again = Clothesline(history: history)
    again.placement = { .clothesline }
    again.memory = defaults
    again.start()
    defer { again.stop() }
    #expect(again.model.pegged == [items[1].id, items[2].id])
    #expect(again.model.kept == [items[2].id])
    #expect(again.isWatchingMouse)
    again.placement = { .corner }
    again.start()
    #expect(again.model.pegged.isEmpty)
    again.placement = { .clothesline }
    again.start()
    #expect(again.model.pegged.isEmpty, "换成别的落点时记着的没清掉")
  }

  /// 「保留截图历史」关着时挂不上：没有落点、绳子不先滑下来等（记不下就没有编号），打开之后照常
  @MainActor @Test func noSlotWhileHistoryIsOff() throws {
    let screen = try #require(NSScreen.screens.first)
    let root = FileManager.default.temporaryDirectory.appending(
      path: "kitty-clothesline-\(UUID().uuidString)")
    defer { try? FileManager.default.removeItem(at: root) }
    let history = try ShotHistory(
      db: Database(path: ":memory:"), directory: root.appending(path: "shots"))
    let suite = TestDefaults.name("kitty-test")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    history.defaults = defaults
    let line = Clothesline(history: history)
    line.placement = { .clothesline }  // start() 要看「截完图放哪」
    line.isSuppressed = { true }  // prepare 不真的把面板摆到屏幕上
    line.start()
    defer { line.stop() }
    let photo = CGSize(width: 1600, height: 1200)
    defaults.set(false, forKey: Prefs.shotHistory)
    #expect(line.slot(for: photo, on: screen) == nil)
    #expect(!line.prepare(on: screen))
    defaults.set(true, forKey: Prefs.shotHistory)
    #expect(line.slot(for: photo, on: screen) != nil)
    #expect(line.prepare(on: screen))
  }
  /// 飞过来的那一张（2026-12-09）：落到时历史还没记好就先挂占位（飞过来的那张图），记好了 peg 换成历史里那条；
  /// 飞到之前就记好了的，落到时直接挂历史那条、不挂占位；落到之前 peg 不会把它先挂上去（会和飞行卡片叠在一起）
  @MainActor @Test func caughtCardWaitsForTheHistory() throws {
    let screen = try #require(NSScreen.screens.first)
    let root = FileManager.default.temporaryDirectory.appending(
      path: "kitty-clothesline-\(UUID().uuidString)")
    defer { try? FileManager.default.removeItem(at: root) }
    let history = try ShotHistory(
      db: Database(path: ":memory:"), directory: root.appending(path: "shots"))
    let line = Clothesline(history: history)
    line.placement = { .clothesline }
    line.isSuppressed = { true }  // 不真的把面板摆到屏幕上
    line.start()
    defer { line.stop() }
    let context = try #require(
      CGContext(
        data: nil, width: 4, height: 3, bitsPerComponent: 8, bytesPerRow: 0,
        space: CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
    let image = try #require(context.makeImage())
    let pixels = CGSize(width: 800, height: 600)
    func item(_ id: UUID) -> ShotHistory.Item {
      ShotHistory.Item(id: id, kind: .shot, createdAt: .now, pixelSize: pixels, scale: 2)
    }

    let late = UUID()
    let first = line.expect(late, pixels: pixels, on: screen)
    first.onCatch(image, .zero, CGVector(dx: -300, dy: -200), FlyCard.Landing())
    #expect(line.model.pegged == [late])
    #expect(line.model.provided[late] != nil, "历史还没记好，该先挂占位")
    #expect(!line.isEmpty)
    history.seed([item(late)])
    line.peg(late, on: screen)
    #expect(line.model.pegged == [late])
    #expect(line.model.provided[late] == nil, "历史记好了，占位该换掉")

    let early = UUID()
    let second = line.expect(early, pixels: pixels, on: screen)
    history.seed([item(late), item(early)])
    line.peg(early, on: screen)
    #expect(!line.model.pegged.contains(early), "还在路上就挂上去了")
    second.onCatch(image, .zero, .zero, FlyCard.Landing())
    #expect(line.model.pegged == [late, early])
    #expect(line.model.provided[early] == nil)
  }
  /// 取下一张，别的卡不换边（评审：原来按第几张单双定左右，取下第一张后面的全换边、横穿整块屏）；
  /// 没定过的新卡挂到张数少的那一边——都没取下过时就是一左一右
  @Test func sidesStayPutWhenACardLeaves() {
    let gap = ClotheslineLayout.gap(notch: nil)
    let first = ClotheslineLayout.plan(Array(repeating: photo, count: 3), width: 1512, gap: gap)
    #expect(first.sides == [0, 1, 0])
    // 第一张取下：剩下的照原来那一边排（右边那张还在右边、左边那张往外挪到最左）
    let after = ClotheslineLayout.plan(
      Array(repeating: photo, count: 2), width: 1512, gap: gap, sides: [1, 0])
    #expect(after.sides == [1, 0])
    #expect(after.cards[0].maxX == 1512 - ClotheslineLayout.sideInset)
    #expect(after.cards[1].minX == ClotheslineLayout.sideInset)
    // 再挂一张新的（没定边）：挂到张数少的那一边，一样多挂左边
    let next = ClotheslineLayout.plan(
      Array(repeating: photo, count: 3), width: 1512, gap: gap, sides: [1, 0, nil])
    #expect(next.sides == [1, 0, 0])
  }

  /// 同上，到绳子上：取下一张之后再排，每张还在原来那一边
  @MainActor @Test func lineKeepsSidesAfterUnpeg() throws {
    let root = FileManager.default.temporaryDirectory.appending(
      path: "kitty-clothesline-\(UUID().uuidString)")
    defer { try? FileManager.default.removeItem(at: root) }
    let history = try ShotHistory(
      db: Database(path: ":memory:"), directory: root.appending(path: "shots"))
    let items = (0..<3).map {
      ShotHistory.Item(
        id: UUID(), kind: .shot, createdAt: Date.now.addingTimeInterval(Double($0)),
        pixelSize: photo, scale: 2)
    }
    history.seed(items)
    let line = Clothesline(history: history)
    line.reducesMotion = { true }
    line.model.setPegged(items.map(\.id))
    line.layout(width: 1512, gap: 220)
    let before = Dictionary(
      uniqueKeysWithValues: line.model.hangs.map { ($0.id, $0.rect.midX < 756) })
    line.unpeg(items[0].id)
    line.layout(width: 1512, gap: 220)
    for hang in line.model.hangs {
      #expect(before[hang.id] == (hang.rect.midX < 756), "取下一张后有一张换了边")
    }
  }

  /// 飞着的那张占着位置：第二张的落点不和第一张重；飞着飞着不挂了（编码 / 存储失败）落到时不接；接住以后不挂了就取下
  @MainActor @Test func flightsReserveSlotsAndCanBeAbandoned() throws {
    let screen = try #require(NSScreen.screens.first)
    let root = FileManager.default.temporaryDirectory.appending(
      path: "kitty-clothesline-\(UUID().uuidString)")
    defer { try? FileManager.default.removeItem(at: root) }
    let history = try ShotHistory(
      db: Database(path: ":memory:"), directory: root.appending(path: "shots"))
    let suite = TestDefaults.name("kitty-test")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    defaults.set(true, forKey: Prefs.shotHistory)
    history.defaults = defaults
    let line = Clothesline(history: history)
    line.placement = { .clothesline }
    line.isSuppressed = { true }
    line.start()
    defer { line.stop() }
    let context = try #require(
      CGContext(
        data: nil, width: 4, height: 3, bitsPerComponent: 8, bytesPerRow: 0,
        space: CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
    let image = try #require(context.makeImage())

    let empty = try #require(line.slot(for: photo, on: screen))
    let first = UUID()
    let firstCatch = line.expect(first, pixels: photo, on: screen)
    let second = try #require(line.slot(for: photo, on: screen))
    #expect(second != empty, "第一张还在飞，第二张的落点不该是它那儿")
    // 不挂了：落到时不接
    line.abandon(first)
    firstCatch.onCatch(image, .zero, .zero, FlyCard.Landing())
    #expect(line.model.pegged.isEmpty)
    // 接住以后（占位挂着）不挂了：取下
    let late = UUID()
    let lateCatch = line.expect(late, pixels: photo, on: screen)
    lateCatch.onCatch(image, .zero, .zero, FlyCard.Landing())
    #expect(line.model.pegged == [late])
    line.abandon(late)
    #expect(line.model.pegged.isEmpty)
  }
  /// 晾衣绳多认的三个键（第 3 批）：空格看大图、⌫ / ⌦ 取下、⌘Z 挂回刚取下的；带了别的修饰键都不认
  @Test func lineKeys() {
    #expect(HoverKeyPanel.lineKey(key: " ", keyCode: kVK_Space, flags: []) == .preview)
    #expect(HoverKeyPanel.lineKey(key: "", keyCode: kVK_Delete, flags: []) == .takeDown)
    #expect(HoverKeyPanel.lineKey(key: "", keyCode: kVK_ForwardDelete, flags: []) == .takeDown)
    #expect(HoverKeyPanel.lineKey(key: "z", keyCode: kVK_ANSI_Z, flags: .command) == .undo)
    #expect(HoverKeyPanel.lineKey(key: "z", keyCode: kVK_ANSI_Z, flags: [.command, .shift]) == nil)
    #expect(HoverKeyPanel.lineKey(key: " ", keyCode: kVK_Space, flags: .command) == nil)
    #expect(HoverKeyPanel.lineKey(key: "c", keyCode: kVK_ANSI_C, flags: .command) == nil)
    // 常驻缩略图那一份不认这几个（它没有这几样）
    #expect(HoverKeyPanel.command(key: " ", keyCode: kVK_Space, flags: []) == nil)
  }

  /// 拖出去：拖出目录里那份许拷贝、移动（拖进文件夹就取下）、删除（拖到废纸篓就取下）；用户自己的文件只许拷贝。
  /// 空格看大图：按原图的点尺寸，放不下等比缩到可见区的八成，太小的不小于最小尺寸，摆在正中
  @Test func dragAndPreviewGeometry() {
    let disposable = ShotShelf.dragDirectory.appending(path: "截图.png")
    #expect(ClotheslineLayout.dragOperations(for: disposable) == [.copy, .move, .delete])
    #expect(
      ClotheslineLayout.dragOperations(for: URL(filePath: "/Users/someone/Desktop/截图.png"))
        == .copy)
    let visible = CGRect(x: 0, y: 0, width: 1512, height: 900)
    let big = ClotheslineLayout.previewFrame(
      pixels: CGSize(width: 6000, height: 3000), scale: 2, visible: visible)
    #expect(abs(big.width - 1512 * 0.8) < 0.5 && abs(big.height - big.width / 2) < 0.5)
    #expect(abs(big.midX - visible.midX) < 0.5 && abs(big.midY - visible.midY) < 0.5)
    let small = ClotheslineLayout.previewFrame(
      pixels: CGSize(width: 200, height: 100), scale: 2, visible: visible)
    #expect(small.size == ClotheslineLayout.previewMinimum)
  }

  /// 固定（第 3 批）：固定的排到最左、挤不掉；取下能 ⌘Z 挂回原来的位置
  @MainActor @Test func keptCardsStayAndTakeDownUndoes() throws {
    let root = FileManager.default.temporaryDirectory.appending(
      path: "kitty-clothesline-\(UUID().uuidString)")
    defer { try? FileManager.default.removeItem(at: root) }
    let history = try ShotHistory(
      db: Database(path: ":memory:"), directory: root.appending(path: "shots"))
    let items = (0..<3).map {
      ShotHistory.Item(
        id: UUID(), kind: .shot, createdAt: Date.now.addingTimeInterval(Double($0)),
        pixelSize: photo, scale: 2)
    }
    history.seed(items)
    let line = Clothesline(history: history)
    line.placement = { .clothesline }
    line.reducesMotion = { true }
    line.start()
    defer { line.stop() }
    line.model.setPegged(items.map(\.id))
    line.layout(width: 1512, gap: 220)
    // 固定第三张：排到最前、挂最左
    line.keep(items[2].id, true)
    line.layout(width: 1512, gap: 220)
    #expect(line.model.isKept(items[2].id))
    let first = try #require(line.model.hangs.first)
    // 横坐标按夹子的位置来回减，个别编号差一点浮点误差
    #expect(first.id == items[2].id && abs(first.rect.minX - ClotheslineLayout.sideInset) < 0.01)
    #expect(line.model.hangable.first?.id == items[2].id)
    // 取下第二张再 ⌘Z：回到原来的位置；没有能撤销的时候不吞那一下
    line.unpeg(items[1].id, undoable: true)
    #expect(!line.model.pegged.contains(items[1].id))
    #expect(line.undoTakeDown())
    #expect(line.model.pegged == items.map(\.id))
    #expect(!line.undoTakeDown())
    // 取下固定的那张再撤销：照旧固定
    line.unpeg(items[2].id, undoable: true)
    #expect(!line.model.isKept(items[2].id))
    #expect(line.undoTakeDown())
    #expect(line.model.isKept(items[2].id))
    // 取消固定：回到挂上的先后
    line.keep(items[2].id, false)
    #expect(line.model.hangable.map(\.id) == items.map(\.id))
    // 固定了两张（先 2 后 0），取下排在前面的那张再 ⌘Z：回到固定的里原来那个位置，不排到最后（评审 4）
    line.keep(items[2].id, true)
    line.keep(items[0].id, true)
    line.unpeg(items[2].id, undoable: true)
    #expect(line.undoTakeDown())
    #expect(line.model.kept == [items[2].id, items[0].id])
  }

  /// 挂满了固定的：新截图没有位置（nil = 当「都不要」，固定的一张都不挤掉）；固定的少到挂得下就又有了。
  /// keep 不让固定到这一步（要给新截图留一个位置）靠的就是它
  @MainActor @Test func fullOfKeptLeavesNoSlot() throws {
    let screen = try #require(NSScreen.screens.first)
    let root = FileManager.default.temporaryDirectory.appending(
      path: "kitty-clothesline-\(UUID().uuidString)")
    defer { try? FileManager.default.removeItem(at: root) }
    let history = try ShotHistory(
      db: Database(path: ":memory:"), directory: root.appending(path: "shots"))
    let suite = TestDefaults.name("kitty-test")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    defaults.set(true, forKey: Prefs.shotHistory)
    history.defaults = defaults
    // 比哪块屏都挂得下的多
    let items = (0..<20).map {
      ShotHistory.Item(
        id: UUID(), kind: .shot, createdAt: Date.now.addingTimeInterval(Double($0)),
        pixelSize: photo, scale: 2)
    }
    history.seed(items)
    let line = Clothesline(history: history)
    line.placement = { .clothesline }
    line.isSuppressed = { true }
    line.start()
    defer { line.stop() }
    line.model.setPegged(items.map(\.id))
    #expect(line.slot(for: photo, on: screen) != nil, "没固定的从最旧的起让位")
    for item in items { line.keep(item.id, true) }
    #expect(line.slot(for: photo, on: screen) == nil)
    // 固定的少到挂得下：没固定的又能让位
    for item in items.dropFirst(2) { line.keep(item.id, false) }
    #expect(line.slot(for: photo, on: screen) != nil)
  }
  /// 夹子按编号散开（2026-12-09 用户：「夹子都是居中的，能否随机一下」）：同一张每次一样、在 ±clipRange 里、
  /// 两边都有；夹子偏右的左边往下垂（逆时针，角度为负）；绳子穿过夹子的高度也散开；卡片挂在夹子那一点的绳子下面
  @Test func clipsScatterAndCardsHangUnderThem() throws {
    let ids = (0..<40).map { _ in UUID() }
    let clips = ids.map(ClotheslineLayout.clip(for:))
    #expect(ids.map(ClotheslineLayout.clip(for:)) == clips)
    #expect(clips.allSatisfy { abs($0) <= ClotheslineLayout.clipRange })
    #expect(clips.contains { $0 > 0.1 } && clips.contains { $0 < -0.1 })
    #expect(Set(clips.map { ($0 * 100).rounded() }).count > 10, "散得太少")
    for id in ids {
      let tilt = ClotheslineLayout.tilt(for: id)
      #expect(abs(tilt) <= ClotheslineLayout.maxTilt + 1e-9)
      // 偏得明显的，垂的方向跟着夹子（小歪最多 ±1°，压不过偏 0.12 以上带出来的垂）
      let clip = ClotheslineLayout.clip(for: id)
      if abs(clip) > 0.12 { #expect((tilt < 0) == (clip > 0)) }
    }
    // 绳子穿过夹子的高度也按编号散开（用户选「夹子上下错开，卡片跟着高低不一」）：在范围里、几张之间高低不一
    let hangs = ids.map(ClotheslineLayout.hang(for:))
    #expect(ids.map(ClotheslineLayout.hang(for:)) == hangs)
    let spread = ClotheslineLayout.hangSpread
    #expect(
      hangs.allSatisfy {
        $0 >= ClotheslineLayout.hangDrop + spread.lowerBound
          && $0 <= ClotheslineLayout.hangDrop + spread.upperBound
      })
    #expect((hangs.max() ?? 0) - (hangs.min() ?? 0) > 6, "高低差得太少")
    let plain = ClotheslineLayout.plan([photo], width: 1512, gap: 220)
    let clipped = ClotheslineLayout.plan([photo], width: 1512, gap: 220, clips: [0.2], hangs: [11])
    let card = try #require(plain.cards.first)
    let moved = try #require(clipped.cards.first)
    #expect(moved.minX == card.minX, "夹子挪了，卡片的位置不挪")
    let rope = try #require(plain.ropes.first)
    let under =
      ClotheslineLayout.ropeTop
      + ClotheslineLayout.drop(x: card.midX + 0.2 * card.width, from: rope.from.x, to: rope.to.x)
      + 11
    #expect(abs(moved.minY - under) < 0.001, "卡片挂在夹子那一点的绳子下面、按它自己的高低")
  }
}
