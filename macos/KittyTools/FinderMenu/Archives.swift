// 访达右键「压缩为 ▸ ZIP、7Z、TAR.GZ、其他格式和选项…」「解压到这里」（2026-11-08 右键扩充第 2 批，拍板 D1 D2；TAR.GZ 2026-11-17；
// 2026-11-25 格式扩充，拍板页 XR3uDu7zwSdjc5DWfF49QG）。都交给系统自带的 tar（bsdtar；另起进程，不卡主线程、停得住）这类工具，不带第三方：
// - 「其他格式和选项…」（格式扩充第 2 批，CompressOptions 的小面板）：另有 TAR.BZ2、TAR.XZ、不压缩的 TAR（同 tar.gz 那样不带扩展属性）、
//   DMG（hdiutil create -srcfolder，APFS；一个文件夹时它的内容就是卷的根、几样时各占一层，卷名 = 包名，实测）、ISO（tar 的
//   iso9660，带 Joliet 和 Rock Ridge，Mac 挂得上、中文名对，实测）；压缩级别三档（Level：更快 1、标准 = 工具默认、更小 9），
//   分别压缩每一项（一样一个包，排进同一条队）。DMG 不用「压缩时跳过」的名单、也不去掉 .DS_Store（hdiutil 整个拷；
//   ponytail：要跳得先克隆一份到临时文件夹再做映像，有人要再加），hdiutil 不报进度（-puppetstrings 对 -srcfolder 一直是 -1，
//   实测），刘海岛上只有「准备中」。
// - 密码（格式扩充第 3 批，拍板 U3）：只有 ZIP（tar 的 zip:encryption=aes256，AES-256；密码照解压那边放在 tar 的命令行上）和 DMG
//   （hdiutil -encryption AES-256 -stdinpass，密码走标准输入）。7Z 不给：系统 tar 收了密码、退出 0，打出来的包却没加密（实测）。
//   有密码的只压一个 App 也走 tar（ditto 不会加密）。
// - 压完把原件移到废纸篓（拍板 U5 U6，面板里勾，不记住）：先检查包能完整解开（packChecked / verify：tar 解到 /dev/null，DMG 用
//   hdiutil verify；坏包两样都退出 1，实测），过了才一样一样移，刘海岛上带「放回原件」；没过、移不了的照实说、原件不动。
//   ponytail：「压缩时跳过」名单里的东西不在包里，原件移进废纸篓时它们也跟着进去了（还在废纸篓里、能放回）。
// - 压缩：一样东西叫「名字.zip」，几样叫「归档.zip」（同访达；跟当时的界面语言，英文界面「Archive.zip」），放在第一样所在的
//   文件夹、重名加「 2」。zip 里的名字标上 UTF-8（zip:hdrcharset=UTF-8；访达和 ditto 打的不标，别的系统解开中文名会乱码，
//   2026-11-08 实测），不带 __MACOSX、._*、.DS_Store（--no-mac-metadata 加排除）；7z 用 LZMA2。只选了一个包（App 这类）时 zip 改用 ditto（同访达的压缩：带着扩展属性，
//   签名不坏）。不同文件夹里的同名东西包里只放得下一个，不打。一键压缩不带密码（密码在「其他格式和选项…」里，见下）。
//   tar.gz（2026-11-17）：gzip 是 tar 自带的 zlib，不靠外面的程序；名字按 pax 存成 UTF-8。另加 --no-xattrs --no-acls --no-fflags：
//   --no-mac-metadata 只管 ._ 那份，扩展属性（每个文件都有的 com.apple.provenance、下载来的隔离标记）、上锁 / 隐藏标志照样写进
//   pax 头（LIBARCHIVE.xattr.*、SCHILY.fflags，实测），Linux 的 GNU tar 解的时候每个文件报一句「Ignoring unknown extended header
//   keyword」。别的几种不加：.tar.xz 慢（38 MB 22 s，gz 1.7 s，只小两成）、.tar.zst 系统 tar 没带 zstd、要外面的程序（实测报错），
//   .tar.bz2 / 不压缩的 .tar 用的人少，菜单不加长。
// - 解压：zip、7z、rar、tar 一族（.tar、.tar.gz / .tgz、.tar.xz / .txz、.tar.bz2 / .tbz），和只压了一个文件的 .gz / .bz2
//   （系统的 gunzip / bunzip2，解出来的叫包名去掉 .gz，带上包的隔离标记）。2026-11-25 拍板 F3（格式扩充第 1 批）又加了：
//   tar 一族的 .tar.lzma / .tlz、.tar.lz、.tar.Z / .taz，cpio、ditto 的 .cpgz、xar（都交给系统 tar，它自己认压缩方法）；
//   只压了一个文件的 .xz、.Z、.lz（系统的 gunzip：Apple gzip 487 认 xz、lzip、compress，man gzip 写明、实测）、.lzma
//   （compression_tool，gunzip 不认）；Apple Archive 的 .aar（aa extract：它不顺着包里的符号链接往外写、不认「..」，实测）；
//   Deflate64 的 zip（据报道 Windows 自带压缩打大文件时会用）系统 tar 说不支持，换系统的 unzip 再解一遍（它解得开，实测；
//   也挡得住符号链接、去掉「../」；不认 GBK 名字，这种包的中文名会乱，用「修复乱码文件名」改）。unzip、aa 和 tar 一样会给
//   解出来的东西带上包的隔离标记（实测），不另外做。.zst、.lz4、.wim、加了密的 7z、分卷不认：系统没有能解的工具。
//   ISO、DMG、CDR（格式扩充第 3 批）：不交给 tar（它读纯 UDF 的 ISO 退出 0 却少文件，实测），走 hdiutil 只读挂上、把第一个卷
//   最上层看得见的东西拷出来、卸掉（copyOutOfImage）；带密码的 DMG 同 zip 那样问（没给、给错 hdiutil 都说 Authentication error）。
//   RAR（2026-11-12）：系统 tar 是 libarchive 3.7.4，
//   RAR4、RAR5 都解得开（本机样本实测，字节数和清单一致）；带密码的解不开（libarchive 不解 RAR 的密码：头加了密的 tar 说
//   「encryption」，只是数据加了密的它不认、当成坏数据报错，所以 RAR 解不开时的原因写「坏了，或者有密码」）；分卷的不解
//   （RAR5 读到第一卷末尾当成包结束了，没被切开的那几样解出来、tar 照样退出 0，像是解完了）：先读主头的「分卷」标志，标着就不交给 tar。
//   zip 先读一遍中央目录（ZipNames）：
//   没标 UTF-8、名字又不是合法 UTF-8 的按 GB18030 解（不说的话 tar 直接报错，ditto 解出来是乱码，实测）；有加密的条目先问密码
//   （tar 认 ZipCrypto 和 AES；不对再问）：本 App 不在前台时先在刘海岛说「有密码」带「输入密码…」，点了再弹框——直接弹的框
//   拿不到键盘，打的字会进访达。先解进包旁边一个隐藏的临时文件夹，里面只有一样东西就把它放到包旁边，几样就把
//   临时文件夹改成包的名字（同归档实用工具），重名加「 2」；出错、停了只删临时文件夹。包带着「从网上下载」的隔离标记时，
//   系统 tar 自己会给解出来的每样东西也带上（实测），不另外做；它默认也不解绝对路径、带 .. 的路径，不顺着包里的符号链接往外写。
// - 压缩时另外跳过的名字（2026-11-13 拍板 Z1–Z5，Prefs.finderCompressSkip，默认空）：只认名字（任意一层叫这个名字的都不压，
//   只有 * ? 是通配），带「/」的不收；选中的那几样自己不跳过；不进 .app 这类包里面跳（跳掉包里的东西签名就坏了，只压一个包走
//   ditto 时整个不用名单）；解压不受影响。**不能直接交给 tar 的 --exclude**（评审实测 bsdtar 3.5.3：它的匹配能从路径里任意一层
//   开头、任意一层结尾，* 和 ? 还跨「/」——「Screenshot*.png」会扔掉 Screenshots/2024/a.png；[ ] \ 也被当成通配）：先用 find
//   按名字找出要跳的确切路径（skipFindArguments：-name 只看名字，最外层 -depth +0 不算，包 -prune 不进去），转义后写进一个
//   临时文件交给 tar -X（escapedForTar）；进度的总大小 = 全部 − 跳过的那几样（skipped）。
// - 只差大小写的文件（2026-11-17 拍板 A2）：Mac 的盘默认不分大小写，包里有 src/Readme.md 和 src/README.md 时 tar 解出来只剩
//   后一个、照样退出 0（实测）；文件 BUILD 后面跟着文件夹 build/ 时，文件被文件夹顶掉、也退出 0（评审实测）。解压加 -v 让 tar
//   报出解了哪些，caseClashes 按包里的先后找出被顶掉的文件（文件夹只参与比：同名的文件夹合在一起，留第一个的写法），再一次把它们
//   都解到旁边的临时文件夹（同一组里丢了不止一个时分几轮，免得在临时文件夹里又撞上），改名加「 2」放回原来那一层（同访达拷贝
//   重名），刘海岛说一声；平时不多读一遍包，只有撞名时才多读，进度条照走。分大小写的盘（volumeSupportsCaseSensitiveNames）上
//   两个本来都在，不做。另存不了的（名字里有「\」——-v 会把它打成「\\」，对不上；包里是绝对路径；落不下）照实说几个。
//   -v 要 UTF-8 的 locale（不然中文名打成转义），出错原因里先去掉 -v 报的名字（extractErrors）。
// - 包旁边放不下（只读的盘、没有写权限的文件夹；2026-11-17 拍板 B1）：动手之前先看（unwritable；不然 tar 只说「Failed to open」），
//   刘海岛上带「放到下载」「选择位置…」两个按钮，换个地方再做（同几家解压软件碰到只读位置时问放哪）。
// - 解压后把压缩包移到废纸篓（2026-11-17 拍板 B2，设置一项、默认关；同系统归档实用工具「展开后：将归档移到废纸篓」）：
//   解成功才移，刘海岛上带「放回压缩包」（从废纸篓挪回原处，不覆盖）。按住 ⌥ 的「解压到…」（B3）先选放在哪，走同一个 into。
// - 压缩时有文件读不到（2026-11-17 拍板 A3）：说出是哪个（unreadable：tar 的「Can't open `x'」「x: Couldn't visit directory」
//   「x: Cannot stat」），整个照旧不打（同访达自带的压缩）；原来一律说成「没有权限读写这个位置」。
// - 进度条（ByteMeter）：压缩按读过的字节（tar -v / ditto -V 报做完的文件，加上正读着的那个读到哪了），解压按压缩包读到第几个
//   字节，刘海岛上「42% · 1.2 GB / 2.9 GB」。
// - 落到正式名字都用「目标已存在就报错」的改名（FileMoves.land），算完名字到落下之间别人占了也盖不掉；和移动、复制排在同一条队
//   （FileMoves.enqueue）：超过 1 秒在刘海岛上挂「正在…」带「停止」，做完说一声、带「在访达中显示」。
// 名字、tar 的参数、出错原因是纯函数（ArchivesTests，另在临时文件夹里真压、真解一遍）。
// ponytail: 读 zip 的中央目录在主线程上（几万条的包要几十毫秒，在卡住的网络盘上会跟着卡）；真遇到再挪到主线程外。
//   iCloud 云盘这类还没下载下来的包不读（一读就要整个下载、主线程卡到下完）：不认 GBK、不预先问密码，tar 说要密码时再问。
// ponytail: tar 打的 zip / 7z 里不带访达的标签、替身、上锁、自定义图标（bsdtar 的 zip 写入不存这些，评审实测；设置页写明了，
//   在 Mac 之间原样传用访达自带的「压缩」）。叫「._*」「__MACOSX」的普通文件也会被当成杂文件跳过。
// ponytail: 解压后在主线程上拆一遍 tar -v 的输出找撞名（caseClashes）：几千条无感，二十万条的包估计要停顿一秒左右（没量过）；
//   碰到再挪出主线程（mac-native §3 的 @concurrent 白名单里没有这一类，要先拍板）。
// ponytail: 7z、ISO 是先把整份数据暂存在启动盘的临时目录里再写到目标（bsdtar 的做法，ISO 评审实测），空间不够说的是启动盘。
// ponytail: zip 的密码放在 tar 的命令行上（--passphrase，本机同一个用户的进程用 ps 看得到）：tar 只认它和终端输入。

import AppKit

