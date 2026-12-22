// 插件介绍页顶上那一张静态图（2026-12-22 界面做减法 B3，PLAN §10）：看一眼就知道这个插件用起来是什么样。
// 画的，不是截图：浅深色、中英文同一份，不占安装包；一帧都不动（2026-12-21 用户要求删的是演示动画，这里没有动画、没有定时器）。
// 都是线框：一小块桌面上摆几样东西，图里不写要翻译的字。小件借 ThumbnailRow 的（ThumbnailBlock、StatusNoticeSketch、SwitcherSketch）。
// 新加插件在 scene 里补一段（switch 没有 default，漏了编不过）。

import SwiftUI

struct PluginPicture: View {
  let plugin: Feature
  /// 有没有刘海（刘海岛、提醒的那两张：没有刘海时是菜单栏下面的一颗胶囊）
  var notch = true

  static let height: CGFloat = 168

  var body: some View {
    LargeCardDesk { scene }
      .frame(height: Self.height)
      .clipped()
      .accessibilityHidden(true)
  }

  @ViewBuilder private var scene: some View {
    switch plugin {
    case .snippets: snippets
    case .notes: notes
    case .reminders: reminders
    case .statusScreen: StatusNoticeSketch(symbol: "hot-beverage").padding(.top, -6)
    case .launchpad: launchpad
    case .dockPreview: dockPreview
    case .finderMenu: finderMenu
    case .keepAwake: keepAwake
    case .bluetoothSnooze: bluetoothSnooze
    case .smoothScroll: smoothScroll
    case .appShortcuts: appShortcuts
    case .keyRemapping: keyRemapping
    case .trackpadGestures: trackpadGestures
    case .transcribe: transcribe
    case .menuBarTidy: menuBarTidy
    case .windowLayout: windowLayout
    case .island: island
    // 不是插件的没有介绍页
    case .clipboard, .launcher, .translate, .screenshot, .record: EmptyView()
    }
  }

  // MARK: 文字与记录

  /// 打一个关键词，换成一整段
  private var snippets: some View {
    HStack(spacing: 16) {
      Text(verbatim: ";addr")
        .font(.system(size: Style.FontSize.title, weight: .medium, design: .monospaced))
        .foregroundStyle(.black.opacity(0.75))
        .padding(.horizontal, 14).frame(height: 40)
        .background(ThumbnailBlock(radius: 8))
      arrow
      card(width: 190, height: 84) { lines([0.85, 0.95, 0.5]) }
    }
  }

  /// 屏幕边上一叠标签，打开的那一张上有两条任务
  private var notes: some View {
    HStack(spacing: 8) {
      Spacer()
      VStack(alignment: .leading, spacing: 9) {
        line(70, opacity: 0.6)
        ForEach(0..<3, id: \.self) { index in
          HStack(spacing: 6) {
            Image(systemName: index == 0 ? "checkmark.circle.fill" : "circle")
              .font(.system(size: Style.FontSize.caption)).foregroundStyle(.black.opacity(0.45))
            line([92, 74, 104][index], opacity: index == 0 ? 0.18 : 0.35)
          }
        }
      }
      .padding(14)
      .frame(width: 176, height: 116, alignment: .topLeading)
      .background(NoteDeckThumbnail.papers[0], in: .rect(cornerRadius: 10, style: .continuous))
      .shadow(color: .black.opacity(0.18), radius: 5, y: 2)
      VStack(alignment: .trailing, spacing: 7) {
        ForEach(NoteDeckThumbnail.papers.indices, id: \.self) { index in
          line(30, opacity: 0.4)
            .padding(.horizontal, 9).frame(height: 24)
            .background(
              NoteDeckThumbnail.papers[index],
              in: .rect(topLeadingRadius: 6, bottomLeadingRadius: 6, style: .continuous))
        }
      }
    }
  }

  private var reminders: some View {
    hanging(width: 300, height: 64) {
      HStack(spacing: 12) {
        EmojiSketch(
          id: "alarm-clock", size: 32, plain: true, plainSymbol: SettingsPage.reminders.symbol,
          plainColor: Style.Family.notes)
        VStack(alignment: .leading, spacing: 7) {
          light(84, height: 5)
          light(58, height: 4, opacity: 0.45)
        }
        Spacer(minLength: 0)
        Capsule().fill(.white.opacity(0.22)).frame(width: 40, height: 18)
        Capsule().fill(Style.brand).frame(width: 44, height: 18)
      }
    }
  }

