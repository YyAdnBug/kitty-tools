# 启动台 + 访达右键 + App 内更新 + 便签 / 同步 + 状态栏图标与登录项

> 2026-12-24 对标排查的原始报告，归档只查不改。**修法以同目录 `README.md` 为准**（这里的「最小修法」有的会误伤别处，理由在 `refute.md`）；提到的 `scratchpad/bin/…` 小脚本没进仓库。

对照：LaunchNext、RClick、Sparkle、noty（源码 + issue），Joplin 的 WebDAV 同步讨论，坚果云官方帮助。认真看过约 85 条 issue / PR（LaunchNext 约 20、RClick 约 24、Sparkle 约 24、noty 约 13、Joplin 约 4）。
路径省去前缀 `仓库根目录/macos/`（HEAD bcd1f4c3）。
全程只读：没构建、没跑测试、没在真机上复现。A = 从代码上能推到底的；B = 差一步系统行为没证实。

没读到的：`Storage/SyncRecords.swift`、`Notes/NoteStore.swift` 全文、`Notes/NotesBackup.swift` 只看了文件头、`Storage/SettingsSync.swift` 只看了前三分之一。这几处「没报问题」不等于没问题。

---

## A. 确认有的问题

### A1｜P1（用这类鼠标、文件夹有第二页的人）｜启动台文件夹里滚轮翻页卡在半页
- **我们**：`KittyTools/Launchpad/LaunchpadModel.swift:1460–1478` `scrollFolder`
- **触发**：罗技 MX Master 这类高分辨率滚轮自由滚动，或开着 Mos 一类平滑工具 → 打开一个超过一页的文件夹 → 滚一下 → 页面跟着偏过去一截就停在那里，不翻页也不弹回，直到触控板滑一次、点页点或关掉文件夹。
- **为什么**：这类滚动是像素级的、`phase` 和 `momentumPhase` 都为空，永远没有 `.ended`。主网格在 1450–1457 行有「`phase == []` → 180 ms 没新的就 `finishScroll`」，文件夹这条只有
  `if phase == .ended || phase == .cancelled { finishFolderScroll(...) }`，没有那段计时，`folderPageOffset` 只累加、没人收尾。
  1419 行的「一格一页」只接 `!precise` 的老式滚轮。平滑滚动插件遇到启动台会自己停（`SmoothScroll/SmoothScroll.swift:128`），所以插件不触发；别家的工具和滚轮硬件会。
- **对方**：LaunchNext #282（MX Master 3S，没开 Mos 也中）→ 修复 PR #283：没阶段的精确滚动 0.12 秒后自己收尾。我们 PLAN 2921 引过 #282，但只用来改平滑滚动插件，没回头看启动台文件夹。
- **修法**：`scrollFolder` 末尾照抄主网格那 7 行，结束时调 `finishFolderScroll`（共用 `scrollTask`）。
- **验**：单测：两页的文件夹，喂 `precise: true, phase: [], momentum: []` 几下，等 200 ms，`folderPageOffset` 应为 0、`folderPage` 是 0 或 1。真机：开着 Mos 在两页文件夹里滚。

### A2｜P1｜启动台：App 只是暂时不在，就永久丢掉它的位置和文件夹
- **我们**：`KittyTools/Launchpad/LaunchpadLayout.swift:314–350`（`merged`）、`Launchpad/Launchpad.swift:564–567`（合完马上 `save`）、`LaunchpadLayout.swift:690–693`（`openingPlan` 同样存）、`Launcher/AppCatalog.swift:42–46`（死链接当没有）
- **触发**（任一）：
  1. Homebrew / App Store / 别的更新器正在换一个 App（先删后放的那几秒到几分钟）时启动台重扫；
  2. `/Applications` 里是指向外接盘的链接，盘没插时打开启动台；
  3. 用户自己先删旧版、再拖新版进去，中间开过一次启动台。
  → 它从文件夹里消失；装好 / 插回来后被放到最后一页末尾；原文件夹如果只剩一个，已经解散，名字也没了。