@MainActor enum Archives {
  /// 打成什么（rawValue 是扩展名，也记在「其他格式和选项…」的偏好里，不能改）
  nonisolated enum Format: String, CaseIterable {
    case zip
    case sevenZip = "7z"
    case tarGz = "tar.gz"
    case tarBz2 = "tar.bz2"
    case tarXz = "tar.xz"
    case tar
    case dmg
    case iso

    /// 菜单、面板里的叫法（格式名，不翻）
    var title: String { rawValue.uppercased() }

    /// 这种格式能选的级别：TAR、ISO 不压缩，没有；bzip2 默认就是 9，「更小」和「标准」一样，不给；DMG 的「更快」（zlib 一级）
    /// 不比「标准」（lzfse）快、包还大 6%（时间都花在拷贝上，评审 200 MB 实测），不给
    var levels: [Level] {
      switch self {
      case .tar, .iso: []
      case .tarBz2: [.fast, .normal]
      case .dmg: [.normal, .small]
      default: Level.allCases
      }
    }

    var hasLevels: Bool { !levels.isEmpty }

    /// 能设密码的：ZIP（AES-256）、DMG（AES-256）。7Z 系统做不了（见文件头）
    var allowsPassword: Bool { self == .zip || self == .dmg }
  }

  /// 压缩级别（「其他格式和选项…」里选；子菜单的一键压缩是标准）。rawValue 记在偏好里，不能改
  nonisolated enum Level: String, CaseIterable {
    case fast, normal, small

    var title: String {
      switch self {
      case .fast: String(localized: "更快")
      case .normal: String(localized: "标准")
      case .small: String(localized: "更小")
      }
    }

    /// 交给 tar 的级别：标准 = 工具自己的默认（zip 6、7z 6、gzip 6、bzip2 9、xz 6），不写。
    /// 36 MB 的样本（源码 + 一个 App）实测：7z 一级 1.8 s / 48%、默认 8.4 s / 44%、九级 9.9 s / 36%；xz 一级 3.3 s / 48%、
    /// 九级 9.8 s / 37%（字典大，压大东西时要几百 MB 内存）；zip、gzip 一级快一半、九级只小 1–5%
    var number: Int? {
      switch self {
      case .fast: 1
      case .normal: nil
      case .small: 9
      }
    }
  }

  /// 压缩还是解压（刘海岛上说哪一个）
  nonisolated enum Verb {
    case compress, extract
  }

  /// 一次的结果
  nonisolated enum Outcome: Equatable {
    /// renamed：解压时只差大小写、另存的那几个的新名字；unsaved：只差大小写、没能另存的几个
    case done(URL, renamed: [String] = [], unsaved: Int = 0)
    case stopped
    /// 没给密码，tar 说要（中央目录没读出来加密的条目时）
    case needsPassword
    case wrongPassword
    case failed(String)
  }

  // MARK: 名字和参数（纯函数）

  /// 「解压到这里」认的（扩展里抄了一份，FinderLinkTests 比对）
  nonisolated static let suffixes = [
    ".zip", ".7z", ".tar", ".tar.gz", ".tgz", ".tar.xz", ".txz", ".tar.bz2", ".tbz", ".tbz2", ".gz",
    ".bz2", ".rar", ".tar.lzma", ".tlz", ".tar.lz", ".tar.z", ".taz", ".cpio", ".cpgz", ".xar",
    ".xz", ".z", ".lz", ".lzma", ".aar", ".iso", ".dmg", ".cdr",
  ]

  /// RAR 的主头标着「分卷」吗（head：包开头的几十个字节）。RAR4：7 字节的签名后是主头（类型 0x73），标志第 0 位；
  /// RAR5：8 字节的签名后是 CRC32、头大小、头类型（1 = 主头）、头标志（第 0 位：后面跟附加区大小），再是归档标志，第 0 位。
  /// 都是变长整数。头加了密的 RAR5（主头前是类型 4）读不出来，算不是（tar 会说加了密）
  nonisolated static func isRARVolume(_ head: Data) -> Bool {
    let bytes = [UInt8](head.prefix(64))
    if bytes.starts(with: [0x52, 0x61, 0x72, 0x21, 0x1A, 0x07, 0x00]) {
      return bytes.count > 10 && bytes[9] == 0x73 && bytes[10] & 0x01 != 0
    }
    guard bytes.starts(with: [0x52, 0x61, 0x72, 0x21, 0x1A, 0x07, 0x01, 0x00]) else { return false }
    var index = 12
    func number() -> UInt64? {
      var value: UInt64 = 0
      var shift: UInt64 = 0
      while index < bytes.count, shift < 64 {
        let byte = bytes[index]
        index += 1
        value |= UInt64(byte & 0x7F) << shift
        if byte & 0x80 == 0 { return value }
        shift += 7
      }
      return nil
    }
    guard number() != nil, number() == 1, let flags = number() else { return false }
    if flags & 0x01 != 0, number() == nil { return false }
    return (number() ?? 0) & 0x01 != 0
  }

  /// 交给哪个系统工具解
  nonisolated enum Tool: Equatable {
    /// tar（zip、7z、rar、tar 一族、cpio、xar）
    case tar
    /// 只压了一个文件的流（不是 tar 包，tar 不认这种，实测）：gunzip / bunzip2 这类，「工具 -c 包 > 输出」
    case stream(String)
    /// 只压了一个文件的 .lzma：compression_tool（gunzip 不认）
    case lzma
    /// Apple Archive：aa extract
    case appleArchive
    /// ISO、DMG：hdiutil 挂上、拷出来（copyOutOfImage）
    case diskImage
  }

  nonisolated static func tool(for archive: URL) -> Tool {
    switch suffix(of: archive) {
    case ".bz2": .stream("/usr/bin/bunzip2")
    // Apple gzip 487 除了 gzip 还认 xz、lzip、compress（man gzip，实测）
    case ".gz", ".xz", ".z", ".lz": .stream("/usr/bin/gunzip")
    case ".lzma": .lzma
    case ".aar": .appleArchive
    case ".iso", ".dmg", ".cdr": .diskImage
    default: .tar
    }
  }

  /// 解单个文件的流：tool 是 .stream / .lzma 时给工具和参数（解到 output 这个文件）；别的是 nil。
  /// 流的写法交给 sh、参数按位置传：名字里有什么都不会被当成命令
  nonisolated static func singleFileCommand(_ archive: URL, to output: URL) -> (String, [String])? {
    let input = archive.path(percentEncoded: false)
    let target = output.path(percentEncoded: false)
    switch tool(for: archive) {
    case .stream(let tool):
      return ("/bin/sh", ["-c", "exec \"$0\" -c -- \"$1\" > \"$2\"", tool, input, target])
    case .lzma:
      return ("/usr/bin/compression_tool", ["-decode", "-a", "lzma", "-i", input, "-o", target])
    case .tar, .appleArchive, .diskImage: return nil
    }
  }

  /// 解 Apple Archive 的参数：杂文件同 tar 那边不要（「._」开头的 aa 只能按正则排，它自己打包也不生成这种，不排）
  nonisolated static func appleArchiveArguments(_ archive: URL, into folder: URL) -> [String] {
    [
      "extract", "-i", archive.path(percentEncoded: false), "-d",
      folder.path(percentEncoded: false),
      "-exclude-name", "__MACOSX", "-exclude-name", ".DS_Store",
    ]
  }

  /// tar 说这个 zip 的压缩方法是 Deflate64、不支持（「Unsupported ZIP compression method (9: deflation-64-bit)」）
  nonisolated static func needsUnzip(_ errors: String) -> Bool {
    errors.contains("deflation-64-bit")
  }

  /// 系统 unzip 解进 folder 的参数（Deflate64 的退路）：-o 不问覆盖（解进的是空的临时文件夹）、杂文件同 tar 那边不要
  /// （unzip 的 * 跨「/」）。不加 -q：密码不对时它在标准错误上说「skipping: x  incorrect password」，-q 连这句也不说（实测）。
  /// 密码照 tar 那边放在命令行上、没有也给一个（不给的话它说「unable to get password」，认不出是要密码，评审实测），
  /// 和 -P 连写（分开写时以「-」开头的密码被当成选项，评审实测）。archive：包的路径——unzip 把最后一段当通配符（* ? [ ]
  /// 会去匹配同一个文件夹里别的包，评审实测），调用方交一个名字干净的符号链接过来
  nonisolated static func unzipArguments(_ archive: URL, into folder: URL, password: String?)
    -> [String]
  {
    [
      "-o", "-P" + (password ?? "kitty-no-password"), archive.path(percentEncoded: false), "-x",
      "__MACOSX/*", "*/__MACOSX/*", "*.DS_Store", "._*", "*/._*", "-d",
      folder.path(percentEncoded: false),
    ]
  }

  /// 认得的扩展名里最长的那个（.tar.gz 不当成 .gz）；光有扩展名、前面没名字的不算
  nonisolated static func suffix(of url: URL) -> String? {
    let name = url.lastPathComponent.lowercased()
    return suffixes.filter { name.hasSuffix($0) && name.count > $0.count }
      .max { $0.count < $1.count }
  }

  nonisolated static func isArchive(_ url: URL) -> Bool { suffix(of: url) != nil }

  /// 解出来的文件夹叫什么：去掉扩展名（.tar.gz 整个去掉）
  nonisolated static func stem(of archive: URL) -> String {
    let name = archive.lastPathComponent
    guard let suffix = suffix(of: archive) else { return name }
    return String(name.dropLast(suffix.count))
  }

  /// 打出来的包叫什么：一样东西用它的名字，几样叫「归档」（同访达；跟界面语言）。名字太长的截短：加上扩展名、重名时的「 99」
  /// 还在 255 个字符以内（同 NewFile.freeName；不然白打完一整包、落不下来）
  nonisolated static func archiveName(for items: [URL], format: Format) -> String {
    var base =
      items.count == 1
      ? items[0].lastPathComponent
      : String(
        localized: "finder.archiveName", defaultValue: "归档",
        comment: "访达右键压缩几样东西时包的文件名（不含扩展名），同访达自己的「归档.zip」")
    while (base + " 99." + format.rawValue).utf16.count > 255 { base.removeLast() }
    return base + "." + format.rawValue
  }

  /// 包落在 folder 里叫什么：重名加「 2」。tar.gz、tar.xz 这类两段的扩展名，「 2」加在整个扩展名前面（「资料 2.tar.gz」）：
  /// FileMoves.freeName 只认最后一段扩展名（同访达拷贝时），会让成「资料.tar 2.gz」，再「解压到这里」就被当成只压了一个文件的 .gz
  nonisolated static func freeName(_ name: String, format: Format, in folder: URL) -> String {
    let parts = format.rawValue.split(separator: ".")
    guard parts.count == 2, name.hasSuffix("." + format.rawValue) else {
      return FileMoves.freeName(name, in: folder, used: [])
    }
    let last = "." + parts[1]
    return NewFile.freeName(String(name.dropLast(last.count))) {
      FileMoves.occupied(folder.appending(path: $0 + last))
    } + last
  }

  /// 映像的卷名：包名去掉扩展名。ISO 的卷名 tar 只收 32 个字节以内（多了报错、逗号会被当成选项的分隔，实测），截短、去掉逗号；
  /// 截完是空的叫「ISO」
  nonisolated static func volumeName(of archiveName: String, format: Format) -> String {
    var name = String(archiveName.dropLast(format.rawValue.count + 1))
    guard format == .iso else { return name }
    name = name.replacing(",", with: "").trimmingCharacters(in: .whitespaces)
    while name.utf8.count > 32 { name.removeLast() }
    return name.isEmpty ? "ISO" : name
  }

  /// 同名的（不分大小写、统一合成形式：解到 Mac 上会撞）第一个：包里只放得下一个
  nonisolated static func clash(in items: [URL]) -> String? {
    var seen = Set<String>()
    return items.first {
      !seen.insert(FileMoves.nameKey($0.lastPathComponent)).inserted
    }?.lastPathComponent
  }

  /// 打包、解包都不要的 Mac 杂文件
  nonisolated static let junk = ["__MACOSX", "._*", ".DS_Store"]

  /// 用户另加的跳过名单（设置里那一页拼成的一行字）：skipEntries 里不带毛病（skipProblem）的，最多 50 条
  /// （偏好是导入、同步来的，不信它）
  nonisolated static func skipNames(_ text: String) -> [String] {
    Array(skipEntries(text).filter { skipProblem($0) == nil }.prefix(50))
  }

  /// 那一行字拆成的每一条：全角半角逗号隔开、去掉两头空白、去掉空的和重复的；写错的也留着（设置页列出来、标橙，让人看到再删）
  nonisolated static func skipEntries(_ text: String) -> [String] {
    var entries: [String] = []
    for part in text.split(whereSeparator: { $0 == "," || $0 == "，" }) {
      let name = part.trimmingCharacters(in: .whitespaces)
      if !name.isEmpty, !entries.contains(name) { entries.append(name) }
    }
    return entries
  }

