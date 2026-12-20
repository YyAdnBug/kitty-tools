// 设置 › 截图的演示（2026-12-17「设置的演示」第 4 批，mac-whisker/settings.md「设置的演示」）。
// 截图页只有一块舞台——页头下面钉着的 PreviewStage（静止时画截完图放哪）：停在下面这些行上时，舞台换成这一行的画面
// （PreviewScene.screenshot），一步步演，离开 0.3 s 回到截完图放哪：
// - 快速保存到：按存储键，截图飞进那个文件夹（说明里写文件夹的名字，没选过 = 系统截屏的位置）
// - 截图拷贝为：拷贝之后粘进聊天窗口的是一张图，还是一个 PNG / JPG 文件
// - 快门声：截下来那一下闪一下、喇叭出声波（关着是斜杠的喇叭）；行里的试听真的放
// - 叫出晾衣绳：指针停在菜单栏的哪一段，绳子滑下来（不用悬停的停了也不出来）
// - 按键（和「截图里的快捷键…」）：拖动框选 → 按方框的键画一个方框 → ↩ 拷贝；键照「截图时」改过的写
// 「框选与截取」「截图历史」两个子页各钉一块（SubpageForm(preview:)）：
// - 悬停时识别（关 / 窗口里的元素 / 连网页里的也认）、保持屏幕原色、操作提示、带上鼠标指针、隐藏桌面图标
// - 保留截图历史、保留多久（时间轴）、最多占用（容量条）、打开截图历史、现在清空
// 识字、窗口截图带阴影是两张缩略图，截图圆角的滑块旁一张跟着变的小缩略图（ThumbnailRow 那套画法）。
// 「高级…」里的放进行尾 ⓘ 的弹出框（D7）：存成 JPG、按 1 倍存（并排比 + 文件大小条）、延时截图倒数、叫出晾衣绳前停多久、
// 钉图上的字可以直接选、空闲时释放识字模型。
// 一切是摆出来的：不截屏、不读剪贴板、不碰保存的文件夹（名字是选的那一刻存下的）、不写偏好；每一段读它那一行的偏好，改了当场变。

import SwiftUI

/// 截图页（含两个子页）停在哪一行时舞台换成什么（PreviewScene.screenshot）
enum ScreenshotPreview: Hashable {
  case saveFolder, copyAs, shutter, keys, clotheslineReveal
  case elements, keepsColors, hint, cursor, hideDesktop
  case history, historyDays, historySize, historyOpen, historyClear
  /// 上传子页（2026-12-19）：传到哪、截完自动上传、链接拷贝成
  case upload, uploadAuto, uploadFormat

  /// 一共几步（最后一步 = 静止帧）
  var last: Int {
    switch self {
    case .keys: 3
    case .saveFolder, .copyAs, .shutter, .clotheslineReveal, .elements, .hint, .cursor,
      .historyOpen, .upload, .uploadAuto:
      2
    default: 1
    }
  }

  /// 走完这一步停多久（毫秒）：按键按下去那一下短
  func delay(after step: Int) -> Int {
    switch (self, step) {
    case (.saveFolder, 1), (.shutter, 1): 450
    default: step < last ? 1100 : 1600
    }
  }
}

/// 偏好里存的快捷键（截图时的键、全局快捷键同一种存法）：没存过 = 默认，空数据 = 清除了
extension HotKey {
  static func stored(_ data: Data?, fallback: HotKey?) -> HotKey? {
    guard let data else { return fallback }
    return try? JSONDecoder().decode(HotKey.self, from: data)
  }
}

/// 快速保存的文件夹叫什么（选过的那个在访达里的名字；没选过 = nil，跟随系统截屏的位置）：不碰那个文件夹，同 SaveDirectoryRow
enum SaveFolderName {
  static func of(directory: String?, name: String?) -> String? {
    guard let directory else { return nil }
    return name ?? (directory as NSString).lastPathComponent
  }
}

/// 舞台上截图那几段画什么（PreviewStage 给 step；静止帧 = 最后一步）
struct ScreenshotPreviewSketch: View {
  let scene: ScreenshotPreview
  let step: Int
  @AppStorage(Prefs.screenshotSaveDirectory) private var savedDirectory: String?
  @AppStorage(Prefs.screenshotSaveDirectoryName) private var savedName: String?
  @AppStorage(Prefs.screenshotCopyAs) private var copyAs = "image"
  @AppStorage(Prefs.screenshotSavesJPEG) private var savesJPEG = false
  @AppStorage(Prefs.screenshotShutterSound) private var shutter = true
  @AppStorage(ShotKey.rectangle.prefsKey) private var rectangleKey: Data?
  @AppStorage(ShotKey.save.prefsKey) private var saveKey: Data?
  @AppStorage(Prefs.clotheslineReveal) private var reveal = Prefs.ClotheslineReveal.left.rawValue
  @AppStorage(Prefs.screenshotFindsElements) private var findsElements = false
  @AppStorage(Prefs.screenshotFindsWebElements) private var findsWeb = false
  @AppStorage(Prefs.screenshotKeepsColors) private var keepsColors = false
  @AppStorage(Prefs.screenshotShowsHint) private var showsHint = true
  @AppStorage(Prefs.screenshotCursor) private var cursor = false
  @AppStorage(Prefs.captureHideDesktopIcons) private var hidesIcons = false
  @AppStorage(Prefs.shotHistory) private var keepsHistory = true
  @AppStorage(Prefs.shotHistoryDays) private var historyDays = 30
  @AppStorage(Prefs.shotHistoryMegabytes) private var historyMegabytes = 2 * 1024
  @AppStorage(Prefs.shotUploadService) private var uploadService = ShotUpload.Service.s3.rawValue
  @AppStorage(Prefs.shotUploadS3) private var uploadS3: Data?
  @AppStorage(Prefs.shotUploadWebDAV) private var uploadDAV: Data?
  @AppStorage(Prefs.shotUploadAuto) private var uploadAuto = false
  @AppStorage(Prefs.shotUploadFormat) private var uploadFormat = ShotUpload.LinkFormat.url.rawValue

  var body: some View {
    Group {
      switch scene {
      case .saveFolder: saveFolderStage
      case .copyAs: copyAsStage
      case .shutter: shutterStage
      case .keys: keysStage
      case .clotheslineReveal: revealStage
      case .elements: elementsStage
      case .keepsColors: keepsColorsStage
      case .hint: hintStage
      case .cursor: cursorStage
      case .hideDesktop: hideDesktopStage
      case .history: historyStage
      case .historyDays: historyDaysStage
      case .historySize: historySizeStage
      case .historyOpen: historyOpenStage
      case .historyClear: historyClearStage
      case .upload, .uploadAuto, .uploadFormat: uploadStage
      }
    }
    // 改一项时从原来的样子滑到新的样子
    .animation(
      Style.Motion.settle.curve,
      value: [
        savedDirectory ?? "", copyAs, "\(savesJPEG)", "\(shutter)", reveal, "\(findsElements)",
        "\(findsWeb)", "\(keepsColors)", "\(showsHint)", "\(cursor)", "\(hidesIcons)",
        "\(keepsHistory)", "\(historyDays)", "\(historyMegabytes)", uploadService,
        "\(uploadReady)", "\(uploadAuto)", uploadFormat,
      ])
  }

  /// 舞台底下那一行说明
  private static func caption(_ text: Text) -> some View {
    StageCaption(text: text).stageSpot { CGPoint(x: $0.width / 2, y: $0.height - 10) }
  }

  // MARK: 主页面

  /// 按存储键（「截图时」改过的照改过的写），截图飞进快速保存的文件夹
  private var saveFolderStage: some View {
    let key = HotKey.stored(saveKey, fallback: ShotKey.save.defaultKey)?.display
    let name = SaveFolderName.of(directory: savedDirectory, name: savedName)
    let caption: Text = .demoCaption(
      key.map { String(localized: "按 \($0)") } ?? String(localized: "点「存储」"),
      result: name.map { String(localized: "存进「\($0)」") } ?? String(localized: "存到系统截屏的位置"))
    return StagePlainCanvas(caption: caption) {
      HStack(spacing: 0) {
        if let key {
          DemoKeyCombo(keys: [key], held: step == 1, lit: step == 1).frame(width: 110)
        }
        DemoFolderDrop(artifact: .image, progress: step >= 2 ? 1 : 0).frame(maxWidth: 360)
      }
    }
  }

