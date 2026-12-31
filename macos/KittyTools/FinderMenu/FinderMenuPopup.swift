// 在访达里按快捷键（或者手势、鼠标键），在鼠标旁边弹出和右键里一样的几项（2026-12-31；PLAN §10「访达右键」）：iCloud 云盘、OneDrive 这类
// 网盘的文件夹里系统不让访达扩展出右键菜单，那里的右键一项都没有，同类工具的用户问得最多的就是它。
// - 菜单在 App 里搭：选中了什么、前面的窗口是哪个文件夹问访达要（FinderLink.askFinder，同工具栏按钮，要「控制访达」），列哪几项、放哪
//   照设置（FinderMenuItem），出不出的条件同扩展的 build（appears，那边改了这里跟着改）；点了走 FinderLink.run，和右键是同一段代码。
// - 最上面一行灰字写着对着什么：按快捷键时看不见右键那圈高亮，免得做错东西。没选中东西时对着前面那个窗口的文件夹；鼠标在桌面上、
//   或者一个窗口都没开时是桌面。
// ponytail: 「移动到」「复制到」里不列插着的外接盘（要挨个问每块盘，卡住的网络盘会拖住菜单），走「选择文件夹…」；真有人要再放到主线程外查。

import AppKit
import SwiftUI
import UniformTypeIdentifiers

enum FinderMenuPopup {
  /// 对着的东西
  struct Picked {
    let files: [URL]
    /// 前面那个窗口的文件夹；不是文件夹（搜索结果、「最近使用」）、在废纸篓里时是 nil
    let folder: URL?

    var isBlank: Bool { files.isEmpty }
    var kinds: [(ext: String, isFolder: Bool)] { ScriptScope.items(files) }
    /// 没选中东西时就是那个文件夹（拷贝路径、在“X”中打开，同右键空白处）
    var targets: [URL] { isBlank ? folder.map { [$0] } ?? [] : files }
    /// 选中东西时新建在哪：选中一个文件夹就是它里面，别的是第一个所在的文件夹
    var beside: URL? {
      FinderScript.directory(for: files).map { URL(filePath: $0, directoryHint: .isDirectory) }
    }
  }

  /// 正弹着、正在问访达：又按了一下不再来一份
  private static var isBusy = false

  static func show(island: Island?) async {
    guard !isBusy else { return }
    guard NSWorkspace.shared.frontmostApplication?.bundleIdentifier == FinderMenuTab.finderID else {
      island?.show("先切到访达", detail: "它对访达里选中的东西、打开的文件夹用", tone: .warning)
      return
    }
    isBusy = true
    defer { isBusy = false }
    guard let answer = await FinderLink.askFinder(island: island) else { return }
    guard answer.selection.count <= FinderLink.maxFiles else {
      island?.show("一次最多 \(FinderLink.maxFiles) 项", detail: "少选一些再按", tone: .warning)
      return
    }
    let files = answer.selection.map { URL(filePath: $0) }
    var folder = answer.folder
    if answer.folder == nil && !answer.hasWindow || files.isEmpty && isOnDesktop() {
      folder = URL.desktopDirectory.path(percentEncoded: false)
    }
    let picked = Picked(
      files: files,
      folder: folder.flatMap {
        $0.contains("/.Trash") ? nil : URL(filePath: FinderLink.plain($0))
      })
    guard !picked.targets.isEmpty else {
      island?.show("访达最前面的窗口不是一个文件夹", detail: "先选中文件再按", tone: .warning)
      return
    }
    Log.finderMenu.info("弹出右键菜单：选中 \(files.count) 个")
    menu(for: picked, island: island).popUp(
      positioning: nil, at: NSEvent.mouseLocation, in: nil)
  }

  /// 鼠标底下是桌面（访达画图标的那一层在普通窗口下面）。只读窗口在哪一层，不要授权
  private static func isOnDesktop() -> Bool {
    let number = NSWindow.windowNumber(at: NSEvent.mouseLocation, belowWindowWithWindowNumber: 0)
    guard number > 0 else { return true }
    let window =
      (CGWindowListCopyWindowInfo(.optionIncludingWindow, CGWindowID(number)) as? [[String: Any]])?
      .first
    return (window?[kCGWindowLayer as String] as? Int).map { $0 < 0 } ?? false
  }

  // MARK: 列哪几项

