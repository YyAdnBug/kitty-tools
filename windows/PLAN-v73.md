# Kitty Tools Windows 版：第七十三版方案（PLAN-v62「settings」块：设置窗、欢迎引导、快捷键速查表、日志窗口、更新）

2026-12-31。总方案 `PLAN-v62.md`；规格 `reference/mac-0.12.1/settings.md`；清单 `reference/mac-0.12.1/points/settings.txt`（176 行，全部在 §7）。
**状态：在 Mac 上写的，一行没编译、没跑单测、没上机。** 分支 `claude/win-v62-settings-052051`，交接 R457–R466，手测 5100–5152（到 5179 空着）。
**这是第一段**：各功能块写好的新设置行（`SettingsWindow.New<块>.cs`）还没摆，等主会话把它们并进 `claude/win-v62` 再摆，摆完补 §7.4 和 R 号里的一句。

- 路径相对 `windows/`；没写目录的 `.cs` 在 `KittyTools/Settings/`，`Core/` 指 `KittyTools.Core/`。对照的 mac 是 `41cd47d1`，没写目录的 `.swift` 在 `macos/KittyTools/Settings/`。
- **设置同步表：Shared +0、C 组 +0**，没有要迁移的（`Settings.Version`、`Schema.Steps` 没动）。`NativeMethods.txt` 没加（两个键盘布局的函数用 `LibraryImport` 写在 `KeyNames.cs`）。
- 英文表：`L10nTable.Settings.cs` 换了一批，`L10nTable.Kept.cs` 删了自己换掉说法的 27 句。`--leaks` 没有输出。
- 新文件：`Core/SettingsPaths.cs`、`Core/UpdateRelaunch.cs`、`SettingsUi.Paths.cs`、`KeyNames.cs`、`Thumbnails.Choices.cs`、`KittyTools/Shell/Motion.Settings.cs`、`KittyTools.Tests/SettingsPathsTests.cs`、`UpdateRelaunchTests.cs`。
- 自己这一块以外只动了：`Core/HotKeyRules.cs`、`HotKeyConflicts.cs`、`ShotKeys.cs`（旧 140、旧 52 派给了这一块）和它们的单测，`KittyTools.Tests/L10nTests.cs`（登记一行）、`App/SettingsProbe.cs`、`App/MotionScreenProbe.Settings.cs`。

## 1. 逐条对照

| 条目 | mac | Windows 原来 | 怎么做 | R |
|---|---|---|---|---|
| 新 52 说明里写到的地方有按钮直达 | `d6f136a3` | 只有字 | **照做**；系统的换成 `ms-settings:` 地址 | R457 |
| 同步里关着的功能旁边直接打开 | `d6f136a3` | 一句长说明 | **照做** | R457 |
| 新 51 用图代替说明文字 | `d6f136a3` | 六行是开关 / 下拉，图下面还有说明 | **照做**：六行换成缩略图，图说清了的说明去掉；「屏幕边上的滚轮」在画出来的屏幕四边选 | R458 |
| 新 47 少几行 | `3f5dfef9` | 都在 | **照做**：四行退役（改过的人照旧看得到、改得了），便签两个开关合成「平时显示」 | R459 |
| 设置里的动画 | 各文件 | 有的收起没动画、有的多了动画 | **逐条对齐**（§7） | R460 R461 |
| 旧 52「改给这个」 | `HotKeyRecorder.swift` | 只说和谁重复 | **照做**：全局动作、启动器命令、截图时的键三处 | R462 |
| 旧 140 键名 | `KeyCodes` | `VK1D` 这种；别的布局上标点写错 | **换成 Windows 的做法**：虚拟键码本来跟着布局走，补的是没名字的几颗和标点上印的字 | R463 |
| 旧 141 换一段时颜色马上跟上 | `b9c699fa` | 选中的颜色等整页重建完才动 | **照做**：先画选中的那段，16 ms 后换内容 | R464 |
| 新 80 侧栏选中块四角 | `SettingsWindow.swift` | 侧栏整个是自绘的，四角本来就圆 | 已有，核过 | — |
| 新 97 更新完自己打开 | `c7352cc5` | 起不来就停在旧版本上 | **照做**：隔半秒再试、最多 20 次，结果记日志 | R465 |
| 速查表 | `ShortcutsSheet.swift` | 右边是一整列平铺；缺新键 | **照做**：一组一张卡，补新键，搜索时的键盘照 mac | R466 |
| 搜索词 | `SettingsIndex.swift` | 缺一些 | 逐行比过，Windows 有的功能都补上 | — |
| 恢复默认排列、从系统启动台导入不再先问 | `3f5dfef9` | — | **不适用**（菜单栏收纳、启动台） | — |

顺着 mac 源码逐处对的时候改掉的（不在日志里）：

- **分段按钮在后台退成灰**：`MAC-DIFF.md` 原来写「WinUI 的按钮不分窗口在不在前台」，设置窗自己知道在不在前台，这条理由站不住，做了。R464。
- **关于页「已装好 / 现在重新打开」**：原来说 Windows 没有这一态；更新装好但没能自己重开时就是这一态，做了。R465。
- 两处悬停提示：「不再另存」「恢复默认」（保存到）。
- 快闪和描圈的大小、搜到一行滚到正中、探头猫在后台回正、关于页大图标倾斜接弹簧、欢迎引导的图标也能点能倾斜。R460 R461。

