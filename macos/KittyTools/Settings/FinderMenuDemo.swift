// 设置 › 访达右键页头下面的演示（2026-12-17「设置的演示」第 9 批，mac-whisker/settings.md「设置的演示」）。
// 左边一只鼠标（右键那一下右边那颗键亮强调色），右边一小块屏幕里一扇访达窗口，几段：
// - 访达右键（整个功能）：右键一个文件，旁边弹出菜单，我们那几项（彩色方块）一行行亮过去；
// - 压缩时跳过：右键文件夹 →「压缩为」，里面的几样飞进压缩包，名单里的（灰文件夹）停在半路、盖一个停用标；名单空着时全飞进去、字是灰的；
// - 「移动到」「复制到」的常用文件夹：「移动到 ▸」展开，子菜单一行一个名单里的文件夹，挑第一个，文件飞进去；名单空着时子菜单只有
//   「选择文件夹…」那一行、字是灰的；
// - 在 App 中打开：菜单里「在“X”中打开」（X 的图标），点了开出一扇带它图标的窗口；名单空着时字是灰的。
// 打开这一页先演一遍「访达右键」，停在哪一行演哪一段，改了名单演一遍。「高级…」里的三行是 ⓘ 弹出框里的小舞台（模板文件夹、
// ⌘X ⌘V、解压后移到废纸篓），在文件末尾。
// 一切是摆出来的：不读访达、不碰文件、不写偏好；两张名单由页面传进来（偏好里是字符串数组，@AppStorage 存不了），压缩时跳过读偏好。
// 舞台外框、小屏幕、指针和「停在哪一行」是几块演示共用的（Settings/DemoStage.swift）。

import SwiftUI

enum FinderMenuDemoScene: Hashable {
  /// 访达右键（整个功能）
  case overview
  /// 压缩时跳过
  case compressSkip
  /// 「移动到」「复制到」的常用文件夹
  case folders
  /// 在 App 中打开
  case openWith

  /// 介绍页一直轮着演的
  static let sample: [Self] = [.overview, .folders, .openWith]
}

typealias FinderMenuDemoFocus = DemoFocus<FinderMenuDemoScene>

/// 舞台此刻的样子
struct FinderMenuDemoFrame: Equatable {
  /// 0 指针停在文件上；1 右键、菜单弹出来；2 子菜单 / 东西排出来；3 做完了（飞进去、开出窗口）
  var beat = 0
  /// 菜单里亮的第几行
  var row: Int?
  /// 右键按着
  var pressed = false

  static func still(_ scene: FinderMenuDemoScene) -> Self {
    switch scene {
    case .overview: Self(beat: 1, row: 1)
    case .compressSkip, .folders, .openWith: Self(beat: 3)
    }
  }
}

struct FinderMenuDemo: View {
  /// 截图自检：摆一段的某一步（不演）
  let staged: (scene: FinderMenuDemoScene, frame: FinderMenuDemoFrame)?
  /// 「移动到」「复制到」的常用文件夹（~ 开头的写法）
  let folders: [String]
  /// 「在 App 中打开」列的、这台 Mac 上找得到的 App（bundle id）
  let apps: [String]
  @Environment(FinderMenuDemoFocus.self) private var focus: FinderMenuDemoFocus?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(\.appearsActive) private var appearsActive
  @AppStorage(Prefs.finderCompressSkip) private var skipText = ""
  @State private var shown: FinderMenuDemoScene
  @State private var frame: FinderMenuDemoFrame

  init(
    staged: (scene: FinderMenuDemoScene, frame: FinderMenuDemoFrame)? = nil, folders: [String],
    apps: [String]
  ) {
    self.staged = staged
    self.folders = folders
    self.apps = apps
    _shown = State(initialValue: staged?.scene ?? .overview)
    _frame = State(initialValue: staged?.frame ?? .still(.overview))
  }

  /// 名单里认得出的名字（写错的不算，同 Archives.skipNames）
  private var skipped: [String] { Archives.skipNames(skipText) }

  private var play: FinderMenuDemoFocus.Play {
    let values = [skipText, folders.joined(separator: "|"), apps.joined(separator: "|")]
    if let staged {
      return .init(
        scenes: [staged.scene], loops: false, token: nil, values: values, animates: false)
    }
    return focus?.now(rest: .overview, values: values, canAnimate: !reduceMotion && appearsActive)
      ?? .init(scenes: [.overview], loops: false, token: nil, values: values, animates: false)
  }