  /// 拷贝之后：剪贴板里是一张图（粘进去是图）或一个 PNG / JPG 文件（粘进去是文件）
  private var copyAsStage: some View {
    let file = copyAs == "file"
    let caption: Text = .demoCaption(
      String(localized: "拷贝截图"),
      result: file
        ? (savesJPEG
          ? String(localized: "粘贴出来是 JPG 文件") : String(localized: "粘贴出来是 PNG 文件"))
        : String(localized: "粘贴出来是图像"))
    let item: ShotPasteItem.Kind = step >= 1 && file ? .file : .image
    return StagePlace {
      // 选区里那一张 → 拷进剪贴板（中间）→ 粘进右边的聊天窗口
      if step < 2 {
        ShotPasteItem(kind: item, large: step == 0)
          .overlay {
            if step == 0 {
              Rectangle().strokeBorder(Style.brand, lineWidth: 1).padding(-3)
            }
          }
          .transition(.opacity)
          .stageSpot { size in
            CGPoint(x: step == 0 ? max(size.width * 0.24, 70) : size.width * 0.44, y: 48)
          }
      }
      // 拷进剪贴板的那一样 → 粘进聊天窗口
      if step == 1 {
        Image(systemName: "arrow.right")
          .font(.system(size: 11, weight: .semibold))
          .foregroundStyle(.white.opacity(0.9))
          .stageSpot { CGPoint(x: $0.width * 0.565, y: 48) }
      }
      ChatWindowSketch(pasted: step >= 2 ? (file ? .file : .image) : nil)
        .stageSpot { CGPoint(x: min($0.width * 0.73, $0.width - 84), y: 50) }
      Self.caption(caption)
    }
  }