**不跟**：`TrackpadGesturesTab`、`MenuBarTidy*`、`Launchpad*`、`KeyRemappingTab`、`TranscribeTab`、`DockPreviewTab`（除窗口切换器那一页）整页——Windows 没有这些功能（总方案 §1）；授权行里辅助功能、屏幕录制、剪贴板访问；`PlaceMap` 的四个屏幕角（启动台、触控板手势用）。

## 2. 替用户定的

1. **Windows 的说明里「设置 › 隐私和安全性」和本程序的「设置 › 截图」是同一个开头**（mac 一个写「系统设置」一个写「设置」）。两张表一起比，认最长的那条；没有重名的。按钮靠图标分：往外的箭头是 Windows 设置，› 是本程序。
2. **晾衣绳那张图**顶上画一道 6 高的（mac 是 9 高的菜单栏）：Windows 屏幕顶上没有东西，那一道就是「屏幕顶边」。「不用悬停」画 Ctrl 键帽。原来写在行里的「右半边有关闭按钮，容易误触」挪进 ⓘ。
3. **刘海岛「外形」那一行**（Windows 独有）照同一条规矩去了说明：两张图已经画着。
4. **截图时的键和全局快捷键撞了只说、不给换**（mac 同）；**打开启动器的那个键也不给换**：换走就没有键能打开它了。
5. **没能自己重开时把单实例拿回来**，旧的接着用，说「新版本已装好，退出后重新打开即生效」。mac 的重开是旧进程退出之后由脚本做的，没有「旧的还在」这一步。
6. **mac 没写动画的条件行改成当场换**（保持唤醒「全天」、提醒和状态详情里跟着选项出来的几行、登录项被拦、叫出晾衣绳）：原来 Windows 自己加了淡入。
7. 去掉说明的那几行，读屏照样念图的名字；原来说明里 Windows 独有的事实都挪进了 ⓘ，没有丢。

## 3. 交接

**先核对编译**：静态检查脚本没有新问题，但没有编译器。最可能断的地方：`Motion.Settings.cs`（`ConditionalWeakTable` + 具名元组的 `Folding`）、`Thumbnails.Choices.cs`（`Polygon.Points`、`PathGeometry` 的写法）、
`SettingsUi.SegmentActive`（`ResourceDictionary.TryGetValue` 出来的是 `object`）、`KeyNames.cs`（`LibraryImport` 的 `MapVirtualKeyExW`）、`HotKeyConflict?` 的 `.Text` / `.Action` / `.Command`。

- **R457 说明里的按钮**（`Core/SettingsPaths.cs`、`SettingsUi.Paths.cs`、`SettingsWindow.Find.cs`）。路径从已经翻好的字里认，写说明时照常写就行，不用登记；`SettingsPathsTests` 把源码里每一句写到路径的都过一遍（中英两种界面）。
  **核对**：① 每个 `ms-settings:` 地址在 Win10、Win11 上都打得开（表在 `SettingsPaths.SystemPages`，16 条）；② 点 ⓘ 里的按钮先收起 ⓘ 再过去；③ 名字长时一排放不下换成竖排。
- **R458 缩略图**（`Thumbnails.Choices.cs`、`SettingsWindow.Shot.cs`、`.SmoothScroll.cs`、`.cs`）。**要做**：跑设置截图自检，浅深各看一遍六行 + 屏幕边那张图；坐标是照 mac 抄的，看有没有压线、发虚。
- **R459 少掉的行**（`Core/SettingsIndex.Retired`、`.Notes.cs`）。偏好键没删，导出、同步照旧。**默认值没动**：「截图翻译盖回原图」「图上选字」改默认是 ocr 块的事；行已经退役，**默认值换了以后，以前没动过的人直接就是新默认，看不到这两行**。
- **R460 设置里的动画**（`Shell/Motion.Settings.cs`、`SettingsWindow.Motion.cs`、`Thumbnails.cs`、`EmojiChoice.cs`）。`Motion.Fold(行, 开, 动不动)`：高和透明度一起走 settle，收到一半又打开从半路接着走；`JoinRows`（行间细线）在收完那一刻再重算。
  **核对**：① 收起时下面的行跟着往上走，没有先跳一下；② 收完再展开高度对（没有留着写死的高）；③ 逐帧自检 `settings-17`、`settings-18`。
