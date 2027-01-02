# Kitty Tools Windows 版：第七十六版方案「rec」块：录屏、录音、转 GIF、录制上传

2027-01-02。总表 `PLAN-v76.md` §2 的 rec 行。mac 参照 `18e6ef90`（上一轮 `e1117d8a`），这一块主要来自 `40e82989`（转 GIF 三档、录制上传）和 `0fe8ecc0`（放弃进废纸篓、双击 ✕、麦克风列表）。
分支 `claude/win-v76-rec`。**状态：在 Mac 上写的，一行没编译、没跑单测、没上机。**

- 设置同步：**Shared +1**（`screenRecordGIFSize` ↔ `RecordGifSize`），**C 组 +0**；测试里的条数没改。没有迁移（新键有默认值，`Settings.Version` 还是 7）。
- `NativeMethods.txt` 没加，没有新图标，没有新日志前缀。
- 新文件：Core `Mp4FastStart.cs` `UploadSource.cs`；App `App/Settings.Record.cs`；单测 `Mp4FastStartTests.cs`。

## 1. 逐条对照

mac 路径省去 `macos/KittyTools/`；行号是 `18e6ef90` 的。

| # | mac | 是什么 | Windows 原来 | 怎么做 | R |
|---|---|---|---|---|---|
| 1 | `Screenshot/VideoExport.swift:27–52` | 转 GIF 三档：小 640 / 每秒 10 帧、中 960 / 15（默认）、大 1440 / 20 | 写死 960 / 15 | **照做**：`GifRules` 的 `GifSize`，宽、帧数、延时都跟档走；认不出来的当中 | 490 |
| 2 | `VideoExport.swift:555` | 转的是开始那一刻记着的档 | — | **照做**：`GifService.ConvertAsync` 开头读一次 | 490 |
| 3 | `VideoExport.swift:389–433` `GIFMenu` | 右键「转成 GIF ▸ 小 / 中 / 大（最宽 N）」，勾着上次的，选了就记住并开始转；角落卡、晾衣绳、截图历史共用 | 一项「转成 GIF」 | **照做**：`GifService.Menu`，三处都用它。卡片胶囊、历史右边那一列、读屏动作直接按记住的那档（同 mac） | 490 |
| 4 | `Settings/RecordTab.swift:60–69`、`SettingsIndex.swift:1077` | 设置 › 录制「GIF 大小」，左边那句随选项换；搜「动图」「文件太大」找得到 | 没有 | **照做**：清晰度下面、倒数上面，同一个偏好 | 490 |
| 5 | `Prefs.swift:378 1219` | 注册了默认值：跟着导出、同步 | — | **照做**：Shared +1，和 mac 互认 | 490 |
| 6 | — | 大的一档一帧 1440 × 810 | 量化和写帧在界面线程上 | **Windows 自己的**：挪到线程池，不然大的那档转着时界面一顿一顿 | 490 |
| 7 | `ShotShelf.swift:434–455 625–634` | 录制卡右键「上传并拷贝链接」，在「共享…」后面；截图功能关着时没有 | 录制的没有上传 | **照做**：`ScreenshotCard.Commands` | 491 |
| 8 | `ShotHistoryView.swift:343 413` | 截图历史右边那一列和右键里同一项 | 同上 | **照做**：`ShotHistoryWindow.Actions` | 491 |
| 9 | 晾衣绳用同一份菜单 | 同上 | 同上 | **照做**：`ClotheslineLayout.Menu` | 491 |
| 10 | `ShotUpload.swift:115 571–600 640–670` | 传文件：不整个读进内存，先一块块算 SHA-256 再传 | 只收一份内存里的字节 | **照做**：`UploadSource`，64 KB 一块，读两遍（签名、发送） | 492 |
| 11 | `ShotUpload.swift:561` `fileSession` | 2 分钟没动静才算超时，整个最多一天 | 30 秒 / 5 分钟 | **照做**，只对文件；截图照旧 | 492 |
| 12 | `VideoExport.swift:268–318` `fastStarted` | 视频的目录（moov）在文件末尾时先挪到开头，不然网页要整段下完才放得了 | — | **换成 Windows 的做法**：不写临时文件，只把目录读进内存、改好里面的位置、传的时候拼着发（`Mp4FastStart`）。看不懂的照原样传 | 493 |
| 13 | `ShotUpload.swift:369` | 内容类型加 gif / mp4 / mov / m4a | 只认 png / jpg | **照做** | 492 |
| 14 | `ShotUpload.swift:144–155` | 录屏、录音的 Markdown 是 `[名字](网址)`，HTML 是 `<video controls>` / `<audio controls>`；GIF 还是图 | 都按图写 | **照做** | 492 |
| 15 | `ShotUpload.swift:469–529` | 文件读不到：「读不到这个文件」，给「重试」 | — | **照做**，一个请求都不发 | 492 |
| 16 | 不跟「截完自动上传」 | 录制的只手动传 | 本来就没接 | **照做**：`RunFileAsync` 只从菜单来 | 491 |
| 17 | 没配好存储时 | 手动点的打开 设置 › 截图 › 上传 | 截图就是这样 | **已有**，走同一条路 | 491 |
| 18 | `Settings/ScreenshotTab.swift` 上传那一页的两句说明 | 写明录屏是链接或播放器、录制的不自动传、嫌大先压缩 | 旧说法 | **照做** | 491 |
| 19 | `ScreenRecorder.swift:1687–1760`、`AudioRecorder.swift` `stored` | 放弃的录制移到废纸篓，名字先改成存盘的那种；空的、扔不进去的直接删 | 直接删 | **照做**：`RecordingFile.Scrap` | 494 |
| 20 | `App/AppDelegate+Recording.swift:235–260` | 提示「已放弃录屏」上「放回」：照正常停下那样存好、出卡片，录成 GIF 的接着转 | 「没有保存」 | **照做**：`RecordingSaves.PutBackAsync` | 494 |
| 21 | `ScreenRecorder.swift:1713` `keepRecord` `forget` | 放回时又开录了一段：「进行中」不互相抢 | 「进行中」本来就是一列 | **已有**：放回时再记进去、存好划掉，别的不动 | 494 |
| 22 | 暂停过的录制拼段 | 几段各自进废纸篓、放回再拼 | 暂停过的也是一个文件 | **不适用** | — |
| 23 | `RecordingHUD.swift:55–75` | 双击 ✕ 的第二下不算，还红着；过了双击间隔再点才放弃 | 双击就放弃了 | **照做**：`RecorderRules.PressDiscard`，录屏、录音两条控制条共用；双击间隔最多认 1 秒（同 ■ 那条） | 495 |
| 24 | `RecordingHUD.swift:578–641` | 说明改成「移到废纸篓」，变红时「再点一次放弃，会移到废纸篓」，读屏照播 | 「不保存」 | **照做**，写「回收站」 | 495 |
| 25 | `RecordTab.swift:30–33 148–172` | 麦克风列表在主线程外列，先画上次的；没列过时选过的写「正在读取…」；插拔跟着变 | 枚举是系统的异步接口，但从界面线程起；先写「没接着」再改 | **照做**：`AudioDevices.Known`，列和听插拔都挪到线程池；名单没变就不重排（下拉正开着不会被收掉）。插拔跟着变**已有** | 496 |
| 26 | `RecordingHUD.swift:937–980` `Dot` | 红点的唤醒监听每录一次多留一个 | 红点是合成器动画，没有这种监听 | **不适用** | — |
| 27 | `VideoExport.swift:538–606` `Island.hold / release` | 转 GIF、压缩的进度被别的提示盖住后自己回来 | 「刘海岛」开着时缩到两边，别的提示收了也还在；没开时盖住就没了 | 归 island 块（§3.9） | — |
| 28 | `ShotShelf.swift:210` | 卡片在 App 不激活时也出悬停提示 | Windows 的提示不看激活 | **不适用** | — |
| 29 | `ShotUpload.swift:821–840` `PercentGate` | 日志里记一共多少字节 | 截图只记一行 | **照做**：`upload.done ext= bytes=`，不记网址和文件名 | 492 |
| 30 | 录制开始 / 停下那条路 | 这一轮 mac 没有别的改动（`AudioRecorder` `ScreenRecorder` 的差异全是 19–21） | — | 读完核过 | — |