  /// 一条为什么不算（设置页上的橙字）：带「/」的不认（只认名字，Z2）、超过 100 个字的不收；nil = 照跳
  nonisolated static func skipProblem(_ name: String) -> String? {
    if name.contains("/") { return String(localized: "只认名字、不认路径") }
    if name.count > 100 { return String(localized: "超过 100 个字") }
    return nil
  }

  /// 不进去跳的包（扩展名）：App、框架、插件这类带签名的包，跳掉里面的东西就坏了。
  /// ponytail: 按扩展名认，没列的包（.rtfd、.photoslibrary 之类）里面照样跳；要按访达认的包算得自己走一遍目录，有人碰到再改
  nonisolated static let packages = [
    "app", "framework", "bundle", "plugin", "appex", "xpc", "kext", "systemextension",
  ]

  /// 找要跳的路径的 find 参数（在 roots 所在的文件夹里跑，roots 是「./名字」）：名字对上的打印出来、不进去；最外层（选中的那几样）
  /// 不算（-depth +0）；包不进去（先看名字：包自己叫名单里的名字照样跳）。名单里的 [ ] \ 转义掉，只有 * ? 是通配
  nonisolated static func skipFindArguments(_ names: [String], roots: [String]) -> [String] {
    let either = { (patterns: [String]) in
      patterns.enumerated().flatMap { ($0 == 0 ? [] : ["-o"]) + ["-name", $1] }
    }
    let escaped = names.map {
      $0.replacing("\\", with: "\\\\").replacing("[", with: "\\[").replacing("]", with: "\\]")
    }
    return roots + ["(", "-depth", "+0", "("] + either(escaped) + [
      ")", ")", "-prune", "-print0", "-o", "(",
    ]
      + either(packages.map { "*." + $0 }) + [")", "-type", "d", "-prune"]
  }

  /// 交给 tar 的一个确切路径（-X 的一行、解压时跟在 -- 后面的写法）：* ? [ ] \ 前面加反斜杠，不让它当通配；^ $ 也加
  /// （开头的 ^、结尾的 $ 会被当成锚点：「^Readme」解出了「Readme」，评审实测）
  nonisolated static func escapedForTar(_ path: String) -> String {
    var line = ""
    for character in path {
      if "\\*?[]^$".contains(character) { line.append("\\") }
      line.append(character)
    }
    return line
  }

  /// 这一次要跳的确切路径：每个文件夹里跑一次 find（另起进程），给回「./名字/…」和它的完整路径（量大小用）。名单空时不跑。
  /// ponytail: 名字里带换行的找到了也写不进 tar -X 的一行，照压不跳
  static func skipped(_ items: [URL], names: [String]) async -> [(relative: String, url: URL)] {
    guard !names.isEmpty else { return [] }
    var groups: [(folder: String, roots: [String])] = []
    for item in items {
      let folder = (FileMoves.plainPath(item) as NSString).deletingLastPathComponent
      let root = "./" + item.lastPathComponent
      if let index = groups.firstIndex(where: { $0.folder == folder }) {
        groups[index].roots.append(root)
      } else {
        groups.append((folder, [root]))
      }
    }
    var found: [(relative: String, url: URL)] = []
    for group in groups {
      guard
        let result = try? await Subprocess.run(
          "/usr/bin/find", skipFindArguments(names, roots: group.roots), captures: true,
          environment: ByteMeter.utf8Environment, quality: .userInitiated,
          directory: URL(filePath: group.folder, directoryHint: .isDirectory), stopsOnCancel: true)
      else { continue }
      for path in result.output.split(separator: "\0").map(String.init)
      where path.hasPrefix("./") && !path.contains("\n") {
        found.append((path, URL(filePath: group.folder + "/" + path.dropFirst(2))))
      }
    }
    return found
  }

  /// 压缩用 tar 的参数：按所在的文件夹分组，每组先「-C 文件夹」，再跟「./名字」（./ 开头的名字不会被当成选项，-s 再把它去掉；
  /// S：符号链接指向哪里不改）
  /// excludes：要跳的确切路径写成的文件（tar -X，见 skipped）；list：「-C 文件夹」「./名字」改从这个文件读（tar -T，见 nameList）；
  /// volume：ISO 的卷名（volumeName）。DMG 不走 tar（imageArguments）
  nonisolated static func compressArguments(
    _ items: [URL], format: Format, to archive: URL, excludes: URL? = nil, list: URL? = nil,
    level: Level = .normal, volume: String = "ISO", password: String? = nil
  ) -> [String] {
    var arguments = ["-c", "-v", "-f", archive.path(percentEncoded: false)]
    let level = format.levels.contains(level) ? level : .normal
    // tar 一族：格式用 tar 默认的（用得着才写 pax 头的 ustar）；扩展属性、ACL、文件标志不带（见文件头）
    let bare = ["--no-xattrs", "--no-acls", "--no-fflags"]
    var options: [String] = []
    let levelOption = { (name: String) in
      level.number.map { ["\(name):compression-level=\($0)"] } ?? []
    }
    switch format {
    case .zip:
      arguments += ["--format", "zip"]
      options = ["zip:hdrcharset=UTF-8"] + levelOption("zip")
      if let password {
        options.append("zip:encryption=aes256")
        arguments += ["--passphrase", password]
      }
    case .sevenZip:
      arguments += ["--format", "7zip"]
      options = ["7zip:compression=lzma2"] + levelOption("7zip")
    case .tarGz:
      arguments += ["-z"] + bare
      options = levelOption("gzip")
    case .tarBz2:
      arguments += ["-j"] + bare
      options = levelOption("bzip2")
    case .tarXz:
      arguments += ["-J"] + bare
      options = levelOption("xz")
    case .tar: arguments += bare
    // 带 Joliet 和 Rock Ridge（tar 的默认）：中文名、长名字、权限都在，Mac 和 Windows 都挂得上（实测 Mac）。iso-level 3：
    // 默认的 2 级单个文件最多 4 GB，大的 tar 只说一句「Ignore over … bytes file」就跳过、照样退出 0（评审实测）
    case .iso:
      arguments += ["--format", "iso9660"]
      options = ["iso9660:volume-id=" + volume, "iso9660:iso-level=3"]
    case .dmg: break
    }
    // 几个选项只能写成一个 --options、逗号隔开（实测）
    if !options.isEmpty { arguments += ["--options", options.joined(separator: ",")] }
    arguments += ["--no-mac-metadata", "-s", "|^\\./||S"]
    // Icon\r：给文件夹换过图标时访达放在里面的隐藏文件，图标在资源叉里，这几种包都不带，压进去只剩一个 0 字节的怪名字。
    // 解压时不跳：别家的包可能带着资源叉，解出来图标还在
    arguments += (junk + ["Icon\r"]).flatMap { ["--exclude", $0] }
    if let excludes { arguments += ["-X", excludes.path(percentEncoded: false)] }
    if let list { return arguments + ["-T", list.path(percentEncoded: false)] }
    var folder: String?
    for item in items {
      let parent = (FileMoves.plainPath(item) as NSString).deletingLastPathComponent
      if parent != folder {
        arguments += ["-C", parent]
        folder = parent
      }
      arguments.append("./" + item.lastPathComponent)
    }
    return arguments
  }

  /// 要压的几样写成 tar -T 的一份名单（一行一个，「-C」下一行是文件夹）。命令行参数会被 Process 拆开写法（27.3 实测），选中的
  /// 「한글」打进包里就是拆开的，发给 Windows 散架；名单里是盘上的字节。盘上合着、又拆得开的才用；名字、路径里带换行的写不成
  /// 一行，照旧走参数。names：各自在盘上的名字
  nonisolated static func nameList(_ items: [URL], names: [String]) -> String? {
    guard names.contains(where: FileMoves.isComposed) else { return nil }
    var lines: [String] = []
    var folder: String?
    for (item, name) in zip(items, names) {
      let parent = (FileMoves.plainPath(item) as NSString).deletingLastPathComponent
      if parent != folder {
        lines += ["-C", parent]
        folder = parent
      }
      lines.append("./" + name)
    }
    // 回车符 tar 也当换行（自定义图标的那个隐藏文件就叫「Icon\r」，2026-12-25 实测）
    guard !lines.contains(where: { $0.utf8.contains { $0 == 0x0A || $0 == 0x0D } }) else {
      return nil
    }
    return lines.joined(separator: "\n") + "\n"
  }

  /// 解压用 tar 的参数。没有密码也给一个：不给的话碰到加了密的条目，tar 从标准输入问、读到空的也一遍遍问
  nonisolated static func extractArguments(
    _ archive: URL, into folder: URL, gbk: Bool, password: String?
  ) -> [String] {
    var arguments = [
      "-x", "-v", "-f", archive.path(percentEncoded: false), "-C",
      folder.path(percentEncoded: false),
      "--passphrase", password ?? "kitty-no-password",
    ]
    if gbk { arguments += ["--options", "hdrcharset=GB18030"] }
    return arguments + junk.flatMap { ["--exclude", $0] }
  }

  /// 解压时 tar -v 报的条目（「x 路径」，文件夹带结尾的「/」）。按「\n」拆：名字里的 U+2028 这类 tar 原样打出来，
  /// 不能按 isNewline 拆。报错的那一行是「x 路径: 原因」，只在失败时有
  nonisolated static func extractedEntries(_ stderr: String) -> [String] {
    stderr.split(separator: "\n").compactMap { line in
      line.hasPrefix("x ") ? String(line.dropFirst(2)) : nil
    }
  }

  /// 不分大小写的盘上被顶掉的文件：按包里的先后，路径（不分大小写、不分合成形式，同 Mac 的盘）对得上、写法不一样的——
  /// 后来的文件盖掉前面的文件；后来的文件夹顶掉前面的文件（tar 先删文件再建文件夹）；文件夹之间合在一起、不算丢。
  /// 写法一模一样的不算（tar 包本来就是后一个为准）。给回被顶掉的文件，按包里的先后
  nonisolated static func caseClashes(_ entries: [String]) -> [String] {
    var occupant: [String: (name: String, folder: Bool)] = [:]
    var lost: [String] = []
    // cpio、xar 列文件夹不带结尾的「/」（评审实测）：下面还有条目的也算文件夹（按写法比，分大小写）
    var parents = Set<String>()
    for entry in entries {
      var path = entry.hasSuffix("/") ? String(entry.dropLast()) : entry
      while let slash = path.lastIndex(of: "/") {
        path = String(path[..<slash])
        parents.insert(path)
      }
    }
    for entry in entries {
      let name = entry.hasSuffix("/") ? String(entry.dropLast()) : entry
      let folder = entry.hasSuffix("/") || parents.contains(name)
      let key = FileMoves.nameKey(name)
      if let current = occupant[key], current.name != name, !current.folder,
        !lost.contains(current.name)
      {
        lost.append(current.name)
      }
      // 文件夹已经在了就还是它（它的写法留着）；别的情况换成这一个。同一个写法的文件后面又来一次：盘上是它最后那一份，
      // 按这个写法再解也只拿得到这一份，不算丢
      if !(folder && occupant[key]?.folder == true) {
        occupant[key] = (name, folder)
        if !folder { lost.removeAll { $0 == name } }
      }
    }
    return lost
  }

  /// 包里同一个名字的两种写法（「é」一个字符，或者 e 加一个重音符：Linux 上打的包、两边同步过来的文件夹会有）：Mac 的盘认成
  /// 同一个，后一个盖掉前一个。tar 报清单时把两种都打成拆开的，看不出来，得看 zip 中央目录里的名字。给回被盖掉的有几个
  /// （对标排查 plugins-A2）。ponytail: 只数出来照实说、不扔原包，不另存（tar 按名字只取得到其中一个）；tar 包分不清是两种
  /// 写法还是后来追加的更新，不管
  nonisolated static func formClashes(_ names: [String]) -> Int {
    var forms: [String: Set<[UInt8]>] = [:]  // 键按字符串比：本来就不分两种写法
    for name in names where !name.hasSuffix("/") && !name.utf8.allSatisfy({ $0 < 0x80 }) {
      let skipped = name.split(separator: "/").contains {
        $0 == "__MACOSX" || $0 == ".DS_Store" || $0.hasPrefix("._")
      }
      if !skipped { forms[name, default: []].insert(Array(name.utf8)) }
    }
    return forms.values.reduce(0) { $0 + $1.count - 1 }
  }