  /// 截下来那一下：选区闪一下，开着快门声时喇叭散出声波
  private var shutterStage: some View {
    let caption: Text =
      shutter
      ? .demoCaption(String(localized: "拷贝、存储、钉图时"), result: String(localized: "咔嚓一声"))
      : .demoCaption(String(localized: "截图时播放快门声"), result: nil, unset: .off)
    return StagePlace {
      MiniWindowSketch(size: CGSize(width: 96, height: 46))
        .stageSpot { CGPoint(x: $0.width * 0.42, y: 48) }
      ShotSelectionSketch(size: CGSize(width: 110, height: 56), flash: step == 1)
        .stageSpot { CGPoint(x: $0.width * 0.42, y: 48) }
      DemoSpeakerWaves(enabled: shutter, wave: step >= 1 ? 3 : 0)
        .padding(6)
        .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 8, style: .continuous))
        .stageSpot { CGPoint(x: min($0.width * 0.68, $0.width - 40), y: 48) }
      Self.caption(caption)
    }
  }

  /// 拖动框选 → 按方框的键画一个方框 → ↩ 拷贝（截下来的那一张落到右下角）
  private var keysStage: some View {
    let rect = HotKey.stored(rectangleKey, fallback: ShotKey.rectangle.defaultKey)?.display
    let caption: Text =
      switch step {
      case 3: .demoCaption(String(localized: "按 ↩"), result: String(localized: "拷贝"))
      case 2:
        .demoCaption(
          rect.map { String(localized: "按 \($0)") } ?? String(localized: "点工具栏"),
          result: String(localized: "画方框"))
      default:
        .demoCaption(
          String(localized: "screenshot.demo.drag", defaultValue: "拖动", comment: "设置演示的说明：拖动 → 框选"),
          result: String(localized: "框选"))
      }
    let key: String? = step >= 3 ? "↩" : (step == 2 ? rect : nil)
    let full = CGSize(width: 120, height: 54)
    let selection = step == 0 ? CGSize(width: 54, height: 26) : full
    return StagePlace {
      if let key {
        DemoKeyCombo(keys: [key], held: true, lit: true)
          .id(key)
          .transition(.opacity)
          .stageSpot { CGPoint(x: max($0.width * 0.2, 56), y: 46) }
      }
      ShotSelectionSketch(size: selection, annotated: step >= 2)
        .opacity(step >= 3 ? 0 : 1)
        .stageSpot { size in
          // 从左上角往右下拖：左上角钉住
          let corner = CGPoint(x: size.width * 0.58 - full.width / 2, y: 44 - full.height / 2)
          return CGPoint(x: corner.x + selection.width / 2, y: corner.y + selection.height / 2)
        }
      ShotToolbarSketch(activeTool: step >= 2 ? 0 : nil)
        .opacity(step >= 1 && step < 3 ? 1 : 0)
        .stageSpot {
          CGPoint(x: $0.width * 0.58 + full.width / 2 - 46, y: 44 + full.height / 2 + 11)
        }
      if step < 2 {
        StageCursor().stageSpot { size in
          CGPoint(
            x: size.width * 0.58 - full.width / 2 + selection.width + 5,
            y: 44 - full.height / 2 + selection.height + 7)
        }
      }
      // 拷贝了：截下来的那一张落在右下角
      DemoShotFace(radius: 2, lines: true)
        .frame(width: 44, height: 22)
        .opacity(step >= 3 ? 1 : 0)
        .scaleEffect(step >= 3 ? 1 : 2.2)
        .stageSpot { CGPoint(x: $0.width - 36, y: $0.height - 30) }
      Self.caption(caption)
    }
  }

  /// 叫出晾衣绳：菜单栏上亮出认的那一段（刘海左边 / 右边 / 整条除了刘海 / 不用），指针停上去，绳子从菜单栏后面滑下来
  private var revealStage: some View {
    let choice = Prefs.ClotheslineReveal(rawValue: reveal) ?? .left
    let caption: Text =
      switch choice {
      case .left:
        .demoCaption(
          String(
            localized: "screenshot.demo.hoverLeft", defaultValue: "停在刘海左边",
            comment: "设置演示的说明（短说法）：停在菜单栏上刘海左边那一段 → 晾衣绳滑下来"),
          result: String(localized: "晾衣绳滑下来"))
      case .right:
        .demoCaption(
          String(
            localized: "screenshot.demo.hoverRight", defaultValue: "停在刘海右边",
            comment: "设置演示的说明（短说法）：停在菜单栏上刘海右边那一段 → 晾衣绳滑下来"),
          result: String(localized: "晾衣绳滑下来"))
      case .whole:
        .demoCaption(String(localized: "停在菜单栏上"), result: String(localized: "晾衣绳滑下来"))
      case .off:
        .demoCaption(String(localized: "停在菜单栏上"), result: String(localized: "不叫出来，用快捷键"))
      }
    return StagePlace {
      MenuBarZoneSketch(zone: choice)
        .stageSpot { CGPoint(x: $0.width / 2, y: 3.5) }
      if step >= 2, choice != .off {
        ClotheslineSketch(width: 240)
          .transition(.move(edge: .top).combined(with: .opacity))
          .stageSpot { CGPoint(x: $0.width / 2, y: 30) }
      }
      StageCursor().stageSpot { size in
        if step == 0 { return CGPoint(x: size.width * 0.56 + 5, y: 62 + 7) }
        return CGPoint(x: size.width * MenuBarZoneSketch.hover(choice) + 5, y: 2 + 7)
      }
      Self.caption(caption)
    }
  }

  // MARK: 上传

  /// 选的那一种填全了没有（读 @AppStorage 的值，不碰钥匙串）
  private var uploadReady: Bool {
    ShotUpload.destination(
      ShotUpload.Service(rawValue: uploadService) ?? .s3, s3: uploadS3, dav: uploadDAV) != nil
  }

  /// 上传：截下来那一张飞进云（S3）/ 服务器（WebDAV），进度条走满，冒出拷好的链接（照「链接拷贝成」的样子）；
  /// 截完自动上传先在选区里闪一下（截下来）再飞；没设好、自动上传关着时停在第一步、说明是灰的。
  /// 链接拷贝成那一段直接画传完的样子
  private var uploadStage: some View {
    let service = ShotUpload.Service(rawValue: uploadService) ?? .s3
    let format = ShotUpload.LinkFormat(rawValue: uploadFormat) ?? .url
    let runs = uploadReady && (scene != .uploadAuto || uploadAuto)
    let phase = scene == .uploadFormat ? (uploadReady ? 2 : 0) : (runs ? step : 0)
    let caption: Text =
      switch scene {
      case .uploadAuto:
        if runs {
          .demoCaption(String(localized: "截完"), result: String(localized: "自动上传、拷贝链接"))
        } else {
          .demoCaption(
            String(localized: "截完自动上传"), result: nil, unset: uploadReady ? .off : .notSet)
        }
      case .uploadFormat:
        .demoCaption(String(localized: "传完"), result: Self.formatResult(format))
      default:
        .demoCaption(
          String(localized: "上传并拷贝链接"),
          result: uploadReady ? String(localized: "链接进剪贴板") : nil)
      }
    return StagePlace {
      UploadTargetSketch(
        service: service, ready: uploadReady, progress: phase >= 2 ? 1 : (phase == 1 ? 0.6 : 0)
      )
      .stageSpot { CGPoint(x: $0.width * 0.5, y: 44) }
      if scene == .uploadAuto, phase == 0 {
        ShotSelectionSketch(size: CGSize(width: 72, height: 44), flash: runs && step == 0)
          .transition(.opacity)
          .stageSpot { CGPoint(x: $0.width * 0.22, y: 46) }
      }
      DemoShotFace(radius: 3, lines: true)
        .frame(width: 60, height: 36)
        .scaleEffect(phase >= 1 ? 0.4 : 1)
        .opacity(phase >= 2 ? 0 : 1)
        .stageSpot { size in
          phase >= 1 ? CGPoint(x: size.width * 0.5, y: 38) : CGPoint(x: size.width * 0.22, y: 46)
        }
      if phase >= 2 {
        UploadLinkSketch(text: format.sample)
          .transition(.scale(scale: 0.8).combined(with: .opacity))
          .stageSpot { CGPoint(x: min($0.width * 0.78, $0.width - 80), y: 46) }
      }
      Self.caption(caption)
    }
  }

  /// 「传完 → 拷成…」的后半句（分开写，抽字不漏）
  private static func formatResult(_ format: ShotUpload.LinkFormat) -> String {
    switch format {
    case .url: String(localized: "拷成网址")
    case .markdown: String(localized: "拷成 Markdown")
    case .html: String(localized: "拷成 HTML")
    }
  }

  // MARK: 框选与截取

  /// 悬停时识别：指针先停在侧栏、再停在网页里的一张图上，照设置框出整扇窗口 / 侧栏和整块网页 / 侧栏和那张图
  private var elementsStage: some View {
    let detection = ScreenshotTab.ElementDetection(finds: findsElements, web: findsWeb)
    let caption: Text =
      switch detection {
      case .off:
        .demoCaption(String(localized: "悬停在窗口上"), result: String(localized: "框出整扇窗口"))
      case .windows:
        .demoCaption(String(localized: "悬停"), result: String(localized: "框出侧栏、按钮这一块"))
      case .web:
        .demoCaption(String(localized: "悬停"), result: String(localized: "连网页里的图也框出"))
      }
    let target: ElementWindowSketch.Part? =
      switch (detection, step) {
      case (_, 0): nil
      case (.off, _): .window
      case (_, 1): .sidebar
      case (.windows, _): .content
      case (.web, _): .image
      }
    let window = ElementWindowSketch.size
    return StagePlace {
      ElementWindowSketch(highlight: target, tinted: !keepsColors)
        .stageSpot { CGPoint(x: $0.width / 2, y: 50) }
      StageCursor().stageSpot { size in
        let origin = CGPoint(x: size.width / 2 - window.width / 2, y: 50 - window.height / 2)
        let spot =
          switch step {
          case 0: CGPoint(x: window.width + 30, y: 40)
          case 1: ElementWindowSketch.pointer(on: .sidebar)
          default: ElementWindowSketch.pointer(on: .image)
          }
        return CGPoint(x: origin.x + spot.x + 5, y: origin.y + spot.y + 7)
      }
      Self.caption(caption)
    }
  }

  /// 保持屏幕原色：开始框选后，关着时选区外压暗、选区里淡淡染色；开着只描一圈
  private var keepsColorsStage: some View {
    let caption: Text =
      keepsColors
      ? .demoCaption(String(localized: "开始框选"), result: String(localized: "屏幕保持原色"))
      : .demoCaption(String(localized: "开始框选"), result: String(localized: "选区外压暗"))
    let hole = CGSize(width: 120, height: 54)
    return StagePlace {
      SwatchWindowSketch()
        .stageSpot { CGPoint(x: $0.width / 2, y: 50) }
      DimWithHole(hole: hole, centerY: 50)
        .fill(.black.opacity(step >= 1 && !keepsColors ? 0.38 : 0), style: FillStyle(eoFill: true))
      Rectangle()
        .fill(Style.brand.opacity(step >= 1 && !keepsColors ? 0.14 : 0))
        .overlay(Rectangle().strokeBorder(Style.brand, lineWidth: 1))
        .frame(width: hole.width, height: hole.height)
        .opacity(step >= 1 ? 1 : 0)
        .stageSpot { CGPoint(x: $0.width / 2, y: 50) }
      Self.caption(caption)
    }
  }

  /// 操作提示：开始框选后底下出一条提示（拖动、单击、双击），开着时一会儿自己淡出；关着不出
  private var hintStage: some View {
    let caption: Text =
      showsHint
      ? .demoCaption(String(localized: "开始框选"), result: String(localized: "出操作提示，3 秒后淡出"))
      : .demoCaption(String(localized: "开始框选"), result: String(localized: "不出提示"))
    return StagePlace {
      MiniWindowSketch(size: CGSize(width: 160, height: 52))
        .stageSpot { CGPoint(x: $0.width * 0.42, y: 38) }
      CrosshairSketch()
        .opacity(step >= 1 ? 1 : 0)
        .stageSpot { CGPoint(x: $0.width * 0.52, y: 36) }
      SelectionHintSketch()
        .opacity(showsHint && step == 1 ? 1 : 0)
        .scaleEffect(showsHint && step == 1 ? 1 : 0.94)
        .stageSpot { CGPoint(x: $0.width / 2, y: 82) }
      Self.caption(caption)
    }
  }

  /// 带上鼠标指针：截下这扇窗口，右边截出来的那一张里有没有指针
  private var cursorStage: some View {
    let caption: Text =
      cursor
      ? .demoCaption(String(localized: "截下来"), result: String(localized: "图里带着指针"))
      : .demoCaption(String(localized: "截下来"), result: String(localized: "图里没有指针"))
    let window = CGSize(width: 116, height: 60)
    return StagePlace {
      MiniWindowSketch(size: window)
        .overlay {
          Rectangle().strokeBorder(
            Style.brand, style: StrokeStyle(lineWidth: 1, dash: step == 0 ? [4, 3] : [])
          )
          .padding(-3)
        }
        .overlay { Color.white.opacity(step == 1 ? 0.7 : 0).padding(-3) }
        .stageSpot { CGPoint(x: $0.width * 0.3, y: 48) }
      StageCursor().stageSpot { CGPoint(x: $0.width * 0.3 + 20 + 5, y: 48 + 4 + 7) }
      Image(systemName: "arrow.right")
        .font(.system(size: 11, weight: .semibold))
        .foregroundStyle(.white.opacity(0.9))
        .opacity(step >= 2 ? 1 : 0)
        .stageSpot { CGPoint(x: $0.width * 0.5, y: 48) }
      MiniWindowSketch(size: window)
        .overlay {
          if cursor {
            StageCursor().offset(x: 20 + 5, y: 4 + 7)
          }
        }
        .padding(4)
        .background(Color(white: 0.92), in: RoundedRectangle(cornerRadius: 4, style: .continuous))
        .shotCard(RoundedRectangle(cornerRadius: 4, style: .continuous))
        .opacity(step >= 2 ? 1 : 0)
        .scaleEffect(step >= 2 ? 1 : 0.9)
        .stageSpot { CGPoint(x: $0.width * 0.7, y: 48) }
      Self.caption(caption)
    }
  }

  /// 隐藏桌面图标：截图、录屏开始时右边那一列桌面图标藏起来（关着照样在画面里）
  private var hideDesktopStage: some View {
    let caption: Text =
      hidesIcons
      ? .demoCaption(String(localized: "截图、录屏时"), result: String(localized: "桌面图标藏起来"))
      : .demoCaption(String(localized: "截图、录屏时"), result: String(localized: "桌面图标照样在"))
    let hidden = hidesIcons && step >= 1
    return StagePlace {
      MiniWindowSketch(size: CGSize(width: 150, height: 64))
        .stageSpot { CGPoint(x: $0.width * 0.38, y: 48) }
      DesktopIconsSketch()
        .opacity(hidden ? 0 : 1)
        .scaleEffect(hidden ? 0.85 : 1)
        .stageSpot { CGPoint(x: $0.width - 30, y: 50) }
      // 截整块屏：四周一圈品牌色虚线
      Rectangle()
        .strokeBorder(Style.brand, style: StrokeStyle(lineWidth: 1.5, dash: [5, 3]))
        .padding(EdgeInsets(top: 10, leading: 4, bottom: 24, trailing: 4))
        .opacity(step >= 1 ? 1 : 0)
      Self.caption(caption)
    }
  }

  // MARK: 截图历史

  /// 保留截图历史：截一张，开着时排进历史那一排的最前面；关着时闪一下就没了，那一排是空的
  private var historyStage: some View {
    let caption: Text =
      keepsHistory
      ? .demoCaption(String(localized: "截一张"), result: String(localized: "留进历史，能再改标注"))
      : .demoCaption(String(localized: "截一张"), result: String(localized: "不留历史"))
    return StagePlainCanvas(caption: caption) {
      HistoryStripSketch(keeps: keepsHistory, added: step >= 1)
    }
  }

  /// 保留多久：越短，左边越多条过了虚线落进废纸篓；一直留着没有虚线
  private var historyDaysStage: some View {
    let drops =
      switch historyDays {
      case 0: 0
      case ...7: 3
      case ...30: 2
      default: 1
      }
    let caption: Text =
      historyDays == 0
      ? .demoCaption(String(localized: "一直留着"), result: String(localized: "都留着"))
      : .demoCaption(
        String(localized: "超过 \(ScreenshotTab.daysTitle(historyDays))的"),
        result: String(
          localized: "screenshot.demo.deleted", defaultValue: "删掉", comment: "设置演示的说明：超过 30 天的 → 删掉"
        ))
    return StagePlainCanvas(caption: caption) {
      DemoTimeline(
        entries: ClipboardPreviewSketch.entries(dropping: drops, starred: []),
        shift: step >= 1 ? 1 : 0, showsCutoff: historyDays != 0
      )
      .frame(maxWidth: 420)
    }
  }

  /// 最多占用：上限越小线越靠左；超了先删最旧的一块；不限没有线
  private var historySizeStage: some View {
    let limit: Double? =
      switch historyMegabytes {
      case 0: nil
      case ...1024: 0.45
      case ...2048: 0.6
      default: 0.82
      }
    let caption: Text =
      limit == nil
      ? .demoCaption(String(localized: "不限"), result: String(localized: "都留着"))
      : .demoCaption(
        String(localized: "历史超过 \(ScreenshotTab.megabytesTitle(historyMegabytes))"),
        result: String(localized: "先删最旧的"))
    return StagePlainCanvas(caption: caption) {
      if let limit {
        DemoCapacityBar(
          fill: step >= 1 ? limit - 0.05 : min(0.97, limit + 0.12), limit: limit,
          trimming: step >= 1
        )
        .frame(maxWidth: 440)
      } else {
        DemoCapacityBar(fill: step >= 1 ? 0.9 : 0.55, showsLimit: false).frame(maxWidth: 440)
      }
    }
  }

  /// 打开截图历史：一扇窗口铺着截过的图，选中一张能再改标注、再钉一次
  private var historyOpenStage: some View {
    let caption: Text = .demoCaption(
      String(localized: "打开截图历史"), result: String(localized: "回头改标注、再钉一次"))
    return StagePlace {
      // 设置里那个按钮（指针按下去，窗口才出来）
      Image(systemName: "photo.on.rectangle")
        .font(.system(size: 11, weight: .medium))
        .foregroundStyle(Color(white: 0.3))
        .frame(width: 34, height: 20)
        .background(ThumbnailBlock(radius: 5))
        .opacity(step == 0 ? 1 : 0)
        .stageSpot { CGPoint(x: $0.width / 2 + 52, y: 66) }
      HistoryWindowSketch(selected: step >= 2 ? 1 : nil)
        .scaleEffect(step >= 1 ? 1 : 0.94)
        .opacity(step >= 1 ? 1 : 0)
        .stageSpot { CGPoint(x: $0.width / 2, y: 48) }
      StageCursor().stageSpot { size in
        step >= 2
          ? CGPoint(x: size.width / 2 - 16 + 5, y: 46 + 7) : CGPoint(x: size.width / 2 + 60, y: 74)
      }
      Self.caption(caption)
    }
  }

  /// 现在清空：历史一条不剩地落进废纸篓，右边存到文件夹里的那份不动
  private var historyClearStage: some View {
    let caption: Text = .demoCaption(
      String(localized: "现在清空"), result: String(localized: "历史全删，文件夹里的不动"))
    return StagePlainCanvas(caption: caption) {
      HStack(spacing: 16) {
        DemoTimeline(
          entries: ClipboardPreviewSketch.entries(dropping: 6, starred: []),
          shift: step >= 1 ? 1 : 0, showsCutoff: false
        )
        .frame(maxWidth: 360)
        Image(systemName: "folder.fill")
          .font(.system(size: 26))
          .symbolRenderingMode(.hierarchical)
          .foregroundStyle(Color(nsColor: .systemBlue))
          .overlay(alignment: .bottomTrailing) {
            Image(systemName: "checkmark.circle.fill")
              .font(.system(size: 11))
              .foregroundStyle(Style.brand)
              .background(Circle().fill(Color(nsColor: .controlBackgroundColor)).padding(1))
              .offset(x: 3, y: 2)
          }
          .padding(.trailing, 20)
      }
    }
  }
}

