// 设置 › 访达右键在右边演示窗格里的画面（2026-12-18 右侧窗格推到全部页；骨架在 SettingsDemoPane.swift，共用小件在 PaneParts.swift）。
// 一扇写实的访达窗口（下载：文件夹、PDF、截图、压缩包的真类型图标，右键的那一样排在最前面）里右键选中的那一样，弹出右键菜单：访达自己的几项、
// 我们放在第一层的几项和最后一项「Kitty Tools ▸」展开的子菜单（末尾「自定菜单…」）——排法、图标、名字和设置页里那块菜单预览
// 是同一套（FinderMenuItem.layout、FinderMenuTile、Entry.title），照现在每一项放在哪画。停在哪一行描哪一块：
// - 访达右键 / 右键菜单：描我们这几项；菜单里显示图标：描图标那一列（关着时整块）
// - 每一项那一行（detail 是 FinderMenuItem 的原始值）：右键换成有这一项的那种东西（图片、压缩包、空白处、录音、乱码名字），描那一项；
//   放在「不显示」时第一层最后一圈虚线
// - 常用文件夹：「移动到 ▸」展开，列着常用的文件夹（真的图标和名字）和「选择文件夹…」
// - 在 App 中打开：描「在“终端”中打开」这几项（App 的真图标）
// - 压缩时跳过（过程）：「项目」文件夹里的东西，名单里的划掉，打成「项目.zip」
// 一切是摆出来的：不读访达、不碰文件、不写偏好；文件是写实的假名字，图标按类型取。

import SwiftUI
import UniformTypeIdentifiers

struct FinderMenuPane: View {
  let item: SettingsItem?
  /// 每一项那一行停在哪一项（FinderMenuItem 的原始值）
  let detail: String?
  /// 过程类演到第几步（SettingsPaneCard 给；不是过程的行一直是 0）
  let step: Int
  @AppStorage(Prefs.finderMenuIcons) private var icons = true
  @AppStorage(Prefs.finderCompressSkip) private var compressSkip = ""
  /// 每一项放哪、常用文件夹、在 App 中打开的列表不在 @AppStorage 里：偏好变了重读
  @State private var revision = 0
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  enum Spot: Hashable { case ours, item, icons, folders, openWith, skipped }

  private static let size = SettingsPaneCard.picture

  // MARK: 每一行怎么讲

  static func point(_ item: SettingsItem?, detail: String?) -> PanePoint {
    switch item {
    case .finderMenu?:
      return PanePoint(
        spot: Spot.ours, tag: "Kitty Tools", note: "在访达里右键文件、文件夹或窗口空白处，菜单里多出这几项；先在系统设置里打开一次扩展。")
    case .finderItems?:
      if let entry = detail.flatMap(FinderMenuItem.init(rawValue:)) {
        let tag: LocalizedStringResource =
          switch entry.placement() {
          case .top: "第一层"
          case .group: "收在 Kitty Tools 里"
          case .off: "不显示"
          }
        return PanePoint(title: entry.title, spot: Spot.item, tag: tag, note: note(entry))
      }
      return PanePoint(
        spot: Spot.ours, tag: "右键菜单", note: "每一项放在第一层、收进最后一项「Kitty Tools」，或者不显示；按东西的种类才出的排在最前面。")
    case .finderIcons?:
      return PanePoint(spot: Spot.icons, tag: "图标", note: "我们这几项前面的彩色小图标；关掉后一个都不带，和访达自己的项排齐。")
    case .finderCompressSkip?:
      return PanePoint(
        spot: Spot.skipped, tag: "压缩时跳过", note: "打包时不带这些名字的文件和文件夹，比如 node_modules、.git。",
        beats: [1000, 2000])
    case .finderFolders?:
      return PanePoint(
        spot: Spot.folders, tag: "常用文件夹", note: "「移动到」「复制到」的子菜单里先列这几个，拖动调整先后；后面接最近选过的。")
    case .finderOpenWith?:
      return PanePoint(
        spot: Spot.openWith, tag: "在 App 中打开", note: "每个 App 一项，文件夹原样交给它；脚本只交给编辑器，不会运行。")
    default:
      return PanePoint(title: "访达右键现在的样子", note: "停在左边任意一行上，这里就指给你看它管的是哪一块。")
    }
  }