- **R461 关于页、欢迎引导、探头猫**（`SettingsWindow.cs` 的 `BrandIcon` / `RefreshUpdateRow`、`.Onboarding.cs`、`PeekingCat.cs`）。**核对**：图标倾斜用 `PlaneProjection`，看有没有闪一下、边缘有没有锯齿。
- **R462 改给这个**（`Core/HotKeyConflicts.cs`、`ShotKeys.Owner`、`SettingsWindow.cs` 录键那一段、`.LauncherCommands.cs`、`.ShotKeys.cs`）。录着时按 Enter = 点它；还和第三个撞就接着说下一个。**要做**：`--settings-probe` 里有一段自动走。
- **R463 键名**（`Core/HotKeyRules.Display`、`KeyNames.cs`）。只改显示，存的写法没变。**核对**：切到德语、日语、韩语布局各看一眼快捷键页（不用换键盘，加输入语言就行）。
- **R464 分段按钮**（`SettingsUi.Segmented` 的 `nextFrame`、`SegmentActive`）。**核对**：点别的程序 → 选中的那段变灰、字变成正常的字色，点回来恢复；高对比度下不变。
- **R465 更新重开**（`App/AutoUpdater.cs`、`Core/UpdateRelaunch.cs`）。每一步记在 `updates\relaunch`，新开的读完就删、写一行 `update.reopen result=… after=…s failures=… codes=…`。
  **要做**：照 `App/UpdateLive.cs` 走一遍真的更新；再把装好的 `KittyTools.exe` 用别的程序独占打开几秒，看它等到放开才起来、不会开出两个。
- **R466 速查表**（`ShortcutsSheet.cs`）。shot、pin、rec 几块并进来以后把它们的新键核一遍（截图里「拷贝并贴进上次贴过的程序」用的是 shot 块定的键）。

### 3.9 给别的块

- **launch**：`HotKeyConflicts.ForGlobal` / `ForCommand` 的返回从 `string?` 换成 `HotKeyConflict?`：要那句话用 `.Text`，占着的是谁看 `.Action` / `.Command`（两个都是 null = 不能换）。启动器里 ⌘K 就地设快捷键那一页，mac 底栏也有「改给这个 ↩」。
- **ocr**：「截图翻译盖回原图」「识字」两行已经退役；默认值归你们换。`L10nTable.Shot.cs` 里跟着这两行、四行缩略图不再用的旧句没删（不是这一块的表）。
- **shot**：`Core/ShotKeys.cs` 加了一个 `Owner`，和你们加的 `paste` 不在一处。
- **notes**：「平时显示」写的还是 `NotesDeckAlwaysFanned`、`NotesDeckHidesPill` 两个键（不显示时两个键照 mac 的先后写），值和行为归你们。
- **input**：全部便签、截图历史两扇窗口的分段按钮在后台还是强调色：要跟的话在它们的 `Activated` 里照 `SettingsWindow.OnWindowActivated` 那几行调 `SettingsUi.SegmentActive`（notes、pin 也行）。
- **主会话**：`SettingsIndexTests`、`L10nTests` 每块都会加行，合并时都留。

## 4. 手测（5100–5152，写法照 `HANDTEST.md`；都**没测**）

标 ★ 的先走。慢放：手机 240 帧拍屏，或者录屏后逐帧看。

### 说明里的按钮、缩略图、少掉的行

5100. ★ **点说明里的按钮**：设置 › 录制，指到「麦克风」那一类有说明的行，点 ⓘ → 说明下面有小按钮，点「麦克风」→ ⓘ 收起、打开 Windows 设置对应的那一页。
5101. ★ **落到本程序的一行**：任意一条说明里写「设置 › 快捷键」的，点按钮 → 换到那一页；写到某一行的 → 滚到它、描一圈。
5102. **橙字下面也有**：麦克风关着时看设置 › 通用 › 权限 → 橙字下面有按钮。
5103. **还没添加的插件**：说明里指到没添加的插件 → 到插件页、那一行描一圈。
5104. **英文界面**：上面三条换成英文再走一遍。
5105. ★ **同步里关着的功能**：关掉便签，看设置 › 通用 › 同步 → 「便签关着，先不同步」+「去打开」，点了到功能那一行；没添加提醒插件 → 「去添加」。
5106. ★ **六行缩略图**：叫出晾衣绳、悬停时识别、框选时保持屏幕原色、只冻结鼠标所在的屏幕、选中时原地展开预览、列表里直接显示图片 → 都是图，点哪张哪张有圈，功能跟着变；重开设置还是它。浅色、深色各看一遍。
5107. **键盘**：Tab 到缩略图，← → 换、读屏念「名字，已选中」。
5108. ★ **屏幕边上的滚轮**：设置 › 平滑滚动 → 画着一块屏幕，四边各一个下拉；把右边设成「音量」→ 那条边变粗、变成强调色、画着喇叭和 + −。
5109. **便签「平时显示」**：三张图各点一遍 → 药丸 / 一直展开 / 不显示，屏幕边上马上跟着变。
5110. ★ **退役的四行**：新装的看不到「呼出面板时挤压弹开」「截图翻译盖回原图」「识字」「叫出晾衣绳前停多久」，也搜不到。拿一份以前改过其中一行的设置打开 → 那一行在；改回默认 → 不当场消失，换页回来才没。
5111. **面板位置、面板样式、录音来源**这些缩略图下面不再有说明；工具栏位置「靠右」、「晾衣绳」、「都不要」下面还有一句。
5112. **悬停提示**：「不再另存」「恢复默认」（保存到那一行）指上去有一句。

### 快捷键