  /// 解好的名字合回原来的写法（对标排查 plugins-A4）：系统 tar 解出来的韩文、日文浊音、法文德文字母一律是拆开的，再发给 Windows
  /// 就散架。只改 zip 里原本就合着的那些名字；最外面那一层（跟着包的名字起的）看包自己的名字。从里往外改，所在的文件夹改完
  /// 把写权限、修改时间放回去（包里带的）。返回被另一种写法的同名文件盖掉的有几个（formClashes）
  @concurrent nonisolated static func recomposeNames(in placed: URL, from archive: URL, gbk: Bool)
    async -> Int
  {
    let entries = ZipNames.isZip(archive) ? ZipNames.entries(of: archive) ?? [] : []
    let names = entries.map { ZipNames.name(of: $0, charset: gbk ? .gb18030 : .utf8) }
    let composed = Set(
      names.flatMap { $0.split(separator: "/").map(String.init) }.filter(FileMoves.isComposed))
    let root = FileMoves.plainPath(placed)
    let manager = FileManager.default
    // 解出来的就是一个替身链接：不顺着它走进别的文件夹
    if !composed.isEmpty, (try? manager.destinationOfSymbolicLink(atPath: root)) == nil {
      let inside = manager.enumerator(atPath: root)?.allObjects as? [String] ?? []
      for path in inside.reversed() {
        let name = (path as NSString).lastPathComponent
        guard composed.contains(name), !FileMoves.isComposed(name) else { continue }
        let item = root + "/" + path
        let folder = (item as NSString).deletingLastPathComponent
        guard let old = try? manager.attributesOfItem(atPath: folder),
          let mode = old[.posixPermissions] as? Int, let modified = old[.modificationDate]
        else { continue }
        try? manager.setAttributes([.posixPermissions: mode | 0o200], ofItemAtPath: folder)
        FileMoves.recompose(item)
        try? manager.setAttributes(
          [.posixPermissions: mode, .modificationDate: modified], ofItemAtPath: folder)
      }
    }
    if !composed.isEmpty || FileMoves.nameOnDisk(archive).map(FileMoves.isComposed) == true {
      FileMoves.recompose(root)
    }
    return formClashes(names)
  }

  /// 被顶掉的几个分成几轮：同一轮里没有两个对得上，也没有一个在另一个「里面」（丢的文件 a 和丢的 A/b 一起解，
  /// A/b 会因为 a 是文件建不了文件夹，评审实测）。一般只有一轮
  nonisolated static func rounds(_ lost: [String]) -> [[String]] {
    var rounds: [[String]] = []
    let key = { (entry: String) in FileMoves.nameKey(entry) }
    let clash = { (a: String, b: String) in a == b || a.hasPrefix(b + "/") || b.hasPrefix(a + "/") }
    for entry in lost {
      let mine = key(entry)
      if let index = rounds.firstIndex(where: { round in
        !round.contains { clash(key($0), mine) }
      }) {
        rounds[index].append(entry)
      } else {
        rounds.append([entry])
      }
    }
    return rounds
  }

  /// 出错原因只看原因：-v 报的「x 路径」去掉，「x 路径: 原因」只留原因（文件名里的字别被当成原因认，比如叫 encrypted.txt 的文件）
  nonisolated static func extractErrors(_ stderr: String) -> String {
    stderr.split(separator: "\n").compactMap { line -> Substring? in
      guard line.hasPrefix("x ") else { return line }
      return line.range(of: ": ").map { line[$0.upperBound...] }
    }.joined(separator: "\n")
  }

  /// 压缩时读不到的那一样（tar 的标准错误里的「Can't open `x'」「x: Couldn't visit directory」「x: Cannot stat」），给名字和原因
  nonisolated static func unreadable(_ errors: String) -> (
    name: String, missing: Bool, denied: Bool
  )? {
    for line in errors.split(whereSeparator: \.isNewline) {
      var path: Substring?
      if let open = line.range(of: "Can't open `"),
        let close = line.range(of: "'", options: .backwards),
        open.upperBound <= close.lowerBound
      {
        path = line[open.upperBound..<close.lowerBound]
      } else if line.hasPrefix("tar: "),
        let end = line.range(of: ": Couldn't visit directory") ?? line.range(of: ": Cannot stat")
      {
        path = line[line.index(line.startIndex, offsetBy: 5)..<end.lowerBound]
      }
      guard let path, !path.isEmpty else { continue }
      return (
        (path as NSString).lastPathComponent, line.contains("No such file"),
        line.contains("Permission denied") || line.contains("Operation not permitted")
      )
    }
    return nil
  }

  /// 压缩失败，给人看的原因
  nonisolated static func packFailure(_ errors: String, format: Format) -> String {
    let problem = placeProblem(errors)
    if problem == .noSpace {
      return format == .sevenZip || format == .iso
        ? String(localized: "磁盘空间不够了（7z、ISO 还要先在启动盘上暂存一份）") : PlaceProblem.noSpace.text
    }
    if let item = unreadable(errors) {
      if item.missing { return String(localized: "「\(item.name)」不见了（压缩时被移走或改了名）") }
      return item.denied
        ? String(localized: "「\(item.name)」读不到（没有权限）") : String(localized: "「\(item.name)」读不到")
    }
    // 写不了包本身：tar 只说「Failed to open '包'」（实测），动手前已经看过一遍（unwritable），这里是做到一半才变的
    if errors.contains("Failed to open") { return PlaceProblem.noPermission.text }
    return problem?.text ?? String(localized: "有文件读不到（被移走、改名了，或者没有权限）")
  }

  /// 往 folder 里写不了时的原因（只读的盘、没有写权限）；写得了是 nil。动手之前看：不然白打完一整包才知道
  static func unwritable(_ folder: URL) -> String? {
    guard !FileManager.default.isWritableFile(atPath: folder.path(percentEncoded: false)) else {
      return nil
    }
    let readOnly =
      (try? folder.resourceValues(forKeys: [.volumeIsReadOnlyKey]))?.volumeIsReadOnly == true
    return readOnly ? PlaceProblem.readOnly.text : String(localized: "没有权限写这个位置")
  }

  /// 空间、权限这类和包本身无关的原因（压缩、解压都用）
  nonisolated enum PlaceProblem {
    case noSpace, readOnly, noPermission

    /// 给人看的
    var text: String {
      switch self {
      case .noSpace: String(localized: "磁盘空间不够了")
      case .readOnly: String(localized: "这个位置是只读的")
      case .noPermission: String(localized: "没有权限读写这个位置")
      }
    }
  }

  /// tar 的标准错误里认得出的空间、权限问题
  nonisolated static func placeProblem(_ error: String) -> PlaceProblem? {
    let known: [(String, PlaceProblem)] = [
      ("No space left", .noSpace),
      ("Read-only file system", .readOnly),
      ("Operation not permitted", .noPermission),
      ("Permission denied", .noPermission),
    ]
    return known.first { error.localizedCaseInsensitiveContains($0.0) }?.1
  }

  /// 解压失败，给人看的原因（tar 的标准错误里认得的说成中文）。password：给过密码——这时报「密码不对」，或者数据校验不对、
  /// 解不开（ZipCrypto 只校验一个字节，错的密码有 1/256 混过校验、解到一半才报这些，Kitty Box 实测）都算密码不对；
  /// 包不完整、不是压缩包这类照实说，不然输对了密码也一遍遍问。rar：只是数据加了密的 RAR，tar 不认密码、当成坏数据报
  /// （见文件头），认不出来的原因说「坏了，或者有密码」
  nonisolated static func outcome(ofFailure error: String, password: Bool, rar: Bool = false)
    -> Outcome
  {
    if let problem = placeProblem(error) { return .failed(problem.text) }
    // tar 说「Incorrect passphrase」，Deflate64 退路的 unzip 说「skipping: 名字  incorrect password」（只认行尾：名字里带这几个字的不算）
    if error.localizedCaseInsensitiveContains("Incorrect passphrase")
      || error.split(whereSeparator: \.isNewline).contains(where: {
        $0.trimmingCharacters(in: .whitespaces).hasSuffix("incorrect password")
      })
    {
      return password ? .wrongPassword : .needsPassword
    }
    // 带密码的映像：没给、给错了 hdiutil 都说「attach failed - Authentication error」（实测）
    if error.contains("Authentication error") { return password ? .wrongPassword : .needsPassword }
    if password,
      ["bad CRC", "decompression failed"].contains(where: error.localizedCaseInsensitiveContains)
    {
      return .wrongPassword
    }
    let incomplete = String(localized: "压缩包不完整，可能没下载完")
    let unknown = String(localized: "不是压缩包，或者是不支持的格式")
    let damaged = [
      ("ncrypt", String(localized: "这个包加了密码，这里只解得开 zip 和 dmg 的密码")),
      // 加了密的 Apple Archive（aa 说「Failed to create decryption stream」）
      ("decryption", String(localized: "这个包加了密码，这里只解得开 zip 和 dmg 的密码")),
      ("runcated", incomplete),
      ("nexpected end", incomplete),
      ("ends unexpectedly", incomplete),
      ("Unrecognized archive format", unknown),
      ("not in gzip format", unknown),
      ("is not a bzip2 file", unknown),
      ("image not recognized", unknown),
      // 映像已经被挂着（双击打开过）：27 上 attach 说 Resource busy / temporarily unavailable（评审实测）
      ("Resource busy", String(localized: "映像正打开着，先推出再解压")),
      ("temporarily unavailable", String(localized: "映像正打开着，先推出再解压")),
      ("empty image", String(localized: "映像里是空的")),
      ("no mountable file systems", String(localized: "映像里没有能挂上的卷")),
    ]
    return .failed(
      damaged.first { error.localizedCaseInsensitiveContains($0.0) }?.1
        ?? (rar
          ? String(localized: "压缩包可能坏了，或者加了密码（RAR 的密码这里解不开）")
          : String(localized: "压缩包可能坏了")))
  }

  // MARK: 压缩

  /// DMG 用 hdiutil 的参数：级别对应 ULFO（lzfse）/ ULMO（lzma）；APFS（15 起都认）。27 上它在标准错误里说一句「hdiutil create
  /// 过时了，用 diskutil image create」（15 上没有 diskutil image，ByteMeter.errors 滤掉这句）：以后系统真去掉了再换。
  /// 每一样一个 -srcfolder（文件也行，实测）
  nonisolated static func imageArguments(
    _ items: [URL], to image: URL, volume: String, level: Level, encrypted: Bool = false
  ) -> [String] {
    let format: [String] =
      switch level {
      // 「更快」DMG 不给（Format.levels），万一传进来照标准
      case .fast, .normal: ["-format", "ULFO"]
      case .small: ["-format", "ULMO"]
      }
    return ["create", "-fs", "APFS", "-volname", volume] + format
      + (encrypted ? ["-encryption", "AES-256", "-stdinpass"] : [])
      + items.flatMap { ["-srcfolder", FileMoves.plainPath($0)] }
      + ["-o", image.path(percentEncoded: false)]
  }

  /// `hdiutil info -plist` 里映像文件的路径带着 marker（临时文件夹的「/.kitty-<UUID>/」，独一份）的那几个映像：每个给整块的那个设备
  /// （卸它就整个卸掉；实体的顺序不定，第一个有时是分区，取名字最短的那个，实测）
  nonisolated static func attachedDevices(_ info: Data, containing marker: String) -> [String] {
    guard
      let plist = try? PropertyListSerialization.propertyList(from: info, format: nil)
        as? [String: Any],
      let images = plist["images"] as? [[String: Any]]
    else { return [] }
    return images.compactMap { image in
      guard (image["image-path"] as? String)?.contains(marker) == true,
        let entities = image["system-entities"] as? [[String: Any]]
      else { return nil }
      return entities.compactMap { $0["dev-entry"] as? String }.min { $0.count < $1.count }
    }
  }

  /// 做 DMG 没做完（停了、出错）：hdiutil 自己会卸掉它挂着的临时映像（SIGTERM 后约 1.5 秒退出，被 SIGKILL 时 diskimages-helper
  /// 也会卸，实测），但卸完之前把临时文件夹删了，映像会一直挂着、卸不掉（实测）。删之前看一遍，还挂着的强制卸掉
  static func detachImages(containing marker: String) async {
    guard
      let info = try? await Subprocess.run("/usr/bin/hdiutil", ["info", "-plist"], captures: true)
    else { return }
    for device in attachedDevices(Data(info.output.utf8), containing: marker) {
      _ = try? await Subprocess.run("/usr/bin/hdiutil", ["detach", "-force", device])
    }
  }

