// 快速记一条的面板（Panel 皮肤，mac-whisker/notes.md「快速记一条」；状态和规则在 NoteCapture.swift）：
// 顶上一行「记到」+ 记到哪（记成新便签时是一个标题框，占位「标题（可不填）」；记到已有的某条时是那条的标题，不能改）
// + 右边一排目的地（新便签 + 最近的 8 条，各是它的纸色圆点，选中的外面一圈强调色）；
// 中间是多行输入框（SourceTextView：↩ 记下、⇧↩ 换行，输入法组字时不误提交；记成新便签时 Tab 去标题框），3 行起、最多 8 行；
// 贴了图（X5）时输入框下面一排缩略图（56 高，悬停出 ×），还在存的先占一个灰块；
// 底栏左边是键位（只提示、不能点，secondary），存不了时换成原因；右边「记下 ↩」。

import SwiftUI

struct NoteCaptureView: View {
  @Bindable var model: NoteCaptureModel
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  /// 输入法正在组字（组着的字还没进 draft）：占位先藏起来
  @State private var composing = false

  private typealias Layout = NoteCaptureModel.Layout

  var body: some View {
    VStack(spacing: 0) {
      header.frame(height: Layout.headerHeight)
      Hairline()
      editor
      if model.images.count + model.storing > 0 { pictures }
      Hairline()
      bar
    }
  }

  // MARK: 记到哪

  /// 线头和左右内边距用搜索线的（和启动器、剪贴板顶上那一行同一条左边线）
  private var header: some View {
    let shown = model.hovered ?? model.selectedIndex
    // 鼠标停在别的目的地上：先写它的名字（secondary：还没选）
    let peeks = shown != model.selectedIndex
    return SearchLine(symbol: "square.and.pencil") {
      Text("记到").foregroundStyle(.secondary)
      ZStack(alignment: .leading) {
        // 标题框在偷看别的目的地时留在原处、只是先看不见：拆掉它，正拿着的焦点就掉了
        if model.hasTitleField { titleField.opacity(peeks ? 0 : 1) }
        if peeks || !model.hasTitleField {
          Text(model.title(of: shown))
            .foregroundStyle(peeks ? .secondary : .primary)
            .lineLimit(1)
            .truncationMode(.tail)
            .accessibilityHidden(true)
        }
      }
      Spacer(minLength: 12)
      HStack(spacing: 8) {
        ForEach(0...model.destinations.count, id: \.self) { destination($0) }
      }
      // 每个圆点外面留了 4 pt 给选中圈：往右让 4，最后一个圆点自己的右边和底栏「记下 ↩」同一条右边线
      .padding(.trailing, -4)
      .accessibilityElement(children: .contain)
      .accessibilityLabel("记到哪")
    }
    .font(.system(size: Style.FontSize.body))
  }

  /// 新便签的标题框（可不填）。不是面板呼出时聚焦的那个（焦点在正文），正文里按 Tab 才过来；这里 Tab / ↩ / ↓ 回正文
  /// （↩ 不保存），Esc 同正文里的 Esc。字的左边线和记到已有的便签时那行标题是同一条（截图自检量过，不用再让）
  private var titleField: some View {
    CommandTextField(
      text: $model.title, placeholder: String(localized: "标题（可不填）"), fontSize: Style.FontSize.body,
      maxLength: Note.maxTitleLength, focusRequest: model.titleFocus,
      onCommand: { selector in
        switch selector {
        case #selector(NSResponder.insertTab(_:)), #selector(NSResponder.insertBacktab(_:)),
          #selector(NSResponder.insertNewline(_:)), #selector(NSResponder.moveDown(_:)):
          model.focusBody()
        case #selector(NSResponder.cancelOperation(_:)): model.cancel()
        default: return false
        }
        return true
      }
    )
    .frame(height: 18)
    .frame(maxWidth: .infinity)
    .accessibilityLabel("新便签的标题")
  }

  /// 一个目的地：新便签是带加号的圆，已有的是它的纸色圆点；选中的外面隔 2 pt 一圈强调色（生效的范围）
  private func destination(_ index: Int) -> some View {
    let selected = model.selectedIndex == index
    let notes = model.destinations
    return Button {
      model.select(index)
    } label: {
      Group {
        if index == 0 {
          Image(systemName: "plus")
            .font(.system(size: 10, weight: .semibold))
            .foregroundStyle(.secondary)
            .frame(width: 18, height: 18)
            .background(Style.controlFill, in: .circle)
            .overlay(Circle().hairlineBorder())
        } else {
          NoteDot(paper: .of(notes[index - 1]), size: 18)
        }
      }
      .padding(4)
      .overlay {
        if selected { Circle().strokeBorder(Style.brand, lineWidth: 2).transition(.opacity) }
      }
      .contentShape(.circle)
    }
    .buttonStyle(.plain)
    .animation(Style.Motion.snap.animation(reduced: reduceMotion), value: selected)
    .background {
      // 浮层不激活本 App，SwiftUI 的 onHover 不可靠（同启动器的行）
      HoverTracker { inside in
        if inside { model.hovered = index } else if model.hovered == index { model.hovered = nil }
      }
    }
    .accessibilityLabel(index == 0 ? "新便签" : "记到「\(model.title(of: index))」")
    .accessibilityAddTraits(selected ? .isSelected : [])
  }

  // MARK: 输入框

