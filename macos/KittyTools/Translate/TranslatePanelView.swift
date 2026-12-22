// 翻译浮窗根视图（Whisker，mac-whisker §6 翻译）：三层、没有分割线（内边距 12、层间距 10）——
// 顶栏（N6，对标 Bob）：两个 28 pt 语言胶囊（显示实际语言，自动时带「自动」标签）+ 圆形互换钮（转半圈，两个胶囊
// 按 glide 交换位置，体检 B26），右边只有复制即译开着时的品牌粉状态胶囊（点一下关掉）、图钉、「⋯」菜单
// （翻译历史 ⌘Y、条数、清空与导出、复制即译、截图翻译盖回原图、设置 ⌘,）；
// 原文卡片（15 pt，一行起步、跟着字数长到四行，再多在里面滚；↩ 就是翻译，⇧↩ / ⌘↩ 换行；只在出乎所选时写一行方向说明；平时中性，点进去改字才亮焦点环，美化 V7）
// + 有字才出来的原文操作（朗读、复制、记成便签（产品体检 C7，便签开着时）、清空、收藏、划词来的可「替换原文」、截图翻译来的可「盖回原图」），
// 没有常驻「翻译」按钮（N5）：原文改过还没重译时右下角才弹出品牌粉「翻译 ↩」胶囊（pop），开始翻译就收回（settle）；
// 下方是各服务结果卡片（折叠状态记住；折叠着的不自动翻译，点开才翻；查单个词时最上面多一张系统词典卡）。翻译历史（N7，HistoryView）整块替换结果区，
// 开 / 关时只有这块 settle 交叉淡变、原文区不动。高度随内容伸缩（Bob 的做法：只让人拖宽度），结果卡不超过三张时
// 全放下、多于三张时至少放下前三张，第四张起才在卡片区里滚（2026-10-03 用户要求，panelHeight）；
// 字号可调（⌘+ / ⌘- / ⌘0）。状态和操作都在 TranslateCoordinator，窗口快捷键见它的 handleKeyEquivalent。

import SwiftUI

struct TranslatePanelView: View {
  @Bindable var coordinator: TranslateCoordinator
  let speaker: Speaker
  /// 内容要的高度、至少要放得下的高度（浮窗按 panelHeight 伸缩，顶边不动）
  var resize: (_ height: CGFloat, _ mustFit: CGFloat) -> Void = { _, _ in }
  /// 把主结果（第一个翻成功的服务）的译文粘回原 App 的选区
  var replaceOriginal: () -> Void = {}
  /// 浮窗现在看得见没有（收着时换了语言不重译：同步、导入设置都会改这两项）
  var isShown: () -> Bool = { true }

  @AppStorage(Prefs.floatingPinned) private var pinned = false
  /// 和菜单栏的勾、设置 › 翻译读写同一个偏好
  @AppStorage(Prefs.translateCopyToTranslate) private var copyToTranslate = false
  /// 原文那一排的「记成便签」跟着便签的开关（产品体检 C7，mac-native §1）
  @AppStorage(Feature.notes.prefsKey) private var notesOn = Feature.notes.defaultOn
  @AppStorage(Prefs.translateFontScale) private var fontScale = 1.0
  /// 拖下边定的最高多高（W2，0 = 自动）
  @AppStorage(Prefs.translatePanelMaxHeight) private var maxHeight = 0.0
  /// 折叠着的服务 id（换行分隔）：跨重启记住
  @AppStorage(Prefs.translateCollapsedServices) private var collapsedServices = ""
  /// nil = 自动检测
  @AppStorage(Prefs.translateSource) private var source: String?
  /// nil = 自动（第一 ⇄ 第二语言）
  @AppStorage(Prefs.translateTarget) private var target: String?
  @AppStorage(Prefs.translateFirst) private var first: String?
  @AppStorage(Prefs.translateSecond) private var second: String?
  @State private var chromeHeight: CGFloat = 0
  @State private var resultsHeight: CGFloat = 0
  /// 第三张结果卡的下沿（结果区里的 y，上面有词典卡时连它一起算）：多于三张时浮窗至少放到这里
  @State private var thirdCardBottom: CGFloat = 0
  /// 互换钮转了几个半圈
  @State private var swaps = 0
  /// 原文框拿着焦点（焦点环还要看在不在改：showsSourceFocus；和历史搜索框只有一个亮）
  @State private var sourceFocused = false
  /// 原文框里输入法正在组字（组着的字还没进 sourceText）：占位先藏起来（issue #16）
  @State private var sourceComposing = false
  /// 组字时原文框里的整段字（含拼音）：拼音打到折行了框也跟着长
  @State private var sourceDraft = ""
  /// 原文输入区多高：跟着字数，一行到四行（界面做减法 A5）
  @State private var sourceHeight: CGFloat = 0
  /// 超过四行、要在框里滚
  @State private var sourceOverflows = false
  /// 三层里前两层的宽（= 浮窗宽）：量原文折几行用
  @State private var chromeWidth = Self.defaultWidth
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(Island.self) private var island: Island?