5113. ★ **改给这个**：把「截图」录成和「截图历史」一样的键 → 橙字「和「截图历史」重复」，后面是「改给这个」；点它 → 截图拿到、截图历史变成未设置。
5114. ★ **录着时按 Enter**：撞了以后不点，直接按 Enter → 同上。按住 Enter 不放不会连着换。
5115. **三方撞**：那个组合还被启动器里的命令占着 → 换完第一个，接着说「和启动器里的「…」重复」，再点再换。
5116. **不给换的**：和「打开启动器」的键撞 → 只有橙字；截图时的键和全局快捷键撞 → 只有橙字。
5117. **命令和别名页、截图时的键**也各走一遍 5113。
5118. **读屏**：撞了时讲述人念出那句。
5119. ★ **键名**：加上德语输入语言，切过去，看快捷键页 → 印着 Ü、Ö、+ 的那几颗写的是键上的字；切回来恢复。日文键盘的 変換 / 無変換、Caps Lock 录上去有名字。
5120. ★ **换一类**：快捷键页顶上四段连着点 → 点下去那一段的颜色马上换，内容随后换；连点两段只换到最后那段。
5121. **命令和别名、资源管理器右键的预览**同样。
5122. ★ **退到后台**：设置窗停在快捷键页，点别的程序 → 选中的那段、侧栏选中的行都退成灰；点回来恢复强调色。

### 动画

5123. ★ **开关带出来的行**：设置 › 截图 › 截图历史，关「保留截图历史」→ 下面几行一起收起（约 0.24 秒，高和字一起），开 → 展开。连着拨几下从半路折返，不跳。「每天自动备份」（选过另存的文件夹时）、片段的「打关键词展开」同样。
5124. **当场换的**：保持唤醒的「全天」、提醒详情里换一种重复方式、叫出晾衣绳换成「不用悬停」→ 下面的行当场出来 / 没了，没有动画。
5125. ★ **更新日志的一版**：关于页点一行 → 展开，箭头转 90°；再点收起，都有动画；收着时那一句摘要淡回来。
5126. **怎么写脚本「看说明全文」、外来提示的例子**：展开、收起都有动画，箭头跟着转。
5127. ★ **搜索落到一行**：侧栏搜「历史」，点一项 → 那一行停在窗口正中，描一圈强调色，约 2 秒后淡掉；滚过去没有滑动过程。
5128. **按到哪个键**：在快捷键页按一个已经设好的全局快捷键（录制之外）→ 那一行亮一下，1.2 秒淡掉；亮的那块比行里的内容四周大一点，和描的圈一样大。
5129. **缩略图**：按住一张不放 → 整格淡一点、不缩放；松开圈淡过去。
5130. **强调色**：换一个 → 新的白点弹出来、旧的缩掉、下面的名字淡入。
5131. **外观三张图**：「跟随系统」那张沿斜线一半浅一半深。
5132. **译文字号**：设置 › 翻译 › 高级，拖滑块 → 预览卡里的字跟着长，不一格一格跳。
5133. **识字后接起来**：设置 › 截图 › 高级，拨开关 → 示例换字时淡过去、框的高跟着变。
5134. **减弱动态效果**：系统关掉动画效果 → 上面几条都当场换或只淡一下。
5135. ★ **侧栏、换页、子页**：点侧栏另一页、推进子页、‹ 返回 → 都是当场换，选中块不滑、内容不淡。
5136. **「高级…」**：从标题栏下面滑下来，Enter / Esc 收回去。

### 关于、欢迎引导、速查表、日志

5137. ★ **大图标**：关于页指针在图标上慢慢挪 → 图标跟着倾斜（不超过 6°）、顺；移开回正。点一下 → 绕底边摇一摇。
5138. **欢迎引导第一屏的图标**同样能点、能倾斜。
5139. ★ **引导**：三屏之间横着滑 + 淡；第三屏按一个快捷键 → 勾弹出来、猫点一下头。
5140. **探头猫**：提醒列表空着时猫从框沿上探头、两只爪子晚一拍搭上来；眼睛跟着指针；点它缩回去再弹起来。点别的程序 → 眼睛回正、不眨。
5141. **更新那一行**：点「检查更新」→ 旧的字淡出、新的淡入，下面的内容不跳。
5142. ★ **更新完自己打开**：走一次真的更新 → 自己重新打开一次，只有一个托盘图标。日志里有一行 `update.reopen result=Reopened`。
5143. **没能打开**：更新时让杀毒软件（或别的程序）占着新的 exe 十几秒 → 说「新版本 … 已装好，退出后重新打开即生效」，旧的还能用；关于页写「已装好」+「现在重新打开」，点了就好。
5144. ★ **速查表**：右边一组一张卡，行间细线，「全局」是一枚小牌。左边点另一类 → 选中底滑过去。
5145. ★ **速查表搜索**：打字 → 左边变灰、↑↓ 和 Enter 不起作用；Esc 先清空搜索，再按才关。接着打字时右边不跳回顶上。
5146. **速查表的新键**：截图一类里有「Ctrl + 单击：选几扇窗口…」「先点一下边或角，就只动它」；截图历史里有「删掉选中的（Ctrl+Z 撤销）」。按写的各试一下，都对得上。
5147. **日志窗口**：照旧能搜、能筛、选几行 Ctrl+C。

### 右键、拖动（核对，没改过）

