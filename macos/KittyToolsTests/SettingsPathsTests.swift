// 说明里写到的路径认成按钮（Settings/SettingsPaths.swift）：几种写法各去哪；字符串目录里写了路径的都认得出来
// （新写一条认不出来的路径——页名写错、系统设置里没登记的一页——在这里红）。

import Foundation
import Testing

@testable import KittyTools

struct SettingsPathsTests {
  private func targets(_ text: String) -> [SettingsPaths.Target] {
    SettingsPaths.links(in: text).map(\.target)
  }

  @Test func findsPathsInText() throws {
    try #require(String(localized: "设置") == "设置", "这一条写的是中文路径")
    // 页、子页（落到子页第一行）、一行（「」的写法一样认）
    #expect(targets("快捷键默认没设，到 设置 › 快捷键 里设。") == [.page(.hotkeys)])
    let levels = SettingsPaths.links(in: "打开了 设置 › 刘海岛 › 音量与亮度 时显示在刘海上。")
    #expect(levels.map(\.name) == ["音量与亮度"])
    #expect(levels.map(\.target) == [.item(.islandKeyLevels)])
    #expect(targets("在 设置 › 截图「截完图放哪」 里换") == [.item(.screenshotPlacement)])
    // 系统设置的「通用」不是 Kitty 的「通用」
    #expect(
      targets("系统设置 › 通用 › 语言与地区 › 翻译语言")
        == [.system("com.apple.Localization-Settings.extension")])
    #expect(
      targets("到 系统设置 › \(Permissions.accessibilityPath) 里把它关掉再打开")
        == [.permission(.accessibility)])
    // 两条路径按先后，同一条只要一次；没有路径就没有
    #expect(
      targets("设置 › 插件 里添加；系统设置 › 声音 里打开；还是 设置 › 插件")
        == [.page(.plugins), .system("com.apple.Sound-Settings.extension")])
    #expect(targets("打开设置，选一个").isEmpty)
    #expect(targets("设置 › 没有这一页").isEmpty)
  }

  /// 字符串目录里写到「设置 › …」的字，这种界面语言下都认得出来（平时跑中文；英文加 -testLanguage en -testRegion US）
  @Test func everyPathInCatalogResolves() throws {
    let url = URL(filePath: #filePath).deletingLastPathComponent().deletingLastPathComponent()
      .appending(path: "KittyTools/Resources/Localizable.xcstrings")
    let catalog = try JSONDecoder().decode(Catalog.self, from: Data(contentsOf: url))
    let root = String(localized: "设置") + " › "
    let english = root != "设置 › "
    var checked = 0
    for (key, entry) in catalog.strings {
      guard
        let unit = entry.localizations?[english ? "en" : "zh-Hans"]?.stringUnit?.value
          ?? (english ? nil : key), unit.contains(root), unit != root + "%@"
      else { continue }
      // 占位符是授权那一栏的名字（光是「设置 › 某一页」的那条不查：填的是页名）
      let text = unit.replacing(/%(\d+\$)?@/) { _ in Permissions.accessibilityPath }
      #expect(!SettingsPaths.links(in: text).isEmpty, "认不出来：\(text)")
      checked += 1
    }
    #expect(checked > 20)
  }

  private struct Catalog: Decodable {
    struct Entry: Decodable { let localizations: [String: Localization]? }
    struct Localization: Decodable { let stringUnit: Unit? }
    struct Unit: Decodable { let value: String }
    let strings: [String: Entry]
  }
}