  var body: some View {
    VStack(spacing: 10) {
      VStack(spacing: 10) {
        header
        sourceArea
      }
      .padding(.horizontal, 12)
      .padding(.top, 12)
      .onGeometryChange(for: CGSize.self) {
        $0.size
      } action: {
        chromeHeight = $0.height
        chromeWidth = $0.width
      }
      // 历史打开时整块替换结果区（材质半透明，叠在上面会透出下面的内容）；开 / 关只让这块 settle 交叉淡变
      ZStack {
        if coordinator.showsHistory {
          HistoryView(coordinator: coordinator).transition(.opacity)
        } else {
          results.transition(.opacity)
        }
      }
      .frame(maxHeight: .infinity)
      .animation(
        Style.Motion.settle.animation(reduced: reduceMotion), value: coordinator.showsHistory
      )
      // 空白 / 提示 ↔ 卡片换的时候交叉淡变（2026-12-09 设置焕新 5b A1）；重新翻译时卡片的 id 不变、这个值不变，不动
      .animation(Style.Motion.settle.animation(reduced: reduceMotion), value: resultsPhase)
    }
    .padding(.bottom, coordinator.showsHistory ? 0 : 2)
    // 收着时的变化不带动画（收起时卡片标成「已中断」、再打开前换回等待或开新会话）：OverlayPanel.present 露出来之前先排一遍，
    // 带着动画的话一出来先看到红字「已中断」再淡掉（2026-12-09 用户录屏）
    .transaction { if !isShown() { $0.disablesAnimations = true } }
    // 一次操作只重译一次（交换、撞同语言时两个值在同一次更新里一起改）
    .onChange(of: [source, target]) { retranslate() }
    // 展开了一张没翻的卡（点箭头、折叠着点重新翻译，或者偏好从别处改了）：现在才翻
    .onChange(of: collapsedServices) {
      let collapsed = collapsed
      for card in coordinator.cards where card.state == .idle && !collapsed.contains(card.id) {
        coordinator.expand(card.id)
      }
    }
    // 拖下边改了最高多高（W2）也再量一次：resize 按设置里的上限算
    .onChange(of: [desiredHeight, mustFitHeight, maxHeight], initial: true) {
      resize(desiredHeight, mustFitHeight)
    }
    // 「⋯」菜单和历史 ⌘K 的「清空历史…」共用一个确认框
    .confirmationDialog("清空翻译历史？", isPresented: $coordinator.confirmsClearHistory) {
      Button("清空", role: .destructive) { HistoryMenu.clear(coordinator.history, island: island) }
    } message: {
      Text("收藏的记录会保留")
    }
  }

  /// 结果区画的是卡片（和 results 的分支一致）
  private var showsCards: Bool {
    !coordinator.showsHistory && coordinator.notice == nil
      && !coordinator.services.enabled.isEmpty && !coordinator.cards.isEmpty
  }

  /// 顶栏 + 原文区 + 结果（卡片按实际高度；历史、提示、没有服务、空态给固定的高度，和 results 的分支一致）
  private var desiredHeight: CGFloat {
    let body: CGFloat = coordinator.showsHistory ? 420 : showsCards ? resultsHeight : 200
    return ceil(chromeHeight + 10 + body + 2)
  }

  /// 至少要放得下的高度：结果卡不超过三张是全部内容，多于三张到第三张的下沿（加结果区底下的 10）
  private var mustFitHeight: CGFloat {
    guard showsCards, coordinator.cards.count > 3 else { return desiredHeight }
    return ceil(chromeHeight + 10 + thirdCardBottom + 10 + 2)
  }

  /// 浮窗的高：随内容，最矮 220；最高平时是屏幕可见区的 85%，再多就在卡片区里滚，但 mustFit 要放得下
  /// （三张写满 8 行的卡约 850 pt，85% 的上限会差一点、多出外层滚动条），这时最高到可见区减上下各 12。
  /// ponytail: 可见区比 mustFit 还矮（小屏、调大了字号）时照样在卡片区里滚；要保证三张都露全得按可见区压低卡片的 8 行上限
  /// 原文是一个英文词（字母文字的一个词、检测或固定的源语言是英语）时返回它：朗读放真人发音
  private func englishWord(_ text: String) -> String? {
    let word = text.trimmingCharacters(in: .whitespacesAndNewlines)
    guard WordLookup.isWord(word), word.allSatisfy(\.isASCII),
      (coordinator.fixedSource ?? coordinator.detected ?? .en) == .en
    else { return nil }
    return word
  }

  /// cap：拖下边定的最高多高（W2，0 = 自动：85% / 放得下前三张卡）；拖过的就照它，卡片区里滚
  static func panelHeight(_ height: CGFloat, mustFit: CGFloat, visible: CGFloat, cap: CGFloat = 0)
    -> CGFloat
  {
    let limit =
      cap > 0
      ? min(max(cap, minHeight), visible - 24) : min(max(visible * 0.85, mustFit), visible - 24)
    return min(max(height, minHeight), limit)
  }

