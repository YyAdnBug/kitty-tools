// 设置 › 通用的几个子页在右边演示窗格里的场景（2026-12-18 改右侧窗格；GeneralPane 的 extension，菜单栏子页和外面那一页在
// GeneralPane.swift）：
// - 其他 App 发来的提示：左下角终端里打一行 open "kittytools://notify?…"，刘海上冒出那一条（来源是命令行；停在名单里的某个 App 上
//   换成它，不允许的不再显示）；提示音那一行是提示旁边的喇叭；怎么发描的是那一行网址
// - 权限：一扇缩小的「系统设置 › 隐私与安全性」，左边四种授权、右边列着 Kitty Tools 和它的开关；停在哪一行选中哪一种
// - 同步：两台 Mac 和中间 iCloud 云盘里的同步文件夹，屏幕上同一张卡（停在哪一类换成那一类）；其他电脑描右边那一台
// - 备份与导出导入：访达里的 backups 文件夹（每天一份「Kitty Tools 自动备份 日期.json」，留 7 份）、导出的那一个文件、
//   另存的那一份；每天自动备份停在行上循环演今天这份滑进来、最旧的那份去掉
// 一切是摆出来的：不读系统的授权、不碰同步文件夹和备份、不发网址、不放声音、不写偏好。

import SwiftUI
import UniformTypeIdentifiers

extension GeneralPane {
  static func subpagePoint(_ item: SettingsItem?, detail: String?) -> PanePoint? {
    switch item {
    case .generalExternalNotices?:
      if detail != nil {
        return PanePoint(
          spot: Spot.notice, tag: "这个 App", note: "允许的照常弹出；关掉的不再显示，右键移除，下次发来时再问。")
      }
      return PanePoint(
        spot: Spot.notice, tag: "外来的提示", note: "脚本、AI 工具跑完或出错时，能把提示推到屏幕顶上；每个 App 第一次发来时先问你。")
    case .generalExternalSound?:
      return PanePoint(spot: Spot.sound, tag: "提示音", note: "网址里带 sound=1 的提示才响这一声。")
    case .generalExternalFormat?:
      return PanePoint(
        spot: Spot.command, tag: "网址", note: "打开一个这样的网址就是发一条提示：title 必填，别的都可以不写。")
    case .generalAccessibility?:
      return PanePoint(spot: Spot.grant, tag: "Kitty Tools", note: "粘贴回原 App、划词翻译、截图认窗口里的元素这些要它。")
    case .generalScreenRecording?:
      return PanePoint(
        spot: Spot.grant, tag: "Kitty Tools", note: "截图、录屏、识字、程序坞预览的缩略图要它；给了以后可能要重新打开 App。")
    case .generalMicrophone?:
      return PanePoint(spot: Spot.grant, tag: "Kitty Tools", note: "录屏、录音时录下你的声音；第一次用到时才问。")
    case .generalClipboardAccess?:
      return PanePoint(
        spot: Spot.grant, tag: "Kitty Tools", note: "后台记录剪贴板历史、展开片段要它；在系统设置里改成「始终允许」。")
    case .generalSync?:
      if let detail {
        return PanePoint(
          spot: Spot.card, tag: "\(syncTitle(detail))", note: "勾上的这一类在几台 Mac 之间保持一样；取消只是不再同步它。")
      }
      return PanePoint(
        spot: Spot.folder, tag: "同步文件夹",
        note: "选一个 iCloud 云盘里的文件夹（或连 WebDAV），几台 Mac 勾上的几类就保持一样。")
    case .generalSyncPeers?:
      return PanePoint(spot: Spot.peer, tag: "其他电脑", note: "用同一个文件夹同步的别的 Mac，和它们上次有改动的时候。")
    case .generalTransfer?:
      return PanePoint(
        spot: Spot.file, tag: "一个文件", note: "设置、快捷键、片段与收藏、便签存成一个文件，换电脑、重装后导回来。")
    case .generalBackup?:
      return PanePoint(
        spot: Spot.list, tag: "每天一份", note: "每天在这台 Mac 上存一份，留最近 7 份；不含密钥。", beats: [900, 2200])
    case .generalRestore?:
      return PanePoint(
        spot: Spot.row, tag: "那天的备份", note: "挑一份走导入：设置和快捷键换回那天的样子，片段、收藏只把没有的加回来。")
    case .generalMirror?:
      return PanePoint(spot: Spot.mirror, tag: "另存的一份", note: "每天那份也存一份到你选的文件夹（比如云盘里）；文件不加密。")
    default: return nil
    }
  }