  /// 打一个包：先写到 archive 旁边的隐藏临时名，打完落到 archive（重名换「 2」）
  /// skip：另外跳过的名字（skipNames 收拾过的）；只压一个包走 ditto、做 DMG 时不用
  static func pack(
    _ items: [URL], format: Format, to archive: URL, skip: [String] = [], level: Level = .normal,
    password: String? = nil, report: @escaping FileMoves.Report = { _, _ in }
  ) async -> Outcome {
    let temporary = FileMoves.temporary(in: archive.deletingLastPathComponent())
    // DMG：hdiutil 会给输出补上「.dmg」，临时名的账只认「.kitty-<UUID>」，所以临时名是个文件夹、映像写在它里面
    let image = format == .dmg
    let output = image ? temporary.appending(path: archive.lastPathComponent) : temporary
    if image,
      (try? FileManager.default.createDirectory(at: temporary, withIntermediateDirectories: false))
        == nil
    {
      FileMoves.release(temporary)
      return .failed(PlaceProblem.noPermission.text)
    }
    let package = Self.isWholePackage(items, format: format, password: password)
    // 进度（ByteMeter）：一共多大先数好；tar -v 每开始一个文件报「a 名字」，名字按它所在的文件夹拼回去看多大；
    // ditto -V 每打完一个报「N bytes for 名字」
    let excluded = package || image ? [] : await skipped(items, names: skip)
    let excludes =
      excluded.isEmpty
      ? nil
      : FileManager.default.temporaryDirectory.appending(path: "kitty-skip-\(UUID().uuidString)")
    // 名字照盘上的写法交给 tar（见 nameList）；跳过的那几条开头也得是同一种写法，tar 按字节比
    let roots =
      package || image ? [] : items.map { FileMoves.nameOnDisk($0) ?? $0.lastPathComponent }
    let list = nameList(items, names: roots).map { text in
      let url = FileManager.default.temporaryDirectory.appending(
        path: "kitty-names-\(UUID().uuidString)")
      try? Data(text.utf8).write(to: url)
      return url
    }
    defer { if let list { try? FileManager.default.removeItem(at: list) } }
    if let excludes {
      let lines = excluded.map { path in
        guard list != nil, let root = roots.first(where: { path.relative.hasPrefix("./\($0)/") })
        else { return escapedForTar(path.relative) + "\n" }
        return escapedForTar("./\(root)/" + path.relative.dropFirst(root.count + 3)) + "\n"
      }
      try? Data(lines.joined().utf8).write(to: excludes)
    }
    defer { if let excludes { try? FileManager.default.removeItem(at: excludes) } }
    let total = await ByteMeter.sizes(of: items).reduce(0, +)
    let meter = ByteMeter(
      total: max(total - (await ByteMeter.sizes(of: excluded.map(\.url)).reduce(0, +)), 0))
    var parents: [String: String] = [:]
    for item in items {
      parents[item.lastPathComponent] =
        (FileMoves.plainPath(item) as NSString).deletingLastPathComponent
    }
    let size = { (name: String) -> Int64? in
      parents[String(name.prefix { $0 != "/" })].flatMap { ByteMeter.fileSize($0 + "/" + name) }
    }
    let watch = { (pid: pid_t, lines: String) in
      meter.feed(lines, size: size)
      let value = meter.value(current: ByteMeter.reading(pid: pid))
      report(meter.fraction(value), meter.detail(value))
    }
    let volume = volumeName(of: archive.lastPathComponent, format: format)
    let result: Subprocess.Result? =
      if package {
        try? await Subprocess.run(
          "/usr/bin/ditto",
          [
            "-c", "-k", "-V", "--sequesterRsrc", "--keepParent",
          ] + (level.number.map { ["--zlibCompressionLevel", "\($0)"] } ?? []) + [
            items[0].path(percentEncoded: false), temporary.path(percentEncoded: false),
          ], captures: true, quality: .userInitiated, stopsOnCancel: true, watch: watch)
      } else if image {
        try? await Subprocess.run(
          "/usr/bin/hdiutil",
          imageArguments(
            items, to: output, volume: volume, level: level, encrypted: password != nil),
          captures: true, quality: .userInitiated, stopsOnCancel: true, watch: watch,
          input: password.map { Data($0.utf8) })
      } else {
        try? await Subprocess.run(
          "/usr/bin/tar",
          compressArguments(
            items, format: format, to: temporary, excludes: excludes, list: list, level: level,
            volume: volume, password: password),
          captures: true,
          environment: ByteMeter.utf8Environment, quality: .userInitiated, stopsOnCancel: true,
          watch: watch)
      }
    let failure: Outcome
    if Task.isCancelled {
      failure = .stopped
    } else if let result, result.status != 0 {
      failure = .failed(packFailure(ByteMeter.errors(result.error), format: format))
    } else if result == nil {
      failure = .failed(String(localized: "系统的工具没能运行"))
    } else if result?.error.contains("Ignore over") == true {
      // tar 跳过了放不下的大文件却照样退出 0（iso-level 3 之后不该再有，兜底）
      failure = .failed(String(localized: "有文件太大，这种格式放不下"))
    } else if let placed = FileMoves.land(output, at: archive) {
      if image { await FileMoves.discard(temporary) } else { FileMoves.release(temporary) }
      // 包的名字跟着原件起：原件的名字是合着的，它也合着（FileMoves.recompose）
      FileMoves.recompose(
        FileMoves.plainPath(placed), like: items.first.flatMap(FileMoves.nameOnDisk))
      return .done(placed)
    } else {
      failure = .failed(String(localized: "没能放到旁边"))
    }
    if image { await detachImages(containing: "/" + temporary.lastPathComponent + "/") }
    await FileMoves.discard(temporary)
    return failure
  }

  /// 打好包、要的话把原件移到废纸篓之后的结果：trashed 是（废纸篓里的位置，原来的位置），kept 是原件没（全）动的原因
  struct Packed {
    var outcome: Outcome
    var trashed: [(URL, URL)] = []
    var kept: String?
  }

  /// 检查包能完整解开：解到 /dev/null（zip 的 CRC、7z 的解压出错都认得出来，坏包退出 1，实测）；DMG 用 hdiutil verify
  static func verify(_ archive: URL, format: Format, password: String?) async -> Bool {
    let path = archive.path(percentEncoded: false)
    let result =
      format == .dmg
      ? try? await Subprocess.run(
        "/usr/bin/hdiutil",
        ["verify", "-quiet"] + (password == nil ? [] : ["-stdinpass"]) + [path],
        quality: .userInitiated, stopsOnCancel: true, input: password.map { Data($0.utf8) })
      : try? await Subprocess.run(
        "/usr/bin/tar", ["-x", "-O", "-f", path] + (password.map { ["--passphrase", $0] } ?? []),
        quality: .userInitiated, stopsOnCancel: true)
    return result?.status == 0 && !Task.isCancelled
  }

  /// 只压一个包（.app 这类）、没密码：走 ditto 整个打，不用「压缩时跳过」名单（有密码的不走 ditto：它不会加密）
  nonisolated static func isWholePackage(_ items: [URL], format: Format, password: String?) -> Bool
  {
    format == .zip && items.count == 1 && password == nil
      && (try? items[0].resourceValues(forKeys: [.isPackageKey]))?.isPackage == true
  }

  /// 打一个包；trash：打好、检查过了再把原件一样一样移到废纸篓（拍板 U5 U6）
  static func packChecked(
    _ items: [URL], format: Format, to archive: URL, skip: [String], level: Level,
    password: String?, trash: Bool, report: @escaping FileMoves.Report
  ) async -> Packed {
    let outcome = await pack(
      items, format: format, to: archive, skip: skip, level: level, password: password,
      report: report)
    guard trash, case .done(let url, _, _) = outcome else { return Packed(outcome: outcome) }
    let stopped = String(localized: "停了，原件没动")
    if Task.isCancelled { return Packed(outcome: outcome, kept: stopped) }
    // 包落在了要移走的原件里面、原件之间一个在另一个里面（列表视图里同时选了文件夹和它里面的东西）：移原件会把包一起带走（评审实测）
    if tangled(items, archive: url) {
      return Packed(outcome: outcome, kept: String(localized: "压缩包在要移走的文件夹里面，原件没动"))
    }
    // 「压缩时跳过」名单里的东西不在包里：原件一起进废纸篓，清空后就没了。DMG、只压一个包时不用这张名单、全都在包里，
    // 不查（第七轮体检 U10：原来照查，误报「有没放进包里的」、原件不移）
    if !skip.isEmpty, format != .dmg,
      !Self.isWholePackage(items, format: format, password: password),
      !(await skipped(items, names: skip)).isEmpty
    {
      return Packed(outcome: outcome, kept: String(localized: "有按「压缩时跳过」没放进包里的，原件没动"))
    }
    report(nil, String(localized: "正在检查压缩包"))
    guard await verify(url, format: format, password: password) else {
      return Packed(
        outcome: outcome,
        kept: Task.isCancelled ? stopped : String(localized: "压缩包没通过检查，原件没动"))
    }
    var trashed: [(URL, URL)] = []
    for item in items {
      var landed: NSURL?
      if (try? FileManager.default.trashItem(at: item, resultingItemURL: &landed)) != nil,
        let landed
      {
        trashed.append((landed as URL, item))
      }
    }
    let left = items.count - trashed.count
    return Packed(
      outcome: outcome, trashed: trashed,
      kept: left > 0 ? String(localized: "有 \(left) 样没能移到废纸篓") : nil)
  }

  /// 包落在了某一样原件里面，或者原件之间一个在另一个里面
  nonisolated static func tangled(_ items: [URL], archive: URL) -> Bool {
    let paths = items.map { FileMoves.plainPath($0) }
    let target = FileMoves.plainPath(archive)
    return paths.contains { target.hasPrefix($0 + "/") }
      || paths.contains { outer in paths.contains { $0 != outer && $0.hasPrefix(outer + "/") } }
  }

  /// 「放回原件」：从废纸篓挪回原处（不覆盖：原处又有了同名的就加「 2」，同「放回压缩包」）
  private static func putBackOriginals(_ moved: [(URL, URL)], island: Island?) -> Island.Action {
    Island.Action("放回原件") {
      let back = moved.filter { trash, original in
        FileMoves.occupied(trash) && FileMoves.land(trash, at: original) != nil
      }.count
      if back == moved.count {
        island?.show("已放回原件", detail: "\(back) 样", tone: .info)
      } else {
        island?.show(
          "没能全部放回", detail: "放回了 \(back) 样；别的不在废纸篓里了，或者原来的文件夹写不了", tone: .warning)
      }
    }
  }

  /// 「其他格式和选项…」：先问（CompressOptions），再照选的压
  static func compressWithOptions(_ files: [URL], island: Island?) {
    guard let choice = CompressOptions.ask(for: files) else { return }
    if choice.separately, files.count > 1 {
      compressEach(
        files, format: choice.format, level: choice.level, password: choice.password,
        trash: choice.trashOriginals, island: island)
    } else {
      compress(
        files, format: choice.format, level: choice.level, password: choice.password,
        trash: choice.trashOriginals, island: island)
    }
  }

  /// 选中的、还在的（同一样只算一次）
  private static func present(_ files: [URL]) -> [URL] {
    var items: [URL] = []
    for file in files where FileMoves.occupied(file) {
      let path = FileMoves.plainPath(file)
      if !items.contains(where: { FileMoves.plainPath($0) == path }) { items.append(file) }
    }
    return items
  }

  /// 所在的文件夹
  private static func parent(of item: URL) -> URL {
    URL(
      filePath: (FileMoves.plainPath(item) as NSString).deletingLastPathComponent,
      directoryHint: .isDirectory)
  }

  /// 分别压缩每一项（「其他格式和选项…」里勾了）：一样一个包、放在它旁边（into：都放到这个文件夹），排成一批——一个「停止」
  /// 停下后面所有的；有放不下的位置就整批先说一声，换了地方整批重做（评审：一样一批时停不住、只重做得了最后一样）
  static func compressEach(
    _ files: [URL], format: Format, level: Level, password: String? = nil, trash: Bool = false,
    island: Island?, into: URL? = nil
  ) {
    let items = present(files)
    guard !items.isEmpty else {
      island?.show("没有压缩", detail: "选中的东西不在了", tone: .warning)
      return
    }
    let folders = items.map { into ?? parent(of: $0) }
    if let blocked = folders.first(where: { unwritable($0) != nil }),
      let reason = unwritable(blocked)
    {
      island?.show(
        "没有压缩", detail: "\(reason)", tone: .warning,
        actions: elsewhere(than: blocked, verb: .compress) { place in
          compressEach(
            items, format: format, level: level, password: password, trash: trash, island: island,
            into: place)
        })
      return
    }
    let skip = skipNames(UserDefaults.standard.string(forKey: Prefs.finderCompressSkip) ?? "")
    FileMoves.enqueue(
      "正在分别压缩 \(items.count) 项…", detail: ByteMeter.preparing, island: island
    ) { report in
      var packs: [Packed] = []
      for (index, item) in items.enumerated() where !Task.isCancelled {
        let folder = folders[index]
        let name = archiveName(for: [item], format: format)
        packs.append(
          await packChecked(
            [item], format: format,
            to: folder.appending(path: freeName(name, format: format, in: folder)),
            skip: skip, level: level, password: password, trash: trash
          ) { fraction, detail in
            report(fraction, "\(index + 1)/\(items.count) · \(detail)")
          })
      }
      return packs
    } finish: { packs in
      reportEach(packs, total: items.count, island: island)
    }
  }