  /// 对着这些东西时有没有这一项（同扩展的 build；归别的功能的，那个功能关着时没有）
  static func appears(_ item: FinderMenuItem, for picked: Picked) -> Bool {
    let files = picked.files
    let images = !files.isEmpty && files.allSatisfy(isImage)
    let archives = !files.isEmpty && files.allSatisfy(Archives.isArchive)
    switch item {
    case .copyPath, .openWith, .scripts: return true
    case .newFile, .cleanUp: return picked.isBlank && picked.folder != nil
    case .showHidden: return picked.isBlank
    case .newBeside: return picked.beside?.path(percentEncoded: false).contains("/.Trash") == false
    case .copyText, .scanCode: return images
    case .pin: return images && Feature.screenshot.isOn
    case .translateText: return images && files.count == 1 && Feature.translate.isOn
    case .transcribe: return !files.isEmpty && files.allSatisfy(isMedia) && Feature.transcribe.isOn
    case .extract: return archives
    case .compress: return !files.isEmpty && !archives
    case .fixNames: return files.contains { NameRepair.repair($0.lastPathComponent) != nil }
    case .hash: return !files.isEmpty && !picked.kinds.contains(where: \.isFolder)
    case .copyName, .transfer, .copyTo, .cut, .hide, .deskAlias, .erase: return !files.isEmpty
    }
  }

  private static func isImage(_ url: URL) -> Bool {
    UTType(filenameExtension: url.pathExtension).map {
      $0.conforms(to: .image) && !$0.conforms(to: .svg)
    } == true
  }

  private static func isMedia(_ url: URL) -> Bool {
    UTType(filenameExtension: url.pathExtension)?.conforms(to: .audiovisualContent) == true
  }

  // MARK: 搭菜单

  /// 第一层的在前，收进「Kitty Tools」的接在分隔线后面（本来就是我们自己的菜单，不再套一层），最后「自定菜单…」
  static func menu(
    for picked: Picked, defaults: UserDefaults = .standard, island: Island?
  ) -> NSMenu {
    let apps = FinderLink.openWithApps.filter {
      NSWorkspace.shared.urlForApplication(withBundleIdentifier: $0) != nil
    }
    let kinds = picked.kinds
    let scripts =
      Feature.launcher.isOn && AppDelegate.scriptsOn
      ? FinderScript.saved(defaults).filter { ScriptScope.matches($0.when, kinds) } : []
    let shown = FinderMenuItem.arrange(
      FinderMenuItem.order(apps: apps.count, scripts: Array(scripts.indices)).filter {
        appears($0.item, for: picked)
      }
    ) { $0.placement(defaults) }
    let builder = Builder(picked: picked, apps: apps, scripts: scripts, island: island)
    let menu = NSMenu()
    menu.autoenablesItems = false
    menu.addItem(.sectionHeader(title: subject(picked)))
    let paste: LocalizedStringResource? =
      FileMoves.hasCut && FinderMenuItem.cut.placement(defaults) != .off
      ? "粘贴 \(FileMoves.cutCount) 项" : nil
    if let paste, let into = picked.folder, picked.isBlank {
      builder.add(paste, "doc.on.clipboard.fill", FinderMenuItem.cut.tint, .paste, [into], to: menu)
    }
    for entry in shown.top { builder.add(entry, to: menu) }
    if !shown.top.isEmpty, !shown.group.isEmpty { menu.addItem(.separator()) }
    for entry in shown.group { builder.add(entry, to: menu) }
    menu.addItem(.separator())
    builder.add(
      "自定菜单…", "slider.horizontal.3", FinderMenuItem.greyTint, .customize, [], to: menu)
    if defaults.object(forKey: Prefs.finderMenuIcons) as? Bool == false { withoutIcons(menu) }
    return menu
  }

  /// 最上面那一行：对着什么
  static func subject(_ picked: Picked) -> String {
    let targets = picked.targets
    guard targets.count == 1 else { return String(localized: "选中的 \(targets.count) 项") }
    var name = FileManager.default.displayName(atPath: targets[0].path(percentEncoded: false))
    // 菜单跟着最长的一行变宽：长名字留头尾
    if name.count > 40 { name = name.prefix(26) + "…" + name.suffix(13) }
    return picked.isBlank ? String(localized: "文件夹「\(name)」") : name
  }

  private static func withoutIcons(_ menu: NSMenu) {
    for item in menu.items {
      item.image = nil
      if let submenu = item.submenu { withoutIcons(submenu) }
    }
  }

  private struct Builder {
    let picked: Picked
    let apps: [String]
    let scripts: [FinderScript]
    let island: Island?