- **为什么**：`if wanted.contains(app.id) { … }` 不在这次扫描里就扔，`all.count >= 2` 才留文件夹，结果立刻落盘。唯一的保护是「整份目录为空时不动」。
- **对方**：LaunchNext #226（更新后从文件夹掉到末尾）、#265（Apple 更新 Pages / Numbers 后图标没了）、#168（反方向：为修这个而留太久，卸掉的删不掉）。它后来的做法：掉了的 App 记住原位置一小段时间（代码里 15 秒），外接卷按卷编号判断「离线」而不是「卸载」，扫描失败的目录不当卸载。
- **修法（最小）**：`merged` 拿掉一个时，把「id → 页、序号、文件夹（编号 + 名字）、时刻」记进一个偏好；新出现的 id 在记录里、没超过 7 天就放回原处，文件夹解散了就重建，否则照旧追加。不改「卸掉就消失」，所以不会有 #168 的反效果。
- **验**：纯函数单测：三个 App 的文件夹 → 少一个 merge → 再加回来 merge，应回到原文件夹原序号；两个 App 的文件夹少一个再回来，文件夹应带原名重建。规则和 PLAN 里没有「不做」的拍板（grep 过）。

### A3｜P2，用坚果云的人 P1｜WebDAV 列目录没有分页，超过 750 个文件就同步不全、还会一直重传
- **我们**：`KittyTools/Storage/WebDAV.swift:135–144`（`list` 只发一次、只看状态码和正文）、`KittyTools/Notes/NoteSyncServer.swift:185–191`
- **触发**：坚果云上，一台电脑的 `notes/` 或共用的 `images/` 超过 750 个 → 只拿到前 750 个。
  1. 别的电脑看不到 750 之后的便签和图，界面不报错，显示同步成功；
  2. 自己那边：没列出来的被当成「服务器上没了」，删掉镜像里那份和账 → 下一步重写 → 重传 → 下一轮又列不出来，循环占满每轮 40 个请求，撞上限额。
  不丢数据（删便签只认墓碑），是漏和空转。
- **为什么**：`for path in files where remote[path] == nil { … removeItem …; ledger.files[path] = nil }`，默认「列表就是全部」。
- **对方 / 出处**：坚果云官方帮助 https://help.jianguoyun.com/?p=2064 写明单次列目录最多 750 个、要分页；Joplin 论坛同一个坑 discourse.joplinapp.org/t/26222（超过 750 个文件后坚果云同步失败）。
- **修法**：`list` 收到响应头里给的下一页就接着取，拼完再返回。下一页具体放在哪个响应头，官方页没写，要用真账号抓一次包。抓包之前的保底：条数正好 750 时报「列不全」、停下来说明，不往下删。
- **验**：本地假服务器（测试里已有 URLSession 注入）第一次回 750 条带下一页、第二次回剩下的；断言拿全、镜像没被删。

### A4｜P2｜坚果云免费版，三台电脑空闲时就会超限
- **我们**：`KittyTools/Notes/NoteSyncer.swift:121`（`serverInterval = 60`）、`NoteSyncServer.swift:19`（空闲一轮 3 + 2 × 电脑数个 PROPFIND）
- **触发**：三台都连同一个免费账号、都空闲 → 每台每轮 9 次 × 30 轮 × 3 台 = 每半小时 810 次，官方限额 600 → 反复停在「请求太多」，退避 5–30 分钟。
- **为什么**：PLAN 3043 按「限额不公开、约 210 次」算；210 是**一台**的数，两台合起来已是 420；限额其实公开（同上帮助页：免费版每 30 分钟 600 次，付费 1500 次）。
- **修法**：间隔乘上电脑数的一半（3 台以上 2 分钟一轮），或者空闲时先只列 `devices/`，时间戳没变就不往下列。顺手改 PLAN 3043 那句。
- **验**：纯函数算每半小时请求数，1–6 台都应 < 600。