  /// 滚动区铺满面板宽、文字缩进放在 horizontalInset 里（13 + NSTextView 自己的 5 = 18，和上下两行同一条左边线）：
  /// 滚动条贴面板右边
  private var editor: some View {
    // 记成新便签时 Tab 去标题框；记到已有的某条时没有标题框，Tab 照常是制表符
    let onTab: (() -> Void)? = model.hasTitleField ? { model.focusTitle() } : nil
    return SourceTextView(
      text: $model.draft, fontSize: Layout.fontSize, horizontalInset: Layout.margin - 5,
      focusRequest: model.bodyFocus, onCancel: model.cancel, onSubmit: { model.save() },
      onTab: onTab, onComposingChange: { composing = $0 }
    )
    .accessibilityLabel("便签内容")
    .frame(height: NoteCaptureModel.textHeight(for: model.draft) + 2 * Layout.textInset)
    .overlay(alignment: .topLeading) {
      if model.draft.isEmpty && !composing {
        Text("记点什么…")
          .font(.system(size: Layout.fontSize))
          .foregroundStyle(.tertiary)
          .padding(.leading, Layout.margin)
          .padding(.top, Layout.textInset)
          .allowsHitTesting(false)
          .accessibilityHidden(true)
      }
    }
    .padding(.vertical, Layout.textPadding)
  }

  // MARK: 贴的图（X5）

  private var pictures: some View {
    ScrollView(.horizontal, showsIndicators: false) {
      HStack(spacing: 8) {
        ForEach(model.images, id: \.self) { image in
          CaptureThumbnail(image: image, store: model.store.images) { model.removeImage(image) }
        }
        ForEach(0..<model.storing, id: \.self) { _ in
          RoundedRectangle(cornerRadius: Style.Radius.control, style: .continuous)
            .fill(Style.controlFill)
            .frame(width: Layout.thumbnail, height: Layout.thumbnail)
            .overlay { ProgressView().controlSize(.small) }
        }
      }
      .padding(.horizontal, Layout.margin)
    }
    .frame(height: Layout.imageRow)
    .accessibilityElement(children: .contain)
    .accessibilityLabel("贴的图片")
  }

  // MARK: 底栏

  private var bar: some View {
    let count = model.destinations.count
    return HStack(spacing: 12) {
      if let notice = model.notice {
        BarNoticeView(notice: notice, undo: {})
          .transition(reduceMotion ? .opacity : AnyTransition(.blurReplace))
      } else {
        hint("换行", "⇧↩")
        if model.hasTitleField { hint("标题", "⇥") }
        hint("新便签", "⌘1")
        if count > 0 { hint("记到已有的", count == 1 ? "⌘2" : "⌘2–\(count + 1)") }
        hint("取消", "Esc")
      }
      Spacer(minLength: 8)
      Button {
        model.save()
      } label: {
        HStack(spacing: 6) {
          Text("记下")
          KeyCap("↩", primary: true).accessibilityHidden(true)
        }
        .opacity(model.canSave ? 1 : Style.disabledOpacity)
      }
      .disabled(!model.canSave)
      .accessibilityLabel("记下")
    }
    .animation(Style.Motion.settle.animation(reduced: reduceMotion), value: model.notice)
    .font(.system(size: Style.FontSize.caption))
    .lineLimit(1)
    .buttonStyle(.plain)
    .padding(.horizontal, Layout.margin)
    .frame(height: Layout.barHeight)
  }

  /// 只提示键位、不能点：secondary（mac-whisker §3「面板里共用的几件」）
  private func hint(_ text: LocalizedStringResource, _ key: String) -> some View {
    HStack(spacing: 6) {
      Text(text).foregroundStyle(.secondary)
      KeyCap(key)
    }
    .accessibilityElement(children: .ignore)
    .accessibilityLabel("\(String(localized: text))：\(key)")
  }
}

/// 快速记一条里贴的一张图：长边 56 的缩略图（主线程外解），悬停出 ×（点了拿掉这张）
private struct CaptureThumbnail: View {
  let image: NoteImages.Image
  let store: NoteImageStore?
  let remove: () -> Void
  @State private var picture: CGImage?
  @State private var hovering = false
  @Environment(\.displayScale) private var scale

  private typealias Layout = NoteCaptureModel.Layout

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: Style.Radius.control, style: .continuous)
    ZStack(alignment: .topTrailing) {
      Group {
        if let picture {
          Image(decorative: picture, scale: 1).resizable().scaledToFill()
        } else {
          Style.controlFill
        }
      }
      .frame(width: Layout.thumbnail, height: Layout.thumbnail)
      .clipShape(shape)
      .overlay(shape.hairlineBorder())
      if hovering {
        Button(action: remove) {
          Image(systemName: "xmark.circle.fill")
            .font(.system(size: 14))
            .symbolRenderingMode(.palette)
            .foregroundStyle(.white, .black.opacity(0.6))
        }
        .buttonStyle(.plain)
        .padding(3)
        .help("拿掉这张图")
      }
    }
    .background { HoverTracker { hovering = $0 } }
    .accessibilityElement(children: .ignore)
    .accessibilityLabel("图片")
    .accessibilityAction(named: "拿掉这张图", remove)
    .task(id: image) {
      guard let store else { return }
      picture = await NoteImageStore.decodeThumbnail(
        at: store.url(for: image.id, ext: image.ext),
        maxPixel: Int(Layout.thumbnail * max(scale, 1)))
    }
  }
}