5148. **有序列表**：提醒、状态、翻译服务、网页搜索 → 右键「编辑… / 上移 / 下移 / 删除」，拖动排序，Alt + ↑↓、Delete。
5149. **快捷键行右键**「在主界面显示」；录制框右键「恢复默认」「清除」。
5150. **导入脚本**：把一个 .ps1 拖到虚线框上 → 框变强调色，松手出「先看一眼」。
5151. **搜索词**：侧栏搜「盖回原图」「top_p」「缩进」→ 都落得到行。
5152. **逐帧自检**：`--motion-screen-test`，`settings-01` … `settings-18`、`small-01` `small-02` 对着 §7 看。

## 5. 更新日志建议（0.8.0）

| type | 中文 | English |
|---|---|---|
| feat | 设置的说明里写到「设置 › …」的地方，下面多了按钮，点一下直接过去 | Where a note in Settings mentions another setting, there’s now a button that takes you straight there |
| feat | 录快捷键时和别的重复了，点「改给这个」就换过来，不用先去把那边清掉 | If a shortcut is already in use, click “Reassign” to move it instead of clearing the other one first |
| ui | 设置里六个选项换成了图，一眼看得出差别；屏幕边上的滚轮直接在画出来的屏幕四边上选 | Six options in Settings are now pictures so you can see the difference at a glance, and screen-edge scrolling is set on a picture of your screen |
| ui | 设置里去掉了几个用不着改的开关；以前改过的照旧生效，也还能改 | Removed a few switches that rarely needed changing; if you changed them before, your choice still applies and can still be edited |
| ui | 设置里展开的几行，收起时也有动画；快捷键速查表一组一张卡，更好找 | Expanded rows in Settings now animate when they close, and the keyboard shortcuts list is grouped into cards |
| fix | 更新装完偶尔没有自己重新打开 | Kitty Tools sometimes didn’t reopen after installing an update |
| fix | 在德语、日语这些键盘布局上，快捷键里的符号键写的是键帽上印的字了 | On German, Japanese, and other keyboard layouts, shortcuts now show the character printed on the key |

## 6. `MAC-DIFF.md` 要加 / 要删的

**改**：
- 「各页的长期例外 · 关于页」去掉「没有「已装好，现在重新打开」这一态（Windows 装完直接重开）」（没能自己重开时有）。
- 「设置窗（PLAN-v53）· 分段的选中段：窗口在后台时还是强调色…」→「分段的选中段：设置窗在后台退成灰，同 mac；全部便签、截图历史两扇窗口还是强调色」。
- 「少的选项」：mac 0.12.1 又退役四个，Windows 都有，照删。
- 「外壳和共用件 · 缩略图里的桌面」加：叫出晾衣绳那张顶上是 6 高的一道屏幕顶边（mac 是 9 高的菜单栏）；剪贴板两张的面板往上挪 2，不压任务栏。

**加**（设置窗的长期例外，这一轮新认定的 5 条）：
- **文字按钮指上去不变手形**（「改给这个」「去打开」关于页的链接）：WinUI 只能靠 `ProtectedCursor` 换，它在换掉的元素上读空指针闪退过（REVIEW「遮罩的 PollCursor」那条）。
- **选动画表情，点分类滚过去**：走系统滚动自己的动画，时长定不了（mac easeOut 0.2 秒）；分类的底色是 0.2 秒，一样。
- **探头猫的耳朵、点头、点一下缩回去**：关键帧之间用同一条缓出近似（mac 是三次和弹簧关键帧），时刻和角度一样。
- **关于页的 Kitty Tools 是 Segoe UI Variable 粗体**（mac 圆体，SF Pro Rounded 不能用）。
- **授权的标记**：没授权变成已授权时新的勾弹一下，没有「旧符号被新符号替换」的那一下（mac 的 SF 符号替换动画，字形字体做不出来）。

**还留着的旧例外重新看过**：页头总开关拨下去整页当场变灰（mac 是系统控件自己的过渡，WinUI 控件的禁用态没有）；ⓘ 露出来的条件；切走放着的页；快捷键页记住上次那一类；开关、下拉框、选文件框是系统画的——理由都还在。

## 7. 动画和交互对照表

`points/settings.txt` 176 行都在 7.1–7.3（同一件事的并成一行）；清单只抽了 `Settings/`、`HotKeyRecorder`、`LogWindow`，曲线和数值的全表在规格 §10。

### 7.1 动画（M）