`ShotHistoryView.swift:58`（删除键看 `chosen`）、`:557`（外接盘上的文件先查一遍）归 shot 块。

## 2. 替用户定的

1. **挪目录不写临时文件**：mac 拷一份临时的再传；录屏几个 GB 时那份又占一遍盘、又要等它写完。这里只把目录（几百 KB 到几 MB）放进内存。
2. **放弃之后等真的移进回收站才出提示**：一般一眨眼；这样「放回」出来时一定放得回。
3. **回收站放不下的**（太大、这块盘没有回收站）：系统会直接删掉，提示写「没有保存」、不给「放回」。不先弹框问：✕ 已经点了两下。
4. **放不回来时写具体原因**（回收站里没有了、原处有了同名的、文件夹不在了），mac 只有「废纸篓里已经没有它了」一种。
5. **放回时先改回录着时的名字**再收尾：放回到一半退出了，下次打开照样接着存。
6. **开到一半不要了的**（倒数时取消、没开起来）照旧直接删，不进回收站（同 mac）。
7. **双击间隔最多认 1 秒**：系统能调到更长，不封顶的话 2 秒的红着时间里可能永远点不中。
8. 「转成 GIF ▸」三档是能打勾的菜单项，打勾的那档再点一次也会转（同 mac）。
9. 搜索词「录屏上传」「视频链接」加在「传到哪」那一行（同 mac）。

