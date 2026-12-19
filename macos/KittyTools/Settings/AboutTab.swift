// 设置 › 关于（Whisker 品牌页）：128 pt 大图标（点一下摇一摇，悬停时跟着指针 3D 倾斜 ≤ 6°）+ 26 pt 圆体字标 +
// 版本胶囊 + 应用内更新（Updater：检查更新、发现新版本时「更新并重新打开」、下载中「取消」、自动检查开关）+ 更新日志时间线
// （随包分发的 changelog.json，最新版在前；只展开当前版本，别的折叠成一行、点了才排它的条目——2026-11-05 用户报全部展开太长、
// 滚动卡）；可以重看欢迎引导；「反馈问题」（第四轮体检 X14）打开 GitHub 上新建问题的页面，预填环境信息（版本、芯片、系统、语言、
// 开着的功能和插件），不带任何用户数据（feedbackURL / environment，纯函数）；旁边「拷贝环境信息」把同一份写进剪贴板（产品体检 P3：
// 打不开 GitHub、没有账号的贴到哪里都行），闪退后岛上的「反馈」也走 feedbackURL（P2，另带崩溃线程的前几帧）；更新那一组多一个
// 「抢先体验」（测试版频道，见 Updater 文件头）。更新后第一次启动不再自动打开这一页，只由刘海岛说
// 「已更新到 x」+ 本版摘要（AppDelegate 比较 lastSeenVersion，体检 A29），全文在这里。
// 页面最底下几行小字是素材和参考产品的出处（状态屏的动画表情、便签参考的 Noty、触控板手势改写自的 Trackpad Edges，都是 MIT，
// 许可要求随包带着许可全文；mac-whisker §11）。2026-12-17 全局优化 L1：只借了思路、一行代码没拷的也写一行（保持唤醒参考的
// KeepingYouAwake、平滑滚动参考的 Mos、菜单栏收纳参考的 Ice 和 Thaw），没有许可全文的链接——GPL、CC BY-NC 的只借思路。
// 以后拿了别人的代码（只拿 MIT / Apache / BSD / Unlicense 的）：许可全文放进 Resources/，这里加一行带链接。
// 更新那三个勾选框下面一块演示（2026-12-17「设置的演示」第 6 批，AboutDemo）：停在哪个上演哪一段，拨了演一遍。

import SwiftUI

struct AboutTab: View {
  /// changelog.json 的一个版本。中英两份（0.10.0 起，旧版也补齐了）：英文界面读 summaryEn / textEn，缺了退回中文；
  /// scope 是功能名，走目录（发布说明里 build-dmg.sh 同样按目录取英文）
  struct Release: Decodable, Identifiable {
    struct Change: Decodable, Hashable {
      let type: String
      let scope: String
      let text: String
      var textEn: String? = nil

      /// 界面语言那一份
      var localizedText: String { AboutTab.localized(text, english: textEn) }
      var localizedScope: String { String(localized: String.LocalizationValue(scope)) }
    }

    let version: String
    let date: String
    let summary: String
    var summaryEn: String? = nil
    let changes: [Change]
    var id: String { version }

    /// 界面语言那一份（刘海岛「已更新到 x」也读它）
    var localizedSummary: String { AboutTab.localized(summary, english: summaryEn) }
  }

  /// 更新日志的一段字：英文界面用英文那份，没有（或是空的）就用中文
  static func localized(
    _ chinese: String, english: String?, isEnglish: Bool = InterfaceLanguage.isEnglish
  ) -> String {
    guard isEnglish, let english, !english.isEmpty else { return chinese }
    return english
  }

  /// 应用内更新（截图自检里传一个摆好状态的；nil 就不显示更新那一行）
  var updater: Updater?
  /// 重看欢迎引导
  var showOnboarding: () -> Void = {}
  /// 日志窗口、导出诊断包（参数：导完再打开的反馈页；2026-12-14 日志方案 C1、D2）
  var showLogs: () -> Void = {}
  var exportDiagnostics: (URL?) -> Void = { _ in }
  @AppStorage(Prefs.updateAutoCheck) private var autoCheck = true
  @AppStorage(Prefs.updateInstallOnQuit) private var installOnQuit = true
  @AppStorage(Prefs.updateEarlyAccess) private var earlyAccess = false
  /// 「拷贝环境信息」之后说一声（截图自检里没有）
  @Environment(Island.self) private var island: Island?
  /// 更新那三个勾选框下面的演示（AboutDemo）
  @State private var demo = AboutDemoFocus()

