// 设置 › 截图（2026-11-18 设置改版 S4；2026-12-16 拍板 3 重排成四组 + 两个子页 + 三组的「高级…」）。外面：
// ① 快捷键、截完图放哪（页头预览底下；选了晾衣绳时下面一行「叫出晾衣绳」）；② 拷贝与保存：截图拷贝为图像还是文件（2026-11-06）、
// 识字是拷贝全部还是在图上选字（2026-12-16）、⌘S 快速保存的位置（SaveDirectoryRow，录制页「保存到」同一行）、快门声（可试听）；
// ③「框选与截取 ›」「截图历史 ›」；④ 按键一行（速查表、「截图里的快捷键…」跳快捷键页）。
// 「框选与截取」子页：框选时（放大镜、工具栏靠哪边、悬停时识别 + 没授权时的辅助功能一行、保持屏幕原色、操作提示）、
// 截下来的图（圆角、窗口阴影、鼠标指针、隐藏桌面图标）。「截图历史」子页：开关、保留多久、最多占用、打开历史、现在清空
// （改短保留期 / 改小占用会删掉东西时先问，第四轮体检 E24）。「高级…」：存出去的文件（JPG、Retina 1 倍）、计时（延时截图倒数、
// 叫出晾衣绳前停多久）、识字与钉图（换行接起来 + 实时对照、钉图上的字可选、空闲时释放识字模型）。录屏、录音的设置在「录制」页。
// 页头画在自己的 NavigationStack 里，推进子页时一起换掉。
// 「上传」子页（2026-12-19，ShotUpload）：传到哪（S3 兼容存储 / WebDAV，「设置…」开表单 ShotUploadForm）、截完自动上传、
// 链接拷贝成；行尾写传到哪。
// 「设置的演示」第 4 批（2026-12-17，ScreenshotDemos.swift）：外面和两个子页停在哪一行页头舞台演哪一段，识字、窗口阴影是缩略图，
// 圆角滑块旁一张跟着变的小图，「高级…」的六行在行尾 ⓘ 里演。

import AppKit
import SwiftUI

struct ScreenshotTab: View {
  /// 截图历史（2026-10-26 拍板 B3：开关、保留多久、占多少、现在清空都在这里）
  let shots: ShotHistory?
  /// 打开历史窗口（AppDelegate 给）
  var openHistory: () -> Void = {}
  /// 截图自检直接画「高级…」表单（sheet 画不进屏外截图）
  var drawsAdvanced = false
  @AppStorage(Prefs.ocrJoinLines) private var joinLines = false
  @AppStorage(Prefs.ocrReleaseWhenIdle) private var releaseOCRWhenIdle = true
  @AppStorage(Prefs.screenshotShutterSound) private var shutterSound = true
  @AppStorage(Prefs.screenshotCursor) private var cursor = false
  @AppStorage(Prefs.captureHideDesktopIcons) private var hidesDesktopIcons = false
  @AppStorage(Prefs.screenshotPlacement) private var placement = Prefs.ShotPlacement.corner
    .rawValue
  @AppStorage(Prefs.screenshotToolbarAlign) private var toolbarAlign = "right"
  @AppStorage(Prefs.screenshotCopyAs) private var copyAs = "image"
  @AppStorage(Prefs.screenshotSavesJPEG) private var savesJPEG = false
  @AppStorage(Prefs.screenshotSavesOneX) private var savesOneX = false
  @AppStorage(Prefs.screenshotKeepsColors) private var keepsColors = false
  @AppStorage(Prefs.screenshotShowsHint) private var showsHint = true
  @AppStorage(Prefs.pinSelectsText) private var pinSelectsText = true
  @AppStorage(Prefs.screenshotPicksText) private var picksText = false
  @AppStorage(Prefs.screenshotLoupe) private var loupe = Prefs.Loupe.full.rawValue
  @AppStorage(Prefs.screenshotFindsElements) private var findsElements = false
  @AppStorage(Prefs.screenshotFindsWebElements) private var findsWebElements = false
  @AppStorage(Prefs.screenshotWindowShadow) private var windowShadow = true
  @AppStorage(Prefs.screenshotCornerRadius) private var cornerRadius = Prefs
    .screenshotCornerRadiusDefault
  @AppStorage(Prefs.screenshotDelay) private var delay = 5
  @AppStorage(Prefs.clotheslineReveal) private var reveal = Prefs.ClotheslineReveal.left.rawValue
  @AppStorage(Prefs.clotheslineRevealDelay) private var revealDelay = 0.3
  /// 认元素要辅助功能授权（拍板 D2：没授权只在这里说，不弹框）；从系统设置授权回来、设置窗重新当 key 时刷新
  @State private var trusted = Permissions.isAccessibilityTrusted
  /// 「截图拷贝为」「框选时保持屏幕原色」那两行的「新」（0.7.3，WhatsNew）
  @Environment(SettingsNavigation.self) private var navigation
  @AppStorage(Prefs.shotHistory) private var keepsHistory = true
  @AppStorage(Prefs.shotHistoryDays) private var historyDays = 30
  @AppStorage(Prefs.shotHistoryMegabytes) private var historyMegabytes = 2 * 1024
  @State private var confirmClear = false
  /// 改短保留期 / 改小占用会删掉历史：先问，确认了才改（第四轮体检 E24，同剪贴板的 E4）
  @State private var limitChange: HistoryLimit?
  /// 确认框收起后让两个选项重建一次：取消时值没改，弹出菜单却可能停在点的那一项上
  @State private var limitPickers = 0
  /// 悬停预览：「截完图放哪」那一组顶上的舞台演停着的那一行（设置改版 S10）
  @State private var previewFocus = PreviewFocus()
  /// 上传（2026-12-19）：传到哪、两种的配置（JSON）、截完自动上传是这台电脑自己的（没注册默认值，初值照 ShotUpload 的默认）
  @AppStorage(Prefs.shotUploadService) private var uploadService = ShotUpload.Service.s3.rawValue
  @AppStorage(Prefs.shotUploadS3) private var uploadS3: Data?
  @AppStorage(Prefs.shotUploadWebDAV) private var uploadDAV: Data?
  @AppStorage(Prefs.shotUploadAuto) private var uploadAuto = false
  @AppStorage(Prefs.shotUploadFormat) private var uploadFormat = ShotUpload.LinkFormat.url.rawValue
  /// 「设置…」的表单开着
  @State private var editingUpload = false

