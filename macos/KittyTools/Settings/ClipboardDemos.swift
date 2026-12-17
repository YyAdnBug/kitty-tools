// 设置 › 剪贴板、片段的演示（2026-12-17「设置的演示」第 2 批，mac-whisker/settings.md「设置的演示」）。
// 剪贴板页只有一块舞台——页头下面钉着的 PreviewStage（静止时画面板，SettingsPreview / PagePreviews）：停在下面这些行上时，
// 舞台换成这一行的画面（PreviewScene.clipboard），一步步演，离开 0.3 s 回到面板：
// - 搜索框右边显示收藏和收藏夹：开着时指针点星星只看收藏、点文件夹看收藏夹；关着时按 Tab 轮着筛（筛选胶囊在搜索框里换）
// - 单击条目直接粘贴：开着单击一下面板收走、文档里多一行；关着单击只是选中
// - 默认粘贴为纯文本：按 ↩，文档里落下一道灰的（纯文本）或几段颜色（保留格式）
// - 不记录疑似密钥和银行卡号：复制一张卡号，开着被挡在面板外、关着照样进历史
// - 保留普通历史 / 自动清空 / 立即清空：时间轴（DemoTimeline），过期的普通条目落进废纸篓、带星的收藏和片段留着
// - 图片最多占用 / 图片当前占用：容量条（DemoCapacityBar），超过上限先清最旧的
// - 不记录这些 App 里的复制：名单（DemoAppBlocklist），别的 App 里复制照记、名单里的不记
// 「高级…」里的两行放进行尾 ⓘ 的弹出框（D7）：面板大小（拖边改宽、拖下边多几行，启动器同一段）、识别图片中的文字（搜图里的字找到这张图）；
// 片段「高级…」的「在这些 App 里不展开片段」同样在 ⓘ 里（左边普通 App 展开、右边名单里的 App 关键词原样留着）。
// 一切是摆出来的：不读剪贴板、不读真的历史和名单、不写偏好；每一段读它那一行的偏好，改了当场变。

import SwiftUI

/// 剪贴板页停在哪一行时舞台换成什么（PreviewScene.clipboard）
enum ClipboardPreview: Hashable {
  case listTabs, pasteOnClick, pastePlain, sensitive, retention, images, autoClear, clearNow,
    excluded

  /// 一共几步（最后一步 = 静止帧）
  var last: Int {
    switch self {
    case .listTabs: 4
    case .pasteOnClick, .pastePlain: 3
    case .sensitive: 2
    case .retention, .images, .autoClear, .clearNow, .excluded: 1
    }
  }

  /// 走完这一步停多久（毫秒）：按下去那一下短
  func delay(after step: Int) -> Int {
    switch (self, step) {
    case (.listTabs, 1), (.listTabs, 3), (.pasteOnClick, 2), (.pastePlain, 1), (.pastePlain, 2):
      250
    case (.pasteOnClick, 1), (.sensitive, 1): 700
    default: 1500
    }
  }
}

/// 舞台上剪贴板那几段画什么（PreviewStage 给 step；静止帧 = 最后一步）
struct ClipboardPreviewSketch: View {
  let scene: ClipboardPreview
  let step: Int
  @AppStorage(Prefs.clipboardListTabs) private var listTabs = false
  @AppStorage(Prefs.clipboardPasteOnClick) private var pasteOnClick = false
  @AppStorage(Prefs.clipboardPastePlain) private var pastePlain = false
  @AppStorage(Prefs.clipboardBlockSensitive) private var blockSensitive = true
  @AppStorage(Prefs.clipboardRetentionDays) private var retentionDays = 7
  @AppStorage(Prefs.clipboardImageBudgetMB) private var imageBudgetMB = 512
  @AppStorage(Prefs.clipboardClearOnQuit) private var clearOnQuit = false
  @AppStorage(Prefs.clipboardClearOnLock) private var clearOnLock = false

