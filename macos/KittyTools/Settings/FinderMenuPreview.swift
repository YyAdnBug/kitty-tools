// 设置 › 访达右键 的菜单预览和每一项那一行（2026-12-09「访达右键下一版」B1）：预览画出在访达里右键会看到的我们那几项——
// 第一层的，和最后一项「Kitty Tools ▸」展开的子菜单（末尾「自定菜单…」）；上面一句「右键 [文件 | 图片 | 压缩包 | 空白处] 时：」
// 切换右键的是什么，设置页每一项那一行跟着变（这种右键里没有的变灰、写明什么时候才有，FinderMenuItem.absence）。
// 排法是 FinderMenuItem.layout（同扩展的 build）。图标照扩展画的样子：彩色方块里一个白色符号（颜色、符号抄的扩展的 Tint 和
// build，那边改了这里跟着改）；「在“X”中打开」用那个 App 的图标；关掉「菜单里显示图标」（issue #85）时一个图标都不画，同扩展。
// 只是示意：访达自己的项不画，底色、高亮用系统菜单的样子。

import AppKit
import SwiftUI

struct FinderMenuPreview: View {
  @Binding var target: FinderMenuItem.Target
  let top: [FinderMenuItem.Entry]
  let group: [FinderMenuItem.Entry]
  /// 「在 App 中打开」列的 App（bundle id），和 Entry.index 对应
  let apps: [String]
  /// 右键脚本，和 Entry.index 对应
  var scripts: [FinderScript] = []
  /// 菜单里带不带图标（Prefs.finderMenuIcons）
  var icons = true

  private static let rowHeight: CGFloat = 22
  private static let inset: CGFloat = 5

  var body: some View {
    VStack(spacing: 12) {
      // 写成一句话「右键 [文件 | 图片 | 压缩包 | 空白处] 时：」：光一排分段控件看不出切的是什么（用户真机反馈）；
      // 下面每一项那一行也跟着它变（这种右键里没有的变灰）
      HStack(spacing: 8) {
        Text(LocalizedStringResource("finderMenu.preview.lead", defaultValue: "右键"))
        Picker("右键的是", selection: $target.nextFrame) {
          Text("文件").tag(FinderMenuItem.Target.file)
          Text("图片").tag(FinderMenuItem.Target.image)
          Text("压缩包").tag(FinderMenuItem.Target.archive)
          Text("空白处").tag(FinderMenuItem.Target.blank)
        }
        .accentSegmented()
        .labelsHidden()
        .fixedSize()
        Text(LocalizedStringResource("finderMenu.preview.trail", defaultValue: "时："))
      }
      HStack(alignment: .top, spacing: 2) {
        menu {
          ForEach(top) { row($0) }
          if !group.isEmpty {
            MenuRow(title: "Kitty Tools", highlighted: true, submenu: true, showsIcon: icons) {
              FinderMenuTile(symbol: "pawprint.fill", color: FinderMenuItem.brandTint)
            }
          }
          if top.isEmpty && group.isEmpty {
            Text("右键里没有我们的项").font(.system(size: 13)).foregroundStyle(.secondary)
              .frame(height: Self.rowHeight).padding(.horizontal, 8)
          }
        }
        if !group.isEmpty {
          menu {
            ForEach(group) { row($0) }
            MenuRow(title: "自定菜单…", showsIcon: icons) {
              FinderMenuTile(symbol: "slider.horizontal.3", color: FinderMenuItem.greyTint)
            }
          }
          // 子菜单从「Kitty Tools」那一行展开（同系统菜单：子菜单的第一行和那一行对齐）
          .padding(.top, CGFloat(top.count) * Self.rowHeight)
        }
      }
      .frame(maxWidth: .infinity)
      .accessibilityElement(children: .combine)
      .accessibilityLabel("右键菜单预览")
    }
    .padding(.vertical, 4)
  }

