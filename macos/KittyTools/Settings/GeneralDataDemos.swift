// 设置 › 通用 › 同步、备份与导出导入 两个子页钉在页头下面的演示，和导出 / 导入表单顶上那一条（2026-12-17「设置的演示」第 7 批，
// mac-whisker/settings.md「设置的演示」）：
// - 同步（SyncDemo）：这台改了一条 → 飞到另一台（DemoSyncFlow；没开同步时停在这台、字是灰的）；「同步的内容」每一类一段（卡片换成那一类
//   的颜色，没勾的不飞）；其他电脑（另一台改了 → 飞回这台）。
// - 备份与导出导入（BackupDemo）：设置与数据（导出成一个文件 → 新电脑上导回来）、每天自动备份（一叠七份，新的一份滑进来、最旧的淡掉）、
//   已有的备份（挑一份 → 设置换回那天的样子）、另存一份到（每天那份也飞进选的文件夹；没选时灰字「还没设」）。
// - 导出 / 导入表单（TransferPreview）：勾上的几类飞进文件（导入是飞进这台 Mac），没勾的留在原处、淡着；带密钥时文件上一把锁。
// 一切是摆出来的：不碰同步文件夹、不列备份、不写偏好；同步开没开、勾了哪几类由页面传进来（NoteSyncer 的状态不在偏好里）。

import SwiftUI

// MARK: 同步

enum SyncDemoScene: Hashable {
  /// 整个同步（标题那一行、文件夹那一行）
  case sync
  /// 「同步的内容」里的一类（NoteSyncer 的部分名：notes 或 SyncRecords.Kind 的 rawValue）
  case part(String)
  /// 其他电脑
  case peers
}

typealias SyncDemoFocus = DemoFocus<SyncDemoScene>

struct SyncDemoFrame: Equatable {
  /// 0 = 卡片在出发的那台，1 = 飞到另一台
  var beat = 1

  static func still(_ scene: SyncDemoScene) -> Self { Self() }
}

struct SyncDemo: View {
  let staged: (scene: SyncDemoScene, frame: SyncDemoFrame)?
  /// 同步开着（选了文件夹或连了服务器）
  let isOn: Bool
  /// 勾着的那几类
  let parts: Set<String>
  @Environment(SyncDemoFocus.self) private var focus: SyncDemoFocus?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(\.appearsActive) private var appearsActive
  @State private var shown: SyncDemoScene
  @State private var frame: SyncDemoFrame

  init(
    staged: (scene: SyncDemoScene, frame: SyncDemoFrame)? = nil, isOn: Bool, parts: Set<String>
  ) {
    self.staged = staged
    self.isOn = isOn
    self.parts = parts
    _shown = State(initialValue: staged?.scene ?? .sync)
    _frame = State(initialValue: staged?.frame ?? .still(.sync))
  }

  private var play: SyncDemoFocus.Play {
    let values = ["\(isOn)", parts.sorted().joined(separator: ",")]
    if let staged {
      return .init(
        scenes: [staged.scene], loops: false, token: nil, values: values, animates: false)
    }
    return focus?.now(rest: .sync, values: values, canAnimate: !reduceMotion && appearsActive)
      ?? .init(scenes: [.sync], loops: false, token: nil, values: values, animates: false)
  }

  /// 一类的名字、符号、颜色
  static func look(_ part: String) -> (title: String, symbol: String, color: Color) {
    switch SyncRecords.Kind(rawValue: part) {
    case .settings?: (SyncRecords.Kind.settings.title, "gearshape.fill", Style.Family.general)
    case .clips?:
      (SyncRecords.Kind.clips.title, SettingsPage.clipboard.symbol, Style.Family.clipboard)
    case .vocabulary?:
      (SyncRecords.Kind.vocabulary.title, "book.closed.fill", Style.Family.translate)
    case .engines?: (SyncRecords.Kind.engines.title, "magnifyingglass", Style.Family.search)
    case .services?: (SyncRecords.Kind.services.title, "globe", Style.Family.translate)
    case .statuses?:
      (SyncRecords.Kind.statuses.title, SettingsPage.statusScreen.symbol, Style.Family.statusScreen)
    case .reminders?:
      (SyncRecords.Kind.reminders.title, SettingsPage.reminders.symbol, Style.Family.reminders)
    case .launcher?:
      (SyncRecords.Kind.launcher.title, SettingsPage.launcher.symbol, Style.Family.command)
    case nil: (String(localized: "便签"), SettingsPage.notes.symbol, Style.Family.notes)
    }
  }

  /// 这一段飞不飞
  private var moves: Bool {
    if case .part(let part) = shown { return isOn && parts.contains(part) }
    return isOn
  }