  var body: some View {
    Group {
      switch scene {
      case .listTabs: listTabsStage
      case .pasteOnClick: pasteOnClickStage
      case .pastePlain: pastePlainStage
      case .sensitive: sensitiveStage
      case .retention: retentionStage
      case .images: imagesStage
      case .autoClear: clearStage(trigger: autoClearTrigger)
      case .clearNow: clearStage(trigger: .now)
      case .excluded: excludedStage
      }
    }
    // 改一项时从原来的样子滑到新的样子
    .animation(
      Style.Motion.settle.curve,
      value: [
        "\(listTabs)", "\(pasteOnClick)", "\(pastePlain)", "\(blockSensitive)", "\(retentionDays)",
        "\(imageBudgetMB)", "\(clearOnQuit)", "\(clearOnLock)",
      ])
  }

  // MARK: 面板上的几段

  /// 剪贴板里摆出来的几种条目（行首色块同面板里的种类色）
  enum Clip {
    static let text = SketchPanel.Row(tile: Style.Family.general, symbol: "text.alignleft")
    static let text2 = SketchPanel.Row(
      tile: Style.Family.general, symbol: "text.alignleft", width: 0.4)
    static let link = SketchPanel.Row(tile: Style.Family.url, symbol: "link", width: 0.45)
    static let image = SketchPanel.Row(tile: Style.Family.screenshot, symbol: "photo", width: 0.35)
    static let starred = SketchPanel.Row(
      tile: Style.Family.general, symbol: "text.alignleft", width: 0.5, badge: "star.fill")
    static let starredLink = SketchPanel.Row(
      tile: Style.Family.url, symbol: "link", width: 0.38, badge: "star.fill")
    static let collected = SketchPanel.Row(
      tile: Style.Family.keyboard, symbol: "text.alignleft", width: 0.48, badge: "folder.fill")
    static let collected2 = SketchPanel.Row(
      tile: Style.Family.screenshot, symbol: "photo", width: 0.3, badge: "folder.fill")
    static let snippet = SketchPanel.Row(
      tile: Style.Family.command, symbol: "text.badge.star", width: 0.42)
    static let snippet2 = SketchPanel.Row(
      tile: Style.Family.command, symbol: "text.badge.star", width: 0.3)
    static let card = SketchPanel.Row(
      tile: Style.Family.keyboard, symbol: "creditcard.fill", width: 0.3)
    static let rich = SketchPanel.Row(
      tile: Style.Family.general, symbol: "text.alignleft", width: 0.9, rich: true)
  }

  /// 面板放在舞台上方（上沿 9）；x = 中心横坐标在舞台宽里的比例（stageSpot 在排版时调：nonisolated）
  nonisolated private static func panelCenter(_ stage: CGSize, rows: Int, x: CGFloat = 0.5)
    -> CGPoint
  {
    CGPoint(
      x: max(stage.width * x, 95), y: 9 + SketchPanel.height(rows: rows) / 2)
  }

  /// 第几行的中心纵坐标（面板上沿 9）
  nonisolated private static func rowY(_ index: Int) -> CGFloat {
    9 + SketchPanel.searchHeight + 1 + 3 + CGFloat(index) * (SketchPanel.rowHeight + 1)
      + SketchPanel.rowHeight / 2
  }

  /// 搜索框右边一排标签 / 按 Tab 轮着筛
  private var listTabsStage: some View {
    // 第 1、2 步筛收藏，第 3、4 步筛收藏夹（关着时是片段）；第 1、3 步是按下去那一下
    let stage = step >= 3 ? 2 : (step >= 1 ? 1 : 0)
    let pressed = step == 1 || step == 3
    let rows: [SketchPanel.Row] =
      switch stage {
      case 1: [Clip.starred, Clip.starredLink]
      case 2: listTabs ? [Clip.collected, Clip.collected2] : [Clip.snippet, Clip.snippet2]
      default: [Clip.text, Clip.starred, Clip.image, Clip.link]
      }
    let caption: Text =
      listTabs
      ? (step >= 3
        ? .demoCaption(String(localized: "点文件夹"), result: String(localized: "看这个收藏夹"))
        : .demoCaption(String(localized: "点星星"), result: String(localized: "只看收藏")))
      : .demoCaption(String(localized: "按 Tab"), result: String(localized: "轮着筛收藏和片段"))
    return StagePlace {
      if !listTabs {
        DemoKey(held: pressed, lit: pressed) {
          Text(verbatim: "Tab").font(.system(size: 11, weight: .medium)).frame(
            width: 40, height: 24)
        }
        .stageSpot { CGPoint(x: max($0.width / 2 - 135, 26), y: 48) }
      }
      SketchPanel(
        filter: listTabs ? nil : [nil, "star.fill", "text.badge.star"][stage],
        tabs: listTabs ? ["tray.full.fill", "star.fill", "folder.fill"] : [],
        activeTab: stage, rows: rows, slots: 4
      )
      .stageSpot { Self.panelCenter($0, rows: 4) }
      if listTabs {
        StageCursor()
          .scaleEffect(pressed ? 0.88 : 1, anchor: .topLeading)
          .stageSpot { size in
            // 指着第几个标签（没点之前停在收藏那一个的下面一点）
            let tab = stage == 2 ? 2 : 1
            let x = Self.panelCenter(size, rows: 4).x + 85 - 7 - CGFloat(2 - tab) * 18 - 7.5
            return CGPoint(x: x + 5, y: (step == 0 ? 30 : 18) + 7)
          }
      }
      StageCaption(text: caption).stageSpot { CGPoint(x: $0.width / 2, y: $0.height - 10) }
    }
  }

