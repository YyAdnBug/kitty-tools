# Kitty Tools Windows 版：第七十一版方案（PLAN-v62「notes」块：便签和同步）

2026-12-31。PLAN-v62 §2 的 notes 一块：mac 新 45（「平时显示」的值和行为）、76（新建图标），旧 111 / 134 / 135 / 136 / 137，加上便签的动画和交互逐处对。

**状态：在 Mac 上写的，一行没编译、没跑单测、没上机。** 分支 `claude/win-v62-notes-5d98d8`（从 `claude/win-v62` 的 `ba5a83d3` 切），交接 R437–R446，手测 4940–5019。两轮：第一轮逐处对，第二轮照复查报告改（§8）、接别的块留的话。规格 `reference/mac-0.12.1/notes.md`。
`REVIEW.md`、`HANDTEST.md`、`MAC-DIFF.md`、`STATUS.md`、`AGENTS.md`、`changelog.json`、`Directory.Build.props` 没碰，要改的写在 §3–§6。

- 设置同步表：Shared +0、C 组 +0；没有迁移、没加热键号、没加包。新属性一个：`Settings.NotesWindowBounds`（这台电脑自己的，不同步）。
- 新文件：`Notes/NoteWindowFade.cs`（整扇窗口进出场）、`NoteTaskBox.cs`（任务方框，从编辑器里拆出来共用）、`NoteCardText.cs`（卡片上的字）、`NoteImageCropLayer.cs`（原地裁切，换掉对话框 `NoteImageCrop.cs`）、`App/MotionScreenProbe.Notes.cs`；Core `Notes/NoteImageCrop.cs`。
- **同步的合并规则、文件格式、哈希一个字节没动**，`Fixtures/sync-golden.json` 的单测照旧。第二轮改的是「什么时候停、什么时候不删」（§8 第 1–7 条）。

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
| 便签多选时底下那一条换成玻璃，投影另垫一层、挖掉条底下那块 | `dd4e9b07` | 不透明的卡片底 + 发丝线 + 系统阴影 | **不适用**：那是 macOS 26 的玻璃分支，挖掉投影是怕透过玻璃看着发灰、字看不清；这边的底不透明，影子本来就透不上来，浅深两种都清楚。换成亚克力反而要挖影子，`ThemeShadow` 挖不了 | — |
| 便签的动画和交互 | 一直就有 | 见 §7 | **§7 里改了或补上 52 行**，做不到 2 处，近似 6 处 | R440–R445 |

顺带修掉的（对的时候看见的）：
- 便签墙上方向键挑的那张和工具栏管的不是同一条——挑到第三张、点工具栏「删除」删的是第一张。选中合成一份。
- 右键删没选中的那条，右边正看着的也跟着换。
- 焦点在搜索框里搜着、正改着正文，改得不含搜索词了，右边当场换成别的便签。
- Ctrl+W 焦点在列表右栏的正文里时什么都不做。
- 标题段的上下留白按标题自己的字号算，比 mac 大；列表符号、代码块的围栏行颜色和 mac 反着。

## 2. 替用户定的

1. **打开的便签、预览卡、浮动便签整扇淡入淡出**用分层窗口的透明度（同钉图），滑的是窗口本身（最多 48）。药丸和标签列改成透明窗口、只画自己的东西——以前一扇亚克力底板跟着露出来。真机上要是有白边、闪一下，见 R440 的退路。
2. 库编号对不上、同步文件夹被清空了时停下来，不替用户挑：说清楚，要接着用就先停止同步、再选一个新的空文件夹（mac 一样）。以前是直接合进去、或者自己新建一个库。
3. 标签超过 10 张时没有阴影（一张一个 `ThemeShadow`，几十张时扇出那一下会掉帧）；十张以内照 mac。
4. 「归档」「取消归档」「放回」照 mac 只在有东西可撤时出提示，放回、取消归档只给读屏念。以前取消归档也弹一条。
5. 从别的程序拖一段**字**进便签也收（mac 的文本框本来就收）；拖图片落在指针那儿。
6. 裁切框外按住不再「重新拉一个」（mac 没有），改成拖边、拖角、挪。
7. 快速记一条：用户关掉的（Esc、点别处、再按一次快捷键、Ctrl+W）整扇淡掉；记下的、别的面板顶掉的当场没——记下时纸条正从那儿飞出去，两样叠着看是糊的（mac 的 `hidePanel` 和 `dismissPanel` 也是这么分的）。
8. 减弱动态效果时，便签墙重排直接到位（mac 走 0.2 秒）：Windows 上关掉动画的人要的就是不动。
9. 墙 ↔ 列表换的时候，顶上那排分段和搜索框是同一份、当场换位置，不跟着淡：搜索框里可能正打着字，拆成两份会丢光标。

## 3. 交接（Windows 那边先核对、再真机看）

先编过、单测全过。改过或新加的：`SyncServerTests` 5 条、`NoteBookTests`、`NoteMarkdownFilesTests`、`NoteMarkdownTests`（一条随机的）、`NoteRichPasteTests`、`NoteDeckLayoutTests`、`NoteFloatLayoutTests`、`NoteWallTests` 3 条、`NoteCaptureRulesTests` 1 处、`NoteImageCropTests` 4 条（新）、`L10nTests` 白名单一行；第二轮又加 `WebDavTests` 2 条、`SyncRunnerGuardTests` 9 条（新）、`NoteDeckLayoutTests` 1 条、改 1 条，`SyncServerTests` 加一行断言。
最可能编不过的：`NotesWindow.cs`（改了一半）、`NoteWindowFade.cs`（P/Invoke）、`NoteImageCropLayer.cs`、`NoteCardText.cs`（`RichTextBlock` 里嵌 `InlineUIContainer`）、`NoteCaptureWindow.cs`（`PanelEntrance`、`PanelStandIn` 的接法）、`WebDav.cs`（边传边重置计时的那个 `HttpContent`）。
然后跑 `--motion-screen-test=<目录>`、`KITTY_MOTION_ONLY=notes`（屏幕会被占约一分钟，先说一声），15 段对着 §7 看；再跑 `--notes-ui-probe` 出静态图。