  /// 每一项在卡片下面那一句（ⓘ 里的说明太长，这里只说它做什么、什么时候出）
  private static func note(_ item: FinderMenuItem) -> LocalizedStringResource {
    switch item {
    case .newFile: "在空白处建一个文本、Markdown、Office 文档或模板里的文件，建好直接改名。"
    case .copyPath: "拷贝完整路径，选了几样就一行一个；按住 ⌥ 是终端里的写法。"
    case .copyName: "拷贝名字，带扩展名；按住 ⌥ 不带扩展名。"
    case .copyText: "选中的是图片时出现：认出图里的字拷进剪贴板。"
    case .translateText: "选中一张图时出现：认出图里的字，在翻译浮窗里出译文。"
    case .pin: "选中的是图片时出现：钉在屏幕中央，一次最多 \(FinderMenuItem.maxPins) 张。"
    case .transcribe: "选中的是音频或视频时出现：转成文字，存在旁边的同名 .md。"
    case .transfer: "搬到常用文件夹、插着的外接盘或另选一个；重名不覆盖，能撤销。"
    case .copyTo: "复制到常用文件夹、插着的外接盘或另选一个；重名不覆盖。"
    case .cut: "剪切以后到别的文件夹空白处右键「粘贴」，就是移动。"
    case .deskAlias: "在桌面上放一个替身，原件挪了也打得开。"
    case .compress: "打成 zip、7z、tar.gz；中文名到别的系统上解开也不乱码。"
    case .extract: "选中的是压缩包时出现：一样东西放在旁边，几样放进同名文件夹。"
    case .fixNames: "名字是乱码时出现：改回中文，刘海岛上能撤销。"
    case .showHidden: "在空白处出现：显示或藏起点开头的隐藏文件。"
    case .cleanUp: "在空白处出现：图标吸附到网格、按名称排整齐；按住 ⌥ 按修改日期，刘海岛上能撤销。"
    case .hide: "隐藏选中的东西，或者藏起它的扩展名。"
    case .hash: "算 SHA-256、MD5 或 SHA-1 拷进剪贴板，顺带和剪贴板里的比一下。"
    case .erase: "不进废纸篓、删了找不回来；每次都先问。"
    case .openWith: "每个 App 一项，比如「在“终端”中打开」；脚本不会运行。"
    }
  }

  /// 演到哪一步：不是过程的行画最后的样子
  private var phase: Int { Self.point(item, detail: detail).beats.isEmpty ? 9 : step }

  // MARK: 右键的是什么

  /// 窗口里的几样东西
  private enum File: CaseIterable {
    case folder, pdf, image, archive, audio, garbled

    var type: UTType {
      switch self {
      case .folder: .folder
      case .pdf: .pdf
      case .image: .png
      case .archive: .zip
      case .audio: .mpeg4Audio
      case .garbled: .plainText
      }
    }

    var name: Text {
      switch self {
      case .folder: Text("项目")
      case .pdf: Text("报价单.pdf")
      case .image: Text("截图 10.24.png")
      case .archive: Text("设计稿.zip")
      case .audio: Text("会议录音.m4a")
      case .garbled: Text(verbatim: "ÖÐÎÄÎÄ¼þ.txt")
      }
    }
  }

  /// 指着的那一项
  private var entry: FinderMenuItem? {
    item == .finderItems ? detail.flatMap(FinderMenuItem.init(rawValue:)) : nil
  }

  /// 右键的是哪种：有这一项的那种（只在录音、乱码名字上才出的另摆一样）；空白处是 nil
  private var target: (FinderMenuItem.Target, File?) {
    if item == .finderFolders { return (.file, .pdf) }
    guard let entry else { return (.file, .pdf) }
    switch entry {
    case .transcribe: return (.file, .audio)
    case .fixNames: return (.file, .garbled)
    default: break
    }
    if entry.appears(in: .file) { return (.file, .pdf) }
    if entry.appears(in: .image) { return (.image, .image) }
    if entry.appears(in: .archive) { return (.archive, .archive) }
    return (.blank, nil)
  }

  /// 「在 App 中打开」列的、这台 Mac 上有的 App
  private var openApps: [String] {
    _ = revision
    return
      (UserDefaults.standard.stringArray(forKey: Prefs.finderOpenWithApps)
      ?? Prefs.finderOpenWithDefault)
      .filter { NSWorkspace.shared.urlForApplication(withBundleIdentifier: $0) != nil }
  }

