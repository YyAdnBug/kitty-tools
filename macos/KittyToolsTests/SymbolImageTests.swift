// 功能图标（自画的 kitty.* 自定义符号）：源文件、资源目录、代码里用到的名字三边对得上，并且真是符号图
// （跟着字号缩放、模板图能上色）。改了 icons/feature/ 忘了跑 swift icons/build-icons.swift mac 时这里先挂

import AppKit
import SwiftUI
import Testing

@testable import KittyTools

struct SymbolImageTests {
  /// 仓库根（本文件在 macos/KittyToolsTests/ 下）
  private static let root = URL(fileURLWithPath: #filePath).deletingLastPathComponent()
    .deletingLastPathComponent().deletingLastPathComponent()

  private static func names(in folder: String, suffix: String) throws -> Set<String> {
    let files = try FileManager.default.contentsOfDirectory(
      atPath: root.appending(path: folder).path)
    return Set(files.filter { $0.hasSuffix(suffix) }.map { String($0.dropLast(suffix.count)) })
  }

  @Test func sourcesAndAssetsMatch() throws {
    let sources = try Self.names(in: "icons/feature", suffix: ".svg")
    let assets = try Self.names(
      in: "macos/KittyTools/Resources/Assets.xcassets/FeatureIcons", suffix: ".symbolset")
    // 2026-11-04 加了提醒的闹钟，2026-11-08 加了访达右键，2026-11-12 加了保持唤醒，2026-11-17 加了睡眠关蓝牙、平滑滚动、App 快捷键，
    // 2026-12-05 加了片段
    #expect(sources.count == 33)
    #expect(sources == assets)
    for name in sources {
      let image = try #require(NSImage.symbol(name), "\(name)")
      #expect(image.isTemplate, "\(name)")
      // 是符号图：跟着字号缩放（普通图片套了符号配置尺寸不变；符号的尺寸取整到点，10 pt 时 12 → 13）
      let config = { (size: CGFloat) in
        NSImage.SymbolConfiguration(pointSize: size, weight: .semibold)
      }
      let small = try #require(image.withSymbolConfiguration(config(10)))
      let large = try #require(image.withSymbolConfiguration(config(20)))
      #expect(large.size.width > small.size.width * 1.6, "\(name) \(small.size) \(large.size)")
    }
  }

  /// 小、中、大三档都画得出来：缺了哪一档，SwiftUI 按名字取的就是空的（AppKit 会退回中号，上面那条看不出来）。
  /// macOS 26 起窗口工具栏给的是大号：全部便签窗口的「新建便签」空过（2026-12-28）
  @Test func drawsAtEveryScale() throws {
    let assets = "macos/KittyTools/Resources/Assets.xcassets/"
    let names = try Self.names(in: assets + "FeatureIcons", suffix: ".symbolset")
      .union(Self.names(in: assets + "FinderIcons", suffix: ".symbolset"))
    for name in names {
      for scale in [Image.Scale.small, .medium, .large] {
        let renderer = ImageRenderer(
          content: Image(symbol: name).font(.system(size: 20)).imageScale(scale))
        #expect(renderer.cgImage != nil, "\(name) \(scale)")
      }
    }
  }

  @Test func everyUsedNameResolves() {
    let names =
      HotKeyAction.allCases.map(\.symbol) + SettingsPage.allCases.map(\.symbol) + ["gearshape"]
    for name in names {
      #expect(NSImage.symbol(name) != nil, "\(name)")
    }
    #expect(NSImage.symbol("kitty.nope") == nil)
    // 带描述时拷一份，别改了资源目录里共用的那张
    let described = NSImage.symbol("kitty.clipboard", accessibilityDescription: "剪贴板")
    #expect(described?.accessibilityDescription == "剪贴板")
    #expect(NSImage(named: "kitty.clipboard")?.accessibilityDescription != "剪贴板")
  }
}