  var body: some View {
    DemoStage(caption: caption) {
      FinderDemoMouse(pressed: frame.pressed)
    } screen: {
      DemoDesk(window: 0) { size in screen(size) }
    }
    .task(id: play) {
      await FinderMenuDemoFocus.run(
        play, focus: focus,
        still: { scene in
          withTransaction(.instant) {
            shown = scene
            frame = staged?.frame ?? .still(scene)
          }
        },
        cycle: { scene in await cycle(scene) })
    }
  }

  // MARK: 一行字

  private var caption: Text {
    switch shown {
    case .overview:
      return .demoCaption(String(localized: "右键文件"), result: String(localized: "多出我们这几项"))
    case .compressSkip:
      guard let first = skipped.first else {
        return .demoCaption(String(localized: "压缩时跳过"), result: nil)
      }
      return .demoCaption(
        String(localized: "压缩文件夹"),
        result: skipped.count > 1
          ? String(localized: "不压「\(first)」等几项")
          : String(localized: "不压「\(first)」"))
    case .folders:
      guard let first = folders.first else {
        return .demoCaption(String(localized: "常用文件夹"), result: nil)
      }
      return .demoCaption(
        String(localized: "移动到 › \(Self.folderName(first))"), result: String(localized: "文件挪过去"))
    case .openWith:
      guard let first = apps.first else {
        return .demoCaption(String(localized: "在 App 中打开"), result: nil)
      }
      return .demoCaption(
        String(localized: "在“\(Self.appName(first))”中打开"),
        result: String(localized: "开在这个文件夹"))
    }
  }

  /// App 在访达里的名字（同菜单预览：访达显示的名字去掉 .app）
  static func appName(_ bundleID: String) -> String {
    guard let url = NSWorkspace.shared.urlForApplication(withBundleIdentifier: bundleID) else {
      return bundleID
    }
    let name = FileManager.default.displayName(atPath: url.path(percentEncoded: false))
    return name.hasSuffix(".app") ? String(name.dropLast(4)) : name
  }

  /// 文件夹在访达里的名字（同设置页那一行）
  static func folderName(_ path: String) -> String {
    FileManager.default.displayName(atPath: FileMoves.expand(path))
  }

  // MARK: 小屏幕

  /// 菜单里的一行：彩色方块（或 App 图标）+ 一条灰的「字」，有子菜单的行尾一个小 ›
  struct Row {
    var tint: Color?
    var icon: NSImage?
    var width: CGFloat
    var submenu = false
  }

  /// 我们那几项（颜色抄扩展的，同设置页的预览）；在 App 中打开那一段把第三行换成那个 App
  private var rows: [Row] {
    var rows = [
      Row(tint: FinderMenuItem.newFile.tint, width: 34, submenu: true),
      Row(tint: FinderMenuItem.copyPath.tint, width: 30),
      Row(tint: FinderMenuItem.transfer.tint, width: 26, submenu: true),
      Row(tint: FinderMenuItem.compress.tint, width: 30, submenu: true),
      Row(tint: FinderMenuItem.brandTint, width: 36, submenu: true),
    ]
    if shown == .openWith {
      rows[2] = Row(
        tint: FinderMenuItem.openWith.tint, icon: apps.first.flatMap { AppIcons.icon(for: $0) },
        width: 40)
    }
    return rows
  }

  /// 这一段要点的是菜单里第几行
  private var target: Int {
    switch shown {
    case .overview: 1
    case .compressSkip: 3
    case .folders, .openWith: 2
    }
  }

  private func screen(_ size: CGSize) -> some View {
    let window = CGRect(x: 12, y: 14, width: min(176, size.width * 0.5), height: size.height - 26)
    let file = CGPoint(x: window.minX + 64, y: window.midY + 4)
    // 菜单开着：右键之后那一拍，移动到那一段子菜单展开的那一拍也开着
    let menuOpen = frame.beat == 1 || (frame.beat == 2 && shown == .folders)
    return ZStack(alignment: .topLeading) {
      finderWindow(window)
      files(window, file: file)
      result(size, file: file)
      if menuOpen {
        menus(at: CGPoint(x: file.x + 12, y: 12))
          .transition(.opacity.combined(with: .scale(scale: 0.96, anchor: .topLeading)))
      }
      DemoPointer()
        .position(x: file.x + 6, y: file.y + 6)
        .opacity(frame.beat == 3 ? 0 : 1)
    }
    .frame(width: size.width, height: size.height, alignment: .topLeading)
    .animation(Style.Motion.pop.curve, value: frame.beat)
    .animation(Style.Motion.snap.curve, value: frame.row)
  }

