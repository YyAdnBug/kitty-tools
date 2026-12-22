// 一条便签的编辑区里共用的三件（全部便签窗口的右栏、屏幕边缘那叠里打开的便签都用它们，不各抄一份）：
// 标题框（CommandTextField，墨色、上限 Note.maxTitleLength）、正文框（便签专用的编辑器 NoteTextView：墨色、任务、
// Markdown 样式（跟设置 › 便签的开关走）、上限 Note.maxBodyBytes——会超的那一次输入不进）、底下那行小字
// （改于什么时候、多少字；没存上、正文打到上限时换成警告）。占位都自己画（墨色淡一档）：系统的占位灰在有颜色的纸上太浅。
// 外面怎么摆（边距、高度）由用的地方定。
// 另有任务进度的小件（NoteProgress：「☑ 2 / 5」，全部便签窗口的列表行、屏幕边缘那叠的悬停预览卡共用）。
// **写入的闭包由用的地方绑好这条便签的编号**（setTitle / setBody 只给新的字）：换一条便签时旧的输入框还会在视图树里
// 留一小会儿（淡出），它晚到的那一下——输入法组字到一半失焦时提交的字——得落回它自己那条，不能按「现在开着哪条」写。
// 规范在 mac-whisker/notes.md；输入框的规矩在 mac-overlay-panel §3。

import SwiftUI

/// 标题框。↩ / ↓ / Tab / Esc 这些键转给 onCommand（返回 true = 处理了）
struct NoteTitleField: View {
  let note: Note
  var fontSize: CGFloat = Style.FontSize.heading
  var height: CGFloat = 26
  let setTitle: (String) -> Void
  let onCommand: (Selector) -> Bool
  /// 输入法正在组字（组着的字还没进 note.title）：占位先藏起来
  @State private var composing = false

  var body: some View {
    let paper = NotePaper.of(note)
    CommandTextField(
      text: Binding {
        note.title
      } set: {
        setTitle($0)
      }, placeholder: "", fontSize: fontSize, weight: .semibold, textColor: paper.inkColor,
      maxLength: Note.maxTitleLength, onCommand: onCommand, onComposingChange: { composing = $0 }
    )
    .frame(height: height)
    .overlay(alignment: .leading) {
      if note.title.isEmpty && !composing {
        NotePlaceholder(text: "标题", size: fontSize, weight: .semibold, paper: paper)
      }
    }
    .accessibilityLabel("标题")
  }
}

/// 正文框。滚动区铺满给它的宽、文字缩进放在 horizontalInset 里（margin − NSTextView 自己的 5）：滚动条贴着右边
struct NoteBodyField: View {
  let note: Note
  let fontSize: CGFloat
  /// 文字的左边线离这块视图的左边多远
  let margin: CGFloat
  let setBody: (String) -> Void
  let onOverflow: () -> Void
  /// Esc（输入法组字时 Esc 归输入法，到不了这里）；全部便签窗口里不做事
  var onCancel: () -> Void = {}
  /// 屏幕边缘那叠用：这条便签是「该拿焦点的那条」时给第几次要（NoteDeckModel.focusRequest(for:)）——正文框挂进窗口的
  /// 那一刻自己拿焦点，之后这个数每变一次再拿一次。nil = 不归它拿（全部便签窗口不给：选中一条时焦点留在列表上）
  var focusRequest: Int?
  /// 这条便签的撤销栈（NoteDeckModel.textUndo / NotesWindowModel.textUndo）：正文里打的字登记在它上面，⌘Z / ⇧⌘Z
  /// 动的也是它
  var undo: UndoManager?
  /// 便签的图片目录（NoteStore.images）：正文里的图、粘进来的图都用它
  var images: NoteImageStore?
  /// 同步来的图到了几回（NoteStore.imageArrivals）：宿主读它，变了正文里的占位框换成图
  var imageArrivals = 0
  /// 设置 › 便签「Markdown 样式」「行距」：变了正文整篇重排
  @AppStorage(Prefs.notesMarkdown) private var markdown = true
  @AppStorage(Prefs.notesLineSpacing) private var spacing = NoteStyles.Spacing.standard
  /// 输入法正在组字（组着的字还没交出来）：占位先藏起来
  @State private var composing = false
  /// 插图被拒（太大 / 像素太多 / 读不出来）、存图没成时说什么（标题 + 说明）：宿主接上 model 手里的 island。
  /// **不靠 `@Environment(Island.self)`**：三个宿主都没注入，那句话出不来、只剩一声提示音（F9）
  var onImageProblem: (String, String) -> Void = { _, _ in }

