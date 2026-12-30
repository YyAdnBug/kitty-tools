// 一键打码（2026-11-12 拍板 C5）的单测：一行字里认哪几段（手机号、邮箱、过 Luhn 的卡号、过校验位的身份证号）、
// 不认哪些（订单号、半截号码、紧挨着别的数字）、识字框换成视图里的打码框，以及合成图上走一遍真的识字

import CoreGraphics
import Testing

@testable import KittyTools

@MainActor
struct RedactionTests {
  private func found(_ text: String) -> [String] {
    Redaction.ranges(in: text).map { String(text[$0]) }
  }

  @Test func findsPhonesEmailsCardsAndIDs() {
    #expect(found("电话 138 0013 8000，备用 13800138000") == ["138 0013 8000", "13800138000"])
    #expect(found("+86 139-1234-5678") == ["+86 139-1234-5678"])
    #expect(found("邮箱 zhang.xm@example.com 联系") == ["zhang.xm@example.com"])
    #expect(found("卡号 4111 1111 1111 1111") == ["4111 1111 1111 1111"])
    #expect(found("身份证 11010519491231002X") == ["11010519491231002X"])
    #expect(found("a@b.co 和 4111111111111111") == ["a@b.co", "4111111111111111"])
  }

  // 评审实测的漏洞：两个按空格分组的手机号挨着，不能连成一串「卡号」吃掉一个、另一个露出半截；重叠的合成一段
  @Test func adjacentNumbersAreBothCovered() {
    #expect(found("138 0000 8000 139 1820 5678") == ["138 0000 8000", "139 1820 5678"])
    #expect(found("6222 0212 3456 7890 123") == [])  // 19 位但过不了 Luhn
    #expect(found("4111-1111-1111-1111") == ["4111-1111-1111-1111"])
  }

  @Test func leavesOtherNumbersAlone() {
    #expect(found("1731395200123").isEmpty)  // 13 位毫秒时间戳
    #expect(found("2026111200384756 2026111200384757 2026111200384758").isEmpty)  // 2 开头的订单号
    #expect(found("100 200 300 400 500").isEmpty)
    #expect(found("icon@2x.png AppIcon@3x.png").isEmpty)
    #expect(found("110105194913310021").isEmpty)  // 13 月
    #expect(found("910105194912310021").isEmpty)  // 地区码 9 开头
    #expect(found("订单号 2026111200384756").isEmpty)  // 16 位但过不了 Luhn
    #expect(found("验证码 482913，5 分钟内有效").isEmpty)
    #expect(found("12345678901").isEmpty)  // 2 开头不是手机号段
    #expect(found("9138001380001").isEmpty)  // 手机号前面紧挨着数字
    #expect(found("1380013800012345").isEmpty)  // 16 位、过不了 Luhn，也不拆出手机号
    #expect(found("11010519491231002Y").isEmpty)
    #expect(found("110105194912310021").isEmpty)  // 校验位不对
    #expect(found("Q1 ¥1200 +0%").isEmpty)
  }

  @Test func checksums() {
    #expect(Redaction.passesLuhn([4, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1]))
    #expect(!Redaction.passesLuhn([4, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 2]))
    #expect(!Redaction.passesLuhn([]))
    #expect(Redaction.isIDNumber("11010519491231002x"))
    #expect(Redaction.isCardNumber([4, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1]))
    #expect(!Redaction.isCardNumber([1, 7, 3, 1, 3, 9, 5, 2, 0, 0, 1, 2, 3, 4, 5, 6]))  // 1 开头
    #expect(!Redaction.isIDNumber("1101051949123100"))
  }

  /// 行一样高、上下挨着的几行（x 是左边界，字宽 10），交给 matches
  private func found(_ lines: [(text: String, x: CGFloat, row: Int)]) -> [[String]] {
    let rows = lines.map {
      Redaction.Row(
        text: $0.text,
        box: CGRect(
          x: $0.x, y: CGFloat(1000 - $0.row * 30), width: CGFloat($0.text.count * 10), height: 20))
    }
    return zip(rows, Redaction.matches(in: rows)).map { row, ranges in
      ranges.map { String(row.text[$0]) }
    }
  }