  /// 一扇访达窗口：左边一条侧栏
  private func finderWindow(_ window: CGRect) -> some View {
    ZStack(alignment: .topLeading) {
      ThumbnailBlock(radius: 4)
      // 窗口在深色下也是浅的（ThumbnailBlock）：侧栏一律压一点黑
      Color.black.opacity(0.06)
        .frame(width: 32)
        .clipShape(.rect(topLeadingRadius: 4, bottomLeadingRadius: 4))
      VStack(alignment: .leading, spacing: 5) {
        ForEach(0..<4, id: \.self) { _ in
          Capsule().fill(Color.black.opacity(0.14)).frame(width: 18, height: 3)
        }
      }
      .padding(.leading, 7)
      .padding(.top, 9)
    }
    .frame(width: window.width, height: window.height)
    .position(x: window.midX, y: window.midY)
  }

  /// 窗口里右键的那一样：文件（访达右键）、文件夹（压缩、在 App 中打开）；移动到那一段的文件在 result 里画（要飞走）
  @ViewBuilder private func files(_ window: CGRect, file: CGPoint) -> some View {
    switch shown {
    case .overview:
      FinderDemoFile(color: Color(nsColor: .systemBlue)).position(file)
    case .compressSkip, .openWith:
      Image(systemName: "folder.fill")
        .font(.system(size: 22))
        .foregroundStyle(Color(nsColor: .systemBlue))
        .position(file)
    case .folders:
      EmptyView()
    }
    // 旁边摆着的一个文件
    if window.width > 150 {
      FinderDemoFile(color: Color(nsColor: .systemGreen)).position(x: file.x + 40, y: file.y)
    }
  }

  /// 右键菜单（移动到那一段第二拍另展开子菜单）
  private func menus(at origin: CGPoint) -> some View {
    let main = rows
    let showsSub = shown == .folders && frame.beat == 2
    return HStack(alignment: .top, spacing: 1) {
      FinderDemoMenu(rows: main, highlighted: frame.row)
      if showsSub {
        FinderDemoMenu(rows: folderRows, highlighted: folders.isEmpty ? nil : 0)
          .padding(.top, CGFloat(target) * FinderDemoMenu.rowHeight)
          .transition(.opacity)
      }
    }
    .offset(x: origin.x, y: origin.y)
  }

  /// 子菜单：名单里的文件夹各一行（最多四行），最后一行「选择文件夹…」（灰条、没有图标）
  private var folderRows: [Row] {
    folders.prefix(4).map { _ in Row(tint: Color(nsColor: .systemBlue), width: 28) }
      + [Row(width: 38)]
  }

  /// 做完了的样子：压缩包、文件夹、开出来的窗口
  @ViewBuilder private func result(_ size: CGSize, file: CGPoint) -> some View {
    let goal = CGPoint(x: size.width - 40, y: size.height / 2 + 4)
    switch shown {
    case .overview:
      EmptyView()
    case .compressSkip:
      compress(from: file, to: goal)
    case .folders:
      let moves = frame.beat == 3 && !folders.isEmpty
      Image(systemName: "folder.fill")
        .font(.system(size: 28))
        .foregroundStyle(Color(nsColor: .systemBlue))
        .scaleEffect(moves ? 1.08 : 1)
        .position(goal)
        .opacity(folders.isEmpty ? 0.35 : 1)
      // 右键的那个文件：挑了文件夹就飞过去、落在它上面
      FinderDemoFile(color: Color(nsColor: .systemBlue))
        .scaleEffect(moves ? 0.6 : 1)
        .position(moves ? CGPoint(x: goal.x, y: goal.y - 2) : file)
        .animation(Style.Motion.glide.curve, value: moves)
      if moves {
        Image(systemName: "checkmark.circle.fill")
          .font(.system(size: 12))
          .foregroundStyle(Style.brand)
          .background(Circle().fill(Color(nsColor: .controlBackgroundColor)).padding(1))
          .position(x: goal.x + 13, y: goal.y + 9)
          .transition(.scale.combined(with: .opacity))
      }
    case .openWith:
      if frame.beat == 3, let first = apps.first {
        appWindow(first)
          .position(x: size.width - 74, y: size.height / 2 + 6)
          .transition(.scale(scale: 0.9).combined(with: .opacity))
      }
    }
  }

