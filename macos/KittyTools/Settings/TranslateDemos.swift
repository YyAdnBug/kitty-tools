// 设置 › 翻译的演示（2026-12-17「设置的演示」第 3 批，mac-whisker/settings.md「设置的演示」）。
// 翻译页只有一块舞台——页头下面钉着的 PreviewStage（静止时画浮窗出现在哪，PagePreviews 的 MiniPanel）：停在下面这些行上时，
// 舞台换成这一行的画面（PreviewScene.translate），一步步演，离开 0.3 s 回到浮窗：
// - 第一 / 第二语言：原文是第一语言译成第二语言，别的语言译成第一语言（角上 ①② / 地球标的是哪种，说明里写语言名）
// - 翻译服务 ›：开着的服务按列表顺序各出一张卡（读服务列表，子页里列表每一行的开关同一段）
// - 复制即译：关 / 每次复制 / 连按两下 ⌘C，按下去浮窗出不出来
// - 自动复制译文：译文出来放进剪贴板（关着时剪贴板里还是原来复制的）
// - 截图翻译：框选外文，在浮窗里看（右边出浮窗）/ 盖回原图（译文盖在原来的字上）——这一行本身是两张缩略图
// - 截图翻译时复制识别出的原文：识别出来进剪贴板（关着只记进剪贴板历史）；开着自动复制译文时，译文出来再换成译文
// - 翻译浮窗里的按键：↩ 翻译、⌘1 复制第一个结果、⌘Y 看历史
// 两个子页各钉一块（SubpageForm(preview:)），翻译服务子页同上：
// - 查词与朗读：系统词典的释义卡、大模型按词典回答（读音、词性、例句）、「词典」里把英汉词典拖到最前、单词发音、朗读速度
//   （后两行行里另有试听按钮，真的放：Speaker）
// - 翻译历史：记不记、最多保留（时间轴）、导出和清空
// 「高级…」和服务详情页的放进行尾 ⓘ 的弹出框（D7）：面板大小、接起换行（前后对照）、服务的启用、附加要求。
// 一切是摆出来的：不读剪贴板、不读真的历史、不联网翻译、不写偏好；每一段读它那一行的偏好，改了当场变。

import SwiftUI

/// 翻译页（含三个子页）停在哪一行时舞台换成什么（PreviewScene.translate）
enum TranslatePreview: Hashable {
  case languages, services, copy, autoCopy, overlay, copyRecognized, keys
  case dictionary, wordMode, dictionaryApp, pronunciation, speechSpeed
  case history, historyLimit, historyExport

  /// 一共几步（最后一步 = 静止帧）
  var last: Int {
    switch self {
    case .dictionary, .wordMode, .historyLimit, .services: 1
    case .languages, .overlay, .dictionaryApp, .pronunciation: 2
    default: 3
    }
  }

  /// 走完这一步停多久（毫秒）：按键按下去、松开那一下短
  func delay(after step: Int) -> Int {
    switch (self, step) {
    case (.copy, 1), (.copy, 2): 300
    case (.speechSpeed, 1), (.speechSpeed, 2): 700
    default: step < last ? 1100 : 1600
    }
  }
}

/// 舞台上翻译那几段画什么（PreviewStage 给 step；静止帧 = 最后一步）
struct TranslatePreviewSketch: View {
  let scene: TranslatePreview
  let step: Int
  @AppStorage(Prefs.translateFirst) private var first = Lang.zhHans.rawValue
  @AppStorage(Prefs.translateSecond) private var second = Lang.en.rawValue
  @AppStorage(Prefs.translateCopyToTranslate) private var copyToTranslate = false
  @AppStorage(Prefs.translateCopyTwice) private var copyTwice = false
  @AppStorage(Prefs.translateAutoCopy) private var autoCopy = false
  @AppStorage(Prefs.translateScreenshotOverlay) private var overlay = false
  @AppStorage(Prefs.translateCopyRecognized) private var copyRecognized = false
  @AppStorage(Prefs.translateSystemDictionary) private var systemDictionary = true
  @AppStorage(Prefs.translateWordMode) private var wordMode = true
  @AppStorage(Prefs.translateWordRecording) private var wordRecording = true
  @AppStorage(Prefs.translateWordAccent) private var wordAccent = "us"
  @AppStorage(Prefs.translateSpeechSpeed) private var speechSpeed = 1.0
  @AppStorage(Prefs.translateHistoryEnabled) private var historyEnabled = true
  @AppStorage(Prefs.translateHistoryLimit) private var historyLimit = 5000
  /// 服务列表（翻译页和翻译服务子页注入）：卡片照开着的服务、按列表的顺序画
  @Environment(TranslateServiceStore.self) private var services: TranslateServiceStore?

  var body: some View {
    Group {
      switch scene {
      case .languages: languagesStage
      case .services: servicesStage
      case .copy: copyStage
      case .autoCopy: autoCopyStage
      case .overlay: overlayStage
      case .copyRecognized: copyRecognizedStage
      case .keys: keysStage
      case .dictionary: dictionaryStage
      case .wordMode: wordModeStage
      case .dictionaryApp: dictionaryAppStage
      case .pronunciation: pronunciationStage
      case .speechSpeed: speechSpeedStage
      case .history: historyStage
      case .historyLimit: historyLimitStage
      case .historyExport: historyExportStage
      }
    }
    // 改一项时从原来的样子滑到新的样子
    .animation(
      Style.Motion.settle.curve,
      value: [
        first, second, "\(copyToTranslate)", "\(copyTwice)", "\(autoCopy)", "\(overlay)",
        "\(copyRecognized)", "\(systemDictionary)", "\(wordMode)", "\(wordRecording)", wordAccent,
        "\(speechSpeed)", "\(historyEnabled)", "\(historyLimit)",
      ])
  }

  private typealias Card = TranslateSketchCard

  /// 舞台底下那一行说明
  private static func caption(_ text: Text) -> some View {
    StageCaption(text: text).stageSpot { CGPoint(x: $0.width / 2, y: $0.height - 10) }
  }

  /// 浮窗贴着舞台上沿（上沿 9）：给浮窗多高，交回中心的纵坐标
  nonisolated private static func top(_ height: CGFloat) -> CGFloat { 9 + height / 2 }

  // MARK: 主页面