  /// 分别压缩完说一声：都好了、停了（做好了几个）、有没成的（第一个的原因）、原件移到了废纸篓（能放回）
  private static func reportEach(_ packs: [Packed], total: Int, island: Island?) {
    let outcomes = packs.map(\.outcome)
    let made = outcomes.compactMap { outcome -> URL? in
      if case .done(let url, _, _) = outcome { url } else { nil }
    }
    let reveal = Island.Action("在访达中显示", opens: true) {
      NSWorkspace.shared.activateFileViewerSelecting(made)
    }
    let originals = packs.flatMap(\.trashed)
    let kept = packs.compactMap(\.kept).first
    let actions =
      (made.isEmpty ? [] : [reveal])
      + (originals.isEmpty ? [] : [putBackOriginals(originals, island: island)])
    let reason = outcomes.firstNonNil { outcome -> String? in
      if case .failed(let reason) = outcome { reason } else { nil }
    }
    if outcomes.contains(.stopped) || outcomes.count < total {
      // 可选参数里的三目只抽得到第一个分支：先放进不是可选的 let
      let detail: LocalizedStringResource =
        originals.isEmpty ? "做好了 \(made.count) 个" : "做好了 \(made.count) 个 · 做好的那几样原件移到了废纸篓"
      island?.show("已停止压缩", detail: detail, tone: .info, actions: actions)
    } else if let reason {
      let detail: LocalizedStringResource =
        originals.isEmpty
        ? "\(made.count) 个做好了，\(total - made.count) 个没成：\(reason)"
        : "\(made.count) 个做好了（原件移到了废纸篓），\(total - made.count) 个没成：\(reason)"
      island?.show("没能全部压缩", detail: detail, tone: .warning, actions: actions)
    } else if let kept {
      island?.show(
        "已分别压缩", detail: "\(made.count) 个压缩包 · \(kept)", tone: .warning, actions: actions)
    } else if !originals.isEmpty {
      island?.show("已分别压缩", detail: "\(made.count) 个压缩包 · 原件移到了废纸篓", actions: actions)
    } else {
      island?.show("已分别压缩", detail: "\(made.count) 个压缩包", actions: actions)
    }
  }

  /// into：放到哪个文件夹（nil = 第一样所在的文件夹；放不下时刘海岛上换的地方）；done：做好了由它说（刘海岛的暂存架），没成的
  /// 照旧在这里说
  static func compress(
    _ files: [URL], format: Format, level: Level = .normal, password: String? = nil,
    trash: Bool = false, island: Island?, into: URL? = nil, done: ((URL) -> Void)? = nil
  ) {
    let items = present(files)
    guard let first = items.first else {
      island?.show("没有压缩", detail: "选中的东西不在了", tone: .warning)
      return
    }
    if let name = clash(in: items) {
      island?.show(
        "没有压缩", detail: "「\(name)」有不止一个（在不同的文件夹里），包里只放得下一个", tone: .warning)
      return
    }
    let folder =
      into
      ?? URL(
        filePath: (FileMoves.plainPath(first) as NSString).deletingLastPathComponent,
        directoryHint: .isDirectory)
    if let reason = unwritable(folder) {
      let chosen = items
      island?.show(
        "没有压缩", detail: "\(reason)", tone: .warning,
        actions: elsewhere(than: folder, verb: .compress) { place in
          compress(
            chosen, format: format, level: level, password: password, trash: trash,
            island: island, into: place, done: done)
        })
      return
    }
    let name = archiveName(for: items, format: format)
    let skip = skipNames(UserDefaults.standard.string(forKey: Prefs.finderCompressSkip) ?? "")
    FileMoves.enqueue("正在压缩成「\(name)」…", detail: ByteMeter.preparing, island: island) {
      report in
      await packChecked(
        items, format: format,
        to: folder.appending(path: freeName(name, format: format, in: folder)), skip: skip,
        level: level, password: password, trash: trash, report: report)
    } finish: { packed in
      if let done, case .done(let url, _, _) = packed.outcome { return done(url) }
      report(
        packed.outcome, verb: .compress, island: island, originals: packed.trashed,
        kept: packed.kept)
    }
  }

  // MARK: 解压

  /// 解一个包到它旁边（into：另放到哪个文件夹）
  static func unpack(
    _ archive: URL, password: String?, gbk: Bool, into: URL? = nil,
    report: @escaping FileMoves.Report = { _, _ in }
  ) async -> Outcome {
    let manager = FileManager.default
    // 进度：压缩包读到第几个字节 ÷ 包有多大（ByteMeter，看子进程开着的那个包）
    let meter = ByteMeter(
      total: Int64((try? archive.resourceValues(forKeys: [.fileSizeKey]).fileSize) ?? 0))
    let name = archive.lastPathComponent
    let watch = { (pid: pid_t, _: String) in
      let value = meter.archiveValue(ByteMeter.reading(pid: pid, named: name))
      report(meter.fraction(value), meter.detail(value))
    }
    let parent = into ?? archive.deletingLastPathComponent()
    var work = FileMoves.temporary(in: parent)
    guard (try? manager.createDirectory(at: work, withIntermediateDirectories: false)) != nil else {
      FileMoves.release(work)
      return .failed(String(localized: "没有权限写这个位置"))
    }
    var result: Subprocess.Result?
    let output = work.appending(path: stem(of: archive))
    let kind = tool(for: archive)
    if let (tool, arguments) = singleFileCommand(archive, to: output) {
      // 解到临时文件夹里一个和包同名（去掉 .gz）的文件
      result = try? await Subprocess.run(
        tool, arguments, captures: true, quality: .userInitiated, stopsOnCancel: true, watch: watch)
      // 包末尾有补零 / 垃圾时 gunzip 解完整了、只说一句「trailing garbage ignored」、退出码 2（评审实测）：算成了
      if var finished = result, finished.status == 2,
        case let lines = finished.error.split(whereSeparator: \.isNewline), !lines.isEmpty,
        lines.allSatisfy({ $0.hasSuffix("trailing garbage ignored") })
      {
        finished.status = 0
        result = finished
      }
      // gunzip、compression_tool 不管「从网上下载」的隔离标记（tar、unzip、aa 会）：照包上的给解出来的那个也带上
      if result?.status == 0,
        let quarantine = try? archive.resourceValues(forKeys: [.quarantinePropertiesKey])
          .quarantineProperties
      {
        var file = output
        var values = URLResourceValues()
        values.quarantineProperties = quarantine
        try? file.setResourceValues(values)
      }
    } else if kind == .appleArchive {
      result = try? await Subprocess.run(
        "/usr/bin/aa", appleArchiveArguments(archive, into: work), captures: true,
        quality: .userInitiated, stopsOnCancel: true, watch: watch)
    } else if kind == .diskImage {
      result = await copyOutOfImage(archive, into: work, password: password, report: report)
    } else {
      result = try? await Subprocess.run(
        "/usr/bin/tar", extractArguments(archive, into: work, gbk: gbk, password: password),
        captures: true, environment: ByteMeter.utf8Environment, quality: .userInitiated,
        stopsOnCancel: true, watch: watch)
      // Deflate64 的 zip：tar 解了一部分就停了，清空临时文件夹换系统的 unzip 整个再解（见文件头）
      if let failed = result, failed.status != 0, !Task.isCancelled,
        needsUnzip(extractErrors(failed.error))
      {
        await FileMoves.discard(work)
        work = FileMoves.temporary(in: parent)
        // 交给 unzip 的是临时文件夹里一个名字干净的符号链接（见 unzipArguments）；进度另起一份（tar 那一遍已经把进度推上去了）
        let link = FileManager.default.temporaryDirectory.appending(
          path: "kitty-unzip-\(UUID().uuidString).zip")
        let again = ByteMeter(total: meter.total)
        if (try? manager.createDirectory(at: work, withIntermediateDirectories: false)) == nil {
          result = Subprocess.Result(status: 1, error: "Permission denied")
        } else if (try? manager.createSymbolicLink(at: link, withDestinationURL: archive)) == nil {
          result = nil
        } else {
          // 退出 1 也算没成：密码不对时它跳过那几个文件、退出 1，跳过「../」这类也是 1（实测）——和 tar 一样不收
          result = try? await Subprocess.run(
            "/usr/bin/unzip", unzipArguments(link, into: work, password: password),
            captures: true, quality: .userInitiated, stopsOnCancel: true,
            watch: { pid, _ in
              let value = again.archiveValue(ByteMeter.reading(pid: pid, named: name))
              report(again.fraction(value), again.detail(value))
            })
          try? manager.removeItem(at: link)
        }
      }
    }
    var renamed: [String] = []
    var unsaved = 0
    let caseSensitive =
      (try? work.resourceValues(forKeys: [.volumeSupportsCaseSensitiveNamesKey]))?
      .volumeSupportsCaseSensitiveNames == true
    // 只差大小写的只认 tar 报出来的清单。ponytail：unzip 退路、aa 不报清单，碰上了盘上只留下一个、照样算解完（开着「解压后
    // 移到废纸篓」时包也会被移走，废纸篓里还在）；真碰上再让它们也列清单
    if let result, result.status == 0, !Task.isCancelled, kind == .tar, !caseSensitive {
      let lost = caseClashes(extractedEntries(result.error))
      if !lost.isEmpty {
        (renamed, unsaved) = await recover(
          lost, from: archive, into: work, gbk: gbk, password: password, watch: watch)
      }
    }
    let failure: Outcome
    if Task.isCancelled {
      failure = .stopped
    } else if let result, result.status != 0 {
      failure = outcome(
        ofFailure: extractErrors(result.error), password: password != nil,
        rar: suffix(of: archive) == ".rar")
    } else if result == nil {
      failure = .failed(String(localized: "系统的工具没能运行"))
    } else if let placed = settle(work, stem: stem(of: archive), in: parent) {
      FileMoves.release(work)
      unsaved += await recomposeNames(in: placed, from: archive, gbk: gbk)
      return .done(placed, renamed: renamed, unsaved: unsaved)
    } else {
      failure = .failed(String(localized: "没能放到压缩包旁边"))
    }
    await FileMoves.discard(work)
    return failure
  }

  // MARK: 映像（ISO、DMG）

  /// hdiutil 挂、卸映像时说的话里不算原因的：27 上每次都说一句「过时了，用 diskutil image attach」（15 上还没有那个命令）
  nonisolated static func imageErrors(_ stderr: String) -> String {
    stderr.split(whereSeparator: \.isNewline).filter { !$0.contains("deprecated") }
      .joined(separator: "\n")
  }

  /// `hdiutil attach -plist` / `hdiutil info -plist` 里挂载点带着 marker（这次挂载用的临时文件夹名，独一份）的映像：每个给整块的
  /// 设备（卸它整个卸掉；实体的顺序不定，取名字最短的那个，实测第一个有时是分区）和挂在了哪几处。只认挂在自己临时文件夹下面的：
  /// 映像早已被用户挂着时，别处那份不拷、更不卸（评审）
  nonisolated static func mounted(_ plist: Data, under marker: String) -> [(
    device: String, points: [String]
  )] {
    guard
      let info = try? PropertyListSerialization.propertyList(from: plist, format: nil)
        as? [String: Any]
    else { return [] }
    // attach 给的是一个映像的 system-entities，info 给的是 images 里每个映像各一份
    let groups =
      (info["images"] as? [[String: Any]])?.compactMap { $0["system-entities"] as? [[String: Any]] }
      ?? [(info["system-entities"] as? [[String: Any]]) ?? []]
    return groups.compactMap { entities in
      let points = entities.compactMap { $0["mount-point"] as? String }.filter {
        $0.contains(marker)
      }
      guard !points.isEmpty,
        let device = entities.compactMap({ $0["dev-entry"] as? String }).min(by: {
          $0.count < $1.count
        })
      else { return nil }
      return (device, points)
    }
  }