  var body: some View {
    let paper = NotePaper.of(note)
    NoteTextEditor(
      note: note, fontSize: fontSize, horizontalInset: margin - 5, focusRequest: focusRequest,
      undo: undo, markdown: markdown, spacing: spacing, onChange: setBody, onOverflow: onOverflow,
      onCancel: onCancel, onComposingChange: { composing = $0 }, onImageProblem: onImageProblem,
      images: images, imageArrivals: imageArrivals
    )
    .accessibilityLabel("正文")
    .overlay(alignment: .topLeading) {
      // 位置就是第一个字的位置（左 = 边线，上 = 编辑器的 textContainerInset 6 + 字在定死的行高里居中让出来的那点）：
      // 一打字不跳
      if note.body.isEmpty && !composing {
        NotePlaceholder(text: "写点什么…", size: fontSize, weight: .regular, paper: paper)
          .padding(.leading, margin - 2)
          .padding(.top, 6 + NoteStyles.textTop(fontSize: fontSize, spacing: spacing))
      }
    }
  }
}

/// 底下一行小字：「改于 今天 09:12 · 128 字」（最近删除里是删于什么时候、还留几天）；有改动没落下盘、正文打到上限时
/// 换成警告（只染三角，字用墨色：橙字在纸上对比度不够）
struct NoteFootnote: View {
  let note: Note
  let isOverLimit: Bool
  /// 仓库里有没落下盘的改动（NoteStore.saveProblem 不是 nil；它自己会再试）
  var isUnsaved = false
  /// 字数（NoteStore.characterCount(of:)：按正文缓存，长正文打字时停手再算）；nil = 现算
  var count: Int?

  static var unsavedText: String { String(localized: "没存上，正在重试") }

  /// 这一行该换成哪句警告（纯函数）：没存上的先说（字可能丢），再是打到上限；都没有是 nil
  static func warning(isUnsaved: Bool, isOverLimit: Bool) -> String? {
    isUnsaved ? unsavedText : isOverLimit ? NotesWindowModel.overLimitText : nil
  }

  var body: some View {
    let paper = NotePaper.of(note)
    HStack(spacing: 6) {
      if let warning = Self.warning(isUnsaved: isUnsaved, isOverLimit: isOverLimit) {
        Image(systemName: "exclamationmark.triangle.fill")
          .foregroundStyle(Color(nsColor: .systemOrange))
          .accessibilityHidden(true)
        Text(warning).foregroundStyle(paper.ink)
      } else {
        Text(NotesWindowModel.footnote(note, count: count)).foregroundStyle(paper.secondaryInk)
      }
      Spacer(minLength: 0)
    }
    .font(.system(size: Style.FontSize.caption))
    .lineLimit(1)
  }
}

/// 输入框空着时的占位（墨的 35%）。NSTextField / NSTextView 的字自己左边各有 2 pt，占位跟着让 2
struct NotePlaceholder: View {
  let text: LocalizedStringResource
  let size: CGFloat
  let weight: Font.Weight
  let paper: NotePaper

  var body: some View {
    Text(plain: text)
      .font(.system(size: size, weight: weight))
      .foregroundStyle(paper.ink.opacity(0.35))
      .padding(.leading, 2)
      .allowsHitTesting(false)
      .accessibilityHidden(true)
  }
}

/// 任务进度：一个小方框符号 +「2 / 5」（做完几条 / 共几条）。颜色由用的地方给（列表行是 secondary，预览卡是次要的墨）。
/// 是给眼睛看的：旁白那句由用它的行自己读（Note.progressSpoken）
struct NoteProgress: View {
  let progress: (done: Int, total: Int)

  var body: some View {
    HStack(spacing: 3) {
      Image(
        systemName: progress.done == progress.total ? "checkmark.square.fill" : "checkmark.square"
      )
      .font(.system(size: 10, weight: .medium))
      Text(verbatim: Note.progressText(progress)).font(.system(size: Style.FontSize.caption))
        .monospacedDigit()
    }
    .lineLimit(1)
    .fixedSize()
    .accessibilityHidden(true)
  }
}
