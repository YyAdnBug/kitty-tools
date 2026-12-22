// 剪贴板面板交互（体检第 3 批）的纯逻辑单测：JSON 默认美化与缓存、条目消失后选中挪到下一条、多选随搜索裁剪、
// 右键 / ⌘Y「复制」只复制被点的那条、菜单开着时过滤框的编辑键、⌘K 与右键同一份动作表（分节、子列表、按类型的动作）、
// 共用的菜单过滤（拼音前缀）、钉到屏幕的位置、复制路径、拖出去的剪贴板条目、对话框能否保存、⌘Y 里的纯文本复制、
// 判定「行标题已显示全」的条目在行里真的没被截断（把行画在屏外窗口里比像素）、行右侧的字停在行的右边线上、
// 缩略图缓存的记账和大卡档的丢弃、搜索框空着时空格开关放大预览。
// 用内存库 + 临时目录，不碰真实数据；不跑会真的打开网址 / 文件、弹面板的动作。

import AppKit
import Carbon.HIToolbox
import Foundation
import SwiftUI
import Testing

@testable import KittyTools

struct ClipboardPanelTests {
  let directory = FileManager.default.temporaryDirectory.appending(path: UUID().uuidString)

  private func makeModel(_ texts: [String]) throws -> (ClipboardPanelModel, ClipboardStore) {
    try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
    let store = try ClipboardStore(
      db: Database(path: ":memory:"), images: ImageStore(directory: directory))
    // 先记的在下面：texts[0] 是最新的一条（列表第一行）
    for (index, text) in texts.enumerated().reversed() {
      var item = ClipItem(kind: .text, copiedAt: Date.now.addingTimeInterval(-Double(index + 1)))
      item.text = text
      store.record(item)
    }
    let model = ClipboardPanelModel(store: store)
    model.writeClipboard = { _ in }
    return (model, store)
  }