  /// 原文是第一语言 → 译成第二语言；第 2 步换成别的语言的原文 → 译成第一语言
  private var languagesStage: some View {
    let other = step >= 2
    let firstName = Lang(rawValue: first)?.title ?? first
    let secondName = Lang(rawValue: second)?.title ?? second
    let caption: Text =
      other
      ? .demoCaption(String(localized: "原文是别的语言"), result: String(localized: "译成\(firstName)"))
      : .demoCaption(
        String(localized: "原文是\(firstName)"), result: String(localized: "译成\(secondName)"))
    let height = TranslateSketchPanel.height([Card.plainHeight])
    return StagePlace {
      TranslateSketchPanel(
        sourceBadge: other ? .other : .first,
        cards: step >= 1 ? [Card(badge: other ? .first : .second)] : [],
        width: 200, height: height
      )
      .stageSpot { CGPoint(x: $0.width / 2, y: 48) }
      Self.caption(caption)
    }
  }

  /// 开着的服务按列表顺序各出一张卡（最多画三张）
  private var servicesStage: some View {
    let enabled = Array((services?.enabled ?? []).prefix(3))
    let height = TranslateSketchPanel.height(Array(repeating: Card.plainHeight, count: 3))
    let caption: Text =
      enabled.isEmpty
      ? Text("一个都没开").foregroundStyle(.secondary)
      : .demoCaption(String(localized: "开着的服务"), result: String(localized: "按顺序各出一张卡"))
    return StagePlace {
      TranslateSketchPanel(
        cards: step >= 1 ? enabled.map { Card(service: $0) } : [], width: 200, height: height
      )
      .stageSpot { CGPoint(x: $0.width / 2, y: Self.top(height)) }
      Self.caption(caption)
    }
  }

  /// 复制即译三档：关着按 ⌘C 没反应；每次复制按一下就弹；连按两下第二下才弹
  private var copyStage: some View {
    let mode: TranslateTab.CopyMode = copyToTranslate ? .every : copyTwice ? .twice : .off
    let shown =
      switch mode {
      case .off: false
      case .every: step >= 1
      case .twice: step >= 3
      }
    let held = step == 1 || (mode == .twice && step == 3)
    let caption: Text =
      switch mode {
      case .off: .demoCaption(String(localized: "复制即译"), result: nil, unset: .off)
      case .every:
        .demoCaption(String(localized: "复制外文"), result: String(localized: "弹出译文"))
      case .twice:
        .demoCaption(String(localized: "连按两下 ⌘C"), result: String(localized: "弹出译文"))
      }
    let height = TranslateSketchPanel.height([Card.plainHeight, Card.plainHeight])
    return StagePlace {
      SketchSelectedDocument().stageSpot { CGPoint(x: max($0.width * 0.24, 66), y: 50) }
      DemoKeyCombo(keys: ["⌘", "C"], held: held, lit: held && shown)
        .scaleEffect(0.85)
        .stageSpot { CGPoint(x: $0.width * 0.46, y: 50) }
      if shown {
        TranslateSketchPanel(cards: [Card(), Card(lines: [0.6, 0.35])], height: height)
          .transition(.scale(scale: 0.94).combined(with: .opacity))
          .stageSpot { CGPoint(x: min($0.width * 0.73, $0.width - 90), y: Self.top(height)) }
      }
      Self.caption(caption)
    }
  }

  /// 译文出来：开着时放进剪贴板（剪贴板那一块换成品牌色的译文、闪一下），关着时剪贴板里还是原来复制的
  private var autoCopyStage: some View {
    let copied = autoCopy && step >= 2
    let caption: Text =
      autoCopy
      ? .demoCaption(String(localized: "译文出来"), result: String(localized: "放进剪贴板"))
      : .demoCaption(String(localized: "自动复制译文"), result: nil, unset: .off)
    let height = TranslateSketchPanel.height([Card.plainHeight])
    return StagePlace {
      TranslateSketchPanel(
        cards: [Card(body: step >= 1 ? .plain : .streaming, copied: copied)], height: height
      )
      .stageSpot { CGPoint(x: max($0.width * 0.38, 95), y: Self.top(height) + 10) }
      Image(systemName: "arrow.right").font(.system(size: 12, weight: .bold))
        .foregroundStyle(copied ? AnyShapeStyle(Style.brand) : AnyShapeStyle(.tertiary))
        .stageSpot { size in
          let left = max(size.width * 0.38, 95) + 85
          let right = min(size.width * 0.74, size.width - 55) - 46
          return CGPoint(x: (left + right) / 2, y: 46)
        }
      SketchClipChip(content: copied ? .translation : .source, flash: copied && step == 2)
        .stageSpot { CGPoint(x: min($0.width * 0.74, $0.width - 55), y: 46) }
      Self.caption(caption)
    }
  }

  /// 截图翻译：框选一块外文，在浮窗里看（右边弹出浮窗）/ 盖回原图（字换成译文，下面是截图工具栏）
  private var overlayStage: some View {
    let covers = overlay
    let done = step >= 2
    let caption: Text =
      covers
      ? .demoCaption(String(localized: "框选外文"), result: String(localized: "译文盖回原图"))
      : .demoCaption(String(localized: "框选外文"), result: String(localized: "在浮窗里看译文"))
    let height = TranslateSketchPanel.height([Card.plainHeight, Card.plainHeight])
    return StagePlace {
      SketchShot(selected: step >= 1, covered: covers && done)
        .stageSpot { CGPoint(x: covers ? $0.width / 2 : max($0.width * 0.3, 86), y: 42) }
      if covers, done {
        SketchShotToolbar()
          .transition(.opacity.combined(with: .offset(y: -4)))
          .stageSpot { CGPoint(x: $0.width / 2, y: 86) }
      }
      if !covers, done {
        TranslateSketchPanel(cards: [Card(), Card(lines: [0.6, 0.4])], height: height)
          .transition(.scale(scale: 0.94).combined(with: .opacity))
          .stageSpot { CGPoint(x: min($0.width * 0.7, $0.width - 90), y: Self.top(height)) }
      }
      Self.caption(caption)
    }
    .animation(Style.Motion.glide.curve, value: covers)
  }

