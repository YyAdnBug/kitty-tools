// 设置 › 启动器「高级…」和详情页里的演示（2026-12-17「设置的演示」第 2 批，mac-whisker/settings.md「设置的演示」）。
// 启动器页外面和脚本命令子页 2026-12-18 起改成右边的演示窗格（LauncherPane.swift）；这里留行尾 ⓘ 的弹出框（D7）：呼出时切到英文输入法、
// 清空使用记录、兜底搜索（网页搜索页和每一条的详情页）、命令表右键的「在主界面显示」（命令和别名页的页头）；新建脚本的小表单里
// 「结果给谁」「用什么写」是表单里一小块现画的预览。
// 一切是摆出来的：不读真的 App、书签、脚本和授权，不写偏好；每一段读它那一行的偏好，改了当场变。

import SwiftUI

/// 几段里摆出来的启动器的行（行首色块同启动器里的种类色）
enum LauncherRows {
  static let app = SketchPanel.Row(tile: Style.Family.translate, symbol: "message.fill", width: 0.4)
  static let command = SketchPanel.Row(
    tile: Style.Family.command, symbol: "terminal.fill", width: 0.5)
  static let search = SketchPanel.Row(
    tile: Style.Family.search, symbol: "magnifyingglass", width: 0.45)
  static let script = SketchPanel.Row(
    tile: Style.Family.command, symbol: "terminal.fill", width: 0.42)
}

// MARK: ⓘ 弹出框里的（「高级…」、详情页）

/// 呼出时切到英文输入法：菜单栏右边的输入法标记，启动器出来时换成英文、收起后换回来；关着时还在拼音、打字先出候选
struct RomanInputDemo: View {
  let on: Bool
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 2, staged: staged) { step in
      let open = step == 1
      let caption: Text = .demoCaption(
        String(localized: "呼出启动器"), result: on ? String(localized: "切到英文，离开恢复") : nil, unset: .off)
      VStack(spacing: 6) {
        DemoDesk(window: 0, menuBar: 12) { size in
          ZStack(alignment: .topLeading) {
            // 菜单栏右边的输入法标记
            Text(verbatim: open && on ? "A" : "拼")
              .font(.system(size: 8.5, weight: .semibold))
              .foregroundStyle(.white)
              .frame(width: 15, height: 11)
              .background(.black.opacity(0.75), in: RoundedRectangle(cornerRadius: 2.5))
              .position(x: size.width - 16, y: 6.5)
            SketchPanel(query: open ? "ni" : nil, rows: [], slots: 1, width: 130)
              .overlay(alignment: .bottomLeading) {
                // 拼音输入法开着：打的字先出一排候选
                if open && !on {
                  HStack(spacing: 4) {
                    ForEach(0..<4, id: \.self) { _ in
                      Capsule().fill(.primary.opacity(0.35)).frame(width: 10, height: 3)
                    }
                  }
                  .padding(.horizontal, 6)
                  .frame(height: 12)
                  .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 3))
                  .offset(x: 20, y: 8)
                }
              }
              .opacity(open ? 1 : 0)
              .position(x: size.width / 2, y: 34)
          }
        }
        .clipShape(RoundedRectangle(cornerRadius: 6, style: .continuous))
        .padding(.horizontal, 10)
        caption.font(.caption).lineLimit(1).minimumScaleFactor(0.85)
      }
      .padding(.vertical, 8)
    }
  }
}

/// 清空使用记录：用过的（常用）都落进废纸篓，带星的收藏留着
struct ClearUsageDemo: View {
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 1, staged: staged) { step in
      DemoCanvas(caption: "清空 → 常用从头学，收藏不动") {
        DemoTimeline(
          entries: ClipboardSketch.entries(dropping: 6, starred: [1, 4]),
          shift: step >= 1 ? 1 : 0)
      }
    }
  }
}

/// 兜底搜索：搜不到本地的东西时，开着兜底的搜索接着列出来；「有本地结果时也显示」开着时有本地结果也列在后面。
/// 详情页（engine）演这一条在不在兜底里
struct FallbackDemo: View {
  enum Mode {
    /// 网页搜索页「有本地结果时也显示兜底搜索」
    case always(Bool)
    /// 某一条的详情页「没有本地结果时用它兜底」
    case engine(Bool)
  }