  /// 改浮窗高度带不带动画（纯函数，配单测）：有卡正在出字时一律不带，跟着行数一行一行直接长到位（美化与提速 P5：
  /// 窗口帧动画那 0.14–0.18 s 里每帧整块浮窗都要重排一遍，几张卡轮流换行时窗口一直在动画里、和后面来的字抢主线程；
  /// 同启动器、剪贴板打字时）；别的时候变化 8 pt 以上才带（小变化直接设）
  static func animatesResize(from old: CGFloat, to new: CGFloat, streaming: Bool) -> Bool {
    !streaming && abs(new - old) >= 8
  }

  /// 浮窗最矮多高（也是拖下边的下限）
  static let minHeight: CGFloat = 220
  /// 浮窗默认宽度（「恢复默认大小」回到它）
  static let defaultWidth: CGFloat = 420

  // MARK: 顶栏

  /// 窄时（复制即译胶囊占了顶栏、浮窗拖窄）两个胶囊一起收掉「自动」标签（只收一个会让它看着像固定语言），
  /// 还不够才截断语言名
  private var header: some View {
    HStack(spacing: 8) {
      ViewThatFits(in: .horizontal) {
        languages(showsAutoTags: true)
        languages(showsAutoTags: false)
      }
      .frame(maxWidth: .infinity, alignment: .leading)
      if copyToTranslate {
        CopyToTranslateBadge { copyToTranslate = false }
          .transition(reduceMotion ? .opacity : .scale(scale: 0.85).combined(with: .opacity))
      }
      HStack(spacing: 2) {
        // 开关类按钮：开着时品牌粉（mac-whisker §1.2）
        Button {
          pinned.toggle()
        } label: {
          Image(systemName: pinned ? "pin.fill" : "pin")
            .contentTransition(.symbolEffect(.replace))
            .frame(width: 24, height: 24)
            .contentShape(.rect)
        }
        .foregroundStyle(pinned ? Style.brand : .secondary)
        .help(pinned ? "已固定：点别处不收起（⌘P）" : "固定浮窗（⌘P）")
        .accessibilityLabel("固定浮窗")
        .accessibilityValue(pinned ? "已固定" : "未固定")
        MoreMenu(coordinator: coordinator)
      }
      .font(.system(size: Style.FontSize.body, weight: .medium))
      .symbolRenderingMode(.hierarchical)
      .fixedSize()
    }
    .buttonStyle(.plain)
    .frame(height: 28)
    .animation(
      (copyToTranslate ? Style.Motion.pop : .settle).animation(reduced: reduceMotion),
      value: copyToTranslate)
  }

  /// 顶栏语言区的三格：按语言值标 id（两边都自动时各用自己的），互换时 SwiftUI 把同一个语言的胶囊滑到另一边
  private struct LanguageSlot: Identifiable {
    enum Kind { case source, swap, target }
    let id: String
    let kind: Kind
  }

  private var slots: [LanguageSlot] {
    let bothAuto = source == nil && target == nil
    return [
      LanguageSlot(id: source ?? (bothAuto ? "auto-src" : "auto"), kind: .source),
      LanguageSlot(id: "swap", kind: .swap),
      LanguageSlot(id: target ?? (bothAuto ? "auto-dst" : "auto"), kind: .target),
    ]
  }

  /// 源语言胶囊 + 互换钮 + 目标语言胶囊。两个胶囊是同一种视图（languageMenu），互换后同一个语言的元素身份不变，
  /// SwiftUI 才会把它滑到另一边；分成两种视图（或 switch 三个分支）时换边 = 换分支，只会原地交叉淡变
  private func languages(showsAutoTags: Bool) -> some View {
    HStack(spacing: 6) {
      ForEach(slots) { slot in
        if slot.kind == .swap {
          swapButton
        } else {
          languageMenu(isSource: slot.kind == .source, showsAutoTags: showsAutoTags)
        }
      }
    }
  }

  private func languageMenu(isSource: Bool, showsAutoTags: Bool) -> some View {
    let title = isSource ? sourceTitle : targetTitle
    let isAuto = (isSource ? source : target) == nil
    let label = isSource ? String(localized: "源语言") : String(localized: "目标语言")
    return Menu {
      Picker(
        label,
        selection: isSource ? choose(\.source, other: \.target) : choose(\.target, other: \.source)
      ) {
        if isSource {
          Text("自动检测").tag(String?.none)
        } else {
          let pair = Lang.pair(first: first, second: second)
          Text("自动（\(pair.first.title) ⇄ \(pair.second.title)）").tag(String?.none)
        }
        Divider()
        ForEach(Lang.allCases, id: \.self) { Text($0.title).tag(String?.some($0.rawValue)) }
      }
      .pickerStyle(.inline)
    } label: {
      LanguageCapsule(
        title: title,
        showsAutoTag: showsAutoTags && isAuto
          && title != (isSource ? Self.autoDetectTitle : Self.autoTitle))
    }
    .menuStyle(.button)
    .buttonStyle(.plain)
    .menuIndicator(.hidden)
    .help(label)
    .accessibilityLabel(label)
    .accessibilityValue(title)
  }