  /// 一段声音，变成带时间的几行字
  private var transcribe: some View {
    HStack(spacing: 16) {
      HStack(spacing: 3) {
        ForEach([12.0, 26, 40, 22, 48, 34, 16, 42, 28, 14], id: \.self) {
          Capsule().fill(Style.Family.notes).frame(width: 4, height: $0)
        }
      }
      .frame(width: 104, height: 84)
      .background(ThumbnailBlock(radius: 8))
      arrow
      card(width: 200, height: 84) {
        VStack(alignment: .leading, spacing: 10) {
          ForEach([0, 1, 2], id: \.self) { index in
            HStack(spacing: 8) {
              Text(verbatim: "0:0\(index * 4)").font(.system(size: Style.FontSize.caption))
                .monospacedDigit().foregroundStyle(.black.opacity(0.5))
              line([120, 96, 110][index])
            }
          }
        }
      }
    }
  }

  // MARK: 桌面

  private var launchpad: some View {
    ZStack {
      Color.black.opacity(0.35).padding(.top, -6)
      VStack(spacing: 14) {
        Capsule().fill(.white.opacity(0.28)).frame(width: 96, height: 10)
        Grid(horizontalSpacing: 22, verticalSpacing: 13) {
          ForEach(0..<3, id: \.self) { row in
            GridRow {
              ForEach(0..<7, id: \.self) { column in
                app((row * 7 + column) * 5, size: 25)
              }
            }
          }
        }
      }
    }
  }

  /// 程序坞上停着一个图标，上面是它的几扇窗口
  private var dockPreview: some View {
    VStack(spacing: 8) {
      SwitcherSketch(
        look: .thumbnails, scale: 2.2, cells: (0..<3).map { .init(id: $0, app: 0) },
        selected: 1)
      HStack(spacing: 8) {
        ForEach([3, 1, 0, 2, 4], id: \.self) { app($0, size: 26) }
      }
      .padding(6)
      .background(.white.opacity(0.4), in: .rect(cornerRadius: 11, style: .continuous))
      .overlay(alignment: .bottom) { cursor.offset(x: 6, y: 5) }
    }
  }

  /// 在访达里右键：菜单和它的一层子菜单
  private var finderMenu: some View {
    HStack(alignment: .top, spacing: 3) {
      menu(["doc.badge.plus", "doc.on.doc", "folder", "archivebox"], width: 150, selected: 0)
      menu(["doc.text", "tablecells", "chevron.left.forwardslash.chevron.right"], width: 118)
    }
    .overlay(alignment: .topLeading) { cursor.offset(x: -8, y: -10) }
  }

  /// 收起来之前、之后的菜单栏
  private var menuBarTidy: some View {
    VStack(spacing: 14) {
      menuBar(count: 11, collapsed: false)
      Image(systemName: "arrow.down").foregroundStyle(.white.opacity(0.9)).fontWeight(.semibold)
      menuBar(count: 3, collapsed: true)
    }
  }

  /// 左边半屏、右边上下各一块
  private var windowLayout: some View {
    HStack(spacing: 6) {
      window(selected: true)
      VStack(spacing: 6) {
        window()
        window()
      }
    }
    .padding(8)
    .frame(width: 270, height: 146)
  }

  /// 刘海两边挂着正在放的歌
  private var island: some View {
    hanging(width: 300, height: 76) {
      HStack(spacing: 12) {
        RoundedRectangle(cornerRadius: 9, style: .continuous)
          .fill(
            LinearGradient(
              colors: [Style.Family.capture, Style.brand], startPoint: .topLeading,
              endPoint: .bottomTrailing)
          )
          .frame(width: 44, height: 44)
        VStack(alignment: .leading, spacing: 8) {
          light(96, height: 5)
          light(62, height: 4, opacity: 0.45)
        }
        Spacer(minLength: 0)
        Image(systemName: "backward.fill")
        Image(systemName: "pause.fill").font(.system(size: Style.FontSize.heading))
        Image(systemName: "forward.fill")
      }
      .foregroundStyle(.white)
    }
  }

  // MARK: 键盘与鼠标