### A5｜P2｜外接盘改名后，右键「移动到 / 复制到」还是旧名字，点了说不在
- **我们**：`KittyToolsFinder/FinderMenu.swift:349–353`，只听 `didMountNotification`、`didUnmountNotification`
- **触发**：盘插着时在访达里给它改名 → 右键「移动到 ▸」仍列旧名 → 点了 App 提示「「旧名」不在了」（`FileMoves` 挡住了，不会误动文件）→ 要重新插拔才好。
- **对方**：RClick 的卷监听三种都听（挂上、推出、改名）。
- **修法**：数组里加 `NSWorkspace.didRenameVolumeNotification`。
- **验**：真机改一次盘名再右键。

### A6｜P2｜右键「压缩为 ▸ 其他格式和选项…」不跟 App 里选的语言
- **我们**：`KittyToolsFinder/FinderMenu.swift:650` 用 `String(localized:)`；别的菜单字都走 `text(...)`（249 行，按 App 选的语言取）。整个文件只有这一处漏。
- **触发**：系统中文、设置 › 通用选英文（或反过来）→ 整个菜单是英文，只有这一项是中文。
- **修法**：换成 `Self.text("其他格式和选项…")`，词条 `Localizable.xcstrings:64` 已有英文。
- **验**：`FinderLinkTests` 本来就读扩展源码，可加一条「`String(localized:` 只出现在 `text` 里」。

---

## B. 需真机确认

### B1｜P1｜外接盘 / DMG / 网络盘里右键可能整个没有 Kitty 的菜单
- **我们**：`KittyToolsFinder/FinderMenu.swift:319–322`，2026-12-21（7d5a2277）起只登记 `/` 和 `/Volumes`，不再登记每个卷的根；提交说明写了「没实测」，已随 0.12.0。
- **可疑处**：RClick 只登记 `/` 时收到 #148、#150、#154（外置盘及其子目录都没菜单），改成登记每个已挂的卷才好。`/Volumes` 是启动盘上的一个文件夹，访达认不认它底下挂着的别的卷，没人证实。
- **PLAN 的退路写反了**：PLAN 2632 说不行就退到「只看 `/`」，那正是 RClick 出问题的写法。
- **更好的退路**：照旧登记每个卷的根，侧边栏图标另外解决：RClick #155 / #158 就是我们用户截图的同一个问题，PR #175 的修法是在**主 App** 的 Info.plist 里声明 `CFBundleIcons › CFBundlePrimaryIcon › CFBundleSymbolName = externaldrive`，访达就画成硬盘符号。我们 Info.plist、PLAN 都没有这个键。代价：所有被看着的根都用这一个符号（DMG、网络盘也画成外接盘）。
- **验**：HANDTEST 4466「侧边栏的盘图标」那几条，U 盘 / DMG / SMB 各右键一次盘根和子文件夹。不行就换成上面的写法再验侧边栏。

### B2｜P2｜App 是另一个管理员装的：更新能换上，但旧的删不掉，之后可能一直更新失败
- **我们**：`KittyTools/App/Updater.swift:1104–1112`（`obstacle` 只看所在文件夹写不写得进）、1115–1170（换完 `try? removeItem(backupURL)`）、`start()` 里启动时再 `try?` 删一次
- **推测**：`/Applications` 对所有管理员可写，但包本身是 A 的、别人不能写。B 更新：能换名、删不掉 A 的文件 → 留下隐藏的 `.Kitty Tools.app.before-update`；下一次更新备份同名，系统要先删它，删不掉就整个失败。失败只进日志，用户看到「没装成」。
- **对方**：Sparkle 判断要不要管理员权限时，**App 包本身和所在文件夹都要可写**（`SUInstallerLauncher.m:339`），还会试能不能改成原来的属主；起因是 #164、#1108。
- **修法**：`obstacle` 里多看一眼 `isWritableFile(atPath: target.path)`，不行就走已有的「没有权限 → 到发布页下载」。一行。
- **验**：两个管理员账户，A 装、B 连更两次。