  /// 截图翻译时复制识别出的原文：扫一遍，识别出来的字开着时进剪贴板（剪贴板历史两种都记）；开着自动复制译文的，
  /// 第 3 步剪贴板换成译文
  private var copyRecognizedStage: some View {
    let landed = step >= 2
    let swapped = copyRecognized && autoCopy && step >= 3
    let caption: Text =
      if swapped {
        .demoCaption(String(localized: "译文出来"), result: String(localized: "剪贴板换成译文"))
      } else if copyRecognized {
        .demoCaption(String(localized: "识别出的原文"), result: String(localized: "放进剪贴板"))
      } else {
        .demoCaption(String(localized: "识别出的原文"), result: String(localized: "只记进剪贴板历史"))
      }
    let clip: SketchClipChip.Content =
      copyRecognized && landed ? (swapped ? .translation : .source) : .none
    return StagePlace {
      SketchShot(selected: true, covered: false, scan: step == 1)
        .stageSpot { CGPoint(x: max($0.width * 0.32, 86), y: 46) }
      SketchClipChip(content: clip, flash: copyRecognized && (step == 2 || (swapped && step == 3)))
        .stageSpot { CGPoint(x: min($0.width * 0.7, $0.width - 55), y: 28) }
      SketchClipChip(content: .history(landed ? 2 : 1), flash: step == 2)
        .stageSpot { CGPoint(x: min($0.width * 0.7, $0.width - 55), y: 70) }
      Self.caption(caption)
    }
  }

  /// 浮窗里的按键：↩ 出结果，⌘1 复制第一张（打勾、闪一下），⌘Y 换成翻译历史
  private var keysStage: some View {
    let keys = step >= 3 ? ["⌘", "Y"] : step >= 2 ? ["⌘", "1"] : ["↩"]
    let caption: Text =
      if step >= 3 {
        .demoCaption(String(localized: "按 ⌘Y"), result: String(localized: "看翻译历史"))
      } else if step >= 2 {
        .demoCaption(String(localized: "按 ⌘1"), result: String(localized: "复制第一个结果"))
      } else {
        .demoCaption(String(localized: "按 ↩"), result: String(localized: "翻译"))
      }
    let height = TranslateSketchPanel.height([Card.plainHeight, Card.plainHeight])
    let listHeight = SketchPanel.height(rows: 3)
    return StagePlace {
      DemoKeyCombo(keys: keys, held: step >= 1, lit: step >= 1)
        .scaleEffect(0.85)
        .id(keys)
        .transition(.opacity)
        .stageSpot { CGPoint(x: max($0.width * 0.3, 60), y: 46) }
      if step >= 3 {
        SketchPanel(
          rows: [TranslateRows.history, TranslateRows.starred, TranslateRows.history2], slots: 3,
          width: 170
        )
        .transition(.opacity)
        .stageSpot { CGPoint(x: min($0.width * 0.62, $0.width - 90), y: Self.top(listHeight)) }
      } else {
        TranslateSketchPanel(
          cards: step >= 1
            ? [Card(copied: step == 2, flash: step == 2), Card(lines: [0.6, 0.35])] : [],
          height: height
        )
        .transition(.opacity)
        .stageSpot { CGPoint(x: min($0.width * 0.62, $0.width - 90), y: Self.top(height)) }
      }
      Self.caption(caption)
    }
  }

  // MARK: 查词与朗读

  /// 查单个词：开着时最上面多一张系统词典的释义卡
  private var dictionaryStage: some View {
    let caption: Text =
      systemDictionary
      ? .demoCaption(String(localized: "查单个词"), result: String(localized: "先列系统词典的释义"))
      : .demoCaption(String(localized: "系统词典的释义"), result: nil, unset: .off)
    let height = TranslateSketchPanel.height([Card.tallHeight, Card.plainHeight])
    let cards: [Card] =
      step >= 1
      ? (systemDictionary
        ? [Card.dictionary(), Card(lines: [0.3, 0.2])] : [Card(lines: [0.3, 0.2])])
      : []
    return StagePlace {
      TranslateSketchPanel(source: .word, cards: cards, width: 200, height: height)
        .stageSpot { CGPoint(x: $0.width / 2, y: Self.top(height)) }
      Self.caption(caption)
    }
  }

  /// 大模型按词典回答：开着时卡片里有读音、词性、例句三行；关着只给一行译文
  private var wordModeStage: some View {
    let caption: Text =
      wordMode
      ? .demoCaption(String(localized: "查单个词"), result: String(localized: "读音、词性和例句"))
      : .demoCaption(String(localized: "查单个词"), result: String(localized: "只给译文"))
    let height = TranslateSketchPanel.height([Card.tallHeight])
    return StagePlace {
      TranslateSketchPanel(
        source: .word,
        cards: step >= 1 ? [Card(body: wordMode ? .word : .plain, lines: [0.3, 0.2])] : [],
        width: 200, height: height
      )
      .stageSpot { CGPoint(x: $0.width / 2, y: Self.top(height) + 8) }
      Self.caption(caption)
    }
  }

  /// 「词典」里把英汉词典拖到最前：释义卡里的字跟着换成那本词典的（同一个颜色）
  private var dictionaryAppStage: some View {
    let height = TranslateSketchPanel.height([Card.tallHeight])
    return StagePlace {
      TranslateSketchPanel(
        source: .word, cards: [Card.dictionary(bilingual: step >= 2)], height: height
      )
      .stageSpot { CGPoint(x: max($0.width * 0.32, 95), y: Self.top(height) + 8) }
      SketchDictionaryWindow(bilingualFirst: step >= 1)
        .stageSpot { CGPoint(x: min($0.width * 0.7, $0.width - 70), y: 48) }
      Self.caption(
        .demoCaption(String(localized: "英汉词典拖到最前"), result: String(localized: "显示中文释义")))
    }
  }

  /// 单词发音：点读音旁的喇叭，真人（人像）/ 系统声音（电脑）念出来；美音点第一个、英音点第二个
  private var pronunciationStage: some View {
    let voice = TranslateTab.WordVoice(recording: wordRecording, accent: wordAccent)
    let accent = voice.accent == "uk" ? 1 : 0
    let height = TranslateSketchPanel.height([Card.tallHeight])
    // 指尖落在第几枚读音的喇叭上（相对浮窗中心）：卡片的字从浮窗左沿往里 24，一枚 34 宽、隔 6，喇叭在它右边 12；
    // 纵向是浮窗上沿 17 + 内边距 4 + 原文 14 + 3 + 卡片内边距 4.5 + 词头 4 + 4 + 半枚 5
    let tipX: CGFloat = -85 + 24 + 17 + 12 + CGFloat(accent) * 40
    return StagePlace {
      TranslateSketchPanel(
        source: .word, cards: [Card(body: .phonetics(playing: step >= 1 ? accent : nil))],
        height: height
      )
      .stageSpot { CGPoint(x: max($0.width * 0.36, 95), y: Self.top(height) + 8) }
      StageCursor()
        .scaleEffect(step == 1 ? 0.88 : 1, anchor: .topLeading)
        .stageSpot { CGPoint(x: max($0.width * 0.36, 95) + tipX + 5, y: 57 + 7) }
      HStack(spacing: 10) {
        Image(systemName: voice.recording ? "person.fill" : "laptopcomputer")
          .font(.system(size: 20, weight: .medium))
          .foregroundStyle(step >= 1 ? AnyShapeStyle(Style.brand) : AnyShapeStyle(.secondary))
          .frame(width: 30)
          .contentTransition(.opacity)
        DemoSpeakerWaves(wave: step >= 2 ? 3 : (step >= 1 ? 2 : 0))
      }
      .stageSpot { CGPoint(x: min($0.width * 0.72, $0.width - 60), y: 46) }
      Self.caption(
        .demoCaption(String(localized: "点单词的喇叭"), result: String(localized: voice.title)))
    }
  }