  /// 原样互换，「自动」也照换（Bob 的做法）；两边都自动时本来就是双向的，不用换。
  /// 箭头转半圈、两个胶囊交换位置，都是 glide（指针驱动的位移；减弱动态效果时瞬时）
  private var swapButton: some View {
    Button {
      withAnimation(Style.Motion.glide.animation(reduced: reduceMotion)) {
        swaps += 1
        (source, target) = (target, source)
      }
    } label: {
      Image(systemName: "arrow.left.arrow.right")
        .font(.system(size: 11, weight: .semibold))
        .rotationEffect(.degrees(Double(swaps) * 180))
        .frame(width: 24, height: 24)
        .background(Style.controlFill, in: .circle)
        .contentShape(.circle)
    }
    .buttonStyle(PressScale())
    .disabled(source == nil && target == nil)
    .opacity(source == nil && target == nil ? Style.disabledOpacity : 1)
    .help("交换语言")
    .accessibilityLabel("交换语言")
  }

  /// 源语言胶囊：自动时显示检测到的语言（还没翻译时写「自动检测」）
  private var sourceTitle: String {
    if let source, let lang = Lang(rawValue: source) { return lang.shortTitle }
    return (coordinator.fixedSource ?? coordinator.detected)?.shortTitle ?? Self.autoDetectTitle
  }

  /// 目标语言胶囊：自动时显示这次实际译成的语言（还没翻译时写「自动」，菜单里有「自动（A ⇄ B）」）
  private var targetTitle: String {
    if let target, let lang = Lang(rawValue: target) { return lang.shortTitle }
    return coordinator.target?.shortTitle ?? Self.autoTitle
  }

  /// 胶囊上还没定下语言时的字（显示和「是不是还没定下」的比对用同一份）
  private static var autoDetectTitle: String { String(localized: "自动检测") }
  private static var autoTitle: String { String(localized: "自动") }

  /// 选成和另一边相同的固定语言时，另一边换成这边原来的值（像交换一样），不会出现「英 → 英」
  private func choose(
    _ side: ReferenceWritableKeyPath<Self, String?>, other: ReferenceWritableKeyPath<Self, String?>
  ) -> Binding<String?> {
    Binding {
      self[keyPath: side]
    } set: { new in
      if new != nil, new == self[keyPath: other] { self[keyPath: other] = self[keyPath: side] }
      self[keyPath: side] = new
    }
  }

  /// 换了源 / 目标语言：浮窗开着才重译。收着时视图还在、偏好照样听得到——别的 Mac 同步来、导入设置换了语言，后台悄悄
  /// 重译一遍白花额度；只记一笔，下次输入翻译打开时再译（resumeInput）
  private func retranslate() {
    guard isShown() else {
      coordinator.languageChanged = true
      return
    }
    if !coordinator.sourceText.isEmpty { coordinator.start() }
  }

  // MARK: 原文区

  /// 原文输入区的左右缩进：7 + NSTextView 自己的 lineFragmentPadding 5 = 12，文字左缘和下面卡片里的字同一条线
  private static let sourceInset: CGFloat = 7

  /// 决定原文输入区多高的几样：变了才重新量（出字时 body 每来一段字算一次，不在里面量）
  private struct SourceMeasure: Equatable {
    let text: String
    let fontSize: CGFloat
    let width: CGFloat
  }

  /// 原文框里有字（组着字也算）：占位藏起来
  private var hasSource: Bool { !coordinator.sourceText.isEmpty || sourceComposing }
  /// 原文框底下那排按钮：有字才出来（界面做减法 A5）。字删光了、译文还在时也留着（收藏、替换原文、盖回原图说的是译文）
  private var showsSourceBar: Bool { hasSource || coordinator.primaryResult != nil }

