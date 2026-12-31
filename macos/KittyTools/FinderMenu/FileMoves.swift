// 访达右键整理文件（2026-11-08 右键扩充第 1 批，拍板 C1 C2 C3）：移动到 / 复制到（常用文件夹 + 选择文件夹…）、剪切 / 粘贴、
// 发送替身到桌面。对标几家成熟产品的通行做法，另外守住「不丢用户的东西」（2026-11-08 独立评审后重写）：
// - 不覆盖：叫什么在真正动手时才算（前一批做完之后），重名加「 2」（不分大小写）；落到正式名字那一步用
//   renamex_np(RENAME_EXCL)——「目标已存在就报错」和改名是同一步，算完到落下之间别人占了这个名字也盖不掉，再让一个名字
//   （FileManager.moveItem 是先看再改、跨卷时还会在主线程上偷偷整份拷贝，第三轮评审实测）。
// - 同一个卷上移动 = 直接改名（原子的）。跨卷移动、复制 = 先用 ditto 拷到目标文件夹里一个隐藏的临时名，拷完改成正式名字，
//   移动的这时才删原件。「停止」只停拷贝那一步（ditto 是单个进程，停得住），停了、失败了只删临时名——原件、别人的文件都不碰。
//   （不用 mv：它跨卷搬文件夹时另起 cp、rm 两个子进程，停不住，停在 rm 那一步原件和新的都会没，评审 H1。）
// - 符号链接复制的是链接本身（ditto 会顺着链接整棵拷过去）；不许挪进自己里面（解开替身、不分大小写比）；移动时本来就在那里的跳过。
// - 拷之前看一遍（preflight，另起 find）：里面有命名管道、套接字的不拷（ditto 碰到管道一直卡着、把整条队堵死）；从分大小写的盘
//   拷到不分的盘时，同一层只差大小写的两个只能留一个，不拷（ditto 会悄悄盖掉一个、还报成功）。跨卷移动拷完再数一遍，
//   少了就不删原件；原件没删掉（只读的盘、上了锁）照实说。ACL 不跟着拷（--noacl：文稿、桌面这些文件夹带「不许删」的 ACL，
//   拷过去后临时名改不了名、也删不掉）；上了锁的先解锁、落下后再锁上。都是第三轮评审实测出来的。
// - 超过 1 秒才在刘海岛上挂「正在…」带「停止」（每一批停自己），做完说一声、带「在访达中显示」和「撤销」（2026-11-17 拍板 B4；
//   访达的 ⌘Z 撤不回我们做的，同访达自己的撤销：移动的挪回原处、用原来的名字，原处已经有同名的、挪过去的已经不在了的不动、照实说；
//   复制的把复制出来的移到废纸篓，能放回）。撤销的移动排进同一条队、同样能停，走的还是 move（不覆盖、跨卷先拷完再删）。
// - 剪切：清单只在内存里（偏好里只给扩展留「几项 + 剪贴板 changeCount」，别的程序改偏好也塞不进要搬的东西；App 启动时清掉），
//   同时像 ⌘C 一样把文件放进剪贴板（访达里按 ⌥⌘V 也能移过去）；剪贴板换过了剪切就作废（同 Windows）。访达里的 ⌘X / ⌘V
//   （FinderKeys，issue #33）走同一个剪切：⌘X 交到 cut，⌘V 交给访达自己的 ⌥⌘V，剪切 / 忘掉时顺手设它看的 armed。
// - 替身：bookmarkData(.suitableForBookmarkFile) + writeBookmarkData，和访达 ⌥⌘ 拖出来的一样，原件挪了也打得开。
// ponytail: 查重名、比卷、改名都在主线程上（快，但目标在卡住的网络盘上会跟着卡）；真遇到再挪到主线程外。
// ponytail: preflight 把 find 列出的路径读进主线程按层比（十万个文件约几十毫秒）；更大的再挪出去。

import AppKit

@MainActor enum FileMoves {
  /// 两个文件名在不分大小写的盘上算不算同一个，按它比（Swift 的字符串比较本来就不分合成形式）：APFS 按完整的大小写折叠
  /// 比，`Straße` 和 `STRASSE`、`µs` 和 `μs`、`ﬁle` 和 `file` 都是同一个名字，`lowercased()` 认不出（对标排查 notes-windows-A2）
  nonisolated static func nameKey(_ name: String) -> String {
    name.folding(options: .caseInsensitive, locale: nil)
  }

  /// 比路径用的写法：标准化、去掉结尾的「/」（文件夹的 URL 带不带它都是同一个）
  nonisolated static func plainPath(_ url: URL) -> String {
    var path = url.standardizedFileURL.path(percentEncoded: false)
    while path.count > 1, path.hasSuffix("/") { path.removeLast() }
    return path
  }

  /// 「~」「~/…」展开成主目录下的（扩展那边同样只认这两种写法）
  nonisolated static func expand(_ path: String, home: String = NSHomeDirectory()) -> String {
    path == "~" || path.hasPrefix("~/") ? home + path.dropFirst() : path
  }

  /// 这个位置上有没有东西（按替身本身看：断了的替身也算占着）
  nonisolated static func occupied(_ url: URL) -> Bool {
    (try? FileManager.default.attributesOfItem(atPath: url.path(percentEncoded: false))) != nil
  }

  /// 能不能把 file 搬进 folder：不能是它自己或它下面（解开替身、不分大小写比：APFS 默认不分大小写）；移动时本来就在 folder
  /// 里的不搬（复制照样复制一份「 2」，同访达在原地复制）
  nonisolated static func movable(_ file: URL, into folder: URL, move: Bool) -> Bool {
    let source = plainPath(file.resolvingSymlinksInPath()).lowercased()
    let destination = plainPath(folder.resolvingSymlinksInPath()).lowercased()
    // 根目录「/」的下层也是「/」开头（不能拿「//」比，评审）
    if destination == source || destination.hasPrefix(source == "/" ? "/" : source + "/") {
      return false
    }
    let parent = plainPath(file.deletingLastPathComponent().resolvingSymlinksInPath()).lowercased()
    return !move || parent != destination
  }