// MARK: 舞台上的小件

/// 一张截图：一块渐变（同截完图放哪的卡片），可以带几道白字
struct DemoShotFace: View {
  var radius: CGFloat = 3
  var lines = false

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: radius, style: .continuous)
    LinearGradient(colors: [.pink, .orange], startPoint: .topLeading, endPoint: .bottomTrailing)
      .overlay(alignment: .topLeading) {
        if lines {
          VStack(alignment: .leading, spacing: 3) {
            Capsule().fill(.white.opacity(0.95)).frame(width: 18, height: 2.5)
            Capsule().fill(.white.opacity(0.75)).frame(width: 12, height: 2.5)
          }
          .padding(5)
        }
      }
      .clipShape(shape)
      .shotCard(shape)
  }
}

/// 传到哪：白块里一朵云（S3）/ 一台服务器（WebDAV），底下一条进度；没设好时虚线框、符号淡、没有进度条
private struct UploadTargetSketch: View {
  let service: ShotUpload.Service
  let ready: Bool
  let progress: Double

  var body: some View {
    VStack(spacing: 5) {
      Image(systemName: service == .s3 ? "cloud.fill" : "server.rack")
        .font(.system(size: 18, weight: .medium))
        .foregroundStyle(.black.opacity(ready ? 0.55 : 0.22))
        .frame(width: 56, height: 36)
        .background(ThumbnailBlock(radius: 6))
        .overlay {
          if !ready {
            RoundedRectangle(cornerRadius: 6, style: .continuous)
              .strokeBorder(.black.opacity(0.3), style: StrokeStyle(lineWidth: 1, dash: [3, 2]))
          }
        }
      Capsule().fill(.black.opacity(0.12)).frame(width: 44, height: 3)
        .overlay(alignment: .leading) {
          Capsule().fill(Style.brand).frame(width: 44 * progress, height: 3)
        }
        .opacity(ready ? 1 : 0)
    }
  }
}

/// 拷进剪贴板的链接：一颗白胶囊，链接符号 + 照「链接拷贝成」写的一小段代码
private struct UploadLinkSketch: View {
  let text: String

  var body: some View {
    HStack(spacing: 4) {
      Image(systemName: "link")
        .font(.system(size: 9, weight: .semibold))
        .foregroundStyle(Style.brand)
      Text(verbatim: text)
        .font(.system(size: 10, design: .monospaced))
        .foregroundStyle(.black.opacity(0.7))
        .lineLimit(1)
        .fixedSize()
    }
    .padding(.horizontal, 8)
    .frame(height: 20)
    .background(ThumbnailBlock(radius: 10))
  }
}

/// 一扇摆着的窗口：标题栏三个点 + 几道字（白色圆角块，同缩略图的窗）
struct MiniWindowSketch: View {
  let size: CGSize

  var body: some View {
    VStack(alignment: .leading, spacing: 5) {
      HStack(spacing: 2.5) {
        ForEach(0..<3, id: \.self) { _ in Circle().fill(.black.opacity(0.16)).frame(width: 4) }
      }
      .padding(.bottom, 2)
      Capsule().fill(.black.opacity(0.22)).frame(width: size.width * 0.6, height: 3)
      Capsule().fill(.black.opacity(0.14)).frame(width: size.width * 0.45, height: 3)
      Capsule().fill(.black.opacity(0.14)).frame(width: size.width * 0.52, height: 3)
    }
    .padding(8)
    .frame(width: size.width, height: size.height, alignment: .topLeading)
    .background(ThumbnailBlock(radius: 5))
  }
}

/// 框选时的选区：品牌色 1 pt 框 + 四角的小把手；annotated = 里面画了一个方框；flash = 截下来那一下闪白
private struct ShotSelectionSketch: View {
  let size: CGSize
  var annotated = false
  var flash = false