  private var sourceArea: some View {
    VStack(alignment: .leading, spacing: 6) {
      // 历史开着时焦点在原文框里按 Esc：先关历史（不然会直接关掉浮窗）
      // 左右不加内边距，文字缩进在 horizontalInset 里：滚动条贴原文框右边
      SourceTextView(
        text: $coordinator.sourceText, fontSize: Style.FontSize.title * fontScale,
        horizontalInset: Self.sourceInset,
        showsScroller: sourceOverflows,
        onCancel: coordinator.showsHistory ? { coordinator.showsHistory = false } : nil
      ) {
        coordinator.start()
      } onFocusChange: {
        sourceFocused = $0
        // 丢了焦点（开历史、点进别的输入框）就不算在改了：回来要再点一下或打一个字（美化 V7）
        if !$0, coordinator.sourceTouched { coordinator.sourceTouched = false }
      } onComposingChange: {
        sourceComposing = $0
      } onUserEdit: {
        if !coordinator.sourceTouched { coordinator.sourceTouched = true }
      } onDraft: {
        sourceDraft = $0
      }
      .frame(height: sourceHeight)
      .onChange(
        of: SourceMeasure(
          text: sourceComposing ? sourceDraft : coordinator.sourceText,
          fontSize: Style.FontSize.title * fontScale,
          width: chromeWidth - 24), initial: true
      ) { _, measure in
        (sourceHeight, sourceOverflows) = SourceTextView.fit(
          measure.text, fontSize: measure.fontSize, width: measure.width,
          horizontalInset: Self.sourceInset, maxLines: 4)
      }
      .overlay(alignment: .topLeading) {
        // 划词没取到文字时换一句说明（体检 A16，同一句也播报给 VoiceOver），开始输入就换回平时的。
        // 位置就是输入的第一个字的位置（左 12 = 上面的 7 + 5，上 6 = SourceTextView 的 textContainerInset）：一打字不跳
        if !hasSource {
          Text(coordinator.missedSelection ? "没取到选中的文字，可以直接输入或粘贴" : "输入或粘贴文字，↩ 翻译，⇧↩ 换行")
            .font(.system(size: Style.FontSize.title * fontScale))
            .foregroundStyle(.tertiary)
            .padding(.leading, 12)
            .padding(.top, 6)
            .allowsHitTesting(false)
            // 一打字当场没（跟着下面那条动画淡出的话，会和第一个字、拼音叠在一起半秒，issue #16）
            .transition(.asymmetric(insertion: .opacity, removal: .identity))
        }
      }
      if let note = directionNote {
        Text(note).font(.system(size: Style.FontSize.caption)).foregroundStyle(.secondary)
          .padding(.horizontal, 12)
          .transition(.opacity)
      }
      if showsSourceBar {
        HStack(spacing: 12) {
          Group {
            // 原文是一个英文词时放真人发音（设置里的口音，R3），别的用系统声音
            let word = englishWord(coordinator.sourceText)
            let key =
              word.map { Speaker.key(word: $0, accent: Speaker.preferredAccent) }
              ?? coordinator.sourceText
            Button {
              if let word {
                speaker.toggleWord(word)
              } else {
                speaker.toggle(
                  coordinator.sourceText,
                  language: coordinator.fixedSource ?? coordinator.detected)
              }
            } label: {
              SpeakerLabel(title: "朗读原文", isSpeaking: speaker.speaking == key)
            }
            .symbolEffect(
              .variableColor.iterative.reversing,
              isActive: speaker.speaking == key && !coordinator.sourceText.isEmpty)
            Button("复制原文", systemImage: "doc.on.doc") {
              Paster.write(string: coordinator.sourceText, record: true)
              island?.show("已复制原文", detail: "\(Island.excerpt(coordinator.sourceText))")
            }
            if notesOn {
              Button("记成便签", systemImage: HotKeyAction.noteFromSelection.symbol) {
                coordinator.recordNote(coordinator.sourceText)
              }
            }
            Button("清空", systemImage: "xmark.circle") { coordinator.beginInput() }
          }
          .foregroundStyle(.secondary)
          .disabled(coordinator.sourceText.isEmpty)
          Spacer()
          Button(
            coordinator.isFavorite ? "取消收藏" : "收藏",
            systemImage: coordinator.isFavorite ? "star.fill" : "star"
          ) {
            coordinator.toggleFavorite()
          }
          .foregroundStyle(coordinator.isFavorite ? Color(nsColor: .systemYellow) : .secondary)
          .contentTransition(.symbolEffect(.replace))
          .symbolEffect(.bounce, value: coordinator.isFavorite)
          .disabled(coordinator.primaryResult == nil)
          .help("收藏这次翻译（⌘D），在历史里可以只看收藏")
          // 查单个词时结果是一段释义、讲解卡是一段讲解（issue #35），都不能拿去替换
          if coordinator.replaceSource != nil, !coordinator.isWordLookup,
            !coordinator.primaryExplains
          {
            Button("替换原文", systemImage: "arrow.uturn.backward", action: replaceOriginal)
              .labelStyle(.titleAndIcon)
              .disabled(coordinator.primaryResult == nil)
              .help("用第一个翻译成功的服务的译文替换原文（便签里选中的那一段，或原 App 里选中的文字）")
          }
          // 截图翻译来的（可发现性 H1）：另一种看法就在手边，不用去设置里找
          if let shot = coordinator.overlayShot {
            // 显式 key：设置里的选单项也叫「盖回原图」，英文那边是选项（On the Image），这里是动作
            Button(
              String(localized: "translate.overlayButton", defaultValue: "盖回原图"),
              systemImage: "photo.on.rectangle.angled"
            ) {
              coordinator.overlayOnShot(shot)
            }
            .labelStyle(.titleAndIcon)
            .help("把译文按原来的位置盖回刚才截的图上，钉在框选的原处")
          }
          // 没有常驻「翻译」按钮（N5）：↩ 就是翻译，原文改过、还没重译时才从右下角弹出来
          if coordinator.needsTranslate {
            // 实心胶囊按形状对角：离原文框右、下各 8（比图标那条线往外 4）
            TranslateCapsule { coordinator.start() }
              .padding(.trailing, -4)
              .transition(
                reduceMotion
                  ? .opacity : .scale(scale: 0.6, anchor: .trailing).combined(with: .opacity))
          }
        }
        .labelStyle(.iconOnly)
        .buttonStyle(.borderless)
        .font(.system(size: Style.FontSize.body, weight: .medium))
        .symbolRenderingMode(.hierarchical)
        // 定高：胶囊弹出、收回时原文框不跟着变高
        .frame(height: 24)
        .animation(
          (coordinator.needsTranslate ? Style.Motion.pop : .settle).animation(
            reduced: reduceMotion),
          value: coordinator.needsTranslate
        )
        // 左 10：朗读图标的字形在它的框里左边空 2，左缘正好落在 12（和原文同一条线）；右 12：星标和卡片右上角的按钮同一条线
        .padding(.leading, 10)
        .padding(.trailing, 12)
        .transition(.opacity)
      }
    }
    .padding(.top, 8)
    .padding(.bottom, 8)
    // 「检测到 X，仍按 Y 翻译」检测完才来：展开出来，不一下子把卡片往下推（5b C8）
    .animation(Style.Motion.settle.animation(reduced: reduceMotion), value: directionNote)
    // 折行、有字没字：框跟着长高，下面的卡片让开，不一跳一跳（A5）
    .animation(Style.Motion.settle.animation(reduced: reduceMotion), value: sourceHeight)
    .animation(Style.Motion.settle.animation(reduced: reduceMotion), value: hasSource)
    .animation(Style.Motion.settle.animation(reduced: reduceMotion), value: showsSourceBar)
    .modifier(
      InputBox(
        isFocused: Self.showsSourceFocus(
          focused: sourceFocused, touched: coordinator.sourceTouched, composing: sourceComposing)))
  }