  private var caption: Text {
    switch shown {
    case .sync:
      return .demoCaption(
        String(localized: "这台改了一条"), result: isOn ? String(localized: "别的 Mac 上也有") : nil,
        unset: .off)
    case .part(let part):
      return .demoCaption(
        String(localized: "「\(Self.look(part).title)」"),
        result: moves ? String(localized: "跟着同步") : nil,
        unset: .off)
    case .peers:
      return .demoCaption(
        String(localized: "另一台改了"), result: isOn ? String(localized: "列在这里、传过来") : nil,
        unset: .off)
    }
  }

  var body: some View {
    let look: (title: String, symbol: String, color: Color) =
      if case .part(let part) = shown { Self.look(part) } else {
        Self.look(NoteSyncer.notesPart)
      }
    DemoStage(caption: caption) {
      HStack(spacing: 10) {
        KindTile(
          symbol: shown == .sync || shown == .peers
            ? SettingsSubpage.generalSync.symbol : look.symbol,
          color: shown == .sync || shown == .peers ? SettingsSubpage.generalSync.color : look.color,
          size: 36)
        if case .part(let part) = shown {
          DemoToggleIndicator(isOn: parts.contains(part))
        }
      }
    } screen: {
      // 其他电脑那一段倒着飞：从另一台飞回这台
      let there = shown == .peers ? 0.0 : 1.0
      DemoSyncFlow(
        progress: moves && frame.beat >= 1 ? there : 1 - there, cardColor: look.color
      )
      .opacity(moves ? 1 : 0.55)
      .background(Color.primary.opacity(0.02))
    }
    .task(id: play) {
      await SyncDemoFocus.run(
        play, focus: focus,
        still: { scene in
          withTransaction(.instant) {
            shown = scene
            frame = staged?.frame ?? .still(scene)
          }
        },
        cycle: { scene in
          let pause = SyncDemoFocus.pause
          withTransaction(.instant) {
            shown = scene
            frame = SyncDemoFrame(beat: 0)
          }
          guard await pause(700) else { return }
          frame.beat = 1
          _ = await pause(2200)
        })
    }
  }
}

// MARK: 备份与导出导入

enum BackupDemoScene: Hashable {
  case transfer, backup, restore, mirror
}

typealias BackupDemoFocus = DemoFocus<BackupDemoScene>

struct BackupDemoFrame: Equatable {
  /// 0 = 起始，1 = 结果（文件飞到新电脑、新的一份滑进来、换回那天的、飞进文件夹）
  var beat = 1

  static func still(_ scene: BackupDemoScene) -> Self { Self() }
}

struct BackupDemo: View {
  let staged: (scene: BackupDemoScene, frame: BackupDemoFrame)?
  @Environment(BackupDemoFocus.self) private var focus: BackupDemoFocus?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(\.appearsActive) private var appearsActive
  /// 每天自动备份（不注册默认值，初值 true 同 SettingsBackup.isEnabled）
  @AppStorage(Prefs.settingsBackupEnabled) private var backsUp = true
  /// 另存的文件夹（nil = 没选）
  @AppStorage(Prefs.settingsBackupFolder) private var mirror: String?
  @State private var shown: BackupDemoScene
  @State private var frame: BackupDemoFrame

  init(staged: (scene: BackupDemoScene, frame: BackupDemoFrame)? = nil) {
    self.staged = staged
    _shown = State(initialValue: staged?.scene ?? .transfer)
    _frame = State(initialValue: staged?.frame ?? .still(.transfer))
  }

  private var play: BackupDemoFocus.Play {
    let values = ["\(backsUp)", mirror ?? "-"]
    if let staged {
      return .init(
        scenes: [staged.scene], loops: false, token: nil, values: values, animates: false)
    }
    return focus?.now(rest: .transfer, values: values, canAnimate: !reduceMotion && appearsActive)
      ?? .init(scenes: [.transfer], loops: false, token: nil, values: values, animates: false)
  }

  private var caption: Text {
    switch shown {
    case .transfer:
      return .demoCaption(String(localized: "导出成一个文件"), result: String(localized: "新电脑上导回来"))
    case .backup:
      return .demoCaption(
        String(localized: "每天存一份"),
        result: backsUp ? String(localized: "留最近 \(SettingsBackup.keepDaily) 份") : nil, unset: .off)
    case .restore:
      return .demoCaption(String(localized: "选一份备份"), result: String(localized: "设置换回那天的"))
    case .mirror:
      guard backsUp else {
        return .demoCaption(String(localized: "每天那份另存一份"), result: nil, unset: .off)
      }
      return .demoCaption(
        String(localized: "每天那份另存一份"), result: mirror != nil ? String(localized: "也存进这个文件夹") : nil)
    }
  }

