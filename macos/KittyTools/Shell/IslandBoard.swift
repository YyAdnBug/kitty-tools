// 刘海岛的「那一张」（2026-10-26，用户要能主动叫出来：点刘海、或者快捷键「打开刘海岛」）：一排快捷动作（截图、录屏、
// 录音、识字、截图翻译、快速记一条，关着的功能不出；开哪几个、什么先后在 设置 › 刘海岛），设置里打开「列出最近的提示」时
// 下面再列本次启动以来最近 10 条提示，新的在前（2026-11-14 起默认不列：各家刘海 App 都不在刘海里放提示历史；快捷动作
// 也都关了就一句话）。还能点的打开类按钮（在访达中显示、打开系统设置、打开设置）照样能点，点一行等于点它的按钮；撤销、
// 取消这类过后再点会出事，不留。
// 设置里打开「月历」时，快捷动作下面多一块月历（IslandCalendar.swift，2026-11-14），提示列表相应只列 5 条。
// **不列正在进行的活动**（2026-11-14，原来最上面有一行小的播放器 / 录制计时）：活动有自己的卡片，有活动时点刘海、悬停、
// 往下滑开的就是它的卡片，再往下滑一次才轮到这一张（Island.openTop / rotate）——一个刘海只有一张面。
// 用快捷键叫出时 ←→ 选中的快捷动作圆底换成强调色的焦点圈（第四轮体检 U9），↩ 执行它。
// 设置里打开「文件暂存」（默认开）时快捷动作下面多一块暂存的文件（IslandShelf.swift，2026-12-19）；拖着文件靠近刘海时
// 那一张只画这一块（shelfOnly）。
// 宽 420，画在岛的黑底上（同 Island 的深色、字号刻度），不另开窗口。

import SwiftUI

struct IslandBoard: View {
  let island: Island

  var body: some View {
    if island.shelfOnly {
      // 拖着文件靠近刘海开出来的那一格（放进去之后是架子那一排）：只有暂存这一块
      IslandShelfBlock(island: island)
        .padding(.horizontal, 14)
        .padding(.vertical, 6)
        .frame(width: Island.boardWidth)
    } else {
      board
    }
  }

  /// 有没有暂存之后的那几块（暂存下面要不要画一道发丝线）
  private var hasBelowShelf: Bool {
    !island.menuBarIcons.isEmpty || island.showsHistory || island.calendarDay != nil
  }

  private var board: some View {
    VStack(alignment: .leading, spacing: 0) {
      if !island.quickActions.isEmpty {
        // 顶对齐：英文的名字放不下时折成两行，图标照旧排成一条线
        HStack(alignment: .top, spacing: 6) {
          ForEach(Array(island.quickActions.enumerated()), id: \.offset) { index, action in
            QuickAction(action: action, selected: island.boardSelection == index) {
              island.perform(action)
            }
          }
        }
        .frame(maxWidth: .infinity)
        .padding(.top, 10)
        .padding(
          .bottom,
          island.showsHistory || island.calendarDay != nil || island.showsShelf ? 12 : 8)
        if island.showsHistory || island.calendarDay != nil || island.showsShelf { divider }
      }
      // 文件暂存（2026-12-19，IslandShelf.swift）：快捷动作下面一块，「文件暂存」关着时没有
      if island.showsShelf {
        IslandShelfBlock(island: island)
          .padding(.vertical, 4)
        if hasBelowShelf { divider }
      }
      // 收起的菜单栏图标（菜单栏收纳插件，D8）：一排，点了先收起那一张、再打开它真的菜单
      if !island.menuBarIcons.isEmpty {
        HStack(spacing: 8) {
          // 9 个正好放得下（34 × 9 + 8 × 8 < 392）
          ForEach(island.menuBarIcons.prefix(9)) { icon in
            Button {
              island.perform(Island.Action("\(icon.name)", run: icon.open))
            } label: {
              MenuBarIconChip(icon: icon)
            }
            .buttonStyle(IslandButtonStyle())
            .help(Text(verbatim: icon.name))
            .accessibilityLabel(Text(verbatim: icon.name))
          }
        }
        .frame(maxWidth: .infinity)
        .padding(.vertical, 8)
        if island.showsHistory || island.calendarDay != nil { divider }
      }
      // 月历（设置里打开时）：点了打开「日历」
      if let day = island.calendarDay {
        Button {
          island.perform(
            Island.Action("打开日历", opens: true) {
              NSWorkspace.shared.open(URL(fileURLWithPath: "/System/Applications/Calendar.app"))
            })
        } label: {
          IslandCalendar(date: day, agenda: island.agenda)
        }
        .buttonStyle(IslandButtonStyle())
        .accessibilityHint("打开日历")
        if island.showsHistory { divider }
      }
      if !island.showsHistory {
        if island.quickActions.isEmpty, island.calendarDay == nil, island.menuBarIcons.isEmpty,
          !island.showsShelf
        {
          placeholder("快捷动作和最近的提示都关着")
        }
      } else if island.history.isEmpty {
        placeholder("还没有提示")
      } else {
        VStack(spacing: 0) {
          // 窗口一次定高（Island.boardHeight）：月历占了一块，列表就少列几条
          // 一排菜单栏图标、暂存那一块各占掉两行的高
          ForEach(
            island.history.prefix(
              max(
                (island.calendarDay == nil ? Island.historyLimit : 5)
                  - (island.menuBarIcons.isEmpty ? 0 : 2) - (island.showsShelf ? 2 : 0), 0))
          ) {
            record in
            Row(record: record) { island.perform($0) }
          }
        }
        .padding(.vertical, 6)
      }
    }
    .padding(.horizontal, 14)
    .padding(.bottom, 4)
    .frame(width: Island.boardWidth)
  }