  private func menu<Content: View>(@ViewBuilder _ content: () -> Content) -> some View {
    VStack(alignment: .leading, spacing: 0) { content() }
      .padding(Self.inset)
      .frame(width: 216, alignment: .leading)
      .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 8, style: .continuous))
      .overlay {
        RoundedRectangle(cornerRadius: 8, style: .continuous)
          .strokeBorder(Color.primary.opacity(0.12), lineWidth: 0.5)
      }
      .shadow(color: .black.opacity(0.16), radius: 8, y: 3)
  }

  @ViewBuilder private func row(_ entry: FinderMenuItem.Entry) -> some View {
    if entry.item == .openWith, apps.indices.contains(entry.index) {
      let app = NSWorkspace.shared.urlForApplication(withBundleIdentifier: apps[entry.index])
      MenuRow(title: "在“\(Self.name(of: app) ?? apps[entry.index])”中打开", showsIcon: icons) {
        if let app {
          Image(nsImage: NSWorkspace.shared.icon(forFile: app.path(percentEncoded: false)))
            .resizable().frame(width: 16, height: 16)
        }
      }
    } else if entry.item == .scripts, scripts.indices.contains(entry.index) {
      let script = scripts[entry.index]
      MenuRow(title: "\(script.title)", showsIcon: icons) { FinderScriptIcon(icon: script.icon) }
    } else {
      MenuRow(title: entry.title, submenu: entry.item.hasSubmenu, showsIcon: icons) {
        FinderMenuTile(symbol: entry.symbol, color: entry.item.tint)
      }
    }
  }
}

extension FinderMenuPreview {
  /// App 在访达里的名字（同扩展的 openTitle：去掉 .app）
  static func name(of app: URL?) -> String? {
    guard let app else { return nil }
    var name = FileManager.default.displayName(atPath: app.path(percentEncoded: false))
    if name.hasSuffix(".app") { name.removeLast(4) }
    return name
  }
}

/// 预览菜单里的一行：图标、名字、有子菜单的行尾 ›；高亮的那一行是系统菜单的选中色
private struct MenuRow<Icon: View>: View {
  let title: LocalizedStringResource
  var highlighted = false
  var submenu = false
  var showsIcon = true
  @ViewBuilder let icon: Icon

  var body: some View {
    HStack(spacing: 6) {
      if showsIcon { icon.frame(width: 16, height: 16) }
      Text(plain: title)
        .font(.system(size: 13))
        .lineLimit(1)
        .truncationMode(.tail)
      Spacer(minLength: 4)
      if submenu {
        Image(systemName: "chevron.right")
          .font(.system(size: 9, weight: .bold))
          .foregroundStyle(highlighted ? AnyShapeStyle(.white) : AnyShapeStyle(.secondary))
      }
    }
    .foregroundStyle(highlighted ? AnyShapeStyle(.white) : AnyShapeStyle(.primary))
    .padding(.horizontal, 8)
    .frame(height: 22)
    .background {
      if highlighted {
        RoundedRectangle(cornerRadius: 5, style: .continuous)
          .fill(Color(nsColor: .selectedContentBackgroundColor))
      }
    }
  }
}