  // MARK: 其他 App 发来的提示

  /// 停在名单里的哪个来源上（nil = 命令行）
  private var source: PublicLinks.Source? {
    guard item == .generalExternalNotices, let detail else { return nil }
    return PublicLinks.decode(sourcesData).first { $0.key == detail }
  }

  /// 刘海上那一条：总开关关着、这个来源不允许时不出来
  private var externalNotice: Island.Content? {
    guard externalOn, source?.allowed ?? true else { return nil }
    let icon = source?.path.map { NSWorkspace.shared.icon(forFile: $0) }
    // 字是那个脚本自己发的（同终端里那一行网址），不翻
    var content = Island.Content(
      title: "\("Build done")", detail: "\("2m 13s")", tone: .success,
      symbol: "checkmark.circle.fill", leading: .source(icon))
    content.origin = Island.Origin(name: source?.name, key: source?.key ?? "cli")
    content.dwell = 3600
    return content
  }

  var externalScene: some View {
    let notice = externalNotice
    let silent = externalSound == ""
    return ZStack(alignment: .topLeading) {
      desk()
      PaneNotice(content: notice)
        .frame(width: Self.size.width)
        .overlay(alignment: .top) {
          Group {
            if notice != nil {
              Color.clear.frame(width: PaneNotice.notice.width, height: PaneNotice.notice.height)
            } else {
              PaneGhost(radius: 12).frame(
                width: PaneNotice.notice.width, height: PaneNotice.notice.height - 4
              )
              .padding(.top, 2)
            }
          }
          .paneSpot(Spot.notice, also: [Spot.sound])
        }
      // 提示音：提示右边一个喇叭（不响时划掉）
      Image(systemName: silent ? "speaker.slash.fill" : "speaker.wave.2.fill")
        .font(.system(size: 8, weight: .semibold))
        .foregroundStyle(.secondary)
        .frame(width: 18, height: 18)
        .background(.regularMaterial, in: Circle())
        .overlay(Circle().hairlineBorder())
        .paneSpot(Spot.sound)
        .offset(x: Self.size.width / 2 + PaneNotice.notice.width / 2 + 4, y: 6)
      terminal.offset(x: 8, y: 92)
    }
  }

  /// 终端里发提示的那一行
  private var terminal: some View {
    PaneWindow(title: Text("终端"), size: CGSize(width: 188, height: 76)) {
      VStack(alignment: .leading, spacing: 2) {
        Text(
          verbatim:
            "~ % open \"\(PublicLinks.scheme)://notify?title=Build%20done&body=2m%2013s&sound=1\""
        )
        .font(.system(size: 6.5, design: .monospaced))
        .fixedSize(horizontal: false, vertical: true)
        .paneSpot(Spot.command)
        Text(verbatim: "~ % ").font(.system(size: 6.5, design: .monospaced))
          .foregroundStyle(.secondary)
      }
      .padding(5)
    }
  }

  // MARK: 权限

  private struct Privacy {
    let item: SettingsItem
    let title: LocalizedStringResource
    let symbol: String
    let color: Color
  }

  private static let privacy: [Privacy] = [
    Privacy(
      item: .generalAccessibility, title: "辅助功能", symbol: "accessibility",
      color: Color(nsColor: .systemBlue)),
    Privacy(
      item: .generalScreenRecording, title: "屏幕与系统录音", symbol: "record.circle",
      color: Color(nsColor: .systemRed)),
    Privacy(
      item: .generalMicrophone, title: "麦克风", symbol: "mic.fill",
      color: Color(nsColor: .systemOrange)),
    Privacy(
      item: .generalClipboardAccess, title: "从其他 App 粘贴", symbol: "doc.on.clipboard.fill",
      color: Color(nsColor: .systemBlue)),
  ]