  let mode: Mode
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: last, staged: staged) { step in
      VStack(spacing: 6) {
        SketchPanel(
          query: step >= 1 ? (step >= 2 ? "note" : "xyz") : nil, rows: rows(step), slots: 3,
          width: 190
        )
        .scaleEffect(0.82)
        .frame(height: 62)
        caption(step).font(.caption).lineLimit(1).minimumScaleFactor(0.85)
      }
      .padding(.vertical, 8)
    }
  }

  private var last: Int {
    if case .always = mode { 2 } else { 1 }
  }

  /// 这一条（详情页）亮着强调色的那一行
  private static let this = SketchPanel.Row(
    tile: Style.Family.search, symbol: "magnifyingglass", width: 0.5, badge: "checkmark")

  private func rows(_ step: Int) -> [SketchPanel.Row] {
    switch (mode, step) {
    case (_, 0): []
    case (.always, 1): [LauncherRows.search, LauncherRows.search]
    case (.always(let shows), _):
      shows ? [LauncherRows.app, LauncherRows.search, LauncherRows.search] : [LauncherRows.app]
    case (.engine(let on), _): on ? [Self.this, LauncherRows.search] : [LauncherRows.search]
    }
  }

  private func caption(_ step: Int) -> Text {
    switch (mode, step) {
    case (.always(let shows), 2):
      .demoCaption(
        String(localized: "有本地结果"),
        result: shows ? String(localized: "也列兜底搜索") : String(localized: "只列本地的"))
    case (.always, _):
      .demoCaption(String(localized: "没有本地结果"), result: String(localized: "开着兜底的接着搜"))
    case (.engine(let on), _):
      .demoCaption(
        String(localized: "没有本地结果"), result: on ? String(localized: "用它搜") : nil, unset: .off)
    }
  }
}

/// 命令表右键「在主界面显示」：右键一行出菜单、勾上，主界面里多一格
struct HomePinDemo: View {
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 2, staged: staged) { step in
      DemoCanvas(caption: "右键 › 在主界面显示 → 主界面多一格") {
        HStack(spacing: 22) {
          // 命令表的一行 + 右键菜单
          HStack(spacing: 5) {
            KindTile(symbol: "lock.fill", color: Style.Family.general, size: 14)
            Capsule().fill(.primary.opacity(0.3)).frame(width: 40, height: 3)
            Spacer(minLength: 0)
            DemoToggleIndicator(isOn: true).scaleEffect(0.7)
          }
          .padding(.horizontal, 6)
          .frame(width: 110, height: 22)
          .background(Style.selectedFill, in: RoundedRectangle(cornerRadius: 5, style: .continuous))
          .overlay(alignment: .bottomTrailing) {
            if step >= 1 {
              VStack(alignment: .leading, spacing: 3) {
                HStack(spacing: 3) {
                  Image(systemName: "checkmark").font(.system(size: 6, weight: .bold))
                    .foregroundStyle(Style.brand)
                    .opacity(step >= 2 ? 1 : 0)
                  Capsule().fill(Style.brand.opacity(0.8)).frame(width: 34, height: 3)
                }
                Capsule().fill(.primary.opacity(0.24)).frame(width: 30, height: 3).padding(
                  .leading, 9)
              }
              .padding(5)
              .background(
                .regularMaterial, in: RoundedRectangle(cornerRadius: 5, style: .continuous)
              )
              .overlay(RoundedRectangle(cornerRadius: 5, style: .continuous).hairlineBorder())
              .offset(x: -14, y: 24)
              .transition(.opacity)
            }
          }
          // 主界面：一格一格
          let tiles: [(String, Color)] = [
            ("doc.on.clipboard.fill", Style.Family.clipboard),
            ("magnifyingglass", Style.Family.search),
            ("text.bubble.fill", Style.Family.translate),
            ("camera.fill", Style.Family.screenshot),
            ("record.circle", Style.Family.screenshot),
          ]
          LazyVGrid(
            columns: Array(repeating: GridItem(.fixed(20), spacing: 4), count: 3), spacing: 4
          ) {
            ForEach(tiles.indices, id: \.self) {
              KindTile(symbol: tiles[$0].0, color: tiles[$0].1, size: 18)
            }
            KindTile(symbol: "lock.fill", color: Style.Family.general, size: 18)
              .overlay(
                RoundedRectangle(cornerRadius: 5, style: .continuous)
                  .strokeBorder(Style.brand, lineWidth: 1.5).padding(-2.5)
              )
              .scaleEffect(step >= 2 ? 1 : 0.4)
              .opacity(step >= 2 ? 1 : 0)
          }
          .frame(width: 68)
          .padding(5)
          .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 7, style: .continuous))
        }
      }
    }
  }
}