  /// 普通滚轮一格一格跳，加了以后是一条滑下来的线
  private var smoothScroll: some View {
    HStack(spacing: 26) {
      card(width: 150, height: 96) {
        Path { path in
          path.move(to: CGPoint(x: 0, y: 4))
          for step in 0..<4 {
            let x = CGFloat(step) * 30
            path.addLine(to: CGPoint(x: x + 30, y: CGFloat(step) * 18 + 4))
            path.addLine(to: CGPoint(x: x + 30, y: CGFloat(step + 1) * 18 + 4))
          }
        }
        .stroke(.black.opacity(0.3), style: StrokeStyle(lineWidth: 2.5, lineJoin: .round))
      }
      Image(systemName: "computermouse.fill").font(.system(size: 44)).foregroundStyle(.white)
      card(width: 150, height: 96) {
        Path { path in
          path.move(to: CGPoint(x: 0, y: 4))
          path.addCurve(
            to: CGPoint(x: 120, y: 74), control1: CGPoint(x: 34, y: 6),
            control2: CGPoint(x: 52, y: 74))
        }
        .stroke(Style.brand, style: StrokeStyle(lineWidth: 3, lineCap: .round))
      }
    }
  }

  /// 按住 ⌘，弹出这个 App 的全部快捷键
  private var appShortcuts: some View {
    HStack(spacing: 20) {
      BigKey(text: "⌘")
      card(width: 290, height: 124) {
        HStack(alignment: .top, spacing: 18) {
          ForEach([["N", "O", "S", "W"], ["Z", "X", "C", "V"]], id: \.self) { keys in
            VStack(spacing: 7) {
              ForEach(keys, id: \.self) { key in
                HStack(spacing: 0) {
                  line(CGFloat(38 + (key.unicodeScalars.first?.value ?? 0) % 5 * 7))
                  Spacer(minLength: 0)
                  KeyCombo("⌘\(key)").environment(\.colorScheme, .light)
                }
              }
            }
          }
        }
      }
    }
  }

  private var keyRemapping: some View {
    HStack(spacing: 18) {
      BigKey(text: "⇪")
      arrow
      BigKey(text: "⌃")
    }
  }

  /// 四根手指点一下触控板，打开剪贴板
  private var trackpadGestures: some View {
    HStack(spacing: 18) {
      ZStack {
        ThumbnailBlock(radius: 14)
        ForEach(0..<4, id: \.self) { index in
          Circle().fill(Style.brand.opacity(0.85)).frame(width: 18, height: 18)
            .background(Circle().fill(Style.brand.opacity(0.22)).frame(width: 30, height: 30))
            .offset(x: CGFloat(index) * 30 - 45, y: [12, -8, -12, 2][index])
        }
      }
      .frame(width: 176, height: 112)
      arrow
      KindTile(
        symbol: HotKeyAction.clipboard.symbol, color: HotKeyAction.clipboard.color, size: 60)
    }
  }

  // MARK: 睡眠与屏幕

  /// 屏幕亮着，菜单栏下面记着还有多久
  private var keepAwake: some View {
    VStack(spacing: 0) {
      ZStack {
        RoundedRectangle(cornerRadius: 10, style: .continuous).fill(.black.opacity(0.8))
        VStack(spacing: 8) {
          Image(systemName: "cup.and.saucer.fill").font(.system(size: 34))
          Text(verbatim: "1:59:48").font(
            .system(size: Style.FontSize.title, weight: .medium, design: .rounded)
          )
          .monospacedDigit()
        }
        .foregroundStyle(.white)
      }
      .frame(width: 176, height: 106)
      RoundedRectangle(cornerRadius: 3).fill(Color(white: 0.5)).frame(width: 216, height: 7)
    }
  }

  /// 合上盖子，耳机、鼠标、键盘都断开
  private var bluetoothSnooze: some View {
    HStack(spacing: 18) {
      Image(systemName: "moon.zzz.fill").font(.system(size: 26))
        .frame(width: 130, height: 72)
        .overlay(alignment: .bottom) {
          RoundedRectangle(cornerRadius: 4).fill(Color(white: 0.5)).frame(width: 130, height: 10)
        }
      HStack(spacing: 6) {
        ForEach(0..<3, id: \.self) { _ in Circle().frame(width: 4, height: 4) }
        Image(systemName: "xmark").font(.system(size: Style.FontSize.title, weight: .bold))
        ForEach(0..<3, id: \.self) { _ in Circle().frame(width: 4, height: 4) }
      }
      .opacity(0.8)
      HStack(spacing: 14) {
        Image(systemName: "headphones")
        Image(systemName: "computermouse.fill")
        Image(systemName: "keyboard.fill")
      }
      .font(.system(size: 26))
      .opacity(0.8)
    }
    .foregroundStyle(.white)
  }

  // MARK: 小件

  private var arrow: some View {
    Image(systemName: "arrow.right").font(.system(size: Style.FontSize.heading, weight: .semibold))
      .foregroundStyle(.white.opacity(0.9))
  }

