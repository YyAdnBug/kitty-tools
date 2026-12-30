// 启动台图标上的右键菜单（2026-12-30，用户「先做这三样」）：右键、⌃ 点图标（连名字）弹系统菜单，旁白走「显示菜单」动作。
// App：打开、在访达中显示、（搜索里）显示它在哪儿、移到文件夹 ▸ / 移出文件夹、从启动台隐藏、（App Store 装的）删除…；
// 文件夹：打开、改名、解散。事件在 LaunchpadPanel.sendEvent 里截下来，到不了 SwiftUI 的按下手势——不然 ⌃ 点会先当成拿起图标。
// 点到哪一格按模型自己的格子算式认（同拖动落点），不靠界面。不做「移到第 N 页」：不留空位时每页往前挨着排，落点说不准。

import AppKit
import SwiftUI

/// 菜单是哪一个图标的
nonisolated enum LaunchpadMenuTarget: Equatable {
  case app(LaunchpadAppRef)
  case folder(UUID)
}

extension LaunchpadTile {
  var menuTarget: LaunchpadMenuTarget? {
    app.map { .app($0) } ?? folder.map { .folder($0.id) }
  }
}

extension LaunchpadModel {
  /// 指针下面是哪个图标（图标连它的名字）；空白处、正在拖、正在收起时 nil
  func menuTarget(at point: CGPoint) -> LaunchpadMenuTarget? {
    guard drag == nil, !isSwiping, !isClosing else { return nil }
    let metrics = metrics
    /// 一格里能点出菜单的那一块：图标（连选中底）到名字那一行；图标中心比格子中心高 iconLift
    func hits(_ center: CGPoint, icon: CGFloat) -> Bool {
      let side = icon * 1.22
      return CGRect(
        x: center.x - side / 2, y: center.y - LaunchpadMetrics.iconLift - side / 2,
        width: side, height: side + 6 + LaunchpadMetrics.folderLabelHeight
      ).contains(point)
    }
    if openFolderID != nil {
      guard let index = folderCell(at: point), let ref = folderApps[safe: index],
        hits(folderCellCenter(index), icon: metrics.folderIcon)
      else { return nil }
      return .app(ref)
    }
    if showsFrequent, let grid = gridFrames[page] {
      // 常用那一排就在网格正上方、同样的格子宽，高一格
      let row = grid.offsetBy(dx: 0, dy: metrics.frequentTop - metrics.gridTop)
      if let index = Self.cellIndex(at: point, in: row, metrics: metrics), index < columns,
        let ref = frequent[safe: index]
      {
        let cell = Self.cellRect(index, in: row, metrics: metrics)
        if hits(CGPoint(x: cell.midX, y: cell.midY), icon: metrics.icon) { return .app(ref) }
        return nil
      }
    }
    guard let grid = gridFrames[page],
      let index = Self.cellIndex(at: point, in: grid, metrics: metrics),
      let tile = tile(at: index), let center = cellCenter(page: page, index: index),
      hits(center, icon: metrics.icon)
    else { return nil }
    return tile.menuTarget
  }

  /// 旁白的「显示菜单」：鼠标指针不一定在这儿，弹在屏幕中间
  func showMenu(_ target: LaunchpadMenuTarget) {
    onShowMenu(target, CGPoint(x: screenSize.width / 2, y: screenSize.height / 2))
  }

  func menuItems(for target: LaunchpadMenuTarget) -> [ActionMenu.Item] {
    switch target {
    case .app(let ref): app(ref).map { appItems($0, ref: ref) } ?? []
    case .folder(let id): folderItems(id)
    }
  }