  /// 我们那几项怎么摆（照现在每一项放在哪；归别的功能的那几项，那个功能关着时不出）；指着的那一项只在录音、乱码名字上才出时也排进去
  private var menu: (top: [FinderMenuItem.Entry], group: [FinderMenuItem.Entry]) {
    _ = revision
    let placement = { (item: FinderMenuItem) -> FinderMenuItem.Placement in
      Self.featureOn(item) ? item.placement() : .off
    }
    var menu = FinderMenuItem.layout(target.0, apps: openApps.count, placement: placement)
    if let entry, [.transcribe, .fixNames].contains(entry) {
      switch placement(entry) {
      case .top: menu.top.insert(FinderMenuItem.Entry(item: entry), at: 0)
      case .group: menu.group.insert(FinderMenuItem.Entry(item: entry), at: 0)
      case .off: break
      }
    }
    return menu
  }

  /// 归别的功能的那几项（同 FinderMenuTab）
  private static func featureOn(_ item: FinderMenuItem) -> Bool {
    switch item {
    case .translateText: Feature.translate.isOn
    case .pin: Feature.screenshot.isOn
    case .transcribe: Feature.transcribe.isOn
    default: true
    }
  }

  // MARK: 画面

  var body: some View {
    ZStack(alignment: .topLeading) {
      PaneDesk()
      if item == .finderCompressSkip {
        compressScene
      } else {
        finderWindow(selected: target.1)
        contextMenu
      }
    }
    .frame(width: Self.size.width, height: Self.size.height, alignment: .topLeading)
    .clipped()
    .animation(reduceMotion ? nil : Style.Motion.settle.curve, value: changes)
    .onReceive(NotificationCenter.default.publisher(for: UserDefaults.didChangeNotification)) {
      _ in revision += 1
    }
    .accessibilityHidden(true)
  }

  private var changes: [String] {
    let menu = menu
    return ["\(icons)", compressSkip] + menu.top.map(\.id) + ["|"] + menu.group.map(\.id)
  }

  // MARK: 访达窗口

  /// 访达窗口（图标显示方式）：右键的那一样排在最前面、选中，别的几样接在后面
  private func finderWindow(selected: File?) -> some View {
    let all: [File] = [.folder, .pdf, .image, .archive]
    let others = all.filter { $0 != selected }
    let files: [File] = (selected.map { [$0] } ?? []) + others
    return PaneWindow(title: Text("下载"), size: CGSize(width: 244, height: 156)) {
      LazyVGrid(
        columns: Array(repeating: GridItem(.fixed(48), spacing: 6), count: 4), spacing: 10
      ) {
        ForEach(Array(files.enumerated()), id: \.offset) { _, file in
          VStack(spacing: 2) {
            PaneFileIcon(type: file.type).frame(width: 26, height: 26)
              .padding(2)
              .background(
                RoundedRectangle(cornerRadius: 4, style: .continuous).fill(
                  Color.primary.opacity(file == selected ? 0.12 : 0)))
            file.name.font(.system(size: 5.5)).lineLimit(1)
              .foregroundStyle(file == selected ? Color.white : .primary)
              .padding(.horizontal, 2)
              .background(
                RoundedRectangle(cornerRadius: 2, style: .continuous).fill(
                  file == selected ? Color.accentColor : .clear)
              )
              .frame(width: 48)
          }
        }
      }
      .padding(8)
      .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
    }
    .offset(x: 6, y: 16)
    .paneDim(in: [])
  }

  // MARK: 右键菜单

  private static let rowHeight: CGFloat = 9.5
  /// 分隔线占多高（线 0.5 + 上下各 1.5）
  private static let dividerHeight: CGFloat = 3.5
  private static let menuWidth: CGFloat = 96
  /// 菜单的左上角（右键的那一点）
  private static let origin = CGPoint(x: 60, y: 44)

