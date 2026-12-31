# Kitty Tools Windows 版：第七十一版方案（PLAN-v62「notes」块：便签和同步）

2026-12-31。PLAN-v62 §2 的 notes 一块：mac 新 45（「平时显示」的值和行为）、76（新建图标），旧 111 / 134 / 135 / 136 / 137，加上便签的动画和交互逐处对。

**状态：在 Mac 上写的，一行没编译、没跑单测、没上机。** 分支 `claude/win-v62-notes-5d98d8`（从 `claude/win-v62` 的 `ba5a83d3` 切），交接 R437–R446，手测 4940–4999。规格 `reference/mac-0.12.1/notes.md`。
`REVIEW.md`、`HANDTEST.md`、`MAC-DIFF.md`、`STATUS.md`、`AGENTS.md`、`changelog.json`、`Directory.Build.props` 没碰，要改的写在 §3–§6。

- 设置同步表：Shared +0、C 组 +0；没有迁移、没加热键号、没加包。新属性一个：`Settings.NotesWindowBounds`（这台电脑自己的，不同步）。
- 新文件：`Notes/NoteWindowFade.cs`（整扇窗口进出场）、`NoteTaskBox.cs`（任务方框，从编辑器里拆出来共用）、`NoteCardText.cs`（卡片上的字）、`NoteImageCropLayer.cs`（原地裁切，换掉对话框 `NoteImageCrop.cs`）、`App/MotionScreenProbe.Notes.cs`；Core `Notes/NoteImageCrop.cs`。
- **同步的合并规则、文件格式、哈希一个字节没动**，`Fixtures/sync-golden.json` 的单测照旧。

## 1. 逐条对照

| mac | 提交 | Windows 原来 | 怎么做 | R |
|---|---|---|---|---|
| WebDAV 列目录分页，列不全就停 | `cabaef73` | 只列第一页，第 751 个起当成没了 | **照做** | R437 |
| MOVE 不认（含反向代理回 400 / 403 / 502）时直接传 | `765a21db` | 只认 405 / 501 | **照做** | R437 |
| 拿到的大小不对，下一轮再拿 | `765a21db` | 照收 | **照做** | R437 |
| 三台起一轮隔久一点 | `cabaef73` | 固定 60 秒 | **照做** | R437 |
| 导入说清没动的为什么；图片链接带标题、尖括号、空格；导出文件名按完整的大小写判重 | `cabaef73` | 只说「没动 N 条」；这几种链接找不到图；`ß`、`İ` 会撞 | **照做** | R438 |
| 清除格式、加粗、斜体在叠着的格式里不留残标记 | `765a21db` | 会剩下单个 `*` | **照做** | R439 |
| 粘网页的有序列表、粗体里的换行、「复制图片」 | `765a21db` | 编号接错、换行后不粗、粘成网址 | **照做** | R439 |
| 换主显示器后浮动便签不跳 | `cabaef73` | 按旧坐标，会跳到别的屏 | **照做** | R441 |
| 从别处打开一条，列表滚到它 | `cabaef73` | 每次整列重建、停在顶上 | **照做** | R443 |
| 两条便签第一张图一样，两张卡都显示 | `cabaef73` | 本来就按便签各记各的 | **已有** | — |
| 「新建便签」用便签自己的图标 | `cabaef73` | 加号 | **照做** | R443 |
| 「平时显示」三选一 | `3f5dfef9` | 两个开关 | **设置行由 settings 块做好了**（`claude/win-v62-settings-052051`，缩略图、搜索词、单测都在那边）；值还是两个开关，行为一直就对 | — |
| 分段选择器放开后灰块还原 | `b9c699fa` | — | **不适用**（SwiftUI 的毛病） | — |
| 便签的动画和交互 | 一直就有 | 见 §7 | **§7 里 39 行改了或补上**，做不到 5 处，近似 6 处 | R440–R445 |

顺带修掉的（对的时候看见的）：
- 便签墙上方向键挑的那张和工具栏管的不是同一条——挑到第三张、点工具栏「删除」删的是第一张。选中合成一份。
- 右键删没选中的那条，右边正看着的也跟着换。
- 焦点在搜索框里搜着、正改着正文，改得不含搜索词了，右边当场换成别的便签。
- Ctrl+W 焦点在列表右栏的正文里时什么都不做。
- 标题段的上下留白按标题自己的字号算，比 mac 大；列表符号、代码块的围栏行颜色和 mac 反着。

## 2. 替用户定的