  /// 这次运行里正在用的挂载（临时文件夹名）：启动时扫上次的残留，别把正在拷的卸了
  static var activeMounts = Set<String>()

  /// 卸掉挂在 marker 这个临时文件夹下面的映像（卸不掉——访达、聚焦正好在读——再强制）；activeMounts 里的跳过
  static func detachMounts(under marker: String) async {
    guard
      let info = try? await Subprocess.run("/usr/bin/hdiutil", ["info", "-plist"], captures: true)
    else { return }
    for image in mounted(Data(info.output.utf8), under: marker)
    where !image.points.contains(where: { point in activeMounts.contains { point.contains($0) } }) {
      let detached = try? await Subprocess.run(
        "/usr/bin/hdiutil", ["detach", "-quiet", image.device])
      if detached?.status != 0 {
        _ = try? await Subprocess.run(
          "/usr/bin/hdiutil", ["detach", "-quiet", "-force", image.device])
      }
    }
  }

  /// 临时目录里本 App 的挂载点文件夹（上次没收尾留下的；正在解的那几个也在里面，调用方按 activeMounts 去掉）
  static func leftoverMounts() -> [URL] {
    let temporary = FileManager.default.temporaryDirectory
    let names =
      (try? FileManager.default.contentsOfDirectory(atPath: temporary.path(percentEncoded: false)))
      ?? []
    return names.filter { $0.hasPrefix(mountPrefix) }.map { temporary.appending(path: $0) }
  }

  /// 挂载用的临时文件夹名的开头（带 bundle id：Dev 版、正式版同时开着时各认各的；启动时按它扫一遍上次没卸掉的）
  nonisolated static var mountPrefix: String {
    "kitty-mount-\(Bundle.main.bundleIdentifier ?? "kitty")-"
  }

  /// 系统在卷的根上放的杂东西（不拷）：装 App 的映像的背景图和卷图标，聚焦、访达、文件系统自己的记录
  nonisolated static let volumeJunk: Set<String> = [
    ".background", ".DS_Store", ".VolumeIcon.icns", ".fseventsd", ".Trashes", ".Spotlight-V100",
    ".TemporaryItems", ".apdisk", ".HFS+ Private Directory Data\r", ".journal",
    ".journal_info_block", ".DocumentRevisions-V100", ".disk_label", ".disk_label_2x",
  ]

  /// 卷最上层要拷出来的：除了系统放的杂东西（volumeJunk）和指到卷外面的替身（装 App 的映像里指向 /Applications 的那个，写的是
  /// 绝对路径），别的都拷——隐藏的、相对的替身都是用户的东西（评审：一律跳过隐藏的会丢 .git、.env）
  nonisolated static func itemsToCopy(in volume: URL) -> [URL] {
    let manager = FileManager.default
    let names = (try? manager.contentsOfDirectory(atPath: volume.path(percentEncoded: false))) ?? []
    return names.sorted().filter { name in
      guard !volumeJunk.contains(name) else { return false }
      let target = try? manager.destinationOfSymbolicLink(
        atPath: volume.appending(path: name).path(percentEncoded: false))
      return target?.hasPrefix("/") != true
    }.map { volume.appending(path: $0) }
  }

  /// ISO、DMG：只读挂上（不进访达侧边栏、不开窗口、不先校验），把挂上的卷最上层要拷的（itemsToCopy）一样一样拷进 work
  /// （几个卷时各拷进一个用卷名命名的文件夹），拷出来的给自己加上写权限（ISO 里全是只读的），最后卸掉。密码走标准输入
  /// （-stdinpass：没加密的映像不管它，实测）。拷出来的自动带着包的隔离标记（挂上的卷标着 quarantine，ditto 拷出来就带上，实测）。
  /// 卸的时候按挂载点里这次的名字在系统挂着的映像里找（detachMounts）：被停时 hdiutil 被杀了、挂载由系统在后台做完的、hdiutil 给的
  /// 结果读不出来的也找得到（评审）；那一刻还没挂好的，下次启动时扫掉（FileMoves.cleanLeftovers）。给回像 tar 那样的结果。
  /// ponytail: 分大小写的映像里只差大小写的两个名字拷到 Mac 的盘上会合成一个（同访达拷）；带许可协议的映像要在终端里答 Y，
  /// 这里挂不上（没样本），双击打开它就行
  static func copyOutOfImage(
    _ image: URL, into work: URL, password: String?, report: @escaping FileMoves.Report
  ) async -> Subprocess.Result? {
    let manager = FileManager.default
    let marker = mountPrefix + UUID().uuidString
    let mounts = manager.temporaryDirectory.appending(path: marker)
    guard (try? manager.createDirectory(at: mounts, withIntermediateDirectories: false)) != nil
    else { return nil }
    activeMounts.insert(marker)
    var result: Subprocess.Result?
    if var attached = try? await Subprocess.run(
      "/usr/bin/hdiutil",
      [
        "attach", "-readonly", "-nobrowse", "-noautoopen", "-noverify", "-plist", "-stdinpass",
        "-mountrandom", mounts.path(percentEncoded: false), image.path(percentEncoded: false),
      ], captures: true, quality: .userInitiated, stopsOnCancel: true,
      input: Data((password ?? "").utf8))
    {
      attached.error = imageErrors(attached.error)
      let volumes = mounted(Data(attached.output.utf8), under: marker).flatMap(\.points)
      if attached.status != 0 {
        result = attached
      } else if volumes.isEmpty {
        result = Subprocess.Result(status: 1, error: "no mountable file systems")
      } else {
        result = await copyVolumes(volumes, into: work, report: report)
      }
    }
    activeMounts.remove(marker)
    await detachMounts(under: marker)
    // 只删空文件夹（rmdir）：万一还挂着，绝不递归删到卷里去。卸掉时 hdiutil 自己删它建的那个随机名的子文件夹（实测）
    rmdir(mounts.path(percentEncoded: false))
    return result
  }

  /// 把挂上的卷拷进 work：一个卷时它最上层的东西直接进 work，几个卷时各进一个用卷名命名的文件夹。一样都没有是失败（空映像）
  private static func copyVolumes(
    _ volumes: [String], into work: URL, report: @escaping FileMoves.Report
  ) async -> Subprocess.Result? {
    let manager = FileManager.default
    var plan: [(item: URL, into: URL)] = []
    for point in volumes {
      let volume = URL(filePath: point, directoryHint: .isDirectory)
      var target = work
      if volumes.count > 1 {
        let name =
          (try? volume.resourceValues(forKeys: [.volumeNameKey]))?.volumeName
          ?? volume.lastPathComponent
        target = work.appending(path: FileMoves.freeName(name, in: work, used: []))
        try? manager.createDirectory(at: target, withIntermediateDirectories: false)
      }
      plan += itemsToCopy(in: volume).map { ($0, target) }
    }
    guard !plan.isEmpty else { return Subprocess.Result(status: 1, error: "empty image") }
    let sizes = await ByteMeter.sizes(of: plan.map(\.item))
    let meter = ByteMeter(total: sizes.reduce(0, +))
    var result: Subprocess.Result?
    for (index, step) in plan.enumerated() where !Task.isCancelled {
      let item = step.item
      let copy = step.into.appending(path: item.lastPathComponent)
      // 最上层的替身：ditto 会顺着它拷成普通文件（实测），同 FileMoves 的拷贝那样拷替身本身
      if (try? item.resourceValues(forKeys: [.isSymbolicLinkKey]))?.isSymbolicLink == true {
        let copied = (try? manager.copyItem(at: item, to: copy)) != nil
        result = Subprocess.Result(
          status: copied ? 0 : 1, error: copied ? "" : "ditto: copy failed")
        guard copied else { break }
        continue
      }
      let folder = (try? item.resourceValues(forKeys: [.isDirectoryKey]))?.isDirectory == true
      // -V：每拷完一个文件报「N bytes for 名字」，进度条用（同 FileMoves 的拷贝）
      result = try? await Subprocess.run(
        "/usr/bin/ditto",
        ["-V", "--noacl", item.path(percentEncoded: false), copy.path(percentEncoded: false)],
        captures: true, quality: .userInitiated, stopsOnCancel: true,
        watch: { pid, lines in
          meter.feed(lines) { name in
            ByteMeter.fileSize(item.path(percentEncoded: false) + (folder ? "/" + name : ""))
          }
          let value = meter.value(current: ByteMeter.reading(pid: pid))
          report(meter.fraction(value), meter.detail(value))
        })
      guard result?.status == 0 else { break }
      // ISO 里的东西全是只读的（r-x，光盘的权限），原样拷出来改不了、删不掉，只读的文件夹也挪不进别的文件夹（落到包旁边时
      // 改名要写它自己的「..」，实测落不下）：给自己加上写权限（chmod -R 不顺着替身走）
      _ = try? await Subprocess.run("/bin/chmod", ["-R", "u+w", copy.path(percentEncoded: false)])
      meter.finishItem(sizes[index])
    }
    return result
  }

  /// 被顶掉的那几个（caseClashes）：每一轮（rounds）一次把它们都解到旁边的临时文件夹（tar 按写法认、分大小写，只解这几个；
  /// 再读一遍包，进度条照走），名字加「 2」放回 work 里它原来那一层（那一层是包里只读的文件夹时先临时放开写权限）。给回另存的
  /// 新名字和没能另存的个数：名字里有「\」的（-v 把它打成「\\」，对不上）、解不出来的（包里是绝对路径这类）、解出来不是文件的
  /// （包里同一个写法既是文件又是文件夹）、落不下的算没能另存。写法后面加「$」只认这一条（tar 的写法按前缀认，「a」会把 a/ 下面的
  /// 都解出来；zip、7z、tar 的文件夹 -v 都带结尾的「/」，实测）
  static func recover(
    _ lost: [String], from archive: URL, into work: URL, gbk: Bool, password: String?,
    watch: ((pid_t, String) -> Void)? = nil
  ) async -> (renamed: [String], unsaved: Int) {
    var names: [String] = []
    var unsaved = lost.count { $0.contains("\\") }
    let manager = FileManager.default
    for round in rounds(lost.filter { !$0.contains("\\") }) where !Task.isCancelled {
      let scratch = FileMoves.temporary(in: work.deletingLastPathComponent())
      guard (try? manager.createDirectory(at: scratch, withIntermediateDirectories: false)) != nil
      else {
        FileMoves.release(scratch)
        unsaved += round.count
        continue
      }
      _ = try? await Subprocess.run(
        "/usr/bin/tar",
        extractArguments(archive, into: scratch, gbk: gbk, password: password) + ["--"]
          + round.map { escapedForTar($0) + "$" }, captures: true,
        environment: ByteMeter.utf8Environment,
        quality: .userInitiated, stopsOnCancel: true, watch: watch)
      for entry in round where !Task.isCancelled {
        let source = scratch.appending(path: entry)
        // 看它自己是什么（attributesOfItem 不顺着符号链接走）：没解出来、解出来是文件夹都算没能另存
        let type =
          (try? manager.attributesOfItem(atPath: source.path(percentEncoded: false)))?[
            .type] as? FileAttributeType
        guard let type, type != .typeDirectory else {
          unsaved += 1
          continue
        }
        let folder = work.appending(path: (entry as NSString).deletingLastPathComponent)
        let name = FileMoves.freeName(source.lastPathComponent, in: folder, used: [])
        if let placed = landOpening(source, at: folder.appending(path: name)) {
          names.append(placed.lastPathComponent)
        } else {
          unsaved += 1
        }
      }
      await FileMoves.discard(scratch)
    }
    return (names, unsaved)
  }

  /// 落到 target（不覆盖）；它所在的那一层没有写权限（包里带的只读文件夹）时先给自己加上写权限、落完改回去
  private static func landOpening(_ item: URL, at target: URL) -> URL? {
    let folder = target.deletingLastPathComponent().path(percentEncoded: false)
    let manager = FileManager.default
    guard !manager.isWritableFile(atPath: folder),
      let mode = (try? manager.attributesOfItem(atPath: folder))?[.posixPermissions] as? Int
    else { return FileMoves.land(item, at: target) }
    try? manager.setAttributes([.posixPermissions: mode | 0o200], ofItemAtPath: folder)
    defer { try? manager.setAttributes([.posixPermissions: mode], ofItemAtPath: folder) }
    return FileMoves.land(item, at: target)
  }