  var permissionsScene: some View {
    let current = Self.privacy.first { $0.item == item } ?? Self.privacy[0]
    return ZStack(alignment: .topLeading) {
      desk()
      PaneWindow(title: Text("隐私与安全性"), size: CGSize(width: 236, height: 140)) {
        HStack(spacing: 0) {
          VStack(alignment: .leading, spacing: 1) {
            ForEach(Self.privacy, id: \.item) { row in
              let on = row.item == current.item
              HStack(spacing: 4) {
                KindTile(symbol: row.symbol, color: row.color, size: 10)
                Text(plain: row.title).font(.system(size: 6.8)).lineLimit(1)
                  .foregroundStyle(on ? AnyShapeStyle(Style.onBrand) : AnyShapeStyle(.primary))
              }
              .padding(.horizontal, 3)
              .frame(maxWidth: .infinity, minHeight: 15, alignment: .leading)
              .background(
                RoundedRectangle(cornerRadius: 3, style: .continuous).fill(
                  on ? Style.brand : .clear))
            }
          }
          .padding(5)
          .frame(width: 92)
          .frame(maxHeight: .infinity, alignment: .top)
          .background(Color.primary.opacity(0.04))
          .paneDim(in: [Spot.grant])
          VStack(alignment: .leading, spacing: 5) {
            Text(plain: current.title).font(.system(size: 9, weight: .bold)).lineLimit(1)
            VStack(spacing: 0) {
              appRow(
                icon: Image(nsImage: NSApp.applicationIconImage),
                name: Text(verbatim: "Kitty Tools"),
                on: true, clipboard: current.item == .generalClipboardAccess
              )
              .paneSpot(Spot.grant)
              Hairline()
              appRow(
                icon: Image(nsImage: AppIcons.icon(for: "com.apple.Terminal") ?? NSImage()),
                name: Text("终端"), on: false, clipboard: current.item == .generalClipboardAccess
              )
              .paneDim(in: [])
            }
            .padding(.horizontal, 5)
            .background(
              Color.primary.opacity(0.04), in: RoundedRectangle(cornerRadius: 5, style: .continuous)
            )
          }
          .padding(7)
          .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
        }
      }
      .offset(x: 10, y: 20)
    }
  }

  /// 一个 App 和它的开关（剪贴板那一种是「始终允许 / 询问」的选单）
  private func appRow(icon: Image, name: Text, on: Bool, clipboard: Bool) -> some View {
    HStack(spacing: 4) {
      icon.resizable().frame(width: 12, height: 12)
      name.font(.system(size: 7)).lineLimit(1)
      Spacer(minLength: 2)
      if clipboard {
        HStack(spacing: 2) {
          Group { if on { Text("始终允许") } else { Text("询问") } }.font(.system(size: 6.5))
          Image(systemName: "chevron.up.chevron.down").font(.system(size: 5))
        }
        .padding(.horizontal, 4)
        .frame(height: 11)
        .background(Style.controlFill, in: RoundedRectangle(cornerRadius: 3, style: .continuous))
      } else {
        Capsule().fill(on ? Color(nsColor: .controlAccentColor) : Color.primary.opacity(0.15))
          .frame(width: 16, height: 9)
          .overlay(alignment: on ? .trailing : .leading) {
            Circle().fill(.white).padding(1)
          }
      }
    }
    .frame(height: 20)
  }

  // MARK: 同步

  /// 同步的一类叫什么（便签 / SyncRecords.Kind）
  static func syncTitle(_ part: String) -> String {
    if part == NoteSyncer.notesPart { return String(localized: "便签") }
    return SyncRecords.Kind(rawValue: part)?.title ?? part
  }

  /// 屏幕上那张卡的符号和颜色
  private static func syncSymbol(_ part: String?) -> (String, Color) {
    switch part.flatMap(SyncRecords.Kind.init(rawValue:)) {
    case .settings?: ("gearshape.fill", Style.Family.general)
    case .clips?: ("doc.on.clipboard.fill", Style.Family.clipboard)
    case .vocabulary?: ("character.book.closed.fill", Style.Family.translate)
    case .engines?: ("magnifyingglass", Style.Family.search)
    case .services?: ("square.stack.3d.up.fill", Style.Family.translate)
    case .statuses?: ("face.smiling", Style.Family.statusScreen)
    case .reminders?: ("bell.fill", Style.Family.reminders)
    case .launcher?: ("star.fill", Style.Family.command)
    case nil: ("note.text", Style.Family.notes)
    }
  }