1. **打开的便签、预览卡、浮动便签整扇淡入淡出**用分层窗口的透明度（同钉图），滑的是窗口本身（最多 48）。药丸和标签列改成透明窗口、只画自己的东西——以前一扇亚克力底板跟着露出来。真机上要是有白边、闪一下，见 R440 的退路。
2. 打开着一条时点另一张标签：窗口不动，只有里面换（淡入、从 0.97 放大）。mac 是旧的淡掉、新的从边上出来，两张同时在；两扇窗叠着淡在 Windows 上会看见两层阴影。
3. 标签超过 10 张时没有阴影（一张一个 `ThemeShadow`，几十张时扇出那一下会掉帧）；十张以内照 mac。
4. 「归档」「取消归档」「放回」照 mac 只在有东西可撤时出提示，放回、取消归档只给读屏念。以前取消归档也弹一条。
5. 从别的程序拖一段**字**进便签也收（mac 的文本框本来就收）；拖图片落在指针那儿。
6. 裁切框外按住不再「重新拉一个」（mac 没有），改成拖边、拖角、挪。
7. 墙 ↔ 列表换的时候，顶上那排分段和搜索框是同一份、当场换位置，不跟着淡：搜索框里可能正打着字，拆成两份会丢光标。

## 3. 交接（Windows 那边先核对、再真机看）

先编过、单测全过。改过或新加的：`SyncServerTests` 5 条、`NoteBookTests`、`NoteMarkdownFilesTests`、`NoteMarkdownTests`（一条随机的）、`NoteRichPasteTests`、`NoteDeckLayoutTests`、`NoteFloatLayoutTests`、`NoteWallTests` 3 条、`NoteCaptureRulesTests` 1 处、`NoteImageCropTests` 4 条（新）、`L10nTests` 白名单一行。
最可能编不过的：`NotesWindow.cs`（改了一半）、`NoteWindowFade.cs`（P/Invoke）、`NoteImageCropLayer.cs`、`NoteCardText.cs`（`RichTextBlock` 里嵌 `InlineUIContainer`）。
然后跑 `--motion-screen-test=<目录>`、`KITTY_MOTION_ONLY=notes`（屏幕会被占约一分钟，先说一声），15 段对着 §7 看；再跑 `--notes-ui-probe` 出静态图。

- **R437 WebDAV**：`Core/Sync/WebDav.cs`（`NextLink`、`Incomplete`）、`SyncServer.cs`（`UploadAsync`、`Interval`）、`Storage/SyncFolder.cs`。先核对：`SyncServerProbe` 照旧过；日志里一轮的间隔，两台 60 秒、五台约 260 秒。
- **R438 导入导出**：`Core/Notes/NoteMarkdownFiles.cs`、`NoteBook.Adoption`、`NotesTransfer.cs`。核对：把同一个文件夹导两遍，第二遍说「N 条不比现在的新，没动」。
- **R439 格式和粘贴**：`Core/Notes/NoteMarkdown.cs`（`Rewritten`）、`NoteRichPaste.cs`。核对：随机测试 `RandomFormattingNeverFails` 过；从 Edge 里「复制图像」粘进来是图。
- **R440 屏幕边缘那叠**：`NoteDeck.cs`、`NoteDeckWindows.cs`、`NoteWindowFade.cs`、`NoteMotion.cs`。
  先核对：① 药丸、标签列两扇透明窗口有没有白底、黑底、一道亮边（同 `Notice.cs`、`NoteFly.cs` 的做法，那两处真机没事）；② 打开的便签加 `WS_EX_LAYERED` 之后，圆角、DWM 阴影还在不在，打字、输入法候选窗、滚动对不对；
  ③ 标签的阴影有没有被裁。有问题的退路：`NoteDeckUi.Stage` 换回亚克力是一处；`NoteWindowFade.Conceal` 直接 return 就回到不淡，别的不受影响。
- **R441 浮动便签**：`NoteFloats.cs`（照 mac 重写）、`Core/Notes/NoteFloatLayout.cs`（`Origin`）。核对：旧的 `NotesFloatPlaces` 读得进来；接两块屏、在系统设置里换主显示器，固定着的便签还在原来那块屏的原处。
- **R442 快速记一条**：`NoteCaptureWindow.cs` 选中的圈走 snap、标题框 ↓ 到正文。整扇淡出、底栏模糊替换等 input 块（§3.9）。
- **R443 全部便签窗口**：`NotesWindow.cs`。按键全收到 `OnPreviewKeyDown`（先于输入框）；列表按编号留着行、只换变了的（以前每 250 ms 整列重建）；撤销一栈管删除和归档；记住位置和大小。
  核对：① 搜索框里打中文组字时 Ctrl+字母不误触；② 正文里 Ctrl+P / Ctrl+. / Ctrl+Shift+A 对着这条；③ 300 条便签时打字不卡、列表不跳；④ 拖动排序后顺序对、滚动位置不动。
- **R444 便签墙**：卡片拆成三层（holder 管位置和进出、pose 管斜和放大、卡片只留阴影），位移用 `NoteMotion.SlideFrom`（从正画着的地方接着滑）；跟随滚动逐帧采样。
  核对：卡片斜着放大时字糊不糊；`ThemeShadow` 在两层变换里还在不在；拖着一张快速甩、松手，别的卡片不跳。
- **R445 正文**：裁切层、拖宽、拖进来、手形光标、段距。核对：① 拖把手时 RichEdit 反复 `InsertImage` 闪不闪、内存回不回落（50 ms 起、按上次花的时间放慢）——闪得明显就把 `MoveImageDrag` 末尾那个 `if` 去掉，图照样跟手，字松手才挪；
  ② 裁切时点标题框 = 取消；③ 从资源管理器拖一张图进来落在指针那儿，拖一个 .zip 什么都不发生；④ 方框上滚轮能滚、右键出五种状态。