## 3. 交接（REVIEW「PLAN-v76 rec」，没编译）

### R490 转 GIF 三档
`KittyTools.Core/GifRules.cs`、`KittyTools/Recording/GifService.cs`、`App/Settings.Record.cs`、`SettingsSyncMap` `SettingsSyncFields`、`SettingsIndex`、`SettingsWindow.cs`（录制页）、三处菜单。
- 先核：`GifRulesTests.SizesDriveFramesAndWidth`；`SettingsSyncTests` 条数要改成加 1。
- 最可能断：`foreach (var size in Enum.GetValues<GifSize>())` 里的 `Size` 是静态属性、`size` 是循环变量，别看混；`ToggleMenuFlyoutItem` 放在 `MenuFlyoutSubItem` 里点了会先翻勾再触发 `Click`，只看点的是哪一项，不看勾。
- 量化挪到线程池：`writer` 在两次 `await` 之间换线程用，同一时刻只有一个在写。

### R491 录制「上传并拷贝链接」
`ScreenshotCard.cs`、`ShotHistoryWindow.cs`、`ClotheslineCard.cs`、`ClotheslineLayout.cs`、`ShotUploader.cs`（抽出 `DeliverAsync`，截图和录制走同一条）。
- 先核：截图那条路没变（自动上传、重试、取消、剪贴板被动过就不盖）。
- 录制的重试是从头再传一遍。

### R492 从磁盘边读边传
`KittyTools.Core/UploadSource.cs`、`ShotUpload.cs`、`Sync/WebDav.cs`（`PutAsync` 多一个收 `UploadSource` 的，同步那边照旧给 `byte[]`）。
- 先核：`ShotUploadTests.UploadsFilesFromDisk` 和原来的取消、跳转、进度几条；`WebDavTests` 整个。
- 文件句柄是异步方式开的，`Mp4FastStart` 那几次同步读（`RandomAccess.Read`）在 .NET 上允许；真机上要是报错就把那几次也换成异步读。
- 录着、转着的文件也能开（共享读写和删除）；传到一半文件变短了说「读不到这个文件」。
- 取消：提示上的「取消」停发送，也停算哈希。

### R493 目录挪到开头
`KittyTools.Core/Mp4FastStart.cs`。只认最外层的盒子，先 `mdat` 后 `moov` 才挪；改 `stco` / `co64`；分段的（`moof`）、压缩过的目录、坏的、位置超出 32 位的都不挪。总长不变，所以 `Content-Length` 也不变。
- 先核：`Mp4FastStartTests`；真机传一段录屏，下载回来本地能放、`ffprobe` 没有报错，浏览器打开马上能放。
- 没动 `Recording/Mp4Remux.cs`：系统写 MP4 时默认把目录放末尾，拿它来挪等于又写一份。

### R494 放弃进回收站、放回
`RecordingFile.cs`（`Discard(recycle)`、`Scrap`、`Again`、`Restore`）、`RecordingSaves.cs`（`PutBackAsync`、`ShowDiscarded`）、`RecordingHost.cs`、`AudioHost.cs`。回收站借启动器那套（`LauncherOpeners.Recycle` / `PutBack`）。
- 先核：录着时放弃 → 回收站里是「录屏 日期 时间.mp4」；放回 → 存回原来的文件夹、出卡片、进历史。
- 最可能断：分段 MP4 放回时要再转存一遍（`Land`），和正常停下走的是同一个方法。
- 移不进回收站（被别的程序占着）时照旧直接删，日志 `record.recycle-failed`。

### R495 双击 ✕、控制条的字
`RecorderPlan.cs`（`DiscardPress`、`PressDiscard`）、`RecordingHud.cs`、`AudioHud.cs`；英文在 `L10nTable.Capture.cs`，`L10nTable.Kept.cs` 里旧的五句删了。单测 `DiscardIgnoresTheSecondHalfOfADoubleClick`。