| mac 行 | 是什么 | Windows 原来 | 结果 | 改在哪 |
|---|---|---|---|---|
| AboutTab 372 | 更新那一行换状态：settle，旧的淡出新的淡入，定高 24 不跳 | 当场换 | **改了** | `RefreshUpdateRow` |
| AboutTab 451 | 点大图标：绕底边 −9 / 8 / −5 / 2 / 0 度，.1 .12 .12 .1 .16 秒 | 一样的角度和时刻 | 一样 | `BrandIcon` |
| AboutTab 466、470 | 悬停 3D 倾斜 ≤ 6°，follow .18 跟手；移开 settle 回正 | 直接写角度，移开当场回 | **改了** | `Motion.Tilt` |
| AboutTab 520、529 | 更新日志一版：settle 展开收起 + 内容淡，箭头转 90° | 展开有、收起当场 | **改了** | `Motion.Fold` |
| AdvancedSheet 73；SettingsPageCache 61；SettingsWindow 911、914、927 | 减弱动态效果时去掉符号动画 | 弹一下、换图标都先看 `Motion.Reduced` | 一样 | — |
| AnimatedEmojiPicker 150 | 点分类：滚过去 easeOut .2，亮的底一起换 | 底 .2 一样；滚动是系统的动画 | **做不到**（时长，§6） | — |
| ExternalNoticesPage 168 | 点开一个例子：settle | 展开淡入，收起当场 | **改了** | `.ExternalNotices.cs` |
| GeneralTab 658、659 | 没授权 → 已授权：符号替换 + 弹一下 | 新的勾弹一下 | **做不到**（替换那一下，§6） | — |
| GeneralTab 694、704 | 外观三张：选中圈 .12 淡 | 同 | 一样 | — |
| GeneralTab 781、795 | 强调色：选中点 pop，从 0 放大 + 淡，旧的缩掉；减弱时只淡 | 同；名字当场换 | **改了**（名字淡入） | `PickAccent` |
| HotkeysTab 359 | 按到哪个键，那一行亮、easeOut 1.2 淡掉 | 时长一样；亮块比 mac 小一圈 | **改了** | `FlashRow` |
| Illustration 97 | 头跟着指针转 2°、挪 6：catLook | 同 | 一样 | — |
| Illustration 98、119 | 点头、抖耳朵：关键帧 | 时刻、角度一样，缓动近似 | **近似**（§6） | — |
| Illustration 142 | 瞳孔 track | 同 | 一样 | — |
| Illustration 144 | 眨眼 .06 闭 .12 睁，隔 2.8–5.5 秒；看不见、锁屏、减弱时停 | 同 | 一样 | — |
| Illustration 181、183 | 探头 catRise（.12 后）、爪子 catGrip 晚一拍 | 爪子的透明度走的是另一条 | **改了** | `PeekingCat.cs` |
| Illustration 192、195 | 点一下：snap 缩下去、catRise 弹起来 | 同 | 一样 | — |
| （Illustration `animates`） | 窗口到后台：眼睛回正、不再动 | 停在最后看的地方 | **改了** | `PeekingCat.RestAll` |
| KeepAwakeTab 40 | 「还剩」每分钟换一次，不动画 | 每分钟 | 一样 | — |
| OnboardingView 114、119、121、135、212 | 三屏：settle 横滑整屏宽 + 淡，返回反过来 | 同 | 一样 | — |
| OnboardingView 174、505 | 按对了的勾：pop，从 .3 倍 + 淡 | 同 | 一样 | — |
| PlaceMap 195 | 四个屏幕角的选中圈 | — | 不适用（启动台、触控板手势） | — |
| ScreenshotTab 885、886 | 「接起来」的示例：字淡过去、框高 settle | 字淡入、框高当场变 | **改了** | `joinPreview` |
| SettingsIndex 2405 | 落到一行：描 2 pt 圈（往外 6），.3 easeOut 出来，2.2 秒后收；减弱时当场 | 圈一样；滚到靠上、滚动带动画 | **改了**（滚到正中、不带动画） | `Ring` |
| SettingsMotion 16 | 开关带出的行（`revealsRows`）：settle | 展开淡入，收起当场 | **改了**：截图历史、每天自动备份、片段展开三处；「存成 JPG」「只在合上盖子时关」在 mac 上现在没有带出来的行，⌘X 剪切和刘海岛音量、专注两处 Windows 没有 | `ShowRows` → `Motion.Fold` |
| ShortcutsSheet 163、181 | 左边选中底：snap 滑过去 | 同 | 一样 | — |
| StatusPresetDetail 251、257、343、355 | 图标格、系统表情格的选中圈 .12 淡 | 当场换 | **改了** | `EmojiChoice.Ring` |
| StatusPresetDetail 293 | 动画表情那一格的圈：没有写动画，当场换 | 当场换 | 一样 | — |
| ThumbnailRow 90、91 | 下面那句说明换字：.12 淡 | 同 | 一样 | — |
| ThumbnailRow 133、145、168、181 | 选中圈 .12 淡（小图、大卡） | 同 | 一样 | — |
| ThumbnailRow 197 | 按下整格 .75，easeOut .10 | 当场跳 | **改了** | `Thumbnails.cs` |
| TranslateTab 398 | 百分比：没有挂动画，当场换 | 当场换 | 一样 | — |
| TranslateTab 413 | 预览卡的字号 follow .18；减弱时当场 | 当场换 | **改了** | `.Translate.cs` |

清单没抽到、顺着规范看的：