  /// 朗读速度：点喇叭，品牌色一段段往后读；越快每一步读得越远，0.6× 演完一轮才读一半
  private var speechSpeedStage: some View {
    let speed = Speaker.speed(speechSpeed)
    let read = min(1, Double(step) * 0.34 * speed)
    let caption: Text =
      speed == 1
      ? .demoCaption(String(localized: "点喇叭"), result: String(localized: "按正常速度朗读"))
      : .demoCaption(
        String(localized: "点喇叭"), result: String(localized: "按 \(speed.formatted())× 朗读"))
    let height = TranslateSketchPanel.height([Card.plainHeight])
    return StagePlace {
      TranslateSketchPanel(cards: [Card(body: .reading(read))], width: 200, height: height)
        .stageSpot { CGPoint(x: max($0.width * 0.38, 105), y: Self.top(height) + 12) }
      DemoSpeakerWaves(wave: step == 0 ? 0 : min(3, step + 1))
        .stageSpot { CGPoint(x: min($0.width * 0.72, $0.width - 50), y: 46) }
      Self.caption(caption)
    }
  }

  // MARK: 翻译历史

  /// 翻译一次：开着时那一条落进历史最上面（闪一下）；关着历史不变
  private var historyStage: some View {
    let recorded = historyEnabled && step >= 2
    let caption: Text =
      historyEnabled
      ? .demoCaption(String(localized: "翻译一次"), result: String(localized: "记进翻译历史"))
      : .demoCaption(String(localized: "记录翻译历史"), result: nil, unset: .off)
    let height = TranslateSketchPanel.height([Card.plainHeight])
    let base = [TranslateRows.history, TranslateRows.starred, TranslateRows.history2]
    return StagePlace {
      TranslateSketchPanel(
        cards: [Card(body: step >= 1 ? .plain : .streaming, flash: recorded && step == 2)],
        height: height
      )
      .stageSpot { CGPoint(x: max($0.width * 0.3, 95), y: Self.top(height) + 10) }
      Image(systemName: "arrow.right").font(.system(size: 12, weight: .bold))
        .foregroundStyle(recorded ? AnyShapeStyle(Style.brand) : AnyShapeStyle(.tertiary))
        .stageSpot { CGPoint(x: $0.width / 2, y: 46) }
      SketchPanel(
        rows: recorded ? [TranslateRows.fresh] + base : base, selected: recorded ? 0 : nil,
        flash: recorded && step == 2, slots: 4, width: 160
      )
      .stageSpot {
        CGPoint(x: min($0.width * 0.7, $0.width - 85), y: 9 + SketchPanel.height(rows: 4) / 2)
      }
      Self.caption(caption)
    }
  }

  /// 最多保留：超过条数，最旧的普通记录删掉，收藏的留着；不限没有虚线
  private var historyLimitStage: some View {
    let drops =
      switch historyLimit {
      case 0: 0
      case ...1000: 3
      default: 2
      }
    let count = String(localized: "\(historyLimit) 条")
    let caption: Text =
      historyLimit == 0
      ? .demoCaption(String(localized: "历史不限"), result: String(localized: "都留着"))
      : .demoCaption(String(localized: "超过 \(count)"), result: String(localized: "删掉，收藏留着"))
    return StagePlainCanvas(caption: caption) {
      DemoTimeline(
        entries: ClipboardPreviewSketch.entries(dropping: drops), shift: step >= 1 ? 1 : 0,
        showsCutoff: historyLimit != 0
      )
      .frame(maxWidth: 420)
    }
  }

  /// 导出：一份文件飞进文件夹；清空：普通的都落进废纸篓，收藏的留着
  private var historyExportStage: some View {
    let clearing = step >= 2
    let caption: Text =
      clearing
      ? .demoCaption(String(localized: "清空翻译历史…"), result: String(localized: "收藏的留着"))
      : .demoCaption(String(localized: "导出…"), result: String(localized: "存成文件"))
    return StagePlainCanvas(caption: caption) {
      if clearing {
        DemoTimeline(
          entries: ClipboardPreviewSketch.entries(dropping: 6, starred: [1, 4]),
          shift: step >= 3 ? 1 : 0, showsCutoff: false
        )
        .frame(maxWidth: 420)
        .transition(.opacity)
      } else {
        DemoFolderDrop(artifact: .document, progress: step >= 1 ? 1 : 0)
          .frame(maxWidth: 360)
          .transition(.opacity)
      }
    }
  }
}

/// 翻译历史里摆出来的几行（行首色块是翻译的家族色）
private enum TranslateRows {
  static let history = SketchPanel.Row(
    tile: Style.Family.translate, symbol: "text.bubble.fill", width: 0.5)
  static let history2 = SketchPanel.Row(
    tile: Style.Family.translate, symbol: "text.bubble.fill", width: 0.34)
  static let starred = SketchPanel.Row(
    tile: Style.Family.translate, symbol: "text.bubble.fill", width: 0.42, badge: "star.fill")
  static let fresh = SketchPanel.Row(
    tile: Style.Family.translate, symbol: "text.bubble.fill", width: 0.46)
}

// MARK: 摆出来的浮窗和卡片

/// 卡角上标的是哪种语言：① 第一语言、② 第二语言、地球 = 别的语言（说明里写语言名）
enum TranslateSketchBadge {
  case first, second, other

  var symbol: String {
    switch self {
    case .first: "1.circle.fill"
    case .second: "2.circle.fill"
    case .other: "globe"
    }
  }

  var color: Color {
    switch self {
    case .first: Style.brand
    case .second: Color(nsColor: .systemBlue)
    case .other: .secondary
    }
  }
}

