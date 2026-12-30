// 设置的导出与导入（设置 › 通用，2026-10-07）：把各页的设置、全局快捷键、翻译服务、网页搜索与快捷链接，加上用户自己留下的
// 文字——片段、文字类的收藏和收藏夹、生词本、便签（2026-10-12，第七类）——存成一个 JSON 文件，换电脑、重装或给别人一份时导回来。
// 对标 Raycast「Export Settings & Data」（一个文件、密钥加密、导入时按类别勾选；它也带片段）和
// Rectangle 的 JSON 配置；Alfred 同步时故意不带每台机器各自的东西，这里同理——不进文件的：窗口位置、上次截图区域、
// 「进行中」标记、授权状态、更新检查记录（这些状态都没有注册默认值）、截图的存储文件夹（这台电脑上的路径；别人给的文件
// 也不该能改截图存到哪）、登录时打开（系统的登录项）；数据库里的普通剪贴板历史和没收藏的翻译历史（它们有保留天数、
// 退出 / 锁屏清空这些隐私控制，不该靠导出留下来，和每日备份同样的取舍）、图片和文件类的收藏（图片太大、文件只是这台电脑上的
// 路径）、文字的格式、启动器收藏；便签里的图片、「最近删除」里的便签。
//
// 文件里有什么（format 2，七类都可以不带；format 1 是没有便签时的样子，照常读）：
// - preferences：Prefs.defaults 里的键 + 三个没有默认值的键（kinds：翻译浮窗顶上选的源 / 目标语言，和状态屏的状态列表——
//   它在偏好里是一段 JSON，文件里写成一组状态），只写用户改过的（持久域里有的）；
// - hotkeys：存过的全局快捷键（动作 → 组合，null = 清除了）；没存过的不写，跟默认。截图时能改的键（2026-11-06，ShotKeys）
//   也在这里，键名是「shot.<名字>」（旧版本只认动作名，原样忽略它们；不升 format）；
// - translateServices / searchEngines：两张列表现在的样子；
// - clips + clipGroups：片段和文字类的收藏（正文、备注、所在收藏夹的名字、复制时间；片段的关键词（2026-11-22 片段展开，
//   旧版本不认识它、原样忽略，不升 format）），收藏夹的名字按顺序；
// - vocabulary：生词本（收藏的翻译）；
// - notes：便签（没删的，含归档；每条带编号、标题、正文、颜色、建于、改于、修订号、归档、固定、顺序）；这三类是明文；
// - secrets：翻译服务的密钥，默认不带；要带就用密码加密（PBKDF2-HMAC-SHA256 → AES-256-GCM），文件里没有明文密钥。
//   密钥平时只在钥匙串里（mac-native §2），这是它唯一出钥匙串的地方：用户自己勾选、自己设密码。密钥和各服务往哪发请求
//   （routing）绑在一起校验：文件里某个服务的地址被人改过，密钥就解不开，不会带着密钥连到改过的地址。
//
// 导入：文件可能是别人给的、手改过的，read 把不认识、类型不对、超出范围的项都丢掉，后面的 apply 只见查过的。
// 「设置」「快捷键」整类换成文件里的样子（文件里没有的键删掉 = 回到默认）；两张列表按 id 更新和添加，本机独有的不删
// （删 AI 服务会连钥匙串里的密钥一起丢）；片段、收藏、生词本合并进库（ClipboardStore.adopt、HistoryStore.adoptFavorites：
// 同样的正文不重复加，只补标记），不删本机的；便签按编号合并进便签库（NoteStore.adopt：没有的加上，两边都有的留改得晚的，
// 本机的不删）。这里只管文件、偏好和加解密；让运行中的东西跟上在 AppDelegate.settingsImported。
// 和 C API 打交道的只有 key(password:salt:rounds:) 里的 CCKeyDerivationPBKDF（CryptoKit 没有按密码算密钥的函数）。

import CommonCrypto
import CryptoKit
import Foundation

struct SettingsArchive: Codable, Equatable {
  /// 能分开勾选的七类（顺序即导出、导入表单里的顺序）
  enum Section: String, CaseIterable, Identifiable {
    case preferences, hotkeys, services, engines, clips, vocabulary, notes

    var id: String { rawValue }

    var title: String { String(localized: titleResource) }

    var titleResource: LocalizedStringResource {
      switch self {
      case .preferences: "设置"
      case .hotkeys: "快捷键"
      case .services: "翻译服务"
      case .engines: "网页搜索与快捷链接"
      case .clips: "片段与收藏"
      case .vocabulary: "生词本"
      case .notes: "便签"
      }
    }
  }

  /// 剪贴板里用户留下的一条文字：片段或收藏（图片、文件类的收藏和文字的格式不进文件）
  struct Clip: Codable, Equatable {
    var text: String
    var note: String?
    var favorite: Bool
    var snippet: Bool
    /// 所在收藏夹的名字
    var group: String?
    var copiedAt: Date
    /// 片段的关键词（片段展开，2026-11-22）：没有时不写这一项；旧版本不认识它、照常读文件（同便签的 tint，不升格式号）
    var keyword: String? = nil
  }

  /// 生词本的一条（收藏的翻译）
  struct Word: Codable, Equatable {
    var source: String
    /// 目标语言（Lang.rawValue）
    var target: String
    var result: String
    var service: String
    var createdAt: Date
  }

  /// 一条便签（没删的；只有文字，便签里的图片不进文件）。字段和便签库的一行对得上（Notes/Note.swift）：编号是 UUID、
  /// 导入时按它合并；时间是整数毫秒（1970 年起，和库里同一个口径——文件里别的时间是 ISO 8601、只到秒，而便签合并要拿
  /// 「改于」和本机的比，两边精度得一样；带小数秒的 ISO 写法实测是截断的，一半的毫秒值读回来差 1）。
  /// 解码是宽松的（文件末尾的扩展）：哪一条缺字段、类型不对，只丢那一条
  struct NoteEntry: Codable, Equatable {
    var id: String
    /// 自己起的标题；空 = 用正文第一行
    var title: String
    var body: String
    /// 纸色：预设的下标（0..<Note.colorCount）；自定义的纸色写最接近的那种预设——旧版本（0.5.0）读到的就是它
    var color: Int
    var createdAt: Int64
    var modifiedAt: Int64
    var revision: Int
    var archived: Bool
    var pinned: Bool
    var order: Double
    /// 自定义纸色的色值 `#RRGGBB`（便签未来计划 B1）；预设的没有这个字段。旧版本读文件时不认识的字段都忽略，
    /// 所以加它**不升 currentFormat**（加类别、改字段含义才升）
    var tint: String? = nil

    /// 内存里的纸色：color + tint 合起来（Note.color(preset:tint:)）
    var noteColor: Int { Note.color(preset: color, tint: tint.flatMap(Note.rgb(hex:))) }
  }

  /// 导入做了什么（刘海岛据此说一句）
  struct Outcome: Equatable {
    /// 存进钥匙串的密钥数
    var secrets = 0
    /// 新建的片段 / 收藏、给已有条目补上标记的
    var clipsAdded = 0
    var clipsUpdated = 0
    /// 新增的生词
    var wordsAdded = 0
    /// 加进来的便签、换成文件里那一版的便签
    var notesAdded = 0
    var notesUpdated = 0
    /// 文件里有便签、也勾了，但便签这次用不了（NotesRecovery），没导入
    var notesSkipped = false
    /// 便签并进来了、但没存上盘（NoteStore.Adoption.saved 是 false：内容在内存里、仓库自己会再试）——不能当成导入好了
    var notesUnsaved = false
  }