- **R437 同步**：`Core/Sync/WebDav.cs`（`NextLink`、`Incomplete`）、`SyncServer.cs`（`UploadAsync`、`Interval`）、`Storage/SyncFolder.cs`。先核对：`SyncServerProbe` 照旧过；日志里一轮的间隔，两台 60 秒、五台约 260 秒；服务器不认 MOVE 时那一行末尾有 `move=refused`。
  第二轮：时限从「整个请求 30 秒」改成「30 秒没有动静」（上传一块、下载一块都算）；`SyncRunner` 认库编号（`SyncDisk`、`Storage/SyncFolder.cs`）；删共用图片前三样没读清楚就一张不删。先跑 `SyncRunnerGuardTests`、`WebDavTests`，再用真的坚果云传一张十几 MB 的图。
- **R438 导入导出**：`Core/Notes/NoteMarkdownFiles.cs`、`NoteBook.Adoption`、`NotesTransfer.cs`。核对：把同一个文件夹导两遍，第二遍说「N 条不比现在的新，没动」。
- **R439 格式和粘贴**：`Core/Notes/NoteMarkdown.cs`（`Rewritten`）、`NoteRichPaste.cs`。核对：随机测试 `RandomFormattingNeverFails` 过；从 Edge 里「复制图像」粘进来是图。
- **R440 屏幕边缘那叠**：`NoteDeck.cs`、`NoteDeckWindows.cs`、`NoteWindowFade.cs`、`NoteMotion.cs`。
  先核对：① 药丸、标签列两扇透明窗口有没有白底、黑底、一道亮边（同 `Notice.cs`、`NoteFly.cs` 的做法，那两处真机没事）；② 打开的便签加 `WS_EX_LAYERED` 之后，圆角、DWM 阴影还在不在，打字、输入法候选窗、滚动对不对；
  ③ 标签的阴影有没有被裁；④ 换一张标签时两扇窗轮着用（`_sheet` / `_spareSheet`），旧的淡掉、新的滑出来同时在，两层影子叠着难不难看，连点几张有没有哪扇留在屏幕上；⑤ 标签列旁边透明的地方点得到下面的程序（`ClipToTabs` 裁窗口），标签探出去、歪着的角有没有被裁掉一点。有问题的退路：`NoteDeckUi.Stage` 换回亚克力是一处；`NoteWindowFade.Conceal` 直接 return 就回到不淡，别的不受影响。
- **R441 浮动便签**：`NoteFloats.cs`（照 mac 重写）、`Core/Notes/NoteFloatLayout.cs`（`Origin`）。核对：旧的 `NotesFloatPlaces` 读得进来；接两块屏、在系统设置里换主显示器，固定着的便签还在原来那块屏的原处。
- **R442 快速记一条**：`NoteCaptureWindow.cs` 选中的圈走 snap、标题框 ↓ 到正文；整扇淡入、「挤压弹开」（`PanelEntrance`），用户关掉的盖替身淡掉（`PanelStandIn`）。
  核对：① 弹开的那半秒里就打字，窗口长高时不跳；② 存下去飞走的那张纸从对的地方出来（起飞前先 `Finish()`）；③ 盖着的替身淡完就没，没留在屏幕上。
- **R443 全部便签窗口**：`NotesWindow.cs`。按键全收到 `OnPreviewKeyDown`（先于输入框）；列表按编号留着行、只换变了的（以前每 250 ms 整列重建）；撤销一栈管删除和归档；记住位置和大小。
  核对：① 搜索框里打中文组字时 Ctrl+字母不误触；② 正文里 Ctrl+P / Ctrl+. / Ctrl+Shift+A 对着这条；③ 300 条便签时打字不卡、列表不跳；④ 拖动排序后顺序对、滚动位置不动；⑤ 右键菜单挂到了 `ListViewItem` 上（`ContainerContentChanging`）：选中一行按 Shift+F10 出菜单，右键行里、行边上都只出一个。
- **R444 便签墙**：卡片拆成三层（holder 管位置和进出、pose 管斜和放大、卡片只留阴影），位移用 `NoteMotion.SlideFrom`（从正画着的地方接着滑）；跟随滚动逐帧采样。
  核对：卡片斜着放大时字糊不糊；`ThemeShadow` 在两层变换里还在不在；拖着一张快速甩、松手，别的卡片不跳；松手那张带着手速落下（`MeasureSpeed`，弹簧的初速度），会不会冲过头太多；编辑卡长到一半按 Esc 从半路缩（`FrameOf` 读的是正画着的那一帧）。
- **R445 正文**：裁切层、拖宽、拖进来、各种光标、图片圆角、「图片找不到了」、段距。核对：① 拖把手时 RichEdit 反复 `InsertImage` 闪不闪、内存回不回落（50 ms 起、按上次花的时间放慢）——闪得明显就把 `MoveImageDrag` 末尾那个 `if` 去掉，图照样跟手，字松手才挪；
  ② 裁切时点标题框 = 取消；③ 从资源管理器拖一张图进来落在指针那儿，拖一个 .zip 什么都不发生；④ 方框上滚轮能滚、右键出五种状态；
  ⑤ 图片上盖的透明板（`ImagePad`）：光标是箭头，点一下还能选中、双击和右键照旧、滚轮能滚——不对就把 `ImagePad` 去掉，回到 I 形；⑥ 图片四角的圆角是盖四个纸色的角（`Corners`），换纸色、选中变底色时角跟着变；⑦ 裁切框里张开 / 握住的手用的是截图块画的那两只（`ShotCursors.Hand`），拿不到时自己退回四向箭头。
- **R446 逐帧自检**：`MotionScreenProbe.Notes.cs`，`MotionScreenProbe.cs` 里只加了调它的四行。

### 3.9 和别的块之间

第一轮交出去的，现在都有着落：