  // 假的密钥；认出来的字照真的识字结果写（l 认成 1、夹进 ø 和西里尔 у、少一个字）
  @Test func findsSecrets() {
    #expect(
      found("OPENAI_API_KEY=sk-proj-YhEU2tmwDmtauGoUADeT")
        == ["sk-proj-YhEU2tmwDmtauGoUADeT"])
    #expect(
      found("用 sk-ant-api03-oGSAD9MATwjCeyøqWLCvq。") == ["sk-ant-api03-oGSAD9MATwjCeyøqWLCvq"])
    #expect(found("ghp_3nfqQPzL13Zo0hCFtV1KDSz") == ["ghp_3nfqQPzL13Zo0hCFtV1KDSz"])
    #expect(found("id AKIA2M63B3BFCY7S6IL ok") == ["AKIA2M63B3BFCY7S6IL"])  // 少认了一个字
    #expect(found("xoxb-422743015355-MYkDQh0JBfjr") == ["xoxb-422743015355-MYkDQh0JBfjr"])
    #expect(
      found("Authorization: Bearer 61XXDR08vYtFOYtiN3y1gpuc") == ["61XXDR08vYtFOYtiN3y1gpuc"])
    #expect(
      found("AWS_SECRET_ACCESS_KEY=at6BpvB1KID0u7Xzcns/wAQQ1KR4ZTcDz13Zv501")
        == ["at6BpvB1KID0u7Xzcns/wAQQ1KR4ZTcDz13Zv501"])
    #expect(
      found(#""client_secret": "9PFvoXCjBYZ70HMiIDRMZXjP","#) == ["9PFvoXCjBYZ70HMiIDRMZXjP"])
    #expect(
      found("ZHIPU_API_KEY=12360bf3447329fdfd84fa2a.8DNE2Vnu23Ff")
        == ["12360bf3447329fdfd84fa2a.8DNE2Vnu23Ff"])
  }

  @Test func leavesOtherWordsAlone() {
    for text in [
      "PORT=8080", "LOG_LEVEL=debug", "sk-organizer-product-description-long",
      "task-2024-roadmap-planning-document-v2", "Bearer authentication-is-required-here",
      "max_tokens: 1024", "API key 2026-12-30", "commit 8ee7b0b2f4a8ddf6e1f227d343ffba99",
      "Your access token expires in 30 days", "api_key: YOUR_API_KEY_GOES_HERE",
    ] { #expect(found(text).isEmpty, "\(text)") }
  }

  /// 要看上下几行的：折行的后半截、私钥块、标签和值分成左右两块
  @Test func findsSecretsAcrossRows() {
    #expect(
      found([
        ("$ cat .env", 0, 0), ("OPENAI_API_KEY=sk-proj-NmauD1P8KB5HA8pbC117U1", 0, 1),
        ("fQ34iexbImMFqWFn3NqnKH4ceHqTJDxVThkCzLngq3wW3", 0, 2), ("GdGWoFkV", 0, 3),
        ("PORT=8080", 0, 4), ("README.md package.json", 0, 5),
      ]) == [
        [], ["sk-proj-NmauD1P8KB5HA8pbC117U1"], ["fQ34iexbImMFqWFn3NqnKH4ceHqTJDxVThkCzLngq3wW3"],
        ["GdGWoFkV"], [], [],
      ])
    // 下一行比这行宽：不是折下来的
    #expect(
      found([
        ("ghp_3nfqQPzL13Zo0hCFtV1KDSz", 0, 0), ("v0.12.1-beta 已经发布，下面这些是这一版改过的地方", 0, 1),
      ]) == [["ghp_3nfqQPzL13Zo0hCFtV1KDSz"], []])
    #expect(
      found([
        ("-----BEGIN RSA PRIVATE KEY--", 0, 0),
        ("11W74T2yNyLzEBB3hHEJF00C+xMS4AwpxRsMoM80у+Ue1", 0, 1),
        ("CF1Lg+wvkj51bZcOJWFt=", 0, 2), ("-----END RSA PRIVATE KEY----", 0, 3), ("done", 0, 4),
      ]) == [
        [], ["11W74T2yNyLzEBB3hHEJF00C+xMS4AwpxRsMoM80у+Ue1"], ["CF1Lg+wvkj51bZcOJWFt="], [], [],
      ])
    #expect(
      found([
        ("API Ke", 0, 0), ("Model", 0, 1), ("c61d5b815173a47615da2cc9e60c636b", 200, 0),
        ("gpt-5-2026-preview-build", 200, 1),
      ]) == [[], [], ["c61d5b815173a47615da2cc9e60c636b"], []])
  }

  /// 识字框（归一化、原点左下）铺到区域上，四周放 3 点、夹回区域；已经被打码盖住的、太小的不要
  @Test func boxesBecomeAreas() {
    let area = CGRect(x: 100, y: 200, width: 400, height: 100)
    let boxes = [
      CGRect(x: 0.1, y: 0.4, width: 0.25, height: 0.2),
      CGRect(x: 0.9, y: 0.9, width: 0.2, height: 0.2),  // 伸出区域：夹回来
      CGRect(x: 0.5, y: 0.5, width: 0.001, height: 0.001),  // 太小
    ]
    let areas = Redaction.areas(boxes, in: area, existing: [])
    #expect(areas.first == CGRect(x: 137, y: 237, width: 106, height: 26))
    #expect(areas.count == 2 && areas[1].maxX == 500 && areas[1].maxY == 300)
    // 再点一次：已经被这几块盖住，不叠第二层
    let existing = areas.map { Annotation(shape: .mosaic($0)) }
    #expect(Redaction.areas(boxes, in: area, existing: existing).isEmpty)
  }

  /// 合成图上真的识一遍：两处号码都给框，订单号不给
  @Test func recognizesOnARenderedImage() async throws {
    let image = try ScreenshotTests.render([
      "电话 138 0013 8000", "订单号 2026111200384756", "邮箱 kitty@example.com",
    ])
    let boxes = try #require(await OCR.redactionBoxes(in: image))
    #expect(boxes.count == 2, "\(boxes)")
    // 三行从上往下排：电话在最上面那行，邮箱在最下面（归一化坐标原点在左下）
    #expect(boxes.contains { $0.midY > 0.66 } && boxes.contains { $0.midY < 0.34 })
  }

  /// 合成图上真的识一遍密钥：折成三行的三段都盖上，端口号那行不盖
  @Test func recognizesWrappedSecretsOnARenderedImage() async throws {
    let image = try ScreenshotTests.render(
      [
        "KEY=sk-proj-NmauD7P8KB5HA8pbW", "fQ34iexbTmMFqWFn3NqnKH4ceH", "xtoA7wD95vq3NFK",
        "PORT=8080",
      ], pitch: 80)
    let boxes = try #require(await OCR.redactionBoxes(in: image))
    #expect(boxes.count == 3, "\(boxes)")
    #expect(boxes.allSatisfy { $0.midY > 0.25 })
  }
}