  /// 偏好的值：布尔、整数、小数、字符串、字符串数组、状态屏的一组状态；别的（新版本多出来的类型）读成 unsupported，
  /// 导入时丢掉——0.3.2 读到 statuses 就是这样丢掉的，所以加这一种不用升 currentFormat
  nonisolated enum Value: Codable, Equatable {
    case bool(Bool)
    case int(Int)
    case double(Double)
    case string(String)
    case strings([String])
    /// 状态屏的状态列表（Prefs.statusScreenPresets）。有一个解不出（以后多了样式之类）整组读成 unsupported，不连累整个文件
    case statuses([StatusPreset])
    /// 提醒列表（Prefs.reminders，2026-11-04）。旧版本读到是 unsupported、导入时丢掉，所以加它不用升 currentFormat
    case reminders([Reminder])
    case unsupported

    init(from decoder: Decoder) throws {
      let container = try decoder.singleValueContainer()
      // JSON 里 true / 1 / 1.5 分得清（JSONDecoder 不把数字当布尔）；1.0 写出来是 1，按整数读回，小数的键收下时再转
      if let value = try? container.decode(Bool.self) {
        self = .bool(value)
      } else if let value = try? container.decode(Int.self) {
        self = .int(value)
      } else if let value = try? container.decode(Double.self) {
        self = .double(value)
      } else if let value = try? container.decode(String.self) {
        self = .string(value)
      } else if let value = try? container.decode([String].self) {
        self = .strings(value)
      } else if let value = try? container.decode([StatusPreset].self) {
        self = .statuses(value)
      } else if let value = try? container.decode([Reminder].self) {
        // 状态的必填字段（样式、电源）提醒没有，提醒的（时间规则）状态没有：两种不会认错
        self = .reminders(value)
      } else {
        self = .unsupported
      }
    }

    func encode(to encoder: Encoder) throws {
      var container = encoder.singleValueContainer()
      switch self {
      case .bool(let value): try container.encode(value)
      case .int(let value): try container.encode(value)
      case .double(let value): try container.encode(value)
      case .string(let value): try container.encode(value)
      case .strings(let value): try container.encode(value)
      case .statuses(let value): try container.encode(value)
      case .reminders(let value): try container.encode(value)
      case .unsupported: try container.encodeNil()
      }
    }
  }

  /// 一个偏好键存的是哪种值（取自它的默认值）
  nonisolated enum Kind {
    case bool, int, double, string, strings
    /// 长一点的文字（启动器「命令」表的别名和关掉的：脚本的编号是路径，几十条就过了 string 的 4096 字）：上限 64 KB
    case text
    /// 状态屏的状态列表：偏好里是一段 JSON（Data），文件里是一组状态
    case statuses
    /// 提醒列表：同上，文件里是一组提醒
    case reminders

    init?(defaultValue: Any) {
      switch defaultValue {
      case is Bool: self = .bool
      case is Int: self = .int
      case is Double: self = .double
      case is String: self = .string
      case is [String]: self = .strings
      default: return nil
      }
    }

    /// 偏好里存的值 → 文件里的值（类型对不上的不导出）
    func value(of stored: Any?) -> Value? {
      switch self {
      case .bool: (stored as? Bool).map(Value.bool)
      case .int: (stored as? Int).map(Value.int)
      case .double: (stored as? Double).map(Value.double)
      case .string, .text: (stored as? String).map(Value.string)
      case .strings: (stored as? [String]).map(Value.strings)
      case .statuses: (stored as? Data).map { .statuses(StatusPreset.decode($0)) }
      case .reminders: (stored as? Data).map { .reminders(Reminder.decode($0)) }
      }
    }

    /// 文件里的值 → 写进偏好的值；类型不对、超出范围的给 nil。整数只收 0…100 万（图片上限按 MB 乘成字节，
    /// 太大会溢出闪退）；字符串、数组有长度上限；状态列表收拾一遍（StatusPreset.sanitized）再编回 JSON——
    /// 不把文件里的东西原样写进偏好，收拾完一个不剩就不要这个键
    func plist(_ value: Value) -> Any? {
      switch (self, value) {
      case (.bool, .bool(let flag)): flag
      case (.int, .int(let number)) where (0...1_000_000).contains(number): number
      case (.double, .double(let number)) where number.isFinite: number
      case (.double, .int(let number)): Double(number)
      case (.string, .string(let text)) where text.count <= 4096: text
      case (.text, .string(let text)) where text.count <= 65_536: text
      case (.strings, .strings(let list))
      where list.count <= 1000 && list.allSatisfy({ $0.count <= 512 }):
        list
      case (.statuses, .statuses(let list)) where !StatusPreset.sanitized(list).isEmpty:
        StatusPreset.encoded(list)
      case (.reminders, .reminders(let list)) where !Reminder.sanitized(list).isEmpty:
        Reminder.encoded(list)
      default: nil
      }
    }
  }

  /// 加密的密钥：钥匙串账户名（"<服务 id>.<字段>"）→ 值 的 JSON，用密码算出的密钥封好
  struct Sealed: Codable, Equatable {
    static let algorithm = "pbkdf2-hmac-sha256"

    var kdf = Sealed.algorithm
    var rounds: Int
    var salt: Data
    /// AES-256-GCM 的 combined：随机数 12 字节 + 密文 + 校验 16 字节
    var sealed: Data
  }

  nonisolated enum Failure: Error, Equatable {
    case notArchive, newer, unreadable, wrongPassword
    /// 导入前的自动备份没存成（带原因）：这时什么都还没写
    case backupFailed(String)

    var message: String {
      switch self {
      case .backupFailed(let reason): String(localized: "没能先备份现在的设置和数据（\(reason)），所以没有导入")
      case .notArchive: String(localized: "这不是 Kitty Tools 导出的设置文件")
      case .newer: String(localized: "这个文件来自更新版本的 Kitty Tools，先更新再导入")
      case .unreadable: String(localized: "文件读不出来：可能被改动过，或者来自更新版本的 Kitty Tools")
      case .wrongPassword: String(localized: "密码不对（也可能是文件里的翻译服务被改动过）")
      }
    }
  }

