// 设置 › 转文字（插件）在右边演示窗格里的画面（2026-12-18 推到全部页；骨架在 SettingsDemoPane.swift，共用小件在 PaneParts.swift）。
// 两种场景（同一种场景里扫过只是那一圈挪）：
// - 文字稿（没停在哪一行、识别语言、转一个文件、词表）：访达里一个「会议录音」文件夹，录音旁边一份同名的 .md；右边文字稿窗口
//   （工具栏上识别的语言、「文字稿 | 总结」，一条播放条，一段段带时间的字），字照识别语言写（中文、英文；别的语言照英文摆）；
//   转一个文件停在行上循环演选中录音 → 旁边长出 .md、窗口打开；词表：认错的那个词（橙色）照词表的写法改成对的（强调色下划线），
//   词表空着时留着错的
// - 边录边转（边录边出字、跟着改）：正在开的视频会议，屏幕底部录制 HUD 上面一块深色字幕，「我」「对方」分开标；
//   跟着改停在行上循环演说完一句、认错的「定上」被大模型改成「顶上」（关着留着错的）；边录边出字关着时那里一圈虚线
// 一切是摆出来的：不识别、不录、不发给大模型、不写偏好。

import SwiftUI
import UniformTypeIdentifiers

struct TranscribePane: View {
  let item: SettingsItem?
  let step: Int
  @AppStorage(Prefs.transcribeLanguage) private var language = ""
  @AppStorage(Prefs.translateFirst) private var translateFirst = Lang.zhHans.rawValue
  @AppStorage(Prefs.transcribeGlossary) private var glossary = ""
  @AppStorage(Prefs.transcribeLive) private var live = false
  @AppStorage(Prefs.transcribeLiveCorrect) private var liveCorrect = false
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  enum Spot: Hashable { case transcript, md, term, captions, fix }

  private static let size = SettingsPaneCard.picture

  static func point(_ item: SettingsItem?) -> PanePoint {
    switch item {
    case .transcribeLanguage?:
      PanePoint(spot: Spot.transcript, tag: "文字稿", note: "照这种语言认；一次只认一种，没装的语言第一次转时问你要不要下载。")
    case .transcribeOpen?:
      PanePoint(
        spot: Spot.md, tag: "同名的 .md", note: "选一个音频或视频，文字稿存在它旁边，名字一样。", beats: [1000, 2200])
    case .transcribeLive?:
      PanePoint(
        spot: Spot.captions, tag: "字幕", note: "录屏、录音时屏幕底部出字，录完就是文字稿；两路都录时分开标「我」「对方」。")
    case .transcribeLiveCorrect?:
      PanePoint(
        spot: Spot.fix, tag: "改过的字", note: "每说完一句就交给大模型改错字，改过的标出来、能撤回。", beats: [1200, 2200])
    case .transcribeGlossary?:
      PanePoint(spot: Spot.term, tag: "词表里的写法", note: "纠错和总结时照词表的写法改人名、产品名、术语。")
    case .transcribeHoldToTalk?:
      PanePoint(note: "在哪个 App 里都行：按住一个键说话，松开就把识别出的字打进光标处。")
    case .transcribeHoldKey?:
      PanePoint(note: "右边的 ⌘、⌥、⌃、⇧ 选一个，或者录一个组合按住。")
    default:
      PanePoint(title: "转文字现在的样子", note: "停在左边任意一行上，这里就指给你看它管的是哪一块。")
    }
  }

  private var isLive: Bool { item == .transcribeLive || item == .transcribeLiveCorrect }

  var body: some View {
    ZStack(alignment: .topLeading) {
      PaneDesk()
      if isLive { liveScene } else { fileScene }
    }
    .frame(width: Self.size.width, height: Self.size.height, alignment: .topLeading)
    .clipped()
    .animation(
      reduceMotion ? nil : Style.Motion.settle.curve,
      value: [language, translateFirst, glossary, "\(live)", "\(liveCorrect)"]
    )
    .accessibilityHidden(true)
  }