  var body: some View {
    NavigationStack(path: Bindable(navigation).path) {
      VStack(spacing: 0) {
        PageHeader(page: .screenshot)
        // 实时预览钉在页头下面、表单在它下面滚（2026-12-09 设置焕新 A2；刘海岛页早就这样）：平时画照现在的设置截完是什么样，
        // 停在有演示的行上演那一段；功能关着时退灰
        PreviewStage(still: .placement).pinned().gatedPreview(by: .screenshot)
        form
      }
      // 舞台和表单都要拿到它：只挂在表单上时钉在外面的舞台不知道停在哪一行，从来不演（2026-12-09 手测反馈）
      .environment(previewFocus)
      .navigationTitle(SettingsPage.screenshot.title)
      .navigationDestination(for: String.self) { route in
        Group {
          switch SettingsSubpage(route: route) {
          case .screenshotHistory?: historyPage
          case .screenshotCapture?: capturePage
          case .screenshotUpload?: uploadPage
          default: EmptyView()
          }
        }
      }
      .advancedSheet(.screenshot, inline: drawsAdvanced) {
        advanced
      }
    }
    // 从系统设置授权回来（只认设置窗自己，同通用页）；「高级…」表单开着时当 key 的是表单、设置窗收不到，再认 App 回到前台
    .onSettingsBecameKey { trusted = Permissions.isAccessibilityTrusted }
    .onReceive(NotificationCenter.default.publisher(for: NSApplication.didBecomeActiveNotification))
    {
      _ in trusted = Permissions.isAccessibilityTrusted
    }
    .confirmationDialog("清空截图历史？", isPresented: $confirmClear) {
      Button("清空", role: .destructive) { shots?.clear() }
    } message: {
      Text("\(shots?.items.count ?? 0) 条历史连同留着的原图一起删掉，不能撤销；已经存到文件夹里的文件不动。")
    }
    .confirmationDialog(
      limitChange.map(Self.title) ?? "", isPresented: confirmsLimit, titleVisibility: .visible,
      presenting: limitChange
    ) { change in
      Button("删除", role: .destructive) { apply(change) }
      Button("取消", role: .cancel) {}
    } message: { change in
      Text("会删掉 \(change.count) 条截图历史，连同留着的原图；已经存到文件夹里的文件不动。")
    }
  }