/// 浮窗里的一张卡：行首服务色块（或真的服务图标）+ 几道字
struct TranslateSketchCard {
  enum Body {
    /// 译文两道字；streaming = 还在出字（只有半道）
    case plain, streaming
    /// 系统词典的释义：词头 + 两条义项（bilingual = 英汉词典的中文释义，字是品牌色）
    case dictionary(bilingual: Bool)
    /// 大模型按词典回答：读音、词性、例句三行
    case word
    /// 单词卡第一行的两个读音（美、英）各带喇叭；playing = 正在念第几个
    case phonetics(playing: Int?)
    /// 朗读中：品牌色从头读到 read（0…1）
    case reading(Double)
    /// 照附加要求改过的译文（形状不同、品牌色）
    case rewritten
    /// 讲解外文句子：一道译文 + 一排重点词（强调色的词 + 一道释义）+ 一道句型
    case explained
  }

  var tile: Color = Style.Family.translate
  var symbol = "text.bubble.fill"
  /// 真的服务（翻译服务那一段）：画它的图标
  var service: TranslateService? = nil
  var body: Body = .plain
  var lines: [CGFloat] = [0.7, 0.45]
  var badge: TranslateSketchBadge? = nil
  /// 刚复制：右上角打勾
  var copied = false
  /// 底色闪一下（刚换上、刚复制）
  var flash = false

  nonisolated static let plainHeight: CGFloat = 19
  nonisolated static let tallHeight: CGFloat = 31

  var height: CGFloat {
    switch body {
    case .dictionary, .word, .phonetics, .explained: Self.tallHeight
    default: Self.plainHeight
    }
  }

  /// 系统词典的释义卡（书本色块，同 DictionaryCardView）
  static func dictionary(bilingual: Bool = false) -> Self {
    Self(
      tile: Color(nsColor: .systemBrown), symbol: "book.closed.fill",
      body: .dictionary(bilingual: bilingual))
  }
}

/// 一块缩小的翻译浮窗：上面一格原文（一句 / 一个词，角上可标语言），下面几张卡；高度固定、内容贴上沿（换卡片时不上下跳）
struct TranslateSketchPanel: View {
  enum Source { case sentence, word, none }

  var source: Source = .sentence
  var sourceBadge: TranslateSketchBadge? = nil
  var cards: [TranslateSketchCard] = []
  var width: CGFloat = 170
  let height: CGFloat

  nonisolated static let sourceHeight: CGFloat = 14

  /// 放得下这几张卡的高（摆在舞台上时算位置用：stageSpot 在排版时调，不在主线程隔离里）
  nonisolated static func height(_ cards: [CGFloat], source: Bool = true) -> CGFloat {
    8 + (source ? sourceHeight + 3 : 0) + cards.reduce(0, +)
      + CGFloat(max(cards.count - 1, 0)) * 3
  }

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: 8, style: .continuous)
    VStack(alignment: .leading, spacing: 3) {
      if source != .none { sourceBox }
      ForEach(cards.indices, id: \.self) { index in
        TranslateSketchCardView(card: cards[index]).transition(.opacity)
      }
    }
    .padding(4)
    .frame(width: width, height: height, alignment: .top)
    .background(.regularMaterial, in: shape)
    .clipShape(shape)
    .overlay(shape.hairlineBorder())
    .shadow(color: .black.opacity(0.22), radius: 6, y: 3)
  }

  /// 原文那一格：一道字（一个词是短而深的一道），右边可标语言
  private var sourceBox: some View {
    HStack(spacing: 4) {
      Capsule().fill(.primary.opacity(source == .word ? 0.55 : 0.32))
        .frame(width: source == .word ? 24 : 92, height: source == .word ? 4 : 3)
      Rectangle().fill(Style.brand).frame(width: 1, height: 8)
      Spacer(minLength: 0)
      if let sourceBadge {
        Image(systemName: sourceBadge.symbol).font(.system(size: 8, weight: .bold))
          .foregroundStyle(sourceBadge.color)
          .contentTransition(.opacity)
      }
    }
    .padding(.horizontal, 6)
    .frame(height: Self.sourceHeight)
    .background(.primary.opacity(0.06), in: RoundedRectangle(cornerRadius: 4, style: .continuous))
  }
}

private struct TranslateSketchCardView: View {
  let card: TranslateSketchCard

  var body: some View {
    HStack(alignment: .top, spacing: 5) {
      Group {
        if let service = card.service {
          ServiceTile(service: service, size: 10)
        } else {
          KindTile(symbol: card.symbol, color: card.tile, size: 10)
        }
      }
      content
      Spacer(minLength: 0)
    }
    .padding(.horizontal, 5)
    .padding(.vertical, 4.5)
    .frame(height: card.height, alignment: .top)
    .background(
      RoundedRectangle(cornerRadius: 4, style: .continuous)
        .fill(card.flash ? Style.brand.opacity(0.22) : Color.primary.opacity(0.05))
    )
    .overlay(alignment: .topTrailing) {
      Group {
        if card.copied {
          Image(systemName: "checkmark.circle.fill").foregroundStyle(Style.brand)
            .transition(.scale.combined(with: .opacity))
        } else if let badge = card.badge {
          Image(systemName: badge.symbol).foregroundStyle(badge.color)
            .contentTransition(.opacity)
        }
      }
      .font(.system(size: 8, weight: .bold))
      .padding(4)
    }
  }