### R496 麦克风列表
`Recording/AudioDevices.cs`、`SettingsWindow.cs` 的 `AddMicrophoneDeviceRow`。先核：打开录制页下拉里马上有东西；拔插耳机半秒内跟着变；离开这一页不再听。

### 3.9 给别的块

- **island**：mac 的 `Island.hold / release`（长活的进度被别的提示盖住后自己回来，「取消」还在）。`NoticeHost.UpdateProgress` 现在被盖住就什么都不做（`Shell/Notice.cs:925`；「刘海岛」开着时缩在两边的那份还在）。要接的是 `Recording/VideoJobs.cs`（`TryBegin` / `End`）、`RecordingSaves.WaitAsync`（「正在存储录屏…」）、`ShotUploader.DeliverAsync`（「正在上传…」；mac 的上传没有接，接不接由 island 定）。最省的做法是做在 `NoticeHost` 里，这三处不用改。
- **shot**：三处菜单只加了录制的「上传并拷贝链接」，把「转成 GIF」换成子菜单：`ScreenshotCard.Commands` 和它的右键循环、`ShotHistoryWindow.Fill` / `Actions` / `UploadAsync`、`ClotheslineCard` 的菜单循环、`ClotheslineLayout.Menu`、`ClotheslineTests`。并的时候两边都留。`ShotUploader.RunAsync` 的签名没变。
- **settings**：`SettingsWindow.Upload.cs` 两句说明换成了 mac 的新说法，`L10nTable.Kept.cs` 里对应的旧句删了；录制页多了「GIF 大小」一行，麦克风那一行重写了。settings 块要是也改了这几处，取一份就行。
- **explorer**：这一块借用了 `LauncherOpeners.Recycle(path, out recycled)`、`PutBack(item)`、`RecycledItem`；改了签名要跟一下 `RecordingFile.cs`。

## 4. 手测（5460–5519）

### 转 GIF 三档（R490）
- [ ] 5460. ★ 录一段十来秒的屏，卡片上右键「转成 GIF」→ 子菜单「小（最宽 640）」「中（最宽 960）」「大（最宽 1440）」，勾着「中」。
- [ ] 5461. ★ 三档各转一份 → 文件大小差得明显，宽是 640 / 960 / 1440（原片更窄的不放大），「大」里的小字看得清。
- [ ] 5462. 选过「大」以后再右键 → 勾在「大」；设置 › 录制「GIF 大小」也是「大」，下面那句写「最宽 1440、每秒 20 帧…」。
- [ ] 5463. 在设置里换成「小」→ 那句跟着换；点卡片上的「转成 GIF」胶囊、截图历史右边那一列的「转成 GIF」→ 直接按小的转，不出子菜单。
- [ ] 5464. 晾衣绳、截图历史里右键录屏 → 同样是三档。
- [ ] 5465. 录制条上打开「GIF」录一段 → 停下后按设置里那一档转。
- [ ] 5466. ★ 转「大」的时候拖拖设置窗、滚滚剪贴板面板 → 不一顿一顿；进度照走，点「取消」停下、没有半截的 GIF。
- [ ] 5467. 正在转的时候在设置里换一档 → 这一份不变，下一份才按新的。
- [ ] 5468. 设置里搜「动图」「文件太大」→ 找得到「GIF 大小」，点了落到那一行。
- [ ] 5469. 开着设置同步的两台电脑（或一台 Mac）→ 一边改了档，另一边跟着变。

### 录制上传（R491–R493）
- [ ] 5470. ★ 设置 › 截图 › 上传 配好以后，录屏卡片右键「上传并拷贝链接」→ 提示走百分比，传完「链接已拷贝」，粘贴出来是网址。
- [ ] 5471. ★ 浏览器打开那个链接 → 马上开始放、能拖进度，不用等整个下完。下载回来本地也能放。
- [ ] 5472. ★ 录音（.m4a）、GIF 各传一次 → 浏览器里能听、能看。
- [ ] 5473. 截图历史、晾衣绳里的录屏右键同一项 → 一样能传。
- [ ] 5474. ★ 传一段几百 MB 的 → 任务管理器里 Kitty 的内存不跟着涨；传一半点「取消」→ 停下，录屏文件还在。
- [ ] 5475. 「链接拷贝成」选 Markdown / HTML → 录屏是 `[名字](网址)` / 播放器，录音是音频播放器，GIF 还是一张图。
- [ ] 5476. 开着「截完自动上传」录一段屏 → 录屏不自己传，截图照旧自己传。
- [ ] 5477. 没配过上传时点它 → 打开 设置 › 截图 › 上传。
- [ ] 5478. 录屏文件在资源管理器里挪走以后点它 → 「文件已不存在」。传到一半拔掉装着它的 U 盘 → 「上传失败 · 读不到这个文件」，有「重试」。
- [ ] 5479. WebDAV 服务器再传一次录屏 → 成；服务器限制了单文件大小时说它给的原因（413），不是「连接中途断了」；要 Digest 的百分比只走一遍；截图上传、便签同步照旧。
- [ ] 5480. 关掉截图这个功能，角落里录屏的卡右键 → 没有「上传并拷贝链接」。
- [ ] 5481. 传到一半断网 → 说连不上，给「重试」；连回来点它 → 从头传成。