- **R446 逐帧自检**：`MotionScreenProbe.Notes.cs`，`MotionScreenProbe.cs` 里只加了调它的四行。

### 3.9 给别的块

- **settings**：
  - 「平时显示」你们已经做了，这边没再写；「不显示药丸」「一直展开」两行的旧句子（`L10nTable.Kept.cs`、`L10nTable.Settings.cs` 的 `search.notes.deckAlwaysFanned`）并完没人用了，归你们删。
  - 全部便签窗口的两排分段在后台还是强调色：你们的 `SettingsUi.SegmentActive` 并进来以后，在 `NotesWindow.cs` 的 `WindowRelease.OnActivated` 里照 `SettingsWindow.OnWindowActivated` 调一下（主会话并的时候接，三行）。
  - 设置 › 通用 › 同步里连服务器时那句「大约一分钟一轮」加「三台起慢一些」（mac 也改了）。
- **input**：
  - `PanelStandIn` / `PanelEntrance` 并进来以后，`NoteCaptureWindow.cs` 的 `Motion.SqueezeIn(_root)` 换成 `PanelEntrance.Squeeze()`、露面给 `fades: true`、Esc 和点别处收起用 `PanelStandIn.Hide(this, fades: true)`（存下去飞走的那次不给）。
  - 那叠、打开的便签、预览卡**不用**接 `PanelStandIn`：已经用 `NoteWindowFade` 淡窗口自己了（要边滑边淡，盖一张截图做不出来）。
  - `PanelFooter` 换提示时 mac 是模糊替换（`NoteCaptureView.swift:177`，settle）。
  - 便签的右键菜单、「⋯」菜单现在是 `MenuFlyout`；mac 头部「⋯」点开的是自己画的菜单（snap 淡入，`NoteSheet.swift:115`）。全 App 的菜单统一改的时候带上。
- **clip / pin**：数据打不开选「重新开始」时，mac 把 `shots/`（截图历史）也一起挪进 `damaged-…/`（`Storage/Backup.swift`），Windows 的 `Recovery` 没挪。
- **主会话**：`Core/Notes/NotesWindowRules.LandingIndex` 早就没人用（只有单测），可以删。

## 4. 手测（`HANDTEST.md` 新一节「PLAN-v71：便签和同步」）

慢放：手机 240 帧录屏，或跑 R446 看逐帧。★ 是冒烟。

**屏幕边缘那叠**
4940. ★ 鼠标靠到药丸 → 药丸淡掉，标签一张接一张从屏幕边外弹出来（最上面的先到，最后一张略冲过头再回来）。慢放看：药丸两头是圆的，没有一整条底板跟着出来，标签有阴影。
4941. 鼠标挪开 → 标签一起滑回去、淡掉，药丸淡回来。
4942. ★ 停在一张标签上 → 它往外探一点，旁边滑出一张小纸；挪到下一张，小纸滑过去、字换掉，不闪。
4943. ★ 点一张标签 → 便签从边上滑出一小段、从略小长到原大、淡进来；那张标签立正、往外探。按 Esc → 淡掉。
4944. 打开着再点另一张标签 → 里面换成那一条，光标在新的那条里。
4945. 按着标签上下拖 → 别的标签让位（滑过去），松手落下；删一条 → 剩下的滑上来，那条淡掉。
4946. 按「叫出便签」的快捷键 → 那一列出来；↑ ↓ 在标签之间走、旁边出预览，走到头绕回去；Enter 打开；Ctrl+W 收；再按一次快捷键也是收。
4947. 从资源管理器拖一张图片到打开的便签上 → 那一列不收，松手图落进正文。
4948. 设置 › 便签 › 屏幕边缘 › 平时显示：药丸 / 一直展开 / 不显示各选一遍，边上马上跟着变。
4949. 两块缩放不一样的屏各看一遍 4940、4943：位置贴边、没有伸到隔壁屏。

**浮动便签**
4950. ★ 右键标签 ›「浮在屏幕上」→ 便签从边上往屏幕里滑出来、淡入；点「收回边缘」→ 朝那条边滑、边滑边淡。
4951. 按住打开的便签侧边那张标签往外拖 → 当场跟着手走；松手在屏幕外面一半 → 滑回可见区里。
4952. 固定一张浮着的，退出再打开 → 还在原处、一样大。
4953. 接两块屏，固定一张在副屏上，去系统设置把副屏设成主显示器 → 它还在原来那块屏的原处。
4954. 没拉过大小的，改 设置 › 便签 ›「便签大小」→ 下次浮出来是新的大小；自己拉过的保持拉过的。

**快速记一条**
4955. Alt+N，按 Ctrl+1 / Ctrl+2 → 选中的圈淡进淡出；标题框里按 ↓ → 光标到正文。