  /// 原文框画不画强调色焦点环（美化 V7，用户拍板「平时中性发丝线，点进去改字才换焦点框」；mac-whisker 翻译）：拿着焦点，
  /// 并且在改——这次呼出后在框里点过或改过字（touched = TranslateCoordinator.sourceTouched），或者输入法正在组字。
  /// 呼出时带进来的原文、按 ↩ 重翻都不算（那时 touched 被清零），键盘焦点照旧在框里。纯函数，配单测
  static func showsSourceFocus(focused: Bool, touched: Bool, composing: Bool) -> Bool {
    focused && (touched || composing)
  }

  /// 只在出乎所选时写一行：固定目标正好是原文语言而改译了另一端；固定源和检测结果对不上（照所选发出，只提示）
  private var directionNote: String? {
    if let abandoned = coordinator.abandonedTarget, let to = coordinator.target {
      return String(localized: "原文已是\(abandoned.title)，改译成\(to.title)")
    }
    if let fixedSource = coordinator.fixedSource, let detected = coordinator.detected,
      !detected.isSameLanguage(as: fixedSource)
    {
      return String(localized: "检测到\(detected.title)，仍按\(fixedSource.title)翻译")
    }
    return nil
  }

  // MARK: 结果

  /// 结果区现在是哪一种（提示、没有服务、只能查词、空白、卡片）：换的时候交叉淡变
  private var resultsPhase: Int {
    if coordinator.notice != nil { return 0 }
    if coordinator.services.enabled.isEmpty { return 1 }
    if coordinator.cards.isEmpty { return coordinator.onlyDictionaries ? 2 : 3 }
    return 4
  }