| 哪里 | mac | Windows 原来 | 结果 |
|---|---|---|---|
| 侧栏选中块 | 瞬时换、不滑；下一帧（16 ms）换页；前台强调色、后台中性灰；内缩 10、圆角 5 | 同 | 一样 |
| 换页、推进子页、‹ 返回 | 瞬时，没有淡入 | 同 | 一样 |
| 「高级…」表单 | 系统表单从标题栏下滑出；480 × 480；Enter 完成、Esc 关 | settle 滑出 | 一样（自己画的一层，长期例外） |
| 行尾 ▶ 试听（SettingsWindow 1331） | 点一下 350 ms：强调色、1.12 倍，pop | 同 | 一样 |
| 分段选择 | 松手先换颜色，下一帧换内容；后台退灰 | 颜色和内容一起；后台不退 | **改了** |
| 没写动画的条件行（保持唤醒、提醒和状态详情、登录被拦、叫出晾衣绳） | 当场换 | 淡入 | **改了**（删掉多出来的动画） |
| 屏幕边上的滚轮（PlaceMap `EdgeMap`） | 当场变 | 没有这张图 | **做了**，当场变 |
| 日志窗口 | 没有动画；新的一行出现在底下、没选中东西时跟到底 | 同 | 一样 |

### 7.2 右键、键盘、拖放（I）