  private func key(_ code: Int, _ flags: NSEvent.ModifierFlags = .command) throws -> NSEvent {
    try #require(
      NSEvent.keyEvent(
        with: .keyDown, location: .zero, modifierFlags: flags, timestamp: 0, windowNumber: 0,
        context: nil, characters: "", charactersIgnoringModifiers: "", isARepeat: false,
        keyCode: UInt16(code)))
  }

  private func item(_ model: ClipboardPanelModel, _ text: String) throws -> ClipItem {
    try #require(model.store.items.first { $0.text == text })
  }

  /// JSON 默认美化（体检 A10）：换条目不复位，一次呼出里点过「原文」就一直看原文，收起面板（reset）才回到美化；
  /// 美化结果按条目缓存，编辑正文后清掉
  /// 刚改过搜索词（不到 0.2 s）：结果变了时面板高度直接到位（美化与提速 P3）；停下来之后的变化照常动画
  @Test func typingResizesInstantly() {
    let gap = LauncherModel.typingGap
    #expect(ClipboardPanelModel.isTyping(100, now: 100.01))
    #expect(ClipboardPanelModel.isTyping(100, now: 100 + gap / 2))
    #expect(!ClipboardPanelModel.isTyping(100, now: 100 + gap))
    #expect(!ClipboardPanelModel.isTyping(0, now: 100))
  }

  @Test func jsonPrettyByDefault() throws {
    let (model, _) = try makeModel([#"{"b":1,"a":[2]}"#, "普通文本", #"{"x":true}"#])
    let json = try item(model, #"{"b":1,"a":[2]}"#)
    #expect(model.prettyJSON)
    #expect(model.displayText(of: json).contains("\n"))
    model.prettyJSON = false
    model.select(try item(model, "普通文本"))
    model.select(json)
    #expect(!model.prettyJSON && model.displayText(of: json) == #"{"b":1,"a":[2]}"#)
    model.query = "x"
    #expect(!model.prettyJSON)
    model.reset()
    #expect(model.prettyJSON)
    #expect(model.displayText(of: json).hasPrefix("{\n"))
    model.edit(json.id, text: #"{"c":3}"#)
    let edited = try item(model, #"{"c":3}"#)
    #expect(model.displayText(of: edited).contains(#""c" : 3"#))
    #expect(model.actions(for: edited, targets: [edited]).contains { $0.title == "显示原文" })
  }

  /// 另一台改了正文（同步直接换已有编号的正文，不经 edit）：链接、形态、美化都跟着新正文走（第三轮体检 B8）；删掉的
  /// 条目收起面板时从缓存里裁掉
  @Test func cachesFollowTextChangedElsewhere() throws {
    let (model, store) = try makeModel(["看 https://example.com/a 这篇", #"{"b":1}"#, "留着"])
    let link = try item(model, "看 https://example.com/a 这篇")
    let json = try item(model, #"{"b":1}"#)
    #expect(model.firstLink(of: link)?.absoluteString == "https://example.com/a")
    #expect(model.contentForm(of: json) == .json)
    #expect(model.displayText(of: json).contains(#""b" : 1"#))
    store.update([link.id]) { $0.text = "改成 https://example.com/b 了" }
    store.update([json.id]) { $0.text = #"{"c":2}"# }
    let moved = try item(model, "改成 https://example.com/b 了")
    #expect(model.firstLink(of: moved)?.absoluteString == "https://example.com/b", "不再开旧网址")
    #expect(model.displayText(of: try item(model, #"{"c":2}"#)).contains(#""c" : 2"#))
    store.update([json.id]) { $0.text = "不是 JSON 了" }
    #expect(model.contentForm(of: try item(model, "不是 JSON 了")) == nil, "形态标签跟着变")
    #expect(model.cachedEntries.forms == 1 && model.cachedEntries.links == 1)
    store.delete([link.id, json.id])
    model.reset()
    #expect(model.cachedEntries.forms == 0 && model.cachedEntries.links == 0, "删掉的不留")
    _ = model.contentForm(of: try item(model, "留着"))
    model.reset()
    #expect(model.cachedEntries.forms == 1, "还在的留着（按形态筛选要问整个历史）")
  }

  /// 条目从列表消失后选中挪到下一条（体检 B7）：连按 ⌘⌫ 删的是第 3、4 条，不会跳回第一条；删最后一条挪到上一条；
  /// 「收藏」范围里 ⌘D 取消收藏、收藏夹筛选里移出同样；⌘Z 后选中回来的那批里最靠前的那条
  @Test func selectionMovesAwayFromRemoved() throws {
    let (model, store) = try makeModel(["1", "2", "3", "4", "5"])
    model.select(try item(model, "3"))
    #expect(model.handleKeyEquivalent(try key(kVK_Delete)))
    #expect(model.selectedItem?.text == "4")
    #expect(model.handleKeyEquivalent(try key(kVK_Delete)))
    #expect(model.selectedItem?.text == "5")
    #expect(store.items.map(\.text) == ["1", "2", "5"])
    model.delete([try item(model, "5").id])
    #expect(model.selectedItem?.text == "2")
    // ⌘Z 撤最近一批（5），选中它
    model.undoDelete()
    #expect(model.selectedItem?.text == "5")
    model.undoDelete()
    #expect(model.selectedItem?.text == "4")
    // 选中的不在删掉的里面：不动
    model.select(try item(model, "1"))
    model.delete([try item(model, "2").id])
    #expect(model.selectedItem?.text == "1")
    // 「收藏」范围里取消收藏：这行消失，选中下一条（现在是 1 4 5）
    #expect(store.items.map(\.text) == ["1", "4", "5"])
    store.toggleFavorite(Set(store.items.map(\.id)))
    model.scope = .favorites
    model.select(try item(model, "4"))
    model.toggleFavorite([try item(model, "4").id])
    #expect(model.selectedItem?.text == "5")
    // 收藏夹筛选里移出收藏夹：同样
    let group = try #require(store.createGroup(named: "工作"))
    model.scope = .all
    model.assign(Set(store.items.map(\.id)), to: group.id)
    model.groupFilter = .group(group.id)
    model.select(try item(model, "1"))
    model.assign([try item(model, "1").id], to: nil)
    #expect(model.selectedItem?.text == "4")
  }

  /// 多选随搜索 / 筛选裁剪（体检 B8）：勾 3 条后输入只命中其中 1 条的词，底栏「已选 1 条」、⌘⌫ 只删这 1 条；
  /// 一条都看不见了就退出多选
  @Test func multiSelectionFollowsFilter() throws {
    let (model, store) = try makeModel(["苹果", "香蕉", "橙子", "葡萄"])
    model.multiSelection = Set(store.items.prefix(3).map(\.id))
    model.query = "香蕉"
    #expect(model.multiSelection == [try item(model, "香蕉").id])
    #expect(model.targets.map(\.text) == ["香蕉"])
    #expect(model.handleKeyEquivalent(try key(kVK_Delete)))
    #expect(store.items.map(\.text) == ["苹果", "橙子", "葡萄"])
    #expect(model.multiSelection.isEmpty)
    model.query = ""
    model.multiSelection = [try item(model, "苹果").id]
    model.query = "葡萄"
    #expect(model.multiSelection.isEmpty)
  }

  /// X20：片段里有 {input}：复制先开填空对话框，填完才写剪贴板、用填的字；那条这期间删了就说没能复制
  @Test func fillInputsBeforeCopying() throws {
    let (model, store) = try makeModel(["一"])
    var snippet = ClipItem(kind: .text)
    snippet.text = "你好 {input:称呼}，{input:称呼}"
    snippet.isSnippet = true
    store.record(snippet)
    var written: [String] = []
    model.writeClipboard = { written.append($0.first?.string(forType: .string) ?? "") }
    let item = try #require(store.items.first { $0.isSnippet })
    model.copy([item])
    guard case .fill(let fill)? = model.dialog else {
      Issue.record("没开填空对话框")
      return
    }
    #expect(written.isEmpty && fill.labels == ["称呼"] && fill.copies)
    model.finishFill(fill, values: ["称呼": "张三"])
    #expect(model.dialog == nil && written == ["你好 张三，张三"])
  }

  /// 右键 / ⌘Y 页脚「复制」只复制被点的那一条，不管勾选了什么（体检 B9）
  @Test func copyTargetsTheClickedItem() throws {
    let (model, store) = try makeModel(["一", "二", "三"])
    var written: [String] = []
    model.writeClipboard = { written.append($0.first?.string(forType: .string) ?? "") }
    model.multiSelection = Set(store.items.prefix(2).map(\.id))
    let third = try item(model, "三")
    try #require(model.actions(for: third, targets: [third]).first { $0.title == "仅复制" }).run()
    #expect(written == ["三"])
    model.copySelection()
    #expect(written.last == "二\n一")
  }

  /// 菜单开着、过滤框里有字时，⌘⌫ ⌘A ⌘V ⌘X ⌘Z 交给过滤框（菜单留着、不删条目）；过滤框空着时 ⌘⌫ 照常删除并关菜单（体检 B10）
  @Test func paletteKeepsEditingKeys() throws {
    let (model, store) = try makeModel(["一", "二"])
    model.palette = .actions
    model.actionQuery = "复制"
    for code in [kVK_Delete, kVK_ANSI_A, kVK_ANSI_V, kVK_ANSI_X, kVK_ANSI_Z] {
      #expect(!model.handleKeyEquivalent(try key(code)))
      #expect(model.palette == .actions)
    }
    #expect(store.items.count == 2)
    model.actionQuery = ""
    #expect(model.handleKeyEquivalent(try key(kVK_Delete)))
    #expect(model.palette == nil && store.items.count == 1)
    // 没做的键（⌘V 交还系统）不关菜单
    model.palette = .filters
    #expect(!model.handleKeyEquivalent(try key(kVK_ANSI_V)))
    #expect(model.palette == .filters)
    // 大写锁定开着 ⌘⌫ 也认
    model.palette = nil
    #expect(model.handleKeyEquivalent(try key(kVK_Delete, [.command, .capsLock])))
    #expect(store.items.isEmpty)
  }

  /// 没开菜单时 ← 交还搜索框移光标（只有 ⌘K / 收藏夹列表开着、过滤词为空时 ← 才是回上一级 / 关菜单）
  @Test func moveLeftReachesSearchField() throws {
    let (model, _) = try makeModel(["一"])
    model.query = "abc"
    #expect(!model.handleCommand(#selector(NSResponder.moveLeft(_:))))
    model.query = ""
    #expect(!model.handleCommand(#selector(NSResponder.moveLeft(_:))))
    model.palette = .filters
    #expect(!model.handleCommand(#selector(NSResponder.moveLeft(_:))))
    model.palette = .groups
    #expect(model.handleCommand(#selector(NSResponder.moveLeft(_:))) && model.palette == nil)
  }

  /// 多选底栏「收藏夹…」的列表：勾选清空（取消、删除、Esc）时跟着关，不改去对着单条选中项
  @Test func groupsListClosesWithMultiSelection() throws {
    let (model, store) = try makeModel(["一", "二", "三"])
    store.createGroup(named: "工作")
    model.multiSelection = [try item(model, "一").id, try item(model, "二").id]
    model.palette = .groups
    model.multiSelection.remove(try item(model, "一").id)
    #expect(model.palette == .groups)  // 还勾着一条：照常
    model.multiSelection = []
    #expect(model.palette == nil)
    model.multiSelection = [try item(model, "三").id]
    model.palette = .groups
    model.delete(model.multiSelection)
    #expect(model.multiSelection.isEmpty && model.palette == nil)
  }

  /// ⌘K 与右键同一份动作表（体检 B12）：顺序、名字、分节一致；替代粘贴 / 复制为纯文本只给带格式的；按类型的动作带键位
  /// （翻译 ⌘T、打开链接 / 打开 ⌘O、在访达中显示 ⌘R、复制路径 ⌥⌘C、图片钉到屏幕，体检 B14 D1 D2）；一条文字第一节末尾有
  /// 「转换 ›」（第七轮体检 N1，子列表的内容在 TextTransformTests）
  @Test func actionTable() throws {
    let (model, store) = try makeModel(["看 https://example.com/a 这篇", "纯文本"])
    let link = try item(model, "看 https://example.com/a 这篇")
    model.select(link)
    let menu = model.actions(for: link, targets: [link])
    #expect(model.actions.map(\.title) == menu.map(\.title))
    #expect(
      menu.map(\.title) == [
        "粘贴", "仅复制", "转换", "打开链接", "钉到屏幕", "翻译", "放大预览", "收藏", "置顶", "放进新收藏夹…", "存为片段",
        "备注…", "编辑内容…", "删除", "清空普通历史…",
      ])
    #expect(menu.map(\.section) == [0, 0, 0, 1, 1, 1, 1, 2, 2, 2, 2, 2, 2, 3, 4])
    #expect(menu.first { $0.title == "转换" }?.submenu?.isEmpty == false)
    #expect(menu.first { $0.title == "打开链接" }?.shortcut == "⌘O")
    #expect(menu.first { $0.title == "翻译" }?.shortcut == "⌘T")
    #expect(menu.last?.isDestructive == true)
    // 带格式的文本才有替代粘贴（「粘贴为纯文本」，开了默认纯文本是「保留格式粘贴」）和「复制为纯文本」
    store.update([link.id]) { $0.richType = .rtf }
    let rich = try item(model, "看 https://example.com/a 这篇")
    #expect(
      model.actions(for: rich, targets: [rich]).prefix(4).map(\.title) == [
        "粘贴", String(localized: model.alternatePasteTitle), "仅复制", "复制为纯文本",
      ])
    // 编辑正文后「打开链接」跟着变（链接按条目缓存，编辑时清掉，体检 B18）
    model.edit(link.id, text: "没有网址了")
    let edited = try item(model, "没有网址了")
    #expect(!model.actions(for: edited, targets: [edited]).contains { $0.title == "打开链接" })
    // 文件：打开 ⌘O、在访达中显示 ⌘R、复制路径 ⌥⌘C；没有翻译、编辑
    var file = ClipItem(kind: .file)
    file.filePaths = ["/tmp/a.txt", "/tmp/b.txt"]
    store.record(file)
    let files = model.actions(for: file, targets: [file])
    #expect(files.first { $0.title == "打开" }?.shortcut == "⌘O")
    #expect(files.first { $0.title == "在访达中显示" }?.shortcut == "⌘R")
    #expect(files.first { $0.title == "复制路径" }?.shortcut == "⌥⌘C")
    #expect(!files.contains { $0.title == "翻译" || $0.title == "编辑内容…" || $0.title == "钉到屏幕" })
    // 图片：钉到屏幕；多选时只给批量操作（没有备注、放大预览）
    var image = ClipItem(kind: .image)
    image.image = .init(width: 4, height: 2, byteCount: 1, sha256: "p")
    store.record(image)
    #expect(model.actions(for: image, targets: [image]).contains { $0.title == "钉到屏幕" })
    let batch = model.actions(for: image, targets: [file, image])
    #expect(batch.first?.title == "依次粘贴")
    #expect(batch.contains { $0.title == "钉到屏幕" })
    #expect(!batch.contains { $0.title == "备注…" || $0.title == "放大预览" })
  }

  /// ⌘K / 右键最后一节的「清空普通历史…」（issue #62）：只在「全部」范围、还有普通历史时给；先开确认卡，Esc 取消，
  /// ↩ 清空——收藏、片段留着，撤销栈先提交（之前删掉的那批也找不回来），勾选跟着清掉
  @Test func clearsOrdinaryHistory() throws {
    let (model, store) = try makeModel(["一", "二", "三", "四"])
    store.toggleFavorite([try item(model, "一").id])
    store.markSnippet(try item(model, "二").id)
    let ordinary = try item(model, "三")
    func clearAction(_ item: ClipItem) -> ActionMenu.Item? {
      model.actions(for: item, targets: [item]).first { $0.title == "清空普通历史…" }
    }
    let action = try #require(clearAction(ordinary))
    #expect(action.isDestructive && action.section == 4)
    // 收藏 / 片段范围里不给（清的不是这一页上的东西）
    model.scope = .favorites
    #expect(clearAction(try item(model, "一")) == nil)
    model.scope = .all
    // 删掉一条（进撤销栈）再清空：Esc 只关确认卡，什么都不删
    model.delete([try item(model, "四").id])
    // 卡开着时打字 = 没注意到卡：收起卡，接着按 ↩ 不会清空（第七轮体检 E1）
    action.run()
    model.query = "二"
    #expect(model.dialog == nil && store.items.count == 3)
    model.query = ""
    model.multiSelection = [ordinary.id, try item(model, "一").id]
    action.run()
    #expect(model.isConfirmingClear)
    #expect(model.handleCommand(#selector(NSResponder.cancelOperation(_:))))
    #expect(model.dialog == nil && store.items.count == 3)
    action.run()
    #expect(model.handleCommand(#selector(NSResponder.insertNewline(_:))))
    #expect(model.dialog == nil && model.toast == nil)
    #expect(Set(store.items.compactMap(\.text)) == ["一", "二"])
    #expect(!store.canUndo)
    #expect(model.multiSelection == [try item(model, "一").id])
    // 只剩收藏和片段：不再给
    #expect(clearAction(try item(model, "一")) == nil)
  }

  /// 文字条目也能钉到屏幕（2026-11-05，排成卡片，同「钉住剪贴板内容」）：只有空白的文字、文件不钉；
  /// 多选里有能钉的就给批量的「钉到屏幕」，只钉能钉的那几条
  @Test func pinsTextItems() async throws {
    let (model, _) = try makeModel(["  缩进的一行\n\n"])
    let text = try item(model, "  缩进的一行\n\n")
    var blank = ClipItem(kind: .text)
    blank.text = " \n\t "
    var file = ClipItem(kind: .file)
    file.filePaths = ["/tmp/a.txt"]
    #expect(ClipboardPanelModel.isPinnable(text))
    #expect(!ClipboardPanelModel.isPinnable(blank) && !ClipboardPanelModel.isPinnable(file))
    #expect(!model.actions(for: blank, targets: [blank]).contains { $0.title == "钉到屏幕" })
    #expect(model.actions(for: text, targets: [file, text]).contains { $0.title == "钉到屏幕" })
    var pinned: [CGImage] = []
    model.pinImage = { image, _ in pinned.append(image) }
    model.pin([blank, file, text])
    for _ in 0..<20 where pinned.isEmpty { await Task.yield() }
    #expect(pinned.count == 1)
  }

  /// ⌘T 翻译单选且可翻译的条目，⌘K 行写 ⌘T（体检 B14）；只勾了一条时对着那一条
  @Test func commandTTranslates() throws {
    let (model, _) = try makeModel(["hello", "world"])
    var translated: [String] = []
    model.openTranslate = { translated.append($0) }
    #expect(model.handleKeyEquivalent(try key(kVK_ANSI_T)))
    model.multiSelection = [try item(model, "world").id]
    #expect(model.handleKeyEquivalent(try key(kVK_ANSI_T)))
    #expect(translated == ["hello", "world"])
  }

  /// ⌘K 的子列表（体检 C3）：→ / ↩ 进「移到收藏夹」，过滤词只过滤这一级，← / Esc 回到第一级并选中进去的那一行，
  /// 再 Esc 关菜单
  @Test func submenuNavigation() throws {
    let (model, store) = try makeModel(["一"])
    store.createGroup(named: "工作")
    store.createGroup(named: "生活")
    model.palette = .actions
    let index = try #require(model.filteredActions.firstIndex { $0.id == "groups" })
    model.actionSelection = index
    #expect(model.handleCommand(#selector(NSResponder.moveRight(_:))))
    #expect(model.submenuTitle == "移到收藏夹")
    #expect(model.filteredActions.map(\.title) == ["工作", "生活", "新建收藏夹…"])
    model.actionQuery = "sh"  // 拼音首字母
    #expect(model.filteredActions.map(\.title) == ["生活"])
    #expect(!model.handleCommand(#selector(NSResponder.moveLeft(_:))))  // 有过滤词：← 移光标
    model.actionQuery = ""
    #expect(model.handleCommand(#selector(NSResponder.moveLeft(_:))))
    #expect(
      model.submenuTitle == nil && model.palette == .actions && model.actionSelection == index)
    model.runSelectedAction()  // ↩ 也进
    #expect(model.submenuTitle == "移到收藏夹")
    #expect(model.handleCommand(#selector(NSResponder.cancelOperation(_:))))
    #expect(model.submenuTitle == nil && model.palette == .actions)
    #expect(model.handleCommand(#selector(NSResponder.cancelOperation(_:))))
    #expect(model.palette == nil)
    // 子列表里选收藏夹：执行并关菜单
    model.palette = .actions
    model.actionSelection = index
    model.runSelectedAction()
    model.runSelectedAction()
    #expect(model.palette == nil && store.items[0].groupID == store.groups[0].id)
  }

  /// 三个动作菜单共用的过滤（体检 C4）：标题 / 说明子串（不分大小写、全半角），中文标题的全拼和首字母前缀；保持原顺序
  @Test func menuFilterMatchesPinyin() {
    let items =
      ["翻译", "在访达中显示", "复制路径", "JSON"].map { ActionMenu.Item(title: $0) }
      + [ActionMenu.Item(title: "Safari", detail: "来源 3")]
    let titles = { (query: String) in ActionMenu.filter(items, query: query).map(\.title) }
    #expect(titles("fy") == ["翻译"])
    #expect(titles("fanyi") == ["翻译"])
    #expect(titles("zfd") == ["在访达中显示"])
    #expect(titles("访达") == ["在访达中显示"])
    #expect(titles("ｊｓｏｎ") == ["JSON"])
    #expect(titles("来源") == ["Safari"])
    #expect(titles(" ") == items.map(\.title))
    // 拼音只认前缀：「ssd」不是任何标题的开头
    #expect(titles("ssd").isEmpty)
  }

  /// 菜单高度（体检 C3）：分节线上下各 4 pt + 0.5 pt；超过 8.5 行时截在那一行的一半（有分节线也露出半行，看得出能滚）
  @Test func menuHeightShowsHalfRow() {
    let row: CGFloat = 28
    let plain = (0..<12).map { ActionMenu.Item(title: "\($0)") }
    #expect(ActionMenu.height(plain, maxRows: 8.5) == row * 8.5)
    #expect(ActionMenu.height(Array(plain.prefix(3)), maxRows: 8.5) == row * 3)
    #expect(ActionMenu.height([], maxRows: 8.5) == row)
    let sectioned = (0..<12).map { ActionMenu.Item(title: "\($0)", section: $0 / 3) }
    #expect(ActionMenu.height(Array(sectioned.prefix(6)), maxRows: 8.5) == row * 6 + 8.5)
    // 8 行 + 2 条分节线 = 241 > 238：第 8 行（下标 7）只露一半
    let expected: CGFloat = 28 * 7 + 8.5 * 2 + 14
    #expect(ActionMenu.height(sectioned, maxRows: 8.5) == expected)
    // 8 行后接分节线：第 9 行从 232.5 开始，半行到 246.5 超了 238，截在第 8 行的一半；截出来的高都不超过 8.5 行
    let late = (0..<12).map { ActionMenu.Item(title: "\($0)", section: $0 < 8 ? 0 : 1) }
    #expect(ActionMenu.height(late, maxRows: 8.5) == row * 7 + row / 2)
    for split in 1..<12 {
      let items = (0..<12).map { ActionMenu.Item(title: "\($0)", section: $0 < split ? 0 : 1) }
      #expect(ActionMenu.height(items, maxRows: 8.5, contrast: .increased) <= row * 8.5)
    }
    // 子列表：顶行「‹ 标题」+ 分节线（≤ 37）连同滚动区不比第一级高
    let header = row + 1 + 8
    #expect(ActionMenu.height(plain, maxRows: 8.5, header: true) + header <= row * 8.5)
  }

  /// ↑↓ 选到哪一行，菜单就把那一行整行滚进来（2026-10-07 用户报：⌘K 里按 ↓ 到最后的「删除」，选中了却没滚出来）。
  /// 照文本条目的 ⌘K 摆 4 + 2 + 5 + 1 行四节（8.5 行高放不下）：↓ 一路到底、↑ 一路到顶、再首尾各绕一次，每一步选中行
  /// 都完整在滚动区里。出事的是每一节的第一行：它前面有一条分节线，往下选到它时以前只把分节线滚了出来。
  /// 屏外窗口，不弹面板、不抢键盘
  @Test func menuRevealsSelectedRow() throws {
    let sections = [0, 0, 0, 0, 1, 1, 2, 2, 2, 2, 2, 3]
    let items = sections.enumerated().map {
      ActionMenu.Item(title: "动作 \($0.offset)", section: $0.element)
    }
    // 每一行的顶（滚动内容坐标）：行 28，分节线上下各 4 + 0.5
    var tops: [CGFloat] = []
    var y: CGFloat = 0
    for (index, section) in sections.enumerated() {
      if index > 0, sections[index - 1] != section { y += 8.5 }
      tops.append(y)
      y += ActionMenu.rowHeight
    }
    let menu = { (selection: Int) in
      ActionMenu(items: items, selection: selection, maxRows: 8.5) { _ in }
    }
    let host = NSHostingView(rootView: menu(0))
    let window = NSWindow(
      contentRect: NSRect(x: -20000, y: -20000, width: ActionMenu.width, height: 300),
      styleMask: [.borderless], backing: .buffered, defer: false)
    window.contentView = host
    window.orderFront(nil)
    defer { window.orderOut(nil) }
    let settle = { for _ in 0..<3 { RunLoop.main.run(until: .now.addingTimeInterval(0.1)) } }
    settle()
    func scrollViews(in view: NSView) -> [NSScrollView] {
      ((view as? NSScrollView).map { [$0] } ?? []) + view.subviews.flatMap(scrollViews(in:))
    }
    let scroll = try #require(scrollViews(in: host).first)
    let document = try #require(scroll.documentView)
    #expect(scroll.documentVisibleRect.height == ActionMenu.height(items, maxRows: 8.5))
    #expect(document.bounds.height == y)
    /// 可见区在滚动内容里从上往下数的起止
    func visible() -> ClosedRange<CGFloat> {
      let rect = scroll.documentVisibleRect
      return document.isFlipped
        ? rect.minY...rect.maxY
        : document.bounds.height - rect.maxY...document.bounds.height - rect.minY
    }
    func select(_ index: Int) {
      host.rootView = menu(index)
      let bottom = tops[index] + ActionMenu.rowHeight
      var (shown, isShown) = (visible(), false)
      // 滚动落在后面一拍：至少等两拍再看，没露全最多等到 0.3 s
      for turn in 1...6 where !(isShown && turn > 2) {
        RunLoop.main.run(until: .now.addingTimeInterval(0.05))
        shown = visible()
        isShown = shown.lowerBound <= tops[index] + 0.5 && bottom <= shown.upperBound + 0.5
      }
      #expect(isShown, "第 \(index) 行 \(tops[index])…\(bottom)，可见区 \(shown)")
    }
    for index in items.indices { select(index) }
    for index in items.indices.reversed() { select(index) }
    // 第一行按 ↑ 绕到最后一行、最后一行按 ↓ 绕回第一行
    select(items.count - 1)
    select(0)
    // 从子列表回第一级：整张列表换回来的同一拍选中进去的那一行（第 7 行，不滚的话只露一半）
    host.rootView = ActionMenu(
      items: (0..<3).map { ActionMenu.Item(title: "收藏夹 \($0)") }, selection: 0,
      header: "移到收藏夹", maxRows: 8.5
    ) { _ in }
    settle()
    select(7)
  }

  /// 钉到屏幕的位置（体检 D1）：像素 ÷ 屏幕倍率 = 点尺寸，放在可见区中央；超过可见区 80% 等比缩小；第 N 张往右下错开 24 pt
  @Test func pinFrame() {
    let visible = CGRect(x: 0, y: 40, width: 1440, height: 860)
    let small = ClipboardPanelModel.pinFrame(
      pixels: CGSize(width: 800, height: 400), scale: 2, visible: visible, index: 0)
    #expect(small == CGRect(x: 520, y: 370, width: 400, height: 200))
    let big = ClipboardPanelModel.pinFrame(
      pixels: CGSize(width: 6000, height: 4000), scale: 2, visible: visible, index: 0)
    #expect(big.width == 1032 && big.height == 688)  // 按高 860 × 0.8 缩
    #expect(abs(big.midX - visible.midX) <= 0.5 && abs(big.midY - visible.midY) <= 0.5)
    let second = ClipboardPanelModel.pinFrame(
      pixels: CGSize(width: 800, height: 400), scale: 2, visible: visible, index: 1)
    #expect(second.origin == CGPoint(x: small.minX + 24, y: small.minY - 24))
  }

  /// ⌘Y 大卡放图片时的窗口尺寸：放得下按原尺寸（点 = 像素 ÷ 屏幕倍率，加四周 52、页眉页脚 134、识别文字 170）；
  /// 屏幕放不下时图片等比缩小、窗口跟着图片的比例走——宽高各夹各的话图片区比图片宽出一截，图片旁边空一大块
  /// （用户 2026-10-01 报告的两张）；再小不小于 560 × 420
  @Test func quickLookSizeFollowsImageRatio() {
    func image(_ width: Int, _ height: Int, ocr: String? = nil) -> ClipItem {
      var item = ClipItem(kind: .image)
      item.image = .init(width: width, height: height, byteCount: 0, sha256: "")
      item.ocrText = ocr
      return item
    }
    /// 1512 × 876 可见区的 90%
    func size(_ item: ClipItem) -> NSSize {
      QuickLookView.idealSize(
        for: item, form: nil, within: NSSize(width: 1360, height: 788), scale: 2)
    }
    func near(_ size: NSSize, _ width: CGFloat, _ height: CGFloat) -> Bool {
      abs(size.width - width) < 0.5 && abs(size.height - height) < 0.5
    }
    #expect(size(image(1600, 800)) == NSSize(width: 852, height: 534))
    // 3420×1982 的整屏截图带识别文字：被高度卡住，图片 835 × 484，窗口 887 宽（原来 1360 宽，图片两边共空出 470）
    #expect(near(size(image(3420, 1982, ocr: "字")), 887, 788))
    // 857×1761 的手机截图：缩到 236 × 484，窗口是最小宽度 560，图片在里面居中
    #expect(near(size(image(857, 1761, ocr: "字")), 560, 788))
    // 被宽度卡住的长条图：高度跟着缩，不小于 420
    #expect(near(size(image(8000, 400)), 1360, 420))
    // 不给上限就是原尺寸
    #expect(
      QuickLookView.idealSize(for: image(3420, 1982), form: nil, scale: 2)
        == NSSize(width: 1762, height: 1125))
  }

  /// ⌥⌘C 复制路径（体检 D2）：多个按换行拼；面板开着时列表不动，收起面板时才记成一条新历史（同 ⌘C）
  @Test func copyPaths() throws {
    let (model, store) = try makeModel([])
    var written: [String] = []
    var changeCount = 0
    model.writeClipboard = {
      written.append($0.first?.string(forType: .string) ?? "")
      changeCount += 1
    }
    model.clipboardChangeCount = { changeCount }
    var file = ClipItem(kind: .file)
    file.filePaths = ["/tmp/a.txt", "/tmp/b c.txt"]
    store.record(file)
    #expect(model.handleKeyEquivalent(try key(kVK_ANSI_C, [.command, .option])))
    #expect(written == ["/tmp/a.txt\n/tmp/b c.txt"])
    #expect(model.toast == .message("已复制路径") && store.items.count == 1)
    model.reset()
    #expect(store.items.first?.text == "/tmp/a.txt\n/tmp/b c.txt")
    // 选中的不是文件：⌥⌘C 交还系统
    #expect(!model.handleKeyEquivalent(try key(kVK_ANSI_C, [.command, .option])))
  }

  /// 拖出去的东西（体检 D3）：拖勾选项之一 = 全部勾选项（多条文本合成一段），拖没勾的行只拖它；图片是 PNG + 临时文件
  /// 「图片 宽×高.png」；全是文件时每个文件一项；拖放不动历史
  @Test func dragItems() throws {
    let (model, store) = try makeModel(["一", "二", "三"])
    let (one, two, three) = (try item(model, "一"), try item(model, "二"), try item(model, "三"))
    model.multiSelection = [one.id, two.id]
    let merged = model.dragItems(for: one)
    #expect(merged.count == 1 && merged[0].string(forType: .string) == "二\n一")
    let single = model.dragItems(for: three)
    #expect(single.count == 1 && single[0].string(forType: .string) == "三")
    model.multiSelection = []
    var image = ClipItem(kind: .image)
    image.image = .init(width: 3, height: 2, byteCount: 4, sha256: "d")
    try Data([1, 2, 3, 4]).write(to: store.images.url(for: image.id))
    store.record(image)
    let dragged = try #require(model.dragItems(for: image).first)
    #expect(dragged.data(forType: .png) == Data([1, 2, 3, 4]))
    let url = try #require(dragged.string(forType: .fileURL).flatMap(URL.init(string:)))
    #expect(url.lastPathComponent == "图片 3×2.png")
    #expect(try Data(contentsOf: url) == Data([1, 2, 3, 4]))
    // 同尺寸的两张一起拖：各有各的文件（名字一样，放在按条目分的子目录里），内容对得上；再拖一次复用，前一个文件还在
    var other = ClipItem(kind: .image)
    other.image = .init(width: 3, height: 2, byteCount: 4, sha256: "e")
    try Data([5, 6, 7, 8]).write(to: store.images.url(for: other.id))
    store.record(other)
    model.multiSelection = [image.id, other.id]
    let pair = model.dragItems(for: other).compactMap {
      $0.string(forType: .fileURL).flatMap(URL.init(string:))
    }
    #expect(pair.count == 2 && Set(pair).count == 2)
    #expect(pair.allSatisfy { $0.lastPathComponent == "图片 3×2.png" })
    #expect(
      try pair.map { try Data(contentsOf: $0) } == [Data([1, 2, 3, 4]), Data([5, 6, 7, 8])])
    #expect(model.dragItems(for: image).compactMap { $0.string(forType: .fileURL) }.count == 2)
    #expect(try Data(contentsOf: url) == Data([1, 2, 3, 4]))
    model.multiSelection = []
    var file = ClipItem(kind: .file)
    file.filePaths = [directory.path(), store.images.url(for: image.id).path()]
    store.record(file)
    #expect(model.dragItems(for: file).count == 2)
    #expect(store.items.first?.id == file.id)  // 拖放不挪历史
  }

  /// 编辑 / 新建片段对话框（体检 C2）：去掉空白后为空、或和原文一样时不能保存
  @Test func dialogCanSave() {
    #expect(!ClipboardPanelModel.canSave("  \n ", initial: ""))
    #expect(!ClipboardPanelModel.canSave("原文", initial: "原文"))
    #expect(ClipboardPanelModel.canSave("原文！", initial: "原文"))
    #expect(ClipboardPanelModel.canSave("新片段", initial: ""))
  }

  /// 新建片段的名称存成备注（搜索能搜到），空名称不动已有备注
  @Test func snippetNameBecomesNote() throws {
    let (model, store) = try makeModel([])
    model.saveSnippet("您好 {cursor}", name: " 开头 ")
    #expect(store.items.first?.isSnippet == true && store.items.first?.note == "开头")
    model.saveSnippet("您好 {cursor}")
    #expect(store.items.first?.note == "开头")
    model.query = "开头"
    #expect(model.visibleItems.count == 1)
  }

  /// ⌘Y 大卡（体检 B11）：打开后新条目进来选中不跳；正文里 ⌘C 只交出选中的纯文本（多段按换行拼）
  @Test func quickLookCopyIsPlainText() throws {
    let (model, store) = try makeModel(["一", "二"])
    model.select(try item(model, "二"))
    model.toggleQuickLook()
    var fresh = ClipItem(kind: .text)
    fresh.text = "大卡里复制的一句"
    store.record(fresh)
    model.itemsChanged()
    #expect(model.selectedItem?.text == "二")
    let textView = CopyPlainTextView(frame: .zero)
    textView.string = "第一行\n第二行"
    var copied: [String] = []
    textView.onCopy = { copied.append($0) }
    textView.setSelectedRange(NSRange(location: 0, length: 3))
    textView.copy(nil)
    textView.selectedRanges = [NSRange(location: 0, length: 1), NSRange(location: 4, length: 1)].map
    {
      NSValue(range: $0)
    }
    textView.copy(nil)
    #expect(copied == ["第一行", "第\n第"])
  }

  /// 鼠标点一行（mac-clipboard §4）：平时单击选中、双击粘贴，打开「单击条目直接粘贴」后点一下就粘贴；
  /// ⌘ 单击、⇧ 单击不看开关，照常多选；不是鼠标点的（旁白激活，连击数 0）开着也只选中
  @Test func clickPastesOnlyWhenAsked() {
    typealias Model = ClipboardPanelModel
    #expect(Model.click(modifiers: [], clicks: 1, pastesOnClick: false) == .select)
    #expect(Model.click(modifiers: [], clicks: 2, pastesOnClick: false) == .paste)
    #expect(Model.click(modifiers: [], clicks: 1, pastesOnClick: true) == .paste)
    #expect(Model.click(modifiers: [], clicks: 0, pastesOnClick: true) == .select)
    for on in [false, true] {
      #expect(Model.click(modifiers: .command, clicks: 1, pastesOnClick: on) == .check)
      #expect(Model.click(modifiers: [.shift, .capsLock], clicks: 2, pastesOnClick: on) == .range)
    }
  }

  /// 速查表跟着按键走：剪贴板组里有 ⌘T ⌘O ⌘R ⌥⌘C，放大预览是空格和 ⌘Y
  @Test func cheatSheetListsNewKeys() throws {
    let clipboard = try #require(ShortcutsSheet.groups.first { $0.title.key == "剪贴板" })
    let keys = Set(clipboard.entries.flatMap(\.keys))
    #expect(keys.isSuperset(of: ["⌘T", "⌘O", "⌘R", "⌥⌘C"]))
    #expect(clipboard.entries.contains { $0.keys == [String(localized: "空格"), "⌘Y"] })
  }

  /// 空格开预览（2026-11-20）：只认往空着的框里打的一个空格——半角、全角（中文 / 日文输入法没在组字时上屏的）都算；
  /// 在组字（选字的空格由输入法用掉，这里只会看到确认的字）、带 ⌘⌃⌥⇧（⌘V 粘进来的、⇧空格）、不止一个字的都不算；
  /// 当前事件不是按键（输入法晚一拍上屏）也算
  @Test func loneSpaceOnly() {
    typealias Field = CommandTextField
    #expect(Field.isLoneSpace(" ", composing: false, modifiers: []))
    #expect(Field.isLoneSpace("\u{3000}", composing: false, modifiers: []))
    #expect(Field.isLoneSpace(" ", composing: false, modifiers: [.capsLock, .function]))
    #expect(Field.isLoneSpace(" ", composing: false, modifiers: nil))
    #expect(!Field.isLoneSpace(" ", composing: true, modifiers: []))
    #expect(!Field.isLoneSpace(" ", composing: false, modifiers: .command))
    #expect(!Field.isLoneSpace(" ", composing: false, modifiers: .shift))
    #expect(!Field.isLoneSpace("你", composing: false, modifiers: []))
    #expect(!Field.isLoneSpace("  ", composing: false, modifiers: []))
    #expect(!Field.isLoneSpace("a", composing: false, modifiers: []))
  }

  /// 搜索框的空格接到 onSpace：框原来空着、打了一个空格 → 交给它，它接了框退回空的、绑定不变；它不接、或框里原来有字，
  /// 空格照常进框。按下的那一下（不带修饰键的空格）传进去：controlTextDidChange 读 NSApp.currentEvent，全量跑时那是
  /// 别的测试留下的事件，带 ⌘ 的按键会让三条都不过
  @Test func spaceReachesHandlerOnlyFromEmptyField() throws {
    let space = try #require(
      NSEvent.keyEvent(
        with: .keyDown, location: .zero, modifierFlags: [], timestamp: 0, windowNumber: 0,
        context: nil, characters: " ", charactersIgnoringModifiers: " ", isARepeat: false,
        keyCode: UInt16(kVK_Space)))
    final class Box { var text = "" }
    let box = Box()
    var handled = true
    var calls = 0
    let field = NSTextField()
    let coordinator = CommandTextField(
      text: Binding(get: { box.text }, set: { box.text = $0 }), placeholder: "",
      onSpace: {
        calls += 1
        return handled
      }
    ).makeCoordinator()
    func type(_ text: String) {
      field.stringValue = text
      coordinator.textChanged(in: field, event: space)
    }
    type(" ")
    #expect(calls == 1 && field.stringValue.isEmpty && box.text.isEmpty)
    handled = false
    type(" ")
    #expect(calls == 2 && box.text == " ")
    box.text = "ab"
    type("ab ")
    #expect(calls == 2 && box.text == "ab ")
  }

  /// 空格同 ⌘Y 开关放大预览；筛选 / 操作面板开着（框里是过滤词）、对话框开着时交还输入框。
  /// ⌘K 里「放大预览」写这时按得动的键：搜索框空着是空格，有字时是 ⌘Y
  @Test func spaceTogglesQuickLook() throws {
    let (model, _) = try makeModel(["一", "二"])
    var opened = 0
    var closed = 0
    model.openQuickLook = { opened += 1 }
    model.closeQuickLook = { _ in closed += 1 }
    let first = try item(model, "一")
    model.select(first)
    #expect(model.handleSpace() && model.isQuickLooking && opened == 1)
    #expect(model.handleSpace() && !model.isQuickLooking && closed == 1)
    model.palette = .actions
    #expect(!model.handleSpace() && !model.isQuickLooking)
    model.palette = nil
    model.dialog = .newSnippet
    #expect(!model.handleSpace() && !model.isQuickLooking)
    model.dialog = nil
    let preview = { model.actions(for: first, targets: [first]).first { $0.title == "放大预览" } }
    #expect(preview()?.shortcut == String(localized: "空格"))
    model.query = "一"
    #expect(preview()?.shortcut == "⌘Y")
  }

  /// 点进大卡里选字后（焦点在只读正文里）空格收回大卡；带修饰键的、按住不放的连发不算
  @Test func spaceInCardText() throws {
    let textView = CopyPlainTextView(frame: .zero)
    var spaces = 0
    textView.onSpace = { spaces += 1 }
    func press(_ flags: NSEvent.ModifierFlags = [], repeated: Bool = false) throws {
      textView.keyDown(
        with: try #require(
          NSEvent.keyEvent(
            with: .keyDown, location: .zero, modifierFlags: flags, timestamp: 0, windowNumber: 0,
            context: nil, characters: " ", charactersIgnoringModifiers: " ", isARepeat: repeated,
            keyCode: UInt16(kVK_Space))))
    }
    try press()
    try press(repeated: true)
    try press(.option)
    #expect(spaces == 1)
  }

  /// ClipRowView.showsWholeText 认可的标题，行里真的没被截断（它的宽度预算照着行的布局写，行的布局改了这里先失败）：
  /// 把标题撑到它认可的最宽，按最挤的样子把行画出来（常显的滚动条占掉 16 pt、⌘9 键帽亮着），
  /// 标题那一段的像素和加宽 400 pt 再画一遍的完全一样（截断了末尾会变成「…」）；对照：再窄 40 pt 就不一样。
  /// 屏外窗口，不弹面板、不抢键盘
  @Test func wholeTitleIsNotTruncated() throws {
    try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
    let images = ImageStore(directory: directory)
    let suite = TestDefaults.name("kitty-row-test")
    let prefs = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    /// 行画成位图后标题那一段（x 从 44 起、宽 title）的像素
    func titlePixels(_ item: ClipItem, width: CGFloat, title: CGFloat) throws -> Data {
      let size = NSSize(width: width, height: ClipRowView.height)
      let window = NSWindow(
        contentRect: NSRect(origin: NSPoint(x: -20000, y: -20000), size: size),
        styleMask: [.borderless], backing: .buffered, defer: false)
      let host = NSHostingView(
        rootView: ClipRowView(
          item: item, form: nil, shortcutIndex: 8, showsShortcut: true, isChecked: nil,
          groupName: nil, images: images
        )
        .frame(width: width)
        .defaultAppStorage(prefs))
      window.contentView = host
      window.orderFront(nil)
      defer { window.orderOut(nil) }
      RunLoop.main.run(until: .now.addingTimeInterval(0.3))
      let bitmap = try #require(host.bitmapImageRepForCachingDisplay(in: host.bounds))
      host.cacheDisplay(in: host.bounds, to: bitmap)
      let scale = CGFloat(bitmap.pixelsWide) / width
      let crop = CGRect(
        x: 44 * scale, y: 0, width: floor(title * scale), height: CGFloat(bitmap.pixelsHigh))
      let image = try #require(bitmap.cgImage?.cropping(to: crop))
      return try #require(
        NSBitmapImageRep(cgImage: image).representation(using: .png, properties: [:]))
    }
    // 只写时间的（没有来源、左边有图标）：用最长的写法（往年、两位的月和日）
    let longest = try #require(
      Calendar.current.date(from: DateComponents(year: 2020, month: 12, day: 28, hour: 12)))
    var plain = ClipItem(kind: .text)
    plain.copiedAt = longest
    var favorite = ClipItem(kind: .text, sourceName: "Google Chrome")
    favorite.favorite = true
    var marked = favorite
    marked.note = String(repeating: "备注", count: 20)
    marked.richType = .rtf
    marked.isSnippet = true
    var timed = ClipItem(kind: .text, sourceName: "访达", sourceBundleID: "com.apple.finder")
    timed.copiedAt = longest
    let rowWidth = ClipboardPanelView.width - 2 * ClipboardPanelView.inset - 16
    for (name, base) in [
      ("没有来源", plain), ("有图标", timed), ("收藏", favorite), ("备注 + 全部标记", marked),
    ] {
      // 先用汉字、再用最窄的字母把标题撑到 showsWholeText 认可的最宽
      var item = base
      var text = ""
      for unit in ["汉", "i"] {
        while true {
          item.text = text + unit
          guard ClipRowView.showsWholeText(item) else { break }
          text += unit
        }
      }
      item.text = text
      #expect(text.count > 15 && ClipRowView.showsWholeText(item), "\(name)")
      let title = (text as NSString).size(
        withAttributes: [.font: NSFont.systemFont(ofSize: 13)]
      ).width
      let wide = try titlePixels(item, width: rowWidth + 400, title: title)
      #expect(try titlePixels(item, width: rowWidth, title: title) == wide, "\(name)：标题被截断了")
      #expect(try titlePixels(item, width: rowWidth - 40, title: title) != wide, "\(name)：对照")
    }
  }

  /// 行右侧的字和别处共用一条右边线（2026-10-12 视觉对齐）：没收藏的行，右侧文字的右缘离行右边就是行内边距 10——
  /// 宽 0 的星标不再占一个间距（原来往里缩 10，停在 20）；收藏了的行最右边是星标，同一条线。
  /// 把行画在屏外窗口里，量最右边有墨的那一列离右边多远。屏外窗口，不弹面板、不抢键盘
  @Test func trailingTextSharesRowEdge() throws {
    try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
    let images = ImageStore(directory: directory)
    let suite = TestDefaults.name("kitty-row-test")
    let prefs = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    /// 最右边有墨的那一列到行右边的距离（点）
    func rightGap(_ item: ClipItem) throws -> CGFloat {
      let size = NSSize(width: 400, height: ClipRowView.height)
      let window = NSWindow(
        contentRect: NSRect(origin: NSPoint(x: -20000, y: -20000), size: size),
        styleMask: [.borderless], backing: .buffered, defer: false)
      let host = NSHostingView(
        rootView: ClipRowView(
          item: item, form: nil, shortcutIndex: nil, showsShortcut: false, isChecked: nil,
          groupName: nil, images: images
        )
        .frame(width: size.width)
        .defaultAppStorage(prefs))
      window.contentView = host
      window.orderFront(nil)
      defer { window.orderOut(nil) }
      RunLoop.main.run(until: .now.addingTimeInterval(0.3))
      let bitmap = try #require(host.bitmapImageRepForCachingDisplay(in: host.bounds))
      host.cacheDisplay(in: host.bounds, to: bitmap)
      let ink = (0..<bitmap.pixelsWide).last { x in
        (0..<bitmap.pixelsHigh).contains {
          (bitmap.colorAt(x: x, y: $0)?.alphaComponent ?? 0) > 0.2
        }
      }
      let scale = CGFloat(bitmap.pixelsWide) / size.width
      return CGFloat(bitmap.pixelsWide - 1 - (try #require(ink))) / scale
    }
    var plain = ClipItem(kind: .text)
    plain.text = "标题"
    plain.note = "备注"
    var favorite = plain
    favorite.favorite = true
    // 字形两边自带一点留白：离 10 不超过 2 pt 都算对上（星标还占着间距的话，没收藏的是 20 出头）
    let (plainGap, favoriteGap) = (try rightGap(plain), try rightGap(favorite))
    #expect(abs(plainGap - 10) <= 2, "没收藏：\(plainGap)")
    #expect(abs(favoriteGap - 10) <= 2, "收藏：\(favoriteGap)")
  }

  /// 缩略图缓存怎么记账（第二轮体检 M1）：cost = 宽 × 高 × 4 × 2（画过的每张在内存里留两份）；行图标档进 icons（按张数封顶），
  /// 透镜和 ⌘Y 大卡进 previews（按 cost 封顶）；上限放得下「最大的一张大卡 + 同一张图的透镜」，正在看的这两张不会把对方挤掉
  @Test func thumbnailCacheBudget() {
    // 3420 × 2224 的整屏截图：大卡档 2400 × 1561，两份 28.6 MB；透镜档 720 × 468，两份 2.6 MB
    #expect(ThumbnailView.cost(width: 2400, height: 1561) == 29_971_200)
    #expect(ThumbnailView.cost(width: 720, height: 468) == 2_695_680)
    #expect(ThumbnailView.cache(for: ThumbnailView.iconPixel) === ThumbnailView.icons)
    #expect(ThumbnailView.cache(for: ThumbnailView.lensPixel) === ThumbnailView.previews)
    #expect(ThumbnailView.cache(for: ThumbnailView.cardPixel) === ThumbnailView.previews)
    #expect(ThumbnailView.icons.countLimit == ThumbnailView.iconCount)
    #expect(ThumbnailView.icons.totalCostLimit == ThumbnailView.iconBytes)
    #expect(ThumbnailView.previews.totalCostLimit == ThumbnailView.previewBytes)
    // 图片行的图（按框算的那一档）都进行里的缓存：最大的一档也比透镜小
    #expect(ThumbnailView.rowPixelCap < ThumbnailView.lensPixel)
    #expect(ThumbnailView.cache(for: ThumbnailView.rowPixelCap) === ThumbnailView.icons)
    // 300 张画过的图片行的图（整屏截图 148 × 96，两份）放不下：按字节先封顶
    #expect(
      ThumbnailView.cost(width: 148, height: 96) * ThumbnailView.iconCount > ThumbnailView.iconBytes
    )
    let card = ThumbnailView.cost(width: ThumbnailView.cardPixel, height: ThumbnailView.cardPixel)
    let lens = ThumbnailView.cost(width: ThumbnailView.lensPixel, height: ThumbnailView.lensPixel)
    #expect(card + lens <= ThumbnailView.previewBytes)
  }

  /// 图片行的图要多大（rowPixel）：按 2x 正好盖住框（高 48、宽按比例夹在 36–240，填满裁切），比例极端的封顶
  @Test func rowPicturePixels() {
    func pixel(_ width: Int, _ height: Int) -> Int {
      ThumbnailView.rowPixel(for: .init(width: width, height: height, byteCount: 0, sha256: ""))
    }
    // 整屏截图 2940 × 1912：框 73.8 × 48，缩成 148 × 96
    #expect(pixel(2940, 1912) == 148)
    // 手机截图 1179 × 2556：框夹到最窄 36，宽要 72 → 长边 157
    #expect(pixel(1179, 2556) == 157)
    // 横幅 2400 × 480：框夹到最宽 240，宽要 480
    #expect(pixel(2400, 480) == 480)
    // 长截图 1179 × 6000 还在上限内；1:30 的封顶 640
    #expect(pixel(1179, 6000) == 367)
    #expect(pixel(1000, 30000) == ThumbnailView.rowPixelCap)
    // 不知道尺寸：按行图标那一档
    #expect(ThumbnailView.rowPixel(for: nil) == ThumbnailView.iconPixel)
    // 展开的框同原来透镜里的图：高 108、宽 60–360
    let wide = ClipItem.ImageInfo(width: 2400, height: 480, byteCount: 0, sha256: "")
    #expect(ClipRowView.pictureSize(wide, expanded: true) == CGSize(width: 360, height: 108))
    #expect(ClipRowView.pictureSize(wide, expanded: false) == CGSize(width: 240, height: 48))
  }

  /// ⌘Y 大卡放掉时只丢大卡那一档（dropCards）：透镜、行图标还在缓存里（再取是同一个对象），大卡档要重新生成
  @Test func droppingCardsKeepsLensAndIcons() async throws {
    try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
    let images = ImageStore(directory: directory)
    let id = UUID()
    let bitmap = try #require(
      NSBitmapImageRep(
        bitmapDataPlanes: nil, pixelsWide: 96, pixelsHigh: 64, bitsPerSample: 8, samplesPerPixel: 4,
        hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0,
        bitsPerPixel: 0))
    try #require(bitmap.representation(using: .png, properties: [:])).write(
      to: images.url(for: id))
    func load(_ maxPixel: Int) async throws -> NSImage {
      try #require(await ThumbnailView.load(id, images: images, maxPixel: maxPixel))
    }
    func pixels(_ image: NSImage) -> NSSize {
      image.representations.first.map { NSSize(width: $0.pixelsWide, height: $0.pixelsHigh) }
        ?? .zero
    }
    let card = try await load(ThumbnailView.cardPixel)
    let lens = try await load(ThumbnailView.lensPixel)
    let icon = try await load(ThumbnailView.iconPixel)
    // 三档都做出来了（每一个都是那张图的缩略图）
    #expect(pixels(card) != .zero && pixels(lens) != .zero && pixels(icon) != .zero)
    let sizes = (card: pixels(card), lens: pixels(lens), icon: pixels(icon))
    // 大卡那一档按「编号 + 档」记在 cardKeys 里（dropCards 照着这份丢）；透镜、图标两档不归它管。
    // 原来断言「再要一次还是缓存里那一个」——全量并行时系统内存压力会把 NSCache 清掉，这一条就偶发失败。
    // 现在测的是缓存本该保证的事：该丢的丢了、丢了也能按编号补回来、结果和原来一样
    let cardKey = ThumbnailView.key(id, ThumbnailView.cardPixel)
    #expect(ThumbnailView.cardKeys.contains(cardKey))
    ThumbnailView.dropCards()
    #expect(!ThumbnailView.cardKeys.contains(cardKey))
    #expect(pixels(try await load(ThumbnailView.cardPixel)) == sizes.card)
    #expect(pixels(try await load(ThumbnailView.lensPixel)) == sizes.lens)
    #expect(pixels(try await load(ThumbnailView.iconPixel)) == sizes.icon)
    // 丢过一次之后新进来的大卡档照样记着：再丢一次还是丢得掉
    _ = try await load(ThumbnailView.cardPixel)
    #expect(ThumbnailView.cardKeys.contains(cardKey))
    ThumbnailView.dropCards()
    #expect(!ThumbnailView.cardKeys.contains(cardKey))
  }

  /// 第五轮体检 U8：只按一个收藏夹筛、里面一条都没有时是「这个收藏夹还是空的」，有搜索词、别的筛选或收藏夹里有东西时不是
  @Test func emptyCollection() throws {
    let (model, store) = try makeModel(["一", "二"])
    let group = try #require(store.createGroup(named: "空的"))
    #expect(!model.isEmptyGroup)
    model.groupFilter = .group(group.id)
    #expect(model.visibleItems.isEmpty && model.isEmptyGroup && model.isFiltered)
    model.query = "一"
    #expect(!model.isEmptyGroup)
    model.query = ""
    model.scope = .snippets
    #expect(!model.isEmptyGroup)
    model.scope = .all
    store.assign([try item(model, "一").id], to: group.id)
    #expect(!model.isEmptyGroup && model.visibleItems.map(\.text) == ["一"])
  }

  /// 剪贴板、片段两个功能各自关（2026-12-05）：只剩片段时范围锁在片段、普通历史和收藏都看不到、没有收藏 / 收藏夹 / 移出片段 /
  /// 清空历史、⇧Tab 和删标签不动、收藏点了没用、复位还是片段；片段关着时只是片段的不列（又是收藏的照列）、没有片段范围、
  /// 存为 / 移出片段、关键词、新建片段那一行
  @Test func snippetsAndHistoryModes() throws {
    let (model, store) = try makeModel(["普通", "片段", "收藏的片段"])
    let plain = try item(model, "普通")
    store.markSnippet(try item(model, "片段").id)
    store.markSnippet(try item(model, "收藏的片段").id)
    _ = store.toggleFavorite([try item(model, "收藏的片段").id])
    model.keywordsOn = { true }

    model.showsHistory = false
    #expect(model.scope == .snippets && model.tokens.isEmpty && model.scopes == [.snippets])
    #expect(model.visibleItems.map(\.text) == ["片段", "收藏的片段"])
    model.cycleScope()
    model.remove(.scope)
    #expect(model.scope == .snippets)
    let snippet = try item(model, "片段")
    let menu = model.actions(for: snippet, targets: [snippet]).map(\.title)
    for title in ["收藏", "放进新收藏夹…", "移出片段", "清空普通历史…"] {
      #expect(!menu.contains(title), "\(title)")
    }
    #expect(menu.contains("关键词…") && menu.contains("编辑内容…") && menu.contains("删除"))
    #expect(
      !model.filterItems.contains {
        ["scope.favorites", "scope.snippets", "manage"].contains($0.id) || $0.id.hasPrefix("kind.")
      })
    #expect(model.showsNewSnippetRow(in: model.visibleItems) && model.totalCount == 2)
    model.toggleFavorite([snippet.id])
    #expect(try item(model, "片段").favorite == false)
    // 多条合成一段复制：收起时不记成新的一条历史（剪贴板关着，评审 1）
    var changeCount = 0
    model.writeClipboard = { _ in changeCount += 1 }
    model.clipboardChangeCount = { changeCount }
    model.multiSelection = Set(model.visibleItems.map(\.id))
    model.copySelection()
    model.reset()
    #expect(store.items.count == 3)
    #expect(model.scope == .snippets)

    model.showsHistory = true
    model.showsSnippets = false
    #expect(model.scope == .all && model.scopes == [.all, .favorites])
    #expect(model.visibleItems.map(\.text) == ["普通", "收藏的片段"])
    #expect(!model.actions(for: plain, targets: [plain]).contains { $0.title == "存为片段" })
    let both = try item(model, "收藏的片段")
    let bothMenu = model.actions(for: both, targets: [both]).map(\.title)
    #expect(!bothMenu.contains("移出片段") && !bothMenu.contains("关键词…") && bothMenu.contains("取消收藏"))
    #expect(!model.filterItems.contains { $0.id == "scope.snippets" })
    #expect(!model.showsNewSnippetRow(in: model.visibleItems) && model.totalCount == 2)
    model.cycleScope()
    model.cycleScope()
    #expect(model.scope == .all)
  }

  /// 屏外摆一块真的剪贴板面板（同 AppDelegate 的接法：打字以外改高度走弹簧），两条历史、停稳
  private func shownPanel(_ model: ClipboardPanelModel, prefs: UserDefaults) -> OverlayPanel {
    let panel = OverlayPanel(
      size: NSSize(width: ClipboardPanelView.width, height: 300), topAnchored: true,
      autoHide: .clickOutside, isPinned: { true },
      content: ClipboardPanelView(model: model).defaultAppStorage(prefs))
    model.resize = { [unowned panel, unowned model] in
      panel.setContentHeight($0, animated: model.resizeAnimates)
    }
    panel.setFrameOrigin(NSPoint(x: -30000, y: -30000))
    panel.orderFrontRegardless()
    RunLoop.main.run(until: .now + 0.8)
    return panel
  }

  /// 开对话框时列表区一下子要最高、窗口还在长（弹簧）：卡片贴着搜索栏下沿出来（只有出场那 8 pt 的下落），不对着还没长开的
  /// 列表区居中——居中的话卡片先往上冒出去、顶上被裁，再一路滑下来（2026-12-10）。逐拍量编辑框离窗口顶边多远
  @Test func dialogDropsFromUnderTheSearchBarWhileThePanelGrows() throws {
    guard !Style.reduceMotion else { return }  // 减弱动态效果时不走弹簧
    let (model, _) = try makeModel(["一", "二"])
    let suite = TestDefaults.name("kitty-test-clip-dialog")
    let prefs = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    let panel = shownPanel(model, prefs: prefs)
    defer { panel.orderOut(nil) }
    let short = panel.frame.height
    func editorTop() -> CGFloat? {
      func find(_ view: NSView) -> NSView? {
        if view is SourceTextView.FocusTextView { return view.enclosingScrollView ?? view }
        return view.subviews.firstNonNil(find)
      }
      guard let content = panel.contentView, let editor = find(content) else { return nil }
      return content.bounds.height - editor.convert(editor.bounds, to: nil).maxY
    }
    model.dialog = .edit(model.store.items[0].id)
    var tops: [CGFloat] = []
    var heights: Set<CGFloat> = []
    let end = Date().addingTimeInterval(0.8)
    while Date() < end {
      if let top = editorTop() { tops.append(top) }
      heights.insert(panel.frame.height)
      RunLoop.main.run(mode: .default, before: Date().addingTimeInterval(0.002))
    }
    #expect(heights.count > 2 && panel.frame.height > short + 100, "面板走弹簧长高了")
    let settled = try #require(tops.last)
    #expect(
      tops.allSatisfy { $0 >= settled - 8.5 && $0 <= settled + 0.5 },
      "编辑框离顶边一路在 \(settled) 上下 8 pt 里：\(tops)")
  }

  /// ⌘K 菜单锚在底栏上方：列表短、开菜单要长高时一下子长到位（同启动器），面板边长边插进来的话菜单会越过搜索栏被裁。
  /// 透镜关着（不给它预留高度）两条历史的列表区才比菜单矮
  @Test func actionsMenuGrowsThePanelAtOnce() throws {
    let (model, _) = try makeModel(["一", "二"])
    let suite = TestDefaults.name("kitty-test-clip-palette")
    let prefs = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    prefs.set(false, forKey: Prefs.clipboardShowPreview)
    let panel = shownPanel(model, prefs: prefs)
    defer { panel.orderOut(nil) }
    let short = panel.frame.height
    model.palette = .actions
    RunLoop.main.run(until: .now + 0.05)
    let first = panel.frame.height
    RunLoop.main.run(until: .now + 0.8)
    #expect(panel.frame.height > short, "开菜单长高了")
    #expect(first == panel.frame.height, "一下子长到位")
  }
}