  /// 外面（2026-12-16 拍板 3，四组）：快捷键和截完图放哪（紧挨页头预览）｜拷贝与保存（截图拷贝为、识字、快速保存到、快门声）｜
  /// 「框选与截取 ›」「截图历史 ›」｜按键（速查表和改键一行）、高级…
  private var form: some View {
    // 关着时（Feature）变灰；存到哪个文件夹录制也在用，照常能改
    Form {
      Section {
        // 改这一族的快捷键：跳到快捷键页那一节（产品体检 B5）；关着时快捷键页没有这一节
        HotKeysLink(feature: .screenshot).gated(by: .screenshot)
        // 页头预览画的就是截完放哪：放在它底下，换的时候看得见（2026-12-10 手测反馈：原来在第四组，默认大小的窗口里要滚下去）
        Group {
          ThumbnailRow(
            title: "截完图放哪", caption: Self.placementSubtitle(placement),
            info:
              "角落的缩略图可以拖出、钉图、存储。晾衣绳：鼠标停在菜单栏上它就滑下来（停在哪一段在下一行选），单击拷贝、双击改标注、拖出去发一份，点右上角的叉取下；取下不删历史。",
            options: Prefs.ShotPlacement.allCases, name: \.title,
            selection: Binding(
              get: { Prefs.ShotPlacement(rawValue: placement) ?? .corner },
              set: { placement = $0.rawValue })
          ) {
            ShotPlacementThumbnail(placement: $0)
          }
          .previews(.placement)
          .settingsAnchor(.screenshotPlacement)
          // 晾衣绳挂的是截图历史里的那几条：历史关着时说一声，旁边一个文字按钮推进去打开（设置改版起历史在子页里）
          if placement == Prefs.ShotPlacement.clothesline.rawValue, !keepsHistory {
            HStack(spacing: 8) {
              Text("晾衣绳挂的是截图历史，先打开截图历史")
                .font(.system(size: 11))
                .foregroundStyle(Color(nsColor: .systemOrange))
              Spacer(minLength: 0)
              Button("去打开") { navigation.open(.screenshotHistory) }
                .buttonStyle(.plain)
                .foregroundStyle(Style.brandInk)
                .pointerStyle(.link)
                .font(.system(size: 11))
            }
          }
          // 怎么叫出晾衣绳（2026-12-14 拍板 D1：用户嫌整条菜单栏都是触发器；12-17 正中换成刘海左边 / 右边）：只在选了晾衣绳时露出来，搜到时落到上一行
          if placement == Prefs.ShotPlacement.clothesline.rawValue {
            SettingRow(
              title: "叫出晾衣绳", subtitle: Self.revealSubtitle(reveal),
              info:
                "指针在那一段上停住一会儿，绳子就从菜单栏后面滑下来；停多久在「高级…」里改。在菜单栏里点了菜单或图标、菜单开着时不出来，刘海和两边的活动归刘海岛。也能在快捷键页设一个快捷键，或者从主界面叫出来。"
            ) {
              // 认不得的（0.11.0 的「正中」）按默认的左半边显示，不让选单空着
              Picker(
                "叫出晾衣绳",
                selection: Binding(
                  get: { Prefs.ClotheslineReveal(rawValue: reveal) ?? .left },
                  set: { reveal = $0.rawValue })
              ) {
                ForEach(Prefs.ClotheslineReveal.allCases, id: \.self) { Text($0.title).tag($0) }
              }
            }
            .previews(.screenshot(.clotheslineReveal))
            .settingsAnchor(.screenshotClotheslineReveal)
          }
        }
        .gated(by: .screenshot)
      }
      Section {
        SettingRow(
          title: "截图拷贝为", subtitle: copyAsSubtitle,
          info: "选 PNG 文件时，剪贴板里是一个图片文件，和拷贝一个文件一样：只认文件的跨电脑剪贴板工具也传得过去；只收图像的程序粘不进去。",
          isNew: WhatsNew.marks(section: "截图拷贝为", of: .screenshot, in: navigation.fresh)
        ) {
          Picker("截图拷贝为", selection: $copyAs) {
            Text("图像").tag("image")
            // 拷成的文件跟「存成 JPG」（产品体检 C6）
            (savesJPEG ? Text("JPG 文件") : Text("PNG 文件")).tag("file")
          }
          .accentSegmented()
        }
        // 拨过这一行，「新」就算看过了（光点进这一页不算；WhatsNew）
        .onChange(of: copyAs) { WhatsNew.touch(section: "截图拷贝为", of: .screenshot) }
        .previews(.screenshot(.copyAs))
        .settingsAnchor(.screenshotCopyAs)
        .gated(by: .screenshot)
        // 两种结果做成两项的选单（mac-native §1「让已有的功能找得到」②）；工具栏识字按钮旁的 ▾ 是同一个偏好（2026-12-16）
        // 两张缩略图（「设置的演示」第 4 批）：整段都选上 / 只选中一句
        ThumbnailRow(
          title: "识字", caption: Self.picksTextCaption(picksText),
          info:
            "拷贝全部文字：认出来就整段拷走，有二维码时拷它的内容。在图上选字：把认出的字标在截图上，拖动挑要的几句，⌘C 或 ↩ 拷贝；没选就拷全部。识字按钮右边的 ▾ 里也能切换。",
          options: [false, true],
          name: { $0 ? String(localized: "在图上选字") : String(localized: "拷贝全部文字") },
          selection: $picksText
        ) { PicksTextThumbnail(picks: $0) }
        .settingsAnchor(.screenshotPicksText)
        .gated(by: .screenshot)
        SaveDirectoryRow(
          title: "快速保存到", subtitle: "录屏、录音也存这里",
          info: "按 ⌘S 或工具栏的「存储」存到这里，文件名是「截图 日期 时间.png」，重名自动加序号。没选过时跟随系统截屏的存储位置。"
        )
        .previews(.screenshot(.saveFolder))
        .settingsAnchor(.screenshotSaveFolder)
        SettingRow(
          title: "截图时播放快门声",
          info: "拷贝、存储、钉图时响；还要 系统设置 › 声音 里的「播放用户界面音效」开着。截图翻译、识字不出声。"
        ) {
          // 试听真的放快门声（关着时不能点；同系统设置 › 声音里那一行）
          DemoAuditionButton(enabled: shutterSound, help: "试听快门声") { FlyCard.playShutter() }
          Toggle("截图时播放快门声", isOn: $shutterSound)
            .toggleStyle(.accentSwitch)
        }
        .previews(.screenshot(.shutter))
        .settingsAnchor(.screenshotShutter)
        .gated(by: .screenshot)
      } header: {
        Text("拷贝与保存")
      }
      Section {
        SettingsPushRow(
          subpage: .screenshotCapture,
          isNew: SettingsItem.subpageIsNew(.screenshotCapture, fresh: navigation.fresh),
          value: Self.captureValue(radius: cornerRadius, toolbar: toolbarAlign)
        ) {
          navigation.path = [SettingsSubpage.screenshotCapture.route]
        }
        .gated(by: .screenshot)
        // 截图历史管的是已有的数据（保留多久、清空）：功能关着也能改（同剪贴板的保留天数）
        SettingsPushRow(
          subpage: .screenshotHistory,
          isNew: SettingsItem.subpageIsNew(.screenshotHistory, fresh: navigation.fresh),
          value: Self.historyValue(
            keeps: keepsHistory, days: historyDays, megabytes: historyMegabytes)
        ) {
          navigation.path = [SettingsSubpage.screenshotHistory.route]
        }
        SettingsPushRow(
          subpage: .screenshotUpload,
          isNew: SettingsItem.subpageIsNew(.screenshotUpload, fresh: navigation.fresh),
          value: Self.uploadValue(destination: uploadDestination, auto: uploadAuto)
        ) {
          navigation.path = [SettingsSubpage.screenshotUpload.route]
        }
        .gated(by: .screenshot)
      }
      Section {
        // 速查表和改键是同一件事，一行两个按钮（拍板 3）；截图时的快捷键在快捷键页改（2026-11-06 拍板 A3）
        LabeledContent {
          HStack(spacing: 12) {
            Button("截图里的快捷键…") { navigation.page = .hotkeys }
              .buttonStyle(.plain)
              .foregroundStyle(Style.brandInk)
              .pointerStyle(.link)
              .settingsAnchor(.screenshotEditKeys)
            ShortcutsButton()
          }
        } label: {
          Text("框选、标注、长截图和录屏的按键")
          Text("拖动框选，数字键换标注工具，↩ 拷贝")
        }
        // 舞台演拖动框选 → 按方框的键 → ↩ 拷贝；键照「截图里的快捷键…」改过的写（两个按钮同一段）
        .previews(.screenshot(.keys))
        .settingsAnchor(.screenshotKeys)
      }
      .gated(by: .screenshot)
      Section {
      } footer: {
        AdvancedButton(page: .screenshot)
      }
    }
    .formStyle(.grouped)
    .settingsScrollTarget()
  }

  /// 「框选与截取 ›」行尾：圆角和工具栏靠哪边（拍板 3；别写成三元式，抽字会漏）
  static func captureValue(radius: Double, toolbar: String) -> LocalizedStringResource {
    let side =
      toolbar == "center" ? String(localized: "工具栏居中") : String(localized: "工具栏靠右")
    if radius > 0 { return "圆角 \(Int(radius)) 点 · \(side)" }
    return "直角 · \(side)"
  }