  /// 压缩：文件夹里的三样排出来、飞进压缩包；名单里有的那一样（灰文件夹）停在半路、盖一个停用标
  private func compress(from start: CGPoint, to goal: CGPoint) -> some View {
    let skips = !skipped.isEmpty
    return ZStack(alignment: .topLeading) {
      KindTile(symbol: "doc.zipper", color: FinderMenuItem.compress.tint, size: 26)
        .scaleEffect(frame.beat == 3 ? 1.08 : 1)
        .position(goal)
      ForEach(0..<3, id: \.self) { index in
        let skippedOne = skips && index == 2
        // 排在窗口和压缩包中间；名单里的那一样飞到一半停住
        let middle = (start.x + goal.x) / 2
        let lined = CGPoint(x: middle - 6 + CGFloat(index) * 18, y: start.y - 10)
        let halfway = CGPoint(x: middle + 44, y: goal.y + 22)
        let at = frame.beat < 2 ? start : (frame.beat == 2 ? lined : (skippedOne ? halfway : goal))
        chip(index, skipped: skippedOne)
          .scaleEffect(frame.beat == 3 && !skippedOne ? 0.4 : 1)
          .opacity(frame.beat < 2 || (frame.beat == 3 && !skippedOne) ? 0 : 1)
          .position(at)
          .animation(Style.Motion.glide.curve.delay(Double(index) * 0.08), value: frame.beat)
      }
      if skips && frame.beat == 3 {
        Image(systemName: "nosign")
          .font(.system(size: 13, weight: .semibold))
          .foregroundStyle(Color(nsColor: .systemOrange))
          .background(Circle().fill(Color(nsColor: .controlBackgroundColor).opacity(0.85)))
          .position(x: (start.x + goal.x) / 2 + 54, y: goal.y + 13)
          .transition(.scale.combined(with: .opacity))
      }
    }
  }

  /// 文件夹里的一样：两个文件，第三个是名单里那种文件夹（灰）
  @ViewBuilder private func chip(_ index: Int, skipped: Bool) -> some View {
    if index == 2 {
      Image(systemName: "folder.fill")
        .font(.system(size: 14))
        .foregroundStyle(skipped ? Color.gray : Color(nsColor: .systemBlue))
        .opacity(skipped ? 0.7 : 1)
    } else {
      FinderDemoFile(
        color: index == 0 ? Color(nsColor: .systemBlue) : Color(nsColor: .systemGreen), small: true)
    }
  }

  /// 开出来的那扇窗口：标题栏左边那个 App 的图标，里面几条字
  private func appWindow(_ bundleID: String) -> some View {
    ZStack(alignment: .topLeading) {
      ThumbnailBlock(radius: 4)
      VStack(alignment: .leading, spacing: 5) {
        if let icon = AppIcons.icon(for: bundleID) {
          Image(nsImage: icon).resizable().frame(width: 13, height: 13)
        }
        ForEach([46, 60, 34], id: \.self) { width in
          Capsule().fill(Color.black.opacity(0.16)).frame(width: CGFloat(width), height: 3)
        }
      }
      .padding(5)
    }
    .frame(width: 104, height: 58)
  }

  // MARK: 演

  private func cycle(_ scene: FinderMenuDemoScene) async {
    let pause = FinderMenuDemoFocus.pause
    withTransaction(.instant) {
      shown = scene
      frame = FinderMenuDemoFrame()
    }
    guard await pause(600) else { return }
    frame.pressed = true
    guard await pause(140) else { return }
    frame.pressed = false
    frame.beat = 1
    guard await pause(450) else { return }
    switch scene {
    case .overview:
      for row in 0..<4 {
        frame.row = row
        guard await pause(420) else { return }
      }
      frame.row = 1
      guard await pause(1200) else { return }
    case .compressSkip:
      frame.row = target
      guard await pause(600) else { return }
      frame.row = nil
      frame.beat = 2
      guard await pause(700) else { return }
      frame.beat = 3
      guard await pause(1800) else { return }
    case .folders:
      frame.row = target
      guard await pause(500) else { return }
      frame.beat = 2
      guard await pause(900) else { return }
      frame.row = nil
      frame.beat = 3
      guard await pause(1600) else { return }
    case .openWith:
      frame.row = target
      guard await pause(700) else { return }
      frame.row = nil
      frame.beat = 3
      guard await pause(1800) else { return }
    }
    frame.row = nil
    frame.beat = 0
    _ = await pause(500)
  }
}

