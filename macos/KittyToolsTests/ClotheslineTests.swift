// 晾衣绳（第十族，2026-10-26 拍板）的单测：排法（从两边往中间、中间给刘海岛留着、屏幕窄时挂得少、
// 最多 8 张）、绳子的下垂、卡片宽、菜单栏那一条、该不该滑下来 / 收起、面板的位置和坐标换算——这些是
// ClotheslineLayout 里的纯函数；第三轮体检另加：窄屏上卡片按下标配对、物理按时间走、挂之前等历史记好、
// 只让截图遮罩挡住、历史里删掉的跟着取下（Clothesline 本身，不建面板）。不碰偏好。

import AppKit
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

  // MARK: 绳子的物理（2026-10-26 手测反馈：动画改成物理驱动）

  private func rope(span: CGFloat = 646) -> ClotheslineRope {
    ClotheslineRope(
      from: CGPoint(x: 0, y: ClotheslineLayout.ropeTop),
      to: CGPoint(x: span, y: ClotheslineLayout.ropeTop))
  }

  /// 两端钉死、中间垂下去；垂的深浅和 ClotheslineLayout.restSag 的估值对得上（面板就是照它留的地方）。
  /// 停下来之后 isAtRest 为真——调用方据此停表（Whisker §8：不能有常驻的循环动画）
  @Test func ropeSettlesIntoASag() {
    var rope = rope()
    rope.settle()
    #expect(rope.isAtRest)
    #expect(rope.point(0).y == ClotheslineLayout.ropeTop)
    #expect(abs(rope.point(ClotheslineRope.count - 1).y - ClotheslineLayout.ropeTop) < 0.001)
    for span in [CGFloat(400), 646, 900, 1292] {
      var measured = self.rope(span: span)
      measured.settle()
      let depth =
        (measured.nodes.map(\.y).max() ?? 0) - ClotheslineLayout.ropeTop
      let estimate = ClotheslineLayout.restSag(span: span)
      #expect(abs(depth - estimate) < estimate * 0.1, "跨度 \(span) 垂了 \(depth)，估的是 \(estimate)")
    }
    // 中间最低、两头最高
    #expect(rope.point(1).y < rope.point(ClotheslineRope.count / 2).y)
  }

  /// 挂上去那一下：挂点压低 6 点 + 多吃 2.2 倍重力，绳子动起来（不再是「停了」），波传开之后又停下来，
  /// 挂着的那一段比空着时低
  @Test func catchingACardShakesTheRopeThenStops() {
    var rope = rope()
    rope.settle()
    let node = ClotheslineRope.count / 2
    let empty = rope.point(node).y
    rope.setLoaded(node, true)
    rope.push(node, dy: ClotheslineLayout.catchDip)
    #expect(!rope.isAtRest)
    // 旁边的质点也被带着动（摇摆是绳子带的，不是卡片自己的动画）
    rope.step()
    #expect(rope.nodes[node - 3].speed > 0)
    rope.settle()
    #expect(rope.isAtRest)
    #expect(rope.point(node).y > empty)
  }

  /// 取下：给那个质点一个向上的释放脉冲，绳子回弹、过一会儿停下来，回到空着时的样子
  @Test func releaseReboundsThenStops() {
    var rope = rope()
    let node = ClotheslineRope.count / 2
    rope.setLoaded(node, true)
    rope.settle()
    let loaded = rope.point(node).y
    rope.setLoaded(node, false)
    rope.push(
      node, dx: ClotheslineLayout.releaseImpulse.dx, dy: ClotheslineLayout.releaseImpulse.dy)
    #expect(!rope.isAtRest)
    #expect(rope.point(node).y < loaded)  // 当场被弹上去
    rope.settle()
    #expect(rope.isAtRest)
    var empty = self.rope()
    empty.settle()
    #expect(abs(rope.point(node).y - empty.point(node).y) < 6)
  }

  /// 挂在哪个质点上按 x 找最近的；卡片的角度跟着两侧质点的连线走（中间平、两头翘），钉死的两端不动
  @Test func nodesAndAngles() {
    var rope = rope()
    rope.settle()
    #expect(rope.nearest(x: -100) == 0)
    #expect(rope.nearest(x: 1000) == ClotheslineRope.count - 1)
    let middle = ClotheslineRope.count / 2
    #expect(abs(rope.angle(at: middle)) < 0.02)
    #expect(rope.angle(at: 2) > 0.1)  // 左边往下走
    #expect(rope.angle(at: ClotheslineRope.count - 3) < -0.1)  // 右边往上走
    rope.push(0, dy: 50)
    rope.step()
    #expect(rope.point(0).y == ClotheslineLayout.ropeTop)  // 钉死的推不动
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

  /// 停在菜单栏那一条上才滑下来；刘海那一块不算（那是刘海岛的）
  @Test func showsOnTheMenuBarButNotOnTheNotch() {
    let strip = CGRect(x: 0, y: 944, width: 1512, height: 38)
    let notch = CGRect(x: 656, y: 944, width: 200, height: 38)
    #expect(
      ClotheslineLayout.wantsShow(mouse: CGPoint(x: 100, y: 960), strip: strip, notch: notch))
    #expect(
      !ClotheslineLayout.wantsShow(mouse: CGPoint(x: 756, y: 960), strip: strip, notch: notch))
    #expect(
      !ClotheslineLayout.wantsShow(mouse: CGPoint(x: 100, y: 900), strip: strip, notch: notch))
    // 没有刘海的屏：整条都算
    #expect(ClotheslineLayout.wantsShow(mouse: CGPoint(x: 756, y: 960), strip: strip, notch: nil))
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
        [.edit, .copy, .save, .share, .pin, .history], [.unpeg], [.forget],
      ])
    var saved = shot
    saved.savedPath = "/tmp/截图.png"
    #expect(
      ClotheslineModel.menu(for: saved, screenshotOn: true) == [
        [.edit, .copy, .save, .share, .pin, .reveal, .history], [.unpeg], [.forget],
      ])
    var video = shot
    video.kind = .video
    video.filePath = "/tmp/录屏.mp4"
    #expect(
      ClotheslineModel.menu(for: video, screenshotOn: true, transcribeOn: false) == [
        [.copy, .share, .gif, .compress, .open, .trim, .reveal, .history], [.unpeg], [.forget],
      ])
    var compressed = video
    compressed.filePath = "/tmp/录屏 压缩版 2.mp4"
    #expect(
      ClotheslineModel.menu(for: compressed, screenshotOn: true, transcribeOn: false) == [
        [.copy, .share, .gif, .open, .trim, .reveal, .history], [.unpeg], [.forget],
      ])
    var audio = video
    audio.kind = .audio
    audio.filePath = "/tmp/录音.m4a"
    #expect(
      ClotheslineModel.menu(for: audio, screenshotOn: true, transcribeOn: false) == [
        [.copy, .share, .open, .reveal, .history], [.unpeg], [.forget],
      ])
    // 添加了转文字插件：录屏、录音多「转文字」，排在转成 GIF / 压缩后面（2026-12-03）
    #expect(
      ClotheslineModel.menu(for: video, screenshotOn: true, transcribeOn: true) == [
        [.copy, .share, .gif, .compress, .transcribe, .open, .trim, .reveal, .history], [.unpeg],
        [.forget],
      ])
    #expect(
      ClotheslineModel.menu(for: audio, screenshotOn: true, transcribeOn: true) == [
        [.copy, .share, .transcribe, .open, .reveal, .history], [.unpeg], [.forget],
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
        "改标注", "拷贝", "存储", "共享…", "钉图", "在历史里看", "取下", "从历史里删掉",
      ])
  }

  /// 旧的「留不留常驻缩略图」升成「截完图放哪」三选一（拍板 B1）：关过它的人是「都不要」，
  /// 没存过（= 开着）照常是角落的缩略图；新键已经有值就不动它
  @Test func placementUpgradesFromTheOldToggle() throws {
    let suite = "kitty-test-\(UUID().uuidString)"
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { defaults.removePersistentDomain(forName: suite) }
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

  /// 物理按真过去的时间走（P2：原来一帧一步，掉到 30 Hz 时摆得慢一半）
  @Test func physicsStepsFollowTime() {
    var carry: TimeInterval = 0
    #expect(ClotheslineRope.steps(for: 1.0 / 60, carry: &carry) == 1)
    #expect(ClotheslineRope.steps(for: 1.0 / 30, carry: &carry) == 2)
    // 120 Hz：两帧走一步（零头攒着）
    #expect(ClotheslineRope.steps(for: 1.0 / 120, carry: &carry) == 0)
    #expect(ClotheslineRope.steps(for: 1.0 / 120, carry: &carry) == 1)
    // 卡了一秒：最多补 4 步，补不完的扔掉（下一帧照常一步）
    #expect(ClotheslineRope.steps(for: 1, carry: &carry) == ClotheslineRope.maxCatchUp)
    #expect(ClotheslineRope.steps(for: 1.0 / 60, carry: &carry) == 1)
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

  /// 「保留截图历史」关着时挂不上：没有落点、绳子不先滑下来等（记不下就没有编号），打开之后照常
  @MainActor @Test func noSlotWhileHistoryIsOff() throws {
    let screen = try #require(NSScreen.screens.first)
    let root = FileManager.default.temporaryDirectory.appending(
      path: "kitty-clothesline-\(UUID().uuidString)")
    defer { try? FileManager.default.removeItem(at: root) }
    let history = try ShotHistory(
      db: Database(path: ":memory:"), directory: root.appending(path: "shots"))
    let suite = "kitty-test-\(UUID().uuidString)"
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { defaults.removePersistentDomain(forName: suite) }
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
}