| 给谁 | 什么 | 现在 |
|---|---|---|
| settings | 「不显示药丸」「一直展开」的旧句子没人用了 | 删了（settings 分支 `8cb562c4`） |
| settings | 同步那段说明加「三台起慢一些」 | 加了 |
| input | 底栏换提示模糊替换 | 换成 0.96 缩放 + settle 交叉淡变；模糊没做（PLAN-v74 §1 写了为什么） |
| input | 便签的「⋯」、右键菜单 mac 是自己画的 | 不接：全 App 的菜单跟 Windows 走，用系统的，只换一个反而两样 |
| clip / pin | 「重新开始」时 `shots/` 一起挪进 `damaged-…/` | 做了（`Storage/Recovery.cs`） |

别的块留给便签的，这边都接了：
- input：快速记一条换成 `PanelEntrance.Squeeze()`、露面 `fades: true`、收起 `PanelStandIn.Hide(this, fades: true)`（R442）。那叠、打开的便签、预览卡**不接** `PanelStandIn.Cover`：`NoteWindowFade` 已经整扇边滑边淡了，盖一张截图只能原地淡。
- settings：全部便签窗口在后台时两排分段退成中性灰（`ShowSegmentsActive` → `SettingsUi.SegmentActive`）。
- trans：搜索框的焦点环走 `InputRing`，便签窗口的搜索框本来就用它，不用另改。

照 PLAN-v74 §3.9、PLAN-v73 逐条勾过：

| 哪条 | 接在哪 |
|---|---|
| v74 露面整扇淡入（`WindowReveal.WhenDrawn(…, fades: true)`） | `NoteCaptureWindow.cs`；内容自己没有再压成透明 |
| v74 用户关掉的整扇淡出（`PanelStandIn.Hide(this, fades: true)`） | `NoteCaptureWindow.Hide(clear, fades)`：Esc、点别处、再按一次快捷键给 true；记下以后（纸条要飞走）给 false |
| v74 挤压弹开换 `PanelEntrance.Squeeze()` | `NoteCaptureWindow.cs`；`Notes/` 里没有 `Motion.SqueezeIn` 了 |
| v74 打开的便签、那叠、预览卡 | 不接 `Cover`，用 `NoteWindowFade`（v74 也写了不用接） |
| v74、v73 分段在后台退灰 | `NotesWindow.ShowSegmentsActive`，两排都是 |
| v74 mac 写 `.pointerStyle(.link)` 的文字按钮要手形 | 便签里只有「清除搜索」一处（`NotesWindow.ShowEmpty`）：本来就是 `HyperlinkButton`，查漏这次补上念成「按钮」 |
| v73 「平时显示」写哪两个键 | 设置那边写的还是 `NotesDeckAlwaysFanned`、`NotesDeckHidesPill`，`NoteDeck` 读法没变，不用改 |

**留给主会话的**：
- `Motion.SqueezeIn` 在便签这边没人用了，翻译那边也换了：两个分支都并进来以后可以删。
- `Core/Notes/NotesWindowRules.LandingIndex` 早就没人用（只有单测），可以删。
- 并的时候会撞的文件：`L10nTable.Settings.cs`（这边只删了一句没人用的「这个文件夹不是这一组同步用的」，settings 也动了这个文件，两边都留）。

## 4. 手测（`HANDTEST.md` 新一节「PLAN-v71：便签和同步」）

慢放：手机 240 帧录屏，或跑 R446 看逐帧。★ 是冒烟。

**屏幕边缘那叠**
4940. ★ 鼠标靠到药丸 → 药丸淡掉，标签一张接一张从屏幕边外弹出来（最上面的先到，最后一张略冲过头再回来）。慢放看：药丸两头是圆的，没有一整条底板跟着出来，标签有阴影。
4941. 鼠标挪开 → 标签一起滑回去、淡掉，药丸淡回来。
4942. ★ 停在一张标签上 → 它往外探一点，旁边滑出一张小纸；挪到下一张，小纸滑过去、字换掉，不闪。
4943. ★ 点一张标签 → 便签从边上滑出一小段、从略小长到原大、淡进来；那张标签立正、往外探。按 Esc → 淡掉。
4944. ★ 打开着再点另一张标签 → 旧的整张淡掉、新的整张从边上滑出来，光标在新的那条里。很快地连点四五张 → 最后只剩一张、是最后点的那条，屏幕上没有留下来的。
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
4956. 标签列出来以后，点标签旁边（靠屏幕中间那一侧）紧挨着的桌面图标、别的窗口的按钮 → 点得到；歪着的、探出去的标签角没被裁掉。
4957. ★ Alt+N → 整扇淡进来；设置里开「挤压弹开」再按 → 整扇从小弹到大，弹的时候就打字，窗口长高不跳。Esc、点别处、再按一次 Alt+N → 整扇淡掉，屏幕上不留影子；写一句按 Ctrl+Enter → 当场没，纸条从它那儿飞到边上。
4958. 鼠标停开的便签（没点进去过）：在别的程序里点右键 → 便签收起；从资源管理器按住左键拖一张图过来 → 不收，图落进正文。
4959. 拖一张标签、没换格子就松手 → 滑回去和别的让位一样快。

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
4978. ★ 打开窗口就是便签墙时什么都不点，直接按方向键、Enter、Delete → 管用；从列表切到墙也是。
4979. 点一张，刚长到一半按 Esc → 从半路缩回去，不先跳到中央；缩到一半再点它 → 从半路接着长。抓住一张甩着松手 → 带着劲落下，慢放手 → 稳稳落下。

