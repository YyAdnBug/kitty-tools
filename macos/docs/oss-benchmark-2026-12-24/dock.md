# 程序坞预览 + 窗口切换器（换掉系统 ⌘Tab）+ 点图标收起 对标排查

> 2026-12-24 对标排查的原始报告，归档只查不改。**修法以同目录 `README.md` 为准**（这里的「最小修法」有的会误伤别处，理由在 `refute.md`）；提到的 `scratchpad/bin/…` 小脚本没进仓库。

代码基准：`仓库根目录`（HEAD bcd1f4c3，这一族没有未提交的改动），下面的路径都相对 `macos/KittyTools/`。只读排查：没构建、没跑单测、没跑任何实机探针。

**覆盖**：DockDoor、alt-tab-macos 的 issue / PR 标题全扫，正文认真看了约 60 条，其中约 15 条连讨论一起看。源码读了 alt-tab 的切窗口、窗口判别、幽灵窗口、修饰键监听、睡醒恢复、退出还原；DockDoor 的程序坞观察者、⌘Tab 观察者、窗口判别、多实例配对。
**我们这边没读的**：`DockPreviewLayout`、`DockPreviewView`、`WindowSwitcherView`、`SwitcherOptions` 只查了用到的几行，没有整份看。界面排版没有结论。

## A. 代码里能确认的

### A1｜P1｜从全屏 / 别的桌面按一下 ⌥Tab（或换掉后的 ⌘Tab），切到的不是上一扇窗口
- **位置**：`DockPreview/WindowSwitcher.swift:985-1001` `recentFirst`；选第二张在 `:1200-1207`；同一个 App 里按编号排在 `DockPreview/DockWindows.swift:470-476`。
- **触发一**：桌面 1 开两扇 VS Code，先开的 X、后开的 Y，一直在用 Y；切到全屏的 Chrome；按一下 ⌥Tab 松开 → 回到 **X**，不是 Y。
- **触发二**：桌面 1 有 VS Code 和 Chrome 甲，桌面 2 只有 Chrome 乙；从 VS Code 切到 Chrome 乙，按一下 ⌥Tab → 去了 **Chrome 甲**，不是 VS Code。
- **原因**：前后名次 `zOrder` 只有此刻在屏上的窗口。到了别的桌面，原来那个桌面的窗口全走 `(nil, nil)` 分支：先比 App 最近激活的先后（前台 App 永远第一，触发二），同一个 App 再按传进来的顺序，也就是窗口编号从小到大、最早开的在前（触发一）：
  ```swift
  let a = rank[left.element.pid] ?? .max
  let b = rank[right.element.pid] ?? .max
  return a != b ? a < b : left.offset < right.offset
  ```
- **是不是已知**：规则 §5⅞ 写了「同一个 App 的保持 DockWindows 给的顺序」，但没写这个后果；同一份规则和 HANDTEST 都说按一下松开 = 切回上一扇。单测 `orderedByScreenThenRecentApps` 锁的是现在的排法。
- **「App 图标、同一个 App 合成一格」**：触发二没有，触发一还在（那一格摆的是最早开的那扇）。
- **对方**：alt-tab 按每扇窗口记最近用过的先后，不按 App；相关的错切报告有 #5346、#4313、#5977（根因各不相同，只说明这个先后是用户最在意的）。
- **最小修法**：记一份 `[CGWindowID]`。每次列窗口、每次有 App 被激活时，新名单 = 此刻在屏的前后 + 旧名单里剩下的。`(nil, nil)` 先比在这份名单里的位置；不在名单里的一律排在后面，再按现在的规则比（别混着比，排序会不成立）。
- **怎么验**：给 `ordered` 加参数，两个触发各写一条单测；再真机走一遍上面两种摆法。

