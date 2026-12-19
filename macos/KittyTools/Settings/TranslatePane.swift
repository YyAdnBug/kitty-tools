// 设置 › 翻译在右边演示窗格里的画面（2026-12-18 右侧窗格推到全部页，骨架在 SettingsDemoPane.swift，共用小件在 PaneParts.swift）。
// 一小块写实的桌面，翻译浮窗照现在的设置画：顶栏两个语言胶囊（原文的语言 → 第一语言，带「自动」）、原文框（一句英文）、
// 开着的服务按列表顺序各一张卡（真的服务图标、名字、译文）。停在哪一行描哪一块，有几行换一种场景：
// - 浮窗位置：浮窗挪到屏幕上方 / 指针旁边 / 上次的位置，左下角一小块屏幕（同那一行的缩略图）
// - 复制即译（过程）：文稿里选中一句、按 ⌘C（连按两下那一档按两下）→ 浮窗出不出来
// - 自动复制译文（过程）：译文出来以后左下角的剪贴板换不换成译文
// - 截图翻译：框住一块外文，在浮窗里看（截图旁边一扇浮窗）/ 盖回原图（字换成译文，截图工具栏留着）
// - 截图翻译时复制识别出的原文（过程）：扫一遍识别出来，进剪贴板 / 只记进剪贴板历史
// - 翻译浮窗里的按键（过程）：按 ⌘1 第一张卡复制好
// - 查词与朗读子页：查一个词时的系统词典卡、大模型按词典回答的单词卡、发音的小喇叭、朗读速度；「词典」App 里把英汉词典拖到最前
// - 翻译历史子页：⌘Y 的历史列表、最多保留多少条（过程：最旧的一条被挤掉）、导出和清空
// 原文是一句英文，译文写成中文（第一语言是中文时；英文界面的第一语言多半也是中文以外的，这时浮窗里的方向照样对得上：英文 →
// 第二语言）；这些是摆出来的样子，用 verbatim，不进 String Catalog。
// 一切是摆出来的：不联网翻译、不读剪贴板和真的历史、不写偏好；服务列表、语言、各开关照现在的设置。

import SwiftUI

struct TranslatePane: View {
  let item: SettingsItem?
  /// 推进行（「翻译服务 ›」这几行）是 "push"；别的 nil
  let detail: String?
  /// 过程类演到第几步（SettingsPaneCard 给；不是过程的行一直是 0）
  let step: Int
  @AppStorage(Prefs.translatePanelPosition) private var position = "top"
  @AppStorage(Prefs.translateFirst) private var first = Lang.zhHans.rawValue
  @AppStorage(Prefs.translateCopyToTranslate) private var copyEvery = false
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
  @AppStorage(TranslateServiceStore.key) private var servicesData: Data?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  /// 画面里能被指的几块
  enum Spot: Hashable {
    case panel, languages, source, cards, position, clip, keys, doc, shot, toolbar
    case dictionary, word, speaker, speed, dictApp, history, limit, export
  }

  private static let size = SettingsPaneCard.picture

  // MARK: 每一行怎么讲

  static func point(_ item: SettingsItem?, detail: String?) -> PanePoint {
    switch item {
    case .translatePanelPosition?:
      return PanePoint(
        spot: Spot.position, tag: "出现在哪", note: "划词、截图翻译、复制即译时浮窗出现在哪；输入翻译总在上次拖到的位置。")
    case .translateFirst?, .translateSecond?:
      return PanePoint(
        spot: Spot.languages, tag: "自动的方向", note: "原文是第一语言就译成第二语言，别的语言都译成第一语言。")
    case .translateServices?:
      var point = PanePoint(
        spot: Spot.cards, tag: "开着的服务", note: "开着的服务按列表顺序各出一张卡；排在最前、翻译成功的那个写进历史、自动复制。")
      // 页面上「翻译服务 ›」那一行（推进去之前）
      if detail != nil { point.title = "翻译服务" }
      return point
    case .translateCopyToTranslate?:
      return PanePoint(
        spot: Spot.doc, tag: "复制的那一句", note: "复制一段字就弹出翻译；连按两下 ⌘C 那一档，按一下照常复制。",
        beats: [700, 350, 450, 1900])
    case .translateAutoCopy?:
      return PanePoint(
        spot: Spot.clip, tag: "剪贴板", note: "译文出来就放进剪贴板，⌘V 直接粘贴；复制即译弹出的不自动复制。",
        beats: [700, 700, 1900])
    case .translateOverlay?:
      return PanePoint(
        spot: Spot.shot, tag: "截下来的这块", note: "框住一块外文：在浮窗里对比几个服务，或者译文按原来的位置盖回图上。")
    case .translateCopyRecognized?:
      return PanePoint(
        spot: Spot.clip, tag: "识别出的原文", note: "识别出来的原文放进剪贴板；关着时只记进剪贴板历史。",
        beats: [700, 800, 1900])
    case .translateKeys?:
      return PanePoint(
        spot: Spot.keys, tag: "按键", note: "↩ 翻译，⌘1–9 复制第几张卡的结果，⌘Y 看历史，⌘R 重新翻译。",
        beats: [800, 300, 1800])
    case .translateSystemDictionary?:
      var point = PanePoint(spot: Spot.dictionary, tag: "系统词典", note: "查单个词时，最上面多一张系统词典的释义卡。")
      if detail != nil { point.title = "查词与朗读" }
      return point
    case .translateWordMode?:
      return PanePoint(spot: Spot.word, tag: "单词卡", note: "查单个词时大模型照词典的样子回答：读音、词性、释义和例句。")
    case .translateDictionaryApp?:
      return PanePoint(
        spot: Spot.dictApp, tag: "「词典」的设置", note: "在「词典」里勾上英汉词典、拖到最前面，释义就是中文的。",
        beats: [900, 700, 1900])
    case .translatePronunciation?:
      return PanePoint(spot: Spot.speaker, tag: "单词发音", note: "点读音旁边的小喇叭：真人发音或者系统声音，美音或者英音。")
    case .translateSpeechSpeed?:
      return PanePoint(spot: Spot.speed, tag: "朗读速度", note: "原文、译文和单词的小喇叭都按这个速度读。")
    case .translateHistory?:
      var point = PanePoint(spot: Spot.history, tag: "翻译历史", note: "翻译过的都记下来，浮窗里按 ⌘Y 看、搜、收藏。")
      if detail != nil { point.title = "翻译历史" }
      return point
    case .translateHistoryLimit?:
      return PanePoint(
        spot: Spot.limit, tag: "保留条数", note: "超过这么多条，最旧的先删；收藏的不算、一直留着。",
        beats: [900, 700, 1900])
    case .translateHistoryExport?:
      return PanePoint(spot: Spot.export, tag: "导出和清空", note: "导出成表格或 Anki 卡片；清空时收藏的留着。")
    default:
      return PanePoint(title: "翻译浮窗现在的样子", note: "停在左边任意一行上，这里就指给你看它管的是哪一块。")
    }
  }