**正文**
4980. ★ 右键图片 ›「裁切…」→ 正文那块变深、整张图放下；拖边、拖角、框里挪；比例选 1:1 → 框变成正方形；Enter → 换成裁好的，Ctrl+Z 换回来。
4981. 裁切时按方向键、Shift+方向键 → 框挪 1 / 10；Esc → 取消；点标题框 → 也是取消；滚轮 → 后面不滚。
4982. ★ 拖图片右下角的把手 → 图跟着手变大小，下面的字跟着挪；按着时 Esc → 回到原来；松手后 Ctrl+Z 一步回去。慢放看：图不闪白。
4983. 鼠标停在任务方框上是手形；按着 Ctrl 停在链接上也是手形，点了打开；在方框上滚轮，正文照滚。
4984. 从资源管理器、从 Edge 里各拖一张图到正文中间 → 落在指针那一行下面，自己占一行。
4985. 标题上下的留白、引用块两头的留白和 mac 并排看一样；第一行就是标题时上面不多空。
4986. 最近删除里的便签点方框 → 不动。
4987. ★ 鼠标停在正文的图片上是箭头，点一下选中（四周一圈、右下角把手），右键、滚轮照旧；图片四角是圆的。选中一段里有两张图 → 两张都没有圈。
4988. 裁切框里是张开的手，按住是握着的手，松开又张开；八个把手还是双箭头。真机上是四向箭头也算过（拿不到那两只手时的退路）。
4989. 关掉 Kitty，把便签图片文件夹里的一张改个名再打开 → 正文里那张是虚线框「图片找不到了」；改回来重开 → 图回来，正文一个字没变。
5000. ★ 点「插入图片…」，选图的窗口开着时去点另一条便签，再选图 → 哪一条都没多出图。粘一张大图后马上挪光标 → 图在按下粘贴时的那个地方。
5001. 中文输入法打着拼音没选字时：点一个任务方框、粘一张图 → 拼音不断，选完字方框才变、图才进来。
5002. 图片下面有任务、行内代码、引用时拖图片把手 → 方框、代码底、引用竖线跟着字走，不留在原处。
5003. 查找条开着，点一下标题再按 Esc → 只关查找条；再按 Esc → 收起便签。
5004. 全部便签窗口切到后台 → 两排分段和选中的底变灰，回到前台变回强调色。
5005. 开着编辑卡时换到「归档」→ 墙先换，那张在中央淡掉。关掉系统的「透明效果」再打开一张 → 后面比平时更暗。
5006. 列表里右键一行最靠边的空处 → 出菜单；选中一行按 Shift+F10 → 也出，只出一个。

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

查漏补的（§9）：
5014. ★ 快速记一条：正文里按 Ctrl+Enter → 换一行、光标到下一行，没有记下；选中几个字再按 → 换掉那几个字。Shift+Enter 一样是换行，Enter 才记下。
5015. ★ 新建一条便签 → 正文有「写点什么…」，标题是「标题」；八种纸色、浅色深色各看一眼都看得清；打第一个字时字不往上下跳；打拼音时占位不和拼音叠着。
5016. 同步的便签里图还没传到（或者把 `notes-images/` 里那张挪走再打开）→ 虚线框「图片找不到了」，讲述人念「图片找不到了」；挪回来、或者同步传到 → 换成图。
5017. 便签一条都没有时按叫出那叠的快捷键 → 「还没有便签 · 记下第一条，屏幕边缘就会出现」，带「新建便签」。
5018. 用专门的测试数据目录：① 把便签库的 `user_version` 改大，启动 → 提示「便签这次用不了 · 数据是更新版本写的，更新后照常可用」，只说一次，别的功能照常；② 把便签库写坏，启动 → 弹框写着数据目录在哪，「打开文件夹」点了打开它、弹框还在；一打开直接按 Enter 走的是第一颗按钮，不是「打开文件夹」。
5019. 讲述人走一遍：屏幕边缘药丸「便签，N 条」、展开后那一列同样；打开一条「便签「标题」」、正文「正文」；快速记一条右上那排「记到哪」；全部便签列表用方向键走 → 每行念标题、已固定、纸色、几项、时间，再念预览。

下面几条用**专门建的测试文件夹、测试账号**，别拿正在用的那份试：
5007. ★ 连 WebDAV，把上传限到 100 KB/s 左右，粘一张十几 MB 的图 → 传得完（两分多钟，中间不报错）；传到一半拔网线 → 半分钟左右报出错，插回来自己接上。
5008. ★ 同步开着，把同步文件夹里的东西全挪走（留一个空文件夹）→ 设置里橙字说同步记录被换掉或删了，空文件夹里没冒出新东西，本机便签一条没少；东西挪回来 → 接着同步。
5009. 把里面的 `kitty-notes-sync.json` 换成另一组同步的那份 → 同样停住，本机的设置、便签都没变。先停止同步再选另一个空文件夹 → 正常开始。
5010. 整个同步文件夹删掉 → 停下来说文件夹不在了，不自己建回来。
5011. 从开同步之前的每日备份恢复 → 恢复后两台各改一条，两边的字都在。
5012. 两条便签用同一张图，删掉其中一条、清空最近删除 → 过一天，另一台上另一条的图还在。
5013. 正在同步时点「停止同步」、马上换一个文件夹 → 旧文件夹里不再多东西，新的马上开始合。

## 5. 更新日志建议