  /// 单击一行：开着时面板收走、文档里落下一行；关着时只是换了选中
  private var pasteOnClickStage: some View {
    let pasted = pasteOnClick && step >= 2
    let caption: Text = .demoCaption(
      String(localized: "单击条目"),
      result: pasteOnClick
        ? String(
          localized: "clipboard.demo.pastes", defaultValue: "直接粘贴", comment: "设置演示的说明：单击条目 → 直接粘贴")
        : String(localized: "只选中，↩ 才粘贴"))
    return StagePlace {
      SketchPanel(
        rows: [Clip.text, Clip.link, Clip.text2, Clip.image],
        selected: !pasteOnClick && step >= 2 ? 2 : 0
      )
      .scaleEffect(pasted ? 0.96 : 1)
      .opacity(pasted ? 0 : 1)
      .stageSpot { Self.panelCenter($0, rows: 4, x: 0.34) }
      SketchDocument(pasted: pasted ? .plain : nil, flash: pasteOnClick && step == 2)
        .stageSpot { CGPoint(x: min($0.width * 0.72, $0.width - 66), y: 50) }
      StageCursor()
        .scaleEffect(step == 2 ? 0.88 : 1, anchor: .topLeading)
        .opacity(pasted ? 0 : 1)
        .stageSpot { size in
          let panel = Self.panelCenter(size, rows: 4, x: 0.34)
          return CGPoint(x: panel.x - 30 + 5, y: (step == 0 ? 92 : Self.rowY(2) - 4) + 7)
        }
      StageCaption(text: caption).stageSpot { CGPoint(x: $0.width / 2, y: $0.height - 10) }
    }
  }

  /// 按 ↩：纯文本落下一道灰的，保留格式落下几段颜色
  private var pastePlainStage: some View {
    let pasted = step >= 2
    let caption: Text = .demoCaption(
      String(localized: "按 ↩"),
      result: pastePlain ? String(localized: "粘贴成纯文本") : String(localized: "保留格式"))
    return StagePlace {
      SketchPanel(rows: [Clip.rich, Clip.text, Clip.link], slots: 3, width: 150)
        .opacity(pasted ? 0.35 : 1)
        .stageSpot { Self.panelCenter($0, rows: 3, x: 0.3) }
      DemoKey(held: step == 1, lit: step == 1) {
        Text(verbatim: "↩").font(.system(size: 13, weight: .medium)).frame(width: 30, height: 24)
      }
      .stageSpot { CGPoint(x: $0.width * 0.52, y: 46) }
      SketchDocument(pasted: pasted ? (pastePlain ? .plain : .rich) : nil, flash: step == 2)
        .stageSpot { CGPoint(x: min($0.width * 0.74, $0.width - 66), y: 50) }
      StageCaption(text: caption).stageSpot { CGPoint(x: $0.width / 2, y: $0.height - 10) }
    }
  }