  // MARK: 场景

  private enum Scene { case popup, copy, shot, lookup, dictApp, history }

  private var scene: Scene {
    switch item {
    case .translateCopyToTranslate?: .copy
    case .translateOverlay?, .translateCopyRecognized?: .shot
    case .translateSystemDictionary?, .translateWordMode?, .translatePronunciation?,
      .translateSpeechSpeed?:
      .lookup
    case .translateDictionaryApp?: .dictApp
    case .translateHistory?, .translateHistoryLimit?, .translateHistoryExport?: .history
    default: .popup
    }
  }

  var body: some View {
    ZStack(alignment: .topLeading) {
      switch scene {
      case .popup: popupScene
      case .copy: copyScene
      case .shot: shotScene
      case .lookup: lookupScene
      case .dictApp: dictAppScene
      case .history: historyScene
      }
    }
    .frame(width: Self.size.width, height: Self.size.height, alignment: .topLeading)
    .clipped()
    // 改了设置：从原来的样子过渡到新的样子；减弱动态效果时一下子换
    .animation(reduceMotion ? nil : Style.Motion.settle.curve, value: changes)
    .accessibilityHidden(true)
  }

  private var changes: [String] {
    [
      position, first, "\(copyEvery)", "\(copyTwice)", "\(autoCopy)", "\(overlay)",
      "\(copyRecognized)", "\(systemDictionary)", "\(wordMode)", "\(wordRecording)", wordAccent,
      "\(speechSpeed)", "\(historyEnabled)", "\(historyLimit)",
      servicesData?.base64EncodedString() ?? "-",
    ]
  }

  // MARK: 内容

  /// 开着的服务（按列表顺序；一个都没开时照默认画一张智谱）
  private var services: [TranslateService] {
    let saved =
      servicesData.flatMap { try? JSONDecoder().decode([TranslateService].self, from: $0) }
      ?? TranslateServiceStore.defaults
    let enabled = saved.filter(\.isEnabled)
    return enabled.isEmpty ? TranslateServiceStore.defaults : enabled
  }

  /// 译成什么：原文是英文，第一语言是英文时译成第二语言
  private var target: Lang {
    let first = Lang(rawValue: first) ?? .zhHans
    if first != .en { return first }
    let second = Lang(rawValue: UserDefaults.standard.string(forKey: Prefs.translateSecond) ?? "")
    return second ?? .zhHans
  }

  /// 原文和每张卡的译文（摆出来的）
  static let source = "The design review moves to Wednesday at 10 AM."
  private static let results = [
    "设计评审改到周三上午 10 点。", "设计评审挪到了周三上午 10 点。", "设计审查移至周三上午 10 点。",
  ]

  // MARK: 翻译浮窗

  /// 浮窗：顶栏、原文、几张卡。cards：最多几张；loading：卡还在出（骨架）；copied：第几张刚复制
  private func popup(
    word: Bool = false, cards: Int = 2, compact: Bool = false, loading: Bool = false,
    copied: Int? = nil,
    width: CGFloat = 150
  ) -> some View {
    let shape = RoundedRectangle(cornerRadius: 10, style: .continuous)
    return VStack(alignment: .leading, spacing: 5) {
      header
      sourceBox(word: word, compact: compact || cards >= 3)
      if word {
        lookupCards
      } else {
        VStack(spacing: 4) {
          ForEach(Array(services.prefix(cards).enumerated()), id: \.offset) { index, service in
            card(service, index: index, loading: loading, copied: copied == index)
          }
        }
        .paneSpot(Spot.cards, also: [Spot.panel])
      }
    }
    .padding(7)
    .frame(width: width, alignment: .leading)
    .background(Self.panelFill, in: shape)
    .overlay(shape.hairlineBorder())
    .shadow(color: .black.opacity(0.22), radius: 8, y: 3)
    .paneRing(Spot.panel)
  }