  /// 提示 / 没有服务 / 还没翻译：共用的空状态（Shell/Style 的 EmptyState），四周留 20（标题长了折行时不贴边）。
  /// 去设置的两个按钮是主按钮（BrandButtonStyle）：这时面板里该点的就是它
  @ViewBuilder private var results: some View {
    if let notice = coordinator.notice {
      EmptyState(symbol: "exclamationmark.bubble", title: "\(notice)") {
        // 只有授权类提示才给按钮（以前任何提示都挂「打开辅助功能设置」）
        if let permission = coordinator.noticePermission {
          Button(permission.settingsTitle, action: permission.openSettings)
            .buttonStyle(BrandButtonStyle())
        }
      }
      .padding(Self.emptyStateInset)
    } else if coordinator.services.enabled.isEmpty {
      EmptyState(symbol: "character.bubble", title: "没有启用的翻译服务") {
        Button("打开翻译设置") { coordinator.openSettings(nil) }.buttonStyle(BrandButtonStyle())
      }
      .padding(Self.emptyStateInset)
    } else if coordinator.cards.isEmpty, coordinator.onlyDictionaries {
      EmptyState(symbol: "character.book.closed", title: "启用的服务只能查单词") {
        VStack(spacing: 12) {
          Text("翻译句子要再启用一个翻译服务").foregroundStyle(.secondary)
          Button("打开翻译设置") { coordinator.openSettings(nil) }.buttonStyle(BrandButtonStyle())
        }
      }
      .padding(Self.emptyStateInset)
    } else if coordinator.cards.isEmpty {
      EmptyState(title: "划词、截图或输入后开始翻译") {
        VStack(spacing: 6) {
          ForEach(
            [HotKeyAction.selectionTranslate, .screenshotTranslate, .inputTranslate], id: \.self
          ) {
            action in
            HStack {
              Text(action.title).foregroundStyle(.secondary)
              Spacer()
              if let hotKey = action.hotKey {
                KeyCap(hotKey.display)
              } else {
                Text("未设置").foregroundStyle(.tertiary)
              }
            }
            .font(.system(size: Style.FontSize.body))
            .frame(width: 200)
          }
        }
      }
      .padding([.horizontal, .top], Self.emptyStateInset)
    } else {
      ScrollView {
        VStack(spacing: 10) {
          if let entry = coordinator.dictionary {
            DictionaryCardView(
              entry: entry, language: coordinator.detected, speaker: speaker, fontScale: fontScale
            )
            .transition(reduceMotion ? .opacity : .move(edge: .top).combined(with: .opacity))
          }
          ForEach(Array(coordinator.cards.enumerated()), id: \.element.id) { index, card in
            // 单词卡：大模型的单词模式、词典类服务（有道词典）
            let wordStyle =
              card.service.kind.isDictionary
              || (coordinator.isWordLookup && card.service.isStreaming)
            ProviderCardView(
              card: card, index: index, language: coordinator.target, speaker: speaker,
              fontScale: fontScale, wordStyle: wordStyle,
              explains: coordinator.explains(card.service),
              pronounce: wordStyle ? coordinator.translatedSource.flatMap(englishWord) : nil,
              isCollapsed: collapsed.contains(card.id),
              copyTick: coordinator.copiedCard == card.id ? coordinator.copyTick : 0,
              onUseFree: coordinator.freeFallback(for: card).map { kind in
                { coordinator.useFreeService(kind) }
              }
            ) {
              // 折叠着点重新翻译 = 展开并翻译（没翻的那张由展开去跑，见 onChange(of: collapsedServices)）
              if collapsed.contains(card.id) {
                toggleCollapse(card.id)
              } else if card.state == .idle {
                coordinator.expand(card.id)
              }
              if card.state != .idle { coordinator.retry(card.id) }
            } onCopy: {
              coordinator.copyCard(card.id)
            } onToggleCollapse: {
              toggleCollapse(card.id)
            } onOpenSettings: {
              // 直达这个服务的详情页（体检 C5）
              coordinator.openSettings(card.id)
            }
            .onGeometryChange(for: CGFloat.self) {
              $0.frame(in: .named(Self.resultsSpace)).maxY
            } action: {
              if index == 2 { thirdCardBottom = $0 }
            }
          }
        }
        .coordinateSpace(.named(Self.resultsSpace))
        .padding(.horizontal, 12)
        .padding(.bottom, 10)
        .animation(
          Style.Motion.settle.animation(reduced: reduceMotion), value: coordinator.dictionary
        )
        .onGeometryChange(for: CGFloat.self) {
          $0.size.height
        } action: {
          resultsHeight = $0
        }
      }
    }
  }

  /// 空状态四周的留白（浮窗的结果区和翻译历史共用）
  static let emptyStateInset: CGFloat = 20

  /// 结果区卡片堆的坐标系（量第三张卡的下沿；在滚动内容里，滚动不影响）。
  /// nonisolated：onGeometryChange 的取值闭包（@Sendable，系统可能不在主线程调）里要读它
  private nonisolated static let resultsSpace = "translateResults"

  private var collapsed: Set<String> {
    TranslateCoordinator.collapsedIDs(collapsedServices)
  }

  private func toggleCollapse(_ id: String) {
    var set = collapsed
    if set.remove(id) == nil { set.insert(id) }
    collapsedServices = set.sorted().joined(separator: "\n")
  }
}

/// 28 pt 语言胶囊：语言名 +（自动且已知实际语言时）灰字「自动」+ 10 pt 下拉箭头，间距 4；窄时语言名截断
private struct LanguageCapsule: View {
  let title: String
  let showsAutoTag: Bool

  var body: some View {
    HStack(spacing: 4) {
      // 窄的时候只让语言名截断，「自动」标签和箭头不挤
      Text(title)
        .font(.system(size: Style.FontSize.body, weight: .medium))
        .lineLimit(1)
        .truncationMode(.middle)
        .contentTransition(.opacity)  // 不用 interpolate：见 ClipboardPanelView 底栏的条数
        .layoutPriority(-1)
      // 次要灰字、没有底（美化 V7：原来是强调色小胶囊，顶上粉的地方太多；强调色只标现在该操作的东西）
      if showsAutoTag {
        Text("自动")
          .font(.system(size: Style.FontSize.caption, weight: .semibold))
          .foregroundStyle(Style.noteText)
          .padding(.horizontal, 4)
          .fixedSize()
      }
      Image(systemName: "chevron.down")
        .font(.system(size: 10, weight: .semibold))
        .foregroundStyle(.secondary)
        .fixedSize()
    }
    .padding(.leading, 12)
    .padding(.trailing, 10)
    .frame(height: 28)
    .background(Style.controlFill, in: .capsule)
    .contentShape(.capsule)
  }
}