### B3｜P2｜退出时装好了更新、还没重开 App：第一次点右键动作会没反应
- **我们**：`KittyTools/FinderMenu/FinderLink.swift:351–366`（`SecCodeCheckValidity`）、`App/AppDelegate+Lifecycle.swift:908–911`（对不上只记日志）
- **推测**：旧的扩展进程一直活到新 App 启动才被系统换掉（本机日志：2026-12-24 21:47:05，旧扩展退出和新 App、新扩展起来是同一秒）。空档里点右键：网址由旧扩展发出，但磁盘上已经是新包，系统会判「运行的和磁盘上的不一致」→ 不认 → App 起来了、动作没做、没有任何提示。`FinderMenu/NewFile.swift:27` 的注释说「旧扩展交过来的照认」，和这里相反。
- **对方**：Sparkle 一族更新后都要求旧进程全部退出；Chromium 为同一个原因给运行中的程序留一份克隆来验签。
- **修法**：不放松校验；对不上且发送方像自家扩展时，岛上说一句「刚更新过，再点一次」。
- **验**：开着自动更新，退出让它装上，不重开，直接右键「拷贝路径」，看剪贴板；日志看有没有「网址不是自家访达扩展发来的，没理」。

### B4｜P2｜macOS 26 起切换深浅色 / 图标样式后，启动台图标还是旧样子
- **我们**：`KittyTools/Launchpad/LaunchpadCatalog.swift:185–213`，位图只按「App 包改没改过」判断要不要重画，常驻；全仓库没有听图标样式或外观变化（grep 过）。
- **对方**：LaunchNext #199（日落自动切深色，图标不变，要手动刷新）、#150，修复提交 b0848a27。
- **没证实的一步**：后台取的系统图标在 26 / 27 上是否按当时的图标样式出图；是的话就中。
- **修法**：打开启动台时比一下「外观 + 图标样式」和画那批时的，不一样就留着旧图、后台全部重画（`prewarm` 换尺寸那条路现成）。
- **验**：系统设置 › 外观 图标选「深色」/「自动」，打开启动台 → 切换 → 再打开。

---

## C. 他们做得更好、值得考虑的

1. **便签列表折行后对齐到文字、不回到最左边**（noty #62，已做，1 条需求）。我们 `NoteStyles.swift:631–632` 列表行就是普通段落；`mac-whisker/notes.md:96` 写着「折行没有悬挂缩进（和任务行一致）」，没写原因，也不像是用户拍板过的「不做」。长条目多的人天天看到，要做得连任务行一起。
2. **更新后让系统马上认出新版本**：Sparkle 换完包会更新包的修改时间、保留用户在访达里给 App 加的标签（`SUPlainInstaller.m`）。我们 `ditto --noextattr` + 替换，标签会丢；修改时间旧时程序坞图标可能不刷新。影响小，两行的事。

（没有凑满 6 条：别的功能差异要么已有，要么 PLAN 里拍过板。）

---

## D. 他们踩过、我们已经挡住的

**启动台（LaunchNext）**
- #282 主网格滚轮没阶段：`LaunchpadModel.swift:1450`（只有文件夹漏了，见 A1）
- #275 搜索没结果时 Esc 出不去：`LaunchpadModel.swift:471`
- #263 拖动中格子被拆、收不到松手：`LaunchpadView.swift:86` 最外层另收一份
- #239 #285 把妙控鼠标当触控板：`Shell/Touchpad.swift:241` 按尺寸认
- #267 #280 触发角反复触发：`LaunchpadCorner.swift:183`
- #277 和系统的启动台一起出：`PinchRecognizer.swift:281`
- #181 #220 空文件夹、剩一个的文件夹：`LaunchpadLayout.swift:329–338`
- #123 卸掉一个后面整页往前补：`merged` 保住页边界
- #87 #246 新装的不出现：`Launchpad.swift:525` 目录签名 + 5 分钟重扫
- #188 第一次打开慢：`LaunchpadCatalog.swift:200` 提前画图标
- #271 #268 一个子目录读不了、整次扫描中断：`AppCatalog.swift:37` 起逐目录 `try?`
- #54 #122 #284 检查更新被 GitHub 限流：`Updater.swift:91` 先读静态清单，`:930` 说清是限流