  // MARK: 识别的语言

  private var locale: Locale { Locale(identifier: language.isEmpty ? translateFirst : language) }

  /// 文字稿写中文还是英文（别的语言照英文摆）
  private var chinese: Bool { locale.language.languageCode?.identifier == "zh" }

  /// 照识别的语言取那一份（不跟界面语言走）
  private func spoken(_ line: LocalizedStringResource) -> String {
    chinese ? line.chinese : line.english
  }

  /// 词表的第一个词；空着时用例子里那个对的写法
  private var term: String? {
    glossary.split(whereSeparator: \.isNewline)
      .map { $0.trimmingCharacters(in: .whitespaces) }
      .first { !$0.isEmpty }
  }

  // MARK: 文字稿

  private var opened: Bool { item != .transcribeOpen || step >= 1 }

  private var fileScene: some View {
    ZStack(alignment: .topLeading) {
      PaneWindow(title: Text("会议录音"), size: CGSize(width: 104, height: 70)) {
        VStack(alignment: .leading, spacing: 1) {
          fileRow(.mpeg4Audio, "周会 12-18.m4a", selected: !opened)
          if opened {
            fileRow(.plainText, "周会 12-18.md", selected: item == .transcribeOpen)
              .paneSpot(Spot.md)
              .transition(.opacity.combined(with: .move(edge: .top)))
          }
          fileRow(.mpeg4Audio, "访谈 12-11.m4a", selected: false)
        }
        .padding(4)
      }
      .offset(x: 8, y: 104)
      if opened {
        transcriptWindow
          .offset(x: 78, y: 16)
          .transition(.opacity.combined(with: .scale(scale: 0.92, anchor: .topLeading)))
      }
    }
  }

  private func fileRow(_ type: UTType, _ name: LocalizedStringResource, selected: Bool)
    -> some View
  {
    HStack(spacing: 3) {
      PaneFileIcon(type: type).frame(width: 10, height: 10)
      Text(plain: name).font(.system(size: 5.5)).lineLimit(1)
      Spacer(minLength: 0)
    }
    .foregroundStyle(selected ? Color.white : Color(nsColor: .textColor))
    .padding(.horizontal, 3)
    .frame(height: 12)
    .background(
      RoundedRectangle(cornerRadius: 3).fill(
        selected ? Color(nsColor: .selectedContentBackgroundColor) : .clear))
  }

  /// 文字稿窗口：工具栏（语言、文字稿 | 总结）、播放条、三段带时间的字
  private var transcriptWindow: some View {
    PaneWindow(title: Text("周会 12-18"), size: CGSize(width: 170, height: 132)) {
      VStack(alignment: .leading, spacing: 5) {
        HStack(spacing: 4) {
          HStack(spacing: 2) {
            Image(systemName: "globe").font(.system(size: 5))
            Text(verbatim: TranscribeCenter.languageName(locale)).lineLimit(1)
            Image(systemName: "chevron.up.chevron.down").font(.system(size: 3.5))
          }
          .font(.system(size: 5.5))
          .padding(.horizontal, 3)
          .frame(height: 9)
          .background(Color.primary.opacity(0.07), in: RoundedRectangle(cornerRadius: 2.5))
          Spacer(minLength: 0)
          HStack(spacing: 0) {
            Text("文字稿").padding(.horizontal, 3).frame(height: 8)
              .background(
                RoundedRectangle(cornerRadius: 2).fill(Color(nsColor: .controlBackgroundColor)))
            Text("总结").padding(.horizontal, 3).foregroundStyle(.secondary)
          }
          .font(.system(size: 5))
          .padding(1)
          .background(Color.primary.opacity(0.07), in: RoundedRectangle(cornerRadius: 3))
        }
        HStack(spacing: 4) {
          Image(systemName: "play.fill").font(.system(size: 6))
          Capsule().fill(Color.primary.opacity(0.12)).frame(height: 2.5)
            .overlay(alignment: .leading) {
              Capsule().fill(Style.brand).frame(width: 30, height: 2.5)
            }
          Text(verbatim: "12:40").font(.system(size: 5).monospacedDigit()).foregroundStyle(
            .secondary)
        }
        paragraph("00:03", Text(verbatim: spoken("我们先看一下这周的进度。")))
        paragraph(
          "00:18", Text(verbatim: spoken("首页改版下周三上线，搜索框挪到顶上。")), current: true)
        paragraph("00:41", glossaryLine).paneSpot(Spot.term, also: [Spot.transcript, Spot.md])
        Spacer(minLength: 0)
      }
      .foregroundStyle(Color(nsColor: .textColor))
      .padding(6)
    }
    .paneSpot(Spot.transcript, also: [Spot.term, Spot.md])
  }