/// 顶栏「⋯」菜单（N6）：翻译历史 ⌘Y、导出（体检 C6，和设置 › 翻译、历史 ⌘K 同一个 HistoryMenu.export）
/// 与条数、复制即译和截图翻译盖回原图两个开关、设置 ⌘,，「清空历史…」单独一组放在最后（第五轮体检 U4②：HIG 危险命令放最后，找导出时不擦到它）。
/// 菜单项的键位和 TranslateCoordinator.handleKeyEquivalent 一致（那边先处理，这里只是显示）；
/// 浮窗快捷键不再塞进按钮 help。清空的确认框挂在根视图上（历史 ⌘K 也开它）
private struct MoreMenu: View {
  @Bindable var coordinator: TranslateCoordinator
  @AppStorage(Prefs.translateCopyToTranslate) private var copyToTranslate = false
  @AppStorage(Prefs.translateScreenshotOverlay) private var screenshotOverlay = false
  @Environment(Island.self) private var island: Island?

  var body: some View {
    let history = coordinator.history
    let _ = history.revision  // 增删、收藏后刷新条数
    let counts = history.counts
    Menu {
      Toggle("翻译历史", isOn: $coordinator.showsHistory)
        .keyboardShortcut("y")
      Menu("导出") { HistoryExportItems(history: history, island: island) }
        .disabled(counts.total == 0)
      Text("共 \(counts.total) 条 · 收藏 \(counts.favorites)")
      Divider()
      Toggle("复制即译", isOn: $copyToTranslate)
      // 和 设置 › 翻译「截图翻译：在浮窗里看 / 盖回原图」是同一个偏好（可发现性 H1）
      Toggle("截图翻译盖回原图", isOn: $screenshotOverlay)
      Divider()
      Button("设置…") { coordinator.openSettings(nil) }
        .keyboardShortcut(",")
      Divider()
      Button("清空历史…", role: .destructive) { coordinator.confirmsClearHistory = true }
        .disabled(counts.total == counts.favorites)
    } label: {
      // 字形贴着点击框的右边：顶栏最右的东西贴外缘（离窗口 12），和左边贴着外缘的语言胶囊对称。
      // −1.5：13 medium 的「⋯」右边有 1.5 的留白，让掉它最右那个点才正好在外缘上
      Image(systemName: "ellipsis")
        .padding(.trailing, -1.5)
        .frame(width: 24, height: 24, alignment: .trailing)
        .contentShape(.rect)
    }
    .menuStyle(.button)
    .buttonStyle(.plain)
    .menuIndicator(.hidden)
    .foregroundStyle(.secondary)
    .help("更多：翻译历史、导出、复制即译、设置")
    .accessibilityLabel("更多")
  }
}

/// 复制即译开着时顶栏的品牌粉状态胶囊（N6）：点一下关掉。只放字（22 高、11 medium、左右 10）：
/// 默认 420 宽、两边都自动时顶栏正好放得下两个「自动」标签和它
private struct CopyToTranslateBadge: View {
  let turnOff: () -> Void

  var body: some View {
    Button(action: turnOff) {
      // 英文用短说法（On Copy）：全称把顶栏的语言胶囊挤成「Si…ese」；悬停提示、读屏照旧写全称
      Text(
        LocalizedStringResource(
          "translate.copyBadge", defaultValue: "复制即译", comment: "顶栏的状态胶囊（短说法）：复制即译开着")
      )
      .font(.system(size: Style.FontSize.caption, weight: .medium))
      .foregroundStyle(Style.brandInk)
      .padding(.horizontal, 10)
      .frame(height: 22)
      .background(Style.brand.opacity(0.16), in: .capsule)
      .contentShape(.capsule)
    }
    .buttonStyle(PressScale())
    .fixedSize()
    .help("复制即译已开启：复制文字后自动翻译。点一下关闭")
    .accessibilityLabel("复制即译已开启")
    .accessibilityHint("关闭复制即译")
  }
}

/// 原文框右下角的「翻译 ↩」（N5）：品牌粉实心胶囊（主按钮），只在原文改过、还没重译时出现
private struct TranslateCapsule: View {
  let action: () -> Void

  var body: some View {
    Button(action: action) {
      HStack(spacing: 4) {
        Text("翻译")
        Text("↩").opacity(0.75)
      }
      .font(.system(size: Style.FontSize.body, weight: .semibold))
      .foregroundStyle(Style.onBrand)
      .padding(.horizontal, 12)
      .frame(height: 24)
      .background(Style.brand, in: .capsule)
      .contentShape(.capsule)
    }
    .buttonStyle(PressScale())
    .help("翻译改过的原文（↩）")
    .accessibilityLabel("翻译")
    .accessibilityHint("原文改过了，按回车键也可以翻译")
  }
}