  /// 复制一张卡号：开着时挡在面板外（停用标），关着时照样进历史（排到最上面）
  private var sensitiveStage: some View {
    let landed = !blockSensitive && step >= 2
    let blocked = blockSensitive && step >= 2
    let caption: Text = .demoCaption(
      String(localized: "复制卡号、密钥"),
      result: blockSensitive ? String(localized: "不进历史") : String(localized: "照样记下"))
    return StagePlace {
      SketchPanel(
        rows: landed
          ? [Clip.card, Clip.text, Clip.link, Clip.image] : [Clip.text, Clip.link, Clip.image],
        selected: landed ? 0 : nil, flash: landed, slots: 4
      )
      .stageSpot { Self.panelCenter($0, rows: 4, x: 0.62) }
      SensitiveCard()
        .overlay(alignment: .topTrailing) {
          if blocked {
            Image(systemName: "nosign")
              .font(.system(size: 13, weight: .semibold))
              .foregroundStyle(Color(nsColor: .systemOrange))
              .background(Circle().fill(Color(nsColor: .controlBackgroundColor)).padding(-1))
              .offset(x: 6, y: -6)
              .transition(.scale.combined(with: .opacity))
          }
        }
        .scaleEffect(landed ? 0.4 : (step >= 1 ? 0.9 : 1))
        .opacity(landed ? 0 : (blocked ? 0.6 : 1))
        .stageSpot { size in
          let panel = Self.panelCenter(size, rows: 4, x: 0.62)
          let start = CGPoint(x: max(panel.x - 85 - 90, 40), y: 50)
          return switch step {
          case 0: start
          // 挡住的停在面板左边，进历史的落到第一行
          case 1: CGPoint(x: panel.x - 85 - 40, y: 46)
          default:
            landed
              ? CGPoint(x: panel.x - 40, y: Self.rowY(0)) : CGPoint(x: panel.x - 85 - 52, y: 50)
          }
        }
      StageCaption(text: caption).stageSpot { CGPoint(x: $0.width / 2, y: $0.height - 10) }
    }
  }

  // MARK: 数据与清理

  /// 保留多久：越短，左边越多普通条目过了虚线落进废纸篓；收藏（带星）一直在；永久没有虚线
  private var retentionStage: some View {
    let drops =
      switch retentionDays {
      case 0: 0
      case 1: 4
      case 7: 3
      case 365: 1
      default: 2
      }
    let caption: Text =
      retentionDays == 0
      ? .demoCaption(String(localized: "永久保留"), result: String(localized: "都留着"))
      : .demoCaption(
        String(localized: "超过 \(ClipboardTab.retentionTitle(retentionDays))的"),
        result: String(localized: "删掉，收藏留着"))
    return StagePlainCanvas(caption: caption) {
      DemoTimeline(
        entries: Self.entries(dropping: drops), shift: step >= 1 ? 1 : 0,
        showsCutoff: retentionDays != 0
      )
      .frame(maxWidth: 420)
    }
  }

  /// 六条：第二条带星（收藏 / 片段不删），最旧的 drops 条普通的会被删
  static func entries(dropping drops: Int, starred: Set<Int> = [1]) -> [DemoTimeline.Entry] {
    var left = drops
    return (0..<6).map { index in
      let star = starred.contains(index)
      let expires = !star && left > 0
      if expires { left -= 1 }
      return DemoTimeline.Entry(id: index, starred: star, expires: expires)
    }
  }

  /// 图片最多占用：上限越小线越靠左；超了先清最旧的一块；不限没有线
  private var imagesStage: some View {
    let limit: Double? =
      switch imageBudgetMB {
      case 0: nil
      case ...256: 0.35
      case ...512: 0.5
      case ...1024: 0.62
      case ...2048: 0.74
      default: 0.86
      }
    let name =
      ClipboardTab.imageBudgetChoices.first { $0.0 == imageBudgetMB }?.1 ?? "\(imageBudgetMB) MB"
    let caption: Text =
      limit == nil
      ? .demoCaption(String(localized: "图片不限"), result: String(localized: "都留着"))
      : .demoCaption(String(localized: "图片超过 \(name)"), result: String(localized: "先删最旧的"))
    return StagePlainCanvas(caption: caption) {
      if let limit {
        DemoCapacityBar(
          fill: step >= 1 ? limit - 0.05 : min(0.97, limit + 0.12), limit: limit,
          trimming: step >= 1
        )
        .frame(maxWidth: 440)
      } else {
        DemoCapacityBar(fill: step >= 1 ? 0.9 : 0.55, showsLimit: false).frame(maxWidth: 440)
      }
    }
  }

  /// 什么时候清空：退出、锁屏、两样都、立即清空（按钮）；从不 = 都留着
  enum Trigger { case never, quit, lock, both, now }