**全部便签窗口**
4960. ★ 工具栏「新建便签」是一张带加号的便签；每个钮停一下，提示里有键位。
4961. ★ 列表里滚到很下面，从那叠右键 ›「在全部便签里打开」打开另一条 → 列表滚到它；光标不在正文里。
4962. ★ 选中一条按 Ctrl+Shift+A → 提示「已归档」+「取消归档」；按 Ctrl+Z → 放回原处、选中它。删一条、归档一条，连按两次 Ctrl+Z → 先放回后做的。
4963. Ctrl 点三条 → 底下一条胶囊从窗口底边升上来；点「固定」→ 三条都固定、还勾着；点「删除」→ 三条淡掉、胶囊降下去；提示上点「放回」→ 三条都回来。
4964. 搜一个词，点开结果、在正文里把这个词删掉 → 右边还是这一条，不跳走。
4965. 最近修改排序下改一条旧的 → 它挪到最上面，列表跟着滚到它。
4966. 焦点在正文里按 Ctrl+F → 便签内查找；焦点在列表里按 → 搜索框，外面亮一圈。
4967. 焦点在正文里按 Ctrl+W → 列表：关窗；便签墙上开着一张时：先收回那张。
4968. 删到一条不剩 → 列表淡掉、「还没有便签」淡进来；Ctrl+Z → 反过来。
4969. 挪窗口、拉大小，关掉再打开 → 在原处、一样大；拔掉那块屏再打开 → 在鼠标那块屏正中。

**便签墙**
4970. ★ 鼠标停在一张上 → 立正、略抬起来（有一点弹）；挪开 → 斜回去。方向键挑 → 后面淡出一块灰底，挡住的滚出来；按着不放 → 一格一格直接到。
4971. ★ 点一张 → 一张纸从它那儿长到中间，后面暗下来，字淡进来；Esc → 纸缩回那张卡片。慢放看：缩回去的路上纸一直在，不会半路没了。
4972. 右键固定一张 → 它滑到「已固定」那一段，别的让开，小标题跟着挪，不是瞬间跳过去。
4973. 按住一张拖 → 跟手歪着，别的让位；松手落下，甩着松手略晃两下停。拖到一半很快松手 → 别的卡片从半路滑到位，不跳。
4974. 换到「归档」、搜一个词 → 走掉的淡掉、留下的滑到新位置、新来的淡进来。
4975. 开着编辑卡拉窗口大小 → 卡片跟着变大小、还在正中。
4976. ★ 卡片上的字：任务是画出来的方框（五种都看）、做完的划线变淡、粗体斜体、行内代码带底、引用缩进、红字是红的。关掉「Markdown 样式」→ 只剩方框和颜色。
4977. 从那叠「在全部便签里打开」，窗口原来没开 → 一打开那张就在中间，没有长出来的过程。

**正文**
4980. ★ 右键图片 ›「裁切…」→ 正文那块变深、整张图放下；拖边、拖角、框里挪；比例选 1:1 → 框变成正方形；Enter → 换成裁好的，Ctrl+Z 换回来。
4981. 裁切时按方向键、Shift+方向键 → 框挪 1 / 10；Esc → 取消；点标题框 → 也是取消；滚轮 → 后面不滚。
4982. ★ 拖图片右下角的把手 → 图跟着手变大小，下面的字跟着挪；按着时 Esc → 回到原来；松手后 Ctrl+Z 一步回去。慢放看：图不闪白。
4983. 鼠标停在任务方框上是手形；按着 Ctrl 停在链接上也是手形，点了打开；在方框上滚轮，正文照滚。
4984. 从资源管理器、从 Edge 里各拖一张图到正文中间 → 落在指针那一行下面，自己占一行。
4985. 标题上下的留白、引用块两头的留白和 mac 并排看一样；第一行就是标题时上面不多空。
4986. 最近删除里的便签点方框 → 不动。

**格式、粘贴、导入、同步**
4990. 选中「**粗*斜***」中间几个字点「清除格式」→ 剩下的不多星号；叠着加粗、斜体各点两次 → 回到原样。
4991. 从网页拷一段从 3 开始的编号列表 → 粘进来是 3、4、5。网页图片右键「复制图像」→ 粘进来是图。
4992. 导入一个 .md，里面 `![](<我的 图.png> "标题")` → 图带进来。同一个文件夹导两遍 → 第二遍说「没动」和为什么。
4993. ★ 连坚果云，图片文件夹里超过 750 个文件 → 两台都同步完，一张没少。
4994. 连一台反向代理后面的 WebDAV（MOVE 会失败）→ 图片照样传上去，服务器上不留 `.kitty-…partial`。
4995. 三台、五台电脑连同一个坚果云放一小时 → 不出「请求太多」。
4996. 设置 › 辅助功能关掉「动画效果」，走一遍 4940、4943、4950、4971、4974 → 那叠和浮动便签直接出现 / 消失；窗口里的只淡 0.2 秒、不挪不缩。
4997. 讲述人开着走一遍 4962、4970 → 念「已取消归档「…」」；卡片念标题、已固定、纸色、做了几项、什么时候改的。
4998. 从 0.7.5 升级：固定着的浮动便签、便签墙 / 列表的选择、「一直展开」都还在。
4999. 和一台 0.12.1 的 Mac 互相改、删、加图片一轮 → 两边一样（合并规则没动，走一遍防万一）。