  static let marker = "Kitty Tools"
  /// 1 = 第一次发布（0.3.2）时的样子，六类；2 = 加了第七类「便签」（0.5.0），别的没变——格式 1 的文件照常读。
  /// 发布之后再加类别、改字段含义就升它：旧版本读到更新的文件会说「先更新」（0.3.2–0.4.0 读格式 2 的文件就是这样，
  /// 连 0.5.0 起写的每日自动备份也是；不带便签的文件也写 2，不为它另留一条路）。
  /// 2026-11-05 翻译服务加了两种（系统翻译 apple、有道词典 youdaoDict）、2026-11-27 又加了哔哩哔哩 Index（bilibili），都**没升**：旧版本整份解码，列表里有新种类时
  /// 报 unreadable（那句话本来就写了「或者来自更新版本」），不会悄悄丢东西；不含新种类的文件旧版本照常能读
  static let currentFormat = 2
  /// 文件再大就不读、不写（只有设置时几 KB；带上片段、收藏、生词本也很少过 1 MB，单条文字最大 5 MB）。
  /// ponytail: 读文件、解析、并进库都在主线程上，这个上限就是卡多久的上限——独立实测 32 MB 全是很短的片段（36 万条，
  /// 最坏情况）解析 0.6 s，同样大小的几条长文字 0.03 s；正常的文件是毫秒级。真有人的文件大到卡，再挪到主线程外
  static let maxFileSize = 32 << 20
  /// 一个文件里最多几条片段 / 收藏、几个收藏夹、几条生词：一条条并进库，太多会卡住。导出时超了直接不让导出
  /// （exportProblem），所以自己导出的文件不会被这里截掉；别人给的、手改过的超了只收前面的
  static let maxClips = 5000
  static let maxGroups = 200
  static let maxWords = 20_000
  /// 最多几条便签（一条的正文多大看 Note.maxBodyBytes，标题的上限看 Note.sanitized(title:)）
  static let maxNotes = 5000
  /// 密码至少几位
  static let minPasswordLength = 8
  /// 按密码算密钥的轮数（OWASP 2023 对 PBKDF2-HMAC-SHA256 的建议；本机 M3 实测约 0.09 s）。
  /// ponytail: 在主线程上算，只在带密钥导出 / 输密码导入时算一次；嫌卡再挪到 @concurrent（要改 mac-native §3 的白名单）
  static let rounds = 600_000
  /// 读文件时认的轮数范围：上限防别人给一个要算几分钟的文件
  static let acceptedRounds = 1...10_000_000

  /// 认文件用的标记
  var app = SettingsArchive.marker
  var format = SettingsArchive.currentFormat
  /// 导出时的 App 版本和时间（只给人看）
  var version: String
  var exportedAt: Date
  var preferences: [String: Value]?
  /// 动作（HotKeyAction.rawValue）→ 组合；null = 清除了。截图时的键记成 shotPrefix + ShotKey.rawValue
  var hotkeys: [String: HotKey?]?
  static let shotPrefix = "shot."
  var translateServices: [TranslateService]?
  var searchEngines: [SearchEngine]?
  /// 片段和文字类的收藏（新→旧）
  var clips: [Clip]?
  /// 收藏夹的名字，按顺序（空的收藏夹也带上；和 clips 是同一类，一起带、一起不带）
  var clipGroups: [String]?
  /// 生词本（新→旧）
  var vocabulary: [Word]?
  /// 便签（没删的，按顺序；nil = 没带这一类——没勾，或者导出时便签用不了）
  var notes: [NoteEntry]?
  var secrets: Sealed?

  /// 导出哪些偏好键、各是什么类型：注册了默认值的全部（类型取默认值的）+ 没有默认值的几个——翻译浮窗顶上选的
  /// 源 / 目标语言（字符串，没设 = 自动）、截图翻译盖回时先用哪家服务（没设 = 按列表顺序）、状态屏的状态列表（没存过 = 自带的三个，所以不注册默认值：自带的以后改了，
  /// 没动过列表的人跟着变；它是 JSON，也不能像别的键那样按类型原样收）。新加的设置只要进了 Prefs.defaults 就自动在这里
  static let kinds: [String: Kind] = {
    var kinds = Prefs.defaults.compactMapValues { Kind(defaultValue: $0) }
    for key in [Prefs.translateSource, Prefs.translateTarget, Prefs.translateOverlayService] {
      kinds[key] = .string
    }
    kinds[Prefs.statusScreenPresets] = .statuses
    kinds[Prefs.reminders] = .reminders
    kinds[Prefs.launcherCommandAliases] = .text
    kinds[Prefs.launcherAppAliases] = .text
    kinds[Prefs.launcherCommandsOff] = .text
    kinds[Prefs.launcherCommandHotKeys] = .text
    // 触控板手势绑的命令编号是脚本的路径，九行长一点就过了 string 的 4096 字
    kinds[Prefs.trackpadGestureBindings] = .text
    // 同一类：主界面放的命令和它的顺序、隐藏（格子编号是脚本的路径）、转文字的词表（几千字）、启动台隐藏的 App（一百多个
    // 就超）。按 string 收时超长的整项丢掉：导入 / 从备份恢复清空本机的；同步的那几项本机不发、账本当成删了，把别的 Mac
    // 上的也清空（第七轮体检 E2；启动台隐藏的 App 本来就不同步）。菜单栏收纳的名单同理（配置档里每套带完整名单，2026-12-10 评审）
    for key in [
      Prefs.homeCommands, Prefs.homeOrder, Prefs.homeHidden, Prefs.transcribeGlossary,
      Prefs.launchpadHiddenApps, Prefs.menuBarTidySections, Prefs.menuBarTidyGroups,
      Prefs.menuBarTidyConditions, Prefs.menuBarTidyProfiles, Prefs.menuBarTidyOrder,
    ] {
      kinds[key] = .text
    }
    // 鼠标按键绑的命令编号同上，可能是脚本的路径
    kinds[Prefs.mouseButtonBindings] = .text
    // 启动台的布局是用户的数据，不按字符串的 4096 字上限走，也不「文件里没有就删本机的」：单独收（capture / sanitized /
    // apply 里那三处），和状态屏的状态列表一个待遇
    kinds[Prefs.launchpadLayout] = nil
    return kinds
  }()

  /// 布局 JSON 在文件里的长度上限（1 MB：本机 120 个 App 约 10 KB，留足以后几倍的余量）
  static let layoutLimit = 1_048_576

  /// 文件里的一段布局：解得出 `LaunchpadLayout`、而且收拾完至少还有一个 App 才收；收的是**收拾后重编**的那份，
  /// 不是原文（G22：每一格都坏的文件能解成空布局，原样写进去下次打开就全部按目录顺序重排；超长的名字、
  /// 重复的格子也不该原样进偏好）
  static func layoutText(_ value: Value?, limit: Int = layoutLimit) -> String? {
    guard case .string(let text)? = value, text.count <= limit,
      let data = text.data(using: .utf8),
      let layout = try? JSONDecoder().decode(LaunchpadLayout.self, from: data),
      !layout.apps.isEmpty
    else { return nil }
    return layout.jsonString()
  }

  /// 文件里有的类别（按 Section 的顺序）
  var sections: [Section] {
    Section.allCases.filter { section in
      switch section {
      case .preferences: preferences != nil
      case .hotkeys: hotkeys != nil
      case .services: translateServices != nil
      case .engines: searchEngines != nil
      case .clips: clips != nil
      case .vocabulary: vocabulary != nil
      case .notes: notes != nil
      }
    }
  }

  // MARK: 导出