  @ViewBuilder private var content: some View {
    switch card.body {
    case .plain:
      lines(card.lines, color: .primary)
    case .streaming:
      lines([card.lines[0] * 0.5], color: .primary)
    case .rewritten:
      lines([0.85, 0.3], color: Style.brand)
    case .explained:
      VStack(alignment: .leading, spacing: 3) {
        Capsule().fill(.primary.opacity(0.3)).frame(width: 70, height: 3)
        HStack(spacing: 6) {
          ForEach([12.0, 16, 10], id: \.self) { width in
            HStack(spacing: 2) {
              Capsule().fill(Style.brand.opacity(0.45)).frame(width: 11, height: 5)
              Capsule().fill(.primary.opacity(0.2)).frame(width: width, height: 3)
            }
          }
        }
        HStack(spacing: 3) {
          Image(systemName: "quote.opening").font(.system(size: 5, weight: .bold))
            .foregroundStyle(.secondary)
          Capsule().fill(.primary.opacity(0.14)).frame(width: 64, height: 3)
        }
        .frame(height: 5)
      }
    case .dictionary(let bilingual):
      VStack(alignment: .leading, spacing: 3) {
        Capsule().fill(.primary.opacity(0.5)).frame(width: 30, height: 4)
        sense(width: 70, bilingual: bilingual)
        sense(width: 52, bilingual: bilingual)
      }
    case .word:
      VStack(alignment: .leading, spacing: 3) {
        HStack(spacing: 3) {
          Image(systemName: "speaker.wave.2.fill").font(.system(size: 5.5, weight: .bold))
            .foregroundStyle(Style.brand)
          Capsule().fill(.primary.opacity(0.3)).frame(width: 26, height: 3)
        }
        .frame(height: 5)
        HStack(spacing: 3) {
          Capsule().fill(Style.brand.opacity(0.45)).frame(width: 9, height: 5)
          Capsule().fill(.primary.opacity(0.24)).frame(width: 60, height: 3)
        }
        HStack(spacing: 3) {
          Image(systemName: "quote.opening").font(.system(size: 5, weight: .bold))
            .foregroundStyle(.secondary)
          Capsule().fill(.primary.opacity(0.14)).frame(width: 72, height: 3)
        }
        .frame(height: 5)
      }
    case .phonetics(let playing):
      VStack(alignment: .leading, spacing: 4) {
        Capsule().fill(.primary.opacity(0.5)).frame(width: 30, height: 4)
        HStack(spacing: 6) {
          ForEach(0..<2, id: \.self) { index in
            let on = playing == index
            HStack(spacing: 2) {
              Capsule().fill(.primary.opacity(0.3)).frame(width: 18, height: 3)
              Image(systemName: "speaker.wave.2.fill").font(.system(size: 6, weight: .bold))
                .foregroundStyle(on ? AnyShapeStyle(Style.onBrand) : AnyShapeStyle(Style.brand))
            }
            .padding(.horizontal, 3)
            .frame(width: 34, height: 10)
            .background(
              on ? Style.brand : Color.primary.opacity(0.06),
              in: RoundedRectangle(cornerRadius: 3, style: .continuous))
          }
        }
        Capsule().fill(.primary.opacity(0.2)).frame(width: 60, height: 3)
      }
    case .reading(let read):
      // 两道字一共读到 read：前一道读满了才读后一道
      let widths = card.lines.map { 100 * $0 }
      let filled = read * widths.reduce(0, +)
      VStack(alignment: .leading, spacing: 4) {
        ForEach(widths.indices, id: \.self) { index in
          let before = widths.prefix(index).reduce(0, +)
          Capsule().fill(.primary.opacity(0.2)).frame(width: widths[index], height: 3)
            .overlay(alignment: .leading) {
              Capsule().fill(Style.brand)
                .frame(width: max(0, min(widths[index], filled - before)), height: 3)
            }
        }
      }
    }
  }

  private func lines(_ widths: [CGFloat], color: Color) -> some View {
    VStack(alignment: .leading, spacing: 4) {
      ForEach(widths.indices, id: \.self) { index in
        Capsule().fill(color.opacity(index == 0 ? 0.3 : 0.18))
          .frame(width: 100 * widths[index], height: 3)
      }
    }
  }

  /// 一条义项：词性小胶囊 + 一道释义（英汉词典的中文释义是品牌色，同「词典」窗口里那本词典）
  private func sense(width: CGFloat, bilingual: Bool) -> some View {
    HStack(spacing: 3) {
      Capsule().fill(Color(nsColor: .systemBrown).opacity(0.5)).frame(width: 9, height: 5)
      Capsule().fill(bilingual ? Style.brand.opacity(0.7) : Color.primary.opacity(0.24))
        .frame(width: width, height: 3)
    }
  }
}

/// 一扇文档窗口，中间一行字选中了（复制即译复制的那一段）
private struct SketchSelectedDocument: View {
  var body: some View {
    VStack(alignment: .leading, spacing: 5) {
      HStack(spacing: 2.5) {
        ForEach(0..<3, id: \.self) { _ in Circle().fill(.black.opacity(0.16)).frame(width: 4) }
      }
      .padding(.bottom, 2)
      Capsule().fill(.black.opacity(0.16)).frame(width: 72, height: 3)
      Capsule().fill(.black.opacity(0.5)).frame(width: 60, height: 3)
        .padding(2)
        .background(Style.brand.opacity(0.3), in: RoundedRectangle(cornerRadius: 2))
      Capsule().fill(.black.opacity(0.16)).frame(width: 54, height: 3)
    }
    .padding(8)
    .frame(width: 116, height: 70, alignment: .topLeading)
    .background(ThumbnailBlock(radius: 5))
  }
}

/// 剪贴板 / 剪贴板历史里的一块：色块 + 两道字。原文是深灰、译文是品牌色；历史那块是几行
struct SketchClipChip: View {
  enum Content: Equatable {
    /// 剪贴板里：没换过 / 原文 / 译文
    case none, source, translation
    /// 剪贴板历史：几行
    case history(Int)
  }

  let content: Content
  var flash = false

  var body: some View {
    HStack(alignment: .top, spacing: 6) {
      if case .history = content {
        KindTile(symbol: "clock.fill", color: Style.Family.general, size: 14)
      } else {
        KindTile(symbol: "doc.on.clipboard.fill", color: Style.Family.clipboard, size: 14)
      }
      VStack(alignment: .leading, spacing: 4) {
        switch content {
        case .history(let rows):
          ForEach(0..<rows, id: \.self) { index in
            Capsule().fill(.black.opacity(index == 0 && rows > 1 ? 0.4 : 0.16))
              .frame(width: index == 0 ? 44 : 36, height: 3)
              .transition(.move(edge: .top).combined(with: .opacity))
          }
        default:
          Capsule().fill(ink(first: true)).frame(width: content == .none ? 30 : 46, height: 3)
          Capsule().fill(ink(first: false)).frame(width: content == .none ? 22 : 34, height: 3)
        }
      }
      .padding(.top, 2)
    }
    .padding(8)
    .frame(width: 96, height: 36, alignment: .topLeading)
    .background(ThumbnailBlock(radius: 5))
    .overlay(
      RoundedRectangle(cornerRadius: 5, style: .continuous)
        .fill(Style.brand.opacity(flash ? 0.2 : 0))
    )
  }

  /// 剪贴板里那两道字的颜色：译文品牌色、原文深灰、没换过的淡灰
  private func ink(first: Bool) -> Color {
    switch content {
    case .translation: Style.brand.opacity(first ? 0.75 : 0.45)
    case .source: .black.opacity(first ? 0.4 : 0.22)
    default: .black.opacity(first ? 0.14 : 0.08)
    }
  }
}