## 5. 更新日志建议

| type | scope | 中文 | English |
|---|---|---|---|
| ui | 便签 | 屏幕边缘那叠、浮动便签、便签墙的动画全部重做：标签一张张弹出来，便签带着阴影滑出、淡入，墙上的卡片挪位置时滑过去，不再一下跳到 | Rebuilt the animations for edge notes, floating notes and the note wall: tabs spring out one by one, notes slide and fade in with their shadow, and cards glide to their new spots |
| ui | 便签 | 便签墙的卡片上，任务方框、粗体、代码、链接和文字颜色都显示成编辑时的样子 | Cards on the note wall now show checkboxes, bold, code, links and text colors just like the editor |
| feat | 便签 | 图片直接在便签里裁切，能选比例、用方向键微调；拖右下角时图片实时变大小 | Crop images right in the note with preset ratios and arrow-key nudging; images resize live as you drag the corner |
| feat | 便签 | 图片和文字能从别的程序直接拖进便签 | Drag images and text from other apps straight into a note |
| feat | 便签 | 归档也能用 Ctrl+Z 撤回；全部便签窗口里固定、归档、换颜色等快捷键在哪都能用，悬停提示里写着键位 | Ctrl+Z also undoes archiving. Shortcuts for pin, archive, color and more work anywhere in All Notes and appear in tooltips |
| fix | 便签 | 从别处打开一条便签时，列表会滚到它；打字时列表不再跳回顶上；窗口记住位置和大小 | Opening a note from elsewhere scrolls the list to it, the list no longer jumps to the top while you type, and the window remembers its size and position |
| fix | 便签 | 便签墙上用方向键挑中一张后，工具栏的按钮不再作用到别的便签上 | Toolbar buttons now act on the note you picked with the arrow keys on the note wall |
| fix | 便签 | 换了主显示器，固定着的浮动便签还在原来的位置 | Pinned floating notes stay put when you change the main display |
| fix | 便签 | 在叠着的格式里清除、加粗、斜体不再留下多余的星号；粘贴网页列表编号正确，网页图片粘进来是图片 | Clearing or toggling nested formatting no longer leaves stray asterisks. Pasted web lists keep their numbers, and copied web images paste as images |
| fix | 便签 | 导入时说清哪些没动、为什么；路径带空格或标题的图片也能带进来 | Import now explains which notes were left alone and why, and finds images whose links contain spaces or titles |
| fix | 同步 | WebDAV 文件多于 750 个、经过反向代理时也能同步；电脑多时自动放慢，不再被服务器限流 | WebDAV sync handles folders with more than 750 files and servers behind a reverse proxy, and slows down with more computers to stay under rate limits |

## 6. `MAC-DIFF.md`

**删掉**（「便签的长期例外」那一段）：
- 「行内图片：拖把手改宽是松手才换…裁切是一个对话框…」整条。
- 「屏幕边缘那叠：透明窗口在用户机器上是白的…」到「出现、消失不淡入淡出」：药丸、标签列是透明窗口了。留下：四扇小窗、感应范围是另一扇看不见的、贴在工作区边上、打开的便签拿前台、全屏的认法、Alt 拖药丸。
- 「那叠的动效（R108）」整条，除了最后一句「关了动画效果时直接出现 / 消失」。
- 「便签墙：…走 XAML 的隐式过渡…」那句；「有便签 ↔ 空状态只淡入新的、不交叉」；「快速记一条飞进那叠：…药丸窗口本身不鼓」。
- 「在设置里换了强调色，便签窗口的分段到点回这扇窗时才变」留着。

**加上**：
- 打开着一条时点另一张标签：只有里面换（mac 旧的淡掉、新的从边上出来）。
- 标签超过 10 张时没有阴影。
- 墙上卡片抬起来时阴影变深用系统的缓动（位置、放大、转正是 mac 那条弹簧）；任务行里的行内代码没有底色。
- 墙 ↔ 列表换的时候，分段和搜索框当场换位置、不淡。
- 光标：停在图片上还是 I 形（mac 是箭头：盖一块换光标的就点不到图了）；裁切框里是四向箭头（mac 是张开的手，Windows 没有）。
- 拖把手时下面的字每 50 ms 起跟一次（mac 每一帧），图片没有圆角（RichEdit 的图片对象）。
- 全部便签窗口没有全屏（mac ⌃⌘F）：用最大化。

## 7. 动画和交互对照表

`Notes/` 省掉；行号是 `41cd47d1` 的。「改了」= 这一块改的。197 行全在里面。

### 7.1 快速记一条