  /// 在 folder 里给 name 找一个没人用的名字（这一批前面占了的也算，不分大小写）
  nonisolated static func freeName(_ name: String, in folder: URL, used: Set<String>) -> String {
    NewFile.freeName(name) { candidate in
      used.contains(candidate.lowercased()) || occupied(folder.appending(path: candidate))
    }
  }

  /// 两个位置在不在同一个卷上
  nonisolated static func sameVolume(_ a: URL, _ b: URL) -> Bool {
    let volume = { (url: URL) in
      (try? url.resourceValues(forKeys: [.volumeIdentifierKey]))?.volumeIdentifier as? NSObject
    }
    guard let first = volume(a), let second = volume(b) else { return false }
    return first == second
  }

  /// 改名落到 target：目标已存在就报错（不覆盖）；撞上了在同一个文件夹里换一个没人用的名字再试一次。返回落下的位置
  /// （压缩、解压、修复乱码文件名也用它）
  nonisolated static func land(_ item: URL, at target: URL) -> URL? {
    landing(item, at: target).url
  }

  /// 同 land，另外给出失败的原因（errno：EXDEV 是不在同一个卷上，调用方改走拷贝）
  nonisolated static func landing(_ item: URL, at target: URL) -> (url: URL?, error: Int32) {
    var error = rename(item, to: target)
    if error == 0 { return (target, 0) }
    guard error == EEXIST || error == ENOTEMPTY else { return (nil, error) }
    let folder = target.deletingLastPathComponent()
    let other = folder.appending(path: freeName(target.lastPathComponent, in: folder, used: []))
    error = rename(item, to: other)
    return error == 0 ? (other, 0) : (nil, error)
  }

  /// renamex_np(RENAME_EXCL)：成了是 0，不然是 errno。exFAT 这类盘不支持 RENAME_EXCL（报 ENOTSUP，评审在 exFAT 映像上
  /// 实测；网络盘、第三方文件系统多半一样）：退回「先看在不在、再普通改名」。
  /// ponytail: 退回的那条路看完到改名之间有极短的空当，别人恰好落下同名的会被盖掉；这些盘上没有别的原子做法
  nonisolated static func rename(_ from: URL, to: URL) -> Int32 {
    let name = nameOnDisk(from)
    return from.withUnsafeFileSystemRepresentation { source in
      to.withUnsafeFileSystemRepresentation { destination in
        guard let source, let destination else { return EINVAL }
        if renamex_np(source, destination, UInt32(RENAME_EXCL)) == 0 {
          recompose(plainPath(to), like: name)
          return 0
        }
        let error = errno
        guard error == ENOTSUP || error == EINVAL else { return error }
        if occupied(to) { return EEXIST }
        return Darwin.rename(source, destination) == 0 ? 0 : errno
      }
    }
  }

  // MARK: 名字的写法（对标排查 plugins-A4）

  /// 盘上记着的名字，一个字节不差。别从 URL 的路径取：URL 一律把「é」「が」「한」拆成几个字符（27.3 实测）
  nonisolated static func nameOnDisk(_ url: URL) -> String? {
    try? URL(filePath: plainPath(url)).resourceValues(forKeys: [.nameKey]).name
  }

  /// 是「合起来」的写法，而且拆得开（纯中文、纯英文的名字没有两种写法，不算）
  nonisolated static func isComposed(_ name: String) -> Bool {
    name.utf8.elementsEqual(name.precomposedStringWithCanonicalMapping.utf8)
      && !name.utf8.elementsEqual(name.decomposedStringWithCanonicalMapping.utf8)
  }

  /// 落下来的名字合回去：改名、拷贝的目标都是 URL 给的路径，系统把韩文、日文浊音、法文德文的字母拆开了，本机看着一样，发给
  /// Windows、放进 git 就散架。name 是它原来在盘上的名字，本来就合着的才改（nil：不看）。用字符串路径直接改，不覆盖：普通
  /// APFS 上一步就成；分大小写的 APFS 报「已存在」，经一个临时名改两步（不记账：中间断电只留下一个改了名的，不能让下次启动删掉）。
  /// HFS+、exFAT 上名字永远是拆开的，改了没变化也没坏处
  nonisolated static func recompose(_ path: String, like name: String? = nil) {
    guard name.map(isComposed) ?? true else { return }
    let folder = (path as NSString).deletingLastPathComponent
    let target =
      (folder as NSString).appendingPathComponent(
        (path as NSString).lastPathComponent.precomposedStringWithCanonicalMapping)
    let move = { (from: String, to: String) in renamex_np(from, to, UInt32(RENAME_EXCL)) }
    guard move(path, target) != 0, errno == EEXIST else { return }
    let temporary = (folder as NSString).appendingPathComponent(".kitty-\(UUID().uuidString)")
    if move(path, temporary) == 0, move(temporary, target) != 0 { _ = move(temporary, path) }
  }

  // MARK: 临时名

  /// 记临时名的偏好（Prefs.finderTemporaries，这台电脑自己的、不注册默认值；App 启动时接上，单测里是 nil、不写偏好）
  static var ledger: UserDefaults?

  /// 在 folder 里要一个隐藏的临时名（不带原名：名字长的再加一截会超过 255 字节），记进偏好：App 退出、崩溃、更新重启时，
  /// 子进程（ditto、tar）不跟着走、会把它写完，可再没人把它改成正式名字，下次启动删掉（cleanLeftovers）
  static func temporary(in folder: URL) -> URL {
    let url = folder.appending(path: ".kitty-\(UUID().uuidString)")
    note(url, using: true)
    return url
  }

  /// 临时名用完了（落成了正式名字，或者删掉了）
  static func release(_ url: URL) { note(url, using: false) }

  private static func note(_ url: URL, using: Bool) {
    guard let ledger else { return }
    let path = plainPath(url)
    var list = (ledger.stringArray(forKey: Prefs.finderTemporaries) ?? []).filter { $0 != path }
    if using { list.append(path) }
    if list.isEmpty {
      ledger.removeObject(forKey: Prefs.finderTemporaries)
    } else {
      ledger.set(list, forKey: Prefs.finderTemporaries)
    }
  }

  /// 是不是自己的临时名：「.kitty-<UUID>」（偏好别的程序也写得进，启动时只删这种名字的）
  nonisolated static func isTemporary(_ url: URL) -> Bool {
    let name = url.lastPathComponent
    return name.hasPrefix(".kitty-") && UUID(uuidString: String(name.dropFirst(7))) != nil
  }