  private var autoClearTrigger: Trigger {
    switch (clearOnQuit, clearOnLock) {
    case (true, true): .both
    case (true, false): .quit
    case (false, true): .lock
    case (false, false): .never
    }
  }

  /// 清空：普通的都落进废纸篓，收藏和片段（带星）留着；左上角是什么时候清（退出 / 锁屏 / 立即清空那个按钮），清的那一下亮
  private func clearStage(trigger: Trigger) -> some View {
    let symbols: [String] =
      switch trigger {
      case .never: []
      case .quit: ["power"]
      case .lock: ["lock.fill"]
      case .both: ["power", "lock.fill"]
      case .now: ["trash"]
      }
    let caption: Text =
      switch trigger {
      case .never:
        .demoCaption(String(localized: "自动清空普通历史"), result: nil, unset: .off)
      case .now:
        .demoCaption(String(localized: "立即清空"), result: String(localized: "收藏和片段留着"))
      default:
        .demoCaption(
          String(localized: ClipboardTab.AutoClear(quit: clearOnQuit, lock: clearOnLock).title),
          result: String(localized: "清空，收藏和片段留着"))
      }
    return StagePlainCanvas(caption: caption) {
      DemoTimeline(
        entries: Self.entries(dropping: trigger == .never ? 0 : 6, starred: [1, 4]),
        shift: step >= 1 ? 1 : 0, showsCutoff: false
      )
      .frame(maxWidth: 420)
      .overlay(alignment: .topLeading) {
        HStack(spacing: 5) {
          ForEach(symbols, id: \.self) { symbol in
            DemoKey(held: step >= 1, lit: step >= 1) {
              Image(systemName: symbol).font(.system(size: 10, weight: .semibold))
                // 立即清空那个按钮是危险色；亮起时跟着键帽用填充上的颜色
                .foregroundStyle(
                  trigger == .now && step < 1
                    ? AnyShapeStyle(Style.danger) : AnyShapeStyle(.foreground)
                )
                .frame(width: 24, height: 20)
            }
          }
        }
        .padding(.leading, 14)
      }
    }
  }

  /// 不记录的 App：别的 App 里复制照记（Kitty 亮起），名单里的不记（盖停用标）
  private var excludedStage: some View {
    let blocked = step >= 1
    let caption: Text =
      blocked
      ? .demoCaption(
        String(localized: "名单里的 App 里复制"),
        result: String(
          localized: "clipboard.demo.notRecorded", defaultValue: "不记录",
          comment: "设置演示的说明：名单里的 App 里复制 → 不记录"))
      : .demoCaption(
        String(localized: "别的 App 里复制"),
        result: String(
          localized: "clipboard.demo.recorded", defaultValue: "记下",
          comment: "设置演示的说明：别的 App 里复制 → 记下"))
    return StagePlainCanvas(caption: caption) {
      DemoAppBlocklist(
        blocked: blocked, appColor: blocked ? Style.Family.keyboard : Style.Family.clipboard)
    }
  }
}

/// 复制下来的一张卡号：卡片符号 + 一串圆点（不画真的号码）
private struct SensitiveCard: View {
  var body: some View {
    VStack(alignment: .leading, spacing: 5) {
      Image(systemName: "creditcard.fill").font(.system(size: 13))
        .foregroundStyle(Style.Family.keyboard)
      HStack(spacing: 2) {
        ForEach(0..<8, id: \.self) { _ in Circle().fill(.black.opacity(0.45)).frame(width: 3.5) }
      }
    }
    .padding(8)
    .frame(width: 64, height: 42, alignment: .leading)
    .background(ThumbnailBlock(radius: 5))
  }
}

// MARK: ⓘ 弹出框里的（「高级…」）