  static let version =
    Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? ""
  /// 构建号（CFBundleVersion）：build-dmg.sh 打包时写成 UTC 时刻「年月日.时分」，Updater 版本号一样时比它；开发版是 1
  static let build = Bundle.main.object(forInfoDictionaryKey: "CFBundleVersion") as? String
  /// 这份是测试版（build-beta.sh 打的包，Info.plist 的 KittyUpdateChannel 是 beta）
  static let isBeta =
    Bundle.main.object(forInfoDictionaryKey: "KittyUpdateChannel") as? String == "beta"
  /// 界面上写的版本：正式版只写版本号（构建号对用户没有意义，2026-12-11 用户要求去掉，环境信息里照旧带）；测试版带上构建号
  /// （同号的测试版一天好几版，和 Updater.Release.name 一个写法）
  static var versionName: String {
    if isBeta, let build { "\(version) (\(build))" } else { version }
  }

  /// 版本胶囊上的字
  private static var versionLine: LocalizedStringResource { "版本 \(versionName)" }

  static let releases: [Release] = load()
  /// 更新日志一开始展开的那一版
  static let expandedVersion = firstExpanded(in: releases, current: version)

  /// 当前版本；changelog 里没有它（开发中的新版本号）就是最新的那一条（列表最新在前）
  static func firstExpanded(in releases: [Release], current: String) -> String? {
    releases.contains { $0.version == current } ? current : releases.first?.version
  }

  /// 随包的 changelog.json（读不出来就是空的）
  private static func load() -> [Release] {
    guard let url = Bundle.main.url(forResource: "changelog", withExtension: "json"),
      let data = try? Data(contentsOf: url)
    else { return [] }
    return (try? JSONDecoder().decode([Release].self, from: data)) ?? []
  }

  var body: some View {
    ScrollView {
      VStack(spacing: 0) {
        VStack(spacing: 12) {
          // 关于页放 App 图标本身（设置焕新 A6：用户在对比页选的，插图不放这里）
          BrandIcon(size: 128)
          Text("Kitty Tools")
            .font(.system(size: 26, weight: .bold, design: .rounded))
          Text(Self.versionLine)
            .font(.system(size: 12, weight: .medium))
            .foregroundStyle(Style.brandInk)
            .padding(.horizontal, 10)
            .padding(.vertical, 4)
            .background(Style.brand.opacity(0.12), in: .capsule)
            .textSelection(.enabled)
          if let updater { updateRow(updater) }
          HStack(spacing: 16) {
            Button("打开发布页") { NSWorkspace.shared.open(Updater.releasesPage) }
            Button("重看欢迎引导", action: showOnboarding)
            // 先把诊断包导到桌面，再开新建问题页（D2）
            Button("反馈问题") { exportDiagnostics(Self.feedbackURL(diagnostics: true)) }
              .help("把诊断包导出到桌面，再在 GitHub 上新建一个问题")
            // P3：打不开 GitHub、没有账号的，拷下来贴到哪里都行
            Button("拷贝环境信息") {
              Paster.write(string: Self.environment(), record: true)
              island?.show("已拷贝环境信息")
            }
            .help("版本、芯片、系统、语言和开着的功能")
          }
          .buttonStyle(.plain).foregroundStyle(Style.brandInk).pointerStyle(.link)
          .font(.callout)
          // 日志（C1）：每个操作一行，出了问题导出来发给我们
          HStack(spacing: 16) {
            Button("查看日志", action: showLogs)
              .help("每个操作一行：只有发生了什么和数字，不含你的内容")
            Button("导出诊断包…") { exportDiagnostics(nil) }
              .help("日志、环境信息和闪退摘要打成一个 zip，存到桌面")
          }
          .buttonStyle(.plain).foregroundStyle(Style.brandInk).pointerStyle(.link)
          .font(.callout)
        }
        .padding(.top, 36)
        .padding(.bottom, 24)
        .frame(maxWidth: .infinity)
        .background(
          LinearGradient(
            colors: [Style.brandCream, Style.brandCream.opacity(0)], startPoint: .top,
            endPoint: .bottom))
        VStack(alignment: .leading, spacing: 0) {
          Text("更新日志").font(.headline).padding(.bottom, 12)
          ForEach(Array(Self.releases.enumerated()), id: \.element.id) { index, release in
            ReleaseView(
              release: release, isCurrent: release.version == Self.version,
              isFirst: index == 0, isLast: index == Self.releases.count - 1,
              isExpanded: release.version == Self.expandedVersion)
          }
          credits
        }
        .padding(.horizontal, 28)
        .padding(.bottom, 24)
        .frame(maxWidth: .infinity, alignment: .leading)
      }
    }
    .settingsScrollTarget()
    .environment(demo)
    .onChange(of: autoCheck) { demo.changed(.autoCheck) }
    .onChange(of: installOnQuit) { demo.changed(.installOnQuit) }
    .onChange(of: earlyAccess) { demo.changed(.earlyAccess) }
  }