  /// 现在的设置。偏好和快捷键只读用户自己存过的（持久域；registerDefaults 给的默认不在里面），所以以后默认值变了，
  /// 没改过的人导入后照样跟着新默认；services 是翻译服务列表现在的样子（TranslateServiceStore 手里那份）；
  /// clips / groups 是剪贴板的全部条目和收藏夹（这里只挑留下的文字），words 是生词本；notes 是要带的便签——传
  /// NoteStore.exportable（没删的，按顺序；文件里就是这个顺序。混进了「最近删除」里的也会被筛掉）。
  /// **notes 传 nil = 便签这次用不了**：文件里不带这一类——不能写一份空的，把以前带着便签的备份顶掉。所以这个参数
  /// 没有默认值（默认成 [] 正是「有这一类、0 条」），调用方都得自己说清
  static func capture(
    from defaults: UserDefaults = .standard, domainName: String? = Bundle.main.bundleIdentifier,
    services: [TranslateService], clips: [ClipItem] = [], groups: [ClipGroup] = [],
    words: [HistoryStore.Entry] = [], notes: [Note]?, version: String = AboutTab.version,
    now: Date = .now
  ) -> SettingsArchive {
    let domain = domainName.flatMap(defaults.persistentDomain(forName:)) ?? [:]
    var preferences: [String: Value] = [:]
    for (key, kind) in kinds {
      if let value = kind.value(of: domain[key]) { preferences[key] = value }
    }
    // 布局是用户的数据：存过就带上（不当普通字符串，见 kinds）
    if let text = domain[Prefs.launchpadLayout] as? String, Self.layoutText(.string(text)) != nil {
      preferences[Prefs.launchpadLayout] = .string(text)
    }
    var hotkeys: [String: HotKey?] = [:]
    for action in HotKeyAction.allCases {
      guard let data = domain[action.prefsKey] as? Data else { continue }
      // 解不出来的当清除了（同 HotKeyAction.resolve）
      hotkeys.updateValue(
        try? JSONDecoder().decode(HotKey.self, from: data), forKey: action.rawValue)
    }
    for key in ShotKey.allCases {
      guard let data = domain[key.prefsKey] as? Data else { continue }
      hotkeys.updateValue(
        try? JSONDecoder().decode(HotKey.self, from: data), forKey: Self.shotPrefix + key.rawValue)
    }
    return SettingsArchive(
      version: version, exportedAt: now, preferences: preferences, hotkeys: hotkeys,
      translateServices: services, searchEngines: engines(in: domain),
      clips: clips.compactMap { Clip($0, groups: groups) }, clipGroups: groups.map(\.name),
      vocabulary: words.filter(\.favorite).map(Word.init),
      notes: notes.map { $0.compactMap(NoteEntry.init) })
  }

  /// 只留勾选的类别
  func keeping(_ sections: Set<Section>) -> SettingsArchive {
    var kept = self
    if !sections.contains(.preferences) { kept.preferences = nil }
    if !sections.contains(.hotkeys) { kept.hotkeys = nil }
    if !sections.contains(.services) {
      kept.translateServices = nil
      kept.secrets = nil
    }
    if !sections.contains(.engines) { kept.searchEngines = nil }
    if !sections.contains(.clips) {
      kept.clips = nil
      kept.clipGroups = nil
    }
    if !sections.contains(.vocabulary) { kept.vocabulary = nil }
    if !sections.contains(.notes) { kept.notes = nil }
    return kept
  }

  /// 文件内容：缩进、键排好序，方便人看和比较
  func encoded() throws -> Data {
    let encoder = JSONEncoder()
    encoder.outputFormatting = [.prettyPrinted, .sortedKeys, .withoutEscapingSlashes]
    encoder.dateEncodingStrategy = .iso8601
    return try encoder.encode(self)
  }

  /// 导出前查一遍：导入时不肯全收的就别写出去（不然导入时被悄悄截掉，没人知道少了）。encodedSize 是 encoded() 的字节数；
  /// 没问题是 nil，有问题给一句说给用户的话
  func exportProblem(encodedSize: Int) -> String? {
    if (clips?.count ?? 0) > Self.maxClips {
      return String(localized: "片段和文字收藏超过 \(Self.maxClips) 条，先取消勾选「片段与收藏」")
    }
    if (clipGroups?.count ?? 0) > Self.maxGroups {
      return String(localized: "收藏夹超过 \(Self.maxGroups) 个，先取消勾选「片段与收藏」")
    }
    if (vocabulary?.count ?? 0) > Self.maxWords {
      return String(localized: "生词本超过 \(Self.maxWords) 条，先取消勾选「生词本」")
    }
    if (notes?.count ?? 0) > Self.maxNotes {
      return String(localized: "便签超过 \(Self.maxNotes) 条，先取消勾选「便签」")
    }
    if !notesFit {
      return String(localized: "有便签的正文超过 \(Note.maxBodyBytes >> 20) MB，先取消勾选「便签」")
    }
    if encodedSize > Self.maxFileSize {
      return (notes ?? []).isEmpty
        ? String(localized: "内容太多，先取消勾选「片段与收藏」") : String(localized: "内容太多，先取消勾选「片段与收藏」或「便签」")
    }
    return nil
  }

  /// 「便签」这一类导入时肯不肯全收：条数、每条正文的大小都在上限里（导出前、每日自动备份前都看它）
  var notesFit: Bool {
    let notes = notes ?? []
    return notes.count <= Self.maxNotes
      && notes.allSatisfy { $0.body.utf8.count <= Note.maxBodyBytes }
  }

  /// 存储面板里默认的文件名：「Kitty Tools 设置 2026-10-07.json」
  static func fileName(now: Date = .now) -> String {
    // 按本地时区取日期（ISO 8601 样式默认是格林尼治时间，半夜导出会差一天）
    let day = now.formatted(Date.ISO8601FormatStyle(timeZone: .current).year().month().day())
    return String(localized: "Kitty Tools 设置 \(day).json", comment: "导出设置的默认文件名，中间是日期")
  }

  // MARK: 密钥

  /// 这些服务存在钥匙串里的密钥：账户名 → 值。read 默认读钥匙串（单测传假的）
  static func secrets(
    of services: [TranslateService], read: (String) -> String? = Keychain.get
  ) -> [String: String] {
    var secrets: [String: String] = [:]
    for service in services {
      for field in service.secretFields {
        if let value = read(service.account(field.name)), !value.isEmpty {
          secrets[service.account(field.name)] = value
        }
      }
    }
    return secrets
  }

  /// 把密钥用密码封进文件（每次新的随机盐和随机数），连同 routing 一起校验。先设好 translateServices 再封
  mutating func seal(_ secrets: [String: String], password: String) throws {
    let salt = Data((0..<16).map { _ in UInt8.random(in: .min ... .max) })
    let key = try Self.key(password: password, salt: salt, rounds: Self.rounds)
    let box = try AES.GCM.seal(JSONEncoder().encode(secrets), using: key, authenticating: routing)
    guard let sealed = box.combined else { throw Failure.unreadable }
    self.secrets = Sealed(rounds: Self.rounds, salt: salt, sealed: sealed)
  }

  /// 用密码解出密钥。校验过不了抛 wrongPassword：密码不对，或者密文、服务的地址被改过（两种分不出来）
  func unseal(password: String) throws -> [String: String] {
    guard let secrets, secrets.kdf == Sealed.algorithm,
      Self.acceptedRounds.contains(secrets.rounds),
      (8...64).contains(secrets.salt.count),
      let box = try? AES.GCM.SealedBox(combined: secrets.sealed)
    else { throw Failure.unreadable }
    let key = try Self.key(password: password, salt: secrets.salt, rounds: secrets.rounds)
    guard let plain = try? AES.GCM.open(box, using: key, authenticating: routing) else {
      throw Failure.wrongPassword
    }
    guard let decoded = try? JSONDecoder().decode([String: String].self, from: plain) else {
      throw Failure.unreadable
    }
    return decoded
  }

  /// 和密钥一起校验的内容（不加密、只防改）：每个服务往哪发请求——id、种类、协议、地址、走不走 DeepLX，
  /// 每项写成「字节数:内容」连起来（分得清边界，写法不随系统版本变）
  private var routing: Data {
    let fields = (translateServices ?? []).flatMap { service in
      [
        service.id, service.kind.rawValue, service.aiProtocol?.rawValue ?? "",
        service.baseURL ?? "", service.usesDeepLX == true ? "1" : "0",
      ]
    }
    return Data(fields.map { "\($0.utf8.count):\($0)" }.joined().utf8)
  }