/// 新建脚本小表单里那一块：左边脚本文件（用什么写：开头那一行），右边跑完结果去哪（结果给谁）
struct ScriptModePreview: View {
  let mode: ScriptCommand.Mode
  let language: ScriptLibrary.Language
  var staged: Int? = nil

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous)
    DemoStepper(last: 1, staged: staged) { step in
      VStack(spacing: 6) {
        HStack(spacing: 16) {
          file
          Image(systemName: "arrow.right").font(.system(size: 11, weight: .bold))
            .foregroundStyle(step >= 1 ? Style.brand : .secondary)
          result.opacity(step >= 1 ? 1 : 0).scaleEffect(step >= 1 ? 1 : 0.92)
            .frame(width: 140, height: 56)
        }
        .frame(maxHeight: .infinity)
        Text.demoCaption(String(localized: "跑脚本"), result: NewScriptSheet.modeTitle(mode))
          .font(.caption).lineLimit(1).minimumScaleFactor(0.85)
      }
      .padding(.vertical, 8)
    }
    .frame(height: 104)
    .frame(maxWidth: .infinity)
    .background(Color(nsColor: .controlBackgroundColor), in: shape)
    .overlay(shape.hairlineBorder())
    .accessibilityHidden(true)
  }

  /// 脚本文件：用什么写的符号 + 开头那一行
  private var file: some View {
    VStack(alignment: .leading, spacing: 4) {
      Image(systemName: Self.symbol(language)).font(.system(size: 12, weight: .semibold))
        .foregroundStyle(Style.Family.command)
      Text(verbatim: language.shebang)
        .font(.system(size: 6.5, design: .monospaced))
        .foregroundStyle(.black.opacity(0.7))
        .lineLimit(1)
        .truncationMode(.middle)
      Capsule().fill(.black.opacity(0.16)).frame(width: 40, height: 2.5)
      Capsule().fill(.black.opacity(0.16)).frame(width: 30, height: 2.5)
    }
    .padding(7)
    .frame(width: 90, height: 56, alignment: .topLeading)
    .background(ThumbnailBlock(radius: 5))
  }

  static func symbol(_ language: ScriptLibrary.Language) -> String {
    switch language {
    case .zsh: "terminal.fill"
    case .javascript: "curlybraces"
    case .applescript: "applescript.fill"
    case .python: "chevron.left.forwardslash.chevron.right"
    }
  }

  @ViewBuilder private var result: some View {
    switch mode {
    case .island: SketchIslandLine(symbol: "checkmark.circle.fill")
    case .paste: SketchDocument(pasted: true, size: CGSize(width: 100, height: 56))
    case .copy:
      Image(systemName: "doc.on.clipboard.fill").font(.system(size: 22))
        .foregroundStyle(Style.Family.clipboard)
    case .full:
      SketchPanel(query: "tq", rows: [], slots: 2, width: 130)
        .overlay(alignment: .topLeading) {
          VStack(alignment: .leading, spacing: 3) {
            ForEach([70.0, 90.0, 56.0, 80.0], id: \.self) { width in
              Capsule().fill(.primary.opacity(0.3)).frame(width: width, height: 2.5)
            }
          }
          .padding(.top, 24)
          .padding(.leading, 10)
        }
        .scaleEffect(0.8)
    case .list:
      SketchPanel(
        query: "tq", rows: [LauncherRows.script, LauncherRows.script], slots: 2, width: 130
      )
      .scaleEffect(0.8)
    case .none:
      Image(systemName: "checkmark.circle").font(.system(size: 20))
        .foregroundStyle(.secondary)
    }
  }
}
