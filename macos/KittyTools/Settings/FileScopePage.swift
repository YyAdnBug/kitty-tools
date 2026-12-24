// 设置 › 启动器 › 搜索范围（issue #107，2026-12-22）：文件搜索（open / find / 空格开头）除了主目录，另外搜哪些文件夹——
// 外接盘的根、外接盘里的子文件夹、主目录外的资料夹。列表同访达右键的常用文件夹（「＋ −」在组标题右边、⌫ 删除）；
// 存在 Prefs.launcherFileFolders（这台 Mac 自己的，不导出不同步）。行里不碰盘：名字取路径最后一段，/Volumes 下那块盘
// 没挂着在路径后面写「（未连接）」（挂载表在打开这一页、挂上 / 推出盘时重读）。fixed：截图自检直接摆一份名单和挂着的盘，不读不写偏好。

import AppKit
import SwiftUI

struct FileScopePage: View {
  var fixed: (folders: [String], mounted: Set<String>)?
  @State private var folders: [String]
  @State private var mounted: Set<String>
  @State private var selection: String?

  init(fixed: (folders: [String], mounted: Set<String>)? = nil) {
    self.fixed = fixed
    _folders = State(initialValue: fixed?.folders ?? FileSearch.folders)
    _mounted = State(initialValue: fixed?.mounted ?? FileSearch.mountedVolumes())
  }

  /// 页头那一句、启动器页推进行行尾的字
  static func status(count: Int) -> LocalizedStringResource {
    if count == 0 { return "只搜主目录" }
    return "主目录和另加的 \(count) 个文件夹"
  }

  var body: some View {
    SubpageForm(subpage: .launcherFileScope, status: Self.status(count: folders.count)) {
      Section {
        List(selection: $selection) {
          if folders.isEmpty {
            Text("没有另加的文件夹").foregroundStyle(.secondary)
          }
          ForEach(folders, id: \.self) { path in
            ScopeRow(path: path, connected: FileSearch.isConnected(path, mounted: mounted))
              .tag(path)
          }
        }
        .listStyle(.plain)
        .scrollContentBackground(.hidden)
        .orderedListFrame(rows: folders.count)
        .onDeleteCommand(perform: remove)
      } header: {
        InfoHeader(
          "另外搜这些文件夹",
          info:
            "「open」「find」和空格开头的文件搜索也搜这些文件夹和它们的子文件夹。node_modules、build 这类目录照旧不搜。盘没连接时跳过。外接盘要被 Spotlight 建了索引才搜得到。"
        )
        .settingsAnchor(.launcherFileFolders)
        .listEditing {
          ListEditBar(
            removeTitle: "移除所选的文件夹", canRemove: selection != nil, remove: remove
          ) {
            Button(action: choose) {
              Image(systemName: "plus")
            }
            .buttonStyle(.borderless)
            .help("添加文件夹")
          }
        }
      } footer: {
        SectionFootnote("添加外接盘上的文件夹时，系统可能会问一次能不能访问。")
      }
    }
    .onReceive(
      NSWorkspace.shared.notificationCenter.publisher(for: NSWorkspace.didMountNotification)
    ) { _ in refreshMounted() }
    .onReceive(
      NSWorkspace.shared.notificationCenter.publisher(for: NSWorkspace.didUnmountNotification)
    ) { _ in refreshMounted() }
  }

  private func refreshMounted() {
    guard fixed == nil else { return }
    mounted = FileSearch.mountedVolumes()
  }

  /// 改名单：从偏好现读再改、写回（空了就删掉这个键）
  private func change(_ edit: (inout [String]) -> Void) {
    guard fixed == nil else { return }
    var list = FileSearch.folders
    edit(&list)
    if list.isEmpty {
      UserDefaults.standard.removeObject(forKey: Prefs.launcherFileFolders)
    } else {
      UserDefaults.standard.set(list, forKey: Prefs.launcherFileFolders)
    }
    folders = list
  }

  private func remove() {
    guard let path = selection else { return }
    change { $0.removeAll { $0 == path } }
    selection = nil
  }

  /// 选文件夹（可多选），从 /Volumes 开始（外接盘是最常见的）
  private func choose() {
    let panel = NSOpenPanel()
    panel.canChooseFiles = false
    panel.canChooseDirectories = true
    panel.allowsMultipleSelection = true
    panel.directoryURL = URL(filePath: "/Volumes", directoryHint: .isDirectory)
    panel.prompt = String(localized: "添加")
    panel.message = String(localized: "选中的文件夹连同子文件夹都会被搜到")
    guard panel.runModal() == .OK else { return }
    let added = panel.urls.map(FileMoves.plainPath).filter { !folders.contains($0) }
    change { $0 += added }
    // 加的那一刻在主线程外读一下：外接盘上的，系统这时候问「可移除的宗卷」。macOS 27.3 上 Spotlight 不按这项授权滤结果，
    // 重新打开 App 后照样搜得到（2026-12-24 真盘实测）。
    // ponytail: 15 上可能会滤（桌面、文稿那几项当年实测会），没机器验；有人报搜不到再在这一页加一行「允许访问」去读盘根
    let access = UserDefaults.standard.bool(forKey: Prefs.folderAccessRequested)
    for path in FileSearch.expandVolumes(added, mounted: FileSearch.mountedVolumes()) {
      Task { _ = await PathBrowser.read(path, folderAccess: access, volumes: true) }
    }
  }
}

/// 一行：盘或文件夹的符号、名字（路径最后一段）、路径；/Volumes 下那块盘没挂着时路径后面写「（未连接）」。不碰盘
private struct ScopeRow: View {
  let path: String
  let connected: Bool

  var body: some View {
    HStack(spacing: 8) {
      Image(systemName: path.hasPrefix("/Volumes/") ? "externaldrive.fill" : "folder.fill")
        .foregroundStyle(.secondary)
        .frame(width: 16)
      Text(verbatim: (path as NSString).lastPathComponent)
        .lineLimit(1)
        .truncationMode(.tail)
      let shown = (path as NSString).abbreviatingWithTildeInPath
      Group {
        if connected { Text(verbatim: shown) } else { Text("\(shown)（未连接）") }
      }
      .foregroundStyle(.secondary)
      .lineLimit(1)
      .truncationMode(.middle)
      Spacer(minLength: 0)
    }
    .frame(height: OrderedList.rowHeight - 8)
    .help(Text(verbatim: path))
    .accessibilityElement(children: .combine)
  }
}