    /// 设置里的一项画成菜单里的一项（有的带子菜单）
    func add(_ entry: FinderMenuItem.Entry, to menu: NSMenu) {
      let item = entry.item
      let files = picked.files
      func plain(_ action: FinderLink.Action, title: LocalizedStringResource? = nil) {
        add(title ?? entry.title, entry.symbol, item.tint, action, files, to: menu)
      }
      /// 按住 ⌥ 换成的那一项
      func option(_ title: LocalizedStringResource, _ action: FinderLink.Action, _ files: [URL]) {
        let other = add(title, entry.symbol, item.tint, action, files, to: menu)
        other.isAlternate = true
        other.keyEquivalentModifierMask = .option
      }
      switch item {
      case .copyPath:
        add(
          entry.title, entry.symbol, item.tint, .copyPaths(shell: false), picked.targets, to: menu)
        option("拷贝路径（终端写法）", .copyPaths(shell: true), picked.targets)
      case .copyName:
        plain(.copyNames(stem: false))
        option("拷贝名称（不带扩展名）", .copyNames(stem: true), files)
      case .copyText: plain(.copyImageText)
      case .scanCode: plain(.scanCodes)
      case .translateText: plain(.translateImageText)
      case .pin: plain(.pinImages)
      case .transcribe: plain(.transcribe)
      case .cut: plain(.cut)
      case .deskAlias: plain(.aliasToDesktop)
      case .fixNames: plain(.fixNames)
      case .erase: plain(.erase)
      case .showHidden: plain(.toggleHiddenFiles)
      case .extract:
        plain(.extract(choose: false))
        option("解压到…", .extract(choose: true), files)
      case .cleanUp:
        guard let folder = picked.folder else { return }
        let mouse = NSEvent.mouseLocation
        let at = NSScreen.screens.first.map {
          CGPoint(x: mouse.x, y: $0.frame.maxY - mouse.y)
        }
        add(
          entry.title, entry.symbol, item.tint, .cleanUp(byDate: false, at: at), [folder], to: menu)
        option("吸附到网格并按修改日期整理", .cleanUp(byDate: true, at: at), [folder])
      case .hide:
        addHide(entry, to: menu)
      case .openWith:
        let id = apps[entry.index]
        guard let app = NSWorkspace.shared.urlForApplication(withBundleIdentifier: id) else {
          return
        }
        let name = FinderMenuPreview.name(of: app) ?? id
        add("在“\(name)”中打开", nil, item.tint, .open(app: id), picked.targets, to: menu).image =
          small(NSWorkspace.shared.icon(forFile: app.path(percentEncoded: false)))
      case .scripts:
        let script = scripts[entry.index]
        add(
          "\(script.title)", nil, item.tint, .script(path: script.path, blank: picked.isBlank),
          picked.targets, to: menu
        ).image = image(FinderScriptIcon(icon: script.icon), key: "script:\(script.icon ?? "")")
      case .newFile, .newBeside:
        guard let folder = item == .newFile ? picked.folder : picked.beside else { return }
        let inside = picked.files.count == 1 && picked.files[0].path == folder.path
        let title: LocalizedStringResource = inside ? "新建文件到这个文件夹" : entry.title
        newFile(in: folder, to: submenu(title, entry, in: menu))
      case .transfer, .copyTo:
        let submenu = submenu(entry.title, entry, in: menu)
        for folder in FileMoves.folders {
          let path = folder.path(percentEncoded: false)
          let action = FinderLink.Action.transfer(move: item == .transfer, to: folder)
          add(
            "\(FileManager.default.displayName(atPath: path))", nil, item.tint, action, files,
            to: submenu
          ).image = small(NSWorkspace.shared.icon(for: .folder))
        }
        add(
          "选择文件夹…", "ellipsis", FinderMenuItem.greyTint,
          .transfer(move: item == .transfer, to: nil), files, to: submenu)
      case .compress:
        let submenu = submenu(entry.title, entry, in: menu)
        for (title, format) in [
          ("ZIP", Archives.Format.zip), ("7Z", .sevenZip), ("TAR.GZ", .tarGz),
        ] {
          add("\(title)", nil, item.tint, .compress(format), files, to: submenu)
        }
        add("其他格式和选项…", nil, item.tint, .compressWithOptions, files, to: submenu)
      case .hash:
        let submenu = submenu(entry.title, entry, in: menu)
        for kind in FileHash.Kind.allCases {
          add("\(kind.title)", nil, item.tint, .copyHash(kind), files, to: submenu)
        }
      }
    }