| type | scope | 中文 | English |
|---|---|---|---|
| ui | 便签 | 屏幕边缘那叠、浮动便签、便签墙、快速记一条的动画全部重做：标签一张张弹出来，便签带着阴影滑出、淡入，墙上的卡片挪位置时滑过去，不再一下跳到 | Rebuilt the animations for edge notes, floating notes, the note wall and Quick Note: tabs spring out one by one, notes slide and fade in with their shadow, and cards glide to their new spots |
| ui | 便签 | 便签墙的卡片上，任务方框、粗体、代码、链接和文字颜色都显示成编辑时的样子 | Cards on the note wall now show checkboxes, bold, code, links and text colors just like the editor |
| feat | 便签 | 图片直接在便签里裁切，能选比例、用方向键微调；拖右下角时图片实时变大小 | Crop images right in the note with preset ratios and arrow-key nudging; images resize live as you drag the corner |
| feat | 便签 | 图片和文字能从别的程序直接拖进便签 | Drag images and text from other apps straight into a note |
| feat | 便签 | 归档也能用 Ctrl+Z 撤回；全部便签窗口里固定、归档、换颜色等快捷键在哪都能用，悬停提示里写着键位 | Ctrl+Z also undoes archiving. Shortcuts for pin, archive, color and more work anywhere in All Notes and appear in tooltips |
| fix | 便签 | 从别处打开一条便签时，列表会滚到它；打字时列表不再跳回顶上；窗口记住位置和大小 | Opening a note from elsewhere scrolls the list to it, the list no longer jumps to the top while you type, and the window remembers its size and position |
| fix | 便签 | 便签墙上用方向键挑中一张后，工具栏的按钮不再作用到别的便签上 | Toolbar buttons now act on the note you picked with the arrow keys on the note wall |
| fix | 便签 | 选图片时换到另一条便签，图不会再插进别的便签；打着拼音时粘图、点方框不再打断 | Picking an image no longer drops it into another note if you switch meanwhile, and pasting images or ticking boxes no longer interrupts IME input |
| fix | 便签 | 便签墙一打开方向键就能用；标签旁边空着的地方点得到下面的窗口 | Arrow keys work as soon as the note wall opens, and you can click windows beside the edge tabs |
| fix | 便签 | 换了主显示器，固定着的浮动便签还在原来的位置 | Pinned floating notes stay put when you change the main display |
| fix | 便签 | 在叠着的格式里清除、加粗、斜体不再留下多余的星号；粘贴网页列表编号正确，网页图片粘进来是图片 | Clearing or toggling nested formatting no longer leaves stray asterisks. Pasted web lists keep their numbers, and copied web images paste as images |
| fix | 便签 | 导入时说清哪些没动、为什么；路径带空格或标题的图片也能带进来 | Import now explains which notes were left alone and why, and finds images whose links contain spaces or titles |
| fix | 便签 | 图片文件找不到时显示「图片找不到了」，不再什么都没有；空白便签里有「写点什么…」，深色纸上也看得清 | Missing images now show an “Image not found” box instead of nothing, and empty notes show a “Write something…” hint that’s readable on dark paper |
| fix | 便签 | 便签数据打不开、或者是更新版本写的时候说清楚：文件在哪、为什么，能一键打开文件夹 | When note data can’t be opened or was written by a newer version, Kitty Tools now says why and where the files are, with a button to open the folder |
| fix | 同步 | 网慢时大图也能传完，不再每 30 秒断一次重来 | Large images finish uploading on slow connections instead of restarting every 30 seconds |
| fix | 同步 | 同步文件夹被清空、换成别的记录时先停下来说清楚，不会自己合进去，也不会误删别的电脑还在用的图片 | Sync now stops and explains when its folder is emptied or replaced, instead of merging into it, and never removes images other computers still use |
| fix | 同步 | WebDAV 文件多于 750 个、经过反向代理时也能同步；电脑多时自动放慢，不再被服务器限流 | WebDAV sync handles folders with more than 750 files and servers behind a reverse proxy, and slows down with more computers to stay under rate limits |

## 6. `MAC-DIFF.md`

**删掉**（「便签的长期例外」那一段）：
- 「行内图片：拖把手改宽是松手才换…裁切是一个对话框…」整条。
- 「屏幕边缘那叠：透明窗口在用户机器上是白的…」到「出现、消失不淡入淡出」：药丸、标签列是透明窗口了。留下：四扇小窗、感应范围是另一扇看不见的、贴在工作区边上、打开的便签拿前台、全屏的认法、Alt 拖药丸。
- 「那叠的动效（R108）」整条，除了最后一句「关了动画效果时直接出现 / 消失」。
- 「便签墙：…走 XAML 的隐式过渡…」那句；「有便签 ↔ 空状态只淡入新的、不交叉」；「快速记一条飞进那叠：…药丸窗口本身不鼓」。
- 279 行「整张不淡入淡出」：那叠、预览卡、浮动便签、快速记一条都整扇淡了。
- 「在设置里换了强调色，便签窗口的分段到点回这扇窗时才变」留着。

**加上**：
- 标签超过 10 张时没有阴影。
- 墙上卡片抬起来时阴影变深用系统的缓动（位置、放大、转正是 mac 那条弹簧）；任务行里的行内代码没有底色。
- 墙 ↔ 列表换的时候，分段和搜索框当场换位置、不淡。
- 拖把手时下面的字每 50 ms 起跟一次（mac 每一帧）。
- 减弱动态效果时便签墙重排直接到位（mac 走 0.2 秒）。
- 便签多选时底下那一条是不透明的卡片（mac 在 macOS 26 上是玻璃）。
- 恢复便签的弹框多一个「打开文件夹」（mac 只写路径）。
- 全部便签窗口没有全屏（mac ⌃⌘F）：用最大化。

## 7. 动画和交互对照表

`Notes/` 省掉；行号是 `41cd47d1` 的。「改了」= 这一块改的，括号里写第二轮的是照复查改的。197 行全在里面。

### 7.1 快速记一条