  /// 环境信息（产品体检 P3「拷贝环境信息」；「反馈问题」和闪退后的「反馈」预填的也是它，同一个函数拼）：版本（构建号、
  /// Release / Dev）、芯片、系统、界面语言、开着的功能和添加了的插件（写 id，不跟界面语言变）。不带路径、用户名、密钥、服务地址
  /// （纯函数，配单测）
  static func environment(
    version: String = version, build: String = Self.build ?? "-",
    channel: String = Bundle.main.bundleIdentifier != Updater.bundleID
      ? "Dev" : isBeta ? "Beta" : "Release",
    system: OperatingSystemVersion = ProcessInfo.processInfo.operatingSystemVersion,
    chip: String = Self.chip,
    language: String = Bundle.main.preferredLocalizations.first ?? "zh-Hans",
    features: Set<Feature> = Feature.enabled
  ) -> String {
    let os = "macOS \(system.majorVersion).\(system.minorVersion).\(system.patchVersion)"
    func ids(plugins: Bool) -> String {
      let on = Feature.allCases.filter { features.contains($0) && $0.isPlugin == plugins }
      return on.isEmpty ? "-" : on.map(\.rawValue).joined(separator: ", ")
    }
    return [
      String(localized: "版本：Kitty Tools \(version)（\(build)，\(channel)）"),
      String(localized: "芯片：\(chip)"),
      String(localized: "系统：\(os)"),
      String(localized: "语言：\(language)"),
      String(localized: "功能：\(ids(plugins: false))"),
      String(localized: "插件：\(ids(plugins: true))"),
    ].joined(separator: "\n")
  }

  /// 反馈页的网址最长多少字（GitHub 新建问题的网址超过 8 KB 左右就不收；汉字编码后一个占 9 个字）
  static let maxURLLength = 6000

  /// 「反馈问题」（X14）：GitHub 新建问题的页面，标题「[macOS 版本] 」，正文是环境信息（environment）和两行要填的。
  /// 闪退后的「反馈」（P2）标题写上异常，正文另带闪退的那一版和崩溃线程的前几帧；网址太长时帧从后往前砍到 maxURLLength 以内。
  /// 只有这几样，不带剪贴板、原文、路径、日志（纯函数，配单测）
  static func feedbackURL(
    version: String = version, environment: String = Self.environment(),
    crash: CrashReport.Summary? = nil, diagnostics: Bool = false
  ) -> URL {
    var frames = crash?.frames ?? []
    while true {
      var components = URLComponents(string: "https://github.com/YyAdnBug/kitty-tools/issues/new")!
      components.queryItems = [
        URLQueryItem(name: "title", value: feedbackTitle(version: version, crash: crash)),
        URLQueryItem(
          name: "body",
          value: feedbackBody(
            environment: environment, crash: crash, frames: frames, diagnostics: diagnostics)),
      ]
      // 查询串里的「+」GitHub 当成空格（帧里的「符号 + 偏移」）
      components.percentEncodedQuery = components.percentEncodedQuery?
        .replacingOccurrences(of: "+", with: "%2B")
      let url = components.url!
      if frames.isEmpty || url.absoluteString.count <= maxURLLength { return url }
      frames.removeLast()
    }
  }

  /// 反馈的标题：「[macOS 0.10.6] 异常」
  static func feedbackTitle(version: String = version, crash: CrashReport.Summary?) -> String {
    "[macOS \(version)] \(crash?.exception ?? "")"
  }