/// 面板大小：拖右边改宽、拖下边多露几行（剪贴板、启动器两处同一段）
struct PanelSizeDemo: View {
  enum Kind { case clipboard, launcher }
  let kind: Kind
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 2, staged: staged) { step in
      let rows: [SketchPanel.Row] =
        kind == .clipboard
        ? [
          ClipboardPreviewSketch.Clip.text, ClipboardPreviewSketch.Clip.link,
          ClipboardPreviewSketch.Clip.image,
        ]
        : [LauncherRows.app, LauncherRows.command, LauncherRows.search]
      DemoCanvas(caption: "拖面板的边 → 改宽度和行数") {
        SketchPanel(rows: Array(rows.prefix(step >= 2 ? 3 : 2)), width: step >= 1 ? 190 : 140)
          .overlay(alignment: step >= 2 ? .bottom : .trailing) {
            Image(systemName: step >= 2 ? "arrow.up.and.down" : "arrow.left.and.right")
              .font(.system(size: 9, weight: .bold))
              .foregroundStyle(Style.brand)
              .padding(3)
              .background(Circle().fill(Color(nsColor: .controlBackgroundColor)))
              .offset(x: step >= 2 ? 0 : 8, y: step >= 2 ? 8 : 0)
              .opacity(step == 0 ? 0 : 1)
          }
          .scaleEffect(0.82)
      }
    }
  }
}

/// 识别图片中的文字：图片进历史时扫一遍，搜图里的字就找到这张图；关着时搜不到
struct ClipboardOCRDemo: View {
  let on: Bool
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 2, staged: staged) { step in
      let caption: Text =
        on
        ? .demoCaption(String(localized: "搜图里的字"), result: String(localized: "找到这张图"))
        : .demoCaption(String(localized: "搜图里的字"), result: nil, unset: .off)
      VStack(spacing: 6) {
        HStack(spacing: 18) {
          // 一张带字的图，开着时一道扫描线扫过
          ZStack(alignment: .leading) {
            LinearGradient(
              colors: [Style.Family.screenshot.opacity(0.55), Style.Family.keyboard.opacity(0.45)],
              startPoint: .topLeading, endPoint: .bottomTrailing)
            VStack(alignment: .leading, spacing: 4) {
              Capsule().fill(.white.opacity(0.95)).frame(width: 40, height: 3)
              Capsule().fill(.white.opacity(0.8)).frame(width: 28, height: 3)
            }
            .padding(.leading, 8)
            if on {
              Rectangle().fill(Style.brand).frame(width: 2)
                .offset(x: step >= 1 ? 66 : 0)
                .opacity(step == 1 ? 1 : 0)
            }
          }
          .frame(width: 68, height: 46)
          .clipShape(RoundedRectangle(cornerRadius: 4, style: .continuous))
          SketchPanel(
            query: step >= 2 ? "1024" : nil,
            rows: step >= 2 && on ? [ClipboardPreviewSketch.Clip.image] : [], flash: step == 2,
            slots: 2, width: 140)
        }
        .frame(maxHeight: .infinity)
        caption.font(.caption).lineLimit(1).minimumScaleFactor(0.85)
      }
      .padding(.vertical, 8)
    }
  }
}

/// 片段的「在这些 App 里不展开片段」：左边普通 App 里打完关键词换成片段，右边名单里的 App 关键词原样留着
struct SnippetExcludedDemo: View {
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 1, staged: staged) { step in
      DemoCanvas(caption: "名单里的 App → 关键词原样留着") {
        DemoCompareFrame {
          field(expanded: step >= 1, blocked: false)
        } right: {
          field(expanded: false, blocked: true)
        }
      }
    }
  }

  private func field(expanded: Bool, blocked: Bool) -> some View {
    HStack(spacing: 0) {
      if expanded {
        Capsule().fill(.black.opacity(0.5)).frame(width: 60, height: 3.5)
          .padding(2)
          .background(Style.brand.opacity(0.22), in: RoundedRectangle(cornerRadius: 2))
      } else {
        Text(verbatim: SnippetExpandDemo.keyword)
          .font(.system(size: 10, design: .monospaced))
          .foregroundStyle(.black.opacity(0.85))
      }
      Rectangle().fill(Style.brand).frame(width: 1, height: 11).padding(.leading, 1)
    }
    .padding(8)
    .frame(width: 100, height: 40, alignment: .leading)
    .background(ThumbnailBlock(radius: 5))
    .overlay(alignment: .topTrailing) {
      if blocked {
        Image(systemName: "nosign")
          .font(.system(size: 13, weight: .semibold))
          .foregroundStyle(Color(nsColor: .systemOrange))
          .background(Circle().fill(Color(nsColor: .controlBackgroundColor)).padding(-1))
          .offset(x: 5, y: -5)
      }
    }
  }
}