| mac | 是什么 | Windows 现在 | 结论 | 在哪 |
|---|---|---|---|---|
| NoteCaptureView.swift:72、129 | Esc 取消、Ctrl+Enter / Enter 记下、焦点 | 一样；标题框 ↓ 到正文以前没有 | 改了 | `NoteCaptureWindow.cs` |
| NoteCaptureView.swift:104、109 | 选中的目的地一圈强调色，snap 淡进淡出 | 以前 0.17 s 的系统过渡 | 改了 | `NoteMotion.FadeAlong` |
| NoteCaptureView.swift:177、198 | 底栏换提示：模糊替换，settle | 淡入 | 近似：XAML 没有模糊过渡；共用件归 input（§3.9） | — |
| NoteCaptureView.swift:250、256 | 「拿掉这张图」的提示和读屏动作 | 一样 | 一样 | — |
| NoteFly.swift:90、91、94、97、100、103、104 | 纸条飞进那叠：各条淡和弹簧 | 逐个数对过，一样 | 一样 | `NoteFly.cs` |

### 7.2 屏幕边缘那叠

| mac | 是什么 | Windows 现在 | 结论 | 在哪 |
|---|---|---|---|---|
| NoteDeckPill.swift:40、41、43、44、45、116、271、276、280、283；NoteDeck.swift:235、236 | 点一下扇出、按住修饰键拖药丸换边换高度、松手贴回 | 一样（Alt） | 一样 | `NoteDeckPillWindow` |
| NoteDeckPill.swift:257、262；NoteDeckPanel.swift:79、89、91、94、96 | 感应范围里鼠标进来 = 扇出；面板上的进出 | 另一扇看不见的感应条，效果一样 | 一样 | `NoteDeckSense.cs` |
| NoteDeckPill.swift:286 | 右键药丸：新建、全部便签、设置 | 一样 | 一样 | — |
| NoteDeckPill.swift:220、225、232 | 纸条落进来：那一道 0.3 → 1（pop）、药丸竖着鼓 1.12（0.4 s） | 那一道一样；以前只有色条鼓，现在整个药丸鼓 | 改了 | `NoteDeckPillWindow.Arrive` |
| （setBodyShown） | 药丸淡掉 0.10 / 淡回来 0.12 | 以前一下没、一下有 | 改了 | `SetShown` |
| NoteDeckView.swift:282、286 | 标签一张张从边外弹出来（pop，每张晚 45 ms）；收回一起滑、淡 0.10 | 曲线一样；以前整条亚克力底先露出来 | 改了（透明窗口） | `NoteDeckWindows.cs` |
| NoteDeckView.swift:176、177 | 拖动排序时别的让位，glide；被拖的跟手 | 一样 | 一样 | — |
| NoteDeckView.swift:190 | 增删、换顺序：settle | 剩下的滑一样；以前新来的、走掉的不淡 | 改了 | `FadeAlong` |
| NoteDeckView.swift:372、390 | 打开的立正、探出 8；停着探出 4，glide | 一样；标签阴影以前没有 | 改了（10 张以内） | `Caster` |
| NoteDeckView.swift:44、46、73 | 预览卡：偏 8 + 淡入，snap；收反过来 | 以前先出纸、里面再滑 | 改了（整扇） | `NoteWindowFade` |
| NoteDeckView.swift:59、64、72 | 打开的便签：偏 24、0.97、淡入（glide），关掉淡 0.10 | 以前先出纸、关掉一下没 | 改了（整扇）；换一张时只换里面（§2-2） | `NoteWindowFade` |
| NoteDeckView.swift:74；NoteFloatPanel.swift:83；NotesWindowView.swift:87 | 减弱动态效果时符号不跳 | `Motion.SwapGlyph` 减弱时直接换 | 一样 | — |
| NoteDeckView.swift:377 | 按着标签拖、点一下打开 | 一样 | 一样 | — |
| NoteDeckView.swift:401、403；NotesWallView.swift:389、391 | 读屏的默认动作、「更多动作」 | 标签、卡片读得到、Enter 打开；更多动作是 Shift+F10 出右键菜单 | 换成 Windows 的做法 | — |
| NoteDeck.swift:245、488 | 叫出来时的键盘；点别处收起 | 以前 ↑↓ 到头停住、不出预览，没有 Ctrl+W、Ctrl+,；从别处拖东西过来会收 | 改了 | `NoteDeck.ColumnKey` |
| NoteDeckLayout.swift:138；NoteDeckOptions.swift:35；NoteDeckState.swift:37 | 枚举 | — | 略 | — |

### 7.3 打开的便签、浮动便签