  /// 浮窗的底：同真浮窗的浅 / 深
  private static let panelFill = Style.dynamic(
    light: NSColor(white: 0.975, alpha: 1), dark: NSColor(white: 0.17, alpha: 1))

  /// 顶栏：原文语言 ⇄ 译成的语言（带「自动」），右边图钉和「⋯」；复制即译开着时多一颗粉色的状态胶囊
  private var header: some View {
    HStack(spacing: 3) {
      HStack(spacing: 3) {
        pill(Text(verbatim: Lang.en.shortTitle))
        Image(systemName: "arrow.left.arrow.right").font(.system(size: 5.5, weight: .bold))
          .foregroundStyle(.secondary)
        pill(Text(verbatim: target.shortTitle), auto: true)
      }
      .paneSpot(Spot.languages, also: [Spot.panel])
      Spacer(minLength: 2)
      if copyEvery || copyTwice {
        Image(systemName: "doc.on.clipboard.fill").font(.system(size: 5.5, weight: .semibold))
          .foregroundStyle(Style.onBrand)
          .frame(width: 13, height: 9)
          .background(Style.brand, in: Capsule())
      }
      Image(systemName: "pin").font(.system(size: 6.5))
      Image(systemName: "ellipsis").font(.system(size: 6.5, weight: .bold))
    }
    .foregroundStyle(.secondary)
    .frame(height: 13)
  }

  private func pill(_ text: Text, auto: Bool = false) -> some View {
    HStack(spacing: 2) {
      text.font(.system(size: 7, weight: .medium)).lineLimit(1)
      if auto {
        Text("自动").font(.system(size: 5.5, weight: .semibold)).foregroundStyle(Style.brandInk)
          .padding(.horizontal, 2)
          .background(Style.brand.opacity(0.16), in: Capsule())
      }
    }
    .foregroundStyle(.primary)
    .padding(.horizontal, 5)
    .frame(height: 13)
    .background(Style.controlFill, in: Capsule())
  }

  /// 原文框：一句英文（查词时一个词），下面一排小图标（朗读、复制）
  /// compact：放三张卡时原文只占一行、不画那一排小图标（画面放不下）
  private func sourceBox(word: Bool, compact: Bool = false) -> some View {
    VStack(alignment: .leading, spacing: 3) {
      if word {
        // 查一个词：一行，词后面就是念它的小喇叭（英文单词发音那一行指它）
        HStack(spacing: 5) {
          Text(verbatim: "serendipity").font(.system(size: 9, weight: .medium))
          wordSpeaker
          Spacer(minLength: 0)
        }
      } else if compact {
        Text(verbatim: Self.source).font(.system(size: 8)).lineLimit(1)
      } else {
        Text(verbatim: Self.source).font(.system(size: 8)).lineLimit(2)
          .fixedSize(horizontal: false, vertical: true)
        HStack(spacing: 5) {
          speaker(speed: true)
          Image(systemName: "doc.on.doc").font(.system(size: 6))
          Spacer(minLength: 0)
        }
        .foregroundStyle(.secondary)
      }
    }
    .padding(5)
    .frame(maxWidth: .infinity, alignment: .leading)
    .background(Style.inputFill, in: RoundedRectangle(cornerRadius: 6, style: .continuous))
    // 喇叭在原文框里：指着发音、朗读速度时原文框不淡
    .paneSpot(Spot.source, also: [Spot.panel, Spot.speaker, Spot.speed])
  }

  /// 查词时念单词的小喇叭：英文单词发音那一行旁边写现在选的（真人 · 美音…），朗读速度那一行写现在的速度
  private var wordSpeaker: some View {
    let voice = TranslateTab.WordVoice(recording: wordRecording, accent: wordAccent)
    let speed = item == .translateSpeechSpeed
    let lit = item == .translatePronunciation || speed
    return HStack(spacing: 2) {
      Image(systemName: "speaker.wave.2.fill").font(.system(size: 6.5))
      if speed {
        Text(verbatim: speedText).font(.system(size: 6, weight: .semibold)).monospacedDigit()
      } else if lit {
        Text(plain: voice.title).font(.system(size: 6, weight: .semibold)).lineLimit(1)
      }
    }
    .foregroundStyle(lit ? AnyShapeStyle(Style.brandInk) : AnyShapeStyle(.secondary))
    .padding(.horizontal, lit ? 3 : 0)
    .background(Style.brand.opacity(lit ? 0.14 : 0), in: Capsule())
    .paneSpot(speed ? Spot.speed : Spot.speaker)
  }

  /// 朗读速度：「正常」或者「0.75×」
  private var speedText: String {
    speechSpeed == 1 ? String(localized: "正常") : speechSpeed.formatted() + "×"
  }

