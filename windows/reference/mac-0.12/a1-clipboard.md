# A1 剪贴板面板、片段改插件（mac 0.12.0 → Windows）

**怎么读这份**：mac 一律指提交 `f50c5fbe`（= 0.12.0），代码路径省掉 `macos/KittyTools/`；提交 `ca632af1` `3c77e725`（范围标签）、`d10dcf0d`（片段挪进插件）、
`19290123`（界面做减法第一批，剪贴板那半）、`d46bb93a`（第二批：六种颜色、字号六档，剪贴板那半）从头读过，中途改过的以 `f50c5fbe` 的样子为准。
Windows 路径省掉 `windows/`。更新日志指 mac `changelog.json` 0.12.0 的序号。尺寸照写 mac 的点数；字号到 Windows 按六档换（`PLAN-v47` §4：11 → 12、13 → 14、15 → 16，20 / 28 / 等宽 12 不变）。
键位照写 mac 的，括号里是 Windows 的换法（已有的换法在 `PLAN-v39` §2 第 3 条）。

---

## 一、范围标签（更新日志 14；`ca632af1` 做出来，`3c77e725` 改成开关、默认关）

### 1.1 来历和默认

- 用户 2026-12-16 要「收藏做成看得见、点得到的按钮」（原来要按 Tab 开筛选面板，或 ⇧Tab 在三个范围里转，换不到收藏夹）。`ca632af1` 先做成一直有；
  用户看过之后：「这个需要加一个开关，用户开启才展示，默认不开启，不开启保持之前的逻辑」→ `3c77e725`。
- 开关：`Prefs.clipboardListTabs`，注册的默认值 **false**，跟着导出、导入、同步。每次呼出前按设置读一次（`AppDelegate+Entry.toggleClipboard` 里 `clipboardModel.listTabs = …`），
  不归 `reset()` 管。
- **关着：一个字不变**——范围、收藏夹照旧是搜索框里的粉色标签，Tab 筛选里列着，⇧Tab 在 全部 / 收藏 / 片段 之间转，⌘← ⌘→ 在搜索词里挪光标，搜索线右边空着。

### 1.2 设置那一行

- 设置 › 剪贴板 第一组，**「面板位置」下面、「选中时原地展开预览」上面**（`Settings/ClipboardTab.swift`）。选了卡片样式时这一行变灰（`.disabled(panelStyle == "cards")`，卡片顶栏一直有这一排），
  剪贴板关着时跟整组一起变灰。

| | 中文 | 英文 |
|---|---|---|
| 行名 | 搜索框右边显示收藏和收藏夹 | Show favorites and collections next to search |
| 副标题 | 点一下切换，不用按 Tab 筛选 | Click to switch, no need to filter with Tab |
| ⓘ | 一排是全部、收藏、各个收藏夹和片段，放不下的收进「更多」；⇧Tab、⌘← ⌘→ 也能换。关着时收藏和收藏夹照旧按 Tab 筛选，⇧Tab 在全部、收藏、片段之间换。卡片样式的顶栏一直有这一排。 | A row of All, Favorites, each collection and Snippets; what doesn’t fit goes under “More”. ⇧Tab and ⌘← ⌘→ switch too. When off, filter favorites and collections with Tab as before, and ⇧Tab cycles All, Favorites and Snippets. The card style’s top bar always has this row. |
| 搜索词（`search.clipboard.listTabs`） | 收藏,收藏夹,分组,标签,按钮,切换,范围,全部,片段 | favorites,collections,groups,tabs,buttons,switch,scope,all,snippets |

- 登记：`SettingsItem.clipboardListTabs = "clipboard.listTabs"`，页 剪贴板、键 `[clipboardListTabs]`，在外面（不在「高级…」）。

### 1.3 那一排（`Clipboard/ClipTabs.swift`，列表和卡片同一个视图）