| mac | 是什么 | Windows 现在 | 结论 | 在哪 |
|---|---|---|---|---|
| NoteSheet.swift:66、87；NoteSheetModel.swift:40 | 按着那张标签 / 头部拖出去，点标签关掉，读屏 | 一样；标签以前读屏进不去 | 改了 | `NoteSheetTab` |
| NoteSheet.swift:110、115、116、179 | 「⋯」菜单：snap 淡入、点外面关、悬停、点选 | 系统的 `MenuFlyout` | 不改：全 App 的菜单一起定（§3.9） | — |
| NoteSheet.swift:193 | 标题框 Esc | 一样；↓ 到正文以前没有 | 改了 | `NoteSheetView.cs` |
| NoteSheet.swift:216 | 换图标（固定 ↔ 取消固定） | `Motion.SwapGlyph` | 一样 | — |
| NoteSheet.swift:227、231 | 头部钮悬停垫墨 10%、提示 | 一样（系统按钮的 0.08 s 淡变） | 一样 | — |
| NoteFloat.swift:358、361 | 浮出来：淡入 0.12，从那叠出来的滑 48（glide） | 以前一下出现 | 改了 | `NoteFloatWindow.Appear` |
| NoteFloat.swift:466、467、469、470、471、472、479 | 收回：滑 48、边滑边淡（retract）；没有边只淡 0.10 | 以前一下没 | 改了 | `NoteFloatWindow.Leave` |
| （setFrame settle） | 松手在外面滑回来 | 以前跳回来 | 改了 | `Land` |
| NoteFloat.swift:394、595；NoteFloatPanel.swift:54 | 菜单的键、点一下到最前 | 一样 | 一样 | — |
| NotePanel.swift:21、28、29、41、43、44、45 | 面板的按键转发、Esc | WinUI 的按键路由，效果一样 | 一样 | — |

### 7.4 全部便签窗口

| mac | 是什么 | Windows 现在 | 结论 | 在哪 |
|---|---|---|---|---|
| NotesWindowView.swift:45 | 墙 ↔ 列表交叉淡变，settle | 以前按 0.24 s 截断、曲线是缓动 | 改了 | `ToggleLayout` |
| NotesWindowView.swift:49、52 | 批量那一条从底边升上来 + 淡，settle；减弱时只淡 | 以前只升 24 | 改了（54） | `ShowMarking` |
| NotesWindowView.swift:104、182；NotesWallView.swift:60 | 有便签 ↔ 空交叉淡变，settle | 以前只淡入新的 | 改了 | `ShowContent` |
| （List） | 行增删不带动画；滚到选中的 | 以前每次重建、每行滑进来、停在顶上 | 改了 | `FillRows`、`RevealRow` |
| NotesWindowView.swift:163、214、609；NotesWallView.swift:310 | Esc：清搜索 / 取消多选 / 收编辑卡 | 一样 | 一样 | `OnKeyDown` |
| NotesWindowView.swift:236 | 「清除搜索」手形光标 | `HyperlinkButton` | 一样 | — |
| NotesWindowView.swift:294、296、298、301、304、305、306、307、311；NotesWindow.swift:1380 | 快捷键 | 以前焦点在列表、墙、搜索框时 Ctrl+P、Ctrl+Shift+A、Ctrl+.、Ctrl+,、Ctrl+T 不认；Ctrl+W 在右栏正文里不关窗 | 改了 | `OnPreviewKeyDown` |
| NotesWindow.swift:114、125、772、775、795、880、894 | 撤销栈：删除、归档、一批，后做的先撤，放回后选中 | 以前只管删除、不选中 | 改了 | `UndoRemoval` |
| NotesWindowView.swift:351、368、376、383、387、390、393、399、405、412、423、426 | 工具栏的提示带键位 | 以前大半只有名字 | 改了 | `AddAction` |
| NotesWindowView.swift:550 | 标题框 Esc 收编辑卡 | 一样 | 一样 | — |

### 7.5 便签墙

| mac | 是什么 | Windows 现在 | 结论 | 在哪 |
|---|---|---|---|---|
| NotesWallView.swift:249、250 | 重排 settle、拖动让位 glide；进来的、走掉的淡 | 以前都是 glide，固定一张时它直接跳过去，进出不淡 | 改了 | `ArrangeWall`、`Put`、`FadeInto` |
| NotesWallView.swift:432 | 拖着的 1:1 跟手（track） | 一样 | 一样 | `OnCardMoved` |
| NotesWallView.swift:461 | 松手落下 glide | 一样；以前半路松手会跳 | 改了 | `SlideFrom` |
| NotesWallView.swift:374 | 按手速歪、停手摆正，swing | 真弹簧、带速度 | 一样 | `NoteMotion.Swing` |
| NotesWallView.swift:673 | 悬停 / 拖着立正、1.02、抬 2、阴影，glide | 以前是系统缓动 | 改了（阴影深浅近似） | `Pose` |
| NotesWallView.swift:674 | 选中底和立正，snap | 以前底一下有、立正是系统缓动 | 改了 | `Select` |
| NotesWallView.swift:191、289 | 方向键 snap、连发直接到、点开 glide；跟随滚动只滚到看得见 | 以前滚到正中、系统动画 | 改了 | `RevealWall` |
| NotesWallView.swift:302 | Enter / 空格打开，多选时不开 | 以前多选时也开 | 改了 | `OnWallKeyDown` |
| NotesWallView.swift:246、409 | 点空处墙拿焦点；按下就跟、挪过 4 才算拖 | 一样 | 一样 | — |
| NotesWallView.swift:125、152、154、155 | 暗：开 glide、收 settle；减弱时 0.2 淡 | 以前是缓动、减弱时一下有 | 改了 | `ExpandCard`、`CollapseCard` |
| NotesWallView.swift:143、147、148 | 编辑区晚 0.08 淡入 0.12，淡出 0.10 | 一样 | 一样 | — |
| NotesWallView.swift:97、585 | 纸长到中央（glide）、缩回去（settle） | 长一样；以前缩到 0.24 s 就拆，尾巴被切掉 | 改了 | `Seconds` |
| NotesWallView.swift:496、497 | 放大的那张自己淡掉 / 淡回来 | 以前是缓动 | 改了 | `HideOpenedCard` |
| NotesWallView.swift:119、121 | 点暗处收回，双击第二下不算 | 一样 | 一样 | — |
| NotesWallView.swift:862 | 编辑卡里 Esc 收回 | 一样 | 一样 | — |