  /// 解出来的密钥里只收这次导入的服务自己的字段：账户名是文件说的，不能让它写到别的账户上
  func accepted(_ secrets: [String: String]) -> [String: String] {
    var accepted: [String: String] = [:]
    for service in translateServices ?? [] {
      for field in service.secretFields {
        let account = service.account(field.name)
        if let value = secrets[account], !value.isEmpty, value.count <= 4096 {
          accepted[account] = value
        }
      }
    }
    return accepted
  }

  /// 密码 → 256 位密钥（PBKDF2-HMAC-SHA256）。密码先转成 NFC：同一个字不同输入法打出来的码位序列可能不一样
  static func key(password: String, salt: Data, rounds: Int) throws -> SymmetricKey {
    let password = password.precomposedStringWithCanonicalMapping
    var key = [UInt8](repeating: 0, count: 32)
    let status = salt.withUnsafeBytes { bytes in
      CCKeyDerivationPBKDF(
        CCPBKDFAlgorithm(kCCPBKDF2), password, password.utf8.count,
        bytes.bindMemory(to: UInt8.self).baseAddress, bytes.count,
        CCPseudoRandomAlgorithm(kCCPRFHmacAlgSHA256), UInt32(rounds), &key, key.count)
    }
    guard status == kCCSuccess else { throw Failure.unreadable }
    return SymmetricKey(data: key)
  }

  // MARK: 导入

  /// 读用户选的文件：最多读到上限多一个字节就停（文件系统报的大小不作数：符号链接、设备文件），再交给 read(_:)
  static func read(contentsOf url: URL) throws -> SettingsArchive {
    let handle = try FileHandle(forReadingFrom: url)
    defer { try? handle.close() }
    return try read(handle.read(upToCount: maxFileSize + 1) ?? Data())
  }

  /// 读一个导出的文件：认标记和版本、解析，再把不认识 / 不合规的项丢掉
  static func read(_ data: Data) throws -> SettingsArchive {
    struct Header: Decodable {
      var app: String?
      var format: Int?
    }
    let decoder = JSONDecoder()
    decoder.dateDecodingStrategy = .iso8601
    guard data.count <= maxFileSize else { throw Failure.notArchive }
    // 正常的文件只解析这一遍（带着片段和收藏的文件可以有几十 MB）
    if let archive = try? decoder.decode(SettingsArchive.self, from: data),
      archive.app == marker, (1...currentFormat).contains(archive.format)
    {
      return archive.sanitized()
    }
    // 读不出来、或者标记 / 版本对不上：只看文件头，说清是哪一种
    guard let header = try? decoder.decode(Header.self, from: data), header.app == marker,
      let format = header.format, format >= 1
    else { throw Failure.notArchive }
    throw format > currentFormat ? Failure.newer : Failure.unreadable
  }

  /// 丢掉不该进偏好的：不认识的键和动作、类型或范围不对的值、过不了录制框规则的快捷键（重复的组合留给靠前的动作）、
  /// id 不合规或重复、字段长得离谱的服务和搜索（整条不要，不截断：截了地址就不是原来那个地址）。译文字号、截图圆角夹进滑块的范围，
  /// 日程提前几分钟夹到最近的一档，
  /// 状态屏的状态列表换成收拾过的（StatusPreset.sanitized）
  private func sanitized() -> SettingsArchive {
    var clean = self
    clean.version = String(version.prefix(32))
    clean.preferences = preferences.map { values in
      var kept: [String: Value] = [:]
      for (key, value) in values {
        guard let kind = Self.kinds[key], kind.plist(value) != nil else { continue }
        kept[key] = value
      }
      // 布局单独校验（上限 1 MB，能解出来才收；文件里没有这个键时这里也不放，apply 据此不动本机的）
      if let text = Self.layoutText(values[Prefs.launchpadLayout]) {
        kept[Prefs.launchpadLayout] = .string(text)
      }
      if let scale = kept[Prefs.translateFontScale].flatMap(Kind.double.plist) as? Double {
        let range = TranslateCoordinator.fontScales
        kept[Prefs.translateFontScale] = .double(
          min(max(scale, range.lowerBound), range.upperBound))
      }
      // 日程提前几分钟只有几档：不在几档里的夹到最近的一档（不然设置里的选单是空的，第七轮体检 U3 评审）
      if let lead = kept[Prefs.islandNextEventLead].flatMap(Kind.int.plist) as? Int {
        kept[Prefs.islandNextEventLead] = .int(NextEvent.snappedLead(lead))
      }
      if let radius = kept[Prefs.screenshotCornerRadius].flatMap(Kind.double.plist) as? Double {
        let range = Prefs.screenshotCornerRadii
        kept[Prefs.screenshotCornerRadius] = .double(
          min(max(radius, range.lowerBound), range.upperBound))
      }
      if case .statuses(let list)? = kept[Prefs.statusScreenPresets] {
        kept[Prefs.statusScreenPresets] = .statuses(StatusPreset.sanitized(list))
      }
      if case .reminders(let list)? = kept[Prefs.reminders] {
        kept[Prefs.reminders] = .reminders(Reminder.sanitized(list))
      }
      return kept
    }
    clean.hotkeys = hotkeys.map { entries in
      var kept: [String: HotKey?] = [:]
      var taken: Set<HotKey> = []
      for action in HotKeyAction.allCases {
        guard let entry = entries[action.rawValue] else { continue }
        if let hotKey = entry {
          guard hotKey.isUsable, taken.insert(hotKey).inserted else { continue }
        }
        kept.updateValue(entry, forKey: action.rawValue)
      }
      // 截图时的键：单个键也行，固定的键（ShotKey.isUsable）和截图里重复的不收
      var takenShots: Set<HotKey> = []
      for key in ShotKey.allCases {
        guard let entry = entries[Self.shotPrefix + key.rawValue] else { continue }
        if let hotKey = entry {
          guard ShotKey.isUsable(hotKey), takenShots.insert(hotKey).inserted else { continue }
        }
        kept.updateValue(entry, forKey: Self.shotPrefix + key.rawValue)
      }
      return kept
    }
    clean.translateServices = translateServices.map { services in
      var ids: Set<String> = []
      return services.prefix(200).filter { service in
        let valid =
          service.kind == .ai
          ? service.id.wholeMatch(of: /ai:[0-9a-z]{4,32}/) != nil
          : service.id == service.kind.rawValue
        // 区域只进请求头（微软），只收字母、数字、连字符
        let fits =
          service.name.count <= 200 && (service.model ?? "").count <= 200
          && (service.baseURL ?? "").count <= 2048
          && (service.region ?? "").wholeMatch(of: /[A-Za-z0-9-]{0,64}/) != nil
        return valid && fits && ids.insert(service.id).inserted
      }
      // 讲解开关只认 true、附加要求去 NUL 截到上限（issue #35；关着、空着都存 nil，同本机）
      .map { service in
        var service = service
        service.explainsSentences = service.explainsSentences == true ? true : nil
        service.extraPrompt = TranslateService.cleanedExtraPrompt(service.extraPrompt)
        // 附加请求参数只有自建 AI 服务有；写错的当没写
        service.extraBody = service.kind == .ai ? ExtraBody.cleaned(service.extraBody) : nil
        return service
      }
    }
    clean.searchEngines = searchEngines.map { engines in
      var ids: Set<String> = []
      return engines.prefix(500).filter { engine in
        !engine.id.isEmpty && engine.id.count <= 64 && engine.name.count <= 200
          && engine.keyword.count <= 64 && engine.urlTemplate.count <= 2048
          && ids.insert(engine.id).inserted
      }
    }
    // 收藏夹：名字合规、不重复；总数封顶——条目带出来的名字（导入时没有就会新建）也算在里面
    var groupNames: Set<String> = []
    clean.clipGroups = clipGroups.map { names in
      names.compactMap(Self.groupName).filter {
        groupNames.count < Self.maxGroups && groupNames.insert($0).inserted
      }
    }
    if clips == nil { clean.clipGroups = nil }
    // 片段 / 收藏：要有正文、不超过剪贴板单条文字的上限、确实是留下的；收藏夹的名字不合规、收藏夹已经够多的只是不归进去，
    // 备注长得离谱的只是不带备注
    // 关键词：一个文件里两条片段用了同一个的，只留第一条的
    var keywords = Set<String>()
    clean.clips = clips.map { clips in
      clips.prefix(Self.maxClips).compactMap { clip in
        guard !clip.text.isEmpty, clip.text.utf8.count <= ClipboardWatcher.maxTextBytes,
          clip.favorite || clip.snippet
        else { return nil }
        var clip = clip
        clip.group = clip.group.flatMap(Self.groupName).flatMap { name in
          groupNames.contains(name)
            || (groupNames.count < Self.maxGroups && groupNames.insert(name).inserted)
            ? name : nil
        }
        if let note = clip.note, note.isEmpty || note.count > 10_000 { clip.note = nil }
        // 关键词只给片段、只收合规的（SnippetKeyword）；不合规的只是不带关键词
        clip.keyword = clip.keyword.flatMap { keyword in
          clip.snippet && SnippetKeyword.isValid(keyword) && keywords.insert(keyword).inserted
            ? keyword : nil
        }
        return clip
      }
    }
    clean.vocabulary = vocabulary.map { words in
      words.prefix(Self.maxWords).filter { word in
        !word.source.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty
          && word.source.count <= 10_000 && !word.result.isEmpty && word.result.count <= 100_000
          && Lang(rawValue: word.target) != nil && word.service.count <= 200
      }
    }
    // 便签：编号得是 UUID（统一成 UUID 自己的大写写法，同一个编号不因为大小写变成两条）、不重复；文字里的 NUL 去掉
    // （库里存不下它后面的字）；正文不超过单条上限、顺序得是有限的数，不然这条不要；标题超长的截到上限（不清空）；
    // 颜色、时间、修订号、顺序夹进范围
    var noteIDs: Set<String> = []
    clean.notes = notes.map { notes in
      notes.prefix(Self.maxNotes).compactMap { note in
        var note = note
        note.body = Note.sanitized(text: note.body)
        guard let id = UUID(uuidString: note.id)?.uuidString, note.order.isFinite,
          note.body.utf8.count <= Note.maxBodyBytes, noteIDs.insert(id).inserted
        else { return nil }
        note.id = id
        note.title = Note.sanitized(title: note.title)
        note.color = Note.storedPreset(of: note.color)
        note.tint = note.tint.flatMap(Note.rgb(hex:)).map(Note.hex(rgb:))
        note.createdAt = max(note.createdAt, 0)
        note.modifiedAt = max(note.modifiedAt, 0)
        note.revision = min(max(note.revision, 0), Note.maxRevision)
        note.order = min(max(note.order, -1e9), 1e9)
        return note
      }
    }
    if translateServices == nil { clean.secrets = nil }
    return clean
  }