  /// 设置 › 截图 › 框选与截取（拍板 3，原来在「高级…」和外面）：框的时候看到什么、截下来的图长什么样
  private var capturePage: some View {
    // 页头下面钉一块舞台（「设置的演示」第 4 批）：停在哪一行演哪一段，没停着时演悬停时识别
    SubpageForm(
      subpage: .screenshotCapture,
      status: Self.captureValue(radius: cornerRadius, toolbar: toolbarAlign),
      preview: .screenshot(.elements)
    ) {
      Section {
        ThumbnailRow(
          title: "框选时的放大镜", caption: Self.loupeCaption(Prefs.Loupe(rawValue: loupe) ?? .full),
          info: "不显示色值时 C 不取色，标注里的吸管照常能取。",
          options: Prefs.Loupe.allCases, name: \.title,
          selection: Binding(
            get: { Prefs.Loupe(rawValue: loupe) ?? .full }, set: { loupe = $0.rawValue })
        ) { LoupeThumbnail(loupe: $0) }
        .settingsAnchor(.screenshotLoupe)
        ThumbnailRow(
          title: "工具栏位置",
          caption: toolbarAlign == "center" ? "在选区正下方" : "贴着选区右边，松手处就是 ✓",
          info: "放不下时在上方。靠右时从左上往右下拖完，✓ 就在鼠标旁边；录屏的录制条也这样摆。",
          options: ["right", "center"],
          name: { $0 == "center" ? String(localized: "居中") : String(localized: "靠右") },
          selection: $toolbarAlign
        ) { ToolbarAlignThumbnail(align: $0) }
        .settingsAnchor(.screenshotToolbar)
        SettingRow(
          title: "悬停时识别", subtitle: "停在侧栏、按钮上就框出那一块",
          info:
            "单击截下；滚轮往上换大一块、往下换小一块，Tab 只认整扇窗口；游戏这类自己画界面的认不出来。选「连网页里的也认」时，第一次停到浏览器或用网页技术做的 App 上会请它打开辅助功能（只有位置和名字的那一档），一直开到它退出，可能让它稍慢一点。",
          isNew: WhatsNew.marks(section: "悬停时识别", of: .screenshot, in: navigation.fresh)
        ) {
          Picker("悬停时识别", selection: elementDetection) {
            ForEach(ElementDetection.allCases, id: \.self) { Text(plain: $0.title).tag($0) }
          }
        }
        // 拨过这一行，「新」就算看过了（0.10.0 的「也认网页里的元素」并进了这一行）
        .onChange(of: ElementDetection(finds: findsElements, web: findsWebElements)) {
          WhatsNew.touch(section: "悬停时识别", of: .screenshot)
        }
        .previews(.screenshot(.elements))
        .settingsAnchor(.screenshotElements)
        if findsElements, !trusted {
          PermissionRow(
            title: "辅助功能", detail: "识别窗口里的元素要它；没授权时只认窗口",
            symbol: "hand.raised.fill", color: Style.Family.command, granted: trusted
          ) { Permissions.grant(.accessibility) }
        }
        SettingRow(
          title: "框选时保持屏幕原色", subtitle: "不压暗、不染色，取色时打开",
          info: "悬停的窗口只描边、不染色，放大镜正中的像素也不染色。",
          isNew: WhatsNew.marks(section: "框选时保持屏幕原色", of: .screenshot, in: navigation.fresh)
        ) {
          Toggle("框选时保持屏幕原色", isOn: $keepsColors)
            .toggleStyle(.accentSwitch)
        }
        // 拨过这一行，「新」就算看过了（光点进这一页不算；WhatsNew）
        .onChange(of: keepsColors) { WhatsNew.touch(section: "框选时保持屏幕原色", of: .screenshot) }
        .previews(.screenshot(.keepsColors))
        .settingsAnchor(.screenshotKeepsColors)
        SettingRow(
          title: "框选时显示操作提示",
          info: "拖动框选、单击选中、双击直接拷贝这些，3 秒后自己淡出。"
        ) {
          Toggle("框选时显示操作提示", isOn: $showsHint)
            .toggleStyle(.accentSwitch)
        }
        .previews(.screenshot(.hint))
        .settingsAnchor(.screenshotHint)
      } header: {
        Text("框选时")
      }
      .gated(by: .screenshot)
      Section {
        SettingRow(
          title: "截图圆角", subtitle: Self.cornerSubtitle(windowShadow: windowShadow),
          info:
            "拖到最左是直角。截出来的图四角透明（PNG），粘进不认透明的程序时四角可能是黑的或白的。单击整扇窗口截下、开着「窗口截图带阴影」时按窗口自己的圆角；录屏、长截图是直角。",
          isNew: WhatsNew.marks(section: "截图圆角", of: .screenshot, in: navigation.fresh)
        ) {
          HStack(spacing: 8) {
            // 跟着滑块变圆的小图（「设置的演示」第 4 批）
            CornerRadiusThumbnail(radius: cornerRadius)
            Slider(value: $cornerRadius, in: Prefs.screenshotCornerRadii, step: 2) {
              Text("截图圆角")
            }
            .tint(Style.brand)  // 根视图的 .accentColor 管不到滑块（同译文字号）
            .frame(width: 140)
            Text(cornerRadius > 0 ? "\(Int(cornerRadius)) 点" : "直角")
              .monospacedDigit()
              .foregroundStyle(.secondary)
              .lineLimit(1)
              // 英文「Square」40 宽放不下、折成两行（2026-12-10）；48 放得下「Square」「24 pt」「24 点」
              .frame(width: 48, alignment: .trailing)
          }
        }
        // 拖过这一行，「新」就算看过了（0.10.2，WhatsNew）
        .onChange(of: cornerRadius) { WhatsNew.touch(section: "截图圆角", of: .screenshot) }
        .settingsAnchor(.screenshotCorners)
        // 两张缩略图（「设置的演示」第 4 批）：带透明边和阴影 / 照截图圆角直接裁下
        ThumbnailRow(
          title: "窗口截图带阴影", caption: Self.shadowCaption(windowShadow),
          info:
            "画面就是框选时看到的；别的 App 的窗口挡住的地方换成这扇窗口自己的，拷贝、存储、钉图都带透明边。框选时这扇窗口的框照它自己的圆角画；选区拖动过、窗口有一部分在屏幕外、关掉这项时按「截图圆角」裁。",
          options: [true, false],
          name: { $0 ? String(localized: "带阴影") : String(localized: "不带阴影") },
          selection: $windowShadow
        ) { WindowShadowThumbnail(shadow: $0) }
        .settingsAnchor(.screenshotWindowShadow)
        SettingRow(title: "截图带上鼠标指针", info: "带上的是按快捷键那一刻的指针；识字、截图翻译不带。") {
          Toggle("截图带上鼠标指针", isOn: $cursor)
            .toggleStyle(.accentSwitch)
        }
        .previews(.screenshot(.cursor))
        .settingsAnchor(.screenshotCursor)
        SettingRow(
          title: "截图、录屏时隐藏桌面图标",
          info: "桌面上的文件不进截图和录屏，桌面本身照常；录屏中访达新弹出的菜单、窗口最多晚 1 秒才录进去。"
        ) {
          Toggle("截图、录屏时隐藏桌面图标", isOn: $hidesDesktopIcons)
            .toggleStyle(.accentSwitch)
        }
        .previews(.screenshot(.hideDesktop))
        .settingsAnchor(.screenshotHideDesktop)
      } header: {
        Text("截下来的图")
      }
      .gated(by: .screenshot)
    }
  }