  var body: some View {
    Rectangle()
      .fill(.white.opacity(flash ? 0.75 : 0.12))
      .overlay(Rectangle().strokeBorder(Style.brand, lineWidth: 1))
      .overlay {
        if annotated {
          RoundedRectangle(cornerRadius: 2, style: .continuous)
            .strokeBorder(Color(nsColor: .systemRed), lineWidth: 1.6)
            .frame(width: size.width * 0.45, height: size.height * 0.5)
            .offset(x: -size.width * 0.12, y: -2)
            .transition(.scale(scale: 0.6).combined(with: .opacity))
        }
      }
      .overlay {
        ForEach(0..<4, id: \.self) { corner in
          Circle().fill(.white).overlay(Circle().strokeBorder(Style.brand, lineWidth: 1))
            .frame(width: 5, height: 5)
            .offset(
              x: (corner % 2 == 0 ? -1 : 1) * size.width / 2,
              y: (corner < 2 ? -1 : 1) * size.height / 2)
        }
      }
      .frame(width: size.width, height: size.height)
  }
}

/// 选区底下的工具栏（深色胶囊，几种标注工具 + 拷贝）；activeTool = 亮着第几个
private struct ShotToolbarSketch: View {
  var activeTool: Int? = nil
  private static let tools = ["rectangle", "arrow.up.right", "pencil", "checkmark"]

  var body: some View {
    HStack(spacing: 3) {
      ForEach(Self.tools.indices, id: \.self) { index in
        Image(systemName: Self.tools[index])
          .font(.system(size: 7, weight: .semibold))
          .foregroundStyle(.white.opacity(activeTool == index ? 1 : 0.8))
          .frame(width: 18, height: 14)
          .background(
            Circle().fill(Style.brand.opacity(activeTool == index ? 1 : 0)).frame(width: 14))
      }
    }
    .padding(.horizontal, 4)
    .frame(height: 18)
    .background(Color(white: 0.16), in: Capsule())
  }
}

/// 拷贝下来的那一样：一张图（截图本身），或者一个文件（文稿符号 + 名字）
private struct ShotPasteItem: View {
  enum Kind { case image, file }
  let kind: Kind
  /// 选区里那一张（大）还是拷进剪贴板后的小样
  var large = false

  var body: some View {
    switch kind {
    case .image:
      DemoShotFace(radius: 3, lines: true)
        .frame(width: large ? 80 : 44, height: large ? 46 : 26)
    case .file:
      HStack(spacing: 4) {
        Image(systemName: "doc.fill")
          .font(.system(size: 15))
          .foregroundStyle(Color(white: 0.6))
          .overlay {
            RoundedRectangle(cornerRadius: 1, style: .continuous)
              .fill(LinearGradient(colors: [.pink, .orange], startPoint: .top, endPoint: .bottom))
              .frame(width: 6, height: 5)
              .offset(y: 2)
          }
        VStack(alignment: .leading, spacing: 3) {
          Capsule().fill(.black.opacity(0.4)).frame(width: 24, height: 2.5)
          Capsule().fill(.black.opacity(0.2)).frame(width: 14, height: 2.5)
        }
      }
      .padding(.horizontal, 6)
      .frame(height: 26)
      .background(ThumbnailBlock(radius: 5))
    }
  }
}

/// 一扇聊天窗口：两条消息气泡，粘进来的那一样排在最下面靠右
private struct ChatWindowSketch: View {
  var pasted: ShotPasteItem.Kind?

  var body: some View {
    VStack(alignment: .leading, spacing: 5) {
      HStack(spacing: 2.5) {
        ForEach(0..<3, id: \.self) { _ in Circle().fill(.black.opacity(0.16)).frame(width: 4) }
      }
      Capsule().fill(.black.opacity(0.1)).frame(width: 60, height: 9)
      Capsule().fill(Style.brand.opacity(0.3)).frame(width: 48, height: 9)
        .frame(maxWidth: .infinity, alignment: .trailing)
      Spacer(minLength: 0)
      if let pasted {
        ShotPasteItem(kind: pasted)
          .frame(maxWidth: .infinity, alignment: .trailing)
          .transition(.scale(scale: 0.8, anchor: .bottomTrailing).combined(with: .opacity))
      }
    }
    .padding(8)
    .frame(width: 150, height: 84, alignment: .topLeading)
    .background(ThumbnailBlock(radius: 5))
  }
}

/// 菜单栏上认的那一段：左边几个菜单、正中刘海、右边几个图标，叫晾衣绳的那一段亮出品牌色
/// （刘海左边 / 右边 / 除了刘海的整条；不用时不亮）
private struct MenuBarZoneSketch: View {
  let zone: Prefs.ClotheslineReveal

  /// 刘海占菜单栏的哪一截（几分之几）
  static let notch: ClosedRange<CGFloat> = 0.44...0.56

  /// 指针停在哪（几分之几）：认的那一段里（舞台取位置的闭包是 @Sendable，纯函数 nonisolated）
  nonisolated static func hover(_ zone: Prefs.ClotheslineReveal) -> CGFloat {
    switch zone {
    case .left, .off: 0.3
    case .right, .whole: 0.72
    }
  }

  var body: some View {
    HStack(spacing: 0) {
      HStack(spacing: 6) {
        ForEach([14.0, 18, 12, 16].indices, id: \.self) { index in
          Capsule().fill(.black.opacity(0.35)).frame(width: [14.0, 18, 12, 16][index], height: 2.5)
        }
      }
      .padding(.leading, 10)
      Spacer(minLength: 0)
      HStack(spacing: 6) {
        ForEach(0..<3, id: \.self) { _ in Circle().fill(.black.opacity(0.4)).frame(width: 4) }
      }
      .padding(.trailing, 10)
    }
    .frame(height: 7)
    .background(alignment: .center) {
      GeometryReader { proxy in
        let width = proxy.size.width
        let (start, end): (CGFloat, CGFloat) =
          switch zone {
          case .left: (0, width * Self.notch.lowerBound)
          case .right: (width * Self.notch.upperBound, width)
          case .whole: (0, width)
          case .off: (width / 2, width / 2)
          }
        Rectangle().fill(Style.brand.opacity(0.5))
          .frame(width: end - start, height: 7)
          .offset(x: start)
        // 刘海：盖在亮的那一段上（「整条」也不算它）
        UnevenRoundedRectangle(bottomLeadingRadius: 2, bottomTrailingRadius: 2, style: .continuous)
          .fill(.black)
          .frame(width: width * (Self.notch.upperBound - Self.notch.lowerBound), height: 7)
          .offset(x: width * Self.notch.lowerBound)
      }
    }
  }
}

/// 晾衣绳：一根静止的悬链线，三个品牌色夹子各夹一张截图（不跑物理）
struct ClotheslineSketch: View {
  let width: CGFloat
  private static let sag: CGFloat = 8

  var body: some View {
    ZStack(alignment: .topLeading) {
      RopeShape(sag: Self.sag)
        .stroke(Color.primary.opacity(0.55), lineWidth: 1)
        .frame(width: width, height: 2 * Self.sag)
      ForEach([0.25, 0.5, 0.75].indices, id: \.self) { index in
        let fraction = [0.25, 0.5, 0.75][index]
        let y = 2 * Self.sag * 2 * fraction * (1 - fraction)
        VStack(spacing: -1) {
          Capsule(style: .circular).fill(Style.brand).frame(width: 3, height: 6)
          DemoShotFace(radius: 2, lines: true).frame(width: 34, height: 22)
            .rotationEffect(.degrees([-4.0, 2, 5][index]), anchor: .top)
        }
        .offset(x: width * fraction - 17, y: y - 2)
      }
    }
    .frame(width: width, height: 2 * Self.sag + 26, alignment: .topLeading)
  }
}

/// 绳子：两端一样高、中间垂下 sag 的二次曲线
nonisolated private struct RopeShape: Shape {
  let sag: CGFloat

  func path(in rect: CGRect) -> Path {
    Path { path in
      path.move(to: CGPoint(x: rect.minX, y: rect.minY))
      path.addQuadCurve(
        to: CGPoint(x: rect.maxX, y: rect.minY),
        control: CGPoint(x: rect.midX, y: rect.minY + 2 * sag))
    }
  }
}

/// 认元素用的一扇窗口：左边侧栏，右边一块网页（一张图 + 几道字），右下角一个按钮；highlight = 框出的那一块
private struct ElementWindowSketch: View {
  nonisolated enum Part { case window, sidebar, content, image }

  var highlight: Part?
  /// 框出的那一块淡淡染色（关着「框选时保持屏幕原色」时）
  var tinted = true

  static let size = CGSize(width: 210, height: 78)

  /// 各块在窗口里的位置（左上原点）
  static func frame(_ part: Part) -> CGRect {
    switch part {
    case .window: CGRect(origin: .zero, size: size)
    case .sidebar: CGRect(x: 2, y: 13, width: 46, height: 63)
    case .content: CGRect(x: 52, y: 13, width: 156, height: 63)
    case .image: CGRect(x: 60, y: 19, width: 58, height: 34)
    }
  }