  /// 扔掉一个临时名：符号链接只删链接本身；别的先把锁、ACL、权限都放开（上了锁的文件、带「不许删」ACL 的文件夹、
  /// 包里解出来的 000 的文件夹，rm 都删不掉，评审实测）。真删掉了才销账，删不掉的留着下次启动再试
  static func discard(_ url: URL) async {
    let path = plainPath(url)
    if (try? url.resourceValues(forKeys: [.isSymbolicLinkKey]))?.isSymbolicLink == true {
      try? FileManager.default.removeItem(at: url)
    } else {
      _ = try? await Subprocess.run("/usr/bin/chflags", ["-R", "nouchg,nouappnd", path])
      _ = try? await Subprocess.run("/bin/chmod", ["-R", "-N", path])
      _ = try? await Subprocess.run("/bin/chmod", ["-R", "u+rwx", path])
      await remove(url)
    }
    if !occupied(url) { release(url) }
  }

  /// 启动时：上次没收尾的临时名删掉。等半分钟再动：更新重启、退出后马上重开时，上一次的 ditto / tar 可能还在往里写，
  /// 一起删会删不干净。所在的文件夹不在（盘没接上）的留着账，下次再看
  static func cleanLeftovers(after delay: Duration = .seconds(30)) {
    // 解 ISO、DMG 时退出了（或者被停时挂载在后台才做完）：映像还挂在临时目录里，先卸掉（只认本 App 的挂载点名字）。
    // 临时目录里真有本 App 的挂载点文件夹（正常解完会删掉）才问系统挂着什么（第七轮体检 H2：原来每次启动都起一次 hdiutil info）；
    // 卸完把空了的文件夹删掉（rmdir：还挂着的不空、删不掉），下次启动不再问
    if ledger != nil {
      Task {
        try? await Task.sleep(for: delay)
        let leftovers = Archives.leftoverMounts()
        guard !leftovers.isEmpty else { return }
        await Archives.detachMounts(under: Archives.mountPrefix)
        for folder in leftovers where !Archives.activeMounts.contains(folder.lastPathComponent) {
          rmdir(folder.path(percentEncoded: false))
        }
      }
    }
    guard let list = ledger?.stringArray(forKey: Prefs.finderTemporaries) else { return }
    Task {
      try? await Task.sleep(for: delay)
      for path in list {
        let url = URL(filePath: path)
        if !isTemporary(url) {
          release(url)
        } else if occupied(url) {
          // 做 DMG 时退出了：映像可能还挂在这个临时文件夹里，先卸掉再删（Archives.detachImages）
          await Archives.detachImages(containing: "/" + url.lastPathComponent + "/")
          await discard(url)
        } else if occupied(url.deletingLastPathComponent()) {
          release(url)
        }
      }
    }
  }

  /// 搬一样的结果
  struct Moved {
    var url: URL?
    /// 拷不了的原因（给人看）
    var problem: String?
    /// 跨卷移动：新的落下了，原件没删掉（或只删了一部分）
    var keptOriginal = false
  }

  /// 搬一样：失败 / 被停时 url 是 nil（原件、别人的文件不动，只清掉自己的临时名）
  static func move(
    _ file: URL, into folder: URL, named name: String, copy: Bool, meter: ByteMeter? = nil,
    report: @escaping Report = { _, _ in }
  ) async -> Moved {
    let manager = FileManager.default
    let target = folder.appending(path: name)
    // 同一个卷（目标文件夹是替身时按它指向的那个比）：改名；内核说其实不在同一个卷上（EXDEV）就改走拷贝
    if !copy, sameVolume(file, folder.resolvingSymlinksInPath()) {
      let landed = landing(file, at: target)
      if let url = landed.url { return Moved(url: url) }
      guard landed.error == EXDEV else { return Moved() }
    }
    let check = await preflight(file, into: folder)
    if let problem = check.problem { return Moved(problem: problem) }
    if Task.isCancelled { return Moved() }
    // 排在前一批后面等的时候目标文件夹被删了：不拷（ditto 会把缺的上一层建出来）
    var isDirectory: ObjCBool = false
    guard
      FileManager.default.fileExists(
        atPath: folder.path(percentEncoded: false), isDirectory: &isDirectory),
      isDirectory.boolValue
    else { return Moved(problem: String(localized: "要放进去的文件夹不在了")) }
    // 拷到目标文件夹里的隐藏临时名
    let temporary = temporary(in: folder)
    let link = (try? file.resourceValues(forKeys: [.isSymbolicLinkKey]))?.isSymbolicLink == true
    var copied: Bool
    if link {
      copied = (try? manager.copyItem(at: file, to: temporary)) != nil
    } else {
      let folder = (try? file.resourceValues(forKeys: [.isDirectoryKey]))?.isDirectory == true
      // -V：每拷完一个文件报「N bytes for 名字」，进度条用
      let result = try? await Subprocess.run(
        "/usr/bin/ditto",
        ["-V", "--noacl", file.path(percentEncoded: false), temporary.path(percentEncoded: false)],
        captures: true, stopsOnCancel: true,
        watch: meter.map { meter in
          { pid, lines in
            // 同一个卷上是克隆：ditto 只报「hardlinked 名字」，按名字看多大（名字相对拷的那一样）
            meter.feed(lines) { name in
              ByteMeter.fileSize(FileMoves.plainPath(file) + (folder ? "/" + name : ""))
            }
            let value = meter.value(current: ByteMeter.reading(pid: pid))
            report(meter.fraction(value), meter.detail(value))
          }
        })
      copied = result?.status == 0 && !Task.isCancelled
    }
    // 拷完再数一遍：少了就当没拷成（不报成功、移动的不删原件）。拷到 FAT 这类盘会多出 ._ 开头的，多了不算
    var problem: String?
    if copied, let expected = check.count, let got = await count(temporary), got < expected {
      copied = false
      problem = String(localized: "拷过去少了 \(expected - got) 样，原件没动")
    }
    // 上了锁的改不了名：先解锁，落下后再锁上（同访达拷出来的照样锁着）
    let locked = immutable(temporary)
    if copied, locked { setImmutable(temporary, false) }
    // 落到正式名字，没拷成、落不下就扔掉临时名（拷了一半的那棵可能很大：另起进程删）
    guard copied, !Task.isCancelled, let placed = land(temporary, at: target) else {
      await discard(temporary)
      return Moved(problem: problem)
    }
    release(temporary)
    recompose(plainPath(placed), like: nameOnDisk(file))
    if locked { setImmutable(placed, true) }
    // 跨卷移动：新的已经完整落下，这时才删原件；删不掉的（只读的盘、上了锁、没有权限）照旧留着，照实说
    guard !copy else { return Moved(url: placed) }
    if link {
      try? manager.removeItem(at: file)
    } else {
      await remove(file)
    }
    return Moved(url: placed, keptOriginal: occupied(file))
  }