  var syncScene: some View {
    let part = item == .generalSync ? detail : nil
    return ZStack(alignment: .topLeading) {
      desk()
      HStack(alignment: .center, spacing: 6) {
        mac(laptop: true, part: part, marked: true).paneDim(in: [Spot.card])
        Image(systemName: "arrow.left.arrow.right").font(.system(size: 8, weight: .semibold))
          .foregroundStyle(.secondary)
        VStack(spacing: 3) {
          PaneFileIcon(type: .folder).frame(width: 34, height: 34)
            .overlay(alignment: .bottomTrailing) {
              Image(systemName: "icloud.fill").font(.system(size: 9))
                .foregroundStyle(Color(nsColor: .systemBlue))
                .background(Circle().fill(.white).padding(-1.5))
            }
          Text(verbatim: "Kitty Sync").font(.system(size: 6.5)).lineLimit(1)
        }
        .paneSpot(Spot.folder)
        Image(systemName: "arrow.left.arrow.right").font(.system(size: 8, weight: .semibold))
          .foregroundStyle(.secondary)
        VStack(spacing: 3) {
          mac(laptop: false, part: part, marked: false)
          Text(
            "上次同步 \(Date.now.addingTimeInterval(-300).formatted(.relative(presentation: .named)))"
          )
          .font(.system(size: 6)).foregroundStyle(.secondary)
          .lineLimit(1)
        }
        .paneSpot(Spot.peer, also: [Spot.card])
      }
      .frame(width: Self.size.width, height: Self.size.height)
    }
  }

  /// 一台 Mac：屏幕上一张同步着的卡（这一类的符号 + 两行字），下面一行它的名字。marked：停在某一类上时描的是这台的那张卡
  private func mac(laptop: Bool, part: String?, marked: Bool) -> some View {
    let (symbol, color) = Self.syncSymbol(part)
    let screen = RoundedRectangle(cornerRadius: 3, style: .continuous)
    return VStack(spacing: 0) {
      ZStack {
        LinearGradient(
          colors: AppearanceThumbnail.wallpaper(dark: false), startPoint: .top, endPoint: .bottom)
        HStack(spacing: 3) {
          KindTile(symbol: symbol, color: color, size: 9)
          VStack(alignment: .leading, spacing: 1.5) {
            Text(verbatim: part.map(Self.syncTitle) ?? String(localized: "下周三评审"))
              .font(.system(size: 5.5, weight: .semibold)).lineLimit(1)
            Capsule().fill(.black.opacity(0.18)).frame(width: 22, height: 1.5)
          }
        }
        .foregroundStyle(.black)
        .padding(3)
        .background(.white, in: RoundedRectangle(cornerRadius: 2.5, style: .continuous))
        .modifier(SyncCardMark(marked: marked))
      }
      .frame(width: 64, height: 42)
      .clipShape(screen)
      .padding(2.5)
      .background(.black, in: RoundedRectangle(cornerRadius: 4, style: .continuous))
      if laptop {
        Capsule().fill(Color(white: 0.75)).frame(width: 80, height: 4)
      } else {
        Rectangle().fill(Color(white: 0.7)).frame(width: 12, height: 8)
        Capsule().fill(Color(white: 0.7)).frame(width: 30, height: 3)
      }
      Group { if laptop { Text("这台 Mac") } else { Text("办公室的 iMac") } }
        .font(.system(size: 6.5, weight: .medium))
        .lineLimit(1).padding(.top, 3)
    }
  }

  // MARK: 备份与导出导入

  /// 那一份是哪天早上写的（启动、换日、锁屏时备，摆成早上 9:12）
  private static func backupDate(daysAgo: Int) -> Date {
    let day = Calendar.current.date(byAdding: .day, value: -daysAgo, to: .now) ?? .now
    return Calendar.current.date(bySettingHour: 9, minute: 12, second: 0, of: day) ?? day
  }

  /// 自动备份的文件名（就是 SettingsBackup 起的：文件名永不翻）；owner：另存的那一份多带的电脑编号
  private static func backupName(daysAgo: Int, owner: String? = nil) -> String {
    SettingsBackup.name(for: .daily, at: backupDate(daysAgo: daysAgo), owner: owner)
  }