// MARK: 共用的小件

/// 一只鼠标：右键那一下右边那颗键亮强调色、沉一点
struct FinderDemoMouse: View {
  let pressed: Bool

  var body: some View {
    // 圆弧圆角：竖着描边时 Capsule 的连续圆角上下两端会多出一截横线（mac-whisker/settings.md）
    let shape = RoundedRectangle(cornerRadius: 22, style: .circular)
    let line = Color(nsColor: .tertiaryLabelColor)
    ZStack(alignment: .topTrailing) {
      shape.fill(Color.primary.opacity(0.04))
      UnevenRoundedRectangle(topTrailingRadius: 22, style: .circular)
        .fill(Style.brand)
        .frame(width: 23, height: 30)
        .opacity(pressed ? 1 : 0)
        .animation(Style.Curve.fadeIn, value: pressed)
      shape.strokeBorder(line, lineWidth: 1.5)
      Rectangle().fill(line).frame(width: 1, height: 30).frame(maxWidth: .infinity)
      Rectangle().fill(line).frame(width: 46, height: 1).offset(y: 30).frame(maxWidth: .infinity)
    }
    .frame(width: 48, height: 76)
    .offset(y: pressed ? 1.5 : 0)
    .animation(Style.Motion.snap.curve, value: pressed)
  }
}

/// 一个文件：白纸、右上折角、上面一道颜色
struct FinderDemoFile: View {
  let color: Color
  var small = false

  var body: some View {
    let width: CGFloat = small ? 11 : 15
    VStack(spacing: 2) {
      color.frame(height: small ? 2 : 3)
      Capsule().fill(Color.black.opacity(0.18)).frame(height: 1.5).padding(.horizontal, 2)
      Capsule().fill(Color.black.opacity(0.12)).frame(height: 1.5).padding(.horizontal, 2)
      Spacer(minLength: 0)
    }
    .frame(width: width, height: width * 1.25)
    .background(Color.white)
    .clipShape(RoundedRectangle(cornerRadius: 2, style: .continuous))
    .overlay(
      RoundedRectangle(cornerRadius: 2, style: .continuous)
        .strokeBorder(Color.black.opacity(0.2), lineWidth: 0.5))
  }
}

/// 小屏幕上的右键菜单：一行一个彩色方块 + 灰条，亮的那一行铺系统菜单的选中色
struct FinderDemoMenu: View {
  let rows: [FinderMenuDemo.Row]
  let highlighted: Int?

  static let rowHeight: CGFloat = 11

  var body: some View {
    VStack(alignment: .leading, spacing: 0) {
      ForEach(rows.indices, id: \.self) { index in
        let row = rows[index]
        let lit = index == highlighted
        HStack(spacing: 4) {
          if let icon = row.icon {
            Image(nsImage: icon).resizable().frame(width: 8, height: 8)
          } else if let tint = row.tint {
            RoundedRectangle(cornerRadius: 2, style: .continuous).fill(tint)
              .frame(width: 7, height: 7)
          } else {
            Color.clear.frame(width: 7, height: 7)
          }
          Capsule().fill(lit ? Color.white.opacity(0.9) : Color.primary.opacity(0.3))
            .frame(width: row.width, height: 2.5)
          Spacer(minLength: 2)
          if row.submenu {
            Image(systemName: "chevron.right")
              .font(.system(size: 5, weight: .bold))
              .foregroundStyle(lit ? AnyShapeStyle(.white) : AnyShapeStyle(.secondary))
          }
        }
        .padding(.horizontal, 4)
        .frame(width: 76, height: Self.rowHeight)
        .background {
          if lit {
            RoundedRectangle(cornerRadius: 2.5, style: .continuous)
              .fill(Color(nsColor: .selectedContentBackgroundColor))
          }
        }
      }
    }
    .padding(2.5)
    .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 4, style: .continuous))
    .overlay(
      RoundedRectangle(cornerRadius: 4, style: .continuous)
        .strokeBorder(Color.primary.opacity(0.14), lineWidth: 0.5)
    )
    .shadow(color: .black.opacity(0.18), radius: 3, y: 1)
  }
}