  /// 收藏夹的名字：去首尾空白，空的、超过上限的不要（同 ClipboardStore 建收藏夹时的规则）
  private static func groupName(_ raw: String) -> String? {
    let name = raw.trimmingCharacters(in: .whitespacesAndNewlines)
    return name.isEmpty || name.count > ClipGroup.maxName ? nil : name
  }

  /// 把选中的类别写进偏好（self 得是 read 出来的）。「设置」「快捷键」整类换成文件里的样子：文件里有的写上，
  /// 没有的删掉（回到默认）；网页搜索按 id 合并。翻译服务不在这里写：列表在 TranslateServiceStore 手里（install）
  func apply(
    _ sections: Set<Section>, to defaults: UserDefaults = .standard,
    domainName: String? = Bundle.main.bundleIdentifier
  ) {
    if sections.contains(.preferences), let preferences {
      for (key, kind) in Self.kinds where kind != .statuses && kind != .reminders {
        if let value = preferences[key].flatMap(kind.plist) {
          defaults.set(value, forKey: key)
        } else {
          defaults.removeObject(forKey: key)
        }
      }
      // 布局：文件里有（而且解得出来）才写；没有就不动本机的——导入一份 0.6.0 之前导出的文件、或者对方没带布局，
      // 不能把本机的排法删掉
      if let text = Self.layoutText(preferences[Prefs.launchpadLayout]) {
        defaults.set(text, forKey: Prefs.launchpadLayout)
      }
      // 状态屏的状态是用户自己写的东西：不跟别的设置一样「文件里没有就回到默认」，也不整张换掉——文件里没有
      // （0.3.2 导出的、对方没改过列表）就不动本机的；有就按 id 更新和添加、不删本机独有的（同下面两张列表）。
      // 本机没存过（还是自带的三个）时直接用文件里的
      if case .statuses(let incoming)? = preferences[Prefs.statusScreenPresets] {
        let stored = defaults.data(forKey: Prefs.statusScreenPresets)
        let list = stored.map { StatusPreset.merged(incoming, into: StatusPreset.decode($0)) }
        if let data = Kind.statuses.plist(.statuses(list ?? incoming)) {
          defaults.set(data, forKey: Prefs.statusScreenPresets)
        }
      }
      // 提醒同上：用户自己写的东西，文件里有才按 id 合并，不删本机独有的。本机没存过（还是示例）时直接用文件里的
      if case .reminders(let incoming)? = preferences[Prefs.reminders] {
        let stored = defaults.data(forKey: Prefs.reminders)
        let list = stored.map { Reminder.merged(incoming, into: Reminder.decode($0)) }
        if let data = Kind.reminders.plist(.reminders(list ?? incoming)) {
          defaults.set(data, forKey: Prefs.reminders)
        }
      }
      // 旧档位（保留天数、历史条数）挪到现在的档位，免得设置页的选择器显示成空白
      Prefs.migrate(defaults, domainName: domainName)
    }
    if sections.contains(.hotkeys), let hotkeys {
      for action in HotKeyAction.allCases {
        if let entry = hotkeys[action.rawValue] {
          defaults.set(HotKeyAction.stored(entry), forKey: action.prefsKey)
        } else {
          defaults.removeObject(forKey: action.prefsKey)
        }
      }
      for key in ShotKey.allCases {
        if let entry = hotkeys[Self.shotPrefix + key.rawValue] {
          defaults.set(HotKeyAction.stored(entry), forKey: key.prefsKey)
        } else {
          defaults.removeObject(forKey: key.prefsKey)
        }
      }
    }
    if sections.contains(.engines), let searchEngines {
      let domain = domainName.flatMap(defaults.persistentDomain(forName:)) ?? [:]
      defaults.set(
        SearchEngineDetail.encode(Self.merge(searchEngines, into: Self.engines(in: domain))),
        forKey: Prefs.launcherWebSearchEngines)
    }
  }

