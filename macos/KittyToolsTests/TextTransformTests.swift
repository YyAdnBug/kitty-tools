// 剪贴板 ⌘K「转换 ▸」（第七轮体检 N1）：TextTransform 每一项换出来的字、用不上的不给（解不出来、和原文一样），
// 和面板里那一行什么时候有（只对一条文字、片段带占位符的不给）。内存库 + 临时目录，不跑粘贴（会真的发 ⌘V）。

import Foundation
import Testing

@testable import KittyTools

struct TextTransformTests {
  private func titles(_ text: String) -> [TextTransform] {
    TextTransform.results(for: text).map(\.transform)
  }

  @Test func caseAndWhitespace() {
    #expect(TextTransform.uppercase.apply(to: "Hello, Kitty") == "HELLO, KITTY")
    #expect(TextTransform.lowercase.apply(to: "Hello, Kitty") == "hello, kitty")
    #expect(TextTransform.capitalized.apply(to: "hello kitty tools") == "Hello Kitty Tools")
    // 已经是那样的不给
    #expect(TextTransform.uppercase.apply(to: "ABC 123") == nil)
    #expect(TextTransform.lowercase.apply(to: "abc") == nil)
    #expect(TextTransform.capitalized.apply(to: "Hello World") == nil)
    // 中文没有大小写：三项都不给
    #expect(!titles("你好世界").contains { [.uppercase, .lowercase, .capitalized].contains($0) })
    // 每行去掉首尾空白、去掉空行；本来就干净的不给
    #expect(TextTransform.tidy.apply(to: "  第一行  \n\n\t第二行\r\n   \n") == "第一行\n第二行")
    #expect(TextTransform.tidy.apply(to: "a\nb") == nil)
    // 合成一行：中文之间直接连、英文加空格；只有一行（空行不算）的不给
    #expect(TextTransform.oneLine.apply(to: "第一行\n第二行") == "第一行第二行")
    #expect(TextTransform.oneLine.apply(to: "hello\n\n  world ") == "hello world")
    #expect(TextTransform.oneLine.apply(to: "一行\n") == nil)
  }

  @Test func chinese() {
    #expect(TextTransform.simplified.apply(to: "這是繁體中文") == "这是繁体中文")
    #expect(TextTransform.traditional.apply(to: "这是简体中文") == "這是簡體中文")
    // 简体的不给「繁体转简体」、繁体的不给「简体转繁体」，没有汉字的两个都不给
    #expect(TextTransform.simplified.apply(to: "这是简体中文") == nil)
    #expect(TextTransform.traditional.apply(to: "這是繁體中文") == nil)
    #expect(TextTransform.traditional.apply(to: "Hello") == nil)
  }

  @Test func url() {
    #expect(TextTransform.urlEncode.apply(to: "a b&c=中") == "a%20b%26c%3D%E4%B8%AD")
    #expect(TextTransform.urlEncode.apply(to: "hello-world_1.0~") == nil)
    #expect(TextTransform.urlDecode.apply(to: "a%20b%26c%3D%E4%B8%AD") == "a b&c=中")
    // 解不开（% 后面不是两位十六进制）、解了没变化的不给
    #expect(TextTransform.urlDecode.apply(to: "100%") == nil)
    #expect(TextTransform.urlDecode.apply(to: "plain text") == nil)
  }

  @Test func base64() {
    #expect(TextTransform.base64Encode.apply(to: "Kitty 工具") == "S2l0dHkg5bel5YW3")
    #expect(TextTransform.base64Decode.apply(to: "S2l0dHkg5bel5YW3") == "Kitty 工具")
    // 换行折开的、网址安全的（- _）、补了 = 的短串
    #expect(TextTransform.base64Decode.apply(to: "S2l0dHkg\n5bel5YW3\n") == "Kitty 工具")
    #expect(TextTransform.base64Decode.apply(to: "5Lit5paH5rWL6K-V") == "中文测试")
    #expect(TextTransform.base64Decode.apply(to: "SGVsbG8gV29ybGQ=") == "Hello World")
    #expect(TextTransform.base64Decode.apply(to: "5Lit5paH") == "中文")
    #expect(TextTransform.base64Decode.apply(to: "w6lsw6h2ZQ==") == "élève")
    #expect(TextTransform.base64Decode.apply(to: "aGk=") == "hi")
    // JWT 的载荷（JSON，标点多）照样认
    #expect(
      TextTransform.base64Decode.apply(
        to: "eyJzdWIiOiIxMjM0NTY3ODkwIiwibmFtZSI6IkpvaG4gRG9lIiwiaWF0IjoxNTE2MjM5MDIyfQ")
        == #"{"sub":"1234567890","name":"John Doe","iat":1516239022}"#)
    // 普通的词、数字也是「合法的 Base64」（评审拿词典试出来的 acme、academy、12345 这类）：没补 = 的不到 8 个字、
    // 第一个字后面没有大写字母的不认；解出来有不像人写的字（acerbity →「iǫn+r」）、不是 UTF-8 的、有空格的、
    // 有字母表以外的字的都不认
    for text in [
      "acme", "acid", "academy", "TWFu", "12345", "99999", "acerbity", "Christmas", "hello",
      "hello world", "12345678", "这不是", "https://example.com",
    ] {
      #expect(TextTransform.base64Decode.apply(to: text) == nil, "\(text)")
    }
  }