  /// 「截图圆角」的副标题：开着「窗口截图带阴影」时单击整扇窗口截的是窗口原形、框也照它画，点明这一点（2026-12-10 用户
  /// 以为设置不生效：悬停窗口的框一直是窗口自己的圆角）。同 placementSubtitle 别写成三元式
  static func cornerSubtitle(windowShadow: Bool) -> LocalizedStringResource {
    if windowShadow { return "拖出来的框和截图用它，整扇窗口按自己的" }
    return "框选的框和截出来的图都是这个圆角"
  }

  /// 「识字」那一行随选项换的那句（同 placementSubtitle 别写成三元式）
  static func picksTextCaption(_ picks: Bool) -> LocalizedStringResource {
    if picks { return "工具栏的「识字」在图上挑着拷" }
    return "工具栏的「识字」认出来整段拷走"
  }

  /// 「窗口截图带阴影」随选项换的那句
  static func shadowCaption(_ shadow: Bool) -> LocalizedStringResource {
    if shadow { return "带透明边和阴影，四角照窗口自己的" }
    return "照「截图圆角」直接裁下，没有阴影"
  }

  /// 「截完图放哪」的副标题：跟着选的那一项（别写成三元式：抽字会漏）
  static func placementSubtitle(_ placement: String) -> LocalizedStringResource {
    switch Prefs.ShotPlacement(rawValue: placement) ?? .corner {
    case .corner: return "角落留一张缩略图"
    case .clothesline: return "挂到屏幕顶上的绳子上，最多 8 张"
    case .none: return "只在右下角闪一下，照样进历史"
    }
  }

  /// 「叫出晾衣绳」的副标题：跟着选的那一项（同 placementSubtitle）
  static func revealSubtitle(_ reveal: String) -> LocalizedStringResource {
    switch Prefs.ClotheslineReveal(rawValue: reveal) ?? .left {
    case .left: return "刘海左边那一整段，没有刘海的屏是左半边"
    case .right: return "刘海右边那一整段，菜单栏图标多在这边，容易误触"
    case .whole: return "菜单栏上哪儿都行，刘海除外"
    case .off: return "只用快捷键或主界面叫出来"
    }
  }

  /// 「截图历史 ›」行尾：开着「30 天 · 2 GB」（一直留着、不限照写），关着「关」
  static func historyValue(keeps: Bool, days: Int, megabytes: Int) -> LocalizedStringResource {
    keeps ? "\(daysTitle(days)) · \(megabytesTitle(megabytes))" : "关"
  }

  /// 设置 › 截图 › 截图历史：开关、保留多久、最多占用、打开历史、现在清空（两个上限改小时先问：确认框挂在页面的栈外面）
  private var historyPage: some View {
    // 页头下面钉一块舞台（「设置的演示」第 4 批）：记不记、保留多久、最多占用、打开和清空
    SubpageForm(
      subpage: .screenshotHistory,
      status: Self.historyValue(
        keeps: keepsHistory, days: historyDays, megabytes: historyMegabytes),
      preview: .screenshot(.history)
    ) {
      Section {
        SettingRow(
          title: "保留截图历史", subtitle: "能回头改标注、再钉一次",
          info: "截图、长截图、录屏录音都留在这里；打码会直接打进存下的图。历史只在这台 Mac 上，不跟着同步。"
        ) {
          Toggle("保留截图历史", isOn: $keepsHistory.revealsRows)
            .toggleStyle(.accentSwitch)
        }
        .previews(.screenshot(.history))
        .settingsAnchor(.screenshotHistory)
        if keepsHistory {
          Picker("保留", selection: limited(days: true)) {
            ForEach([7, 30, 90, 0], id: \.self) { Text(Self.daysTitle($0)).tag($0) }
          }
          .id("days \(limitPickers)")  // 两个选项的 id 不能一样：同一个 id 的兄弟视图会被当成同一个
          .previews(.screenshot(.historyDays))
          .settingsAnchor(.screenshotHistoryDays)
          Picker("最多占用", selection: limited(days: false)) {
            ForEach(Prefs.shotHistoryMegabyteChoices, id: \.self) {
              Text(Self.megabytesTitle($0)).tag($0)
            }
          }
          .id("megabytes \(limitPickers)")
          .previews(.screenshot(.historySize))
          .settingsAnchor(.screenshotHistorySize)
        }
        HStack {
          Button("打开截图历史…", action: openHistory)
            .previews(.screenshot(.historyOpen))
            .settingsAnchor(.screenshotHistoryOpen)
          Spacer()
          DangerButton("现在清空…") { confirmClear = true }
            .disabled(shots?.items.isEmpty ?? true)
            .previews(.screenshot(.historyClear))
            .settingsAnchor(.screenshotHistoryClear)
        }
      } footer: {
        SectionFootnote("超过保留期或占用时先删最旧的；存到文件夹里的不动。")
      }
    }
  }

  /// 传到哪（选的那一种填全了的话），读 @AppStorage 的值、不碰钥匙串
  private var uploadDestination: String? {
    ShotUpload.destination(
      ShotUpload.Service(rawValue: uploadService) ?? .s3, s3: uploadS3, dav: uploadDAV)
  }

  /// 「上传 ›」行尾、子页页头：传到哪（开着自动上传接「· 自动上传」），没设好「还没设置」
  static func uploadValue(destination: String?, auto: Bool) -> LocalizedStringResource {
    guard let destination else { return "还没设置" }
    if auto { return "\(destination) · 自动上传" }
    return "\(destination)"
  }