  /// 导入选中的类别（self 得是 read 出来的）：先解密钥——密码不对就抛错，这时什么都还没写——再写偏好（apply）、
  /// 合并翻译服务、存密钥，片段 / 收藏和生词本并进各自的库（没给 clipboard / history 的那一类不导入），便签并进便签库
  /// （noteStore 是 nil = 便签这次用不了：跳过，结果里记一笔 notesSkipped；并进去了没存上盘记 notesUnsaved）。
  /// password 空着 = 不导入密钥；store：存一个密钥（账户名、值；默认写钥匙串，单测传假的）；
  /// beforeWriting：密码对了、马上要动手写之前调一次（导入前的自动备份，SettingsBackup；它抛错就什么都不写）
  @discardableResult
  func install(
    _ sections: Set<Section>, password: String = "", services: TranslateServiceStore,
    clipboard: ClipboardStore? = nil, history: HistoryStore? = nil,
    noteStore: NoteStore? = nil, to defaults: UserDefaults = .standard,
    domainName: String? = Bundle.main.bundleIdentifier,
    store: (String, String) -> Void = { Keychain.set($1, for: $0) },
    beforeWriting: () throws -> Void = {}
  ) throws -> Outcome {
    let importsServices = sections.contains(.services) && translateServices != nil
    var unsealed: [String: String] = [:]
    if importsServices, secrets != nil, !password.isEmpty {
      unsealed = accepted(try unseal(password: password))
    }
    try beforeWriting()
    apply(sections, to: defaults, domainName: domainName)
    if importsServices, let translateServices {
      services.services = Self.mergeServices(translateServices, into: services.services)
      for (account, value) in unsealed { store(account, value) }
    }
    var outcome = Outcome(secrets: unsealed.count)
    if sections.contains(.clips), let clips, let clipboard {
      (outcome.clipsAdded, outcome.clipsUpdated) = clipboard.adopt(clips, groups: clipGroups ?? [])
    }
    if sections.contains(.vocabulary), let vocabulary, let history {
      outcome.wordsAdded = history.adoptFavorites(vocabulary)
    }
    if sections.contains(.notes), let notes {
      if let noteStore {
        let adopted = noteStore.adopt(notes)
        (outcome.notesAdded, outcome.notesUpdated) = (adopted.added, adopted.updated)
        outcome.notesUnsaved = !adopted.saved
      } else {
        outcome.notesSkipped = !notes.isEmpty
      }
    }
    return outcome
  }

  /// 按 id 合并两张列表：文件里的排前面（同 id 的换成文件里的），本机独有的接在后面、不删
  static func merge<Item: Identifiable>(_ incoming: [Item], into current: [Item]) -> [Item] {
    let ids = Set(incoming.map(\.id))
    return incoming + current.filter { !ids.contains($0.id) }
  }

  /// 翻译服务照 merge 合并，只多一条（issue #35）：文件里那条没有附加要求、附加请求参数（旧版本导出的文件）时，留着本机写的——
  /// 那是用户自己写的字，不能导一个旧文件就无声没了
  static func mergeServices(_ incoming: [TranslateService], into current: [TranslateService])
    -> [TranslateService]
  {
    let local = Dictionary(current.map { ($0.id, $0) }, uniquingKeysWith: { a, _ in a })
    let incoming = incoming.map { service in
      var service = service
      if service.extraPrompt == nil { service.extraPrompt = local[service.id]?.extraPrompt }
      if service.extraBody == nil { service.extraBody = local[service.id]?.extraBody }
      return service
    }
    return merge(incoming, into: current)
  }

  /// 文件里的翻译服务会把文字和密钥发到哪些自己填的地址（主机名，带端口的连端口）：AI 服务的地址、DeepL 的 DeepLX 地址；
  /// 内置服务的官方接口不算。导入前列给用户看——别人给的文件里，名字叫 OpenAI 的服务连的不一定是 OpenAI。
  /// 地址用发请求时的同一套解析（AIService.endpoint、DeepL.deepLXURL）；填了地址却认不出主机的，把填的原样列出来，不跳过；
  /// 启用的服务排前面（导入后马上会用到的）
  var customHosts: [String] {
    let services = translateServices ?? []
    var hosts: [String] = []
    for service in services.filter(\.isEnabled) + services.filter({ !$0.isEnabled }) {
      let url: URL?
      switch service.kind {
      case .ai: url = AIService.endpoint(service.baseURL ?? "", service.aiProtocol ?? .openai)
      case .deepl where service.usesDeepLX == true: url = DeepL.deepLXURL(service)
      default: continue
      }
      let raw = (service.baseURL ?? "").trimmingCharacters(in: .whitespacesAndNewlines)
      let name: String
      if let url, let host = url.host(percentEncoded: false), !host.isEmpty {
        name = url.port.map { "\(host):\($0)" } ?? host
      } else if !raw.isEmpty {
        name = raw
      } else {
        continue
      }
      if !hosts.contains(name) { hosts.append(name) }
    }
    return hosts
  }

  /// 导入「设置」后历史会不会保留得比现在少（保留天数、图片上限、翻译历史条数变小，或者新打开了退出 / 锁屏时清空）：
  /// 超出的普通历史会被清理，导入前要先说。文件里没有的键按默认值算（导入后它会回到默认）
  func keepsLessHistory(than defaults: UserDefaults = .standard) -> Bool {
    guard preferences != nil else { return false }
    let limits = [
      Prefs.clipboardRetentionDays, Prefs.clipboardImageBudgetMB, Prefs.translateHistoryLimit,
    ]
    let clears = [Prefs.clipboardClearOnQuit, Prefs.clipboardClearOnLock]
    return limits.contains { key in
      // 0 = 永久 / 不限
      let (new, old) = (incoming(key) as? Int ?? 0, defaults.integer(forKey: key))
      return new != 0 && (old == 0 || new < old)
    }
      || clears.contains { incoming($0) as? Bool == true && !defaults.bool(forKey: $0) }
  }

  /// 导入「设置」后会添加的插件（插件页改版 F1，导入前列出来，要授权的另说）：文件里是添加着（文件里没有的按默认值算——导入后
  /// 它回到默认）、这台现在没添加、这台用得了的
  func addedPlugins(comparedTo defaults: UserDefaults = .standard) -> [Feature] {
    guard preferences != nil else { return [] }
    return Feature.allCases.filter { plugin in
      plugin.isPlugin && plugin.isAvailable
        && (incoming(plugin.prefsKey) as? Bool ?? plugin.defaultOn)
        && !(defaults.object(forKey: plugin.prefsKey) as? Bool ?? plugin.defaultOn)
    }
  }