// MARK: 「高级…」里的 ⓘ 演示

/// 模板文件夹：一个文件飞进模板文件夹 →「新建文件 ▸」的子菜单里多一行（亮着）
struct FinderTemplateDemo: View {
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 2, staged: staged) { step in
      DemoCanvas(caption: "放进模板文件夹 → 新建文件里多一项") {
        HStack(spacing: 6) {
          DemoFolderDrop(artifact: .document, progress: step >= 1 ? 1 : 0.15)
            .frame(width: 180)
          FinderDemoMenu(
            rows: [
              .init(tint: Color(nsColor: .systemBlue), width: 30),
              .init(tint: Color(nsColor: .systemGreen), width: 24),
            ] + (step >= 2 ? [.init(tint: Color(nsColor: .systemOrange), width: 34)] : []),
            highlighted: step >= 2 ? 2 : nil
          )
          .animation(Style.Motion.settle.curve, value: step)
        }
      }
    }
  }
}

/// 在访达里 ⌘X、⌘V：开着时左边窗口里的文件按 ⌘X 变淡（剪下来），右边窗口按 ⌘V 它挪过去；关着时 ⌘X 没反应，文件留在原地
struct FinderKeysDemo: View {
  let on: Bool
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 2, staged: staged) { step in
      DemoCanvas(caption: caption, captionTone: on ? .primary : .secondary) {
        HStack(spacing: 14) {
          DemoKeyCombo(keys: ["⌘", step >= 2 ? "V" : "X"], held: step >= 1, lit: on && step >= 1)
          HStack(spacing: 8) {
            pane(has: !(on && step >= 2), cut: on && step == 1)
            Image(systemName: "arrow.right")
              .font(.system(size: 10, weight: .semibold))
              .foregroundStyle(on ? Style.brand : Color.secondary)
            pane(has: on && step >= 2, cut: false)
          }
        }
        .animation(Style.Motion.glide.curve, value: step)
      }
    }
  }

  /// 三目里的两个字只有第一个抽得进目录（TRANSLATION.md 二）：分开写
  private var caption: LocalizedStringResource {
    if on { return "⌘X 再 ⌘V → 文件挪过来" }
    return "⌘X 再 ⌘V · 关着"
  }

  /// 一扇小窗口：里面有没有那个文件、剪下来时变淡
  private func pane(has: Bool, cut: Bool) -> some View {
    ZStack {
      ThumbnailBlock(radius: 4)
      FinderDemoFile(color: Color(nsColor: .systemBlue))
        .opacity(has ? (cut ? 0.4 : 1) : 0)
    }
    .frame(width: 46, height: 40)
  }
}

/// 解压后把压缩包移到废纸篓：压缩包解出一个文件夹；开着时压缩包再飞进废纸篓，关着时留在原地
struct FinderTrashAfterExtractDemo: View {
  let on: Bool
  var staged: Int? = nil

  private var caption: LocalizedStringResource {
    if on { return "解压好了 → 压缩包进废纸篓" }
    return "解压好了 → 压缩包留着"
  }

  var body: some View {
    DemoStepper(last: 2, staged: staged) { step in
      DemoCanvas(caption: caption) {
        HStack(spacing: 16) {
          KindTile(symbol: "doc.zipper", color: FinderMenuItem.compress.tint, size: 28)
            .scaleEffect(on && step >= 2 ? 0.4 : 1)
            .offset(x: on && step >= 2 ? 120 : 0, y: on && step >= 2 ? 6 : 0)
            .opacity(on && step >= 2 ? 0 : 1)
          Image(systemName: "folder.fill")
            .font(.system(size: 28))
            .foregroundStyle(Color(nsColor: .systemBlue))
            .scaleEffect(step >= 1 ? 1 : 0.6)
            .opacity(step >= 1 ? 1 : 0)
          Image(systemName: on && step >= 2 ? "trash.fill" : "trash")
            .font(.system(size: 24))
            .foregroundStyle(.secondary)
            .scaleEffect(on && step >= 2 ? 1.08 : 1)
        }
        .animation(Style.Motion.glide.curve, value: step)
      }
    }
  }
}