  /// 反馈的正文：环境信息、闪退的异常和那一版、给出的那几帧、两行要填的
  static func feedbackBody(
    environment: String, crash: CrashReport.Summary?, frames: [String], diagnostics: Bool = false
  ) -> String {
    var body = environment + "\n\n"
    if let crash {
      body += String(localized: "闪退：\(crash.exception)，版本 \(crash.version)") + "\n"
      if !frames.isEmpty { body += "```\n" + frames.joined(separator: "\n") + "\n```\n" }
      if !diagnostics {
        body += String(localized: "完整的崩溃报告在访达里选中了，改成 .txt 就能拖进来") + "\n\n"
      }
    }
    // 诊断包（日志方案 D2）：「反馈问题」先导到桌面、在访达里选中了
    if diagnostics { body += String(localized: "诊断包已存到桌面（访达里选中了），拖进来就行") + "\n\n" }
    return body + String(localized: "遇到了什么：\n\n怎么能重现：\n")
  }

  /// 闪退后岛上「拷贝崩溃信息」写进剪贴板的那一段（第七轮体检 U5：更新走 GitCode 的多半打不开 GitHub）：反馈页预填的标题 +
  /// 正文，帧不砍（不进网址）
  static func crashText(environment: String = Self.environment(), crash: CrashReport.Summary)
    -> String
  {
    feedbackTitle(crash: crash) + "\n\n"
      + feedbackBody(environment: environment, crash: crash, frames: crash.frames)
  }

  /// 这份 App 跑在什么芯片上（Intel 上自己编的是 x86_64）
  static var chip: String {
    #if arch(x86_64)
      "Intel"
    #else
      "Apple silicon"
    #endif
  }

  /// 素材和参考产品的出处：更新日志下面几行小字，每行后面跟着打开随包那份许可全文的链接
  private var credits: some View {
    VStack(alignment: .leading, spacing: 4) {
      credit(Self.emojiCredit, license: "status-emoji-LICENSE")
      credit(Self.noteCredit, license: "notes-LICENSE")
      credit(Self.trackpadCredit, license: "trackpad-gestures-LICENSE")
      credit(Self.windowLayoutCredit, license: "rectangle-LICENSE")
      credit(Self.keepAwakeCredit)
      credit(Self.scrollCredit)
      credit(Self.menuBarCredit)
    }
    .font(.caption)
    .padding(.top, 4)
  }

  /// license：随包的许可全文（Resources/ 里的文件名，不带 .txt）；只借思路的没有
  private func credit(_ text: LocalizedStringResource, license: String? = nil) -> some View {
    HStack(spacing: 6) {
      Text(text).foregroundStyle(.tertiary)
      if let license, let url = Bundle.main.url(forResource: license, withExtension: "txt") {
        Button("许可全文") { NSWorkspace.shared.open(url) }
          .buttonStyle(.plain).foregroundStyle(Style.brandInk).pointerStyle(.link)
      }
    }
  }

  static let emojiCredit: LocalizedStringResource = "状态屏的动画表情来自 Microsoft Fluent Emoji（MIT 许可）"
  static let noteCredit: LocalizedStringResource = "便签的交互参考了 Noty（MIT 许可）"
  static let trackpadCredit: LocalizedStringResource = "触控板手势的识别改写自 Trackpad Edges（MIT 许可）"
  static let windowLayoutCredit: LocalizedStringResource = "窗口布局的位置算法改写自 Rectangle（MIT 许可）"
  static let keepAwakeCredit: LocalizedStringResource = "保持唤醒的自动停参考了 KeepingYouAwake（MIT 许可，只借思路）"
  static let scrollCredit: LocalizedStringResource = "平滑滚动的部分做法参考了 Mos（CC BY-NC 4.0，只借思路）"
  static let menuBarCredit: LocalizedStringResource = "菜单栏收纳的部分做法参考了 Ice、Thaw（GPL-3.0，只借思路）"