| mac | 是什么 | Windows 现在 | 结论 | 在哪 |
|---|---|---|---|---|
| NoteCaptureView.swift:72、129 | Esc 取消、Ctrl+Enter / Enter 记下、焦点 | 一样；标题框 ↓ 到正文以前没有 | 改了 | `NoteCaptureWindow.cs` |
| NoteCaptureView.swift:104、109 | 选中的目的地一圈强调色，snap 淡进淡出 | 以前 0.17 s 的系统过渡 | 改了 | `NoteMotion.FadeAlong` |
| NoteCaptureView.swift:177、198 | 底栏换提示：模糊替换，settle | 以前只淡入 | 近似：input 换成 0.96 缩放 + settle 交叉淡变，没有模糊 | `PanelFooter` |
| （OverlayPanel show / dismissPanel / hidePanel） | 露面整扇淡入、「挤压弹开」；用户关掉整扇淡出，记下的当场没 | 以前底板先出来、里面再弹，关掉一下没 | 改了（第二轮） | `NoteCaptureWindow.cs` |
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
| NoteDeckView.swift:282、286 | 标签一张张从边外弹出来（pop，每张晚 45 ms）；收回一起滑、淡 0.10 | 以前整条亚克力底先露出来，淡入是另一条固定的缓动 | 改了（透明窗口；第二轮：淡入和位移走同一条弹簧） | `NoteDeckWindows.cs` |
| NoteDeckView.swift:176、177 | 拖动排序时别的让位，glide；被拖的跟手；没换格子松手滑回去，glide | 让位、跟手一样；没换格子滑回去以前是 settle | 改了（第二轮） | `Settle` |
| （点击区只有标签） | 标签旁边透明的地方点得到下面的程序 | 以前整条都挡着 | 改了（第二轮） | `ClipToTabs` |
| NoteDeckView.swift:190 | 增删、换顺序：settle | 剩下的滑一样；以前新来的、走掉的不淡 | 改了 | `FadeAlong` |
| NoteDeckView.swift:372、390 | 打开的立正、探出 8；停着探出 4，glide | 一样；标签阴影以前没有 | 改了（10 张以内） | `Caster` |
| NoteDeckView.swift:44、46、73 | 预览卡：偏 8 + 淡入，snap；收反过来 | 以前先出纸、里面再滑 | 改了（整扇） | `NoteWindowFade` |
| NoteDeckView.swift:59、64、72 | 打开的便签：偏 24、0.97、淡入（glide），关掉淡 0.10 | 以前先出纸、关掉一下没 | 改了（整扇）；第二轮：换一张时旧的整张淡掉、新的整张出来 | `NoteWindowFade` |
| NoteDeckView.swift:74；NoteFloatPanel.swift:83；NotesWindowView.swift:87 | 减弱动态效果时符号不跳 | `Motion.SwapGlyph` 减弱时直接换 | 一样 | — |
| NoteDeckView.swift:377 | 按着标签拖、点一下打开 | 一样 | 一样 | — |
| NoteDeckView.swift:401、403；NotesWallView.swift:389、391 | 读屏的默认动作、「更多动作」 | 标签、卡片读得到、Enter 打开；更多动作是 Shift+F10 出右键菜单 | 换成 Windows 的做法 | — |
| NoteDeck.swift:245、488 | 叫出来时的键盘；点别处收起 | 以前 ↑↓ 到头停住、不出预览，没有 Ctrl+W、Ctrl+,；从别处拖东西过来会收；没拿键盘时右键点别处不收 | 改了 | `NoteDeck.ColumnKey`、`Watch` |
| NoteDeckLayout.swift:138；NoteDeckOptions.swift:35；NoteDeckState.swift:37 | 枚举 | — | 略 | — |

### 7.3 打开的便签、浮动便签

| mac | 是什么 | Windows 现在 | 结论 | 在哪 |
|---|---|---|---|---|
| NoteSheet.swift:66、87；NoteSheetModel.swift:40 | 按着那张标签 / 头部拖出去，点标签关掉，读屏 | 一样；标签以前读屏进不去 | 改了 | `NoteSheetTab` |
| NoteSheet.swift:110、115、116、179 | 「⋯」菜单：snap 淡入、点外面关、悬停、点选 | 系统的 `MenuFlyout` | 不改：全 App 的菜单跟 Windows 走（§3.9） | — |
| NoteSheet.swift:193 | 标题框 Esc | ↓ 到正文以前没有；查找条开着时以前直接收起便签 | 改了 | `NoteSheetView.cs` |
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
| NotesWindowView.swift:550 | 标题框 Esc 收编辑卡 | 一样；查找条开着时先关它 | 改了（第二轮） | `NoteSheetView.cs` |
| （系统分段控件） | 窗口在后台时分段退成灰 | 以前还是强调色 | 改了（第二轮） | `ShowSegmentsActive` |
| （List 的 contextMenu） | 整行都能右键 | 以前行边上的空处点不出、键盘叫不出 | 改了（第二轮） | `ContainerContentChanging` |

### 7.5 便签墙

| mac | 是什么 | Windows 现在 | 结论 | 在哪 |
|---|---|---|---|---|
| NotesWallView.swift:249、250 | 重排 settle、拖动让位 glide；进来的、走掉的淡 | 以前都是 glide，固定一张时它直接跳过去，进出不淡 | 改了 | `ArrangeWall`、`Put`、`FadeInto` |
| NotesWallView.swift:432 | 拖着的 1:1 跟手（track） | 一样 | 一样 | `OnCardMoved` |
| NotesWallView.swift:431、461 | 松手落下 glide，接着手的速度 | 以前半路松手会跳、不带速度 | 改了（速度是第二轮） | `SlideFrom`、`MeasureSpeed` |
| NotesWallView.swift:374 | 按手速歪、停手摆正，swing | 真弹簧、带速度 | 一样 | `NoteMotion.Swing` |
| NotesWallView.swift:673 | 悬停 / 拖着立正、1.02、抬 2、阴影，glide | 以前是系统缓动 | 改了（阴影深浅近似） | `Pose` |
| NotesWallView.swift:674 | 选中底和立正，snap | 以前底一下有、立正是系统缓动 | 改了 | `Select` |
| NotesWallView.swift:191、289 | 方向键 snap、连发直接到、点开 glide；跟随滚动只滚到看得见 | 以前滚到正中、系统动画 | 改了 | `RevealWall` |
| NotesWallView.swift:302 | Enter / 空格打开，多选时不开 | 以前多选时也开 | 改了 | `OnWallKeyDown` |
| NotesWallView.swift:246、409 | 一打开、点空处墙拿焦点；按下就跟、挪过 4 才算拖 | 以前打开后要先点一下 | 改了（第二轮） | `FocusWall` |
| NotesWallView.swift:125、152、154、155 | 暗：开 glide、收 settle；减弱时 0.2 淡；关了透明效果深一档 | 以前是缓动、减弱时一下有、不变深 | 改了 | `ExpandCard`、`CollapseCard` |
| NotesWallView.swift:143、147、148 | 编辑区晚 0.08 淡入 0.12，淡出 0.10 | 一样 | 一样 | — |
| NotesWallView.swift:97、585 | 纸长到中央（glide）、缩回去（settle） | 长一样；以前缩到 0.24 s 就拆，尾巴被切掉；长到一半收回会先跳到中央 | 改了 | `Seconds`、`FrameOf` |
| NotesWallView.swift:496、497 | 放大的那张自己淡掉 / 淡回来 | 以前是缓动 | 改了 | `HideOpenedCard` |
| NotesWallView.swift:119、121 | 点暗处收回，双击第二下不算 | 以前右键也收 | 改了（第二轮） | `_dim` |
| NotesWallView.swift:862 | 编辑卡里 Esc 收回 | 一样 | 一样 | — |