  @Test func json() throws {
    let compact = #"{"b":1,"a":[1,2],"url":"https://x.com/a"}"#
    let pretty = try #require(TextTransform.prettyJSON.apply(to: compact))
    // 照原文重排：键的顺序不动、缩进两格、冒号后一个空格；斜杠原样
    #expect(
      pretty == "{\n  \"b\": 1,\n  \"a\": [\n    1,\n    2\n  ],\n  \"url\": \"https://x.com/a\"\n}"
    )
    // 已经是一行的不给「压成一行」、排好的不给「排版」（和原文一样）
    #expect(TextTransform.compactJSON.apply(to: compact) == nil)
    #expect(TextTransform.prettyJSON.apply(to: pretty) == nil)
    #expect(TextTransform.compactJSON.apply(to: pretty) == compact)
    // 数字、重复的键、字符串里的结构符号和转义一个字不改（JSONSerialization 写回去会把 0.1 写成 0.10000000000000001、
    // 1e3 写成 1000、重复的键只留一个）；空的 {} [] 不拆开
    let tricky =
      #"{"n":0.1,"m":1e3,"k":1.10,"a":1,"a":2,"s":["{x}","say \"hi\", ok","a:b","\\"],"e":{},"f":[ ]}"#
    #expect(
      TextTransform.prettyJSON.apply(to: tricky) == #"""
        {
          "n": 0.1,
          "m": 1e3,
          "k": 1.10,
          "a": 1,
          "a": 2,
          "s": [
            "{x}",
            "say \"hi\", ok",
            "a:b",
            "\\"
          ],
          "e": {},
          "f": []
        }
        """#)
    #expect(
      TextTransform.compactJSON.apply(to: "[ 1 ,\n 2.50 , {\"x\" : null} ]")
        == #"[1,2.50,{"x":null}]"#)
    // 不是 JSON、顶层不是对象或数组的不给
    for text in ["{not json}", "123", #""text""#, "[1, 2"] {
      #expect(TextTransform.prettyJSON.apply(to: text) == nil, "\(text)")
    }
  }

  /// 一条英文文字给出来的几项和顺序；太长的一项都不给
  @Test func listsOnlyUsable() {
    #expect(
      titles("Hello Kitty")
        == [.uppercase, .lowercase, .urlEncode, .base64Encode])
    #expect(titles(String(repeating: "a", count: TextTransform.maxBytes + 1)).isEmpty)
    #expect(titles("").isEmpty)
  }

  /// 面板：只对一条文字给「转换」，子列表就是用得上的那几项；图片、多选、带占位符的片段不给，不带的片段照给
  @Test func panelOffersTransform() throws {
    let directory = FileManager.default.temporaryDirectory.appending(path: UUID().uuidString)
    try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: directory) }
    let store = try ClipboardStore(
      db: Database(path: ":memory:"), images: ImageStore(directory: directory))
    func record(_ text: String, snippet: Bool = false) -> ClipItem {
      var item = ClipItem(kind: .text)
      item.text = text
      item.isSnippet = snippet
      store.record(item)
      return store.items.first { $0.text == text }!
    }
    let english = record("Hello Kitty")
    let other = record("second")
    let template = record("您好 {cursor}，附件请查收", snippet: true)
    let plain = record("Hello snippet", snippet: true)
    var picture = ClipItem(kind: .image)
    picture.image = .init(width: 1, height: 1, byteCount: 1, sha256: "x")
    store.record(picture)
    let model = ClipboardPanelModel(store: store)
    model.writeClipboard = { _ in }
    func transform(_ item: ClipItem, _ targets: [ClipItem]? = nil) -> [String]? {
      model.actions(for: item, targets: targets ?? [item]).first {
        $0.id == ClipboardPanelModel.transformMenu
      }?
      .submenu?.map(\.original)
    }
    #expect(transform(english) == ["大写", "小写", "URL 编码", "Base64 编码"])
    #expect(transform(plain) != nil)
    #expect(transform(template) == nil)
    #expect(transform(english, [english, other]) == nil)
    // 太长的不给这一行（进子列表要把每一项都转一遍）
    let long = record(String(repeating: "a", count: TextTransform.maxBytes + 1))
    #expect(transform(long) == nil)
    #expect(transform(try #require(store.items.first { $0.kind == .image })) == nil)
  }
}