  private var contextMenu: some View {
    let menu = menu
    let native = nativeRows
    let groupShown = !menu.group.isEmpty || item == .finderFolders
    // 子菜单从「Kitty Tools ▸」那一行（常用文件夹那一段从「移动到 ▸」：它不在第一层时摆在最前面）展开，第一行和它对齐
    let transfer = menu.top.firstIndex { $0.item == .transfer }
    let above =
      item == .finderFolders ? transfer ?? 0 : menu.top.count + (ghostEntry == nil ? 0 : 1)
    let anchorY =
      native.reduce(Self.dividerHeight) { $0 + ($1 == nil ? Self.dividerHeight : Self.rowHeight) }
      + CGFloat(above) * Self.rowHeight
    return ZStack(alignment: .topLeading) {
      menuBox {
        Group {
          ForEach(native.indices, id: \.self) { index in
            if let text = native[index] {
              plainRow(text)
            } else {
              divider
            }
          }
          divider
        }
        .paneDim(in: [])
        if item == .finderFolders, transfer == nil {
          folderParent
        }
        VStack(alignment: .leading, spacing: 0) {
          ForEach(menu.top) { row($0) }
          if let ghostEntry { ghost(ghostEntry) }
          if !menu.group.isEmpty {
            groupRow(highlighted: item != .finderFolders)
          }
        }
        .modifier(OursSpot(ringsIcons: !icons))
      }
      .offset(x: Self.origin.x, y: Self.origin.y)
      if groupShown {
        Group {
          if item == .finderFolders {
            folderMenu
          } else {
            menuBox {
              ForEach(menu.group) { row($0) }
              divider
              plainRow(Text("自定菜单…"), symbol: "slider.horizontal.3")
            }
            .modifier(OursSpot(ringsIcons: !icons))
          }
        }
        .offset(x: Self.origin.x + Self.menuWidth - 3, y: Self.origin.y + anchorY)
      }
      DemoPointer().position(x: Self.origin.x + 2, y: Self.origin.y + 4)
    }
  }

  /// 访达自己的几项（nil 是分隔线）：选中东西时和空白处不一样
  private var nativeRows: [Text?] {
    target.1 == nil
      ? [Text("新建文件夹"), Text("显示简介")]
      : [Text("打开"), Text("移到废纸篓"), nil, Text("显示简介"), Text("重新命名")]
  }

  /// 指着的那一项放在「不显示」：第一层最后一圈虚线（让描圈有地方落）
  private var ghostEntry: FinderMenuItem? {
    guard let entry, entry.placement() == .off || !Self.featureOn(entry) else { return nil }
    _ = revision
    return entry
  }

