// ClipboardFilter 单测：敏感文本（含旧版两处 bug 的回归、固定前缀的常见密钥）、卡号、排除 App（bundle ID 精确匹配与旧列表迁移）；
// 采集时的隐私标记与来源判断（ClipboardWatcher）、旧偏好升级（Prefs.migrate）。

import AppKit
import Testing

@testable import KittyTools

struct ClipboardFilterTests {
  @Test func cardNumbers() {
    #expect(ClipboardFilter.looksSensitive("4111 1111 1111 1111"))  // Visa 公开测试号
    #expect(ClipboardFilter.looksSensitive("4111-1111-1111-1111"))
    #expect(!ClipboardFilter.looksSensitive("1234567890123456"))  // 不过 Luhn
    #expect(!ClipboardFilter.looksSensitive("order 4111111111111111"))  // 不是整段数字
    #expect(
      !ClipboardFilter.looksLikeCardNumber(String(repeating: "4111 1111 1111 1111 ", count: 10)))
  }

  @Test func apiKeys() {
    #expect(ClipboardFilter.looksSensitive("SK-ABCDEFGHIJ0123456789xyz"))
    // 旧版漏拦的现行格式
    #expect(ClipboardFilter.looksSensitive("sk-proj-Ab3dEf6hIj9kLmN0pQrStUvWx"))
    #expect(ClipboardFilter.looksSensitive("key: sk-ant-api03-AbC123dEf456GhI789jKl"))
    #expect(!ClipboardFilter.looksSensitive("sk-short1"))
    // 放行 - 之后不能误伤连字符英文（没有数字 / 前面不是词边界）
    #expect(!ClipboardFilter.looksSensitive("desk-organizer-product-description-long"))
    #expect(!ClipboardFilter.looksSensitive("task-2024-roadmap-planning-document-v2"))
  }

  @Test func bearerTokens() {
    #expect(ClipboardFilter.looksSensitive("Authorization: Bearer eyJhbGciOiJIUzI1NiIsInR5cCI6"))
    #expect(!ClipboardFilter.looksSensitive("Bearer abc123"))
    // 旧版 bug：只要 bearer 后面整段够长就判敏感，一篇讲 bearer token 的文章会被整段丢弃
    #expect(
      !ClipboardFilter.looksSensitive(
        "OAuth uses a bearer token in the Authorization header; this paragraph explains why."))
  }

  @Test func ordinaryText() {
    #expect(!ClipboardFilter.looksSensitive("你好，世界"))
    #expect(!ClipboardFilter.looksSensitive(String(repeating: "中文剪贴板内容", count: 500)))
  }

  /// 固定前缀的密钥（体检 B5）：每种一条命中；文章里提到前缀、长度不够、前面不是词边界的不拦
  @Test func knownSecretFormats() {
    let hits = [
      "token: ghp_" + String(repeating: "a1B2", count: 9),
      "github_pat_" + String(repeating: "Ab3_", count: 16),
      "AKIAIOSFODNN7EXAMPLE",
      "xoxb-1234567890-abcdefghij",
      "AIza" + String(repeating: "Sy_-9", count: 7),
      "-----BEGIN RSA PRIVATE KEY-----\nMIIEow...",
      "-----BEGIN PRIVATE KEY-----",
      "eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxMjM0NTY3ODkwIn0.dozjgNryP4J3jVmNHl0w5N_XgL0n3I9PlFUP0THsR8U",
      "密钥ghp_" + String(repeating: "a1B2", count: 9),  // 中文紧挨着也算词边界
    ]
    for text in hits { #expect(ClipboardFilter.looksSensitive(text), "\(text)") }
    let misses = [
      "ghp_ 开头的 token 是 GitHub 的个人访问令牌",
      "ghp_short123",
      "xghp_" + String(repeating: "a1B2", count: 9),
      "AKIA 开头的是 AWS 的访问密钥",
      "xoxb-short",
      "BEGIN PRIVATE KEY 是私钥文件的开头",
      "eyJ 开头的一般是 JWT",
    ]
    for text in misses { #expect(!ClipboardFilter.looksSensitive(text), "\(text)") }
  }

  /// 第四轮体检 E24③ 补的几种：Stripe（sk_ / rk_ 的 live / test）、GitLab、npm、Hugging Face。每种一条命中；
  /// 文章里提到前缀、长度不够、前面不是词边界、变量名这类短的普通词不拦
  @Test func moreKnownSecretFormats() {
    let stripe = String(repeating: "a1B2", count: 6)  // 24 位
    let hits = [
      "sk_live_" + stripe, "sk_test_" + stripe, "rk_live_" + stripe, "rk_test_" + stripe,
      "STRIPE_KEY=sk_live_" + stripe + "xyz",
      "glpat-" + String(repeating: "aB3_", count: 5),
      "token=npm_" + String(repeating: "a1B2", count: 9),
      "hf_" + String(repeating: "aBcDeFgHiJ", count: 3) + "kLmN",
      "密钥hf_" + String(repeating: "aBcDeFgHiJ", count: 3) + "kLmN",
    ]
    for text in hits { #expect(ClipboardFilter.looksSensitive(text), "\(text)") }
    let misses = [
      "sk_live_ 开头的是 Stripe 的正式密钥", "sk_test_short123",
      "ask_live_" + stripe,  // 前面不是词边界
      "sk_prod_" + stripe,  // 不认的环境名
      "glpat- 开头的是 GitLab 的个人令牌", "glpat-short",
      "npm_config_cache", "npm_package_name", "npm_" + String(repeating: "a1", count: 10),
      "hf_hub_download", "hf_model_name_for_tests",
      "hf_" + String(repeating: "a1", count: 16),  // 32 位，不够
    ]
    for text in misses { #expect(!ClipboardFilter.looksSensitive(text), "\(text)") }
  }

  /// 大段文本（watcher 在主线程过滤，最多 5 MB）：只在字节上找确切前缀，不对全文跑正则。
  /// 1 MB 满是 gh / night / light 的英文不命中、也不慢；后面藏着一个 token 照样拦住
  @Test func largeTextStaysFast() {
    let prose = String(
      repeating: "The night light was high, though the thought of ghosts ghostly eyJ xox AKIA. ",
      count: 13_000)
    let clock = ContinuousClock()
    var sensitive = true
    let elapsed = clock.measure { sensitive = ClipboardFilter.looksSensitive(prose) }
    #expect(!sensitive)
    #expect(elapsed < .milliseconds(500), "\(elapsed)")
    #expect(ClipboardFilter.looksSensitive(prose + "ghp_" + String(repeating: "a1B2", count: 9)))
  }

  /// 排除 App 按 bundle ID 精确匹配（体检 A11）：填「Code」不会连 Xcode 一起排除
  @Test func excludedApps() {
    let excluded: Set = ["com.apple.Passwords", "Code"]
    #expect(ClipboardFilter.isExcluded(bundleID: "com.apple.Passwords", excluded: excluded))
    #expect(!ClipboardFilter.isExcluded(bundleID: "com.apple.dt.Xcode", excluded: excluded))
    #expect(!ClipboardFilter.isExcluded(bundleID: "com.microsoft.VSCode", excluded: excluded))
    #expect(!ClipboardFilter.isExcluded(bundleID: nil, excluded: excluded))
  }

  /// 旧的关键词列表：含「.」的留下，名称关键词丢掉，并上默认的密码管理器（不重复）
  @Test func migratesExcludedKeywords() {
    let migrated = ClipboardFilter.migratedExcluded([
      "1Password", "com.tinyspeck.slackmacgap", " com.apple.Passwords ", "钥匙串",
    ])
    #expect(migrated.first == "com.tinyspeck.slackmacgap")
    #expect(Set(migrated) == Set(ClipboardFilter.defaultExcluded + ["com.tinyspeck.slackmacgap"]))
    #expect(migrated.count == ClipboardFilter.defaultExcluded.count + 1)
  }

  /// 旧偏好升级：改过排除列表的只迁一次（之后删掉默认项不会被加回来）；保留天数不在新档位里的挪到下一档
  @Test func migratesPreferences() throws {
    let suite = TestDefaults.name("kitty-prefs-test")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    defaults.set(["1Password", "com.example.secret"], forKey: Prefs.clipboardExcludedAppsLegacy)
    defaults.set(14, forKey: Prefs.clipboardRetentionDays)
    Prefs.migrate(defaults, domainName: suite)
    let migrated = defaults.stringArray(forKey: Prefs.clipboardExcludedBundleIDs) ?? []
    #expect(migrated.contains("com.example.secret") && migrated.contains("com.1password.1password"))
    #expect(defaults.object(forKey: Prefs.clipboardExcludedAppsLegacy) == nil)
    #expect(defaults.integer(forKey: Prefs.clipboardRetentionDays) == 30)
    defaults.set(["com.example.secret"], forKey: Prefs.clipboardExcludedBundleIDs)
    defaults.set(3, forKey: Prefs.clipboardRetentionDays)
    Prefs.migrate(defaults, domainName: suite)
    #expect(
      defaults.stringArray(forKey: Prefs.clipboardExcludedBundleIDs) == ["com.example.secret"])
    #expect(defaults.integer(forKey: Prefs.clipboardRetentionDays) == 7)
  }

  /// 隐私标记（体检 B4）：nspasteboard.org 的三种之外，1Password 7、TypeIt4Me、Keyboard Maestro、KeeWeb 等的也不记
  @Test func privateMarkers() {
    for type in [
      "org.nspasteboard.ConcealedType", "com.agilebits.onepassword", "Pasteboard generator type",
      "com.typeit4me.clipping", "de.petermaurer.TransientPasteboardType", "net.antelle.keeweb",
    ] {
      #expect(ClipboardWatcher.privateMarkers.contains(.init(type)), "\(type)")
    }
  }

  /// 跨设备同步过来的（issue #32：豆包输入法的跨设备剪贴板标成「临时」）：不看「临时」「自动生成」，照通用剪贴板记；
  /// 「隐私」、密码管理器的标记照旧不记；没有跨设备标记的「临时」照旧不记
  @Test func crossDeviceIgnoresTransient() {
    let text: NSPasteboard.PasteboardType = .string
    let doubao = NSPasteboard.PasteboardType(
      "com.bytedance.doubaoime.cross-device-clipboard.remote")
    let transient = NSPasteboard.PasteboardType("org.nspasteboard.TransientType")
    let generated = NSPasteboard.PasteboardType("org.nspasteboard.AutoGeneratedType")
    let concealed = NSPasteboard.PasteboardType("org.nspasteboard.ConcealedType")
    // 报告人贴的那一组
    let reported = [text, .init("NSStringPboardType"), doubao, transient]
    #expect(!ClipboardWatcher.isPrivate(reported))
    #expect(ClipboardWatcher.isCrossDevice(reported))
    #expect(!ClipboardWatcher.isPrivate([text, ClipboardWatcher.remoteMarker, generated]))
    #expect(ClipboardWatcher.isPrivate([text, transient]))
    #expect(ClipboardWatcher.isPrivate([text, generated]))
    #expect(ClipboardWatcher.isPrivate([text, doubao, concealed, transient]))
    #expect(ClipboardWatcher.isPrivate([text, doubao, .init("com.agilebits.onepassword")]))
    #expect(
      ClipboardWatcher.isPrivate([text, doubao, .init("de.petermaurer.TransientPasteboardType")]))
    #expect(!ClipboardWatcher.isPrivate([text]) && !ClipboardWatcher.isCrossDevice([text]))
  }

  /// 来源（体检 B6）：通用剪贴板过来的是「其他设备」、没有 bundle ID；有来源标记用它（名字按 bundle ID 查，查不到用 ID）；
  /// 都没有才是前台 App
  @Test func clipSource() {
    let front = (name: String?("Xcode"), bundleID: String?("com.apple.dt.Xcode"))
    let names = ["com.apple.Safari": "Safari"]
    let source = { (remote: Bool, marker: String?) in
      ClipboardWatcher.source(remote: remote, marker: marker, frontmost: front) { names[$0] }
    }
    #expect(source(true, "com.apple.Safari") == ("其他设备", nil))
    #expect(source(false, "com.apple.Safari") == ("Safari", "com.apple.Safari"))
    #expect(source(false, "com.example.cli") == ("com.example.cli", "com.example.cli"))
    #expect(source(false, nil) == ("Xcode", "com.apple.dt.Xcode"))
    #expect(source(false, "") == ("Xcode", "com.apple.dt.Xcode"))
    // 在本 App 自己的浮层里 ⌘C（翻译原文 / 译文等）：没有来源（体检 B20），不认轮询时的前台 App
    let own = { (remote: Bool, marker: String?) in
      ClipboardWatcher.source(ownWindow: true, remote: remote, marker: marker, frontmost: front) {
        names[$0]
      }
    }
    #expect(own(false, nil) == (nil, nil))
    // 写入方打了来源标记的仍按标记算：排除的 App 不会因为本 App 在前台就漏过过滤
    #expect(own(false, "com.apple.Safari") == ("Safari", "com.apple.Safari"))
    #expect(
      ClipboardFilter.isExcluded(
        bundleID: own(false, "com.apple.Safari").bundleID, excluded: ["com.apple.Safari"]))
    #expect(own(true, nil) == ("其他设备", nil))
  }

  /// 第四轮体检 E17：通用剪贴板过来的照常记、不触发复制即译；自家窗口里复制的不触发；来源标记过来的照常
  @Test func copyToTranslateSkipsRemoteAndOwnCopies() {
    let trigger = ClipboardWatcher.triggersCopyToTranslate
    #expect(trigger(false, false, ("Safari", "com.apple.Safari")))
    #expect(!trigger(false, true, ("其他设备", nil)))
    #expect(!trigger(true, true, ("其他设备", nil)))
    #expect(!trigger(true, false, (nil, nil)))
    #expect(trigger(true, false, ("Safari", "com.apple.Safari")))
  }

  /// 产品体检 N1：连按两下 ⌘C 的判定。两下落在两轮里（同一段字、隔得近、中间按过键）；落在同一轮里（changeCount 跳了这个
  /// App 单按的两倍、这一轮按了两个键）；单按一下跳 2 的 App 学过之后，⌘A ⌘C 不再当成连按
  @Test func copyTwiceDetection() {
    /// observe 是 mutating 的，#expect 里不能直接调
    func feed(
      _ judge: inout CopyTwice, text: String, app: String?, changes: Int, presses: Int,
      keyDowns: UInt32, at time: TimeInterval
    ) -> Bool {
      judge.observe(
        text: text, app: app, changes: changes, presses: presses, keyDowns: keyDowns, at: time)
    }
    var judge = CopyTwice()
    // 两轮：第一下不算，第二下同一段字、0.3 s 后、中间按了一个键 → 连按；第三下从头算
    #expect(!feed(&judge, text: "hi", app: "a", changes: 1, presses: 1, keyDowns: 10, at: 0))
    #expect(feed(&judge, text: "hi", app: "a", changes: 1, presses: 1, keyDowns: 11, at: 0.3))
    #expect(!feed(&judge, text: "hi", app: "a", changes: 1, presses: 1, keyDowns: 12, at: 0.6))
    // 隔太久、字不一样、中间没按过键（别的程序又写了一遍）都不算
    var slow = CopyTwice()
    #expect(!feed(&slow, text: "hi", app: "a", changes: 1, presses: 1, keyDowns: 10, at: 0))
    #expect(!feed(&slow, text: "hi", app: "a", changes: 1, presses: 1, keyDowns: 11, at: 1.2))
    var other = CopyTwice()
    #expect(!feed(&other, text: "hi", app: "a", changes: 1, presses: 1, keyDowns: 10, at: 0))
    #expect(!feed(&other, text: "yo", app: "a", changes: 1, presses: 1, keyDowns: 11, at: 0.3))
    var program = CopyTwice()
    #expect(!feed(&program, text: "hi", app: "a", changes: 1, presses: 1, keyDowns: 10, at: 0))
    #expect(!feed(&program, text: "hi", app: "a", changes: 1, presses: 0, keyDowns: 10, at: 0.3))
    // 同一轮：跳 2、按了两个键 → 连按；跳 2 却只按了一个键（单按一下就跳 2 的 App）不算，学下来
    var same = CopyTwice()
    #expect(feed(&same, text: "hi", app: "a", changes: 2, presses: 2, keyDowns: 12, at: 0))
    #expect(!feed(&same, text: "x", app: "b", changes: 2, presses: 1, keyDowns: 13, at: 5))
    #expect(same.bumps["b"] == 2)
    // b 里 ⌘A ⌘C（一轮两个键、跳 2）不算；b 里真连按在同一轮（跳 4）算
    #expect(!feed(&same, text: "y", app: "b", changes: 2, presses: 2, keyDowns: 15, at: 10))
    #expect(feed(&same, text: "z", app: "b", changes: 4, presses: 2, keyDowns: 17, at: 20))
    // 跳几取见过的最小：后来看到一次单按跳 1 就按 1 算
    #expect(!feed(&same, text: "w", app: "b", changes: 1, presses: 1, keyDowns: 18, at: 30))
    #expect(same.bumps["b"] == 1)
    // 没有来源的（另一台设备）不学，按 1 算
    var remote = CopyTwice()
    #expect(!feed(&remote, text: "r", app: nil, changes: 2, presses: 1, keyDowns: 1, at: 0))
    #expect(remote.bumps.isEmpty)
  }

  /// 产品体检 D8：没记下来的复制在面板底栏说一句，几种原因合成一句，都没有不说。第七轮体检 U7：攒到下次打开才说，写
  /// 「上次以来」；太大、读不出的图片也算
  @Test func skippedCopiesNotice() {
    typealias Skipped = ClipboardWatcher.Skipped
    #expect(ClipboardPanelModel.skippedText(Skipped()) == nil)
    #expect(
      ClipboardPanelModel.skippedText(Skipped(sensitive: 1)) == "上次以来 1 条没记录：疑似密钥")
    #expect(
      ClipboardPanelModel.skippedText(Skipped(sensitive: 1, tooLarge: 2))
        == "上次以来 3 条没记录：疑似密钥、超长文字")
    #expect(
      ClipboardPanelModel.skippedText(Skipped(sensitive: 1, tooLarge: 1, images: 1))
        == "上次以来 3 条没记录：疑似密钥、超长文字、太大的图片")
  }

  /// 默认不记录的 App 没装时列表里写名字，不写 bundle ID（系统自带的两个总在，不用列）
  @Test func defaultExcludedAppsHaveNames() {
    for id in ClipboardFilter.defaultExcluded where !id.hasPrefix("com.apple.") {
      #expect(ClipboardFilter.defaultNames[id] != nil, "\(id)")
    }
  }
}