**访达右键（RClick）**
- #61 没选中却把所在文件夹删了、#47 #81 删除没确认：彻底删除必问、默认关
- #160 桌面上新建会弹出访达窗口：`NewFile.swift:209–215`
- #44 #68 新建的 xlsx / docx 打不开：用打进包里的真模板（`NewFile.swift:26`）
- #42 #146 重启后文件夹授权失效：主 App 不开沙盒，动作都在 App 里做
- #126 探测完全磁盘访问时弹框：我们没有这种探测（grep 过）
- #110 扩展不在跑：`FinderMenuTab.swift:129`；#26 #95 系统设置里没有入口：`:467` 给命令
- #37 #55 #86 #90 #104 #105 iCloud、网盘文件夹里没菜单（系统限制）：设置页第一行说明 + `:125` 橙字 + 工具栏按钮
- #124 发布包里扩展没带沙盒：`build-dmg.sh:95` 自检
- #179 两份同时跑：`AppDelegate+Startup.swift:124`
- 撞名覆盖：`FileMoves.swift:97` 不覆盖地改名；跨盘拷完数一遍再删

**更新（Sparkle）**
- #936 #1012 从 DMG 或被系统挪到临时位置运行：`Updater.swift:1104`
- #1476 隔离属性跟过去：`ditto --noextattr`
- #441 替换不完整：换之前、换之后各验一次签，不过就换回来
- #2946 关机途中装更新：原子替换 + 启动时清备份
- #870 #2928 等着装时又出了更新的：`:590` 重查
- #31 #1228 降级：`:1068` 版本号再比构建号
- #1283 换证书后不认：只认团队（`Updater.requirement`）

**便签与同步（noty、Joplin）**
- noty #2 输入法组字时正文被换掉：`NoteSyncer.swift:988` 正在编辑的不换
- noty #60 #64 有序列表重新编号：`NoteTasks.swift:580`
- noty #33 云盘没下载完当成删除：`NoteSyncDisk.swift:5`、`:171`，只删有墓碑的
- noty #48 浮动便签再点不回到最前：一律浮动层级
- noty #58 密钥丢了库打不开：我们不加密，另有每日备份和恢复
- Joplin #883 #3861 #5553 换了位置 / 目录变空就把本机删光：标记核对 + 刹车（`NoteSyncFolder.swift:294`）
- Joplin #5738 #13611 电脑时钟不准引起覆盖和冲突泛滥：看版本钟、不看时间；同一个冲突各台另存的是同一条（`NoteSync.swift:100`）
- Joplin #12272 服务器恢复成旧快照：`NoteSyncFolder.swift:470`
- Joplin #6517 时间戳旧的文件被忽略：按 ETag 比

**登录项、状态栏**
- RClick #176 登录时启动会弹窗口：我们登录启动不弹
- 从 DMG 里打开就登记了登录项：`Settings/GeneralTab.swift` `LaunchAtLogin.isInstalled`
- 拔外接屏后浮动便签跑到屏外 / 回不去：`NoteFloat.swift:284–287` 记着原来那块屏

---

## E. 以后改动前该查的关键词

- **LaunchNext（RoversX/LaunchNext）**：`folder disappear`、`after update`、`external drive`、`wheel` / `scroll`、`gesture` / `trackpad`、`hot corner`、`icon appearance`、`multiple displays`、`search escape`、`new app not showing`
- **RClick（wflixu/RClick）**：`外接` / `external`、`iCloud`、`OneDrive`、`侧边栏` / `sidebar icon`、`不显示` / `not showing`、`权限`、`新建文件`、`升级后`、`桌面`、`删除`
- **Sparkle（sparkle-project/Sparkle）**：`translocation`、`quarantine`、`administrator` / `authorization`、`read-only`、`downgrade`、`install on quit`、`App Management`、`code signing failed`、`relaunch`、`login item`
- **noty（aimen08/noty）**：`IME` / `composition`、`iCloud` / `sync`、`floating level`、`multi monitor`、`list indent`、`renumber`、`export` / `backup`
- **Joplin（laurent22/joplin，只看同步）**：`webdav 429`、`坚果云` / `jianguoyun` / `nutstore`、`conflict`、`sync target empty`、`clock`、`etag`、`resume sync`、`locked`