### A2｜P1｜微信 ⌘H 隐藏后，切换器和程序坞预览里都没有它
- **位置**：`DockPreview/DockWindows.swift:434-451` `merge`；`DockPreview/WindowSwitcher.swift:239-248`（没有窗口的 App 那一格默认关）。
- **触发**：微信主窗口开着 → ⌘H → 按 ⌥Tab：没有微信；停在程序坞的微信图标上：不弹。换掉了系统 ⌘Tab 的人，这时键盘切不回微信。
- **原因**：隐藏着的窗口只从辅助功能的窗口表里来，窗口服务器那张表只补「在别的桌面上」的（`$0.place == .other`）。微信隐藏时向辅助功能报「没有窗口」，两边都落空。
- **依据分两半**：我们这条路径是代码确认的。「微信隐藏时报没有窗口、窗口服务器里还在」来自 alt-tab #6020 的日志，那位用户装了修好的版本后确认恢复正常。**我没在本机复现**，动手前先按下面看一眼。
- **对方**：alt-tab 11.9.1，隐藏的 App 从辅助功能里消失不当成关掉。
- **最小修法**：`WindowSwitcher.swift:239` 的条件放宽成 `options.windowless || app.isHidden`（「最小化和隐藏的」选了「不列」时除外），前提是全表里还有它一扇层级 0、够大的窗口。这一格挑中时走的是 `openApplication`，等于点程序坞图标，正好把它显示回来。程序坞预览那边可以先不动：点一下图标就回来了。
- **怎么验**：微信、QQ、钉钉、飞书各 ⌘H 一次再按 ⌥Tab。

### A3｜P2（玩游戏的人是 P1）｜切回 Minecraft 这类游戏后，鼠标不再锁在窗口里
- **位置**：`DockPreview/WindowServer.swift:82-106`；规则 `.claude/skills/mac-dock-preview/rule.md` §1「只发按下不发松开」。
- **触发**：用 ⌥Tab 或点缩略图切回用 SDL 的游戏 → 转视角时指针跑到另一块屏上。用系统切换器切回没事。
- **原因**：我们只发一个合成的「按下」。SDL 收到窗口激活后的点击，要等「松开」才算完，等不到就一直不锁鼠标。
- **我们的依据过时了**：注释写的是照 alt-tab #5381 只发按下。alt-tab 后来改回**按下 + 松开都发**（#6148、PR #6150），靠把坐标填到很远、而不是省掉松开来避免误点。
- **顺带**：0x10 起的屏幕坐标我们是 0（主屏左上角），alt-tab 两处坐标都填 300000。现在没发松开所以没事，补上松开时必须一起填。
- **最小修法**：发按下、再发松开；0x10 和 0x20 两处都填 300000；左键正按着时把 0xC4 写成 1。最后这条不能省：不写的话，拖着文件切窗口会被这个松开打断（alt-tab #6214，macOS 27.2.1 上的回归，11.12.0 修）。同时改 `DockPreviewTests.keyWindowEventLayout` 和规则那一句。
- **怎么验**：Minecraft 开着，⌥Tab 切走切回十几次看指针；拖着一个文件按 ⌥Tab 切窗口再放下；点左上角有按钮的 App（Safari、Slack）确认没有误点。

### A4｜P2｜同一个 App 双开时，停在第二个程序坞图标上看到的是第一个的窗口
- **位置**：`DockPreview/DockPreview.swift:296-307` `runningApp(at:)`，用在 116、169、235、314 行。
- **触发**：`open -n` 开两个微信（路径一样）→ 停在第二个图标上 → 弹的是第一个的窗口，点了也切到第一个。另外：点图标收起不管第二个；用「最小化」方式收过第一个之后，点第二个图标会把第一个的窗口还原出来（`DockClick.swift:145-157`，记录按进程号，而两个图标拿到的是同一个）。
- **不受影响**：复制一份改了路径和 bundle id 的双开，按路径能配对；⌥Tab 按进程列，两个都在。
- **原因**：按路径找到第一个在跑的就返回：`apps.first(where: { $0.bundleURL?.standardizedFileURL == path })`。
- **对方**：DockDoor #457；它现在用排除法加「点了哪个、随后激活了哪个」来猜（`DockAppInstanceOrdering.swift`），PR #1590 另修了点图标收起在两个实例之间收错的问题。
- **最小修法**：不猜。同一路径有几个进程时，预览把几个进程的窗口放在一起列，点哪张切哪张；点图标收起对这种 App 照系统原样。
- **怎么验**：`open -n -a TextEdit` 两次各开一篇，停在两个图标上看。