  /// 「截完自动上传」的副标题：开着时说清传到哪（拍板 U2）
  static func uploadAutoSubtitle(destination: String?, auto: Bool) -> LocalizedStringResource {
    guard let destination else { return "先设置传到哪" }
    if auto { return "截完传到 \(destination)" }
    return "拷贝、存储完就传，链接进剪贴板"
  }

  /// 「链接拷贝成」的副标题：照选的样子写一个例子（代码，不翻译）
  static func uploadFormatSubtitle(_ format: String) -> LocalizedStringResource {
    "\((ShotUpload.LinkFormat(rawValue: format) ?? .url).sample)"
  }

  /// 设置 › 截图 › 上传（2026-12-19 拍板 U1–U3）：传到哪 + 「设置…」、截完自动上传、链接拷贝成。配置填在表单里
  /// （ShotUploadForm：地址、密钥这类连接信息不进登记表，同同步的「连接服务器…」）
  private var uploadPage: some View {
    let destination = uploadDestination
    return SubpageForm(
      subpage: .screenshotUpload,
      status: Self.uploadValue(destination: destination, auto: uploadAuto),
      preview: .screenshot(.upload)
    ) {
      Section {
        SettingRow(
          title: "传到哪", subtitle: destination.map { "\($0)" } ?? "还没设置，点「设置…」填",
          info:
            "S3 兼容存储：AWS S3、Cloudflare R2、阿里云 OSS、腾讯云 COS、七牛、MinIO 都行，填接入地址、存储桶和一对密钥。WebDAV 用单独的一套账号和文件夹，和同步的分开。Secret、密码存在这台 Mac 的钥匙串里；这几样都不跟着导出和同步。"
        ) {
          Picker("传到哪", selection: $uploadService) {
            ForEach(ShotUpload.Service.allCases, id: \.self) {
              Text(verbatim: $0.title).tag($0.rawValue)
            }
          }
          .fixedSize()
          Button("设置…") { editingUpload = true }
        }
        .previews(.screenshot(.upload))
        .settingsAnchor(.screenshotUploadService)
        SettingRow(
          title: "截完自动上传",
          subtitle: Self.uploadAutoSubtitle(destination: destination, auto: uploadAuto),
          info:
            "截图拷贝、存储、另存为之后自动传上去。传完时剪贴板没被别处改过，链接就替换刚拷的图（开着剪贴板历史时图还在历史里）；改过的话不动剪贴板，刘海岛上给「拷贝链接」。钉图、识字、截图翻译不传。"
        ) {
          Toggle("截完自动上传", isOn: $uploadAuto)
            .toggleStyle(.accentSwitch)
            .disabled(destination == nil)
        }
        .previews(.screenshot(.uploadAuto))
        .settingsAnchor(.screenshotUploadAuto)
        SettingRow(
          title: "链接拷贝成", subtitle: Self.uploadFormatSubtitle(uploadFormat),
          info: "网址可以直接打开；Markdown 和 HTML 贴进文档、网页就是一张图。"
        ) {
          Picker("链接拷贝成", selection: $uploadFormat) {
            Text("网址").tag(ShotUpload.LinkFormat.url.rawValue)
            Text(verbatim: "Markdown").tag(ShotUpload.LinkFormat.markdown.rawValue)
            Text(verbatim: "HTML").tag(ShotUpload.LinkFormat.html.rawValue)
          }
          .accentSegmented()
        }
        .previews(.screenshot(.uploadFormat))
        .settingsAnchor(.screenshotUploadFormat)
      } footer: {
        SectionFootnote("截图原样传上去、不加密，拿到链接的人都看得到。")
      }
      .gated(by: .screenshot)
    }
    .sheet(isPresented: $editingUpload) {
      ShotUploadForm(service: ShotUpload.Service(rawValue: uploadService) ?? .s3).appAccent()
    }
  }

  /// 「截图拷贝为」的小字：拷成的文件跟「存成 JPG」（产品体检 C6）
  private var copyAsSubtitle: LocalizedStringResource {
    if savesJPEG { return "选 JPG 文件能粘进聊天和文件夹" }
    return "选 PNG 文件能粘进聊天和文件夹"
  }