### 7.6 正文、图片、裁切

| mac | 是什么 | Windows 现在 | 结论 | 在哪 |
|---|---|---|---|---|
| NoteTaskPop.swift:73、74、81、85 | 点方框弹 0.85 → 1（pop），对勾画 0.2 s | 一样 | 一样 | `NoteEditor.TaskPop.cs` |
| NoteTextView.swift:1184、1186 | 正文里 Esc | 一样 | 一样 | — |
| NoteTextView.swift:1508、1523、1531、1533、1536、1541 | 点方框、Ctrl 点链接、拖把手 | 拖把手以前只画框、松手才换 | 改了（实时） | `MoveImageDrag` |
| NoteTextView+Images.swift:180 | 拖着时 Esc 取消 | 以前没有 | 改了 | `CancelImageDrag` |
| NoteTextView.swift:1553、1573、1575、1592、1598 | 光标：把手双箭头、方框和链接是手 | 方框、链接以前是 I 形 | 改了 | `Pad`、`ShowLinkPad` |
| NoteTextView.swift:1589、1594 | 光标：图片上是箭头 | I 形 | 做不到：RichEdit 自己管光标，盖一块就点不到图 | — |
| NoteTextView.swift:1628、1649 | 右键菜单按鼠标 / 键盘叫的认位置 | 一样 | 一样 | — |
| NoteTextView.swift:1895、1903、1913 | 纯文本粘贴的键 | 一样（Ctrl+Alt+Shift+V） | 一样 | — |
| NoteImageCrop.swift:246、256、274 | 拖边、拖角、框里挪 | 以前是对话框、只有四角 | 改了（原地） | `NoteImageCropLayer.cs` |
| NoteImageCrop.swift:293 | 八个方向的光标 | 以前没有 | 改了 | `ShowCursor` |
| NoteImageCrop.swift:252 | 框里是张开 / 握住的手 | 四向箭头 | 做不到：Windows 没有这两种光标 | — |
| NoteImageCrop.swift:306、315、319 | Enter、Esc、方向键（Shift 10） | 以前只有 Enter、Esc | 改了 | `OnKeyDown` |
| NoteImageCrop.swift:365 | 滚轮吞掉 | 对话框本来就不滚后面 | 改了 | — |
| （draggingEntered） | 图片从别的 App 拖进来 | 以前不收 | 改了 | `OnDrop` |

### 7.7 同步

| mac | 是什么 | Windows 现在 | 结论 |
|---|---|---|---|
| NoteSyncServer.swift:287、350 | 请求种类的枚举 | — | 略 |

**做不到（5）**：图片上的箭头光标；裁切框里的手形光标；图片的圆角（RichEdit 的图片对象）；打开的便签不激活 App（系统没有「当键盘焦点又不激活」）；底栏提示的模糊替换（XAML 没有这种过渡）。
**近似（6）**：换一张便签只换里面；标签超过 10 张没阴影；卡片阴影深浅的缓动；拖把手时字每 50 ms 跟一次；墙 ↔ 列表时分段和搜索框不淡；任务行里的行内代码没底色。

### 7.8 新功能细节核对

| 细节 | mac | Windows |
|---|---|---|
| WebDAV 一轮间隔 | max(60, 台数 × (3 + 2 × 台数) ÷ 450 × 1800) 秒 | 一样，单测照 mac |
| 列目录最多翻 | 列不全就报「文件太多，服务器没有全部列出来，先不同步」 | 一样，最多 100 页 |
| 裁切最小、比例、取整 | 16 像素；七档；四边各自取整 | 一样，单测照 mac |
| 拖宽范围 | 40 到可用宽，松手才写，一步撤销 | 一样 |
| 段前段后 | 正文行高 × 0.5 / 0.25，代码块再加 3，第一行不给 | 一样，单测照 mac 的公式 |
| 跟随滚动 | 上下留 20，连小标题，离顶不到 40 回到 0 | 一样，单测照 mac 的公式 |
| 提示文案 | 「⌘Z 撤销，或到「归档」里找回」 | 「Ctrl+Z 撤销，或到「归档」里找回」，中英都有 |
| 新键 | 没有 | 一样；`NotesWindowBounds` 只在这台电脑 |
