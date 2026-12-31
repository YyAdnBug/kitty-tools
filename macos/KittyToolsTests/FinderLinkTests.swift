// 访达右键：扩展交过来的网址怎么认（FinderLink.parse）、拷贝的字、交给 App 打开哪些、凭证只生成一次；
// 还锁着扩展里抄的几个键名（KittyToolsFinder/FinderMenu 读 App 的偏好，名字对不上菜单就一直不出来）；「拷贝图中文字」读图时转正。
// 偏好用临时域，不碰 Dev 版的。

import AppKit
import CoreGraphics
import Foundation
import ImageIO
import Testing
import UniformTypeIdentifiers

@testable import KittyTools

@MainActor struct FinderLinkTests {
  /// 「拷贝图中文字」读图（OCR.image）：照片里记的方向转正（竖着拍的照片原始像素是横的），超大的按长边缩，读不了是 nil
  @Test func imageFilesAreReadUpright() async throws {
    let folder = FileManager.default.temporaryDirectory.appending(path: "ImageText-\(UUID())")
    try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: folder) }
    let context = try #require(
      CGContext(
        data: nil, width: 40, height: 20, bitsPerComponent: 8, bytesPerRow: 0,
        space: CGColorSpaceCreateDeviceRGB(), bitmapInfo: CGImageAlphaInfo.noneSkipLast.rawValue))
    context.setFillColor(gray: 1, alpha: 1)
    context.fill(CGRect(x: 0, y: 0, width: 40, height: 20))
    let pixels = try #require(context.makeImage())
    let url = folder.appending(path: "竖拍.jpg")
    let destination = try #require(
      CGImageDestinationCreateWithURL(url as CFURL, UTType.jpeg.identifier as CFString, 1, nil))
    CGImageDestinationAddImage(
      destination, pixels, [kCGImagePropertyOrientation: 6] as CFDictionary)
    #expect(CGImageDestinationFinalize(destination))
    let image = try #require(await OCR.image(at: url))
    #expect(image.width == 20 && image.height == 40)
    let small = try #require(await OCR.image(at: url, maxSide: 10))
    #expect(max(small.width, small.height) == 10)
    #expect(await OCR.image(at: folder.appending(path: "没有.png")) == nil)
  }

  let scheme = "com.yy.kitty-tools.native.dev"
  let key = "K-123"
  let apps = ["com.apple.Terminal", "com.microsoft.VSCode"]

  private func link(_ query: String, scheme: String? = nil, host: String = "finder") -> URL {
    URL(string: "\(scheme ?? self.scheme)://\(host)?\(query)")!
  }

  private func parse(_ url: URL) -> FinderLink? {
    FinderLink.parse(url, scheme: scheme, key: key, apps: apps)
  }

  /// 工具栏按钮在访达不告诉扩展的位置交过来的（2026-11-17 拍板 A1）：凭证对上、不带文件、只有一个认得的 finder 才去问访达；
  /// 问到的换成 file 照常认；osascript 的输出拆成文件夹和选中的
  @Test func toolbarAsksFinder() throws {
    let scope = { (query: String) in
      FinderLink.finderScope(self.link(query), scheme: self.scheme, key: self.key)
    }
    #expect(scope("do=copy&key=K-123&finder=auto") == .auto)
    #expect(scope("do=zip&key=K-123&finder=items") == .items)
    #expect(scope("do=new&key=K-123&template=txt&finder=folder") == .folder)
    // 凭证不对、带了文件、两个 finder、不认得的范围、没有 finder：不去读访达
    #expect(scope("do=copy&key=wrong&finder=auto") == nil)
    #expect(scope("do=copy&finder=auto") == nil)
    #expect(scope("do=copy&key=K-123&finder=auto&file=/a") == nil)
    #expect(scope("do=copy&key=K-123&finder=auto&finder=items") == nil)
    #expect(scope("do=copy&key=K-123&finder=all") == nil)
    #expect(scope("do=copy&key=K-123") == nil)
    #expect(
      FinderLink.finderScope(
        try #require(URL(string: "https://finder?do=copy&key=K-123&finder=auto")), scheme: scheme,
        key: key) == nil)

    let asked = link("do=zip&key=K-123&finder=items")
    let rebuilt = try #require(FinderLink.withFiles(asked, ["/a/b c.txt", "/a/中文/"]))
    #expect(FinderLink.finderScope(rebuilt, scheme: scheme, key: key) == nil)
    let parsed = try #require(parse(rebuilt))
    #expect(parsed.action == .compress(.zip))
    #expect(parsed.files.map { $0.path(percentEncoded: false) } == ["/a/b c.txt", "/a/中文/"])

    // 文件夹在前，选中的跟在后面，每个后面一个 NUL，osascript 再加一个换行；名字里的换行照留
    let answer = FinderLink.finderAnswer("/Users/x/云盘/\0/Users/x/云盘/a.txt\0/Users/x/b\nc.txt\0\n")
    #expect(answer.folder == "/Users/x/云盘")
    #expect(answer.selection == ["/Users/x/云盘/a.txt", "/Users/x/b\nc.txt"])
    let none = FinderLink.finderAnswer("\0\n")
    #expect(none.folder == nil && none.selection.isEmpty)
    #expect(FinderLink.finderAnswer("").folder == nil)
    // 一个访达窗口都没开着：弹出的菜单当桌面；窗口显示的不是文件夹的（搜索结果）分得开
    #expect(none.hasWindow)
    let closed = FinderLink.finderAnswer("\(FinderLink.noWindowMark)\0\n")
    #expect(!closed.hasWindow && closed.folder == nil && closed.selection.isEmpty)
    // 右键脚本在没选中东西时点的：换上文件夹，另标 blank
    let script = link("do=script&key=K-123&script=/s/a.sh&finder=auto")
    let blank = try #require(FinderLink.withFiles(script, ["/a"], blank: true))
    #expect(parse(blank)?.action == .script(path: "/s/a.sh", blank: true))
    // 选中的文件夹也去掉结尾的「/」（同右键）；根目录留着
    let folders = FinderLink.finderAnswer("/\0/Users/x/项目/\0\n")
    #expect(folders.folder == "/" && folders.selection == ["/Users/x/项目"])
    // 脚本里写着上限和「太多」那一句
    #expect(
      FinderLink.finderScript.contains(
        "> \(FinderLink.maxFiles) then return \"\(FinderLink.tooManyMark)\""))
  }

  /// 自己的脚本（issue #126）的网址
  @Test func scriptParse() {
    let script = parse(link("do=script&key=K-123&script=/s/a%20b.sh&file=/x&file=/y"))
    #expect(script?.action == .script(path: "/s/a b.sh", blank: false) && script?.files.count == 2)
    #expect(parse(link("do=script&key=K-123&script=a.sh&file=/x")) == nil)
    #expect(parse(link("do=script&key=K-123&file=/x")) == nil)
    #expect(parse(link("do=script&key=K-123&script=/s/a.sh")) == nil)
    #expect(parse(link("do=script&key=wrong&script=/s/a.sh&file=/x")) == nil)
  }

  /// 弹出的菜单（FinderMenuPopup）：对着什么出哪几项、放哪；点下去的动作不在这里跑（单测里不碰剪贴板和文件）
  @Test func popupMenu() throws {
    let suite = TestDefaults.name("FinderPopup")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    for item in FinderMenuItem.allCases {
      defaults.set(item.defaultOn, forKey: item.prefsKey)
      defaults.set(item.defaultTop, forKey: item.topKey)
    }
    let titles = { (picked: FinderMenuPopup.Picked) in
      FinderMenuPopup.menu(for: picked, defaults: defaults, island: nil).items
        .filter { !$0.isAlternate }.map { $0.isSeparatorItem ? "-" : $0.title }
    }
    let home = URL(filePath: "/tmp/云盘", directoryHint: .isDirectory)
    let file = titles(.init(files: [URL(filePath: "/tmp/云盘/a.txt")], folder: home))
    #expect(Array(file.prefix(5)) == ["a.txt", "拷贝路径", "移动到", "压缩为", "-"])
    #expect(file.contains("在旁边新建文件") && !file.contains("新建文件"))
    #expect(!file.contains("解压到这里"))
    #expect(file.last == "自定菜单…")
    let zip = titles(.init(files: [URL(filePath: "/tmp/a.zip")], folder: home))
    #expect(zip[1] == "解压到这里" && !zip.contains("压缩为"))
    let two = titles(
      .init(files: [URL(filePath: "/tmp/a"), URL(filePath: "/tmp/b")], folder: home))
    #expect(two.prefix(2) == ["选中的 2 项", "拷贝路径"])
    let blank = titles(.init(files: [], folder: home))
    #expect(Array(blank.prefix(4)) == ["文件夹「云盘」", "新建文件", "拷贝路径", "-"])
    #expect(blank.contains("吸附到网格并整理") && !blank.contains("移动到"))
    // 关掉的不出；按住 ⌥ 换的那几项跟在原来那项后面
    defaults.set(false, forKey: FinderMenuItem.copyPath.prefsKey)
    #expect(!titles(.init(files: [], folder: home)).contains("拷贝路径"))
    let menu = FinderMenuPopup.menu(
      for: .init(files: [URL(filePath: "/tmp/a.zip")], folder: home), defaults: defaults,
      island: nil)
    #expect(menu.items[2].isAlternate && menu.items[2].title == "解压到…")
    // 每一项都有图标、点得动（有子菜单的除外）
    for item in menu.items.dropFirst() where !item.isSeparatorItem {
      #expect(item.image != nil, "\(item.title)")
      #expect(item.submenu != nil || item.action != nil, "\(item.title)")
    }
  }

  @Test func copyAndOpenParse() {
    let copy = parse(
      link("do=copy&key=K-123&file=/Users/a/My%20Folder&file=/Users/a/%E4%B8%AD%E6%96%87.txt"))
    #expect(copy?.action == .copyPaths(shell: false))
    #expect(
      copy?.files.map { $0.path(percentEncoded: false) } == [
        "/Users/a/My Folder", "/Users/a/中文.txt",
      ])
    let open = parse(link("do=open&key=K-123&app=com.microsoft.VSCode&file=/tmp/a"))
    #expect(
      open
        == FinderLink(action: .open(app: "com.microsoft.VSCode"), files: [URL(filePath: "/tmp/a")]))
    // scheme 不分大小写（系统可能把网址的 scheme 改成小写）
    #expect(parse(link("do=copy&key=K-123&file=/a", scheme: scheme.uppercased())) != nil)
    // 带 & + # % ? 的名字照样还原
    var components = URLComponents()
    components.scheme = scheme
    components.host = "finder"
    let odd = "/Users/a/R&D + 50% #1?.txt"
    components.queryItems = [
      URLQueryItem(name: "do", value: "copy"), URLQueryItem(name: "key", value: key),
      URLQueryItem(name: "file", value: odd),
    ]
    #expect(parse(components.url!)?.files.first?.path(percentEncoded: false) == odd)
  }

  /// 网页、别的 App 也能打开这个网址：对不上的一律不认
  @Test func rejectsWhatIsNotOurs() {
    #expect(parse(link("do=copy&file=/a")) == nil)  // 没凭证
    #expect(parse(link("do=copy&key=wrong&file=/a")) == nil)
    #expect(parse(link("do=copy&key=K-123&key=K-123&file=/a")) == nil)  // 凭证给了两次
    #expect(
      FinderLink.parse(link("do=copy&key=&file=/a"), scheme: scheme, key: "", apps: apps) == nil)
    #expect(
      FinderLink.parse(link("do=copy&key=K-123&file=/a"), scheme: scheme, key: nil, apps: apps)
        == nil)
    #expect(parse(link("do=copy&key=K-123&file=/a", scheme: "com.other.app")) == nil)
    #expect(parse(link("do=copy&key=K-123&file=/a", host: "open")) == nil)
    #expect(parse(link("do=copy&key=K-123")) == nil)  // 没文件
    #expect(parse(link("do=copy&key=K-123&file=relative/path")) == nil)
    #expect(parse(link("do=copy&key=K-123&file=/a%00b")) == nil)
    #expect(parse(link("do=delete&key=K-123&file=/a")) == nil)  // 不认的动作
    #expect(parse(link("do=open&key=K-123&app=com.evil.app&file=/a")) == nil)  // 不在设置的列表里
    #expect(parse(link("do=open&key=K-123&file=/a")) == nil)  // 没说用哪个 App
    let many = (0...FinderLink.maxFiles).map { "file=/f\($0)" }.joined(separator: "&")
    #expect(parse(link("do=copy&key=K-123&" + many)) == nil)
  }

  /// 吸附到网格并整理（2026-12-18）：只认一个文件夹；by 只认 name / date（不给是按名称）；at 是「x,y」两个整数，别的写法当没给
  @Test func cleanUpLinks() {
    let byName = parse(link("do=cleanup&key=K-123&by=name&at=120,-8&file=/Users/a/Desktop"))
    #expect(
      byName
        == FinderLink(
          action: .cleanUp(byDate: false, at: CGPoint(x: 120, y: -8)),
          files: [URL(filePath: "/Users/a/Desktop")]))
    #expect(byName?.action.item == .cleanUp)
    #expect(
      parse(link("do=cleanup&key=K-123&by=date&file=/a"))?.action
        == .cleanUp(byDate: true, at: nil))
    #expect(parse(link("do=cleanup&key=K-123&file=/a"))?.action == .cleanUp(byDate: false, at: nil))
    for odd in ["1", "1,2,3", "a,b", "1.5,2", ""] {
      #expect(
        parse(link("do=cleanup&key=K-123&at=\(odd)&file=/a"))?.action
          == .cleanUp(byDate: false, at: nil), "\(odd)")
    }
    #expect(parse(link("do=cleanup&key=K-123&by=size&file=/a")) == nil)
    #expect(parse(link("do=cleanup&key=K-123&file=/a&file=/b")) == nil)
    #expect(parse(link("do=cleanup&key=K-123")) == nil)
  }

  /// 新建文件的三种：模板名只能是一个文件名、自带的要在名单里（id）；文件夹只能一个；打开模板文件夹不带文件
  @Test func newFileLinks() {
    let home = [URL(filePath: "/Users/a")]
    #expect(
      parse(link("do=new&key=K-123&template=docx&file=/Users/a"))
        == FinderLink(action: .newFile(template: "docx", mine: false), files: home))
    // 0.9.0 的扩展交的是中文文件名（App 更新后旧扩展的进程还在跑）：照认成 id
    #expect(
      parse(link("do=new&key=K-123&template=Word%20%E6%96%87%E6%A1%A3.docx&file=/Users/a"))
        == FinderLink(action: .newFile(template: "docx", mine: false), files: home))
    // 模板文件夹里的照原名，不换成 id
    #expect(
      parse(link("do=new&key=K-123&template=Markdown.md&mine=1&file=/Users/a"))?.action
        == .newFile(template: "Markdown.md", mine: true))
    #expect(
      parse(link("do=new&key=K-123&template=report.key&mine=1&file=/Users/a"))?.action
        == .newFile(template: "report.key", mine: true))
    #expect(parse(link("do=new&key=K-123&template=evil.sh&file=/Users/a")) == nil)  // 不是自带的
    #expect(parse(link("do=new&key=K-123&template=../x&mine=1&file=/Users/a")) == nil)
    #expect(parse(link("do=new&key=K-123&template=a/b&mine=1&file=/Users/a")) == nil)
    #expect(parse(link("do=new&key=K-123&template=.hidden&mine=1&file=/Users/a")) == nil)
    #expect(parse(link("do=new&key=K-123&template=Markdown.md&file=/a&file=/b")) == nil)
    #expect(parse(link("do=new&key=K-123&template=Markdown.md")) == nil)
    #expect(parse(link("do=suffix&key=K-123&file=/Users/a"))?.action == .customSuffix)
    #expect(parse(link("do=suffix&key=K-123")) == nil)
    #expect(parse(link("do=templates&key=K-123"))?.action == .showTemplates)
    #expect(parse(link("do=templates&key=K-123&file=/a")) == nil)
    #expect(parse(link("do=templates")) == nil)  // 没凭证
  }

  /// 整理文件的几种：常用文件夹只认设置里的；选择文件夹；剪切；粘贴只能一个文件夹；替身
  @Test func fileMoveLinks() {
    let downloads = URL(filePath: "/Users/a/Downloads", directoryHint: .isDirectory)
    let parse = { (query: String) in
      FinderLink.parse(
        self.link(query), scheme: self.scheme, key: self.key, apps: self.apps, folders: [downloads])
    }
    #expect(parse("do=name&key=K-123&file=/a/b.txt")?.action == .copyNames(stem: false))
    #expect(
      parse("do=name&key=K-123&style=stem&file=/a/b.txt")?.action == .copyNames(stem: true))
    #expect(
      parse("do=copy&key=K-123&style=shell&file=/a/b.txt")?.action == .copyPaths(shell: true))
    #expect(parse("do=toomany&key=K-123")?.action == .tooMany)
    #expect(parse("do=toomany&key=K-123&file=/a") == nil)
    #expect(parse("do=stale&key=K-123") == nil)
    #expect(
      parse("do=move&key=K-123&to=/Users/a/Downloads&file=/a/b.txt")?.action
        == .transfer(move: true, to: downloads))
    #expect(
      parse("do=copyto&key=K-123&to=/Users/a/Downloads/&file=/a/b.txt")?.action
        == .transfer(move: false, to: downloads))
    #expect(parse("do=move&key=K-123&to=/etc&file=/a/b.txt") == nil)  // 不是常用文件夹
    #expect(parse("do=move&key=K-123&file=/a/b.txt") == nil)
    #expect(
      parse("do=move&key=K-123&to=choose&file=/a/b.txt")?.action == .transfer(move: true, to: nil))
    #expect(parse("do=cut&key=K-123&file=/a/b.txt")?.action == .cut)
    #expect(parse("do=paste&key=K-123&file=/x")?.action == .paste)
    #expect(parse("do=paste&key=K-123&file=/x&file=/y") == nil)
    #expect(parse("do=alias&key=K-123&file=/a/b.txt")?.action == .aliasToDesktop)
    #expect(parse("do=zip&key=K-123&file=/a/b.txt")?.action == .compress(.zip))
    #expect(parse("do=7z&key=K-123&file=/a/b.txt&file=/a/c")?.action == .compress(.sevenZip))
    #expect(parse("do=tgz&key=K-123&file=/a/b.txt&file=/a/c")?.action == .compress(.tarGz))
    #expect(parse("do=compressmore&key=K-123&file=/a/b.txt")?.action == .compressWithOptions)
    #expect(parse("do=compressmore&key=K-123") == nil)
    #expect(parse("do=ocr&key=K-123&file=/a/b.png")?.action == .copyImageText)
    #expect(parse("do=ocr&key=K-123") == nil)
    // 识别二维码（issue #109）：单独一项，要有文件
    #expect(parse("do=qr&key=K-123&file=/a/b.png&file=/a/c.jpg")?.action == .scanCodes)
    #expect(parse("do=qr&key=K-123&file=/a/b.png")?.action.item == .scanCode)
    #expect(parse("do=qr&key=K-123") == nil)
    // 转文字（插件「转文字」，2026-12-03）：同拷贝图中文字，要有文件
    #expect(parse("do=transcribe&key=K-123&file=/a/b.m4a&file=/a/c.mp4")?.action == .transcribe)
    #expect(parse("do=transcribe&key=K-123&file=/a/b.m4a")?.action.item == .transcribe)
    #expect(parse("do=transcribe&key=K-123") == nil)
    #expect(parse("do=tgz&key=K-123") == nil)
    #expect(parse("do=zip&key=K-123") == nil)
    #expect(parse("do=extract&key=K-123&file=/a/b.zip")?.action == .extract(choose: false))
    // 按住 ⌥ 的「解压到…」：先选放在哪；别的 to 不认（解到哪只能是用户在面板里选的）
    #expect(
      parse("do=extract&key=K-123&to=choose&file=/a/b.zip")?.action == .extract(choose: true))
    #expect(parse("do=extract&key=K-123&to=/tmp&file=/a/b.zip") == nil)
    #expect(parse("do=fixnames&key=K-123&file=/a/b")?.action == .fixNames)
    #expect(parse("do=hiddenfiles&key=K-123&file=/a")?.action == .toggleHiddenFiles)
    #expect(parse("do=hide&key=K-123&on=1&file=/a/b")?.action == .setHidden(true))
    #expect(parse("do=ext&key=K-123&on=0&file=/a/b.txt")?.action == .setExtensionHidden(false))
    #expect(parse("do=hide&key=K-123&on=yes&file=/a/b") == nil)
    #expect(parse("do=hash&key=K-123&algo=md5&file=/a/b")?.action == .copyHash(.md5))
    #expect(parse("do=hash&key=K-123&algo=crc32&file=/a/b") == nil)
    #expect(parse("do=erase&key=K-123&file=/a/b")?.action == .erase)
    // 翻译图中文字、钉到屏幕（12-09 E1 E2）：要有文件，各归一项
    #expect(parse("do=translate&key=K-123&file=/a/b.png")?.action == .translateImageText)
    #expect(parse("do=translate&key=K-123&file=/a/b.png")?.action.item == .translateText)
    #expect(parse("do=translate&key=K-123") == nil)
    #expect(parse("do=pin&key=K-123&file=/a/b.png&file=/a/c.jpg")?.action == .pinImages)
    #expect(parse("do=pin&key=K-123&file=/a/b.png")?.action.item == .pin)
    #expect(parse("do=pin&key=K-123") == nil)
    // 「自定菜单…」：不带文件；带了不认
    #expect(parse("do=settings&key=K-123")?.action == .customize)
    #expect(parse("do=settings&key=K-123")?.action.item == nil)
    #expect(parse("do=settings&key=K-123&file=/a") == nil)
    // 移动到、复制到各归一项（2026-12-09 拆开），在“X”中打开归「在 App 中打开」
    #expect(parse("do=move&key=K-123&to=choose&file=/a/b.txt")?.action.item == .transfer)
    #expect(parse("do=copyto&key=K-123&to=choose&file=/a/b.txt")?.action.item == .copyTo)
    #expect(parse("do=clip&key=K-123&file=/a")?.action == .newFromClipboard)
    #expect(parse("do=clip&key=K-123&file=/a&file=/b") == nil)
    #expect(parse("do=erase&key=K-123&file=/a/b/..") == nil)
    #expect(parse("do=erase&key=K-123&file=/a/./b") == nil)
    #expect(parse("do=copy&key=K-123&file=/a/b..c")?.action == .copyPaths(shell: false))
    #expect(FinderLink.nameText([URL(filePath: "/a/b.txt"), URL(filePath: "/c/d")]) == "b.txt\nd")
    // 不带扩展名：文件夹照原名
    #expect(
      FinderLink.nameText(
        [URL(filePath: "/a/报告.final.pdf"), URL(filePath: "/a/项目 v1.2")], stem: true,
        isDirectory: { $0.lastPathComponent.hasPrefix("项目") }) == "报告.final\n项目 v1.2")
    // 系统不认得的「扩展名」不去掉；App 去掉 .app
    #expect(
      FinderLink.nameText(
        [
          URL(filePath: "/a/报告 v2.0 最终版"), URL(filePath: "/a/Release v1.2"),
          URL(filePath: "/a/Safari.app"),
        ], stem: true) == "报告 v2.0 最终版\nRelease v1.2\nSafari")
    // 终端写法：安全的原样，别的加单引号，里面的单引号转开，几个用空格连
    #expect(
      FinderLink.shellText([
        URL(filePath: "/a/b-c_1.txt"), URL(filePath: "/a/b c"), URL(filePath: "/a/it's"),
        URL(filePath: "/a/中文"),
      ]) == "/a/b-c_1.txt '/a/b c' '/a/it'\\''s' '/a/中文'")
  }

  /// 「移动到 / 复制到」的外接盘（12-09 D1）：to 是插着的外接盘就认（只问那一块），别的不在常用文件夹里的照旧不认
  @Test func externalVolumeTargets() {
    let usb = URL(filePath: "/Volumes/U 盘", directoryHint: .isDirectory)
    let parse = { (query: String) in
      FinderLink.parse(
        self.link(query), scheme: self.scheme, key: self.key, apps: self.apps, folders: [],
        isVolume: { FileMoves.plainPath($0) == FileMoves.plainPath(usb) })
    }
    #expect(
      parse("do=copyto&key=K-123&to=/Volumes/U%20%E7%9B%98&file=/a/b.txt")?.action
        == .transfer(move: false, to: usb))
    #expect(parse("do=move&key=K-123&to=/Volumes/Backup&file=/a/b.txt") == nil)
    // 谁算外接盘：能推出、答得上来是不是内置、本地、写得了、看得见（磁盘映像「是不是内置」是 nil，本机实测）
    let external = { (ejectable: Bool?, builtIn: Bool?, local: Bool?, readOnly: Bool?) in
      FileMoves.isExternalVolume(
        root: false, ejectable: ejectable, builtIn: builtIn, local: local, readOnly: readOnly,
        browsable: true)
    }
    #expect(external(true, false, true, false))  // U 盘、外接硬盘
    #expect(!external(true, nil, true, false))  // 磁盘映像
    #expect(!external(false, true, true, false))  // 启动盘
    #expect(!external(true, false, false, false))  // 网络盘
    #expect(!external(true, false, true, true))  // 只读的
    #expect(
      !FileMoves.isExternalVolume(
        root: false, ejectable: true, builtIn: false, local: true, readOnly: false,
        browsable: false))
    // 从外接盘启动时的「/」：能推出、不是内置，也不算
    #expect(
      !FileMoves.isExternalVolume(
        root: true, ejectable: true, builtIn: false, local: true, readOnly: false,
        browsable: true))
    // to 里有「.」「..」不认（同 file）
    #expect(parse("do=copyto&key=K-123&to=/Volumes/U%20%E7%9B%98/a/..&file=/a/b.txt") == nil)
    // 启动盘的根不是外接盘；不是卷的根也不是
    #expect(!FileMoves.isExternalVolume(URL(filePath: "/")))
    #expect(!FileMoves.isExternalVolume(URL(filePath: "/Users")))
  }

  /// 发送方核对：拿本进程（测试宿主就是 App，本团队签名）的审计令牌，按 App 自己的 id 认得出、按扩展的 id 不认
  @Test func senderSignatureIsChecked() throws {
    var token = audit_token_t()
    var count = mach_msg_type_number_t(
      MemoryLayout<audit_token_t>.size / MemoryLayout<natural_t>.size)
    let status = withUnsafeMutablePointer(to: &token) { pointer in
      pointer.withMemoryRebound(to: integer_t.self, capacity: Int(count)) {
        task_info(mach_task_self_, task_flavor_t(TASK_AUDIT_TOKEN), $0, &count)
      }
    }
    #expect(status == KERN_SUCCESS)
    let data = withUnsafeBytes(of: &token) { Data($0) }
    let id = try #require(Bundle.main.bundleIdentifier)
    #expect(FinderLink.signed(auditToken: data, as: id))
    #expect(!FinderLink.signed(auditToken: data, as: id + ".finder"))
    #expect(!FinderLink.signed(auditToken: Data(repeating: 0, count: 32), as: id))
    #expect(!FinderLink.fromOwnExtension(nil))
  }

  @Test func pathTextIsOnePerLine() {
    #expect(FinderLink.pathText([URL(filePath: "/a b/c"), URL(filePath: "/d")]) == "/a b/c\n/d")
  }

  /// 「拷贝路径」碰到访达替身给原身的（issue #129）：替身的替身一路解到底，原身挪走了也找得到，指着文件夹的结尾不带「/」；
  /// 符号链接照原样；原身没了、替身读不了的还是替身自己的，刘海岛说清楚
  @Test func aliasesGiveOriginalPath() async throws {
    let manager = FileManager.default
    let made = manager.temporaryDirectory.appending(path: "kitty-alias-\(UUID().uuidString)")
    try manager.createDirectory(
      at: made.appending(path: "原件/夹子"), withIntermediateDirectories: true)
    defer { try? manager.removeItem(at: made) }
    let canonical = try made.resourceValues(forKeys: [.canonicalPathKey]).canonicalPath
    let root = URL(filePath: try #require(canonical))
    func at(_ name: String) -> URL { root.appending(path: name, directoryHint: .notDirectory) }
    func alias(_ name: String, to target: String) throws {
      let data = try at(target).bookmarkData(
        options: .suitableForBookmarkFile, includingResourceValuesForKeys: nil, relativeTo: nil)
      try URL.writeBookmarkData(data, to: at(name))
    }
    for name in ["a b.txt", "没了.txt", "挪了.txt"] {
      try Data("x".utf8).write(to: at("原件/" + name))
    }
    try manager.createSymbolicLink(at: at("链接"), withDestinationURL: at("原件/a b.txt"))
    try alias("替身", to: "原件/a b.txt")
    try alias("替身的替身", to: "替身")
    try alias("夹子替身", to: "原件/夹子")
    try alias("断的", to: "原件/没了.txt")
    try manager.removeItem(at: at("原件/没了.txt"))
    try alias("挪走的", to: "原件/挪了.txt")
    try manager.moveItem(at: at("原件/挪了.txt"), to: at("原件/夹子/新名.txt"))
    try alias("读不了的", to: "原件/a b.txt")
    try manager.setAttributes([.posixPermissions: 0], ofItemAtPath: at("读不了的").path)
    func title(_ result: FinderLink.Originals, shell: Bool = false) -> String {
      String(localized: FinderLink.copiedTitle(result, shell: shell))
    }

    let one = await FinderLink.originals([at("替身")])
    #expect(one == .init(files: [at("原件/a b.txt")], found: 1))
    #expect(title(one) == "已拷贝原身的路径")
    #expect(FinderLink.shellText(one.files) == "'\(at("原件/a b.txt").path)'")
    // 几个混着：一个对一个，顺序不变
    let picked = ["链接", "替身的替身", "夹子替身", "原件/夹子", "挪走的"].map(at)
    let mixed = await FinderLink.originals(picked)
    #expect(mixed.found == 3 && mixed.lost.isEmpty)
    #expect(
      FinderLink.pathText(mixed.files)
        == ["链接", "原件/a b.txt", "原件/夹子", "原件/夹子", "原件/夹子/新名.txt"].map { at($0).path }
        .joined(separator: "\n"))
    #expect(title(mixed) == "已拷贝路径，替身换成了原身的")
    // 原身没了：给替身自己的，不当成没授权
    let gone = await FinderLink.originals([at("断的")])
    #expect(gone == .init(files: [at("断的")], lost: [at("断的")]))
    #expect(title(gone, shell: true) == "已拷贝替身自己的路径")
    // 替身读不了（没给文件夹授权也是这样报）
    let denied = await FinderLink.originals([at("读不了的"), at("替身")])
    #expect(denied.files == [at("读不了的"), at("原件/a b.txt")])
    #expect(denied.denied && denied.lost == [at("读不了的")] && denied.found == 1)
    #expect(title(denied) == "已拷贝路径，有的是替身自己的")
    // 没有替身：和原来一样
    let plain = await FinderLink.originals([at("链接"), at("原件/没有这个.txt")])
    #expect(plain == .init(files: [at("链接"), at("原件/没有这个.txt")]))
    #expect(title(plain) == "已拷贝路径" && title(plain, shell: true) == "已拷贝终端写法的路径")
  }

  /// 「在“X”中打开」碰到替身、符号链接（issue #129）：按指着的那个看。脚本不会因为隔了一层就交给终端去跑，
  /// 编辑器打开的是原来的文件夹、文件，不是替身所在的那个。只问系统登记，什么都不打开
  @Test func opensWhatAliasesPointTo() async throws {
    let manager = FileManager.default
    let made = manager.temporaryDirectory.appending(path: "kitty-open-\(UUID().uuidString)")
    try manager.createDirectory(
      at: made.appending(path: "原件/夹子"), withIntermediateDirectories: true)
    defer { try? manager.removeItem(at: made) }
    let root = made.resolvingSymlinksInPath()
    func at(_ name: String) -> URL { root.appending(path: name, directoryHint: .notDirectory) }
    try Data("x".utf8).write(to: at("原件/a.txt"))
    try Data("#!/bin/sh\n".utf8).write(to: at("原件/跑.command"))
    try manager.setAttributes(
      [.posixPermissions: 0o755], ofItemAtPath: at("原件/跑.command").path)
    for name in ["a.txt", "跑.command", "夹子"] {
      let target = at("原件/" + name)
      let data = try target.bookmarkData(
        options: .suitableForBookmarkFile, includingResourceValuesForKeys: nil, relativeTo: nil)
      try URL.writeBookmarkData(data, to: at("替身 " + name))
      try manager.createSymbolicLink(at: at("链接 " + name), withDestinationURL: target)
      try manager.createSymbolicLink(
        at: at("替身的链接 " + name), withDestinationURL: at("替身 " + name))
    }
    let workspace = NSWorkspace.shared
    let terminal = try #require(
      workspace.urlForApplication(withBundleIdentifier: "com.apple.Terminal"))
    let editor = try #require(
      workspace.urlForApplication(withBundleIdentifier: "com.apple.TextEdit"))
    func given(_ name: String, to app: URL) async -> [String] {
      let result = await FinderLink.originals([FinderLink.followingLink(at(name))])
      #expect(result.lost.isEmpty)
      return FinderLink.targets(result.files, app: app).map {
        $0.resolvingSymlinksInPath().path.replacing(root.path + "/", with: "")
      }
    }
    for kind in ["替身 ", "链接 ", "替身的链接 "] {
      #expect(await given(kind + "跑.command", to: terminal) == ["原件"])
      #expect(await given(kind + "a.txt", to: terminal) == ["原件"])
      #expect(await given(kind + "夹子", to: terminal) == ["原件/夹子"])
      #expect(await given(kind + "跑.command", to: editor) == ["原件/跑.command"])
      #expect(await given(kind + "a.txt", to: editor) == ["原件/a.txt"])
      #expect(await given(kind + "夹子", to: editor) == ["原件/夹子"])
    }
    // 不是链接的照原样，不去解它上面几层
    #expect(FinderLink.followingLink(at("原件/a.txt")) == at("原件/a.txt"))
  }

  /// 文件夹原样给；App 认得的文件原样给，认不得的给所在文件夹，同一个文件夹只给一次
  @Test func openTargets() {
    let folder = URL(filePath: "/p/folder")
    let text = URL(filePath: "/p/notes.txt")
    let script = URL(filePath: "/p/run.sh")
    let other = URL(filePath: "/q/x.sh")
    let parent = URL(filePath: "/p")
    let targets = FinderLink.targets(
      [folder, text, script, other, parent], isDirectory: { $0 == folder || $0 == parent },
      opens: { $0 == text }, runs: { _ in false }, appEdits: true)
    // 选中的文件夹和别的文件「所在的文件夹」是同一个时也只给一次
    #expect(targets == [folder, text, parent, URL(filePath: "/q")])
    // 不是编辑器的（终端）只给第一个：选了几十个不弹出一串窗口
    let toTerminal = FinderLink.targets(
      [script, other, folder], isDirectory: { $0 == folder }, opens: { _ in false },
      runs: { _ in false }, appEdits: false)
    #expect(toTerminal == [parent])
  }

  /// 拷贝路径后刘海岛上的小字
  @Test func copiedDetailIsShort() {
    let home = FileManager.default.homeDirectoryForCurrentUser
    #expect(
      FinderLink.copiedDetail([home.appending(path: "Desktop/a b.txt")]) == "~/Desktop/a b.txt")
    #expect(FinderLink.copiedDetail([URL(filePath: "/a"), URL(filePath: "/b")]) == "2 个路径")
  }

  /// 交过去就会被运行的（终端认得 .command、可执行文件）：给终端的是所在文件夹，给编辑器的才是文件本身
  @Test func runnableFilesOnlyGoToEditors() {
    let command = URL(filePath: "/p/build.command")
    let binary = URL(filePath: "/p/tool")
    let text = URL(filePath: "/p/a.txt")
    let runnable: Set<URL> = [command, binary]
    let toTerminal = FinderLink.targets(
      [command, binary], isDirectory: { _ in false }, opens: { _ in true },
      runs: { runnable.contains($0) }, appEdits: false)
    #expect(toTerminal == [URL(filePath: "/p")])
    let toEditor = FinderLink.targets(
      [command, text], isDirectory: { _ in false }, opens: { _ in true },
      runs: { runnable.contains($0) }, appEdits: true)
    #expect(toEditor == [command, text])
    // 哪些算「会被运行」：脚本（.command / .sh 都是）、可执行文件、终端的配置；文本、图片不算
    #expect(FinderLink.runs(UTType(filenameExtension: "command")))
    #expect(FinderLink.runs(UTType(filenameExtension: "sh")))
    #expect(FinderLink.runs(UTType(filenameExtension: "terminal")))
    #expect(FinderLink.runs(.unixExecutable))
    #expect(FinderLink.runs(.aliasFile) && FinderLink.runs(.symbolicLink))
    #expect(!FinderLink.runs(.plainText) && !FinderLink.runs(.png) && !FinderLink.runs(nil))
  }

  /// 每一项放哪：默认值（12-09 A2：常用的、按类型才出的在第一层，终端收进去，默认关的不显示）；关掉不动放哪，再打开回到原来那一层。
  /// 按套件名开的偏好也会读到宿主 App（= Dev 版）自己的域，所以读的每个键都先明写
  @Test func placementDefaultsAndStorage() throws {
    let suite = TestDefaults.name("FinderLinkTests")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    #expect(
      Set(FinderMenuItem.allCases.filter(\.defaultTop)) == [
        .newFile, .copyPath, .copyText, .transfer, .compress, .extract, .fixNames, .transcribe,
      ])
    #expect(!FinderMenuItem.openWith.defaultTop && FinderMenuItem.openWith.defaultOn)
    #expect(!FinderMenuItem.copyTo.defaultTop && FinderMenuItem.copyTo.defaultOn)
    let item = FinderMenuItem.copyPath
    defaults.set(true, forKey: item.topKey)
    defaults.set(false, forKey: item.prefsKey)
    #expect(item.placement(defaults) == .off)
    defaults.set(true, forKey: item.prefsKey)
    #expect(item.placement(defaults) == .top)
    defaults.set(false, forKey: item.topKey)
    #expect(item.placement(defaults) == .group)
    // 两个键都注册了默认值（跟着导出、同步）
    for item in FinderMenuItem.allCases {
      #expect(Prefs.defaults[item.prefsKey] as? Bool == item.defaultOn)
      #expect(Prefs.defaults[item.topKey] as? Bool == item.defaultTop)
    }
  }

  /// 设置页预览的排法（同扩展的 build）：默认第一层是拷贝路径、移动到、压缩为，按类型才出的排最前；终端收进去；
  /// 压缩包不出「压缩为」；全收进去时第一层什么都没有；关掉的不出
  @Test func previewLayoutFollowsPlacement() {
    let defaults = { (item: FinderMenuItem) -> FinderMenuItem.Placement in
      item.defaultOn ? (item.defaultTop ? .top : .group) : .off
    }
    let items = { (entries: [FinderMenuItem.Entry]) in entries.map(\.item) }
    let image = FinderMenuItem.layout(.image, apps: 1, placement: defaults)
    #expect(
      items(image.group) == [
        .newBeside, .copyName, .translateText, .pin, .copyTo, .cut, .openWith,
      ])
    let file = FinderMenuItem.layout(.file, apps: 1, placement: defaults)
    #expect(items(file.top) == [.copyPath, .transfer, .compress])
    #expect(items(file.group) == [.newBeside, .copyName, .copyTo, .cut, .openWith])
    // 自己的脚本（issue #126）：列得出几个就几项，跟在「在“X”中打开」后面
    let scripted = FinderMenuItem.layout(.file, apps: 1, scripts: [0, 2], placement: defaults)
    #expect(scripted.group.map(\.id).suffix(3) == ["OpenWith.0", "Scripts.0", "Scripts.2"])
    #expect(
      items(FinderMenuItem.layout(.image, apps: 1, placement: defaults).top) == [
        .copyText, .copyPath, .transfer, .compress,
      ])
    let archive = FinderMenuItem.layout(.archive, apps: 0, placement: defaults)
    #expect(items(archive.top) == [.extract, .copyPath, .transfer])
    #expect(!items(archive.top + archive.group).contains(.compress))
    let blank = FinderMenuItem.layout(.blank, apps: 2, placement: defaults)
    #expect(items(blank.top) == [.newFile, .copyPath])
    #expect(blank.group.map(\.id) == ["OpenWith.0", "OpenWith.1", "CleanUp.0"])
    // 识别二维码（issue #109）：默认不出；放第一层时跟在拷贝图中文字后面，别的右键里没有
    #expect(!FinderMenuItem.scanCode.defaultOn && !FinderMenuItem.scanCode.defaultTop)
    let scan = { (item: FinderMenuItem) -> FinderMenuItem.Placement in
      item == .scanCode ? .top : defaults(item)
    }
    #expect(
      items(FinderMenuItem.layout(.image, apps: 1, placement: scan).top) == [
        .copyText, .scanCode, .copyPath, .transfer, .compress,
      ])
    #expect(!items(FinderMenuItem.layout(.file, apps: 1, placement: scan).top).contains(.scanCode))
    // 全收进去
    let grouped = FinderMenuItem.layout(.file, apps: 1) { $0.defaultOn ? .group : .off }
    #expect(grouped.top.isEmpty)
    #expect(
      items(grouped.group) == [
        .newBeside, .copyPath, .copyName, .transfer, .copyTo, .cut, .compress, .openWith,
      ])
    // 默认关的打开、放第一层：排在按类型的后面、照菜单里的顺序
    let erase = FinderMenuItem.layout(.archive, apps: 0) { $0 == .erase ? .top : defaults($0) }
    #expect(items(erase.top) == [.extract, .copyPath, .transfer, .erase])
    // 出不出、不出时写什么：和预览一个口径
    #expect(FinderMenuItem.extract.absence(in: .archive) == nil)
    #expect(FinderMenuItem.compress.absence(in: .archive) != nil)
    #expect(FinderMenuItem.copyText.absence(in: .file) != nil)
    #expect(FinderMenuItem.cut.absence(in: .blank) != nil)
    #expect(FinderMenuItem.openWith.absence(in: .blank) == nil)
    for target in FinderMenuItem.Target.allCases {
      let shown = Set(items(FinderMenuItem.layout(target, apps: 1, scripts: [0]) { _ in .top }.top))
      for item in FinderMenuItem.allCases {
        #expect(shown.contains(item) == item.appears(in: target), "\(item) \(target)")
      }
    }
    // 隐藏两项（隐藏、隐藏扩展名）
    let hide = FinderMenuItem.layout(.file, apps: 0) { $0 == .hide ? .group : .off }
    #expect(hide.group.map(\.id) == ["Hide.0", "Hide.1"])
  }

  /// 旧版本的写法换成新的：「全部收进子菜单」开着、放哪一项都没存过 → 每项收进去（旧键留着）；「移动到」关着、「复制到」没存过 →
  /// 复制到也关。新的写法（复制到明写着、调过放哪）不动；跑两遍一样
  @Test func legacyMenuSettingsMigrate() throws {
    let suite = TestDefaults.name("FinderLinkTests")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    let stored = { defaults.persistentDomain(forName: suite) ?? [:] }
    let migrate = { FinderMenuItem.migrateLegacy(defaults, domain: stored()) }
    defaults.set(true, forKey: Prefs.finderMenuGrouped)
    defaults.set(false, forKey: FinderMenuItem.transfer.prefsKey)
    migrate()
    // 旧键留着（退回旧版本、和旧版本同步时照旧收着）
    #expect(stored()[Prefs.finderMenuGrouped] as? Bool == true)
    for item in FinderMenuItem.allCases { #expect(stored()[item.topKey] as? Bool == false) }
    #expect(stored()[FinderMenuItem.copyTo.prefsKey] as? Bool == false)
    // 迁移过之后挪出来的不会被下一次启动收回去
    defaults.set(true, forKey: FinderMenuItem.copyPath.topKey)
    migrate()
    #expect(stored()[FinderMenuItem.copyPath.topKey] as? Bool == true)
    // 调过放哪的，同步来一个旧版本写的「收进子菜单」也不冲掉
    defaults.removePersistentDomain(forName: suite)
    defaults.set(true, forKey: FinderMenuItem.copyName.topKey)
    defaults.set(true, forKey: Prefs.finderMenuGrouped)
    migrate()
    #expect(stored()[FinderMenuItem.copyName.topKey] as? Bool == true)
    #expect(stored()[FinderMenuItem.copyPath.topKey] == nil)
    // 新的写法：移动到关着、复制到明写开着，不动；没开过「收进子菜单」的不碰放哪
    defaults.removePersistentDomain(forName: suite)
    defaults.set(false, forKey: FinderMenuItem.transfer.prefsKey)
    defaults.set(true, forKey: FinderMenuItem.copyTo.prefsKey)
    migrate()
    #expect(stored()[FinderMenuItem.copyTo.prefsKey] as? Bool == true)
    #expect(stored()[FinderMenuItem.newFile.topKey] == nil)
  }

  /// 凭证只在没有时生成，生成后不再变
  @Test func keyIsMadeOnce() throws {
    let suite = TestDefaults.name("FinderLinkTests")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    FinderLink.ensureKey(defaults)
    let first = try #require(defaults.string(forKey: Prefs.finderMenuKey))
    #expect(!first.isEmpty)
    FinderLink.ensureKey(defaults)
    #expect(defaults.string(forKey: Prefs.finderMenuKey) == first)
  }

  /// 扩展里抄的键名和默认值（FinderMenu 读 App 的偏好）：这边改了那边要跟着改。凭证不注册默认值（这台电脑自己的，不导出）
  @Test func extensionKeysStayInStep() {
    #expect(Feature.finderMenu.prefsKey == "feature.finderMenu")
    #expect(!Feature.finderMenu.defaultOn)
    #expect(Prefs.finderMenuKey == "finderMenuKey")
    #expect(Prefs.finderOpenWithApps == "finderOpenWithApps")
    #expect(Prefs.finderOpenWithDefault == ["com.apple.Terminal"])
    #expect(Prefs.defaults[Prefs.finderMenuKey] == nil)
    #expect(Prefs.defaults[Prefs.finderOpenWithApps] as? [String] == ["com.apple.Terminal"])
    #expect(SettingsSync.localKeys.contains(Feature.finderMenu.prefsKey))
    // 菜单里带不带图标（issue #85）：默认带，跟着导出和同步
    #expect(Prefs.finderMenuIcons == "finderMenuIcons")
    #expect(Prefs.defaults[Prefs.finderMenuIcons] as? Bool == true)
    #expect(!SettingsSync.localKeys.contains(Prefs.finderMenuIcons))
  }

  /// 「在“X”中打开」的预设（2026-12-17 全局优化 C5 核对）：系统「终端」、iTerm2、Warp、Ghostty、VS Code、Cursor 都在
  /// 设置里「添加」时先列出来的那张表里（装了的才列），没存过时只有系统「终端」
  @Test func openWithPresetsCoverCommonTools() {
    let wanted = [
      "com.apple.Terminal", "com.googlecode.iterm2", "dev.warp.Warp-Stable",
      "com.mitchellh.ghostty",
      "com.microsoft.VSCode", "com.todesktop.230313mzl4w4u92",
    ]
    #expect(wanted.allSatisfy(FinderLink.knownTools.contains))
    #expect(Prefs.finderOpenWithDefault == ["com.apple.Terminal"])
  }

  /// 访达扩展只读 App 的偏好、自己一个都不存（C7 ④：别家的访达扩展把设置存在扩展那边，macOS 27 上重启后丢）：
  /// 权利里只有只读的共享偏好例外、没有 App Group；扩展源码里没有写偏好的调用。设置都在 App 自己的偏好文件里
  @Test func extensionNeverWritesPreferences() throws {
    let macos = URL(fileURLWithPath: #filePath).deletingLastPathComponent()
      .deletingLastPathComponent()
    let source = try String(
      contentsOf: macos.appending(path: "KittyToolsFinder/FinderMenu.swift"), encoding: .utf8)
    for write in [".set(", "setValue(", "removeObject(", "UserDefaults.standard", "synchronize()"] {
      #expect(!source.contains(write), "\(write)")
    }
    let entitlements = try String(
      contentsOf: macos.appending(path: "Config/Finder.entitlements"), encoding: .utf8)
    #expect(entitlements.contains("temporary-exception.shared-preference.read-only"))
    #expect(!entitlements.contains("read-write") && !entitlements.contains("application-groups"))
  }

  /// 扩展的菜单图标：icons/finder/ 的源和扩展资源目录里生成的对得上，扩展里用到的名字都有
  @Test func extensionIconsAreGenerated() throws {
    let macos = URL(fileURLWithPath: #filePath).deletingLastPathComponent()
      .deletingLastPathComponent()
    let names = { (folder: URL, suffix: String) in
      Set(
        try FileManager.default.contentsOfDirectory(atPath: folder.path(percentEncoded: false))
          .filter { $0.hasSuffix(suffix) }.map { String($0.dropLast(suffix.count)) })
    }
    let sources = try names(
      macos.deletingLastPathComponent().appending(path: "icons/finder"), ".svg")
    let assets = try names(
      macos.appending(path: "KittyToolsFinder/Assets.xcassets/FinderIcons"), ".symbolset")
    #expect(sources == ["kitty.finder.copy.path", "kitty.finder.new.file"])
    #expect(sources == assets)
    // App 里也有同一份（设置页的菜单预览画同样的图标，build-icons.swift finder 两边一起出）
    for name in sources {
      let file = "\(name).symbolset/\(name).svg"
      let finder = try Data(
        contentsOf: macos.appending(path: "KittyToolsFinder/Assets.xcassets/FinderIcons/\(file)"))
      let app = try Data(
        contentsOf: macos.appending(
          path: "KittyTools/Resources/Assets.xcassets/FinderIcons/\(file)"))
      #expect(finder == app, "\(name)")
    }
    let source = try String(
      contentsOf: macos.appending(path: "KittyToolsFinder/FinderMenu.swift"), encoding: .utf8)
    for name in sources { #expect(source.contains("\"\(name)\""), "\(name)") }
  }

  /// 扩展看着每个卷的根，访达在侧边栏里画的是所属 App 的图标：Info.plist 里的外接盘符号不能丢（测试宿主就是 App），
  /// App 自己的图标照旧
  @Test func sidebarVolumesDrawDriveSymbol() throws {
    let info = try #require(Bundle.main.infoDictionary)
    let icons = info["CFBundleIcons"] as? [String: Any]
    let primary = icons?["CFBundlePrimaryIcon"] as? [String: Any]
    #expect(primary?["CFBundleSymbolName"] as? String == "externaldrive")
    #expect(info["CFBundleIconName"] as? String == "AppIcon")
  }

  /// 扩展那边抄的字面量（键名、默认 App、网址的写法）真的在它的源码里：扩展没有单测，读源文件比对
  @Test func extensionSourceUsesTheSameNames() throws {
    let root = URL(fileURLWithPath: #filePath).deletingLastPathComponent()
      .deletingLastPathComponent()
    let source = try String(
      contentsOf: root.appending(path: "KittyToolsFinder/FinderMenu.swift"), encoding: .utf8)
    let names = [
      Feature.finderMenu.prefsKey, Prefs.finderMenuKey, Prefs.finderOpenWithApps,
      Prefs.finderTransferFolders, Prefs.finderCutCount, Prefs.finderCutChange,
      Prefs.finderRecentFolders,
    ]
    let words = [
      "do", "key", "app", "file", "copy", "open", "new", "template", "mine", "suffix", "name",
      "move",
      "copyto", "to", "choose", "cut", "paste", "alias", "zip", "7z", "tgz", "compressmore", "ocr",
      "qr",
      "transcribe",
      "extract",
      "finder", "auto", "items", "folder",
      "fixnames",
      "hiddenfiles", "hide", "ext", "on", "hash", "algo", "erase", "style", "shell", "stem",
      "toomany", "stale", "clip", "settings", "translate", "pin", "cleanup", "by", "date", "at",
      "feature.translate",
      "feature.screenshot",
    ]
    let literals =
      names + Prefs.finderOpenWithDefault + Prefs.finderTransferDefault + NewFile.builtIn
      + [FinderLink.host, "templates"] + words
    #expect(source.contains("/\(NewFile.folderName)\""))
    // 菜单上的字都走 text（跟 App 里选的语言）：直接取的只有 text 自己那一处
    #expect(source.components(separatedBy: "String(localized:").count == 2)
    for literal in literals {
      #expect(source.contains("\"\(literal)\""), "\(literal)")
    }
    // 每一项的两个键和默认值（扩展读不到注册的默认值，自己抄了一份）：显示不显示、放不放第一层，写在同一处。
    // 先把空白归一：长的那几行会被 swift-format 折开
    let flat = source.replacing(/\(\s+/, with: "(").replacing(/\s+/, with: " ")
    for item in FinderMenuItem.allCases {
      #expect(
        flat.contains(
          "slot(\"\(item.prefsKey)\", default: \(item.defaultOn), \"\(item.topKey)\", default: \(item.defaultTop))"
        ), "\(item)")
    }
    #expect(source.contains("maxFiles = \(FinderLink.maxFiles)"))
    // 菜单里带不带图标：扩展读同一个键、没存过当带（同 Prefs.defaults）
    #expect(flat.contains("shows(\"\(Prefs.finderMenuIcons)\", default: true)"))
    // 设置页预览画的符号和扩展里的是同一个（FinderMenuItem.Entry.symbol；「在“X”中打开」用 App 的图标）
    for item in FinderMenuItem.allCases where item != .openWith {
      for index in item == .hide ? [0, 1] : [0] {
        let symbol = FinderMenuItem.Entry(item: item, index: index).symbol
        #expect(source.contains("\"\(symbol)\""), "\(item) \(symbol)")
        // 中文系统上不换成字（textformat 会画成「格式」两个字）；自画的符号不是系统的，跳过
        if !symbol.hasPrefix("kitty.") {
          #expect(
            try AnnotationToolTests.symbolPNG(symbol, "en")
              == AnnotationToolTests.symbolPNG(symbol, "zh-Hans"), "\(item) \(symbol)")
        }
      }
    }
    // 外接盘的判断和 App 的 FileMoves.isExternalVolume 是同一组条件
    for condition in [
      "volumeIsRootFileSystem != true", "volumeIsEjectable == true", "volumeIsInternal != nil",
      "volumeIsLocal == true", "volumeIsReadOnly != true", "volumeIsBrowsable == true",
    ] {
      #expect(flat.contains(condition), "\(condition)")
    }
    #expect(Feature.translate.prefsKey == "feature.translate" && Feature.translate.defaultOn)
    #expect(Feature.screenshot.prefsKey == "feature.screenshot" && Feature.screenshot.defaultOn)
    // 旧的「全部收进子菜单」扩展不再读（App 启动时换成每一项收进去，FinderMenuItem.migrateLegacy）
    #expect(!source.contains("\"\(Prefs.finderMenuGrouped)\""))
    // 哈希的几种（扩展里按序号对应）
    let hashes = FileHash.Kind.allCases.map { "(\"\($0.rawValue)\", \"\($0.title)\")" }
    #expect(source.contains("[" + hashes.joined(separator: ", ") + "]"))
    // 解压认的扩展名
    let start = try #require(source.range(of: "archiveSuffixes = ["))
    let end = try #require(source[start.upperBound...].range(of: "]"))
    let listed = source[start.upperBound..<end.lowerBound].matches(of: /"([^"]+)"/).map {
      String($0.output.1)
    }
    #expect(listed == Archives.suffixes)
    // 乱码判断、右键脚本什么时候出：两份逐字一样
    for (name, file) in [("NameRepair", "NameRepair"), ("ScriptScope", "FinderScripts")] {
      let app = try String(
        contentsOf: root.appending(path: "KittyTools/FinderMenu/\(file).swift"), encoding: .utf8)
      let block = { (text: String) -> Substring? in
        guard let start = text.firstRange(of: "// BEGIN \(name)"),
          let from = text[start.upperBound...].firstIndex(of: "\n"),
          let end = text.range(of: "// END \(name)")
        else { return nil }
        return text[from..<end.upperBound]
      }
      #expect(block(app) != nil)
      #expect(block(app) == block(source), "\(name)")
    }
    // 右键脚本的名单、两个开关的键名
    for key in [Prefs.finderScripts, Prefs.launcherScripts, Feature.launcher.prefsKey] {
      #expect(source.contains("\"\(key)\""), "\(key)")
    }
  }

  /// 设置页那一行的三种样子（issue #54）：系统里打开着、访达也开着，扩展却没在跑 = 被拦下了；访达没开着看不出来，当没事
  @Test func extensionStalledOnlyWhenFinderRunsWithoutIt() {
    #expect(
      FinderMenuTab.extensionState(elected: false, finderRunning: true, extensionRunning: false)
        == .off)
    #expect(
      FinderMenuTab.extensionState(elected: true, finderRunning: true, extensionRunning: true)
        == .on)
    #expect(
      FinderMenuTab.extensionState(elected: true, finderRunning: true, extensionRunning: false)
        == .stalled)
    #expect(
      FinderMenuTab.extensionState(elected: true, finderRunning: false, extensionRunning: false)
        == .on)
    #expect(FinderMenuTab.extensionID.hasSuffix(".finder"))
    #expect(FinderMenuTab.extensionPath.hasSuffix("/PlugIns/KittyToolsFinder.appex"))
  }
}