  /// 「高级…」表单（拍板 3 起只留一年改一次的，分三组）：存出去的文件、计时、识字与钉图
  @ViewBuilder private var advanced: some View {
    // 产品体检 C6：存出去的文件（存储、拖出去、拷贝成文件、共享）；截图历史里留的原图不跟
    Section {
      SettingRow(
        title: "存成 JPG", subtitle: "透明的地方铺白",
        info: "存储、拖出去、拷贝成文件、共享的都是 JPG；拷贝的图像照旧是 PNG。截图历史里留的原图不变。"
      ) {
        Toggle("存成 JPG", isOn: $savesJPEG.revealsRows)
          .toggleStyle(.accentSwitch)
      } demo: {
        // ⓘ 里并排比 PNG / JPG（「设置的演示」第 4 批，D7）
        ShotFormatDemo(jpeg: savesJPEG)
      }
      .settingsAnchor(.screenshotJPEG)
      SettingRow(
        title: "Retina 屏按 1 倍大小存", subtitle: "长宽各减半",
        info: "存储、拖出去、拷贝、共享的都按这个大小。截图历史里留的原图不变。"
      ) {
        Toggle("Retina 屏按 1 倍大小存", isOn: $savesOneX)
          .toggleStyle(.accentSwitch)
      } demo: {
        ShotScaleDemo(oneX: savesOneX)
      }
      .settingsAnchor(.screenshotOneX)
    } header: {
      Text("存出去的文件")
    }
    .gated(by: .screenshot)
    Section {
      SettingRow(
        title: "延时截图倒数", subtitle: "从菜单栏、启动器或自己设的快捷键开始",
        info: "数完再冻结屏幕、开始框选，工具提示、菜单这类一按键就消失的也截得到。倒数时按 Esc 或点 ✕ 取消，点数字马上截；快捷键在快捷键页设。"
      ) {
        Picker("延时截图倒数", selection: $delay) {
          ForEach(Prefs.screenshotDelayChoices, id: \.self) { Text("\($0) 秒").tag($0) }
        }
      } demo: {
        ShotDelayDemo(seconds: delay)
      }
      .settingsAnchor(.screenshotDelay)
      // 晾衣绳停多久才滑下来（2026-12-14 拍板 D2）：一年改一次，放这里；外面那行选了「不用悬停」或没用晾衣绳时变灰
      SettingRow(
        title: "叫出晾衣绳前停多久", subtitle: "指针在菜单栏上停住这么久，晾衣绳才滑下来",
        info: "挪动了就重新计时，所以划过菜单栏不会叫出来。"
      ) {
        Picker("叫出晾衣绳前停多久", selection: $revealDelay) {
          Text("0.3 秒").tag(0.3)
          Text("0.6 秒").tag(0.6)
          Text("1 秒").tag(1.0)
        }
      } demo: {
        ClotheslineDelayDemo(
          delay: revealDelay,
          enabled: placement == Prefs.ShotPlacement.clothesline.rawValue
            && reveal != Prefs.ClotheslineReveal.off.rawValue,
          zone: Prefs.ClotheslineReveal(rawValue: reveal) ?? .left)
      }
      .disabled(
        placement != Prefs.ShotPlacement.clothesline.rawValue
          || reveal == Prefs.ClotheslineReveal.off.rawValue
      )
      .settingsAnchor(.screenshotClotheslineDelay)
    } header: {
      Text("计时")
    }
    .gated(by: .screenshot)
    Section {
      SettingRow(
        title: "识字后把同一段里的换行接起来",
        info: "同一段里的行接起来，段和段之间保留换行：中文、日文的行直接接上，其它文字之间加空格。截图翻译总是这样接。框选里有二维码或条码时复制它的内容。"
      ) {
        Toggle("识字后把同一段里的换行接起来", isOn: $joinLines)
          .toggleStyle(.accentSwitch)
      }
      .settingsAnchor(.screenshotJoinLines)
      JoinLinesPreview(joins: joinLines)
      SettingRow(
        title: "钉图上的字可以直接选",
        info: "⌘C 拷贝。空白处照旧拖着挪，按住 ⌥ 在哪都能挪。"
      ) {
        Toggle("钉图上的字可以直接选", isOn: $pinSelectsText)
          .toggleStyle(.accentSwitch)
      } demo: {
        PinTextDemo(on: pinSelectsText)
      }
      .settingsAnchor(.screenshotPinText)
      SettingRow(
        title: "空闲时释放识字模型",
        info: "面板收起两分钟后释放识字模型占用的内存，下次识字时要重新加载。关掉后模型一直留着，开着截图或翻译时启动就在后台加载好，第一次识字快一点。"
      ) {
        Toggle("空闲时释放识字模型", isOn: $releaseOCRWhenIdle)
          .toggleStyle(.accentSwitch)
      } demo: {
        ReleaseOCRDemo(on: releaseOCRWhenIdle)
      }
      .settingsAnchor(.screenshotReleaseOCR)
    } header: {
      Text("识字与钉图")
    }
    .gated(by: .screenshot)
  }

  /// 「悬停时识别」（设置改版 S6：原来「悬停时识别窗口里的元素」「也认网页里的元素」两个开关）：读写的照旧是那两个键，
  /// 只写变了的那个；选「关」时网页那个不动（它只在认元素开着时管用）
  enum ElementDetection: CaseIterable {
    case off, windows, web

    init(finds: Bool, web: Bool) {
      self = finds ? (web ? .web : .windows) : .off
    }

    var title: LocalizedStringResource {
      switch self {
      case .off: "关"
      case .windows: "窗口里的元素"
      case .web: "连网页里的也认"
      }
    }

    /// 从 old 换成这一项要写哪几个键（没变的不写）：old 由两个键读出来，web 是那个键原来的值
    func writes(finds: Bool, web: Bool) -> [(key: String, value: Bool)] {
      var writes: [(String, Bool)] = []
      let wantsFinds = self != .off
      if wantsFinds != finds { writes.append((Prefs.screenshotFindsElements, wantsFinds)) }
      if self != .off, (self == .web) != web {
        writes.append((Prefs.screenshotFindsWebElements, self == .web))
      }
      return writes
    }
  }

  private var elementDetection: Binding<ElementDetection> {
    Binding {
      ElementDetection(finds: findsElements, web: findsWebElements)
    } set: { choice in
      // 经 @AppStorage 写（截图自检给的临时偏好域也认）
      for write in choice.writes(finds: findsElements, web: findsWebElements) {
        if write.key == Prefs.screenshotFindsElements {
          findsElements = write.value
        } else {
          findsWebElements = write.value
        }
      }
    }
  }

  /// 要改的那一项（保留天数 / 最多占用的 MB）、新值和改了会删掉几条
  private struct HistoryLimit: Equatable {
    var isDays: Bool
    var value: Int
    var count: Int
  }

  /// 两个上限选项的绑定：改到会删掉历史的那一档先不写偏好，记下来问；不会删的照旧直接生效。
  /// 和清理同一套条件干跑（ShotHistory.pruneCount）。改了就当场清一次（原来要等下一次截图才清）
  private func limited(days: Bool) -> Binding<Int> {
    Binding {
      days ? historyDays : historyMegabytes
    } set: { value in
      guard value != (days ? historyDays : historyMegabytes) else { return }
      let change = HistoryLimit(
        isDays: days, value: value,
        count: shots?.pruneCount(
          days: days ? value : historyDays, megabytes: days ? historyMegabytes : value) ?? 0)
      guard change.count > 0 else { return apply(change) }
      limitChange = change
    }
  }

  /// 只写变了的那一项（同剪贴板 E4：没动的那项写进持久域，同步会当成本机刚改的发出去），再按新的上限清一次
  private func apply(_ change: HistoryLimit) {
    if change.isDays { historyDays = change.value } else { historyMegabytes = change.value }
    shots?.prune()
  }

  /// 确认框以任何方式收起（删除、取消、Esc）都让两个选项重建一次
  private var confirmsLimit: Binding<Bool> {
    Binding {
      limitChange != nil
    } set: {
      guard !$0 else { return }
      limitChange = nil
      limitPickers += 1
    }
  }

  /// 确认框的标题：「截图历史改成保留「7 天」？」「截图历史最多占用改成「1 GB」？」
  private static func title(_ change: HistoryLimit) -> String {
    change.isDays
      ? String(localized: "截图历史改成保留「\(daysTitle(change.value))」？")
      : String(localized: "截图历史最多占用改成「\(megabytesTitle(change.value))」？")
  }