  var body: some View {
    DemoStage(caption: caption) {
      device
    } screen: {
      screen
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .background(Color.primary.opacity(0.02))
        .animation(Style.Motion.glide.curve, value: frame)
    }
    .task(id: play) {
      await BackupDemoFocus.run(
        play, focus: focus,
        still: { scene in
          withTransaction(.instant) {
            shown = scene
            frame = staged?.frame ?? .still(scene)
          }
        },
        cycle: { scene in
          let pause = BackupDemoFocus.pause
          withTransaction(.instant) {
            shown = scene
            frame = BackupDemoFrame(beat: 0)
          }
          guard await pause(700) else { return }
          frame.beat = 1
          _ = await pause(2200)
        })
    }
  }

  @ViewBuilder private var device: some View {
    switch shown {
    case .transfer, .mirror:
      GeneralFileSketch(chips: TransferPreview.chips(SettingsArchive.Section.allCases))
    case .backup:
      HStack(spacing: 10) {
        KindTile(symbol: "calendar", color: Style.Family.reminders, size: 36)
        DemoToggleIndicator(isOn: backsUp)
      }
    case .restore:
      KindTile(
        symbol: SettingsSubpage.generalBackup.symbol, color: Style.Family.translate, size: 40)
    }
  }

  @ViewBuilder private var screen: some View {
    switch shown {
    case .transfer:
      // 旧电脑 → 新电脑：飞过去的是那个文件
      DemoSyncFlow(progress: frame.beat >= 1 ? 1 : 0, cardColor: Style.Family.general)
    case .backup:
      DemoBackupStack(count: SettingsBackup.keepDaily, advancing: backsUp && frame.beat >= 1)
        .opacity(backsUp ? 1 : 0.55)
    case .restore: restore
    case .mirror:
      DemoFolderDrop(
        artifact: .document, progress: backsUp && mirror != nil && frame.beat >= 1 ? 1 : 0.1
      )
      .opacity(backsUp && mirror != nil ? 1 : 0.55)
    }
  }

  /// 一叠备份里挑出一份（升起来、描一圈），右边一扇设置窗口里的两个开关换回那天的样子
  private var restore: some View {
    let picked = frame.beat >= 1
    return HStack(spacing: 18) {
      HStack(spacing: -8) {
        ForEach(0..<4, id: \.self) { index in
          let chosen = index == 1
          VStack(alignment: .leading, spacing: 3) {
            Capsule().fill(Color.primary.opacity(0.28)).frame(width: 14, height: 2.5)
            Capsule().fill(Color.primary.opacity(0.16)).frame(width: 18, height: 2.5)
          }
          .padding(5)
          .frame(width: 28, height: 34, alignment: .topLeading)
          .background(ThumbnailBlock(radius: 4))
          .overlay(
            RoundedRectangle(cornerRadius: 4, style: .continuous)
              .strokeBorder(
                chosen && picked ? Style.brand : Color.black.opacity(0.22),
                lineWidth: chosen && picked ? 1.25 : 0.75)
          )
          .offset(y: chosen && picked ? -8 : 0)
          .zIndex(chosen ? 1 : 0)
        }
      }
      Image(systemName: "arrow.right").font(.system(size: 11, weight: .semibold))
        .foregroundStyle(picked ? Style.brand : .secondary)
      VStack(alignment: .leading, spacing: 7) {
        HStack(spacing: 6) {
          Capsule().fill(Color.black.opacity(0.25)).frame(width: 30, height: 4)
          DemoToggleIndicator(isOn: !picked)
        }
        HStack(spacing: 6) {
          Capsule().fill(Color.black.opacity(0.25)).frame(width: 30, height: 4)
          DemoToggleIndicator(isOn: picked)
        }
      }
      .padding(8)
      .background(ThumbnailBlock(radius: 6))
    }
  }
}

/// 一个文件：白色的纸，上面一排这个文件里有的几类的小色块；sealed 时右下角一把锁
struct GeneralFileSketch: View {
  let chips: [(symbol: String, color: Color)]
  var sealed = false

  var body: some View {
    VStack(alignment: .leading, spacing: 4) {
      Capsule().fill(Color.black.opacity(0.25)).frame(width: 22, height: 3)
      LazyVGrid(columns: Array(repeating: GridItem(.fixed(10), spacing: 3), count: 3), spacing: 3) {
        ForEach(chips.indices, id: \.self) { index in
          RoundedRectangle(cornerRadius: 2.5, style: .continuous).fill(
            chips[index].color.opacity(0.85)
          )
          .frame(width: 10, height: 10)
        }
      }
    }
    .padding(6)
    .frame(width: 50, height: 60, alignment: .topLeading)
    .background(ThumbnailBlock(radius: 5))
    .overlay(alignment: .bottomTrailing) {
      if sealed {
        Image(systemName: "lock.fill")
          .font(.system(size: 11, weight: .semibold))
          .foregroundStyle(Style.brand)
          .background(Circle().fill(Color(nsColor: .controlBackgroundColor)).padding(-3))
          .offset(x: 4, y: 4)
          .transition(.scale.combined(with: .opacity))
      }
    }
  }
}