  /// 指针停在哪一块时的位置（窗口里，左上原点）
  nonisolated static func pointer(on part: Part) -> CGPoint {
    switch part {
    case .sidebar: CGPoint(x: 24, y: 38)
    default: CGPoint(x: 90, y: 34)
    }
  }

  var body: some View {
    ZStack(alignment: .topLeading) {
      ThumbnailBlock(radius: 5)
      HStack(spacing: 2.5) {
        ForEach(0..<3, id: \.self) { _ in Circle().fill(.black.opacity(0.16)).frame(width: 4) }
      }
      .offset(x: 7, y: 4)
      // 侧栏
      VStack(alignment: .leading, spacing: 6) {
        ForEach([30.0, 24, 28].indices, id: \.self) { index in
          Capsule().fill(.black.opacity(0.22)).frame(width: [30.0, 24, 28][index], height: 3)
        }
      }
      .padding(8)
      .frame(width: 50, height: 65, alignment: .topLeading)
      .background(Color.black.opacity(0.05))
      .offset(y: 13)
      // 网页：一张图 + 几道字 + 一个按钮
      LinearGradient(
        colors: [Style.Family.url.opacity(0.7), Style.Family.clipboard.opacity(0.6)],
        startPoint: .topLeading, endPoint: .bottomTrailing
      )
      .clipShape(RoundedRectangle(cornerRadius: 3, style: .continuous))
      .frame(width: 50, height: 28)
      .offset(x: 64, y: 22)
      VStack(alignment: .leading, spacing: 5) {
        Capsule().fill(.black.opacity(0.22)).frame(width: 60, height: 3)
        Capsule().fill(.black.opacity(0.14)).frame(width: 74, height: 3)
        Capsule().fill(.black.opacity(0.14)).frame(width: 50, height: 3)
      }
      .offset(x: 124, y: 24)
      Capsule().fill(Style.brand.opacity(0.85)).frame(width: 34, height: 10)
        .offset(x: 164, y: 60)
      if let highlight {
        let frame = Self.frame(highlight)
        RoundedRectangle(cornerRadius: highlight == .window ? 5 : 3, style: .continuous)
          .fill(Style.brand.opacity(tinted ? 0.16 : 0))
          .overlay(
            RoundedRectangle(cornerRadius: highlight == .window ? 5 : 3, style: .continuous)
              .strokeBorder(Style.brand, lineWidth: 1.5)
          )
          .frame(width: frame.width, height: frame.height)
          .offset(x: frame.minX, y: frame.minY)
          .transition(.opacity)
      }
    }
    .frame(width: Self.size.width, height: Self.size.height, alignment: .topLeading)
  }
}

/// 一扇带几块颜色的窗口（看屏幕压没压暗、染没染色）
private struct SwatchWindowSketch: View {
  private static let colors: [NSColor] = [.systemRed, .systemYellow, .systemGreen, .systemBlue]

  var body: some View {
    HStack(spacing: 10) {
      ForEach(Self.colors.indices, id: \.self) { index in
        Circle().fill(Color(nsColor: Self.colors[index])).frame(width: 18, height: 18)
      }
    }
    .frame(width: 190, height: 76)
    .background(ThumbnailBlock(radius: 5))
  }
}

/// 整块舞台铺一层暗色，正中挖掉选区那一块（选区外压暗）
nonisolated private struct DimWithHole: Shape {
  let hole: CGSize
  let centerY: CGFloat

  func path(in rect: CGRect) -> Path {
    var path = Path(rect)
    path.addRect(
      CGRect(
        x: rect.midX - hole.width / 2, y: rect.minY + centerY - hole.height / 2, width: hole.width,
        height: hole.height))
    return path
  }
}

/// 框选开始时指针变成的十字
private struct CrosshairSketch: View {
  var body: some View {
    ZStack {
      Rectangle().fill(.black.opacity(0.75)).frame(width: 18, height: 1)
      Rectangle().fill(.black.opacity(0.75)).frame(width: 1, height: 18)
    }
    .shadow(color: .white, radius: 0.5)
  }
}

/// 框选时底下那条操作提示：拖动框选、单击选中、双击拷贝（深色胶囊，几个符号 + 一道字）
private struct SelectionHintSketch: View {
  private static let symbols = ["rectangle.dashed", "cursorarrow.click", "cursorarrow.click.2"]

  var body: some View {
    HStack(spacing: 10) {
      ForEach(Self.symbols, id: \.self) { symbol in
        HStack(spacing: 4) {
          Image(systemName: symbol).font(.system(size: 8, weight: .semibold))
          Capsule().fill(.white.opacity(0.6)).frame(width: 22, height: 2.5)
        }
      }
    }
    .foregroundStyle(.white)
    .padding(.horizontal, 10)
    .frame(height: 20)
    .background(.black.opacity(0.72), in: Capsule())
  }
}

/// 桌面右边那一列图标（文件夹、文稿、图片，各带一道名字）
private struct DesktopIconsSketch: View {
  private static let icons: [(String, Color)] = [
    ("folder.fill", Color(nsColor: .systemBlue)), ("doc.fill", .white),
    ("photo.fill", Color(nsColor: .systemTeal)),
  ]

  var body: some View {
    VStack(spacing: 6) {
      ForEach(Self.icons.indices, id: \.self) { index in
        VStack(spacing: 2) {
          Image(systemName: Self.icons[index].0)
            .font(.system(size: 14))
            .foregroundStyle(Self.icons[index].1)
            .shadow(color: .black.opacity(0.2), radius: 1, y: 0.5)
          Capsule().fill(.white.opacity(0.85)).frame(width: 18, height: 2.5)
        }
      }
    }
  }
}

/// 截图历史那一排：最新的在最前面；keeps 关着时一排虚线空位，新截的那张闪一下就没了
private struct HistoryStripSketch: View {
  let keeps: Bool
  let added: Bool

  var body: some View {
    HStack(spacing: 8) {
      // 新截的那一张
      DemoShotFace(radius: 3, lines: true)
        .frame(width: 46, height: 30)
        .opacity(added ? 0 : 1)
        .scaleEffect(added ? 0.8 : 1)
        .frame(width: 50)
      Image(systemName: "arrow.right")
        .font(.system(size: 11, weight: .semibold))
        .foregroundStyle(.secondary)
      HStack(spacing: 6) {
        if keeps {
          if added {
            DemoShotFace(radius: 3, lines: true).frame(width: 46, height: 30)
              .overlay(
                RoundedRectangle(cornerRadius: 3, style: .continuous).strokeBorder(
                  Style.brand, lineWidth: 1.2)
              )
              .transition(.move(edge: .leading).combined(with: .opacity))
          }
          ForEach(0..<(added ? 3 : 4), id: \.self) { _ in
            DemoShotFace(radius: 3).frame(width: 46, height: 30).opacity(0.75)
          }
        } else {
          ForEach(0..<4, id: \.self) { _ in
            RoundedRectangle(cornerRadius: 3, style: .continuous)
              .strokeBorder(
                Color.secondary.opacity(0.5), style: StrokeStyle(lineWidth: 1, dash: [3, 2.5])
              )
              .frame(width: 46, height: 30)
          }
        }
      }
      .frame(width: 4 * 46 + 3 * 6, alignment: .leading)
      .clipped()
    }
  }
}

/// 截图历史的窗口：两排截过的图，selected = 选中第几张（品牌色一圈 + 钉图的图钉）
private struct HistoryWindowSketch: View {
  var selected: Int?
  private static let tints: [[Color]] = [
    [.pink, .orange], [Color(nsColor: .systemBlue), Color(nsColor: .systemTeal)],
    [Color(nsColor: .systemPurple), .pink],
    [Color(nsColor: .systemGreen), Color(nsColor: .systemTeal)],
  ]

  var body: some View {
    VStack(alignment: .leading, spacing: 5) {
      HStack(spacing: 2.5) {
        ForEach(0..<3, id: \.self) { _ in Circle().fill(.black.opacity(0.16)).frame(width: 4) }
      }
      ForEach(0..<2, id: \.self) { row in
        HStack(spacing: 5) {
          ForEach(0..<4, id: \.self) { column in
            let index = row * 4 + column
            let tint = Self.tints[index % Self.tints.count]
            LinearGradient(colors: tint, startPoint: .topLeading, endPoint: .bottomTrailing)
              .frame(width: 34, height: 22)
              .clipShape(RoundedRectangle(cornerRadius: 2, style: .continuous))
              .padding(1.5)
              .overlay {
                if selected == index {
                  RoundedRectangle(cornerRadius: 3, style: .continuous)
                    .strokeBorder(Style.brand, lineWidth: 1.5)
                }
              }
              .overlay(alignment: .topTrailing) {
                if selected == index {
                  Image(systemName: "pin.fill")
                    .font(.system(size: 7, weight: .bold))
                    .foregroundStyle(Style.onBrand)
                    .frame(width: 12, height: 12)
                    .background(Circle().fill(Style.brand))
                    .offset(x: 4, y: -4)
                }
              }
          }
        }
      }
    }
    .padding(8)
    .background(ThumbnailBlock(radius: 6))
  }
}