### 放弃、放回（R494 R495）
- [ ] 5482. ★ 录屏中点一下 ✕ → 变红，悬停写「再点一次放弃，会移到回收站」；等两秒 → 变回来。
- [ ] 5483. ★ 双击 ✕ → 只变红，还在录。停一下再点 → 放弃。
- [ ] 5484. ★ 放弃后 → 提示「已放弃录屏 · 已移到回收站」，有「放回」；回收站里是「录屏 日期 时间.mp4」，双击能放。
- [ ] 5485. ★ 点「放回」→ 回到原来的文件夹、出卡片、进截图历史，回收站里没有了；放得出来，时长对。
- [ ] 5486. ★ 录音同样来一遍 → 放回后是 .m4a，卡片上有波形。
- [ ] 5487. 录着时暂停、继续，再放弃、放回 → 时间接得上。
- [ ] 5488. 开着「GIF」录一段、放弃、放回 → 接着转成 GIF、只留 GIF。
- [ ] 5489. 放弃以后清空回收站，再点「放回」→ 「没能放回录屏」写着原因。
- [ ] 5490. 放弃以后马上又开录一段，再点上一段的「放回」→ 上一段存好，正在录的不受影响。
- [ ] 5491. 倒数时点 ✕ → 取消，回收站里没有东西。
- [ ] 5492. 录屏存到没有回收站的地方（网络盘、U 盘）→ ✕ 的说明写「放弃录制（不保存）」，点一下变「再点一次放弃，不会保存」；放弃后写「没有保存」，没有「放回」。录音同样。
- [ ] 5493. 读屏开着点 ✕ → 念「再点一次放弃，会移到回收站」。
- [ ] 5494. 英文界面 → 控制条的说明、提示、三档的名字都是英文。

### 麦克风列表（R496）
- [ ] 5495. ★ 打开 设置 › 录制 → 页面马上出来，麦克风那一行不卡；第二次打开时列表直接就在。
- [ ] 5496. 开着这一页插上 / 拔掉耳机 → 下拉里跟着多 / 少；下拉正展开、名单没变时不会自己收起。
- [ ] 5497. 选一个麦克风，拔掉它 → 写「选过的麦克风（没接着）」，插回来恢复原名。

## 5. 更新日志

```json
[
  ["录制", "feat", "转成 GIF 分小、中、大三档：右键录屏选「转成 GIF」时挑，会记住上次选的；设置 › 录制「GIF 大小」也能改", "Convert to GIF now comes in small, medium, and large. Pick one from the right-click menu of a screen recording and it’s remembered, or set it in Settings › Recording › GIF Size"],
  ["录制", "feat", "录屏、录音和 GIF 也能「上传并拷贝链接」，用截图上传的同一套存储；网页打开就能放，不用等整个下完。只在你点的时候传", "Screen recordings, audio recordings, and GIFs can now be uploaded with the link copied, using the same storage as screenshots. Videos start playing in the browser right away, and nothing is uploaded until you choose to"],
  ["录制", "fix", "放弃的录制移到回收站，点「放回」就能找回来；双击 ✕ 不会再误删", "Discarded recordings go to the Recycle Bin and can be put back with one click, and double-clicking ✕ no longer discards by accident"],
  ["设置", "perf", "打开录制页时不再等麦克风列出来", "The Recording settings page no longer waits for microphones to be listed"]
]
```

## 6. `MAC-DIFF.md`

要加：
- 「截图上传」那一段：录屏、录音的目录挪到开头，Windows 在内存里改好、拼着发，不写临时文件（mac 拷一份临时的）；看不懂的照原样传，两边一样。
- 「录制」：放弃的移到回收站；回收站放不下、这块盘没有回收站时系统直接删，写「没有保存」、没有「放回」（mac 是扔不进废纸篓的删掉）。没放回来时 Windows 写具体原因。

要删：没有（原来没写过「放弃直接删」）。