  /// 解好之后：里面只有一样东西（不是隐藏的、不是符号链接：放出来访达里看不见，还会悄悄落在包旁边起作用）就把它放到包旁边，
  /// 不然把临时文件夹改成包的名字；重名加「 2」
  static func settle(_ work: URL, stem: String, in parent: URL) -> URL? {
    let manager = FileManager.default
    guard let children = try? manager.contentsOfDirectory(atPath: work.path(percentEncoded: false))
    else { return nil }
    if children.count == 1, !children[0].hasPrefix("."),
      (try? manager.destinationOfSymbolicLink(
        atPath: work.appending(path: children[0]).path(percentEncoded: false))) == nil,
      let placed = FileMoves.land(
        work.appending(path: children[0]),
        at: parent.appending(path: FileMoves.freeName(children[0], in: parent, used: [])))
    {
      try? manager.removeItem(at: work)
      return placed
    }
    return FileMoves.land(
      work, at: parent.appending(path: FileMoves.freeName(stem, in: parent, used: [])))
  }

  /// into：解到哪个文件夹（nil = 包旁边；放不下时刘海岛上换的地方）
  static func extract(_ files: [URL], island: Island?, into: URL? = nil) {
    let archives = files.filter { isArchive($0) && FileMoves.occupied($0) }
    guard !archives.isEmpty else {
      island?.show("没有解压", detail: "压缩包不在了，或者不是能解的格式", tone: .warning)
      return
    }
    // 放不下的那一批一起说一声（选中的一般在同一个文件夹里），别的照常解
    let blocked = archives.filter { unwritable(into ?? $0.deletingLastPathComponent()) != nil }
    if let first = blocked.first, let reason = unwritable(into ?? first.deletingLastPathComponent())
    {
      let title: LocalizedStringResource =
        blocked.count == 1
        ? "没有解压「\(first.lastPathComponent)」" : "没有解压这 \(blocked.count) 个压缩包"
      island?.show(
        title, detail: "\(reason)", tone: .warning,
        actions: elsewhere(than: into ?? first.deletingLastPathComponent(), verb: .extract) {
          place in extract(blocked, island: island, into: place)
        })
    }
    for archive in archives where !blocked.contains(archive) {
      extract(archive, retry: nil, island: island, into: into)
    }
  }

  /// 放不下时刘海岛上的两个按钮：「放到下载」（下载文件夹就是写不了的那个时不给）、「选择位置…」
  private static func elsewhere(
    than folder: URL, verb: Verb, redo: @escaping (URL) -> Void
  ) -> [Island.Action] {
    var actions: [Island.Action] = []
    if let downloads = FileManager.default.urls(for: .downloadsDirectory, in: .userDomainMask)
      .first,
      FileMoves.plainPath(downloads) != FileMoves.plainPath(folder)
    {
      actions.append(Island.Action("放到下载") { redo(downloads) })
    }
    actions.append(
      Island.Action("选择位置…") {
        Task {
          if let place = await chooseFolder(verb: verb) { redo(place) }
        }
      })
    return actions
  }

  /// 选放在哪个文件夹（照 FilePanel：本 App 不在前台时也开在最上面）；取消是 nil
  static func chooseFolder(verb: Verb) async -> URL? {
    let panel = NSOpenPanel()
    panel.canChooseFiles = false
    panel.canChooseDirectories = true
    panel.canCreateDirectories = true
    panel.allowsMultipleSelection = false
    panel.prompt = verb == .compress ? String(localized: "放在这里") : String(localized: "解压到这里")
    panel.message =
      verb == .compress
      ? String(localized: "把压缩包放在哪个文件夹") : String(localized: "解压到哪个文件夹")
    guard await FilePanel.begin(panel) == .OK else { return nil }
    return panel.url
  }

  /// 排一个包进队。有加密条目的 zip 先问密码（排队之前问：框开着的时候别挂「正在解压」）。retry：上一回 tar 说要密码
  /// （needsPassword：中央目录没读出来，包前面多了一截这种）或者密码不对——这时不管认没认出来都问，每一回都要用户点，
  /// 取消就停（评审：不问就重排会一直转下去、把队堵死）
  private static func extract(
    _ archive: URL, retry: Outcome?, island: Island?, askNow: Bool = false, into: URL? = nil
  ) {
    var password: String?
    var gbk = false
    var encrypted = retry != nil
    let cloud = try? archive.resourceValues(forKeys: [
      .isUbiquitousItemKey, .ubiquitousItemDownloadingStatusKey,
    ])
    let offline =
      cloud?.isUbiquitousItem == true && cloud?.ubiquitousItemDownloadingStatus == .notDownloaded
    // 分卷的 RAR 不交给 tar（见文件头）。同读 zip 的中央目录：在主线程上读几十个字节，还没下载下来的不读
    if !offline, suffix(of: archive) == ".rar",
      let handle = try? FileHandle(forReadingFrom: archive),
      let head = try? handle.read(upToCount: 64), isRARVolume(head)
    {
      island?.show(
        "没有解压「\(archive.lastPathComponent)」", detail: "分卷的 RAR（.part1.rar 这种）这里解不开",
        tone: .warning)
      return
    }
    if !offline, ZipNames.isZip(archive), let entries = ZipNames.entries(of: archive) {
      gbk = ZipNames.charset(for: entries) == .gb18030
      encrypted = encrypted || entries.contains(where: \.encrypted)
    }
    // 本 App 不在前台时直接弹的框拿不到键盘（打的字进了访达，评审）：先在刘海岛说一声，点了按钮（点的是本 App）再弹
    if encrypted, !askNow, let island, !NSApp.isActive {
      island.show(
        retry == .wrongPassword
          ? LocalizedStringResource("finder.wrongPassword", defaultValue: "密码不对")
          : "「\(archive.lastPathComponent)」有密码",
        detail: "点「输入密码」再解压", tone: .info,
        actions: [
          Island.Action("输入密码…") {
            extract(archive, retry: retry, island: island, askNow: true, into: into)
          }
        ])
      return
    }
    if encrypted {
      guard let given = askPassword(for: archive, wrong: retry == .wrongPassword) else {
        // 重问时取消了：「正在解压」那一条可能还挂着，换成一句
        if retry != nil {
          island?.show("没有解压", detail: "\(archive.lastPathComponent)", tone: .info)
        }
        return
      }
      password = given
    }
    FileMoves.enqueue(
      "正在解压「\(archive.lastPathComponent)」…", detail: ByteMeter.preparing, island: island
    ) { report in
      await unpack(archive, password: password, gbk: gbk, into: into, report: report)
    } finish: { outcome in
      if outcome == .wrongPassword || outcome == .needsPassword {
        // 这一批先收尾，再另起一个去问：框开着的时候别堵住后面排着的
        Task { extract(archive, retry: outcome, island: island, into: into) }
      } else {
        // 解成功了、设置里开着：压缩包移到废纸篓，记下到了哪儿（「放回压缩包」用）。有只差大小写、没能另存的不扔：
        // 那几个文件只剩压缩包里这一份（评审）
        var trashed: URL?
        var trashFailed = false
        if case .done(_, _, 0) = outcome,
          UserDefaults.standard.bool(forKey: Prefs.finderTrashAfterExtract)
        {
          var landed: NSURL?
          if (try? FileManager.default.trashItem(at: archive, resultingItemURL: &landed)) != nil {
            trashed = landed as URL?
          } else {
            trashFailed = true
          }
        }
        report(
          outcome, verb: .extract, island: island, trashed: trashed.map { ($0, archive) },
          trashFailed: trashFailed)
      }
    }
  }

  /// 按住 ⌥ 的「解压到…」：先选放在哪（面板开在最前面），再照「解压到这里」解进去
  static func chooseAndExtract(_ files: [URL], island: Island?) {
    Task {
      guard let place = await chooseFolder(verb: .extract) else { return }
      extract(files, island: island, into: place)
    }
  }

  /// 问 zip、dmg 的密码；取消、空着、已经开着一个框是 nil
  private static func askPassword(for archive: URL, wrong: Bool) -> String? {
    let field = NSSecureTextField(frame: NSRect(x: 0, y: 0, width: 260, height: 22))
    let alert = NSAlert()
    alert.messageText =
      wrong
      ? String(localized: "密码不对，再输一次")
      : String(localized: "「\(archive.lastPathComponent)」有密码")
    alert.informativeText = String(localized: "输入解压的密码。")
    alert.addButton(withTitle: String(localized: "解压"))
    // Esc = 取消
    alert.addButton(withTitle: String(localized: "取消")).keyEquivalent = "\u{1b}"
    alert.accessoryView = field
    guard FinderLink.ask(alert, focus: field) == .alertFirstButtonReturn,
      !field.stringValue.isEmpty
    else { return nil }
    return field.stringValue
  }

  // MARK: 说一声

  /// trashed：解压后压缩包移进了废纸篓（废纸篓里的位置，原来的位置）；trashFailed：设置里开着、却没能移进去
  /// （只读的盘、没有废纸篓的盘）
  /// originals：压缩完移进废纸篓的原件（废纸篓里的位置，原来的位置）；kept：原件没（全）移的原因
  private static func report(
    _ outcome: Outcome, verb: Verb, island: Island?, trashed: (URL, URL)? = nil,
    trashFailed: Bool = false, originals: [(URL, URL)] = [], kept: String? = nil
  ) {
    let compress = verb == .compress
    switch outcome {
    case .done(let url, let renamed, let unsaved):
      let reveal = Island.Action("在访达中显示", opens: true) {
        NSWorkspace.shared.activateFileViewerSelecting([url])
      }
      if compress, !originals.isEmpty || kept != nil {
        let actions =
          [reveal] + (originals.isEmpty ? [] : [putBackOriginals(originals, island: island)])
        if let kept {
          island?.show(
            "已压缩", detail: "\(url.lastPathComponent) · \(kept)", tone: .warning, actions: actions)
        } else {
          island?.show(
            "已压缩", detail: "\(url.lastPathComponent) · 原件移到了废纸篓", actions: actions)
        }
        return
      }
      // 从废纸篓挪回原处（不覆盖：原处又有了同名的就加「 2」）
      let putBack = trashed.map { trash, original in
        Island.Action("放回压缩包") {
          let inTrash = FileMoves.occupied(trash)
          let placed = inTrash ? FileMoves.land(trash, at: original) : nil
          // 可选参数里的三目只有第一个分支抽得进目录：先放进不是可选的 let
          let detail: LocalizedStringResource =
            if let placed {
              "\(placed.lastPathComponent)"
            } else if inTrash {
              "原来的文件夹不在了，或者那里写不了"
            } else {
              "废纸篓里已经没有它了"
            }
          island?.show(
            placed == nil ? "没能放回压缩包" : "已放回压缩包", detail: detail,
            tone: placed == nil ? .warning : .info)
        }
      }
      if unsaved > 0 {
        // 只差大小写、或者同一个名字两种写法，没能另存的：照实说（盘上只留下了一个）
        island?.show(
          "已解压「\(url.lastPathComponent)」", detail: "有 \(unsaved) 个文件在这块盘上和别的重名，只留下了一个",
          tone: .warning, actions: [reveal] + (putBack.map { [$0] } ?? []))
      } else if renamed.isEmpty, let putBack {
        island?.show(
          "已解压", detail: "\(url.lastPathComponent) · 压缩包移到了废纸篓", actions: [reveal, putBack])
      } else if renamed.isEmpty, trashFailed {
        island?.show(
          "已解压", detail: "\(url.lastPathComponent) · 压缩包没能移到废纸篓", tone: .warning,
          actions: [reveal])
      } else if renamed.isEmpty {
        island?.show(
          compress ? "已压缩" : "已解压", detail: "\(url.lastPathComponent)", actions: [reveal])
      } else {
        // 可选参数里的三目只有第一个分支抽得进目录：先放进不是可选的 let
        let detail: LocalizedStringResource =
          renamed.count == 1
          ? "有个文件和别的只差大小写，另存成了「\(renamed[0])」"
          : "\(renamed.count) 个文件和别的只差大小写，另存时名字加了「 2」"
        island?.show(
          "已解压「\(url.lastPathComponent)」", detail: detail, tone: .info,
          actions: [reveal] + (putBack.map { [$0] } ?? []))
      }
    case .stopped:
      island?.show(compress ? "已停止压缩" : "已停止解压", tone: .info)
    case .needsPassword, .wrongPassword:
      island?.show(
        compress ? "没能压缩" : "没能解压",
        detail: LocalizedStringResource("finder.wrongPassword", defaultValue: "密码不对"),
        tone: .error)
    case .failed(let reason):
      island?.show(compress ? "没能压缩" : "没能解压", detail: "\(reason)", tone: .error)
    }
  }
}