// MARK: 缩略图（ThumbnailRow 里的）

/// 识字：拷贝全部文字（整段都选上）/ 在图上选字（只选中一句，指针拖着）
struct PicksTextThumbnail: View {
  let picks: Bool
  private static let widths: [CGFloat] = [30, 36, 22]

  var body: some View {
    ThumbnailDesk {
      ThumbnailBlock().frame(width: 46, height: 30).offset(x: 13, y: 10)
      VStack(alignment: .leading, spacing: 4) {
        ForEach(Self.widths.indices, id: \.self) { index in
          let lit = !picks || index == 1
          Capsule().fill(Color(white: 0.3)).frame(width: Self.widths[index], height: 2.5)
            .padding(.horizontal, 1.5)
            .padding(.vertical, 1)
            .background(
              RoundedRectangle(cornerRadius: 1, style: .continuous)
                .fill(Style.brand.opacity(lit ? 0.4 : 0)))
        }
      }
      .offset(x: 17, y: 14)
      if picks {
        ThumbnailCursor().offset(x: 54, y: 24)
      }
    }
  }
}

/// 窗口截图带阴影：截出来的图（虚线）比窗口大一圈、带阴影和透明边 / 和窗口一样大、直角裁下
struct WindowShadowThumbnail: View {
  let shadow: Bool

  var body: some View {
    ThumbnailDesk {
      ThumbnailBlock(radius: shadow ? 4 : 1)
        .shadow(color: .black.opacity(shadow ? 0.45 : 0), radius: 4, y: 2)
        .frame(width: 36, height: 22)
        .offset(x: 18, y: 13)
      RoundedRectangle(cornerRadius: 1.5, style: .continuous)
        .strokeBorder(
          Color.white.opacity(0.95), style: StrokeStyle(lineWidth: 0.8, dash: [2, 1.5])
        )
        .frame(width: shadow ? 52 : 38, height: shadow ? 36 : 24)
        .offset(x: shadow ? 10 : 17, y: shadow ? 7 : 12)
    }
  }
}

/// 截图圆角：滑块旁边那张小图，四角跟着滑块变圆（拖到最左是直角）
struct CornerRadiusThumbnail: View {
  let radius: Double
  @Environment(\.colorScheme) private var colorScheme

  static let size = CGSize(width: 48, height: 30)

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: Style.Radius.control, style: .continuous)
    ZStack {
      LinearGradient(
        colors: AppearanceThumbnail.wallpaper(dark: colorScheme == .dark), startPoint: .top,
        endPoint: .bottom)
      LinearGradient(colors: [.pink, .orange], startPoint: .topLeading, endPoint: .bottomTrailing)
        .clipShape(RoundedRectangle(cornerRadius: radius * 0.4, style: .continuous))
        .frame(width: 32, height: 20)
        .shadow(color: .black.opacity(0.2), radius: 1.5, y: 1)
    }
    .frame(width: Self.size.width, height: Self.size.height)
    .clipShape(shape)
    .overlay(shape.hairlineBorder())
    .animation(Style.Curve.follow, value: radius)
    .accessibilityHidden(true)
  }
}

// MARK: ⓘ 弹出框里的（「高级…」）

/// 透明的地方：灰白相间的小格子（存成 PNG 时截图四角透明）
nonisolated private struct CheckerShape: Shape {
  var cell: CGFloat = 3

  func path(in rect: CGRect) -> Path {
    var path = Path()
    let columns = Int((rect.width / cell).rounded(.up))
    let rows = Int((rect.height / cell).rounded(.up))
    for row in 0..<rows {
      for column in 0..<columns where (row + column) % 2 == 0 {
        path.addRect(
          CGRect(
            x: rect.minX + CGFloat(column) * cell, y: rect.minY + CGFloat(row) * cell, width: cell,
            height: cell))
      }
    }
    return path
  }
}

/// 存成 JPG：左边 PNG（四角透明、文件大），右边 JPG（透明处铺白、文件小）；选着的那一边亮
struct ShotFormatDemo: View {
  let jpeg: Bool
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 1, staged: staged) { step in
      let caption: Text =
        jpeg
        ? .demoCaption(String(localized: "存成 JPG"), result: String(localized: "文件小，透明处铺白"))
        : .demoCaption(String(localized: "存成 PNG"), result: String(localized: "四角透明，文件大一些"))
      StagePlainCanvas(caption: caption) {
        DemoCompareFrame(
          selected: jpeg ? .right : .left, leftMeter: step >= 1 ? 0.85 : 0.05,
          rightMeter: step >= 1 ? 0.32 : 0.05
        ) {
          sample(transparent: true)
        } right: {
          sample(transparent: false)
        }
      }
    }
  }

  private func sample(transparent: Bool) -> some View {
    ZStack {
      if transparent {
        Color.white
        CheckerShape().fill(Color(white: 0.82))
      } else {
        Color.white
      }
      LinearGradient(colors: [.pink, .orange], startPoint: .topLeading, endPoint: .bottomTrailing)
        .clipShape(RoundedRectangle(cornerRadius: 13, style: .continuous))
    }
    .frame(width: 66, height: 38)
    .overlay(Rectangle().strokeBorder(Color.secondary.opacity(0.35), lineWidth: 0.5))
  }
}

/// Retina 屏按 1 倍大小存：左边原样（字清楚、文件大），右边长宽减半（小一圈、字略糊、文件小）
struct ShotScaleDemo: View {
  let oneX: Bool
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 1, staged: staged) { step in
      let caption: Text =
        oneX
        ? .demoCaption(String(localized: "按 1 倍存"), result: String(localized: "长宽减半，文件小"))
        : .demoCaption(String(localized: "按原样存"), result: String(localized: "清楚，文件大"))
      StagePlainCanvas(caption: caption) {
        DemoCompareFrame(
          selected: oneX ? .right : .left, leftMeter: step >= 1 ? 0.85 : 0.05,
          rightMeter: step >= 1 ? 0.25 : 0.05
        ) {
          SharpnessSample(scale: 1)
        } right: {
          SharpnessSample(scale: 0.5, soft: true)
        }
      }
    }
  }
}

/// 一块有几行字、一个圆的小图（比清楚不清楚用）；scale = 按多大画，soft = 画糊的那一版（字粗、淡、边缘化开——不用 .blur：
/// 屏外截图画不出模糊滤镜，那样两边看着一样）
struct SharpnessSample: View {
  var scale: CGFloat = 1
  var soft = false

  var body: some View {
    let line = soft ? 2.2 : 1.0
    HStack(alignment: .top, spacing: 6 * scale) {
      Circle()
        .fill(
          soft
            ? AnyShapeStyle(
              RadialGradient(
                colors: [Style.brand, Style.brand.opacity(0)], center: .center,
                startRadius: 2 * scale, endRadius: 7.5 * scale))
            : AnyShapeStyle(Style.brand)
        )
        .frame(width: (soft ? 15 : 12) * scale, height: (soft ? 15 : 12) * scale)
        .padding((soft ? -1.5 : 0) * scale)
      VStack(alignment: .leading, spacing: 4 * scale) {
        Capsule().fill(.black.opacity(soft ? 0.3 : 0.7))
          .frame(width: 34 * scale, height: 2 * scale * line)
        Capsule().fill(.black.opacity(soft ? 0.2 : 0.45))
          .frame(width: 26 * scale, height: 1.5 * scale * line)
        Capsule().fill(.black.opacity(soft ? 0.2 : 0.45))
          .frame(width: 30 * scale, height: 1.5 * scale * line)
      }
    }
    .padding(6 * scale)
    .frame(width: 64 * scale, height: 36 * scale, alignment: .topLeading)
    .background(Color.white, in: RoundedRectangle(cornerRadius: 3 * scale, style: .continuous))
    .overlay(
      RoundedRectangle(cornerRadius: 3 * scale, style: .continuous)
        .strokeBorder(Color.secondary.opacity(0.35), lineWidth: 0.5))
  }
}

/// 延时截图倒数：一扇窗口里开着一个菜单，右边一圈倒数；数完冻结屏幕、开始框选，菜单照样在
struct ShotDelayDemo: View {
  let seconds: Int
  var staged: Int? = nil

  /// 每一步停多久（毫秒）：倒数一格一格走，框好了停久一点
  private static func pause(after step: Int) -> Int { step == 3 ? 1600 : 900 }