  /// 导入「设置」后哪些隐私保护会比现在弱（导入前橙字逐条说；没有就是空的）：不再过滤疑似密钥、剪贴板不记录的 App 变少、
  /// 新打开复制即译、新打开抢先体验（产品体检 P1 评审）。文件里没有的键按默认值算
  func privacyLosses(comparedTo defaults: UserDefaults = .standard) -> [String] {
    guard preferences != nil else { return [] }
    var losses: [String] = []
    if incoming(Prefs.clipboardBlockSensitive) as? Bool == false,
      defaults.bool(forKey: Prefs.clipboardBlockSensitive)
    {
      losses.append(String(localized: "不再过滤疑似密钥和银行卡号"))
    }
    let excluded = Set(incoming(Prefs.clipboardExcludedBundleIDs) as? [String] ?? [])
    let current = Set(defaults.stringArray(forKey: Prefs.clipboardExcludedBundleIDs) ?? [])
    if !current.isSubset(of: excluded) { losses.append(String(localized: "剪贴板「不记录」的 App 会变少")) }
    // 功能开关（Feature）：没存过 = 开。剪贴板从关变开 = 又开始记复制的东西
    let local = { (key: String) in defaults.object(forKey: key) as? Bool ?? true }
    let clipboard = Feature.clipboard.prefsKey
    if incoming(clipboard) as? Bool != false, !local(clipboard) {
      losses.append(String(localized: "会开始记录剪贴板"))
    }
    // 复制即译实际跑不跑看两样：翻译这个功能开着、复制即译开着（只比其中一样会漏掉「翻译从关变开」）
    let translate = Feature.translate.prefsKey
    let copiesNow = local(translate) && defaults.bool(forKey: Prefs.translateCopyToTranslate)
    let copiesAfter =
      incoming(translate) as? Bool != false
      && incoming(Prefs.translateCopyToTranslate) as? Bool == true
    if copiesAfter, !copiesNow {
      losses.append(String(localized: "会打开复制即译（复制的外语文字自动发给翻译服务）"))
    }
    // 改错字（转文字第 5 批 A1）：转文字插件、改错字开着，边录边出字或按住说话（2026-12-19）开着，才把说的话发给大模型
    let transcribe = Feature.transcribe.prefsKey
    let transcribesNow =
      defaults.object(forKey: transcribe) as? Bool ?? Feature.transcribe.defaultOn
    let transcribesAfter = incoming(transcribe) as? Bool == true
    let sendsNow =
      transcribesNow && defaults.bool(forKey: Prefs.transcribeLiveCorrect)
      && (defaults.bool(forKey: Prefs.transcribeLive) || defaults.bool(forKey: Prefs.holdToTalk))
    let sendsAfter =
      transcribesAfter && incoming(Prefs.transcribeLiveCorrect) as? Bool == true
      && (incoming(Prefs.transcribeLive) as? Bool == true
        || incoming(Prefs.holdToTalk) as? Bool == true)
    if sendsAfter, !sendsNow {
      losses.append(String(localized: "会打开让大模型改错字（说的话会发给大模型）"))
    }
    // 按住说话：从关变开 = 按着那个键时会开麦克风
    let holdsNow = transcribesNow && defaults.bool(forKey: Prefs.holdToTalk)
    if transcribesAfter, incoming(Prefs.holdToTalk) as? Bool == true, !holdsNow {
      losses.append(String(localized: "会打开按住说话（按着那个键时开麦克风）"))
    }
    // 动画表情包（EmojiPack）：从关变开 = 挑到有动画版的表情时会联网下载
    let emoji = Prefs.emojiPackDownloads
    if incoming(emoji) as? Bool != false, !local(emoji) {
      losses.append(String(localized: "会自动下载挑的表情的动画"))
    }
    // 歌词（刘海岛，2026-12-30）：从不显示变成显示 = 放的每首歌的歌名、艺人都发出去
    let lyrics = Prefs.islandLyrics
    let shows = { (value: Any?) in (value as? String).flatMap(Lyrics.Place.init) ?? .off != .off }
    if shows(incoming(lyrics)), !shows(defaults.string(forKey: lyrics)) {
      losses.append(String(localized: "会打开歌词（放的歌的歌名和艺人会发给 lrclib.net）"))
    }
    // 抢先体验（产品体检 P1）：从关变开 = 会收到、装上还没正式发布的版本
    let early = Prefs.updateEarlyAccess
    if incoming(early) as? Bool == true, !defaults.bool(forKey: early) {
      losses.append(String(localized: "会打开抢先体验"))
    }
    return losses
  }

  /// 导入「设置」后这个键的值：文件里有就是文件里的，没有就是默认值（导入时它会回到默认）
  private func incoming(_ key: String) -> Any? {
    preferences?[key].flatMap { Self.kinds[key]?.plist($0) } ?? Prefs.defaults[key]
  }

  /// 偏好里的网页搜索列表（没存过用默认的）
  private static func engines(in domain: [String: Any]) -> [SearchEngine] {
    SearchEngineDetail.decode(domain[Prefs.launcherWebSearchEngines] as? Data)
  }
}

extension SettingsArchive.Clip {
  /// 留下的文字条目 → 文件里的样子（不是文字、没留下、正文为空的给 nil）
  init?(_ item: ClipItem, groups: [ClipGroup]) {
    guard item.kind == .text, item.isRetained, let text = item.text, !text.isEmpty else {
      return nil
    }
    self.init(
      text: text, note: item.note, favorite: item.favorite, snippet: item.isSnippet,
      group: groups.first { $0.id == item.groupID }?.name, copiedAt: item.copiedAt,
      keyword: item.isSnippet ? item.keyword : nil)
  }
}

extension SettingsArchive.NoteEntry {
  /// 没删的便签 → 文件里的样子（「最近删除」里的给 nil）
  init?(_ note: Note) {
    guard note.deletedAt == nil else { return nil }
    self.init(
      id: note.id, title: note.title, body: note.body, color: Note.storedPreset(of: note.color),
      createdAt: Note.milliseconds(note.createdAt), modifiedAt: Note.milliseconds(note.modifiedAt),
      revision: note.revision, archived: note.isArchived, pinned: note.isPinned, order: note.order,
      tint: Note.customRGB(of: note.color).map(Note.hex(rgb:)))
  }

  /// 文件可能是别人给的、手改过的：哪一条缺了字段、类型不对（连「不是一个对象」在内），读成编号为空的一条——
  /// SettingsArchive.sanitized 按编号筛掉它，只丢这一条，不连累整个文件。写出去用自动合成的那一套
  init(from decoder: Decoder) throws {
    guard let values = try? decoder.container(keyedBy: CodingKeys.self),
      let id = try? values.decode(String.self, forKey: .id),
      let title = try? values.decode(String.self, forKey: .title),
      let body = try? values.decode(String.self, forKey: .body),
      let color = try? values.decode(Int.self, forKey: .color),
      let createdAt = try? values.decode(Int64.self, forKey: .createdAt),
      let modifiedAt = try? values.decode(Int64.self, forKey: .modifiedAt),
      let revision = try? values.decode(Int.self, forKey: .revision),
      let archived = try? values.decode(Bool.self, forKey: .archived),
      let pinned = try? values.decode(Bool.self, forKey: .pinned),
      let order = try? values.decode(Double.self, forKey: .order)
    else {
      self.init(
        id: "", title: "", body: "", color: 0, createdAt: 0, modifiedAt: 0, revision: 0,
        archived: false, pinned: false, order: 0)
      return
    }
    // 自定义纸色的色值是可选的：没有、类型不对都当没有（这一条照样要）
    self.init(
      id: id, title: title, body: body, color: color, createdAt: createdAt,
      modifiedAt: modifiedAt, revision: revision, archived: archived, pinned: pinned, order: order,
      tint: try? values.decode(String.self, forKey: .tint))
  }
}

extension SettingsArchive.Word {
  init(_ entry: HistoryStore.Entry) {
    self.init(
      source: entry.source, target: entry.target.rawValue, result: entry.result,
      service: entry.service, createdAt: entry.createdAt)
  }
}