  /// 拷之前看一遍（见文件头）：返回拷不了的原因，和文件夹里一共几样（拷完对数用；不是文件夹、数不全时是 nil）
  static func preflight(_ file: URL, into folder: URL) async -> (problem: String?, count: Int?) {
    let values = try? file.resourceValues(forKeys: [
      .fileResourceTypeKey, .isDirectoryKey, .isSymbolicLinkKey,
    ])
    let name = file.lastPathComponent
    if values?.fileResourceType == .namedPipe || values?.fileResourceType == .socket {
      return (String(localized: "「\(name)」是管道、套接字这类特殊文件，没法拷"), nil)
    }
    guard values?.isDirectory == true, values?.isSymbolicLink != true else { return (nil, nil) }
    let path = plainPath(file)
    let special = try? await Subprocess.run(
      "/usr/bin/find", [path, "(", "-type", "p", "-o", "-type", "s", ")", "-print", "-quit"],
      captures: true, quality: .userInitiated, stopsOnCancel: true)
    if let line = special?.output.split(separator: "\n").first {
      let special = (String(line) as NSString).lastPathComponent
      return (String(localized: "「\(name)」里有管道、套接字这类特殊文件（\(special)），没法拷"), nil)
    }
    guard
      let listing = try? await Subprocess.run(
        "/usr/bin/find", [path, "!", "-name", "._*", "-print0"], captures: true,
        quality: .userInitiated, stopsOnCancel: true), listing.status == 0
    else { return (nil, nil) }
    let entries = listing.output.split(separator: "\0").map(String.init)
    if caseSensitive(file), !caseSensitive(folder), let clash = caseClash(entries) {
      return (
        String(localized: "「\(name)」里有只差大小写的同名文件（「\(clash.0)」和「\(clash.1)」），拷到这里只能留一个"),
        nil
      )
    }
    return (nil, entries.count)
  }

  /// 同一层里只差大小写（和 NFC / NFD 写法）的头一对；没有是 nil
  nonisolated static func caseClash(_ paths: [String]) -> (String, String)? {
    var seen: [String: String] = [:]
    for path in paths {
      let key = nameKey(path)
      // 按字节比（Swift 的 == 认为 NFC、NFD 两种写法相等，网络盘上它们是两个文件）
      if let other = seen[key], !other.unicodeScalars.elementsEqual(path.unicodeScalars) {
        return ((other as NSString).lastPathComponent, (path as NSString).lastPathComponent)
      }
      seen[key] = path
    }
    return nil
  }

  /// 一棵里一共几样（find 数的，含它自己）；数不全是 nil。「._」开头的不数：FAT 这类盘上每个文件旁边都有一个存扩展属性的，
  /// ditto 拷的时候把它们并回扩展属性、不单独拷（评审实测：从 U 盘拷文件夹两边数不上）
  static func count(_ url: URL) async -> Int? {
    guard
      let listing = try? await Subprocess.run(
        "/usr/bin/find", [plainPath(url), "!", "-name", "._*", "-print0"], captures: true,
        quality: .userInitiated, stopsOnCancel: true),
      listing.status == 0
    else { return nil }
    return listing.output.split(separator: "\0").count
  }

  /// 所在的卷分不分大小写
  nonisolated static func caseSensitive(_ url: URL) -> Bool {
    (try? url.resourceValues(forKeys: [.volumeSupportsCaseSensitiveNamesKey]))?
      .volumeSupportsCaseSensitiveNames == true
  }

  /// 上了锁（访达「显示简介」里的「已锁定」）
  nonisolated static func immutable(_ url: URL) -> Bool {
    (try? url.resourceValues(forKeys: [.isUserImmutableKey]))?.isUserImmutable == true
  }

  nonisolated static func setImmutable(_ url: URL, _ locked: Bool) {
    var url = url
    var values = URLResourceValues()
    values.isUserImmutable = locked
    try? url.setResourceValues(values)
  }

  /// 删掉一整棵（另起 rm：几万个文件的文件夹在主线程上删要好几秒）。路径去掉结尾的「/」：指向文件夹的符号链接写成
  /// 「链接/」时，rm 会顺着它把那边文件夹里的东西删光；-x 不穿过挂载点（文件夹里挂着网盘、磁盘映像时，不删到那个卷里去，
  /// 评审）。stops：任务被取消时停掉 rm（只有彻底删除要；扔临时名的时候任务往往已经取消了，不能停）
  static func remove(_ url: URL, stops: Bool = false) async {
    _ = try? await Subprocess.run(
      "/bin/rm", ["-rfx", "--", plainPath(url)], stopsOnCancel: stops)
  }

  /// 一批做下来怎样
  struct Outcome {
    var done: [URL] = []
    /// done 里每一样原来在哪（一一对应；撤销移动时挪回去）
    var origins: [URL] = []
    /// done 里每一样是不是跨卷移动、原件没删掉（一一对应；撤销时把这一份复制品移到废纸篓，原件本来就还在）
    var keptOriginals: [Bool] = []
    var failed = 0
    /// 头一个拷不了的原因（给人看）
    var problem: String?
    /// 跨卷移动里原件没删掉的几样
    var kept = 0
  }

