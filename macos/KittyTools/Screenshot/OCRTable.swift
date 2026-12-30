// 识字结果还原成表格（2026-12-30，识字核对窗口的「表格」）：macOS 26 起系统自己认得出表格（RecognizeDocumentsRequest，
// 折成两行的格子也收在一格里）；15 上、系统没认出来时按行框的位置排。改字时一格一格用 Tab 隔开，拷贝时另带一份 HTML，
// 粘进表格软件、文档里就是真的表格。

import CoreGraphics
import Foundation
import Vision

nonisolated enum OCRTable {
  /// 图里的表格；没有 nil。几张表之间空一行
  @concurrent static func recognize(_ image: CGImage, lines: [OCR.Line]) async -> [[String]]? {
    if #available(macOS 26, *) {
      OCR.enter()
      defer { OCR.leave() }
      if let documents = try? await RecognizeDocumentsRequest().perform(on: image) {
        let tables = documents.flatMap(\.document.tables).map { table in
          // 按每格自己说的第几行第几列摆：合并过的格子只在头一格里有字，后面几列不会错位
          let cells = table.rows.joined()
          let width = (cells.map(\.columnRange.upperBound).max() ?? -1) + 1
          let height = (cells.map(\.rowRange.upperBound).max() ?? -1) + 1
          var grid = [[String]](repeating: Array(repeating: "", count: width), count: height)
          for cell in cells {
            grid[cell.rowRange.lowerBound][cell.columnRange.lowerBound] = OCR.joinLine(
              cell.content.text.transcript.split(whereSeparator: \.isNewline))
          }
          return grid
        }.filter { ($0.first?.count ?? 0) > 1 }
        if !tables.isEmpty { return Array(tables.joined(separator: [[]])) }
      }
    }
    return rows(lines, size: CGSize(width: image.width, height: image.height))
  }

  /// 按位置排：上下叠着一半以上的算同一行；所有行的字在横向上都没盖到的竖条（宽过半个字高）是列与列之间的空隙。
  /// 至少两列、两行里各有两格才算表格。纯函数，配单测
  /// ponytail: 一格里折成两行的字会变成两行；横跨几列的表头会把这几列并成一列。15 上才走到这里
  static func rows(_ lines: [OCR.Line], size: CGSize) -> [[String]]? {
    guard size.width > 0, !lines.isEmpty else { return nil }
    var rows: [[OCR.Line]] = []
    for line in lines.sorted(by: { $0.box.midY > $1.box.midY }) {
      if let first = rows.last?.first,
        min(first.box.maxY, line.box.maxY) - max(first.box.minY, line.box.minY)
          >= 0.5 * min(first.box.height, line.box.height)
      {
        rows[rows.count - 1].append(line)
      } else {
        rows.append([line])
      }
    }
    let heights = lines.map(\.box.height).sorted()
    let gap = 0.5 * heights[heights.count / 2] * size.height / size.width
    var columns: [ClosedRange<CGFloat>] = []
    for box in lines.map(\.box).sorted(by: { $0.minX < $1.minX }) {
      if let last = columns.last, box.minX - last.upperBound < gap {
        columns[columns.count - 1] = last.lowerBound...max(last.upperBound, box.maxX)
      } else {
        columns.append(box.minX...box.maxX)
      }
    }
    guard columns.count > 1, rows.filter({ $0.count > 1 }).count > 1 else { return nil }
    return rows.map { row in
      columns.map { column in
        OCR.joinLine(
          row.filter { column.contains($0.box.midX) }.sorted { $0.box.minX < $1.box.minX }
            .map(\.text))
      }
    }
  }

  /// 格子之间 Tab、行之间换行（格子里自己的 Tab 换成空格）
  static func tsv(_ rows: [[String]]) -> String {
    rows.map { $0.map { $0.replacing("\t", with: " ") }.joined(separator: "\t") }
      .joined(separator: "\n")
  }

  static func parse(_ tsv: String) -> [[String]] {
    tsv.split(separator: "\n", omittingEmptySubsequences: false).map {
      $0.split(separator: "\t", omittingEmptySubsequences: false).map(String.init)
    }
  }

  static func html(_ rows: [[String]]) -> String {
    let body = rows.map { row in
      "<tr>" + row.map { "<td>\(escaped($0))</td>" }.joined() + "</tr>"
    }
    return "<meta charset=\"utf-8\"><table>\(body.joined())</table>"
  }

  private static func escaped(_ text: String) -> String {
    text.replacing("&", with: "&amp;").replacing("<", with: "&lt;").replacing(">", with: "&gt;")
  }

  /// 第一行当表头；各行补到一样多的格子，空行不要
  static func markdown(_ rows: [[String]]) -> String {
    let rows = rows.filter { $0.contains { !$0.isEmpty } }
    let count = rows.map(\.count).max() ?? 0
    guard count > 0 else { return "" }
    var lines = rows.map { row in
      let cells =
        row.map { $0.replacing("|", with: "\\|") }
        + Array(repeating: "", count: count - row.count)
      return "| " + cells.joined(separator: " | ") + " |"
    }
    lines.insert("|" + String(repeating: " --- |", count: count), at: 1)
    return lines.joined(separator: "\n")
  }
}