/// 扩展里那种图标：16 pt 彩色圆角方块（圆角 4、上浅下深、一道淡描边）里一个白色符号（同 KittyToolsFinder/FinderMenu.tile）
struct FinderMenuTile: View {
  let symbol: String
  let color: Color

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: 4, style: .continuous)
    glyph
      .frame(width: 16, height: 16)
      .background(
        shape.fill(
          LinearGradient(
            colors: [color.mix(with: .white, by: 0.18), color.mix(with: .black, by: 0.08)],
            startPoint: .top, endPoint: .bottom))
      )
      .overlay(shape.strokeBorder(.black.opacity(0.12), lineWidth: 0.5))
  }

  /// 白色符号：系统符号 9.5 pt 半粗、自己画的大一号；太宽的（中文下 textformat 是「格式」两个字）缩进 11 pt 见方，同扩展
  @ViewBuilder private var glyph: some View {
    let source =
      SymbolImage.isCustom(symbol)
      ? SymbolImage.sized(symbol, pointSize: 10.5)
      : NSImage(systemSymbolName: symbol, accessibilityDescription: nil)?.withSymbolConfiguration(
        .init(pointSize: 9.5, weight: .semibold))
    if let source {
      let fit = min(1, 11 / max(source.size.width, source.size.height, 1))
      Image(nsImage: source)
        .renderingMode(.template)
        .resizable()
        .foregroundStyle(.white)
        .frame(width: source.size.width * fit, height: source.size.height * fit)
    }
  }
}

extension FinderMenuItem {
  /// 菜单里有子菜单（预览画行尾 ›）
  var hasSubmenu: Bool {
    [.newFile, .newBeside, .transfer, .copyTo, .compress, .hash].contains(self)
  }

  /// 菜单里的颜色（同扩展的 Tint：取浅色外观的系统色，深浅色同一份）
  var tint: Color {
    switch self {
    case .copyPath, .copyName, .copyText, .scanCode: Self.rgb(0, 122, 255)
    case .newFile, .newBeside: Self.rgb(52, 199, 89)
    case .transfer, .copyTo, .cut: Self.rgb(255, 149, 0)
    case .compress, .extract: Self.rgb(162, 132, 94)
    case .fixNames: Self.rgb(175, 82, 222)
    case .hash: Self.rgb(48, 176, 199)
    case .hide, .showHidden, .openWith, .cleanUp, .scripts: Self.greyTint
    case .deskAlias: Self.rgb(88, 86, 214)
    case .erase: Self.rgb(255, 59, 48)
    case .transcribe: Self.rgb(255, 45, 85)
    case .translateText: Self.rgb(0, 122, 255)
    case .pin: Self.rgb(88, 86, 214)
    }
  }

  static let brandTint = rgb(255, 77, 126)
  static let greyTint = rgb(142, 142, 147)

  private static func rgb(_ red: Double, _ green: Double, _ blue: Double) -> Color {
    Color(.sRGB, red: red / 255, green: green / 255, blue: blue / 255)
  }
}

extension FinderMenuItem.Entry {
  /// 菜单里的叫法（不按住 ⌥ 时）
  var title: LocalizedStringResource {
    // 三目里的两个字只有第一个抽得进目录（TRANSLATION.md 二）：分开写
    if item == .cut { return "剪切" }
    if item == .newBeside { return "在旁边新建文件" }
    if item == .hide, index == 1 { return "隐藏扩展名" }
    if item == .hide { return "隐藏" }
    return item.title
  }

  /// 菜单里的符号（同扩展的 build）
  var symbol: String {
    switch item {
    case .newFile: "kitty.finder.new.file"
    case .copyPath: "kitty.finder.copy.path"
    case .copyName: "tag.fill"
    case .copyText: "text.viewfinder"
    case .scanCode: "qrcode"
    case .transfer: "arrowshape.turn.up.right.fill"
    case .copyTo: "plus.square.fill.on.square.fill"
    case .cut: "scissors"
    case .compress: "doc.zipper"
    case .extract: "archivebox.fill"
    case .fixNames: "wand.and.stars"
    case .showHidden: "eye.fill"
    case .hide: index == 0 ? "eye.slash.fill" : "eye.slash.circle.fill"
    case .hash: "number"
    case .deskAlias: "link"
    case .erase: "trash.slash.fill"
    case .transcribe: "captions.bubble"
    case .openWith: "app"
    case .translateText: "translate"
    case .pin: "pin.fill"
    case .cleanUp: "square.grid.3x3.fill"
    case .newBeside: "kitty.finder.new.file"
    case .scripts: "terminal.fill"
    }
  }
}