  /// 原文的小喇叭（朗读速度那一行：旁边写现在的速度）
  @ViewBuilder private func speaker(speed: Bool) -> some View {
    if speed && item == .translateSpeechSpeed {
      HStack(spacing: 2) {
        Image(systemName: "speaker.wave.2.fill").font(.system(size: 6))
        Text(verbatim: speedText)
          .font(.system(size: 6, weight: .semibold)).monospacedDigit()
      }
      .foregroundStyle(Style.brandInk)
      .padding(.horizontal, 3)
      .background(Style.brand.opacity(0.14), in: Capsule())
      .paneSpot(Spot.speed)
    } else {
      Image(systemName: "speaker.wave.2").font(.system(size: 6))
    }
  }

  /// 一张结果卡：服务图标 + 名字、右边复制；下面译文（还在出时两道骨架）
  private func card(_ service: TranslateService, index: Int, loading: Bool, copied: Bool)
    -> some View
  {
    VStack(alignment: .leading, spacing: 3) {
      HStack(spacing: 4) {
        ServiceTile(service: service, size: 10)
        Text(verbatim: service.shortName).font(.system(size: 7, weight: .semibold)).lineLimit(1)
        Spacer(minLength: 2)
        Image(systemName: copied ? "checkmark" : "doc.on.doc")
          .font(.system(size: 6, weight: copied ? .bold : .regular))
          .foregroundStyle(copied ? AnyShapeStyle(Style.brandInk) : AnyShapeStyle(.tertiary))
      }
      if loading {
        VStack(alignment: .leading, spacing: 3) {
          Capsule().fill(.primary.opacity(0.1)).frame(width: 100, height: 4)
          Capsule().fill(.primary.opacity(0.1)).frame(width: 64, height: 4)
        }
        .padding(.vertical, 1)
      } else {
        Text(verbatim: Self.results[index % Self.results.count])
          .font(.system(size: 8)).lineLimit(1)
      }
    }
    .padding(5)
    .frame(maxWidth: .infinity, alignment: .leading)
    .background(
      RoundedRectangle(cornerRadius: 6, style: .continuous)
        .fill(copied ? Style.brand.opacity(0.14) : Color(nsColor: .controlBackgroundColor))
    )
    .overlay(RoundedRectangle(cornerRadius: 6, style: .continuous).hairlineBorder())
  }

  // MARK: 浮窗那一幕（没停在哪一行、位置、语言、服务、自动复制、按键）

  /// 一扇浏览器窗口，文章里一句选中了（划词翻译划的那一句）
  private func article(selected: Bool = true) -> some View {
    PaneWindow(title: Text(verbatim: "trails.example.cn"), size: CGSize(width: 214, height: 104)) {
      VStack(alignment: .leading, spacing: 3) {
        Text(verbatim: "Team calendar").font(.system(size: 8, weight: .bold))
        Text(verbatim: "Weekly sync stays on Monday.").font(.system(size: 7))
        Text(verbatim: Self.source).font(.system(size: 7))
          .padding(.horizontal, 1)
          .background(selected ? Color(nsColor: .selectedTextBackgroundColor) : .clear)
          .paneSpot(Spot.doc)
        Text(verbatim: "Bring the latest mockups and notes.").font(.system(size: 7))
          .foregroundStyle(.secondary)
      }
      .foregroundStyle(Color(nsColor: .textColor))
      .padding(7)
    }
  }

  /// 浮窗在哪：屏幕上方正中 / 指针旁边 / 上次拖到的地方
  private var popupOrigin: CGPoint {
    switch position {
    case "mouse": CGPoint(x: 98, y: 40)
    case "last": CGPoint(x: 98, y: 24)
    default: CGPoint(x: 53, y: 14)
    }
  }

  private var popupScene: some View {
    let keys = item == .translateKeys
    let auto = item == .translateAutoCopy
    let origin =
      keys
      ? CGPoint(x: 10, y: 14) : item == .translateServices ? CGPoint(x: 53, y: 12) : popupOrigin
    let cards = item == .translateServices ? 3 : 2
    return ZStack(alignment: .topLeading) {
      PaneDesk()
      article().offset(x: 8, y: 66)
      if position == "mouse" && !keys {
        StageCursor().offset(x: 90, y: 32)
      }
      popup(
        cards: cards, loading: auto && step == 0,
        copied: keys && step >= 1 ? 0 : nil
      )
      .offset(x: origin.x, y: origin.y)
      if item == .translatePanelPosition { positionMap }
      if auto { clipChip(text: autoClip, label: "剪贴板", lit: autoCopy && step >= 2) }
      if keys { keyStrip.offset(x: 168, y: 40) }
    }
  }

  /// 自动复制：剪贴板里是什么（开着、译文出来以后换成译文）
  private var autoClip: String {
    autoCopy && step >= 2 ? Self.results[0] : "Bring the latest mockups"
  }