### A5｜P2｜Steam、安卓模拟器、部分 Adobe 窗口永远不列
- **位置**：`DockPreview/DockWindows.swift:435-441`，只收 `AXStandardWindow` 和 `AXDialog`。
- **触发**：开着 Steam → 停在它的图标上不弹、⌥Tab 里没有（窗口在别的桌面时反而有，因为那条路不看子角色）。
- **依据**：DockDoor #535（Steam）和它按 App 开的例外表（Steam、安卓模拟器、CrossOver / Wine、After Effects / Audition、AutoCAD 等）。本机没有这些 App，没逐个核对。
- **对方**：alt-tab 不列名单，用一条通用规则：角色是 `AXWindow`、有标题、够大就算，明确是 `AXFloatingWindow` / `AXSystemDialog` 的不算。
- **最小修法**：子角色不是那两种时，再看一眼角色是 `AXWindow`、标题不空、窗口服务器里是层级 0，就收。只有不认识的子角色才多读这一次。
- **怎么验**：`merge` 单测加一条；有 Steam 的机器看一眼。

### A6｜P2｜浮在最上层的小条、已经看不见的窗口被当成普通窗口列出来
- **位置**：`DockPreview/DockWindows.swift:438-447`。窗口服务器那张表查了层级和透明度，辅助功能来的这一批都没查。
- **触发**：
  - ChatGPT 的听写条 / 侧边栏这类浮在第 3 层、子角色却是标准窗口或对话框的 → ⌥Tab 里多出一张（alt-tab #5565，现在按层级挡）。
  - Outlook 的提醒窗口关掉后透明度变 0，但辅助功能仍报成标准窗口 → 一直留一张空卡，直到 Outlook 重开（alt-tab #5170）。
- **影响**：多一张没用的卡；它排第二时，按一下松开就切到它。
- **最小修法**：`merge` 里按编号查全表那一行：透明度是 0 的不列；层级不是 0 的只在 `AXMain` 为真或全屏时列。全表里查不到的照旧列。
- **怎么验**：`merge` 单测两条；真机开 ChatGPT 桌面版的侧边栏看。

### A7｜P2｜有的窗口明明有标题，卡片上只写 App 名
- **位置**：`DockPreview/DockWindows.swift:443-446`，标题只取辅助功能的。
- **触发**：Chrome 装成 App 的网页等，辅助功能标题是空的 → 同一个 App 几扇窗口分不清，「/」搜索也搜不到。
- **对方**：alt-tab #6089，空标题时退到窗口服务器的名字，再退到 App 名。
- **最小修法**：一行，标题空就用全表里同编号的 `title`（有屏幕录制授权时才有字；别的桌面那条路已经在用它）。
- **怎么验**：`merge` 单测一条。

## B. 需真机确认

### B1｜可能 P1｜切过去了，但上一个 App 的窗口还压在上面
- **位置**：`DockPreview/DockWindows.swift:159-173` `focus`，发完就走，不核对。
- **对方**：alt-tab #6064，日志里每一步都报成功、键盘焦点也过去了，窗口还在后面；11.9.0 起约 150 ms 后看一眼前后，被别的 App 盖着就再抬一次。我们的三步和它一样，没有这一眼。
- **修法**：150 ms 后读一次在屏列表（`look` 现成）；目标还在前台又被盖着，再 `AXRaise` 一次。用户已经切去别处就不抬。
- **怎么验**：两扇重叠的不同 App 窗口，快速 ⌥Tab 来回 50 次，数几次没到最前。

### B2｜可能 P1｜松开修饰键那一下丢了，面板一直开着
- **位置**：`DockPreview/WindowSwitcher.swift:831-864`。面板出来时现读过一次修饰键（`:359`），之后只靠事件。
- **对方**：alt-tab #6105（用户确认是豆包输入法的事件拦截吞了松开那一下）、#3567（36 条评论、没找到根因）、#588（换桌面之后）；DockDoor #826（快速按一下就留在屏上，多人报）、#1544。安全输入不会吞它：我们 2026-12-17 查过，alt-tab 的注释也这么写。
- **修法**：先弄清是哪一种，别急着加轮询。#6105 那种，alt-tab 自己做了一个吞掉松开的拦截来试，`NSEvent.modifierFlags` 也一直读成按着，照着它轮询没用；要读的是硬件那一层（`CGEventSource.flagsState(.hidSystemState)`），这条我没验证。别的几种（事件送丢了，系统的状态是对的）每 0.2–0.5 秒现读一次就够。我们现有的 0.5 秒刷新只在缩略图样式跑，不能直接借。
- **怎么验**：开着豆包输入法快按 ⌥Tab 五十次；再关掉它试一轮。卡住时按一下 ⌥ 应该能收，这是现在的退路。