  private func menuBox<Content: View>(@ViewBuilder _ content: () -> Content) -> some View {
    VStack(alignment: .leading, spacing: 0) { content() }
      .padding(3)
      .frame(width: Self.menuWidth, alignment: .leading)
      .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 5, style: .continuous))
      .overlay(RoundedRectangle(cornerRadius: 5, style: .continuous).hairlineBorder())
      .shadow(color: .black.opacity(0.2), radius: 5, y: 2)
  }

  private var divider: some View {
    Rectangle().fill(Color.primary.opacity(0.12)).frame(height: 0.5).padding(.vertical, 1.5)
      .padding(.horizontal, 4)
  }

  /// 访达自己的一项、子菜单最后的「自定菜单…」：只有字（带符号的画我们的小图标）
  private func plainRow(_ title: Text, symbol: String? = nil) -> some View {
    HStack(spacing: 4) {
      if let symbol, icons {
        tile(symbol: symbol, color: FinderMenuItem.greyTint)
      }
      title.font(.system(size: 6)).lineLimit(1)
      Spacer(minLength: 0)
    }
    .padding(.horizontal, 4)
    .frame(height: Self.rowHeight)
  }

  /// 我们的一项：图标、名字、有子菜单的行尾 ›；指着的那一项描它
  @ViewBuilder private func row(_ entry: FinderMenuItem.Entry) -> some View {
    // 常用文件夹那一段：「移动到 ▸」展开着
    let open = item == .finderFolders && entry.item == .transfer
    let view = HStack(spacing: 4) {
      if icons { icon(entry).modifier(IconSpot()) }
      title(entry).font(.system(size: 6)).lineLimit(1)
      Spacer(minLength: 2)
      if entry.item.hasSubmenu {
        Image(systemName: "chevron.right").font(.system(size: 4.5, weight: .bold))
          .foregroundStyle(.secondary)
      }
    }
    .foregroundStyle(open ? AnyShapeStyle(.white) : AnyShapeStyle(.primary))
    .padding(.horizontal, 4)
    .frame(height: Self.rowHeight)
    .background {
      if open {
        RoundedRectangle(cornerRadius: 3, style: .continuous)
          .fill(Color(nsColor: .selectedContentBackgroundColor))
      }
    }
    if entry.item == self.entry {
      view.paneSpot(Spot.item)
    } else if entry.item == .openWith {
      view.paneSpot(Spot.openWith, also: [Spot.ours, Spot.icons])
    } else {
      // 展开着的「移动到 ▸」在常用文件夹那一段不淡
      view.paneDim(in: open ? [Spot.folders] : [Spot.ours, Spot.icons, Spot.openWith])
    }
  }

  private func title(_ entry: FinderMenuItem.Entry) -> Text {
    if entry.item == .openWith, openApps.indices.contains(entry.index) {
      let bundle = openApps[entry.index]
      return Text("在“\(AppIcons.name(for: bundle) ?? bundle)”中打开")
    }
    return Text(plain: entry.title)
  }

  @ViewBuilder private func icon(_ entry: FinderMenuItem.Entry) -> some View {
    if entry.item == .openWith, openApps.indices.contains(entry.index) {
      PaneAppIcon(bundle: openApps[entry.index], symbol: "app", color: .gray)
        .frame(width: 8, height: 8)
    } else {
      tile(symbol: entry.symbol, color: entry.item.tint)
    }
  }

  /// 扩展里那种彩色小方块（FinderMenuTile 是 16 pt，缩成一半）
  private func tile(symbol: String, color: Color) -> some View {
    FinderMenuTile(symbol: symbol, color: color)
      .scaleEffect(0.5)
      .frame(width: 8, height: 8)
  }

  /// 「Kitty Tools ▸」：展开着子菜单时是系统菜单的选中色
  private func groupRow(highlighted: Bool) -> some View {
    HStack(spacing: 4) {
      if icons {
        tile(symbol: "pawprint.fill", color: FinderMenuItem.brandTint).modifier(IconSpot())
      }
      Text(verbatim: "Kitty Tools").font(.system(size: 6)).lineLimit(1)
      Spacer(minLength: 2)
      Image(systemName: "chevron.right").font(.system(size: 4.5, weight: .bold))
    }
    .foregroundStyle(highlighted ? AnyShapeStyle(.white) : AnyShapeStyle(.primary))
    .padding(.horizontal, 4)
    .frame(height: Self.rowHeight)
    .background {
      if highlighted {
        RoundedRectangle(cornerRadius: 3, style: .continuous)
          .fill(Color(nsColor: .selectedContentBackgroundColor))
      }
    }
  }

  private func ghost(_ item: FinderMenuItem) -> some View {
    HStack(spacing: 4) {
      Text(plain: item.title).font(.system(size: 6)).foregroundStyle(.tertiary).lineLimit(1)
      Spacer(minLength: 0)
    }
    .padding(.horizontal, 4)
    .frame(height: Self.rowHeight)
    .overlay(PaneGhost(radius: 3))
    .paneSpot(Spot.item)
  }

  // MARK: 常用文件夹

  /// 「移动到 ▸」那一行（展开着）
  private var folderParent: some View {
    HStack(spacing: 4) {
      if icons {
        tile(
          symbol: FinderMenuItem.Entry(item: .transfer).symbol, color: FinderMenuItem.transfer.tint)
      }
      Text(plain: FinderMenuItem.transfer.title).font(.system(size: 6)).lineLimit(1)
      Spacer(minLength: 2)
      Image(systemName: "chevron.right").font(.system(size: 4.5, weight: .bold))
    }
    .foregroundStyle(.white)
    .padding(.horizontal, 4)
    .frame(height: Self.rowHeight)
    .background(
      RoundedRectangle(cornerRadius: 3, style: .continuous).fill(
        Color(nsColor: .selectedContentBackgroundColor)))
  }

  /// 常用的文件夹（照偏好的先后，真的图标和名字）和「选择文件夹…」
  private var folderMenu: some View {
    _ = revision
    let folders =
      (UserDefaults.standard.stringArray(forKey: Prefs.finderTransferFolders)
      ?? Prefs.finderTransferDefault).prefix(6)
    return menuBox {
      VStack(alignment: .leading, spacing: 0) {
        ForEach(Array(folders), id: \.self) { path in
          let full = FileMoves.expand(path)
          HStack(spacing: 4) {
            Image(nsImage: NSWorkspace.shared.icon(forFile: full)).resizable()
              .frame(width: 8, height: 8)
            Text(verbatim: FileManager.default.displayName(atPath: full))
              .font(.system(size: 6)).lineLimit(1)
            Spacer(minLength: 0)
          }
          .padding(.horizontal, 4)
          .frame(height: Self.rowHeight)
        }
        if folders.isEmpty {
          Color.clear.frame(height: Self.rowHeight).overlay(PaneGhost(radius: 3))
        }
      }
      .paneSpot(Spot.folders)
      divider
      plainRow(Text("选择文件夹…"))
    }
  }

  // MARK: 压缩时跳过

  /// 「项目」文件夹里的东西：名字、是不是文件夹
  private static let projectFiles: [(name: String, folder: Bool)] = [
    ("src", true), ("node_modules", true), (".git", true), ("package.json", false),
    ("README.md", false), (".DS_Store", false),
  ]

  private var compressScene: some View {
    let skipped = Set(Archives.skipNames(compressSkip))
    let done = phase >= 1
    return ZStack(alignment: .topLeading) {
      PaneWindow(title: Text("项目"), size: CGSize(width: 150, height: 112)) {
        VStack(alignment: .leading, spacing: 0) {
          ForEach(Self.projectFiles, id: \.name) { file in
            let skips = skipped.contains(file.name)
            let row = HStack(spacing: 4) {
              PaneFileIcon(type: file.folder ? .folder : .data).frame(width: 9, height: 9)
              Text(verbatim: file.name).font(.system(size: 6.5)).lineLimit(1)
                .strikethrough(skips && done)
              Spacer(minLength: 2)
              if skips {
                Text("跳过").font(.system(size: 5.5, weight: .semibold))
                  .foregroundStyle(Style.onBrand)
                  .padding(.horizontal, 3)
                  .background(Style.brand.opacity(done ? 1 : 0.5), in: Capsule())
              }
            }
            .padding(.horizontal, 6)
            .frame(height: 14)
            .opacity(skips && done ? 0.45 : 1)
            if skips {
              row.paneSpot(Spot.skipped)
            } else {
              row
            }
          }
        }
        .padding(.top, 3)
        .modifier(SkippedFallback(on: skipped.isEmpty))
      }
      .offset(x: 8, y: 22)
      // 打成的压缩包：落在旁边
      VStack(spacing: 2) {
        PaneFileIcon(type: .zip).frame(width: 34, height: 34)
        Text(verbatim: String(localized: "项目") + ".zip").font(.system(size: 6.5)).lineLimit(1)
      }
      .scaleEffect(done ? 1 : 0.5)
      .opacity(done ? 1 : 0)
      .animation(Style.Motion.pop.curve, value: done)
      .offset(x: 186, y: 62)
      Image(systemName: "arrow.right").font(.system(size: 10, weight: .bold))
        .foregroundStyle(Style.brand)
        .opacity(done ? 1 : 0.3)
        .offset(x: 165, y: 72)
    }
  }
}

/// 名单是空的：描整个列表（让圈有地方落）
private struct SkippedFallback: ViewModifier {
  let on: Bool
  func body(content: Content) -> some View {
    if on { content.paneSpot(FinderMenuPane.Spot.skipped) } else { content }
  }
}

/// 我们那几项：描它们（关着图标时「图标」那一行也描整块）
private struct OursSpot: ViewModifier {
  let ringsIcons: Bool
  func body(content: Content) -> some View {
    let marked = content.paneSpot(
      FinderMenuPane.Spot.ours,
      also: [
        FinderMenuPane.Spot.item, FinderMenuPane.Spot.openWith, FinderMenuPane.Spot.icons,
        FinderMenuPane.Spot.folders,
      ])
    if ringsIcons { marked.paneRing(FinderMenuPane.Spot.icons) } else { marked }
  }
}

/// 图标那一列：每个图标都挂着，描圈是它们合起来的框
private struct IconSpot: ViewModifier {
  func body(content: Content) -> some View {
    content.paneSpot(
      FinderMenuPane.Spot.icons,
      also: [FinderMenuPane.Spot.ours, FinderMenuPane.Spot.item, FinderMenuPane.Spot.openWith])
  }
}
