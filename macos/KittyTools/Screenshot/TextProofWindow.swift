// 识字核对窗口（2026-12-30）：左边原图、右边认出来的字，对着改错字，换排版（按段接好 / 照原图分行 / 表格），再拷贝或者翻译。
// 从工具栏识字旁的 ▾「对照原图改字…」和识字拷贝完岛上的「对照着改…」打开。这里是窗口和模型，界面在 TextProofView.swift。
// 开几扇都行，一扇一张图；改过没拷就关掉的，关窗口时记进剪贴板历史，不白改。

import AppKit
import SwiftUI

@MainActor @Observable final class TextProofModel {
  enum Layout: CaseIterable, Identifiable {
    case paragraphs, lines, table

    var id: Self { self }

    var title: LocalizedStringResource {
      switch self {
      case .paragraphs: "按段接好"
      case .lines: "照原图分行"
      case .table: "表格"
      }
    }
  }

  let image: CGImage
  /// 认出来的行；在「照原图分行」里改的字也改在这里，换成按段接好时跟着走
  private(set) var lines: [OCR.Line]
  private(set) var layout: Layout
  private(set) var text = ""
  /// 正在认表格
  private(set) var isReadingTable = false
  /// 认过了、图里没有表格
  private(set) var hasNoTable = false
  /// 光标在第几行
  var caretLine = 0
  /// 在图上点了一行：文字那边选中第几行（每点一次换一个编号）
  private(set) var jump: (line: Int, id: Int)?
  /// 改过、还没拷走
  @ObservationIgnored private(set) var hasUncopiedEdits = false
  /// 各种排版里改过的那一份：换走再换回来还在
  @ObservationIgnored private var drafts: [Layout: String] = [:]
  @ObservationIgnored private var table: [[String]]?

  /// joined：设置 › 截图「把换行接起来」开着就先按段接好
  init(image: CGImage, lines: [OCR.Line], joined: Bool) {
    self.image = image
    self.lines = lines
    layout = joined ? .paragraphs : .lines
    text = derived(layout)
  }

  private func derived(_ layout: Layout) -> String {
    switch layout {
    case .paragraphs: OCR.text(lines, joined: true)
    case .lines: OCR.text(lines, joined: false)
    case .table: OCRTable.tsv(table ?? [])
    }
  }

  func choose(_ next: Layout) async {
    guard next != layout, !isReadingTable else { return }
    if next == .table, table == nil {
      isReadingTable = true
      table = await OCRTable.recognize(image, lines: lines)
      isReadingTable = false
      hasNoTable = table == nil
      Log.screenshot.info("识字核对：认表格，\(table?.count ?? 0) 行")
      if hasNoTable { return }
    }
    layout = next
    caretLine = 0
    text = drafts[next] ?? derived(next)
  }

  /// 用户改了字
  func edit(_ new: String) {
    guard new != text else { return }
    text = new
    hasUncopiedEdits = true
    let rows = new.split(separator: "\n", omittingEmptySubsequences: false)
    if layout == .lines, rows.count == lines.count {
      for (index, row) in rows.enumerated() { lines[index].text = String(row) }
      drafts[.lines] = nil
    } else {
      drafts[layout] = new
    }
  }

  /// 文字里的第几行对着图上的哪几行。加减过行就对不上了，空着；表格不对
  private var boxes: [[CGRect]] {
    let groups: [[OCR.Line]] =
      switch layout {
      case .paragraphs: OCR.groups(lines)
      case .lines: lines.map { [$0] }
      case .table: []
      }
    let count = text.split(separator: "\n", omittingEmptySubsequences: false).count
    return count == groups.count ? groups.map { $0.map(\.box) } : []
  }

  /// 图上要标出来的（归一化、原点左下）：光标所在的那一行
  var highlighted: [CGRect] {
    let boxes = boxes
    return boxes.indices.contains(caretLine) ? boxes[caretLine] : []
  }

  /// 在图上点了这里（归一化、原点左下）：选中文字里对着的那一行
  func pick(_ point: CGPoint) {
    guard
      let line = boxes.firstIndex(where: {
        $0.contains { $0.insetBy(dx: -0.01, dy: -0.25 * $0.height).contains(point) }
      })
    else { return }
    caretLine = line
    jump = (line, (jump?.id ?? 0) + 1)
  }

  /// 拷贝全部：表格另带一份 HTML，粘进表格软件和文档是真的表格
  func copy() {
    if layout == .table {
      let rows = OCRTable.parse(text)
      Paster.write([.string: Data(text.utf8), .html: Data(OCRTable.html(rows).utf8)])
      Paster.recordText?(text)
    } else {
      Paster.write(string: text, record: true)
    }
    copied()
  }

  func copyMarkdown() {
    Paster.write(string: OCRTable.markdown(OCRTable.parse(text)), record: true)
    copied()
  }

  private func copied() {
    hasUncopiedEdits = false
    Log.screenshot.info("识字核对：拷贝 \(text.count) 个字")
  }
}

@MainActor final class TextProofWindow: NSObject, NSWindowDelegate {
  private static var open: [TextProofWindow] = []

  let window: NSWindow
  private let model: TextProofModel

  /// translate：nil = 翻译关着，不给那颗钮；copied：拷完说一声
  static func show(
    _ model: TextProofModel, translate: ((String) -> Void)?, copied: @escaping () -> Void
  ) {
    let proof = TextProofWindow(model, translate: translate, copied: copied)
    // 几扇时错开摆，不正好叠在一起
    if let last = open.last?.window {
      proof.window.setFrameOrigin(last.frame.offsetBy(dx: 24, dy: -24).origin)
    }
    open.append(proof)
    NSApp.bringForward(proof.window)
  }

  /// 截图功能关掉时
  static func closeAll() {
    for proof in open { proof.window.close() }
  }

  private init(
    _ model: TextProofModel, translate: ((String) -> Void)?, copied: @escaping () -> Void
  ) {
    self.model = model
    window = NSWindow(
      contentViewController: .windowContent(
        TextProofView(model: model, translate: translate, copied: copied)))
    super.init()
    window.title = String(localized: "对照原图改字")
    window.styleMask = [.titled, .closable, .miniaturizable, .resizable, .fullSizeContentView]
    window.toolbarStyle = .unified
    window.isReleasedWhenClosed = false
    window.collectionBehavior = [.fullScreenAuxiliary]
    window.setContentSize(NSSize(width: 900, height: 560))
    window.contentMinSize = NSSize(width: 620, height: 340)
    window.delegate = self
    window.center()
  }

  func windowWillClose(_ notification: Notification) {
    if model.hasUncopiedEdits, !model.text.isEmpty { Paster.recordText?(model.text) }
    NSApp.leaveDockIfNoWindows(closing: window)
    Self.open.removeAll { $0 === self }
  }
}