  static func daysTitle(_ days: Int) -> String {
    days == 0 ? String(localized: "一直留着") : String(localized: "\(days) 天")
  }

  static func megabytesTitle(_ megabytes: Int) -> String {
    megabytes == 0 ? String(localized: "不限") : "\(megabytes / 1024) GB"
  }
}

/// 快速保存的文件夹一行：截图页「快速保存到」和录制页「保存到」是同一个偏好、同一行。文件夹符号 + 访达里的名字
/// （完整路径在悬停提示里），选过的能「恢复默认」，「更改…」选别的文件夹。
/// **选过的这一行不去碰那个文件夹**（第五轮体检 P2，同自动备份「另存一份到」那一行：它可能在卡住的网络盘上，在主线程上
/// 问一句名字、要一个图标就能把设置窗卡住）：名字是选的那一刻取了存下的，图标用符号
struct SaveDirectoryRow: View {
  let title: LocalizedStringResource
  /// 一句副标题、行尾 ⓘ（设置改版 S5）
  var subtitle: LocalizedStringResource? = nil
  var info: LocalizedStringResource? = nil
  /// 选过的文件夹（没选过 = nil，跟随系统截屏的存储位置）；实际位置按 ScreenshotOutput.directory 算（有兜底）
  @AppStorage(Prefs.screenshotSaveDirectory) private var savedDirectory: String?
  /// 它在访达里的名字（选的那一刻存下的）
  @AppStorage(Prefs.screenshotSaveDirectoryName) private var savedName: String?
  /// 没选过时用的系统截屏存储位置和它在访达里的名字：出现时、恢复默认时读（2026-11-23 美化与提速 P6：原来每画一次都现查）
  @State private var systemFolder: (path: String, name: String)?

  /// 系统截屏的存储位置（多半是桌面，在本机）。ponytail: 它也能在 ⌘⇧5 里设成网络盘，那时这里会卡，
  /// 升级路径见 ScreenshotOutput.saveFolderName
  private static func readSystemFolder() -> (path: String, name: String) {
    let path = ScreenshotOutput.directory(saved: nil).path
    return (path, FileManager.default.displayName(atPath: path))
  }

  var body: some View {
    LabeledContent {
      HStack(spacing: 8) {
        if let info { InfoButton(info, about: title) }
        let system = savedDirectory == nil ? systemFolder ?? Self.readSystemFolder() : nil
        let path = savedDirectory ?? system?.path ?? ""
        let name = system?.name ?? savedName ?? (path as NSString).lastPathComponent
        // 同工具栏「存储到「桌面」」：访达里的名字 + 文件夹图标，完整路径在悬停提示里
        Label(name, systemImage: "folder")
          .lineLimit(1)
          .truncationMode(.middle)
          .foregroundStyle(.secondary)
          .help((path as NSString).abbreviatingWithTildeInPath)
        if savedDirectory != nil {
          Button("恢复默认") { pick(nil) }
            .buttonStyle(.plain)
            .foregroundStyle(Style.brandInk)
            .pointerStyle(.link)
            .help("跟随系统截屏的存储位置")
        }
        Button("更改…", action: chooseDirectory)
      }
    } label: {
      Text(plain: title)
      if let subtitle { Text(plain: subtitle) }
    }
    .onAppear {
      if savedDirectory == nil, systemFolder == nil { systemFolder = Self.readSystemFolder() }
    }
    .onChange(of: savedDirectory) {
      if savedDirectory == nil { systemFolder = Self.readSystemFolder() }
    }
  }

  private func chooseDirectory() {
    let panel = NSOpenPanel()
    panel.canChooseDirectories = true
    panel.canChooseFiles = false
    panel.canCreateDirectories = true
    // 不先看它在不在（可能在卡住的网络盘上）：面板自己去
    panel.directoryURL =
      savedDirectory.map { URL(filePath: $0, directoryHint: .isDirectory) }
      ?? ScreenshotOutput.directory(saved: nil)
    panel.prompt = String(localized: "选取")
    panel.begin { response in
      if response == .OK, let url = panel.url { pick(url) }
    }
  }

  /// 换文件夹（nil = 恢复默认）：名字跟着换。刚在面板里选的，这时候问名字不会卡
  private func pick(_ url: URL?) {
    savedName = url.map { FileManager.default.displayName(atPath: $0.path) }
    savedDirectory = url?.path
  }
}

/// 「接起来」的实时对照：两段四行的识别结果（带行框，两段之间空出一行），开关打开时按 OCR.text 分段接好
/// （中文直接连、英文加空格，段间换行）
private struct JoinLinesPreview: View {
  let joins: Bool
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  /// 行高 0.1、行距 0.03，两段之间空 0.15（> 1.2 倍行高）。示例故意一段中文、一段英文（看两种接法），不翻
  private static let sample: [OCR.Line] = [
    ("敏捷的棕色狐狸", 0.9, 0.7), ("跳过了懒狗。", 0.77, 0.6), ("The quick brown", 0.52, 0.75),
    ("fox jumps over it.", 0.39, 0.7),
  ].map { OCR.Line(text: $0.0, box: CGRect(x: 0.1, y: $0.1 - 0.1, width: $0.2, height: 0.1)) }

  var body: some View {
    let text = OCR.text(Self.sample, joined: joins)
    Text(text)
      .font(.system(size: 12, design: .monospaced))
      .foregroundStyle(.secondary)
      .frame(maxWidth: .infinity, alignment: .leading)
      .padding(8)
      .background(
        Style.controlFill, in: .rect(cornerRadius: Style.Radius.control, style: .continuous)
      )
      .contentTransition(.opacity)
      .animation(Style.Motion.settle.animation(reduced: reduceMotion), value: joins)
      .accessibilityLabel("效果示例")
      .accessibilityValue(text)
  }
}

/// 放大镜那一行随选项换的那句（2026-12-09 设置焕新 A5）
extension ScreenshotTab {
  static func loupeCaption(_ loupe: Prefs.Loupe) -> LocalizedStringResource {
    switch loupe {
    case .full: return "按 C 拷贝放大镜下的色值"
    case .loupe: return "只放大，不显示色值"
    case .off: return "框选时只有十字"
    }
  }
}