  var backupScene: some View {
    // 每天自动备份：第 0 步是昨天往前 7 份，第 1 步今天这份滑进来、最旧的去掉
    let newest = item == .generalBackup && step == 0 ? 1 : 0
    let days = Array(newest..<(newest + 7))
    return ZStack(alignment: .topLeading) {
      desk()
      PaneWindow(title: Text(verbatim: "backups"), size: CGSize(width: 236, height: 108)) {
        VStack(spacing: 0) {
          ForEach(days, id: \.self) { day in
            backupRow(day)
              .transition(
                .asymmetric(
                  insertion: .move(edge: .top).combined(with: .opacity), removal: .opacity))
          }
        }
        .padding(.horizontal, 4)
        .padding(.top, 3)
        .paneSpot(Spot.list, also: [Spot.row])
      }
      .offset(x: 10, y: 17)
      if item == .generalTransfer { exportFile.offset(x: 150, y: 92) }
      if item == .generalMirror { mirror.offset(x: 112, y: 120) }
    }
  }

  private func backupRow(_ day: Int) -> some View {
    let selected = item == .generalRestore && day == 2
    let row = HStack(spacing: 4) {
      PaneFileIcon(type: .json).frame(width: 11, height: 11)
      Text(verbatim: Self.backupName(daysAgo: day)).font(.system(size: 6.8)).lineLimit(1)
      Spacer(minLength: 2)
      Text(verbatim: SettingsBackup.when(Self.backupDate(daysAgo: day)))
        .font(.system(size: 6.2)).foregroundStyle(.secondary).lineLimit(1)
    }
    .padding(.horizontal, 4)
    .frame(height: 13)
    .background(
      RoundedRectangle(cornerRadius: 3, style: .continuous).fill(
        selected ? Style.selectedFill : .clear))
    return Group {
      if selected {
        row.paneSpot(Spot.row, also: [Spot.list])
      } else {
        row.paneDim(in: [Spot.list])
      }
    }
  }

  /// 导出的那一个文件：图标 + 名字（同导出时默认的文件名）+ 里面装着的几类
  private var exportFile: some View {
    VStack(spacing: 3) {
      PaneFileIcon(type: .json).frame(width: 34, height: 34)
      Text(verbatim: SettingsArchive.fileName()).font(.system(size: 6.5, weight: .medium))
        .lineLimit(1).frame(width: 96)
      Text("设置、快捷键、片段与收藏、便签").font(.system(size: 5.8)).foregroundStyle(.secondary)
        .lineLimit(1).frame(width: 96)
    }
    .padding(5)
    .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 7, style: .continuous))
    .overlay(RoundedRectangle(cornerRadius: 7, style: .continuous).hairlineBorder())
    .shadow(color: .black.opacity(0.2), radius: 5, y: 2)
    .paneSpot(Spot.file)
  }

  /// 另存的那一份：云盘里选的文件夹（没选时一圈虚线）
  @ViewBuilder private var mirror: some View {
    if let folder = mirrorFolder {
      PaneWindow(
        title: Text(verbatim: URL(filePath: folder).lastPathComponent),
        size: CGSize(width: 136, height: 56)
      ) {
        HStack(spacing: 4) {
          PaneFileIcon(type: .json).frame(width: 11, height: 11)
          Text(verbatim: Self.backupName(daysAgo: 0, owner: "3F9A"))
            .font(.system(size: 6.2)).lineLimit(1)
        }
        .padding(5)
      }
      .paneSpot(Spot.mirror)
    } else {
      PaneGhost(radius: 7).frame(width: 136, height: 56)
        .overlay { Text("还没选文件夹").font(.system(size: 7)).foregroundStyle(.secondary) }
        .paneSpot(Spot.mirror)
    }
  }
}

/// 同步那一幕里描哪一张卡：只描这台 Mac 屏幕上的那张（两台的一起描，圈会把中间的文件夹也圈进去）
private struct SyncCardMark: ViewModifier {
  let marked: Bool

  func body(content: Content) -> some View {
    if marked {
      content.paneSpot(GeneralPane.Spot.card)
    } else {
      content.paneDim(in: [GeneralPane.Spot.card, GeneralPane.Spot.peer])
    }
  }
}