  private func appItems(_ app: LaunchpadProjectApp, ref: LaunchpadAppRef) -> [ActionMenu.Item] {
    var items = [
      ActionMenu.Item(title: "打开") { [weak self] in self?.open(app: ref) },
      ActionMenu.Item(title: "在访达中显示") { [weak self] in self?.onReveal(app) },
    ]
    // 不在布局里的只有隐藏着的（从搜索里找到的）：给它放回来的那一项
    guard let place = layout.locateAnyApp(ref.id) else {
      items.append(
        ActionMenu.Item(title: "在启动台里显示", section: 1) { [weak self] in
          self?.onHide(app, false)
        })
      return items
    }
    if isSearching {
      items.append(
        ActionMenu.Item(title: "显示它在哪儿") { [weak self] in self?.showPlace(ofApp: ref.id) })
    }
    let folders = layout.tiles.compactMap(\.folder).filter { $0.id != place.folder }
    if !folders.isEmpty {
      items.append(
        ActionMenu.Item(
          title: "移到文件夹", section: 1,
          submenu: folders.map { folder in
            ActionMenu.Item(title: "\(folder.name)", id: folder.id.uuidString) { [weak self] in
              self?.move(app: ref.id, toFolder: folder.id)
            }
          }))
    }
    if place.folder != nil {
      items.append(
        ActionMenu.Item(title: "移出文件夹", section: 1) { [weak self] in
          self?.moveOutOfFolder(app: ref.id)
        })
    }
    items.append(
      ActionMenu.Item(title: "从启动台隐藏", section: 2) { [weak self] in self?.onHide(app, true) })
    if LaunchpadCatalog.canDelete(app) {
      items.append(
        ActionMenu.Item(title: "删除…", section: 3, isDestructive: true) { [weak self] in
          self?.requestDelete(app)
        })
    }
    return items
  }

  private func folderItems(_ id: UUID) -> [ActionMenu.Item] {
    guard let folder = folder(id) else { return [] }
    return [
      ActionMenu.Item(title: "打开") { [weak self] in self?.openFolder(id) },
      ActionMenu.Item(title: "改名") { [weak self] in
        self?.renamesOpenedFolder = true
        self?.openFolder(id)
      },
      ActionMenu.Item(title: "解散文件夹", section: 1) { [weak self] in
        guard let self else { return }
        Log.launchpad.info("菜单：解散文件夹（\(folder.apps.count) 个 App）")
        let before = layout
        commitFromMenu(before.dissolving(id, capacity: capacity))
        onDissolve(folder, before)
      },
    ]
  }

  func move(app appID: String, toFolder id: UUID) {
    guard let ref = layout.appRef(appID) else { return }
    Log.launchpad.info("菜单：移到文件夹")
    commitFromMenu(
      layout.adding(appID, to: id, capacity: capacity, keepsGaps: keepsGaps),
      // 搜着的时候 page 是结果的页号，不跟着布局减
      sourcePageGoes: !isSearching && pageGoes(without: LaunchpadTile.app(ref).id))
  }

  /// 移出文件夹：放在文件夹后面那一格（同拖出来直接松手）
  func moveOutOfFolder(app appID: String) {
    guard let place = layout.locateAnyApp(appID), let folder = place.folder,
      let ref = layout.appRef(appID)
    else { return }
    Log.launchpad.info("菜单：移出文件夹")
    commitFromMenu(
      keepsGaps
        ? layout.putting(
          LaunchpadTile.app(ref).id, toPage: place.page, slot: place.tile + 1, capacity: capacity)
        : layout.draggingOut(appID, from: folder, capacity: capacity))
  }

  /// 搜索结果「显示它在哪儿」：清掉搜索，翻到它那一页（在文件夹里就打开文件夹）、选中它
  func showPlace(ofApp appID: String) {
    Log.launchpad.info("菜单：显示它在哪儿")
    query = ""  // 先清：搜索中压着的改动（刚隐藏的那个）这时才落下，后面的会往前挪
    guard let place = layout.locateAnyApp(appID) else { return }
    go(to: place.page)
    if let folder = place.folder {
      openFolder(folder)
      goToFolderPage(place.innerPage)
      selected = place.innerIndex
    } else {
      selected = place.tile
    }
  }
}