  /// 版本胶囊下面的更新状态。强调色只给「现在该操作的」：有新版本时的「更新并重新打开」；其余是文字链接
  private func updateRow(_ updater: Updater) -> some View {
    VStack(spacing: 8) {
      HStack(spacing: 8) {
        switch updater.state {
        case .idle:
          link("检查更新") { await updater.check(.page) }
        case .checking:
          ProgressView().controlSize(.small)
          Text("正在检查更新…").foregroundStyle(.secondary)
        case .upToDate:
          Label("已是最新版本", systemImage: "checkmark.circle.fill").foregroundStyle(.secondary)
          link("再查一次") { await updater.check(.page) }
        case .available(let release) where release.name == updater.skipped:
          // 跳过了这一版（X11）：别处都不提了，这里写着、能取消跳过
          Text("已跳过新版本 \(release.name)").foregroundStyle(.secondary)
          link("取消跳过") { updater.unskip() }
          link("更新内容") { NSWorkspace.shared.open(release.page) }
        case .available(let release):
          if updater.ready == release {
            Text("新版本 \(release.name) 已下载好")
          } else {
            Text("有新版本 \(release.name)")
          }
          if updater.obstacle != nil {
            // 这份 App 原地换不了（E10）：只给发布页，原因写在下面一行
            // 主按钮不让压窄（fixedSize）：屏外量出来的理想宽度差一点，原来会被截成「到发布页…」「Update and Relaun…」
            Button("到发布页下载") { updater.openPage(release) }
              .buttonStyle(BrandButtonStyle())
              .fixedSize()
          } else {
            Button("更新并重新打开") { Task { await updater.install(.page) } }
              .buttonStyle(BrandButtonStyle())
              .fixedSize()
              .disabled(updater.blocker != nil)
            if let blocker = updater.blocker {
              Text(blocker).foregroundStyle(.secondary)
            } else {
              link("更新内容") { NSWorkspace.shared.open(release.page) }
            }
          }
          link("跳过这个版本") { updater.skip() }
        case .installing(let release):
          // 下载有进度就是一条真的进度条（服务器没给大小、还没开始时是来回走的那种），后面一句话带百分比
          ProgressView(value: updater.progress)
            .progressViewStyle(.linear)
            .tint(Style.brand)
            .frame(width: 140)
            .accessibilityLabel("更新进度")
          Text(Updater.installingLine(release.name, progress: updater.progress))
            .monospacedDigit()
            .foregroundStyle(.secondary)
          // 下载中能取消（E23，回到「有新版本」）；下完在装的那一两秒不能停
          if updater.isDownloading { link("取消") { updater.cancelDownload() } }
        case .installed(let release):
          Label(
            "新版本 \(release.name) 已装好，\(Updater.installedDetail)",
            systemImage: "checkmark.circle.fill"
          )
          .foregroundStyle(.secondary)
          link("现在重新打开") { NSApp.terminate(nil) }
        case .failed(let message):
          // 话长（限流、到发布页下载那半句）就折行写全（E10），悬停也看得到；两边留出页边（只给这一种，别的状态那一行不挤）
          HStack(spacing: 8) {
            Text(message).foregroundStyle(Color(nsColor: .systemRed))
              .multilineTextAlignment(.center)
              .fixedSize(horizontal: false, vertical: true)
              .help(message)
            link("重试") { await updater.check(.page) }
          }
          .padding(.horizontal, 28)
        }
      }
      .font(.callout)
      // 定高：有按钮和只有文字的状态一样高，切换时下面的内容不跳（检查失败的话长时折行、撑高）
      .frame(minHeight: 24)
      .animation(Style.Motion.settle.animation(), value: updater.state)
      // 这一版改了什么（第七轮体检 N4：清单里摘要的第一句，Updater.notes）：最多两行，全文点「更新内容」看
      if case .available(let release) = updater.state, release.name != updater.skipped,
        let notes = release.notes
      {
        Text(notes)
          .font(.callout)
          .foregroundStyle(.secondary)
          .multilineTextAlignment(.center)
          .lineLimit(2)
          .fixedSize(horizontal: false, vertical: true)
          .padding(.horizontal, 28)
          .help(notes)
      }
      // 有新版本却换不了 / 上一次没装上（E10）：原因写全，多行
      if case .available(let release) = updater.state, release.name != updater.skipped,
        let note = updater.obstacle?.reason ?? updater.failure?.message
      {
        Text(note)
          .font(.callout)
          .foregroundStyle(
            updater.obstacle == nil
              ? AnyShapeStyle(Color(nsColor: .systemRed)) : AnyShapeStyle(.secondary)
          )
          .multilineTextAlignment(.center)
          .fixedSize(horizontal: false, vertical: true)
          .padding(.horizontal, 28)
      }
      // 两行竖排（英文并排一行放不下）
      VStack(alignment: .leading, spacing: 6) {
        Toggle("自动检查更新", isOn: $autoCheck)
          .demoHover(AboutDemoScene.autoCheck)
          .settingsAnchor(.aboutAutoCheck)
        // X11：查到新版本就在后台下好，退出时装上（下次打开就是新版）
        Toggle("在后台下载新版本，退出时安装", isOn: $installOnQuit)
          .onChange(of: installOnQuit) { updater.installOnQuitChanged() }
          .demoHover(AboutDemoScene.installOnQuit)
          .settingsAnchor(.aboutInstallOnQuit)
        // 测试版频道（Updater 文件头）。拨了之后的收起、重查在 Updater.defaultsChanged（同步、导入改的也走那里）
        Toggle(isOn: $earlyAccess) {
          Text("抢先体验")
          // 勾选框不在表单里，副标题自己画成表单里那样（11 pt，比标题淡一档）
          Text("先收到测试版，一天可能有好几版").font(.system(size: 11)).foregroundStyle(.tertiary)
        }
        .demoHover(AboutDemoScene.earlyAccess)
        .settingsAnchor(.aboutEarlyAccess)
      }
      .toggleStyle(.checkbox)
      .font(.callout)
      .foregroundStyle(.secondary)
      AboutDemo()
        .frame(maxWidth: 540)
        .padding(.horizontal, 28)
        .padding(.top, 4)
    }
  }