### B3｜可能 P1｜睡醒或长时间开着后，程序坞预览不再弹
- **位置**：`DockPreview/DockWatcher.swift:85-91`。体检只比进程号和列表对象，都没变就认为还好；观察者「挂着但不再送通知」认不出来。
- **对方**：DockDoor #520、#771、#1061、#1111；它在醒来、屏幕醒来、切回登录会话后等辅助功能能用了，整套重建。
- **修法**：听 `didWakeNotification` 和 `sessionDidBecomeActiveNotification`，几秒后强制 `attach()` 一次。
- **怎么验**：合盖过夜，醒来直接停到图标上；再试快速切换用户后切回。

### B4｜可能 P1｜⌘Tab 后马上按 Q / W，退出或关掉的是当前 App 的
- **位置**：`DockPreview/WindowSwitcher.swift:323-339` 的 ponytail 只提到「前台文稿里会打出一个字」。
- **推断**：换掉系统 ⌘Tab 后按着的是 ⌘。面板当上 key 之前（列窗口 15–160 ms + 等缩略图最多 80 ms；「出现前等多久」选 0.2 秒时更长）按 Q，⌘Q 发给前台 App。用惯系统切换器「⌘Tab、Q」的人会中。
- **修法**：就是 ponytail 里写的升级路径，先摆一块透明、当 key 的面板收键。
- **怎么验**：文本编辑里打几个字不存，⌘Tab 后尽快按 Q，看是谁弹出存不存。

### B5｜P2｜最小化的多标签窗口，每个标签一张卡
- **位置**：`DockPreview/DockWindows.swift:438-447`，不去重。
- **对方**：DockDoor #1674（27.0.1 上的访达）、PR #1726；alt-tab #2017。
- **怎么验**：访达一扇窗口开三个标签，⌘M，停在访达图标上看几张。中了再按「同 App、都最小化、框完全一样」合成一张。

### B6｜P2｜关掉的窗口在别的桌面上留下空卡
- **位置**：`DockPreview/DockWindows.swift:448-450`，「不在任何桌面上的不列」挡住了微信关掉的聊天窗口。alt-tab 的说明写着另一种：Electron 藏起来的窗口**仍记着原来的桌面**，从另一个桌面看就是一扇正常的「在别的桌面」。
- **对方**：alt-tab #5714（Codex / Slack），它的 `PhantomWindowDetectorSpecs.md` 把这类单列一族；DockDoor #844、#895、#1441（微信、钉钉、Teams）。
- **怎么验**：桌面 2 用红钮关掉 Slack / 钉钉 / 飞书的窗口（不退出），到桌面 1 按 ⌥Tab。

### B7｜P2｜⌘Tab 时的预览：按 Esc 取消、⌘ 不松再按 Tab，预览不再出来
- **位置**：`DockPreview/SwitcherWatcher.swift:133-136`，列表没了就 `detach()`；重新开始找只靠「按下 ⌘」那一下，而 ⌘ 一直没松。
- **对方**：DockDoor 每次 ⌘Tab 按下都重新开始找。
- **修法**：列表没了时 ⌘ 还按着就接着轮询。
- **怎么验**：按住 ⌘，Tab、Esc、Tab。取决于 Esc 时系统是不是真的销毁那个列表。

### B8｜P2｜鼠标已经离开图标，预览还是弹出来
- **位置**：`DockPreview/DockPreview.swift:183-198`。换图标那条路到点时会看鼠标还在不在（`:200-210`），从收着弹出这条路不看，全靠程序坞报「没选中了」来取消。
- **对方**：DockDoor #1621，延时设成 0.2 / 1 / 2 秒都会。
- **影响**：最多闪一下，弹出后按鼠标位置很快会收。
- **修法**：弹之前也看一眼鼠标在不在图标的框里。
- **怎么验**：停到图标上不到 0.4 秒就快速甩开，重复几十次，看有没有闪。