  /// 一批：真正动手时才算名字；被停了就不再开始下一样。移动时卷的根、系统文件夹、主目录不动（refusal 已经说过）
  static func execute(
    _ files: [URL], into folder: URL, move: Bool, report: @escaping Report = { _, _ in }
  ) async -> Outcome {
    var outcome = Outcome()
    var used = Set<String>()
    let isProtected = protection()
    let list = files.filter {
      occupied($0) && movable($0, into: folder, move: move) && !(move && isProtected($0))
    }
    // 进度按字节算：要拷的（复制、跨卷移动）先数一共多大；同一个卷上的移动是改名，一下就好，不数
    let copies = !move || list.contains { !sameVolume($0, folder.resolvingSymlinksInPath()) }
    let sizes = copies ? await ByteMeter.sizes(of: list) : list.map { _ in 0 }
    let meter = ByteMeter(total: sizes.reduce(0, +))
    for (index, file) in list.enumerated() {
      if Task.isCancelled { break }
      let name = freeName(file.lastPathComponent, in: folder, used: used)
      used.insert(name.lowercased())
      let moved = await self.move(
        file, into: folder, named: name, copy: !move, meter: meter, report: report)
      meter.finishItem(sizes[index])
      if copies {
        let value = meter.value(current: 0)
        report(meter.fraction(value), meter.detail(value))
      }
      if let url = moved.url {
        outcome.done.append(url)
        outcome.origins.append(file)
        outcome.keptOriginals.append(moved.keptOriginal)
        if moved.keptOriginal { outcome.kept += 1 }
      } else if !Task.isCancelled {
        outcome.failed += 1
        outcome.problem = outcome.problem ?? moved.problem
      }
    }
    return outcome
  }

  /// 一批的任务（「停止」停的是它自己，不是排在后面的那一批）和最近报的进度（每 50 秒再挂时用最新的）
  private final class Batch {
    var task: Task<Void, Never>?
    var fraction: Double?
    var detail: String?
  }

  /// 报进度：进度条（0…1，不知道是 nil）和小字，刘海岛上「正在…」那一条原地改（ByteMeter 算）
  typealias Report = (Double?, String) -> Void

  /// 最后排进来的那一批（新的一批等它做完再开始）
  private static var last: Task<Void, Never>?

  /// 动文件的一批（移动、复制、压缩、解压）排进同一条队，挨个来；超过 1 秒在刘海岛上挂 notice 带「停止」（停的是这一批自己，
  /// work 里的子进程要 stopsOnCancel）和进度条（work 拿到的 report 报进度），做完交给 finish
  static func enqueue<T>(
    _ notice: LocalizedStringResource, detail: String? = nil, island: Island?,
    work: @escaping (_ report: @escaping Report) async -> T, finish: @escaping (T) -> Void
  ) {
    let previous = last
    let batch = Batch()
    batch.detail = detail
    batch.task = Task {
      await previous?.value
      // 超过 1 秒挂「正在…」带「停止」；进行中的那一条刘海岛 60 秒后会收起，每 50 秒再挂一次，做得久的也一直停得了
      let ticker = Task {
        try? await Task.sleep(for: .seconds(1))
        while !Task.isCancelled {
          // 再挂时不抢别的：岛上空着、或者正挂着这一条才挂（别的提示、挂着的提醒照常露出来）
          if island?.content == nil || island?.content?.source == notice {
            island?.show(
              notice, detail: batch.detail.map { "\($0)" }, tone: .progress,
              fraction: batch.fraction,
              actions: [Island.Action("停止") { batch.task?.cancel() }])
          }
          try? await Task.sleep(for: .seconds(50))
        }
      }
      let result = await work { fraction, detail in
        batch.fraction = fraction
        batch.detail = detail
        island?.progress(notice, detail: "\(detail)", fraction: fraction)
      }
      ticker.cancel()
      finish(result)
    }
    last = batch.task
  }

  /// 移动 / 复制到 folder，刘海岛报进度和结果
  static func transfer(_ files: [URL], to folder: URL, move: Bool, island: Island?) {
    let place = FileManager.default.displayName(atPath: folder.path(percentEncoded: false))
    if let reason = refusal(files, into: folder, move: move, place: place) {
      island?.show(move ? "没有移动" : "没有复制", detail: "\(reason)", tone: .warning)
      return
    }
    let notice: LocalizedStringResource =
      move ? "正在移动 \(files.count) 项到「\(place)」…" : "正在复制 \(files.count) 项到「\(place)」…"
    enqueue(notice, detail: ByteMeter.preparing, island: island) { report in
      await execute(files, into: folder, move: move, report: report)
    } finish: { outcome in
      report(outcome, move: move, place: place, island: island)
    }
  }

  /// 一样都做不了时的原因（给人看，同访达碰到这些会说为什么）；有能做的是 nil。文件夹不在了不替它建回来
  /// （不查的话 ditto 会把缺的上一层建出来、还报「已移到」，评审实测）；卷的根、系统文件夹、主目录只能复制、不能移动
  /// （同访达：拖一块盘永远是复制）
  static func refusal(_ files: [URL], into folder: URL, move: Bool, place: String) -> String? {
    var isDirectory: ObjCBool = false
    guard
      FileManager.default.fileExists(
        atPath: folder.path(percentEncoded: false), isDirectory: &isDirectory),
      isDirectory.boolValue
    else { return String(localized: "「\(place)」不在了（删掉、改了名，或者那块盘没接上）") }
    let present = files.filter(occupied)
    if present.isEmpty { return String(localized: "选中的东西不在了") }
    let isProtected = protection()
    let candidates = move ? present.filter { !isProtected($0) } : present
    if candidates.isEmpty { return String(localized: "整块盘、系统文件夹、主目录不能移动，可以复制") }
    if candidates.contains(where: { movable($0, into: folder, move: move) }) { return nil }
    let destination = plainPath(folder.resolvingSymlinksInPath()).lowercased()
    let already = candidates.allSatisfy {
      plainPath($0.deletingLastPathComponent().resolvingSymlinksInPath()).lowercased()
        == destination
    }
    return move && already
      ? String(localized: "已经在「\(place)」里了") : String(localized: "不能放进它自己里面")
  }