- **标签**（`ClipboardPanelModel.shelfTabs`）：全部 · 收藏 · 各个收藏夹（按拖动顺序）· 片段。片段插件没添加时没有「片段」；剪贴板关着、只剩片段时**一个都不摆**（整排不出）。
- **停在哪个**（`shelfTab`）：按着一个还在的收藏夹 = 那个收藏夹；否则 = 现在的范围。收藏夹被别的电脑删了、筛选还指着它：标签回到「全部」。
- **点一个**（`selectTab`）：先关掉开着的菜单；范围 → 收藏夹筛选清掉、换范围；收藏夹 → 范围「全部」里按这个收藏夹筛（Windows 的收藏夹筛选挂在「收藏」范围上，PLAN-v39 P3 已定，收藏夹里的都是收藏，看到的一样）。
- **一个标签**：高 26、左右 11、图标 12 + 间距 5 + 字 13（收藏夹名最宽 120，尾部截断）；平常 regular / secondary，停着的 semibold / `brandInk`、胶囊底 `brand` 0.14。悬停、按下不变样（`.plain`）。
  标签之间 2；整组外面内边距 3、胶囊底 `Style.inputFill`（0.045 / 0.07）。换标签时底色 `snap`（减弱动态效果时不动）。
  符号：全部 `tray.full`、收藏 `star`、片段 `text.badge.star`、收藏夹 `folder`。
- **放不下**（`ClipShelfView.middle`，纯函数）：先全摆；搜索框（列表：输入框连粉色标签）不到 **260** 时从后往前把收藏夹收进「更多 ▾」（全部 / 收藏 / 片段不收）；
  收藏夹都收了还不到，整组收成一个按钮、上面写**当前标签的名字**「全部 ▾」。按钮：字 13、左右 9、高 26、字最宽 140；收起来的里面有停着的那个时 semibold / `brandInk` / 粉 0.14 底。
  点开是系统菜单，收起来的每个一项，停着的打勾。
  - 列表那一次的可用宽 = 搜索线宽 − 36（左右内边距 18 × 2）− 32（线头：符号 20 + 右边 6 + 间距 6）。
  - 宽度：标签 = 13 + 5 + min(⌈字宽 13 semibold⌉, 120) + 22；「更多」70；整组 = 6 + 各标签 + 间距 2 × (格数 − 1) + 10（和搜索框之间）。
- **右键一个标签** → 系统菜单一项「管理收藏夹…」（Manage Collections…），打开那张对话框。这一排不放「+」：新建从 ⌘K「移到收藏夹 › 新建收藏夹…」。
- **不放数字角标**：⌘1–9 是粘贴第 N 条，⌃ 数字是系统切桌面。
- 对话框开着时点不动（`.disabled(model.dialog != nil)`，变淡）。
- 读屏：整组叫「范围」（Scope），停着的那个带「已选中」；键盘换的时候说出新标签的名字（`Island.post(title)`），点的不另说。

### 1.4 摆着那一排时（`tabsShown` = 卡片样式 或 `listTabs`）跟着变的

- 搜索框里**不出**范围、收藏夹的粉色标签（类型 / 形态、来源照出）；⌫ 待删只轮得到剩下的那些。
- Tab 筛选面板里**不列**收藏、各个收藏夹、片段；类型、形态、来源、「管理收藏夹…」照旧。
- ⇧Tab 在标签里往后换（到头绕回）；**⌘← ⌘→ 前后换**（Windows：Ctrl+← Ctrl+→），搜索框里跳到行首行尾用 ⌃A ⌃E / Home End。少于两个标签时不动。
- 列表样式里别的键一个不变：↑↓ 换行、→ 在末尾开 ⌘K、⌘↑ ⌘↓ 不归面板。
- 空状态照 1.5。

### 1.5 单测期望值（照抄，`KittyToolsTests/ClipShelfTests.swift`）

- `middle(1000, [70,70,90,90,70], groups [2,3])` = (440, [0,1,2,3,4], false)；`600` → shown [0,1,4]、more、search 298；`300` → shown []、more、search 214；`300, current 2` → search 194；
  `100` → search 160；没有标签 `600` → (440, [], false)。
- 列表 `listTabs` 开着：⌘→ 换到「收藏」；`tokens` 空；筛选里不列收藏夹。关着：⌘→ 不归面板；选了收藏夹出一个收藏夹标签；筛选里列着。