  /// 左下角一块剪贴板：图标、标签、里面的字；换上新的那一下亮一下
  private func clipChip(text: String, label: LocalizedStringResource, lit: Bool) -> some View {
    VStack(alignment: .leading, spacing: 2) {
      HStack(spacing: 3) {
        Image(systemName: "list.clipboard.fill").font(.system(size: 7))
          .foregroundStyle(Style.Family.clipboard)
        Text(plain: label).font(.system(size: 6.5, weight: .semibold)).foregroundStyle(.secondary)
      }
      Text(verbatim: text).font(.system(size: 7.5)).lineLimit(1)
        .foregroundStyle(Color(nsColor: .textColor))
    }
    .padding(.horizontal, 6)
    .padding(.vertical, 4)
    .frame(width: 112, alignment: .leading)
    .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 6, style: .continuous))
    .overlay(
      RoundedRectangle(cornerRadius: 6, style: .continuous)
        .strokeBorder(lit ? Style.brand : .clear, lineWidth: 1.2)
    )
    .overlay(RoundedRectangle(cornerRadius: 6, style: .continuous).hairlineBorder())
    .shadow(color: .black.opacity(0.2), radius: 5, y: 2)
    .paneSpot(Spot.clip)
    .offset(x: 10, y: Self.size.height - 40)
  }

  /// 浮窗里的按键：↩ 翻译、⌘1 复制第一张、⌘Y 历史（演的时候 ⌘1 按下去）
  private var keyStrip: some View {
    VStack(alignment: .leading, spacing: 5) {
      keyLine(["↩"], "翻译", pressed: false)
      keyLine(["⌘", "1"], "复制", pressed: step == 1)
      keyLine(["⌘", "Y"], "历史", pressed: false)
      keyLine(["⌘", "R"], "重译", pressed: false)
    }
    .padding(6)
    .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 7, style: .continuous))
    .overlay(RoundedRectangle(cornerRadius: 7, style: .continuous).hairlineBorder())
    .shadow(color: .black.opacity(0.2), radius: 5, y: 2)
    .paneSpot(Spot.keys)
  }

  private func keyLine(_ keys: [String], _ title: LocalizedStringResource, pressed: Bool)
    -> some View
  {
    HStack(spacing: 2) {
      ForEach(keys, id: \.self) { PaneKey(text: $0, pressed: pressed) }
      Text(plain: title).font(.system(size: 7)).foregroundStyle(.secondary).padding(.leading, 2)
    }
  }

  /// 浮窗出现在哪：左下角一小块屏幕（同那一行的缩略图，放大一点）
  private var positionMap: some View {
    PanelPositionThumbnail(position: position)
      .frame(width: 72, height: 46)
      .scaleEffect(1.25, anchor: .topLeading)
      .frame(width: 90, height: 57.5, alignment: .topLeading)
      .clipShape(RoundedRectangle(cornerRadius: 5, style: .continuous))
      .overlay(RoundedRectangle(cornerRadius: 5, style: .continuous).hairlineBorder())
      .shadow(color: .black.opacity(0.25), radius: 5, y: 2)
      .paneSpot(Spot.position)
      .offset(x: 10, y: Self.size.height - 66)
  }

  // MARK: 复制即译

  /// 复制即译这一档：关 / 每次复制 / 连按两下 ⌘C
  private var copyMode: TranslateTab.CopyMode {
    copyEvery ? .every : copyTwice ? .twice : .off
  }

  /// 浮窗出来了没有：每次复制按第一下就出；连按两下按第二下才出；关着一直不出
  private var copyPopped: Bool {
    switch copyMode {
    case .every: step >= 2
    case .twice: step >= 3
    case .off: false
    }
  }

  private var copyScene: some View {
    let pressed = step == 1 || (copyMode == .twice && step == 2)
    return ZStack(alignment: .topLeading) {
      PaneDesk()
      article().offset(x: 8, y: 22)
      HStack(spacing: 2) {
        PaneKey(text: "⌘", pressed: pressed)
        PaneKey(text: "C", pressed: pressed)
        if copyMode == .twice {
          Text(verbatim: "×2").font(.system(size: 7, weight: .semibold))
            .foregroundStyle(.secondary).padding(.leading, 2)
        }
      }
      .padding(4)
      .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 5, style: .continuous))
      .overlay(RoundedRectangle(cornerRadius: 5, style: .continuous).hairlineBorder())
      .offset(x: 12, y: Self.size.height - 30)
      // 浮窗是按下去的结果：不跟着淡
      if copyPopped {
        popup(cards: 1, compact: true, width: 132)
          .environment(\.paneSpot, nil)
          .offset(x: 116, y: 84)
          .transition(.scale(scale: 0.92, anchor: .top).combined(with: .opacity))
      } else if copyMode == .off && step >= 3 {
        PaneGhost(radius: 10).frame(width: 132, height: 80).offset(x: 116, y: 84)
          .transition(.opacity)
      }
    }
  }

  // MARK: 截图翻译

  /// 截下来的那块：一张登机口的告示（三行外文）；盖回原图时换成译文
  private var shotLines: [(String, String)] {
    [("Gate B12", "B12 登机口"), ("Boarding 10:20", "10:20 开始登机"), ("Flight delayed", "航班延误")]
  }

  private var shotScene: some View {
    let recognize = item == .translateCopyRecognized
    let overlaid = !recognize && overlay
    let framed = CGRect(x: 18, y: 30, width: 112, height: 70)
    return ZStack(alignment: .topLeading) {
      PaneDesk()
      // 框选时四周压暗
      Color.black.opacity(0.28).frame(width: Self.size.width, height: Self.size.height)
        .mask {
          Rectangle().overlay {
            Rectangle().frame(width: framed.width, height: framed.height)
              .offset(x: framed.minX, y: framed.minY)
              .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
              .blendMode(.destinationOut)
          }
          .compositingGroup()
        }
      sign(overlaid: overlaid, scanning: recognize && step == 1)
        .frame(width: framed.width, height: framed.height)
        .overlay(Rectangle().strokeBorder(.white, lineWidth: 1))
        .paneSpot(Spot.shot)
        .offset(x: framed.minX, y: framed.minY)
      shotToolbar.offset(x: framed.minX, y: framed.maxY + 5)
      // 在浮窗里看：浮窗是框选的结果，不跟着淡
      if !recognize && !overlay {
        popup(cards: 2, width: 112).environment(\.paneSpot, nil).offset(x: 138, y: 20)
          .transition(.move(edge: .trailing).combined(with: .opacity))
      }
      if recognize { recognizedClip }
    }
  }

  /// 告示：深底白字三行；盖回原图时字换成品牌色底上的译文；识字时一道线扫过
  private func sign(overlaid: Bool, scanning: Bool) -> some View {
    ZStack(alignment: .topLeading) {
      LinearGradient(
        colors: [
          Color(red: 0.11, green: 0.2, blue: 0.33), Color(red: 0.07, green: 0.13, blue: 0.22),
        ],
        startPoint: .top, endPoint: .bottom)
      VStack(alignment: .leading, spacing: 5) {
        ForEach(Array(shotLines.enumerated()), id: \.offset) { index, line in
          let text = overlaid ? line.1 : line.0
          Text(verbatim: text)
            .font(.system(size: index == 0 ? 11 : 8, weight: index == 0 ? .bold : .medium))
            .foregroundStyle(index == 2 ? Color(nsColor: .systemYellow) : .white)
            .padding(.horizontal, overlaid ? 2 : 0)
            .background(
              overlaid ? Color(red: 0.11, green: 0.2, blue: 0.33).opacity(0.96) : .clear,
              in: RoundedRectangle(cornerRadius: 2)
            )
            .contentTransition(.opacity)
        }
      }
      .padding(8)
      if scanning {
        Rectangle().fill(Style.brand).frame(height: 1.5)
          .shadow(color: Style.brand, radius: 3)
          .offset(y: 40)
      }
    }
  }

  /// 截图工具栏：几样标注工具、「翻译」（亮着）、拷贝
  private var shotToolbar: some View {
    HStack(spacing: 3) {
      ForEach(["rectangle", "arrow.up.right", "pencil.tip", "highlighter"], id: \.self) {
        Image(systemName: $0).font(.system(size: 7.5, weight: .medium)).frame(width: 12, height: 12)
      }
      Image(systemName: "globe").font(.system(size: 7.5, weight: .semibold))
        .foregroundStyle(Style.onBrand)
        .frame(width: 14, height: 12)
        .background(Style.brand, in: RoundedRectangle(cornerRadius: 3, style: .continuous))
      Image(systemName: "checkmark").font(.system(size: 7.5, weight: .semibold))
        .frame(width: 12, height: 12)
    }
    .foregroundStyle(Color(nsColor: .labelColor).opacity(0.75))
    .padding(3)
    .background(Self.panelFill, in: RoundedRectangle(cornerRadius: 5, style: .continuous))
    .overlay(RoundedRectangle(cornerRadius: 5, style: .continuous).hairlineBorder())
    .shadow(color: .black.opacity(0.2), radius: 4, y: 2)
    .paneDim(in: [Spot.shot])
  }

  /// 识别出的原文：开着进剪贴板；关着只记进剪贴板历史（图标换成历史）
  private var recognizedClip: some View {
    let landed = step >= 2
    return VStack(alignment: .leading, spacing: 2) {
      HStack(spacing: 3) {
        Image(systemName: copyRecognized ? "list.clipboard.fill" : "clock.arrow.circlepath")
          .font(.system(size: 7))
          .foregroundStyle(Style.Family.clipboard)
        Group {
          if copyRecognized { Text("剪贴板") } else { Text("剪贴板历史") }
        }
        .font(.system(size: 6.5, weight: .semibold)).foregroundStyle(.secondary)
      }
      Text(verbatim: landed ? "Gate B12 Boarding 10:20" : "Bring the latest mockups")
        .font(.system(size: 7.5)).lineLimit(1)
        .foregroundStyle(Color(nsColor: .textColor))
    }
    .padding(.horizontal, 6)
    .padding(.vertical, 4)
    .frame(width: 112, alignment: .leading)
    .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 6, style: .continuous))
    .overlay(
      RoundedRectangle(cornerRadius: 6, style: .continuous)
        .strokeBorder(landed ? Style.brand : .clear, lineWidth: 1.2)
    )
    .overlay(RoundedRectangle(cornerRadius: 6, style: .continuous).hairlineBorder())
    .shadow(color: .black.opacity(0.2), radius: 5, y: 2)
    .paneSpot(Spot.clip)
    .offset(x: 138, y: 60)
  }

  // MARK: 查词与朗读

  private var lookupScene: some View {
    ZStack(alignment: .topLeading) {
      PaneDesk()
      popup(word: true, width: 176).offset(x: 40, y: 14)
    }
  }

  /// 查一个词：系统词典卡（开着时在最上面）、服务的卡（大模型按词典回答时是单词卡）
  private var lookupCards: some View {
    VStack(spacing: 4) {
      if systemDictionary {
        dictionaryCard.transition(.opacity.combined(with: .move(edge: .top)))
      } else if item == .translateSystemDictionary {
        PaneGhost(radius: 6).frame(height: 30).paneSpot(Spot.dictionary)
      }
      wordCard
    }
  }

  private var dictionaryCard: some View {
    VStack(alignment: .leading, spacing: 2) {
      HStack(spacing: 4) {
        PaneAppIcon(bundle: "com.apple.Dictionary", symbol: "character.book.closed", color: .red)
          .frame(width: 10, height: 10)
        Text("词典").font(.system(size: 7, weight: .semibold))
        Spacer(minLength: 0)
      }
      (Text(verbatim: "ser·en·dip·i·ty ").font(.system(size: 8, weight: .bold))
        + Text(verbatim: "| ˌserənˈdipədē | noun").font(.system(size: 7)))
        .lineLimit(1)
      Text(verbatim: "the occurrence of events by chance in a happy way")
        .font(.system(size: 7)).foregroundStyle(.secondary).lineLimit(1)
    }
    .padding(5)
    .frame(maxWidth: .infinity, alignment: .leading)
    .background(
      Color(nsColor: .controlBackgroundColor),
      in: RoundedRectangle(cornerRadius: 6, style: .continuous)
    )
    .overlay(RoundedRectangle(cornerRadius: 6, style: .continuous).hairlineBorder())
    .paneSpot(Spot.dictionary)
  }

  /// 单词卡：读音 + 喇叭、词性和释义、例句；关着「按词典回答」时只有一句译文
  private var wordCard: some View {
    let service = services.first ?? .zhipu
    return VStack(alignment: .leading, spacing: 2) {
      HStack(spacing: 4) {
        ServiceTile(service: service, size: 10)
        Text(verbatim: service.shortName).font(.system(size: 7, weight: .semibold)).lineLimit(1)
        Spacer(minLength: 0)
      }
      if wordMode {
        HStack(spacing: 3) {
          Text(verbatim: wordAccent == "uk" ? "英 /ˌserənˈdɪpɪti/" : "美 /ˌserənˈdɪpəti/")
            .font(.system(size: 7)).foregroundStyle(.secondary)
          Image(systemName: "speaker.wave.2").font(.system(size: 6)).foregroundStyle(.secondary)
        }
        Text(verbatim: "n. 意外发现珍奇事物的本领；机缘巧合").font(.system(size: 7.5)).lineLimit(1)
        Text(verbatim: "例：Finding this café was pure serendipity.")
          .font(.system(size: 6.5)).foregroundStyle(.secondary).lineLimit(1)
      } else {
        Text(verbatim: "意外发现珍宝的运气").font(.system(size: 8)).lineLimit(1)
      }
    }
    .padding(5)
    .frame(maxWidth: .infinity, alignment: .leading)
    .background(
      Color(nsColor: .controlBackgroundColor),
      in: RoundedRectangle(cornerRadius: 6, style: .continuous)
    )
    .overlay(RoundedRectangle(cornerRadius: 6, style: .continuous).hairlineBorder())
    .paneSpot(Spot.word)
  }

  // MARK: 「词典」App

  /// 「词典」的设置：一列词典，英汉那本先勾上、再拖到最前（过程）
  private var dictAppScene: some View {
    let checked = step >= 1
    let moved = step >= 2
    var names = [
      "New Oxford American Dictionary", "Oxford American Writer’s Thesaurus", "Wikipedia",
    ]
    let chinese = String(localized: "牛津英汉汉英词典")
    names.insert(chinese, at: moved ? 0 : names.count)
    return ZStack(alignment: .topLeading) {
      PaneDesk()
      PaneWindow(title: Text("词典"), size: CGSize(width: 200, height: 136)) {
        VStack(alignment: .leading, spacing: 0) {
          ForEach(names, id: \.self) { name in
            let isChinese = name == chinese
            HStack(spacing: 5) {
              Image(systemName: !isChinese || checked ? "checkmark.square.fill" : "square")
                .font(.system(size: 8))
                .foregroundStyle(
                  !isChinese || checked ? AnyShapeStyle(Style.brand) : AnyShapeStyle(.secondary))
              Text(verbatim: name).font(.system(size: 7.5)).lineLimit(1)
              Spacer(minLength: 0)
              Image(systemName: "line.3.horizontal").font(.system(size: 6)).foregroundStyle(
                .tertiary)
            }
            .padding(.horizontal, 7)
            .frame(height: 17)
            .background(isChinese ? Style.selectedFill : .clear)
          }
        }
        .padding(.vertical, 4)
        .paneSpot(Spot.dictApp)
      }
      .offset(x: 28, y: 26)
    }
  }

  // MARK: 翻译历史

  /// 历史里的几条（收藏的带星）
  private var historyRows: [(source: String, result: String, star: Bool)] {
    [
      ("serendipity", "意外发现珍奇事物的本领", true),
      (Self.source, Self.results[0], false),
      ("Gate B12", "B12 登机口", false),
      ("Boarding 10:20", "10:20 开始登机", false),
    ]
  }

  private var historyScene: some View {
    let export = item == .translateHistoryExport
    return ZStack(alignment: .topLeading) {
      PaneDesk()
      historyPanel.offset(x: export ? 12 : 43, y: 14)
      if export { exportMenu.offset(x: 136, y: 36) }
    }
  }

  /// 浮窗里 ⌘Y 的历史：搜索、几行（最多保留那一行演最旧的一条被挤掉）、底下条数
  private var historyPanel: some View {
    let shape = RoundedRectangle(cornerRadius: 10, style: .continuous)
    let limited = item == .translateHistoryLimit && historyLimit > 0
    var rows = historyRows
    if limited && step >= 2 { rows.removeLast() }
    let doomed = limited && step == 1
    let count = historyLimit == 0 ? 1286 : historyLimit
    return VStack(alignment: .leading, spacing: 4) {
      HStack(spacing: 4) {
        Image(systemName: "chevron.backward").font(.system(size: 6.5, weight: .semibold))
        Text("翻译历史").font(.system(size: 7.5, weight: .semibold))
        Spacer(minLength: 0)
        Image(systemName: "star").font(.system(size: 6.5))
      }
      .foregroundStyle(.secondary)
      HStack(spacing: 3) {
        Image(systemName: "magnifyingglass").font(.system(size: 6.5))
        Text("搜索历史").font(.system(size: 7))
        Spacer(minLength: 0)
      }
      .foregroundStyle(.tertiary)
      .padding(.horizontal, 5)
      .frame(height: 13)
      .background(Style.inputFill, in: RoundedRectangle(cornerRadius: 4, style: .continuous))
      VStack(spacing: 1) {
        ForEach(Array(rows.enumerated()), id: \.element.source) { index, row in
          historyRow(row, doomed: doomed && index == rows.count - 1)
            .transition(.opacity.combined(with: .scale(scale: 0.9)))
        }
      }
      .opacity(historyEnabled ? 1 : 0.45)
      .paneSpot(Spot.history)
      HStack(spacing: 3) {
        if historyEnabled {
          Text(verbatim: "\(rows.count)").monospacedDigit()
        } else {
          Text("不再记新的")
        }
        Spacer(minLength: 0)
        Group {
          if historyLimit == 0 { Text("不限") } else { Text("最多 \(count) 条") }
        }
        .padding(.horizontal, 4)
        .background(
          Style.brand.opacity(item == .translateHistoryLimit ? 0.14 : 0), in: Capsule()
        )
        .paneSpot(Spot.limit)
      }
      .font(.system(size: 6.5))
      .foregroundStyle(.secondary)
    }
    .padding(7)
    .frame(width: 170, alignment: .leading)
    .background(Self.panelFill, in: shape)
    .overlay(shape.hairlineBorder())
    .shadow(color: .black.opacity(0.22), radius: 8, y: 3)
  }

  private func historyRow(_ row: (source: String, result: String, star: Bool), doomed: Bool)
    -> some View
  {
    HStack(alignment: .top, spacing: 4) {
      RoundedRectangle(cornerRadius: 1.5).fill(Style.Family.translate).frame(width: 2.5, height: 18)
      VStack(alignment: .leading, spacing: 1) {
        Text(verbatim: row.source).font(.system(size: 7)).lineLimit(1)
        Text(verbatim: row.result).font(.system(size: 7)).foregroundStyle(.secondary).lineLimit(1)
      }
      Spacer(minLength: 2)
      if row.star {
        Image(systemName: "star.fill").font(.system(size: 6))
          .foregroundStyle(Color(nsColor: .systemYellow))
      }
    }
    .padding(.horizontal, 4)
    .padding(.vertical, 2)
    .background(
      RoundedRectangle(cornerRadius: 4, style: .continuous)
        .fill(doomed ? Style.danger.opacity(0.12) : .clear))
  }

  /// 「导出…」菜单和「清空翻译历史…」
  private var exportMenu: some View {
    VStack(alignment: .leading, spacing: 0) {
      menuRow("导出为表格（CSV）…", symbol: "tablecells")
      menuRow("导出为 Anki 卡片…", symbol: "rectangle.stack")
      Hairline().padding(.vertical, 2)
      HStack(spacing: 4) {
        Image(systemName: "trash").font(.system(size: 7))
        Text("清空翻译历史…").font(.system(size: 7.5))
      }
      .foregroundStyle(Style.danger)
      .padding(.horizontal, 6)
      .frame(height: 15)
    }
    .padding(3)
    .frame(width: 112, alignment: .leading)
    .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 6, style: .continuous))
    .overlay(RoundedRectangle(cornerRadius: 6, style: .continuous).hairlineBorder())
    .shadow(color: .black.opacity(0.22), radius: 6, y: 2)
    .paneSpot(Spot.export)
  }

  private func menuRow(_ title: LocalizedStringResource, symbol: String) -> some View {
    HStack(spacing: 4) {
      Image(systemName: symbol).font(.system(size: 7))
      Text(plain: title).font(.system(size: 7.5)).lineLimit(1)
    }
    .padding(.horizontal, 6)
    .frame(height: 15)
  }
}