  private static func report(_ outcome: Outcome, move: Bool, place: String, island: Island?) {
    let reveal = Island.Action("在访达中显示", opens: true) {
      NSWorkspace.shared.activateFileViewerSelecting(outcome.done)
    }
    // 跨卷移动有原件没删掉的（kept）也走移动的撤销：那几样把复制品扔进废纸篓（原件本来就还在），别的挪回去
    let undo = Island.Action("撤销") {
      if move {
        undoMove(
          zip(outcome.origins, zip(outcome.done, outcome.keptOriginals)).map {
            (from: $0, to: $1.0, kept: $1.1)
          }, island: island)
      } else {
        undoCopy(outcome.done, island: island)
      }
    }
    switch (outcome.done.isEmpty, outcome.failed) {
    case (true, 0):
      island?.show(move ? "已停止移动" : "已停止复制", tone: .info)
    case (true, _):
      island?.show(
        move ? "没能移动到「\(place)」" : "没能复制到「\(place)」",
        detail: "\(outcome.problem ?? String(localized: "可能是没有权限，或者那里放不下"))",
        tone: .error)
    case (false, 0) where outcome.kept > 0:
      island?.show(
        "已复制到「\(place)」，\(outcome.kept) 项的原件没能删掉", detail: "原件在只读的盘上、上了锁，或者没有权限",
        tone: .warning,
        actions: [reveal, undo])
    case (false, 0):
      // 可选参数里的三目只有第一个分支抽得进目录（第 8b 批实测）：先放进不是可选的 let
      let detail: LocalizedStringResource =
        outcome.done.count == 1
        ? "\(outcome.done[0].lastPathComponent)" : "\(outcome.done.count) 项"
      island?.show(
        move ? "已移到「\(place)」" : "已复制到「\(place)」", detail: detail, actions: [reveal, undo])
    case (false, let failed):
      let reason = outcome.problem ?? String(localized: "到「\(place)」")
      island?.show(
        move
          ? "移动了 \(outcome.done.count) 项，\(failed) 项没成"
          : "复制了 \(outcome.done.count) 项，\(failed) 项没成",
        detail: outcome.kept > 0 ? "\(outcome.kept) 项的原件没能删掉；\(reason)" : "\(reason)",
        tone: .warning, actions: [reveal, undo])
    }
  }

  /// 撤销一批移动：每一样挪回原来的文件夹、用原来的名字（同访达的 ⌘Z）。原处已经有同名的（之后又放了别的进去）、挪过去的
  /// 已经不在了（又被挪走、改名）的不动；走 move（同一个卷改名，跨卷先拷完再删、不覆盖），排进同一条队、能停。
  /// kept：当时跨卷移动原件没删掉（原件还在原处）——撤销就是把那一份复制品移到废纸篓
  static func undoMove(_ items: [(from: URL, to: URL, kept: Bool)], island: Island?) {
    enqueue("正在撤销移动…", detail: ByteMeter.preparing, island: island) { report in
      var back = 0
      var leftBehind = 0
      var problem: String?
      for item in items where !Task.isCancelled {
        guard occupied(item.to) else { continue }
        // 原件还在：这一份是复制品，移到废纸篓；原件后来被删了：它就是唯一的一份，照常挪回去
        if item.kept, occupied(item.from) {
          if (try? FileManager.default.trashItem(at: item.to, resultingItemURL: nil)) != nil {
            back += 1
          }
          continue
        }
        guard !occupied(item.from) else { continue }
        let moved = await move(
          item.to, into: item.from.deletingLastPathComponent(), named: item.from.lastPathComponent,
          copy: false, report: report)
        if moved.url != nil {
          back += 1
          if moved.keptOriginal { leftBehind += 1 }
        } else {
          problem = problem ?? moved.problem
        }
      }
      return (back: back, leftBehind: leftBehind, stopped: Task.isCancelled, problem: problem)
    } finish: { result in
      let rest = items.count - result.back
      if result.stopped {
        island?.show("已停止撤销", detail: "挪回了 \(result.back) 项", tone: .info)
      } else if rest == 0, result.leftBehind > 0 {
        // 跨卷挪回去了，那边的没能删掉（只读的盘、上了锁）：两边都有，照实说
        island?.show(
          "已撤销移动", detail: "\(result.leftBehind) 项挪回来了，那边的没能删掉（只读的盘、上了锁，或者没有权限）",
          tone: .warning)
      } else if rest == 0 {
        let detail: LocalizedStringResource =
          items.count == 1 ? "\(items[0].from.lastPathComponent)" : "\(items.count) 项挪回了原处"
        island?.show("已撤销移动", detail: detail, tone: .info)
      } else {
        let reason = result.problem ?? String(localized: "原处已经有同名的，或者挪过去的又被挪走、改了名")
        let title: LocalizedStringResource =
          result.back == 0 ? "没能撤销移动" : "撤销了 \(result.back) 项，\(rest) 项没挪回去"
        island?.show(title, detail: "\(reason)", tone: .warning)
      }
    }
  }

  /// 撤销一批复制：复制出来的移到废纸篓（能放回原处；同访达撤销复制）。已经不在了的不算
  static func undoCopy(_ copies: [URL], island: Island?) {
    var trashed = 0
    for url in copies where occupied(url) {
      if (try? FileManager.default.trashItem(at: url, resultingItemURL: nil)) != nil {
        trashed += 1
      }
    }
    if trashed == copies.count {
      island?.show("已撤销复制", detail: "复制出来的 \(trashed) 项移到了废纸篓", tone: .info)
    } else {
      let title: LocalizedStringResource =
        trashed == 0 ? "没能撤销复制" : "撤销了 \(trashed) 项，\(copies.count - trashed) 项没动"
      island?.show(title, detail: "复制出来的已经被挪走、改了名，或者没有权限", tone: .warning)
    }
  }

  /// 「选择文件夹…」：弹选文件夹的面板（照 FilePanel：本 App 不在前台时也开在最上面），选好再搬
  static func chooseAndTransfer(_ files: [URL], move: Bool, island: Island?) {
    let panel = NSOpenPanel()
    panel.canChooseFiles = false
    panel.canChooseDirectories = true
    panel.canCreateDirectories = true
    panel.allowsMultipleSelection = false
    panel.prompt = move ? String(localized: "移到这里") : String(localized: "复制到这里")
    panel.message =
      move
      ? String(localized: "把选中的 \(files.count) 项移到哪个文件夹")
      : String(localized: "把选中的 \(files.count) 项复制到哪个文件夹")
    Task {
      guard await FilePanel.begin(panel) == .OK, let folder = panel.url else { return }
      remember(folder)
      transfer(files, to: folder, move: move, island: island)
    }
  }