  private func paragraph(_ time: String, _ text: Text, current: Bool = false) -> some View {
    HStack(alignment: .firstTextBaseline, spacing: 4) {
      Text(verbatim: time).font(.system(size: 5, weight: .medium).monospacedDigit())
        .foregroundStyle(Style.brandInk)
      text.font(.system(size: 6)).lineLimit(2).fixedSize(horizontal: false, vertical: true)
      Spacer(minLength: 0)
    }
    .padding(2)
    .background(
      RoundedRectangle(cornerRadius: 2.5).fill(current ? Style.selectedFill : .clear))
  }

  /// 第三段：「下周设置页换成 SwiftUI 来写」——停在词表上时，认错的那个词（橙色、下划线）照词表的写法改成对的（强调色下划线）
  private var glossaryLine: Text {
    let lead = Text(verbatim: spoken("下周设置页换成") + gap)
    let tail = Text(verbatim: gap + spoken("来写。"))
    guard item == .transcribeGlossary else { return lead + Text(verbatim: "SwiftUI") + tail }
    let fixed = term != nil
    let marked = Text(verbatim: term ?? spoken("斯威夫特 UI"))
      .foregroundStyle(fixed ? Style.brandInk : Color(nsColor: .systemOrange))
      .underline(true, color: fixed ? Style.brand : Color(nsColor: .systemOrange))
    return lead + marked + tail
  }

  /// 拼一句时词和词之间：中文不空，英文空一格
  private var gap: String { chinese ? "" : " " }

  // MARK: 边录边转

  private var liveScene: some View {
    ZStack(alignment: .topLeading) {
      meeting.offset(x: 14, y: 16)
      if live {
        captions
      } else {
        // 边录边出字关着：字幕会在的地方一圈虚线（停在跟着改上也圈它：那一行这时是灰的）
        PaneGhost(radius: 6).frame(width: 196, height: 40)
          .paneSpot(item == .transcribeLiveCorrect ? Spot.fix : Spot.captions)
          .offset(x: 30, y: 114)
      }
      recordingHUD.frame(width: Self.size.width).offset(y: Self.size.height - 18)
    }
  }

  /// 正在开的视频会议：两格画面（对方、我）
  private var meeting: some View {
    PaneWindow(title: Text("周会"), size: CGSize(width: 228, height: 96)) {
      HStack(spacing: 4) {
        tile("person.crop.circle.fill", Text("林晓"), color: Color(red: 0.36, green: 0.5, blue: 0.72))
        tile("person.crop.circle.fill", Text("我"), color: Color(red: 0.42, green: 0.6, blue: 0.5))
      }
      .padding(5)
    }
  }