  private var divider: some View {
    Rectangle().fill(.white.opacity(0.12)).frame(height: 0.5)
  }

  private func placeholder(_ text: LocalizedStringResource) -> some View {
    Text(plain: text)
      .font(.system(size: 12))
      .foregroundStyle(.white.opacity(0.45))
      .frame(maxWidth: .infinity)
      .padding(.vertical, 16)
  }
}

/// 那一排里的一个菜单栏图标：App 图标，直接画（同面板的格子）
private struct MenuBarIconChip: View {
  let icon: Island.MenuBarIcon

  var body: some View {
    Group {
      if let app = NSRunningApplication.runningApplications(
        withBundleIdentifier: icon.bundleID
      ).first?
      .icon {
        Image(nsImage: app).resizable()
      } else {
        Image(systemName: "app.dashed").font(.system(size: 18)).foregroundStyle(.white.opacity(0.6))
      }
    }
    .frame(width: 28, height: 28)
  }
}

/// 一个快捷动作：36 pt 的圆底符号 + 11 pt 的名字，宽 60。键盘选中时圆底亮一档、外面一圈强调色（焦点环，Whisker §1）
private struct QuickAction: View {
  let action: Island.Action
  var selected = false
  let run: () -> Void

  var body: some View {
    // 名字一行放不下（英文）才折成两行、居中、可以缩一点；放得下的（中文）照旧一行
    let wraps = !Style.fitsOneLine(action.title, size: 11, width: 60)
    Button(action: run) {
      VStack(spacing: 5) {
        Image(symbol: action.symbol ?? "circle")
          .font(.system(size: 15, weight: .medium))
          .foregroundStyle(.white.opacity(0.92))
          .frame(width: 36, height: 36)
          .background(Circle().fill(.white.opacity(selected ? 0.24 : 0.12)))
          .overlay {
            if selected { Circle().strokeBorder(Style.brand, lineWidth: 2).padding(-3) }
          }
        Text(action.title)
          .font(.system(size: 11))
          .foregroundStyle(.white.opacity(selected ? 0.95 : 0.75))
          .lineLimit(wraps ? 2 : 1)
          .multilineTextAlignment(wraps ? .center : .leading)
          .minimumScaleFactor(wraps ? 0.85 : 1)
      }
      .frame(width: 60)
      .contentShape(Rectangle())
    }
    .buttonStyle(IslandButtonStyle())
    .accessibilityLabel(action.title)
    .accessibilityAddTraits(selected ? .isSelected : [])
  }
}

/// 列表里的一行（高 34）：前导 + 标题 / 详情 + 多久以前 + 打开类的按钮；有按钮时点整行等于点它
private struct Row: View {
  let record: Island.Record
  let perform: (Island.Action) -> Void

  var body: some View {
    let first = record.actions.first
    HStack(spacing: 10) {
      IslandLeading(content: record.content)
      VStack(alignment: .leading, spacing: 1) {
        Text(record.content.title)
          .font(.system(size: 12, weight: .semibold))
          .foregroundStyle(.white.opacity(0.92))
          .lineLimit(1)
        if let detail = record.content.detail {
          Text(detail)
            .font(.system(size: 11))
            .foregroundStyle(.white.opacity(0.5))
            .lineLimit(1)
            .truncationMode(.middle)
        }
      }
      Spacer(minLength: 8)
      Text(record.at, format: .relative(presentation: .named))
        .font(.system(size: 11).monospacedDigit())
        .foregroundStyle(.white.opacity(0.4))
        .lineLimit(1)
        .fixedSize()
      if let first {
        IslandButton(title: first.title, prominent: false) { perform(first) }
      }
    }
    .frame(height: 34)
    .contentShape(Rectangle())
    .onTapGesture { if let first { perform(first) } }
    .accessibilityElement(children: .combine)
  }
}