  // MARK: 常用文件夹

  /// 设置里的常用文件夹（偏好里存 ~ 开头的写法），展开成真的位置。这台电脑自己的、不注册默认值（同截图的存储文件夹：
  /// 别人给的设置文件不该能往右键菜单里加一个文件夹）
  /// 后面接最近用「选择文件夹…」选过的（Prefs.finderRecentFolders，常用里有的不重复，列 3 个；同几家成熟产品的文件夹历史），
  /// 扩展里列的和这里一样（那边抄了一份）
  static var folders: [URL] {
    let favorites =
      UserDefaults.standard.stringArray(forKey: Prefs.finderTransferFolders)
      ?? Prefs.finderTransferDefault
    let recent = (UserDefaults.standard.stringArray(forKey: Prefs.finderRecentFolders) ?? [])
      .filter { !favorites.contains($0) }.prefix(3)
    return (favorites + recent).map { URL(filePath: expand($0), directoryHint: .isDirectory) }
  }

  /// 「移动到」「复制到」里列的外接盘（2026-12-09「访达右键下一版」D1，同 Windows「发送到」列的可移动磁盘）：不是启动盘
  /// （从外接盘启动的 Mac 上「/」也能推出、不是内置）、能推出、
  /// 本地、写得了、访达里看得见的卷，而且系统答得上来是不是内置的——磁盘映像答不上来（nil，2026-12-09 本机挂映像实测，
  /// 能推出、可写的映像也是 nil），真的外接盘答 false（读卡器里的卡没实测）。扩展里抄了一份同样的判断
  /// （KittyToolsFinder/FinderMenu 的 externalVolumes，FinderLinkTests 比对）
  nonisolated static func isExternalVolume(
    root: Bool?, ejectable: Bool?, builtIn: Bool?, local: Bool?, readOnly: Bool?, browsable: Bool?
  ) -> Bool {
    root != true && ejectable == true && builtIn != nil && local == true && readOnly != true
      && browsable == true
  }

  /// 这个网址是不是一块插着的外接盘的根（只问它自己：不挨个问别的卷，网络盘卡住时不跟着等）
  static func isExternalVolume(_ url: URL) -> Bool {
    let keys: Set<URLResourceKey> = [
      .volumeURLKey, .volumeIsRootFileSystemKey, .volumeIsEjectableKey, .volumeIsInternalKey,
      .volumeIsLocalKey, .volumeIsReadOnlyKey, .volumeIsBrowsableKey,
    ]
    guard let values = try? url.resourceValues(forKeys: keys), let root = values.volume,
      plainPath(root) == plainPath(url)
    else { return false }
    return isExternalVolume(
      root: values.volumeIsRootFileSystem, ejectable: values.volumeIsEjectable,
      builtIn: values.volumeIsInternal,
      local: values.volumeIsLocal, readOnly: values.volumeIsReadOnly,
      browsable: values.volumeIsBrowsable)
  }

  /// 记下用「选择文件夹…」选的（~ 开头的写法，最近的在前，存 5 个）
  static func remember(_ folder: URL) {
    let path = (plainPath(folder) as NSString).abbreviatingWithTildeInPath
    let list =
      [path]
      + (UserDefaults.standard.stringArray(forKey: Prefs.finderRecentFolders) ?? [])
      .filter { $0 != path }
    UserDefaults.standard.set(Array(list.prefix(5)), forKey: Prefs.finderRecentFolders)
  }

  // MARK: 剪切 / 粘贴

  /// 剪切了哪几样、那一刻剪贴板的 changeCount（只在内存里）
  private static var cutList: [URL] = []
  private static var cutChange: Int?

  static func cut(_ files: [URL], island: Island?) {
    // 整块盘、系统文件夹、主目录不剪切（粘贴就是移动，同访达不移动一块盘）
    let isProtected = protection()
    let files = files.filter { !isProtected($0) }
    guard !files.isEmpty else {
      island?.show("没有剪切", detail: "整块盘、系统文件夹、主目录不能移动，可以复制", tone: .warning)
      return
    }
    Paster.write(files: files)
    cutList = files
    let change = NSPasteboard.general.changeCount
    cutChange = change
    // 偏好里只给扩展留「几项 + changeCount」，它看剪贴板没换过才列「粘贴 N 项」
    let defaults = UserDefaults.standard
    defaults.set(files.count, forKey: Prefs.finderCutCount)
    defaults.set(change, forKey: Prefs.finderCutChange)
    FinderKeys.setArmed(true)
    // 开着「⌘X 剪切、⌘V 移动」（FinderKeys）时说 ⌘V
    let detail: LocalizedStringResource =
      defaults.bool(forKey: Prefs.finderMenuKeys)
      ? "到别的文件夹按 ⌘V，或者空白处右键「粘贴」" : "到别的文件夹空白处右键「粘贴」，或者在访达里按 ⌥⌘V"
    island?.show("已剪切 \(files.count) 项", detail: detail, tone: .info)
  }

  /// 剪切了、剪贴板还没换过
  static var hasCut: Bool { cutChange == NSPasteboard.general.changeCount && !cutList.isEmpty }

  /// 剪切了几项（作废了是 0）
  static var cutCount: Int { hasCut ? cutList.count : 0 }

  /// 忘掉剪切（粘贴之后、App 启动时：剪贴板的 changeCount 每次登录从头数，留着的会在几天后「复活」）
  static func forgetCut() {
    cutList = []
    cutChange = nil
    FinderKeys.setArmed(false)
    UserDefaults.standard.removeObject(forKey: Prefs.finderCutCount)
    UserDefaults.standard.removeObject(forKey: Prefs.finderCutChange)
  }

  static func paste(into folder: URL, island: Island?) {
    let items = cutChange == NSPasteboard.general.changeCount ? cutList.filter(occupied) : []
    guard !items.isEmpty else {
      forgetCut()
      island?.show("剪切已经作废了", detail: "剪切之后又拷了别的东西，或者剪切的已经不在了；再剪切一次", tone: .warning)
      return
    }
    // 这里放不了（比如就是原来那个文件夹）：说原因，剪切留着，换个地方再粘贴
    let place = FileManager.default.displayName(atPath: folder.path(percentEncoded: false))
    if let reason = refusal(items, into: folder, move: true, place: place) {
      island?.show("没有移动", detail: "\(reason)", tone: .warning)
      return
    }
    forgetCut()
    transfer(items, to: folder, move: true, island: island)
  }