  private func link(_ title: LocalizedStringResource, _ action: @escaping () async -> Void)
    -> some View
  {
    Button(title) { Task { await action() } }
      .buttonStyle(.plain).foregroundStyle(Style.brandInk).pointerStyle(.link)
  }
}

/// 品牌大图标（关于页、欢迎引导）：点一下摇一摇（KeyframeAnimator），悬停时跟着指针 3D 倾斜（最多 6°）；减弱动态效果时都不做。
/// 读屏是一张图片
struct BrandIcon: View {
  let size: CGFloat
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @State private var taps = 0
  /// 指针在图标上的位置，−1…1（中心为 0）
  @State private var tilt = CGSize.zero

  var body: some View {
    Button {
      if !reduceMotion { taps += 1 }
    } label: {
      Image(nsImage: NSApp.applicationIconImage)
        .resizable()
        .interpolation(.high)
        .frame(width: size, height: size)
    }
    .buttonStyle(.plain)
    .rotation3DEffect(.degrees(tilt.width * 6), axis: (x: 0, y: 1, z: 0), perspective: 0.5)
    .rotation3DEffect(.degrees(-tilt.height * 6), axis: (x: 1, y: 0, z: 0), perspective: 0.5)
    .keyframeAnimator(initialValue: 0.0, trigger: taps) { content, angle in
      content.rotationEffect(.degrees(angle), anchor: .bottom)
    } keyframes: { _ in
      KeyframeTrack {
        SpringKeyframe(-9, duration: 0.1)
        SpringKeyframe(8, duration: 0.12)
        SpringKeyframe(-5, duration: 0.12)
        SpringKeyframe(2, duration: 0.1)
        SpringKeyframe(0, duration: 0.16)
      }
    }
    .onContinuousHover { phase in
      guard !reduceMotion else { return }
      switch phase {
      case .active(let point):
        withAnimation(Style.Curve.follow) {
          tilt = CGSize(width: point.x / size * 2 - 1, height: point.y / size * 2 - 1)
        }
      case .ended:
        withAnimation(Style.Motion.settle.animation()) { tilt = .zero }
      }
    }
    .accessibilityLabel("Kitty Tools 图标")
    // 点一下只是摇一摇：读屏当图片读，不当按钮（第五轮体检 A4③）
    .accessibilityRemoveTraits(.isButton)
    .accessibilityAddTraits(.isImage)
  }
}

/// 时间线上的一个版本：左边竖线 + 圆点（当前版本是品牌粉），右边一行标题（版本号、日期、展开三角，整行能点）。
/// 展开时下面是摘要和逐条改动；折叠时摘要截成一行夹在版本号和日期中间，条目不排
private struct ReleaseView: View {
  let release: AboutTab.Release
  let isCurrent: Bool
  let isFirst: Bool
  let isLast: Bool
  @State private var isExpanded: Bool