  private func tile(_ symbol: String, _ name: Text, color: Color) -> some View {
    ZStack(alignment: .bottomLeading) {
      color
      Image(systemName: symbol).font(.system(size: 26)).foregroundStyle(.white.opacity(0.85))
        .frame(maxWidth: .infinity, maxHeight: .infinity)
      name.font(.system(size: 5.5, weight: .medium)).foregroundStyle(.white)
        .padding(.horizontal, 3).frame(height: 8)
        .background(.black.opacity(0.35), in: Capsule())
        .padding(3)
    }
    .clipShape(RoundedRectangle(cornerRadius: 4, style: .continuous))
  }

  /// 字幕：最近三句，白字定稿、灰字草稿，「我」「对方」分开标；跟着改的那一句里「定上」改成「顶上」
  private var captions: some View {
    let fixed = liveCorrect && item == .transcribeLiveCorrect && step >= 1
    return VStack(alignment: .leading, spacing: 2) {
      captionLine(Text("对方"), Text(verbatim: spoken("首页改版下周三能上线吗？")), draft: false)
      captionLine(Text("我"), correctedLine(fixed: fixed), draft: false)
        .paneSpot(Spot.fix, also: [Spot.captions])
      captionLine(Text("对方"), Text(verbatim: spoken("好，那就这么定。")), draft: true)
    }
    .padding(.horizontal, 7)
    .padding(.vertical, 5)
    .frame(width: 196, alignment: .leading)
    .background(
      Color(nsColor: Style.HUD.fill), in: RoundedRectangle(cornerRadius: 7, style: .continuous)
    )
    .paneSpot(Spot.captions, also: [Spot.fix])
    .offset(x: 30, y: 114)
    .transition(.opacity.combined(with: .move(edge: .bottom)))
  }

  private func captionLine(_ who: Text, _ text: Text, draft: Bool) -> some View {
    HStack(alignment: .firstTextBaseline, spacing: 4) {
      who.font(.system(size: 5, weight: .semibold))
        .foregroundStyle(Color(nsColor: Style.HUD.secondaryText))
        .frame(width: 16, alignment: .leading)
      text.font(.system(size: 6.5, weight: .medium))
        .foregroundStyle(
          draft ? Color(nsColor: Style.HUD.tertiaryText) : Color(nsColor: Style.HUD.text)
        )
        .lineLimit(1)
    }
  }

  /// 「搜索框要挪到定上吗」：认错的「定上」（橙色），跟着改开着时说完一句改成「顶上」（强调色下划线）
  private func correctedLine(fixed: Bool) -> Text {
    let lead = Text(verbatim: spoken("那搜索框要挪到") + gap)
    let word = Text(verbatim: fixed ? spoken("顶上") : spoken("定上"))
      .foregroundStyle(fixed ? Style.brand : Color(nsColor: .systemOrange))
      .underline(true, color: fixed ? Style.brand : Color(nsColor: .systemOrange))
    let tail = Text(verbatim: spoken("吗？"))
    return lead + word + tail
  }

  /// 屏幕底部的录制 HUD（字幕在它上面）
  private var recordingHUD: some View {
    HStack(spacing: 4) {
      Circle().fill(Color(nsColor: .systemRed)).frame(width: 4, height: 4)
      Text(verbatim: "0:42").font(.system(size: 6.5, weight: .medium).monospacedDigit())
      Image(systemName: "speaker.wave.2.fill").font(.system(size: 5))
        .foregroundStyle(Color(nsColor: Style.Shot.accent))
      Image(systemName: "mic.fill").font(.system(size: 5))
        .foregroundStyle(Color(nsColor: Style.Shot.accent))
      Image(systemName: "stop.fill").font(.system(size: 4))
        .foregroundStyle(Color(nsColor: Style.Shot.onAccent))
        .frame(width: 9, height: 9)
        .background(Circle().fill(Color(nsColor: Style.Shot.accent)))
    }
    .foregroundStyle(Color(nsColor: Style.HUD.text))
    .padding(.horizontal, 6)
    .frame(height: 13)
    .background(
      Color(nsColor: Style.HUD.fill), in: RoundedRectangle(cornerRadius: 5, style: .continuous))
  }
}