  // MARK: 彻底删除

  /// 不让彻底删除（也不让隐藏）的：根目录、第一层的系统文件夹（/Users、/Applications 这种）、主目录本身、卷的根。
  /// 除了按路径，还按文件的身份比（fileResourceIdentifier）：「/users/yy」「/System/Volumes/Data/Users/yy」和主目录是
  /// 同一个文件夹，按字符串比不上（评审实测）
  nonisolated static func protected(_ url: URL, home: String = NSHomeDirectory()) -> Bool {
    protection(home: home)(url)
  }

  /// 同 protected，先把要比的那几样的身份取好（一批几千样时不用每样都列一遍根目录）
  nonisolated static func protection(home: String = NSHomeDirectory()) -> (URL) -> Bool {
    let root = URL(filePath: "/")
    let homePath = plainPath(URL(filePath: home))
    let identity = { (url: URL) in
      (try? url.resourceValues(forKeys: [.fileResourceIdentifierKey]))?.fileResourceIdentifier
        as? NSObject
    }
    let guarded =
      ([root, URL(filePath: home)]
      + ((try? FileManager.default.contentsOfDirectory(at: root, includingPropertiesForKeys: nil))
      ?? []).map { $0.resolvingSymlinksInPath() }).compactMap(identity)
    return { url in
      let path = plainPath(url)
      if URL(filePath: path).pathComponents.count <= 2 || path == homePath { return true }
      let values = try? url.resourceValues(forKeys: [.isVolumeKey, .fileResourceIdentifierKey])
      if values?.isVolume == true { return true }
      guard let id = values?.fileResourceIdentifier as? NSObject else { return false }
      return guarded.contains(id)
    }
  }

  /// 「彻底删除…」（2026-11-08 右键扩充拍板 E4，默认关）：一定先问——列前 5 个名字和总数，写明不进废纸篓、删了找不回来，
  /// 默认按钮是「取消」，删除按钮是危险色（交给系统画）；不提供跳过确认的办法。符号链接只删链接本身。
  /// 删得久时同样能停（已经删掉的找不回来，说清楚）
  static func erase(_ files: [URL], island: Island?) {
    let isProtected = protection()
    let present = files.filter(occupied)
    let items = present.filter { !isProtected($0) }
    guard !items.isEmpty else {
      let reason: LocalizedStringResource =
        present.isEmpty ? "选中的东西不在了" : "整块盘、系统文件夹、主目录不能彻底删除"
      island?.show("没有彻底删除", detail: reason, tone: .warning)
      return
    }
    guard confirmErase(items) else { return }
    enqueue("正在彻底删除 \(items.count) 项…", island: island) { _ in
      var done = 0
      for item in items {
        if Task.isCancelled { break }
        if (try? item.resourceValues(forKeys: [.isSymbolicLinkKey]))?.isSymbolicLink == true {
          try? FileManager.default.removeItem(at: item)
        } else {
          await remove(item, stops: true)
        }
        if !occupied(item) { done += 1 }
      }
      return done
    } finish: { done in
      if done == items.count {
        island?.show(
          done == 1 ? "已彻底删除「\(items[0].lastPathComponent)」" : "已彻底删除 \(done) 项")
      } else {
        island?.show(
          "删了 \(done) 项，\(items.count - done) 项没删完",
          detail: "停下了，或者里面有没有权限删的；已经删掉的找不回来",
          tone: .warning)
      }
    }
  }

  /// 问一下；点了「彻底删除」才是 true
  private static func confirmErase(_ items: [URL]) -> Bool {
    let alert = NSAlert()
    alert.alertStyle = .warning
    alert.messageText =
      items.count == 1
      ? String(localized: "彻底删除「\(items[0].lastPathComponent)」？")
      : String(localized: "彻底删除这 \(items.count) 项？")
    var names =
      items.count == 1
      ? ""
      : items.prefix(5).map { String(localized: "「\($0.lastPathComponent)」") }
        .joined(separator: "\n")
    if items.count > 5 { names += "\n" + String(localized: "……一共 \(items.count) 项") }
    alert.informativeText =
      (names.isEmpty ? "" : names + "\n\n") + String(localized: "不进废纸篓，删了无法恢复。")
    // 第一个按钮是默认的（回车）：取消
    let cancel = alert.addButton(withTitle: String(localized: "取消"))
    alert.addButton(withTitle: String(localized: "彻底删除")).hasDestructiveAction = true
    return FinderLink.ask(alert, focus: cancel) == .alertSecondButtonReturn
  }

  // MARK: 替身

  /// 在 desktop 上给每一样放一个替身（名字同原件，重名加「 2」）；返回放好的
  @discardableResult static func makeAliases(
    _ files: [URL],
    in desktop: URL = FileManager.default.urls(for: .desktopDirectory, in: .userDomainMask)[0]
  ) -> [URL] {
    var made: [URL] = []
    for file in files {
      guard
        let data = try? file.bookmarkData(
          options: .suitableForBookmarkFile, includingResourceValuesForKeys: nil, relativeTo: nil)
      else { continue }
      let target = desktop.appending(path: freeName(file.lastPathComponent, in: desktop, used: []))
      if (try? URL.writeBookmarkData(data, to: target)) != nil { made.append(target) }
    }
    return made
  }

  static func aliasToDesktop(_ files: [URL], island: Island?) {
    let made = makeAliases(files.filter(occupied))
    guard !made.isEmpty else {
      island?.show("没能放替身", detail: "选中的东西不在了，或者桌面上写不进去", tone: .warning)
      return
    }
    let detail: LocalizedStringResource =
      made.count == 1 ? "\(made[0].lastPathComponent)" : "\(made.count) 个"
    island?.show(
      "已把替身放到桌面", detail: detail,
      actions: [
        Island.Action("在访达中显示", opens: true) {
          NSWorkspace.shared.activateFileViewerSelecting(made)
        }
      ])
  }
}