### 只留意
- alt-tab #6219（27.4 测试版截图时窗口服务器卡死、被登出）、#5786：它结论是系统问题，走的接口和我们的 `CGSHWCaptureWindowList` 不同。升到 27.4 时跑一遍缩略图。

## C. 他们做得更好、值得考虑的（PLAN / 规则里没查到否决）

1. **卡住的 App 也能从切换器切走**：现在读辅助功能超时的 App 这次不列、之后 30 秒整个跳过（`WindowSwitcher.swift:94-95、221-228`），正转圈的 App 就从 ⌥Tab 里消失。窗口服务器知道它在屏上的窗口，切过去只要编号。可以只凭全表列出来（没有 ✕ 和 −）。需求：alt-tab #5346（Final Cut 卡住时列表不对）。
2. **带 ⇧ 按快捷键，从最后一扇开始**：换掉系统 ⌘Tab 后，面板没开时按 ⇧⌘Tab 现在什么都不发生（系统的也关了）；系统原来是有反应的。DockDoor #1719，PR #1723 已合并。
3. **被 `killall` 这类信号结束时，还回系统的 ⌘Tab**：alt-tab 的 `main.swift` 在 SIGTERM / SIGINT / SIGHUP 时先还原。我们强制退出后要等下次启动（规则 §5⅞ 写明了）。只建议做 SIGTERM，用信号源；真崩溃在信号处理里调系统接口不安全，保持现状。顺手：`HotKeyCenter.swift:1278` 我们的 ⌘Tab 没注册上时只记日志，这时两边都没有，应该把系统的还回去。

## D. 他们踩过、我们已经挡住的

- 事件记录要 0x100、清零（paneru #123），坐标不能贴着窗口边（alt-tab #5381、#5900）：`WindowServer.swift:84-106`
- 微信关掉的聊天窗口不在任何桌面，不列：`DockWindows.swift:448-450`
- 别的桌面上全屏 Chrome 多出的扁条、贴在文稿上的表单（alt-tab #6094 同类）：`DockWindows.swift:451-460`
- 程序坞重启、换进程、列表换一份后预览失效：`DockWatcher.swift:85-91`，5 秒体检
- 卡住的 App 拖住主线程：每个对象 0.3 秒超时 `DockWatcher.swift:188-196`，慢的 30 秒内跳过 `WindowSwitcher.swift:94-95`
- 程序坞选中项读两次、中途变了就崩：`DockWatcher.swift:154-155`
- 27 上切换器的项没有网址：按标题配，`DockPreview.swift:258`
- 台前调度下截到变形的小图：`WindowServer.swift:65-67`
- 拖着东西经过程序坞、等的时候点了图标还弹：`DockPreview.swift:168、179-181`
- 鼠标离开了预览不收 / 从图标移到卡片时收了（DockDoor #374、#472、#485）：按鼠标位置判断，`DockPreview.swift:562`
- 换桌面后预览还挂着：`DockPreview.swift:540`
- 退出后系统 ⌘Tab 没还回来、还了又被重入关上：`AppDelegate.swift:443-466`
- 安全输入时修饰键松开收不到（alt-tab #157、#3117）：2026-12-17 查过，规则第 81 行起
- 没有屏幕录制授权时退成图标 + 标题，不反复弹授权（DockDoor #893）：`WindowSwitcher.swift:308-309`
- DockDoor #1655 / #1589（点击全部失灵）：起因是它一直开着会吞点击的事件拦截，更新后系统不认它的授权。这一族没有事件拦截。**但 Kitty 别处有**（平滑滚动、音量键、鼠标按键……），同一个原因值得那几族看一眼

## E. 这一族以后改动前该查的关键词

- **alt-tab-macos**：`phantom` / `ghost window`、`wrong window` / `previous`、`stuck` / `keeps open`、`focus` / `key window`、`space` / `fullscreen`、`WeChat`、`tabs as windows`、`secure input`、`after sleep`、`drag`。源码先看各目录的 `*Specs.md`，坑都写在里面。
- **DockDoor**：`no preview`、`stops working after`、`multiple instances`、`minimized` / `native tabs`、`Cmd+Tab`、`click to minimize` / `click to hide`、`auto-hide` / `magnification`、`ghost` / `closed window`、`clicks blocked`、具体 App 名（Steam、JetBrains、Adobe、Teams）。