| mac 行 | 是什么 | Windows 现在 | 结果 |
|---|---|---|---|
| AdvancedSheet 115、125 | ↩ = 完成、Esc = 关 | 同 | 一样 |
| CompressSkipPage 251 | 「添加名字」小框里按 ↩ 加进去 | 同 | 一样 |
| ExternalNoticesPage 357 | 来源右键「移除」 | 同 | 一样 |
| HotkeysTab 364 | 快捷键行右键「在主界面显示」（打勾） | 同，打开时现读 | 一样 |
| IslandPages 115、119、120 | 快捷动作右键上移、下移；读屏动作 | 右键、拖动、Alt + ↑↓ | 一样 |
| LauncherCommandsSection 539、541 | 点脚本的图标和名字 → 在访达中显示 | 在资源管理器中显示 | 一样 |
| LauncherCommandsSection 564 | 命令右键：在主界面显示 ｜ 在访达中显示、编辑脚本 ｜ 移到废纸篓 | 同；自带命令没有「复制一份」（不是脚本，长期例外） | 一样 |
| LauncherTab 342 | 浏览器那行读屏动作「去授权」 | 不用授权 | 不适用 |
| MouseButtonsSection 229、251 | 等着按鼠标键：中键侧键收下，Esc 取消，键盘键说一句 | 同；按左右键也算不等了 | 一样 |
| NewScriptSheet 82、85；ScriptsSection 407、410；SettingsTransfer 758、761；OnboardingView 144、154；ShortcutsSheet 93、101 | 表单里 ↩ = 主按钮、Esc = 取消 | 同（`ContentDialog` / 自绘表单） | 一样 |
| PluginsPage 219 | 点整行 = 打开介绍页 / 设置页 | 同 | 一样 |
| RemindersTab 154；StatusScreenTab 238；TranslateTab 651；WebSearchPage 137 | 右键 编辑…（设置…）｜ 上移、下移 ｜ 删除（…），到头置灰；双击 / ↩ 打开；⌫ 删 | 同；另有 Alt + ↑↓ | 一样 |
| RemindersTab 249–251；StatusScreenTab 331–333；TranslateTab 726–728；WebSearchPage 274–276 | 读屏动作：编辑、上移、下移 | 右键菜单 + 键盘，提示里写着 | 一样 |
| ScriptsSection 221 | 拖一个文件进来导入；悬着时虚线框和字变强调色 | 同 | 一样 |
| SettingsWindow 714、1144 | 返回 ⌘[ | Alt + ←、鼠标后退键 | 一样（换成 Windows 的键） |
| SettingsWindow 1302 | ⓘ 平时藏，指针在行上才露 | 同；键盘焦点走到也露 | 一样 |
| ShortcutsSheet 195 | 搜索里：Esc 先清空再关；打着字时 ↑↓、↩ 不起作用 | ↑↓ 会换类、Enter 会关 | **改了** |
| StatusScreenTab 185 | 退出密码第二遍按 ↩ = 设置 | 同 | 一样 |
| AnimatedEmojiPicker 133 | 指上去一块中性底 | 同 | 一样 |
| Illustration 57 | 点猫 | 同 | 一样 |
| HotKeyRecorder 92、93 | 「改给这个」 | 没有 | **做了**（指针不变手形，§6） |
| HotKeyRecorder 173 | 录制框右键：恢复默认、清除，用不上时置灰 | 同 | 一样 |
| HotKeyRecorder 218 | 录着时：修饰键实时显示、Esc 取消、⌫ 清除、撞了留着提示接着录、↩ = 改给这个 | 差最后一条 | **做了** |
| LogWindow 197 | ⌘C 拷选中的几行 | Ctrl + C；在一行里拖选了字时拷那几个字 | 一样 |

### 7.3 悬停提示、手形指针（I）

| mac 行 | 是什么 | Windows 现在 | 结果 |
|---|---|---|---|
| AboutTab 121、127、134、136、363、384 | 五个链接、检查失败的原因、摘要全句 | 都有 | 一样 |
| AnimatedEmojiPicker 161、214；StatusPresetDetail 260、314、359 | 分类名、表情名、「不要图标」、两个「挑一个」 | 都有 | 一样 |
| AppAliasesPage 74；ClipboardTab 463；CompressSkipPage 223；FileScopePage 142；FinderMenuTab 830；ScreenshotTab 818；SettingsTransfer 664；SyncSection 252、255 | 指到名字看全名、路径、地址 | 都有 | 一样 |
| ClipboardTab 182；CompressSkipPage 113；FileScopePage 58；HotKeyBlockSection 62；KeepAwakeTab 184；RemindersTab 188；SmoothScrollTab 389；SnippetExpandSection 212；StatusScreenTab 274；TranslateTab 591；WebSearchPage 164；WindowSwitcherPage 217；OrderedList 78 | 「+」「−」写加什么、删什么、满了写上限 | 都有 | 一样 |
| FinderMenuTab 202、242 | 常用文件夹、打开方式两张名单的「+」 | 这两张名单 Windows 是固定的 | 不适用（长期例外） |
| GeneralTab 807；LauncherCommandsSection 540；SnippetExpandSection 99；SyncSection 267、276；TranslateServiceDetail 294；WebSearchPage 264；HotKeyRecorder 165；SettingsWindow 1145、1335 | 颜色名、在访达中显示、在面板里编辑、http 明文、重新读取、默认搜索、清除 / 取消、返回、试听 | 都有 | 一样 |
| ScreenshotTab 824；SettingsTransfer 669 | 「恢复默认」「不再另存」各一句 | 没有 | **做了** |
| SettingsPaths 179 | 通到系统设置的按钮「打开系统设置」 | 「打开 Windows 设置」 | **做了** |
| PlaceMap 196 | 屏幕角「再点一下关掉」 | — | 不适用 |
| AboutTab 129、138、283、426；HotkeysTab 272、416；MouseButtonsSection 80、207；ScreenshotTab 146、250、823；SettingsTransfer 668；ShortcutsSheet 21；SyncSection 275；HotKeyRecorder 92 | 文字按钮指上去是手形 | 箭头 | **做不到**（§6） |

### 7.4 逐页对照

做法：两边的「设置项索引」按编号逐行比（mac 有、Windows 没有的每一行都找过原因），再拿 mac 每一页的中文逐句在 Windows 源码里找，剩下的逐条看过。

| 页 | 结果 |
|---|---|
| 通用 | 一样；mac 独有：触感、菜单栏图标、程序坞图标、三种授权。「怎么发」的三个新例子（带进度的任务、等你点一下、批准 Claude Code 的命令）跟着 island 块的活动和按钮一起摆 |
| 剪贴板、片段 | 一样；「只高亮 / 显示图片」两行换成图 |
| 启动器、命令和别名、脚本、网页搜索 | 一样；mac 独有：快捷指令、完全磁盘访问 |
| 翻译、服务详情 | 一样；mac 独有：系统词典、「词典」App。系统翻译不接（总方案 §1） |
| 截图、录制 | 一样；文件名规则归 pin 块写、我来摆；mac 独有：释放识字模型、录屏编码 |
| 便签 | 一样；两行合成「平时显示」 |
| 提醒、状态屏 | 一样；专注模式那一行 Windows 读不到（长期例外） |
| 快捷键 | 一样；「自己加的」一组归 launch 块写、我来摆，「关闭 / 隐藏全部钉图」归 pin 块；mac 独有：输密码时加按 ⌃ |
| 插件页、介绍页、各插件的页 | 一样；平滑滚动的「滚动模式」「按住 Ctrl 时」归 input 块写、我来摆 |
| 资源管理器右键 | 一样；「管理脚本」归 launch 块写、我来摆 |
| 刘海岛 | 跟 PLAN-v61；歌词、跳动条、所有显示器那几行归 island 块写、我来摆 |
| 窗口布局、窗口切换器 | 一样 |
| 关于、欢迎引导、速查表、日志窗口 | 一样；引导第二屏是「它住在托盘里」（长期例外） |

### 7.5 新功能的细节

| 细节 | 核对 |
|---|---|
| 说明里的按钮：横排间距 6、放不下竖排间距 4，在说明下面 8、橙字下面 4；名字是路径最后一段；同一处只出一次、按文案先后 | 一样 |
| 缩略图：72 × 46、圈 2.5 离图 1.5、圆角 card；没选中的字常规、次要色，选中半粗、主色 | 一样 |
| 屏幕边那张：184 × 114，胶囊 5 → 18 粗、长 104 / 72、贴边 5；中间图标 10、两头 7，离两端 6 | 一样（字号照约定） |
| 退役的行：只在改过时列；列出来以后改回默认不当场抽走；整组都退役时组标题一起收 | 一样 |
| 「改给这个」：橙字后面、强调色、录着时 ↩ = 点它、按住连发不算、读屏念那句 | 一样 |
| 一行里几句话的先后：录制时的提示 › 注册不上 › 平常那句，一样的只写一次 | 一样 |
| 更新重开：隔 0.5 秒、最多 20 次、不开出两个；结果五种只剩四种（没有「旧进程没退」：旧的先拉起新的再退） | 换成 Windows 的做法 |

**合计**：7.1–7.3 里改了或做了 22 处；**做不到 / 近似 5 条**（§6「加」那 5 条）；其余一样或不适用。

## 8. 没核到的

没有编译器、没有 Windows，动画的样子全靠读代码对：弹簧参数、时长和 mac 是同一份数，**手感要在 Windows 上慢放看**（§4 带 ★ 的）。