  init(
    release: AboutTab.Release, isCurrent: Bool, isFirst: Bool, isLast: Bool, isExpanded: Bool
  ) {
    self.release = release
    self.isCurrent = isCurrent
    self.isFirst = isFirst
    self.isLast = isLast
    _isExpanded = State(initialValue: isExpanded)
  }

  var body: some View {
    HStack(alignment: .top, spacing: 14) {
      VStack(spacing: 0) {
        // 圆点上面这 5 pt 接着上一版的竖线（第一版不画）：折叠成一行时线不断开
        Rectangle().fill(Style.hairline).frame(width: 1, height: 5).opacity(isFirst ? 0 : 1)
        Circle()
          .fill(isCurrent ? Style.brand : Color.secondary.opacity(0.4))
          .frame(width: 10, height: 10)
        if !isLast { Rectangle().fill(Style.hairline).frame(width: 1) }
      }
      .frame(width: 10)
      VStack(alignment: .leading, spacing: 8) {
        header
        if isExpanded {
          VStack(alignment: .leading, spacing: 8) {
            Text(release.localizedSummary).foregroundStyle(.secondary)
            ForEach(release.changes, id: \.self) { change in
              ChangeRow(type: change.type, scope: change.localizedScope, text: change.localizedText)
            }
          }
          .textSelection(.enabled)
          .transition(.opacity)
        }
      }
      .padding(.bottom, isExpanded ? 22 : 12)
    }
  }

  private var header: some View {
    Button {
      withAnimation(Style.Motion.settle.animation()) { isExpanded.toggle() }
    } label: {
      HStack(alignment: .firstTextBaseline, spacing: 8) {
        Text(release.version).font(.system(.headline, design: .rounded)).fixedSize()
        if isCurrent {
          Text("当前版本")
            .font(.caption.weight(.medium))
            .padding(.horizontal, 6)
            .padding(.vertical, 1)
            .background(Style.brand.opacity(0.12), in: .capsule)
            .foregroundStyle(Style.brandInk)
            .fixedSize()
        }
        if isExpanded {
          Spacer(minLength: 8)
        } else {
          Text(release.localizedSummary)
            .foregroundStyle(.secondary)
            .lineLimit(1)
            .truncationMode(.tail)
            .frame(maxWidth: .infinity, alignment: .leading)
        }
        Text(release.date).font(.caption).monospacedDigit().foregroundStyle(.secondary)
          .fixedSize()
        Image(systemName: "chevron.right")
          .font(.system(size: 11, weight: .semibold))
          .foregroundStyle(.secondary)
          .rotationEffect(.degrees(isExpanded ? 90 : 0))
          .frame(width: 12)
      }
      .contentShape(.rect)
    }
    .buttonStyle(.plain)
    .accessibilityValue(isExpanded ? "已展开" : "已折叠")
  }
}

/// 更新日志的一条改动：左边种类的小标签（颜色按种类），右边「范围　一句话」
private struct ChangeRow: View {
  let type: String
  let scope: String
  let text: String

  var body: some View {
    HStack(alignment: .firstTextBaseline, spacing: 8) {
      Text(Self.label(type))
        .font(.system(size: 10, weight: .semibold))
        .foregroundStyle(Self.color(type))
        .padding(.horizontal, 5)
        .padding(.vertical, 1)
        .background(Self.color(type).opacity(0.12), in: .rect(cornerRadius: Style.Radius.mini))
      Text("\(Text(scope).fontWeight(.medium))　\(text)")
        .fixedSize(horizontal: false, vertical: true)
    }
  }

  private static func label(_ type: String) -> String {
    switch type {
    case "feat": String(localized: "新增", comment: "更新日志一条改动的种类：新功能")
    case "fix": String(localized: "修复", comment: "更新日志一条改动的种类：修了问题")
    case "perf": String(localized: "性能", comment: "更新日志一条改动的种类：更快、更省")
    case "ui": String(localized: "界面", comment: "更新日志一条改动的种类：界面、样子")
    default: type
    }
  }

  /// 新增绿、修复橙、性能紫、界面蓝
  private static func color(_ type: String) -> Color {
    switch type {
    case "feat": Color(nsColor: .systemGreen)
    case "fix": Color(nsColor: .systemOrange)
    case "perf": Color(nsColor: .systemPurple)
    default: Color(nsColor: .systemBlue)
    }
  }
}
