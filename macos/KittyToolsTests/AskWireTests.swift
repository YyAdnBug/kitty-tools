// 别的程序带按钮问你一句（issue #113）的约定：什么收、什么整条不收，编出去、拆回来。

import Foundation
import Testing

@testable import KittyTools

struct AskWireTests {
  private func wire(
    _ title: String = "运行这条命令吗？", body: String? = nil, buttons: [String] = ["允许一次", "拒绝"],
    timeout: Int = 60
  ) -> AskWire {
    AskWire(title: title, body: body, buttons: buttons, timeout: timeout)
  }

  @Test func acceptsOrdinaryAsks() {
    #expect(wire().problem == nil)
    #expect(wire(body: "git push origin main\n目录 ~/work/site").problem == nil)
    #expect(wire(buttons: ["OK"], timeout: 5).problem == nil)
    #expect(wire(buttons: ["允许一次", "这次会话都允许", "拒绝"], timeout: 600).problem == nil)
    // emoji：连接符、变体选择符、肤色、旗子；带声调的字母、泰文、阿拉伯文
    #expect(wire("部署 👨‍👩‍👧 ❤️‍🔥 👍🏽 🇨🇳 1️⃣").problem == nil)
    #expect(wire("Cafe\u{301} ก็ مرحبا").problem == nil)
  }

  /// 超了就整条不收：刚好到上限的收
  @Test func limits() {
    let long = { String(repeating: "字", count: $0) }
    #expect(wire(long(80)).problem == nil && wire(long(81)).problem != nil)
    #expect(wire(body: long(300)).problem == nil && wire(body: long(301)).problem != nil)
    #expect(wire(body: "1\n2\n3\n4\n5\n6").problem == nil)
    #expect(wire(body: "1\n2\n3\n4\n5\n6\n7").problem != nil)
    // 空行也算行：用一串空行把要紧的字顶下去也不行
    #expect(wire(body: "1\n\n\n\n\n\n2").problem != nil)
    #expect(wire(buttons: [long(12)]).problem == nil && wire(buttons: [long(13)]).problem != nil)
    #expect(wire(buttons: []).problem != nil)
    #expect(wire(buttons: ["1", "2", "3", "4"]).problem != nil)
    #expect(wire(buttons: ["允许", "允许"]).problem != nil)
    #expect(wire(buttons: ["允许", " "]).problem != nil)
    #expect(wire(" ").problem != nil && wire("").problem != nil)
    #expect(wire(timeout: 4).problem != nil && wire(timeout: 601).problem != nil)
  }

  /// 看不见的、会骗人的字符：标题、说明、按钮里有一个就整条不收
  @Test(arguments: [
    "\u{0}", "\u{1B}", "\u{7F}", "\u{85}", "\t", "\r", "\r\n", "\u{2028}", "\u{2029}",
    // 改方向的、零宽的、不画的填充字符、标签字符
    "\u{202E}", "\u{2066}", "\u{200B}", "\u{200C}", "\u{200E}", "\u{2060}", "\u{FEFF}", "\u{AD}",
    "\u{3164}", "\u{115F}", "\u{E0041}", "\u{FE0F}", "\u{200D}",
    // 一个字上叠一串附加符号，画到上下几行上
    "a" + String(repeating: "\u{301}", count: 5),
  ]) func rejectsInvisible(_ bad: String) {
    #expect(wire("rm" + bad + " x").problem != nil)
    #expect(wire(body: "rm" + bad + " x").problem != nil)
    #expect(wire(buttons: ["允" + bad + "许", "拒绝"]).problem != nil)
  }

  @Test func linesOnlyInBody() {
    #expect(wire("一\n二").problem != nil)
    #expect(wire(buttons: ["一\n二"]).problem != nil)
  }

  @Test func messages() throws {
    let ask = wire(body: "第一行\n\"第二行\"")
    let data = try #require(ask.message)
    // 一行：正文里的换行编进 JSON 里了，结尾那个才是分界
    #expect(data.last == UInt8(ascii: "\n") && data.count { $0 == UInt8(ascii: "\n") } == 1)
    #expect(AskWire(message: data.dropLast()) == ask)
    // 拆得开、内容不对的也不收（App 那一头不信小工具查过了）
    let bad = try JSONEncoder().encode(wire("一\u{202E}二"))
    #expect(AskWire(message: bad) == nil)
    #expect(AskWire(message: Data()) == nil)
    #expect(AskWire(message: Data("{}".utf8)) == nil)
    #expect(AskWire(message: Data(repeating: 0x20, count: AskWire.maxMessage) + data) == nil)
    // 每个字都在上限里，合起来太大：编不出来
    let family = { String(repeating: "👨‍👩‍👧‍👦", count: $0) }
    let huge = wire(family(80), body: family(300))
    #expect(huge.problem == nil && huge.message == nil)
  }

  @Test func answerLines() {
    #expect(AskWire.Answer.button(0).line == "0")
    #expect(AskWire.Answer.none(.timeout).line == "timeout")
    // 词都是小写字母：小工具按这个认
    #expect(AskWire.Refusal.allCases.allSatisfy { $0.rawValue.allSatisfy(\.isLowercase) })
  }
}