/// 截下来的一块：浅底上三行外文（深色字条），框选时外面一圈品牌粉；盖回原图时字条换成品牌色的译文；scan = 识字时一道线扫过
struct SketchShot: View {
  var selected: Bool
  var covered: Bool
  var scan = false
  var size = CGSize(width: 150, height: 62)

  var body: some View {
    let widths: [CGFloat] = covered ? [0.5, 0.66, 0.4] : [0.72, 0.56, 0.64]
    ZStack(alignment: .leading) {
      ThumbnailBlock(radius: 4)
      VStack(alignment: .leading, spacing: 9) {
        ForEach(widths.indices, id: \.self) { index in
          Capsule().fill(covered ? Style.brand.opacity(0.75) : Color.black.opacity(0.55))
            .frame(width: (size.width - 30) * widths[index], height: 4)
        }
      }
      .padding(.leading, 15)
      Rectangle().fill(Style.brand).frame(width: 2)
        .offset(x: scan ? size.width - 2 : 0)
        .opacity(scan ? 1 : 0)
    }
    .frame(width: size.width, height: size.height)
    .clipShape(RoundedRectangle(cornerRadius: 4, style: .continuous))
    .overlay {
      if selected {
        Rectangle().strokeBorder(Style.brand, lineWidth: 1).padding(-4)
          .transition(.opacity)
      }
    }
  }
}

/// 截图工具栏（盖回原图时译文留在截图页里，接着标注、复制、保存）
private struct SketchShotToolbar: View {
  var body: some View {
    HStack(spacing: 9) {
      ForEach(["pencil.tip", "doc.on.doc", "square.and.arrow.down"], id: \.self) { symbol in
        Image(systemName: symbol).font(.system(size: 8, weight: .semibold))
      }
    }
    .foregroundStyle(.secondary)
    .padding(.horizontal, 9)
    .frame(height: 16)
    .background(.regularMaterial, in: Capsule())
    .overlay(Capsule().hairlineBorder())
  }
}

/// 「词典」App 的设置：一列词典，英汉那本（品牌色）从最下面挪到最前
private struct SketchDictionaryWindow: View {
  let bilingualFirst: Bool

  var body: some View {
    // 三本词典的顺序：0 是英汉那本
    let order = bilingualFirst ? [0, 1, 2] : [1, 2, 0]
    VStack(alignment: .leading, spacing: 5) {
      HStack(spacing: 2.5) {
        ForEach(0..<3, id: \.self) { _ in Circle().fill(.black.opacity(0.16)).frame(width: 4) }
      }
      ZStack(alignment: .topLeading) {
        ForEach(0..<3, id: \.self) { book in
          let bilingual = book == 0
          HStack(spacing: 4) {
            Image(systemName: "checkmark.square.fill").font(.system(size: 7))
              .foregroundStyle(bilingual ? Style.brand : .black.opacity(0.3))
            Image(systemName: "book.closed.fill").font(.system(size: 7))
              .foregroundStyle(bilingual ? Style.brand : Color(nsColor: .systemBrown).opacity(0.7))
            Capsule().fill(bilingual ? Style.brand.opacity(0.7) : .black.opacity(0.22))
              .frame(width: bilingual ? 52 : 44 - CGFloat(book) * 6, height: 3)
            Spacer(minLength: 0)
            Image(systemName: "line.3.horizontal").font(.system(size: 6))
              .foregroundStyle(.black.opacity(0.3))
          }
          .padding(.horizontal, 4)
          .frame(height: 12)
          .background(
            bilingual ? Style.brand.opacity(0.14) : .clear,
            in: RoundedRectangle(cornerRadius: 2, style: .continuous)
          )
          .offset(y: CGFloat(order.firstIndex(of: book) ?? 0) * 14)
        }
      }
      .frame(height: 40, alignment: .top)
    }
    .padding(7)
    .frame(width: 124, height: 70, alignment: .topLeading)
    .background(ThumbnailBlock(radius: 5))
  }
}

// MARK: 截图翻译那一行的缩略图

/// 截图翻译：在浮窗里看（截图旁边一扇小浮窗）/ 盖回原图（截图上的字换成品牌色的译文）
struct TranslateOverlayThumbnail: View {
  let overlay: Bool

  var body: some View {
    ThumbnailDesk {
      if overlay {
        shot(width: 46, height: 28, covered: true).offset(x: 13, y: 11)
      } else {
        shot(width: 34, height: 24, covered: false).offset(x: 5, y: 13)
        VStack(spacing: 2) {
          ForEach(0..<2, id: \.self) { index in
            RoundedRectangle(cornerRadius: 1.5, style: .continuous)
              .fill(index == 0 ? Style.brand.opacity(0.35) : Color.primary.opacity(0.12))
              .frame(height: 9)
          }
        }
        .padding(2.5)
        .frame(width: 26, height: 28, alignment: .top)
        .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 3, style: .continuous))
        .offset(x: 42, y: 9)
      }
    }
  }

  /// 一块截图：三行字（盖回的是品牌色），外面一圈品牌粉的框
  private func shot(width: CGFloat, height: CGFloat, covered: Bool) -> some View {
    VStack(alignment: .leading, spacing: 4) {
      ForEach([0.75, 0.55, 0.68], id: \.self) { fraction in
        Capsule().fill(covered ? Style.brand.opacity(0.8) : Color.black.opacity(0.5))
          .frame(width: (width - 10) * fraction, height: 2)
      }
    }
    .padding(.leading, 5)
    .frame(width: width, height: height, alignment: .leading)
    .background(ThumbnailBlock(radius: 1.5))
    .overlay(Rectangle().strokeBorder(Style.brand, lineWidth: 0.8).padding(-2))
  }
}

// MARK: ⓘ 弹出框里的（「高级…」、服务详情页）

/// 面板大小：拖左右两边改宽度，拖下边改最高多高（三张卡放不下的时候露出来）
struct TranslatePanelSizeDemo: View {
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 2, staged: staged) { step in
      DemoCanvas(caption: "拖浮窗的边 → 改宽度和最高多高") {
        // 不缩放（缩放不改排版的大小，会把下面那句说明挤出去）：窄一点、矮一点画，放不下的卡被浮窗下沿裁掉
        TranslateSketchPanel(
          cards: [
            TranslateSketchCard(), TranslateSketchCard(lines: [0.6, 0.35]),
            TranslateSketchCard(lines: [0.5, 0.3]),
          ],
          width: step >= 1 ? 170 : 130, height: step >= 2 ? 54 : 40
        )
        .overlay(alignment: step >= 2 ? .bottom : .trailing) {
          Image(systemName: step >= 2 ? "arrow.up.and.down" : "arrow.left.and.right")
            .font(.system(size: 9, weight: .bold))
            .foregroundStyle(Style.brand)
            .padding(3)
            .background(Circle().fill(Color(nsColor: .controlBackgroundColor)))
            .offset(x: step >= 2 ? 0 : 8, y: step >= 2 ? 4 : 0)
            .opacity(step == 0 ? 0 : 1)
        }
      }
    }
  }
}