    /// 「隐藏」/「取消隐藏」、「隐藏扩展名」/「显示扩展名」：都已经是那样了才出反过来的那个
    private func addHide(_ entry: FinderMenuItem.Entry, to menu: NSMenu) {
      let names = entry.index == 1
      let files = picked.files.filter {
        names ? !$0.pathExtension.isEmpty : !$0.lastPathComponent.hasPrefix(".")
      }
      guard !files.isEmpty else { return }
      let hidden = files.allSatisfy {
        let values = try? $0.resourceValues(forKeys: [.isHiddenKey, .hasHiddenExtensionKey])
        return (names ? values?.hasHiddenExtension : values?.isHidden) == true
      }
      let shows: LocalizedStringResource = names ? "显示扩展名" : "取消隐藏"
      add(
        hidden ? shows : entry.title,
        hidden ? (names ? "eye.circle.fill" : "eye.fill") : entry.symbol, entry.item.tint,
        names ? .setExtensionHidden(!hidden) : .setHidden(!hidden), files, to: menu)
    }

    private func newFile(in folder: URL, to menu: NSMenu) {
      for id in NewFile.builtIn {
        let name = (NewFile.fileName(of: id) as NSString).deletingPathExtension
        add("\(name)", nil, .clear, .newFile(template: id, mine: false), [folder], to: menu).image =
          small(NSWorkspace.shared.icon(for: UTType(filenameExtension: id) ?? .data))
      }
      let mine =
        (try? FileManager.default.contentsOfDirectory(
          at: NewFile.templatesFolder(), includingPropertiesForKeys: nil,
          options: .skipsHiddenFiles)) ?? []
      for file in mine.sorted(by: {
        $0.lastPathComponent.localizedStandardCompare($1.lastPathComponent) == .orderedAscending
      }) {
        let name = file.lastPathComponent
        add("\(name)", nil, .clear, .newFile(template: name, mine: true), [folder], to: menu)
          .image = small(NSWorkspace.shared.icon(forFile: file.path(percentEncoded: false)))
      }
      let tint = FinderMenuItem.newFile.tint
      add("从剪贴板新建", "doc.on.clipboard.fill", tint, .newFromClipboard, [folder], to: menu)
      add("自定义后缀…", "character.cursor.ibeam", tint, .customSuffix, [folder], to: menu)
      add("打开模板文件夹", nil, tint, .showTemplates, [], to: menu).image =
        small(NSWorkspace.shared.icon(for: .folder))
    }

    private func submenu(
      _ title: LocalizedStringResource, _ entry: FinderMenuItem.Entry, in menu: NSMenu
    ) -> NSMenu {
      let item = NSMenuItem(title: String(localized: title), action: nil, keyEquivalent: "")
      item.image = tile(entry.symbol, entry.item.tint)
      item.showsImage()
      let submenu = NSMenu()
      item.submenu = submenu
      menu.addItem(item)
      return submenu
    }

    @discardableResult func add(
      _ title: LocalizedStringResource, _ symbol: String?, _ tint: Color,
      _ action: FinderLink.Action, _ files: [URL], to menu: NSMenu
    ) -> NSMenuItem {
      let island = island
      let item = menu.addAction(title, symbol: "", color: .clear) {
        FinderLink(action: action, files: files).run(island: island)
      }
      item.keyEquivalentModifierMask = []
      item.image = symbol.flatMap { tile($0, tint) }
      item.showsImage()
      return item
    }

    private func tile(_ symbol: String, _ tint: Color) -> NSImage? {
      image(FinderMenuTile(symbol: symbol, color: tint), key: "\(symbol) \(tint)")
    }

    /// 同扩展：16 pt 的小图，按名字存着（不多，就那几十种）
    private func image(_ view: some View, key: String) -> NSImage? {
      if let image = FinderMenuPopup.images[key] { return image }
      let renderer = ImageRenderer(content: view.frame(width: 16, height: 16))
      renderer.scale = 2
      let image = renderer.nsImage
      FinderMenuPopup.images[key] = image
      return image
    }

    private func small(_ icon: NSImage) -> NSImage {
      let copy = icon.copy() as? NSImage ?? icon
      copy.size = NSSize(width: 16, height: 16)
      return copy
    }
  }

  private static var images: [String: NSImage] = [:]
}

/// 右键脚本的图标（弹出的菜单、设置里的预览；同扩展的 scriptIcon）：SF 符号画成方块，emoji 直接画，别的是终端那个
struct FinderScriptIcon: View {
  let icon: String?

  var body: some View {
    if let icon, NSImage(systemSymbolName: icon, accessibilityDescription: nil) != nil {
      FinderMenuTile(symbol: icon, color: FinderMenuItem.greyTint)
    } else if let icon, icon.unicodeScalars.contains(where: { $0.value >= 0x2100 }) {
      Text(verbatim: icon).font(.system(size: 13)).fixedSize().frame(width: 16, height: 16)
    } else {
      FinderMenuTile(symbol: "terminal.fill", color: FinderMenuItem.greyTint)
    }
  }
}