### 7.6 正文、图片、裁切

| mac | 是什么 | Windows 现在 | 结论 | 在哪 |
|---|---|---|---|---|
| NoteTaskPop.swift:73、74、81、85 | 点方框弹 0.85 → 1（pop），对勾画 0.2 s | 一样 | 一样 | `NoteEditor.TaskPop.cs` |
| NoteTextView.swift:1184、1186 | 正文里 Esc | 一样 | 一样 | — |
| NoteTextView.swift:1508、1523、1531、1533、1536、1541 | 点方框、Ctrl 点链接、拖把手 | 拖把手以前只画框、松手才换 | 改了（实时） | `MoveImageDrag` |
| NoteTextView+Images.swift:180 | 拖着时 Esc 取消 | 以前没有 | 改了 | `CancelImageDrag` |
| NoteTextView.swift:1553、1573、1575、1592、1598 | 光标：把手双箭头、方框和链接是手 | 方框、链接以前是 I 形 | 改了 | `Pad`、`ShowLinkPad` |
| NoteTextView.swift:1589、1594 | 光标：图片上是箭头 | 以前是 I 形 | 改了（第二轮；要上机看点击穿不穿得过去） | `ImagePad` |
| NoteImageAttachment.swift:25、270 | 图片圆角 6；文件找不到画虚线框「图片找不到了」 | 以前是方角；找不到的什么都不画 | 改了（第二轮） | `Corners`、`MissingView` |
| （选中的一圈） | 贴着图外 1.5、圆角跟着图，正好选中一张才有 | 以前离得远、几张都描 | 改了（第二轮） | `RingReach` |
| NoteTextView+Images.swift:485 | 插图落在按下粘贴那一刻的选区；组字时欠着；换了一条不插 | 以前落在存完那一刻的光标处，换了一条插进别的便签，组字会被打断 | 改了（第二轮） | `InsertImages`、`WhenComposed` |
| NoteTextView.swift:1628、1649 | 右键菜单按鼠标 / 键盘叫的认位置 | 一样 | 一样 | — |
| NoteTextView.swift:1895、1903、1913 | 纯文本粘贴的键 | 一样（Ctrl+Alt+Shift+V） | 一样 | — |
| NoteImageCrop.swift:246、256、274 | 拖边、拖角、框里挪 | 以前是对话框、只有四角 | 改了（原地） | `NoteImageCropLayer.cs` |
| NoteImageCrop.swift:293 | 八个方向的光标 | 以前没有 | 改了 | `ShowCursor` |
| NoteImageCrop.swift:252 | 框里是张开 / 握住的手 | 以前是四向箭头 | 改了（第二轮；要上机看，退路是四向箭头） | `ShotCursors.Hand` |
| NoteImageCrop.swift:306、315、319 | Enter、Esc、方向键（Shift 10） | 以前只有 Enter、Esc | 改了 | `OnKeyDown` |
| NoteImageCrop.swift:365 | 滚轮吞掉 | 对话框本来就不滚后面 | 改了 | — |
| （draggingEntered） | 图片从别的 App 拖进来 | 以前不收 | 改了 | `OnDrop` |

### 7.7 同步

| mac | 是什么 | Windows 现在 | 结论 |
|---|---|---|---|
| NoteSyncServer.swift:287、350 | 请求种类的枚举 | — | 略 |

**做不到（2）**：打开的便签不激活 App（系统没有「当键盘焦点又不激活」）；底栏提示的模糊（XAML 没有这种过渡，缩放和交叉淡变有了）。
**近似（6）**：底栏提示少了模糊；标签超过 10 张没阴影；卡片阴影深浅的缓动；拖把手时字每 50 ms 跟一次；墙 ↔ 列表时分段和搜索框不淡；任务行里的行内代码没底色。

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

## 8. 复查

报告 `v62-review-notes.md`（另一个会话只读代码写的）：必修 3、该修 19、可不修 14。**必修、该修 22 条全改了**，没有判错的；可不修改了 9 条，5 条不改。没编译、没上机。