/// 翻译前把换行接起来：PDF 里一行一断的原文，开着时接成一段再翻（译文两道长的），关着照断开的样子一行行翻（四道短的）
struct RemoveNewlinesDemo: View {
  let on: Bool
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 1, staged: staged) { step in
      let caption: Text = .demoCaption(
        String(localized: "PDF 里断开的行"),
        result: on ? String(localized: "接成一段再翻") : String(localized: "一行一行地翻"))
      VStack(spacing: 6) {
        HStack(spacing: 12) {
          // 原文：四道短字，每行末尾一个换行符
          VStack(alignment: .leading, spacing: 5) {
            ForEach([0.8, 0.9, 0.7, 0.5], id: \.self) { fraction in
              HStack(spacing: 2) {
                Capsule().fill(.black.opacity(0.45)).frame(width: 48 * fraction, height: 3)
                Image(systemName: "return").font(.system(size: 5, weight: .bold))
                  .foregroundStyle(
                    on ? AnyShapeStyle(Style.brand) : AnyShapeStyle(Color.black.opacity(0.35)))
              }
            }
          }
          .padding(8)
          .frame(width: 80, height: 58, alignment: .topLeading)
          .background(ThumbnailBlock(radius: 5))
          Image(systemName: "arrow.right").font(.system(size: 11, weight: .bold))
            .foregroundStyle(step >= 1 ? AnyShapeStyle(Style.brand) : AnyShapeStyle(.tertiary))
          // 译文：接起来的是两道长的，没接的是四道短的
          VStack(alignment: .leading, spacing: 5) {
            ForEach(on ? [0.95, 0.6] : [0.45, 0.55, 0.4, 0.3], id: \.self) { fraction in
              Capsule().fill(Style.brand.opacity(0.6)).frame(width: 84 * fraction, height: 3)
            }
          }
          .padding(8)
          .frame(width: 100, height: 58, alignment: .topLeading)
          .background(ThumbnailBlock(radius: 5))
          .opacity(step >= 1 ? 1 : 0)
        }
        .frame(maxHeight: .infinity)
        caption.font(.caption).lineLimit(1).minimumScaleFactor(0.85)
      }
      .padding(.vertical, 8)
    }
  }
}

/// 服务详情页「启用」：开着时浮窗里多一张它的卡（排在列表里的位置），关着时那里空着
struct ServiceEnableDemo: View {
  let service: TranslateService
  let on: Bool
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 2, staged: staged) { step in
      let caption: Text =
        on
        ? .demoCaption(String(localized: "启用"), result: String(localized: "浮窗里多一张它的卡"))
        : .demoCaption(String(localized: "启用"), result: nil, unset: .off)
      VStack(spacing: 6) {
        TranslateSketchPanel(
          cards: [
            TranslateSketchCard(tile: Style.Family.general, symbol: "globe")
          ] + (on && step >= 1 ? [TranslateSketchCard(service: service, flash: step == 1)] : []),
          width: 190, height: TranslateSketchPanel.height([19, 19])
        )
        .frame(maxHeight: .infinity)
        caption.font(.caption).lineLimit(1).minimumScaleFactor(0.85)
      }
      .padding(.vertical, 8)
    }
  }
}

/// 讲解外文句子：浮窗里查一句外文，这个服务的卡先出译文；开着时卡片再长出一排重点词和一道句型，关着只有译文
struct ExplainSentencesDemo: View {
  let service: TranslateService
  let on: Bool
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 2, staged: staged) { step in
      StagePlainCanvas(
        caption: .demoCaption(
          String(localized: "查一句外文"),
          result: on ? String(localized: "多出重点词和句型") : String(localized: "只给译文"))
      ) {
        TranslateSketchPanel(
          cards: step >= 1
            ? [
              TranslateSketchCard(
                service: service, body: on && step >= 2 ? .explained : .plain,
                flash: on && step == 2)
            ] : [],
          width: 190, height: TranslateSketchPanel.height([TranslateSketchCard.tallHeight])
        )
      }
    }
  }
}

/// 附加要求：一张写着要求的便条递进卡片，译文换个样子（品牌色）；没写时便条是虚线的
struct ExtraPromptDemo: View {
  let written: Bool
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 3, staged: staged) { step in
      let caption: Text =
        written
        ? .demoCaption(String(localized: "写了附加要求"), result: String(localized: "译文照着改"))
        : .demoCaption(String(localized: "附加要求"), result: nil)
      VStack(spacing: 6) {
        HStack(spacing: 10) {
          HStack(spacing: 4) {
            Image(systemName: "pencil.line").font(.system(size: 9, weight: .semibold))
              .foregroundStyle(written ? AnyShapeStyle(Style.brand) : AnyShapeStyle(.tertiary))
            VStack(alignment: .leading, spacing: 4) {
              Capsule().fill(.black.opacity(written ? 0.45 : 0.12)).frame(width: 40, height: 3)
              Capsule().fill(.black.opacity(written ? 0.25 : 0.08)).frame(width: 28, height: 3)
            }
          }
          .padding(7)
          .background(ThumbnailBlock(radius: 4))
          .overlay {
            if !written {
              RoundedRectangle(cornerRadius: 4, style: .continuous)
                .strokeBorder(.secondary, style: StrokeStyle(lineWidth: 0.8, dash: [3, 2]))
            }
          }
          .scaleEffect(written && step == 1 ? 1.08 : 1)
          Image(systemName: "arrow.right").font(.system(size: 11, weight: .bold))
            .foregroundStyle(
              written && step >= 1 ? AnyShapeStyle(Style.brand) : AnyShapeStyle(.tertiary))
          TranslateSketchPanel(
            cards: [
              TranslateSketchCard(
                body: written && step >= 2 ? .rewritten : .plain, flash: written && step == 2)
            ],
            width: 150, height: TranslateSketchPanel.height([19])
          )
        }
        .frame(maxHeight: .infinity)
        caption.font(.caption).lineLimit(1).minimumScaleFactor(0.85)
      }
      .padding(.vertical, 8)
    }
  }
}