// MARK: 导出 / 导入表单

/// 导出 / 导入表单顶上那一条：左边是这台 Mac（导出）或文件（导入），勾上的那几类飞到右边（文件 / 这台 Mac），没勾的留在左边、淡着；
/// 导出勾了「包含翻译服务的密钥」时文件上一把锁。下面一句说明
struct TransferPreview: View {
  /// 表单里列的几类（先后照它）
  let sections: [SettingsArchive.Section]
  let chosen: Set<SettingsArchive.Section>
  /// 导入（左边是文件、右边是这台 Mac）
  var importing = false
  /// 导出时密钥加了锁再写进去
  var sealed = false
  @Namespace private var space
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  /// 每一类的符号和颜色
  static func chip(_ section: SettingsArchive.Section) -> (symbol: String, color: Color) {
    switch section {
    case .preferences: ("gearshape.fill", Style.Family.general)
    case .hotkeys: ("command", Style.Family.keyboard)
    case .services: ("globe", Style.Family.translate)
    case .engines: ("magnifyingglass", Style.Family.search)
    case .clips: (SettingsPage.clipboard.symbol, Style.Family.clipboard)
    case .vocabulary: ("book.closed.fill", Style.Family.translate)
    case .notes: (SettingsPage.notes.symbol, Style.Family.notes)
    }
  }

  static func chips(_ sections: [SettingsArchive.Section]) -> [(symbol: String, color: Color)] {
    sections.map(chip)
  }

  var body: some View {
    let left = sections.filter { !chosen.contains($0) }
    let right = sections.filter(chosen.contains)
    VStack(spacing: 6) {
      HStack(spacing: 14) {
        holder(file: importing, sections: left, dim: true)
        Image(systemName: "arrow.right")
          .font(.system(size: 12, weight: .semibold))
          .foregroundStyle(right.isEmpty ? Color.secondary : Style.brand)
        holder(file: !importing, sections: right, dim: false)
      }
      Text(caption)
        .font(.caption)
        .foregroundStyle(.secondary)
        .lineLimit(1)
        .minimumScaleFactor(0.85)
    }
    .frame(maxWidth: .infinity)
    .padding(.vertical, 10)
    .background(
      Color(nsColor: .controlBackgroundColor),
      in: RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous)
    )
    .overlay(RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous).hairlineBorder())
    .animation(Style.Motion.glide.animation(reduced: reduceMotion), value: chosen)
    .animation(Style.Motion.pop.animation(reduced: reduceMotion), value: sealed)
    .accessibilityHidden(true)
  }

  private var caption: LocalizedStringResource {
    if importing { return "勾上的几类 → 并进这台 Mac" }
    if sealed { return "勾上的几类 → 写进文件，密钥上锁" }
    return "勾上的几类 → 写进这个文件"
  }

  /// 一边：文件（纸）或这台 Mac（屏幕），里面摆这一边的几类
  private func holder(file: Bool, sections: [SettingsArchive.Section], dim: Bool) -> some View {
    let grid = LazyVGrid(
      columns: Array(repeating: GridItem(.fixed(14), spacing: 4), count: 4), spacing: 4
    ) {
      ForEach(sections) { section in
        let chip = Self.chip(section)
        KindTile(symbol: chip.symbol, color: chip.color, size: 14)
          .opacity(dim ? 0.45 : 1)
          .matchedGeometryEffect(id: section, in: space)
      }
    }
    .frame(width: 68, height: 32, alignment: .topLeading)
    return Group {
      if file {
        grid
          .padding(6)
          .background(ThumbnailBlock(radius: 5))
          .overlay(alignment: .bottomTrailing) {
            if sealed && !importing {
              Image(systemName: "lock.fill")
                .font(.system(size: 11, weight: .semibold))
                .foregroundStyle(Style.brand)
                .background(Circle().fill(Color(nsColor: .controlBackgroundColor)).padding(-3))
                .offset(x: 4, y: 4)
                .transition(.scale.combined(with: .opacity))
            }
          }
      } else {
        VStack(spacing: 2) {
          grid
            .padding(6)
            .background(
              RoundedRectangle(cornerRadius: 4, style: .continuous).fill(
                Color.primary.opacity(0.06))
            )
            .overlay(
              RoundedRectangle(cornerRadius: 4, style: .continuous)
                .strokeBorder(Color.secondary.opacity(0.55), lineWidth: 1)
            )
          RoundedRectangle(cornerRadius: 1, style: .continuous)
            .fill(Color.secondary.opacity(0.55))
            .frame(width: 96, height: 2.5)
        }
      }
    }
  }
}