| # | 说的是什么 | 怎么改的 |
|---|---|---|
| 1 必修 | 连 WebDAV 一个请求总共只给 30 秒，大图永远传不完 | `WebDav.cs`：30 秒没有动静才断，上传一块、下载一块都重新计时；截图上传的时限没动。单测 2 条 |
| 2 必修 | 库标记换了、文件夹被清空，自己接着写 | `SyncRunner`：记着的库编号和标记对不上就停，一个字不写、说清楚；停止同步、换文件夹、连别的服务器时忘掉旧编号 |
| 3 必修 | 删共用图片前没读清楚也照删 | 电脑列不出来、谁的 `device.json` 读不出来、有文件 2 秒内刚改过：这一轮一张都不删、账也不动 |
| 4 | 恢复很早的备份后不换电脑编号 | 恢复的库没有同步的记录、文件夹里却有自己这台的，也算被退回去了 |
| 5 | 文件夹没了会替用户建回来 | 写之前再认一次文件夹在不在 |
| 6 | 一类没写成，后面的都不写 | 各写各的，没写成的那一类下一轮再来 |
| 7 | 别的电脑那份读不出来，这一类照合 | 这一类这一轮不合；设置和快捷键两类不进刹车（mac 也不进：删一项只是改回默认） |
| 8 | 标签列旁边透明的一条挡住下面的窗口 | `ClipToTabs` 按标签裁窗口，单测 1 条 |
| 9 | 换一张标签时旧的没淡、新的不是整张出来 | 两扇窗轮着用 |
| 10 | 标签的淡入曲线不对 | 和位移同一条弹簧，中途重排接着走 |
| 11 | 便签墙打开后方向键不管用 | `FocusWall`：打开、换到墙时墙拿焦点 |
| 12 | 编辑卡长到一半收回会跳 | 从正画着的那一帧缩；缩到一半再点开也从半路长 |
| 13 | 关了透明效果时暗没变深 | `SolidDim` |
| 14 | 松手没接上手的速度 | `MeasureSpeed` → 弹簧的初速度 |
| 15 | 查找条开着、标题里按 Esc 不关它 | 先关查找条 |
| 16 | 选图时换了一条，图插进另一条 | 插之前核对还是不是那一条；粘贴、拖进来两条路一起改了 |
| 17 | 拖把手时方框、代码底、引用线不跟着走 | 拖的时候一起重排 |
| 18、19 | 组字没确认时翻方框、插图、换裁好的图 | 都欠着，选完字再做 |
| 20 | 图片上的箭头光标「做不到」站不住 | 对，改了：盖一块透明板，点击转给正文 |
| 21 | 裁切框的手形「做不到」站不住 | 对，改了：用截图块画的那两只 |
| 22 | 图片圆角「做不到」站不住 | 对，改了：四角盖纸色 |

可不修的：
- **改了**：服务器不认 MOVE 写进日志；没拿键盘的便签右键、中键点别处也收；「+」的字号跟大小档；换视图时先换墙再收编辑卡；右键点暗处不收；很快地来回切墙 / 列表；列表整行都能右键（键盘也叫得出来了）；几张图一起选中时不描边；粘图落在按下粘贴时的地方。
- **不改**：
  - `RemoveMirrors` 删 `sync-server/` 下全部：那是自己的目录，里面没有别的东西。
  - 服务器上小文件的读取上限 1 MB（mac 64 KB）：放宽不会少读，标记和 `device.json` 都远不到。
  - 标签超过 10 张时没有阴影：几十个 `ThemeShadow` 会让扇出掉帧（§2 第 3 条）。
  - 减弱动态效果时墙重排直接到位（§2 第 8 条）。
  - 换便签时不主动关取色面板：Windows 的是浮层，开着时键盘和鼠标都在它那里，点别处它先自己收，走不到「面板开着、便签换了」；颜色写给打开它时的那一条，不会改错。这一条是照浮层的规矩推的，没上机看。

报告没提、回头再对时自己发现的（一起改了）：
- 图片选中的那一圈画得太靠外、圆角太小——第一轮把 mac 的 1.5 当成了到线内沿的距离，其实是到线中心。
- 文件找不到的图什么都不画；mac 是虚线框「图片找不到了」。
- 拖标签没换格子松手，滑回去走的是 settle，mac 是 glide。
- §7 有三行当时写了「一样」其实不一样：标签的出场曲线、拖卡片松手、没换格子滑回去。照这三行把别的「一样」又对了一遍 mac 原文，没有再发现错的。

## 9. 查漏

主会话的两份查漏报告（`v62-audit/gap-4.md`、`gap-5.md`）里归便签的，加上单独说的一行。没编译、没上机。

| 哪条 | 结果 |
|---|---|
| 单独说的那一行 = gap-5 第 16 条 一条便签都没有时叫出那叠，小字是空的 | 补了（`NoteDeck.cs`），英文 mac 表里就有 |
| gap-4 第 17 条 正文的菜单键 | 代码不用改：菜单键 / Shift+F10 是系统自带的，能出右键菜单。速查表要不要写一句归 settings |
| gap-4 第 18 条 Ctrl+Enter 换行 | 改了（`NoteCaptureWindow.OnBodyKeyDown`）：自己插一个换行 |
| gap-5 第 6 条 提示里露出异常类名 | 便签的六处都改了（`NotesTransfer.Why`）：磁盘空间不够了 / 没有权限 / 正被别的程序占着 / 文件不在了，认不出的写「原因不明」，类名和代码进日志。分类用现成的 `Core/UpdateFailure.Classify`。别的块要是也各写了一个，主会话并的时候可以收成一份 |
| gap-5 第 7 条 图片文件不见了什么都不画 | 报告看的是 `5dcc31f4`，框在后一个提交 `ca3d1760` 就画了（虚线框、图标、「图片找不到了」，图到了换回来，令牌不动）。这次补替代文字：以前念的是「图片」 |
| gap-5 第 8 条 正文的占位和读屏名 | 改了：「写点什么…」、读屏名「正文」；正文、标题两个框的占位都换成这张纸的墨 35%（以前是系统的灰，深色纸上看不清）。标题空着时以前拿正文第一行当占位，mac 一直是「标题」，一起改了 |
| gap-5 第 11 条 数据是更新版本写的 | 改了（`NotesHost.Start`）：启动时说一次。以前一声不吭，便签全没了像是丢了 |
| gap-5 第 15 条 读屏名 | 打开的便签「便签「标题」」、药丸和展开的那一列「便签，N 条」（靠过来展开、按住 Alt 拖那句挪到帮助文字）、快速记一条「记到哪」都补了。全部便签的行：名字和预览早就写了，但写在里面那层，键盘停的是外面系统那层，所以念不到——两层都写上 |
| gap-5 第 17 条 恢复便签的弹框 | 写出数据目录在哪，多一个「打开文件夹」（mac 没有，Windows 的数据目录在 AppData 里不好找）；「便签还是打不开」从会自己收走的提示改成弹框，写目录和原因。顺带把「到 设置 › 通用 点…」改成现在的位置「设置 › 通用 › 备份与导出导入」。单测 1 条 |

没动的：`SyncFolder.cs` 停下那句、`WebDav.cs`「让改用别的地址」两句（都归 settings）。