  private var cursor: some View { ThumbnailCursor().scaleEffect(1.7) }

  /// 画在白卡片上的一道字
  private func line(_ width: CGFloat, opacity: Double = 0.28) -> some View {
    Capsule().fill(.black.opacity(opacity)).frame(width: width, height: 4)
  }

  /// 画在黑底上的一道字
  private func light(_ width: CGFloat, height: CGFloat, opacity: Double = 0.92) -> some View {
    Capsule().fill(.white.opacity(opacity)).frame(width: width, height: height)
  }

  private func lines(_ widths: [CGFloat]) -> some View {
    VStack(alignment: .leading, spacing: 11) { ForEach(widths, id: \.self) { line(160 * $0) } }
  }

  private func card(width: CGFloat, height: CGFloat, @ViewBuilder _ content: () -> some View)
    -> some View
  {
    content().padding(14)
      .frame(width: width, height: height, alignment: .topLeading)
      .background(ThumbnailBlock(radius: 8))
  }

  private func app(_ index: Int, size: CGFloat) -> some View {
    RoundedRectangle(cornerRadius: Style.Radius.tile(size), style: .continuous)
      .fill(SwitcherSketch.colors[index % SwitcherSketch.colors.count].gradient)
      .frame(width: size, height: size)
  }

  private func menu(_ symbols: [String], width: CGFloat, selected: Int? = nil) -> some View {
    VStack(spacing: 2) {
      ForEach(symbols.indices, id: \.self) { index in
        let isOn = index == selected
        HStack(spacing: 8) {
          Image(systemName: symbols[index]).font(.system(size: Style.FontSize.caption))
            .frame(width: 16)
          Capsule().frame(width: width * [0.42, 0.34, 0.5, 0.3][index], height: 4)
          Spacer(minLength: 0)
          if isOn {
            Image(systemName: "chevron.right").font(.system(size: 9, weight: .semibold))
          }
        }
        .foregroundStyle(isOn ? Style.onBrand : .black.opacity(0.5))
        .padding(.horizontal, 8)
        .frame(height: 24)
        .background(isOn ? Style.brand : .clear, in: .rect(cornerRadius: 5, style: .continuous))
      }
    }
    .padding(5)
    .frame(width: width)
    .background(ThumbnailBlock(radius: 8))
  }

  private func menuBar(count: Int, collapsed: Bool) -> some View {
    HStack(spacing: 11) {
      Spacer()
      if collapsed { Image(systemName: "chevron.left").fontWeight(.semibold) }
      // 系统的几个在最右边，收起来剩它们
      ForEach(
        [
          "cloud.fill", "bell.fill", "paperplane.fill", "lock.fill", "bolt.fill", "leaf.fill",
          "drop.fill", "flag.fill", "wifi", "battery.75percent", "magnifyingglass",
        ].suffix(count), id: \.self
      ) { Image(systemName: $0) }
    }
    .font(.system(size: Style.FontSize.body))
    .foregroundStyle(.black.opacity(0.75))
    .padding(.horizontal, 12)
    .frame(width: 330, height: 28)
    .background(ThumbnailBlock(radius: 7))
  }

  private func window(selected: Bool = false) -> some View {
    ThumbnailBlock(radius: 6)
      .overlay {
        if selected {
          RoundedRectangle(cornerRadius: 6, style: .continuous).fill(Style.brand.opacity(0.18))
            .strokeBorder(Style.brand, lineWidth: 2)
        }
      }
      .overlay(alignment: .topLeading) {
        HStack(spacing: 4) {
          ForEach(0..<3, id: \.self) { _ in
            Circle().fill(.black.opacity(0.2)).frame(width: 6, height: 6)
          }
        }
        .padding(8)
      }
  }

  /// 刘海上长出来的一张黑卡片；没有刘海时是菜单栏下面的一块
  private func hanging(
    width: CGFloat, height: CGFloat, @ViewBuilder _ content: () -> some View
  ) -> some View {
    let top: CGFloat = notch ? 0 : 20
    return content()
      .padding(.horizontal, 18)
      .frame(width: width, height: height)
      .background(
        .black,
        in: .rect(
          topLeadingRadius: top, bottomLeadingRadius: 20, bottomTrailingRadius: 20,
          topTrailingRadius: top, style: .continuous)
      )
      .frame(maxHeight: .infinity, alignment: .top)
      .padding(.top, notch ? -6 : 8)
  }
}