  var body: some View {
    DemoStepper(last: 3, delay: Self.pause, staged: staged) { step in
      let remaining = [seconds, (seconds * 2 + 2) / 3, (seconds + 2) / 3, 0][min(step, 3)]
      StagePlainCanvas(
        caption: .demoCaption(
          String(localized: "数完 \(seconds) 秒"), result: String(localized: "冻结屏幕，菜单也截得到"))
      ) {
        HStack(spacing: 22) {
          // 开着的菜单：四行，第二行选中
          VStack(alignment: .leading, spacing: 2) {
            ForEach(0..<4, id: \.self) { row in
              Capsule().fill(row == 1 ? Style.onBrand : .primary.opacity(0.35))
                .frame(width: row == 1 ? 40 : 34, height: 2.5)
                .padding(.horizontal, 6)
                .frame(width: 62, height: 10, alignment: .leading)
                .background(
                  RoundedRectangle(cornerRadius: 2.5, style: .continuous)
                    .fill(Style.brand.opacity(row == 1 ? 1 : 0)))
            }
          }
          .padding(4)
          .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 5, style: .continuous))
          .shadow(color: .black.opacity(0.2), radius: 3, y: 1)
          .padding(4)
          .overlay {
            Rectangle().strokeBorder(Style.brand, lineWidth: 1).opacity(step >= 3 ? 1 : 0)
          }
          ZStack {
            Circle().stroke(Color.primary.opacity(0.12), lineWidth: 3)
            Circle().trim(from: 0, to: CGFloat(step) / 3)
              .stroke(Style.brand, style: StrokeStyle(lineWidth: 3, lineCap: .round))
              .rotationEffect(.degrees(-90))
            if remaining > 0 {
              Text(verbatim: "\(remaining)")
                .font(.system(size: 15, weight: .semibold, design: .rounded).monospacedDigit())
                .contentTransition(.opacity)  // 不用 numericText：演示循环播，字形缓存只涨不回（Whisker §8）
            } else {
              Image(systemName: "viewfinder")
                .font(.system(size: 14, weight: .semibold))
                .foregroundStyle(Style.brand)
            }
          }
          .frame(width: 38, height: 38)
        }
      }
    }
  }
}

/// 叫出晾衣绳前停多久：指针停在菜单栏正中，一圈走满（停的那么久）绳子才滑下来；用不上时只停着、不出来
struct ClotheslineDelayDemo: View {
  let delay: Double
  /// 选了晾衣绳、也没选「不用悬停」（不然这一行是灰的）
  let enabled: Bool
  /// 「叫出晾衣绳」选的那一段：菜单栏上亮哪截、指针停在哪
  var zone = Prefs.ClotheslineReveal.left
  var staged: Int? = nil

  /// 每一步停多久（毫秒）：指针停到菜单栏后照设置等那么久（多 0.3 s 看清那一圈走满）
  private func pause(after step: Int) -> Int {
    switch step {
    case 1: Int(delay * 1000) + 300
    case 3: 1600
    default: 900
    }
  }

  var body: some View {
    DemoStepper(last: 3, delay: pause, staged: staged) { step in
      let caption: Text =
        enabled
        ? .demoCaption(
          String(localized: "停住 \(delay.formatted()) 秒"), result: String(localized: "晾衣绳滑下来"))
        : .demoCaption(String(localized: "叫出晾衣绳"), result: nil, unset: .off)
      StagePlainCanvas(caption: caption) {
        ZStack(alignment: .top) {
          // 菜单栏：亮出认的那一段，正中是刘海
          Rectangle().fill(.primary.opacity(0.08)).frame(height: 9)
          GeometryReader { proxy in
            let width = proxy.size.width
            let notch = MenuBarZoneSketch.notch
            let (start, end): (CGFloat, CGFloat) =
              switch zone {
              case .left, .off: (0, width * notch.lowerBound)
              case .right: (width * notch.upperBound, width)
              case .whole: (0, width)
              }
            Rectangle().fill(Style.brand.opacity(enabled ? 0.35 : 0))
              .frame(width: end - start, height: 9).offset(x: start)
            UnevenRoundedRectangle(
              bottomLeadingRadius: 2, bottomTrailingRadius: 2, style: .continuous
            )
            .fill(.black)
            .frame(width: width * (notch.upperBound - notch.lowerBound), height: 9)
            .offset(x: width * notch.lowerBound)
          }
          .frame(height: 9)
          if enabled, step >= 3 {
            ClotheslineSketch(width: 200)
              .padding(.top, 10)
              .transition(.move(edge: .top).combined(with: .opacity))
          }
          // 指针和它旁边那一圈（停够了就走满）
          HStack(alignment: .top, spacing: 3) {
            StageCursor()
            Circle().trim(from: 0, to: enabled && step >= 2 ? 1 : 0)
              .stroke(Style.brand, style: StrokeStyle(lineWidth: 2, lineCap: .round))
              .rotationEffect(.degrees(-90))
              .frame(width: 10, height: 10)
              .opacity(enabled && step >= 1 && step < 3 ? 1 : 0)
          }
          .offset(x: 6, y: step == 0 ? 40 : 2)
          .frame(maxWidth: .infinity, alignment: .leading)
          .padding(.leading, 230 * MenuBarZoneSketch.hover(zone))
        }
        // 菜单栏贴着顶：绳子没出来时也不往中间跑
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .top)
        .clipped()
      }
    }
  }
}

/// 钉图上的字可以直接选：开着时在钉图上拖是选字、⌘C 拷贝；关着时拖是挪动钉图
struct PinTextDemo: View {
  let on: Bool
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 2, staged: staged) { step in
      let caption: Text =
        on
        ? .demoCaption(String(localized: "在钉图上拖"), result: String(localized: "选中文字，⌘C 拷贝"))
        : .demoCaption(String(localized: "在钉图上拖"), result: String(localized: "挪动钉图"))
      let moved = !on && step >= 1
      StagePlainCanvas(caption: caption) {
        HStack(spacing: 16) {
          ZStack(alignment: .topLeading) {
            VStack(alignment: .leading, spacing: 6) {
              ForEach([58.0, 70, 44].indices, id: \.self) { index in
                Capsule().fill(.black.opacity(0.55)).frame(width: [58.0, 70, 44][index], height: 3)
                  .padding(.horizontal, 2)
                  .padding(.vertical, 1.5)
                  .background(
                    RoundedRectangle(cornerRadius: 1.5, style: .continuous)
                      .fill(Style.brand.opacity(on && step >= 1 && index < 2 ? 0.4 : 0)))
              }
            }
            .padding(10)
            .frame(width: 100, height: 56, alignment: .topLeading)
            .background(Color.white, in: RoundedRectangle(cornerRadius: 4, style: .continuous))
            .shotCard(RoundedRectangle(cornerRadius: 4, style: .continuous))
            StageCursor().offset(x: step >= 1 && on ? 80 : 12, y: step >= 1 && on ? 22 : 8)
          }
          .offset(x: moved ? 26 : 0, y: moved ? 4 : 0)
          if on {
            DemoKeyCombo(keys: ["⌘", "C"], held: step >= 2, lit: step >= 2)
              .scaleEffect(0.85)
          }
        }
      }
    }
  }
}

/// 空闲时释放识字模型：面板收起、过两分钟，内存条缩下去（关着时一直这么高）
struct ReleaseOCRDemo: View {
  let on: Bool
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 2, staged: staged) { step in
      let caption: Text =
        on
        ? .demoCaption(String(localized: "收起两分钟后"), result: String(localized: "释放识字模型"))
        : .demoCaption(String(localized: "空闲时"), result: String(localized: "模型留着，识字快一点"))
      let fill = on && step >= 2 ? 0.18 : 0.72
      StagePlainCanvas(caption: caption) {
        HStack(spacing: 14) {
          Image(systemName: "text.viewfinder")
            .font(.system(size: 18, weight: .medium))
            .foregroundStyle(step >= 1 ? AnyShapeStyle(.tertiary) : AnyShapeStyle(Style.brand))
          Image(systemName: "timer")
            .font(.system(size: 14, weight: .semibold))
            .foregroundStyle(step >= 1 ? AnyShapeStyle(Style.brand) : AnyShapeStyle(.tertiary))
          HStack(spacing: 6) {
            Image(systemName: "memorychip")
              .font(.system(size: 14))
              .foregroundStyle(.secondary)
            Capsule().fill(Color.primary.opacity(0.1))
              .frame(width: 110, height: 12)
              .overlay(alignment: .leading) {
                Capsule().fill(on && step >= 2 ? Style.brand : Color.secondary.opacity(0.6))
                  .frame(width: 110 * fill, height: 12)
              }
              .animation(Style.Motion.glide.curve, value: fill)
          }
        }
      }
    }
  }
}
