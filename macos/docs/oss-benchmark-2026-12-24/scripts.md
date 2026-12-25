# 脚本命令 + 启动器其余部分 + 启动台删 App（第二轮）

> 2026-12-24 对标排查的原始报告，归档只查不改。**修法以同目录 `README.md` 为准**（这里的「最小修法」有的会误伤别处，理由在 `refute.md`）；提到的 `scratchpad/bin/…` 小脚本没进仓库。

- 我们的代码：`仓库根目录`（HEAD bac841c2），下面的路径都在 `macos/KittyTools/` 下。`Launcher/` 41 个文件里读了 40 个，只有界面 `LauncherPanelView.swift` 没通读；`Shell/Subprocess.swift`、`Launchpad/` 删 App 那条路读完；PLAN「脚本命令」一节读完。
- 对标源码：SwiftBar 97f4f87、xbar d624239、SuperCmd 2da7b9e、Pearcleaner 7724df7、hammerspoon f392895。读了各家「起脚本 / 停脚本 / 删 App」那几个文件，没有整个仓库通读。
- issue / PR：SwiftBar、xbar、SuperCmd、Pearcleaner 各看了约 60 条正文（截前几百字），hammerspoon 约 55 条；sol、ueli、Wox 只补漏，约 20 条。看了差异的 PR：SwiftBar #502、#549、#561、#604，SuperCmd #443、#450。
- 只读，没构建我们的工程、没跑单测和探针。小脚本在 `scratchpad/bin/scripts/`，量的数都是 -O、本机、别的会话同时在跑，会偏大。
- 「实测」= 小脚本跑过同样的代码；「走通」= 从入口跟到出错那一行、没在真机复现。

---

## A. 确认有的问题

### A1｜P1｜带回车符、又有长行的脚本输出让整个 App 卡住几秒（自己发现，实测）
- **位置**：`Launcher/ScriptCommand.swift:594–604` `carriageReturns`，关键一行 `:602` `/[^\n\r]*\r+(?=…)/`。用它的有 `clean`（:581，岛上、粘贴、复制、列表）、`ScriptOutput.show` / `showLive`（`Launcher/LauncherModel.swift:168、178`）、`ScriptTerminal.styled`（`Launcher/ScriptTerminal.swift:22`）。都在主线程。
- **触发**：脚本里写 `curl -i https://…`（响应头是 \r\n 结尾），正文是压成一行的 JSON / HTML → 跑完后 App 卡住。全文模式跑着时每有新输出就再算一遍（最多一秒 4 次），Esc、点「停止」都没反应。
- **为什么**：
  1. \r\n 换成 \n 之后已经没有 \r 了，正则照样跑（:595 的判断只看了换之前的）。
  2. `[^\n\r]*\r+` 从长行的每一个字开始都要扫到行尾才知道没有 \r，耗时按行长的平方涨。
- **实测**：一行 5,000 字 0.39 s、10,000 字 1.6 s、20,000 字 7.3 s；\r\n 响应头 + 一行 9.6 KB 的 HTML 3.1–3.5 s。只有 \r、整段没有 \n 的走另一条路，不中。
- **对方**：没有对应的 issue；SwiftBar、xbar、SuperCmd 都不处理 \r。
- **最小修法**：① 换完 \r\n 后再判断一次，没有 \r 就直接返回（一行，`curl -i` 这种就好了）；② 剩下的不用正则：按 \n 分行，行里按 \r 分段，后一段（跳过颜色码）有字就丢掉前一段。我按 ② 写了一份：20 万字 0.04 s、100 万字 0.06 s；和现在的写法随机比 2 万例，12 例不同，都是「\r\r\n」这种，新写法的结果更对。
- **怎么验**：单测加「\r\n 头 + 一行 20 万字」「一行 20 万字中间有 \r」，各要求 0.5 s 内；原有用例照过。

### A2｜P2｜脚本里用 ssh-agent 的 git / ssh 连不上（走通）
- **位置**：`Launcher/ScriptCommand.swift:698` `inheritedKeys = ["HOME", "USER", "LOGNAME", "SHELL", "TMPDIR"]`，没有 `SSH_AUTH_SOCK`。
- **触发**：密钥只在 agent 里（`ssh-add` 加进去的、有密码短语又没写进钥匙串的）→ 终端里 `git pull` 正常，写成脚本命令跑报 `Permission denied (publickey)`。
- **为什么**：系统给每个图形 App 都带了这个变量（`launchctl getenv SSH_AUTH_SOCK` 有值），我们挑变量时漏了。不受影响的：`~/.ssh/config` 写了 `UseKeychain yes` 或 `IdentityAgent`（1Password）的、没密码短语的密钥。
- **对方**：SwiftBar（`RunScript.swift:99`）、xbar（`pkg/plugins/plugin.go` 的 `refresh`）、SuperCmd（`script-command-runner.ts:505`）都把自己的整份环境传下去，所以没有这个问题。xbar #877「从终端打开 xbar 才能用」是同类。
- **拍板**：PLAN「脚本命令」B3 定的是「只给几样」，没讨论过这一个。加它不违背 B3（只是一个 socket 路径，本用户的程序本来就读得到）。
- **最小修法**：`inheritedKeys` 加 `"SSH_AUTH_SOCK"`。读登录 PATH 那一次（`ScriptRunner.swift:123`）用同一张表，跟着就有。
- **怎么验**：脚本里写 `ssh-add -l`，跑出来和终端一样。

### A3｜P2｜全文模式里，curl 的进度条把正文开头盖掉，复制和粘贴出去的也缺一截（自己发现，实测）
- **位置**：`Shell/Subprocess.swift:153–154`（给了 live 时错误输出和标准输出写进同一个文件），接着 `ScriptCommand.carriageReturns` 按 \r 折叠。
- **触发**：全文模式的脚本写 `curl https://…`，不带 `-s`，正文大于约 4 KB → 进度条的 \r 夹在正文中间，它前面的那一段正文被当成「被重画盖掉的」丢了。
- **实测**：7,809 字的 JSON 只剩 3,633 字，第 0–220 条整段没了，也没有任何提示。↩ 粘贴、⌘C 走同一条路。
- **为什么**：终端里进度条盖的是显示，重定向到文件时正文是完整的；我们拿「显示的样子」当了内容。
- **对方**：SwiftBar #255（插件的日志从 stderr 混进菜单）；三家都把两路分开收。
- **拍板**：错误输出并进来、同终端是第三轮 A1 定的（PLAN:2199）。AI 指南已经让人写 `curl -sS`（`ScriptAIGuide.swift:62、125`），所以只中手写的脚本。
- **最小修法**：边跑边看照旧；跑完后的那一份、复制、粘贴只用标准输出，退出码不是 0 时才在后面接错误输出（别的模式现在就是这样，`outputPage` 已经会接）。要分两个文件写，边跑边看时两份各读一截拼起来，先后会不如现在准——这一点要用户点头。
- **怎么验**：单测用 `curl file://` 读一个 8 KB 的单行 JSON，粘贴内容和原文件一样。

### A4｜P2｜书签几千条时，打第二个字卡 0.3–0.9 s（自己发现，实测）
- **位置**：`Launcher/Bookmarks.swift:23–39` `items`（主线程，`LauncherModel+Search.swift:389` 每次搜索调），`:144` `item` 每条转一次拼音。
- **触发**：刚打开 Kitty，或者刚在浏览器里加、删过一条书签 → 呼出启动器打两个字，第二个字卡一下才出来。之后有缓存就不卡。
- **为什么**：缓存按「所有浏览器的文件修改时间」整个认，任何一家动了一条就把全部书签重建一遍，大头是汉字转拼音。
- **实测**：同样做法、中英混着的标题，1,000 条约 0.1 s，3,000 条 0.27 s，1 万条 0.9 s；全是中文的更慢（5 万条 4.2 s）。另外解析 10 万条的 JSON 0.2 s。
- **对方**：ueli #1204（Firefox 书签让 App 白屏）只是同一类场景，原因没写明。
- **最小修法**：重建时留着上一份，网址和标题没变的那条直接拿旧的，只算新的。第一次的那一下，可以挪到主线程外算好再换上（同 `loadHistory` 的做法）。
- **怎么验**：探针量 5,000 条中文书签：第一次、改一条之后各多久。

### A5｜P2｜脚本跑着时合盖，醒来立刻被当成超时停掉（走通）
- **位置**：`Shell/Subprocess.swift:88` `Task.sleep(for: limit)`、`Launcher/ScriptRunner.swift:55、71` `ContinuousClock`。
- **触发**：默认 60 秒超时的脚本跑到第 5 秒合盖，10 分钟后打开 → 脚本刚接着跑就被停掉，岛上说超时。
- **为什么**：这个时钟睡眠时也在走，醒来时早就到点了。
- **对方**：SwiftBar #551 → PR #561（睡过去的时间不算）。录制那一路的 `ScreenRecorder.swift:1093、823` 是同一个原因，见 `findings/recording.md`。
- **最小修法**：两处换成不算睡眠的时钟：`Task.sleep(for: limit, clock: .suspending)`、`SuspendingClock.now`（写法试编过）。`Subprocess` 的别的调用方（识字、更新验签）一起受益。
- **怎么验**：脚本 `sleep 40; echo ok`，超时设 60，跑到一半让电脑睡 2 分钟再唤醒，应该出 ok。

### A6｜P2｜退出或更新 Kitty 时，正在跑的脚本没人管了（走通）
- **位置**：`App/AppDelegate+Lifecycle.swift:796、863`。两处停了读系统日志的子进程（:876），没碰 `launcherModel.runningScripts`。
- **触发**：跑着一个 `@kitty.timeout 0` 的脚本（如 `caffeinate`）→ 退出 Kitty，或装更新重启 → 脚本还在后台跑，超时不再生效；重新打开后岛上没有「停止」，再跑一次会起第二份；结果丢了，临时文件也留着。
- **对方**：SwiftBar 退出时停掉全部插件（`AppDelegate.swift:239、301`），PR #604 又补了「不理 SIGTERM 的一秒后强制结束」。
- **最小修法**：`applicationWillTerminate` 里给每个在跑的脚本发 SIGTERM。跑着长脚本（备份之类）时用户可能不想停，所以更新重启前先看一眼：有脚本在跑就等它，或在岛上说一声。退出时停还是留，要用户定。
- **怎么验**：跑 `sleep 600`，退出 Kitty，`pgrep -fl "sleep 600"` 应该没有。

### A7｜P2｜一个脚本文件夹在断了的网络盘上，所有脚本都不更新，刚打开时一条都没有（走通）
- **位置**：`Launcher/ScriptLibrary.swift:70–91`（`guard task == nil`：上一遍没读完就不起新的）、`:102–107`（几个文件夹一个接一个读，全读完才换上）。
- **触发**：另加了网络盘上的脚本文件夹，盘断了、系统卡在那儿 → 读目录不返回 → 默认文件夹和自带的脚本也出不来，新加的脚本一直不出现，要重开 Kitty。
- **对方**：SwiftBar #312（插件文件夹在网盘上，启动时盘还没挂好）。
- **最小修法**：先读默认文件夹和自带的、马上换上；另加的文件夹各读各的，到了再并进来，没到的留上一次的。
- **怎么验**：单测把「读一个文件夹」换成一个不返回的，别的文件夹照样出来。

### A8｜P2｜后台读完东西后重搜，把刚按的回车丢了（自己发现，走通）
- **位置**：`Launcher/LauncherModel+Search.swift:238–240`（`search()` 一开头清掉 `runsWhenListed`、撤掉正在跑的列表脚本）；会在后台触发它的有 `loadMenu` :502、`loadWindows` :547、`loadHistory` :138、`rescanApps` :90，和 `LauncherModel.swift:387`（快捷指令）。
- **触发**：加了「App 快捷键」插件（或开了浏览历史）→ 呼出后很快打「别名 北京」并按 ↩，脚本还没出结果 → 这时前台 App 的菜单读完了（第一次最多 1 秒）→ 列表脚本从头再跑一遍，出来了也不执行，要再按一次 ↩。
- **为什么**：自己过滤的那种已经处理了（`LauncherModel+Execute.swift:329` 先记下再重搜），普通列表脚本漏了。
- **同一处顺手**：`LauncherModel.swift:387` 不看用户挪没挪过选中，会弹回第一行；`LauncherModel+Search.swift:135` 没看面板还开没开，收起后会把留着的查询里的列表脚本再跑一遍。
- **最小修法**：加一个 `searchAgain()` 给这几处用：没开着就不搜；查询没变时留着 `runsWhenListed`、正在跑的列表脚本和挪过的选中。
- **怎么验**：单测里列表脚本还没回来时按 ↩，再让读菜单的那一次完成，结果到了应该执行第一条、脚本只跑一次。

### A9｜P2｜文件搜索慢的时候，↩ 打开的是上一个词的文件（自己发现，走通）
- **位置**：`Launcher/LauncherModel+Search.swift:876–891`（新结果没到时留着旧的），`LauncherModel+Execute.swift:15` 只挡了路径模式（`pathPending`）。
- **触发**：打「open 报告」出了结果，接着改成「open 合同」马上 ↩ → 打开的是「报告」的第一条。平时窗口只有约 40 ms；Spotlight 正在建索引、或词很宽（`FileSearch.swift` 注释里量过 0.3–2 s）时按得到。
- **拍板**：留着旧结果是定过的（PLAN-10:56，免得闪空），没说这时能不能执行。
- **最小修法**：`request != shownFileRequest` 时 ↩ 先记下，结果到了再执行第一条（同列表脚本）；或者照路径模式响一声。
- **怎么验**：单测换了查询、还没交结果时 `execute`，不应该打开旧的。

### A10｜P2｜同一个 App 开了两份时，「强制退出」可能关错那一份（走通）
- **位置**：`Launcher/SystemControl.swift:134` `runningApplications.first(where: 路径一样)`；列表按路径去重、只出一行（`SystemCommands.swift` `targets`）。
- **触发**：用 `open -n` 或第三方多开工具开了两份同一个 App，第二份卡死了 → 启动器「forcequit」选它 → 先开的那份（好的）被强制结束，没存的东西丢了。
- **对方**：hammerspoon #2946、#3235（两份同一个 App 时认错）。
- **最小修法**：行里带上进程号，按进程号找；两份就列两行，副标题写 PID。
- **怎么验**：`open -n` 开两份「文本编辑」，forcequit 第二份，第一份还在。

### A11｜P2｜输出里多出「(B」（实测）
- **位置**：`Launcher/ScriptCommand.swift:588`、`Launcher/ScriptTerminal.swift:29`，两处的两字节控制码都只认 `ESC` 后面跟 `[@-_]`。
- **触发**：脚本自己设了 `TERM=xterm-256color` 再用 `tput sgr0` 收颜色 → 输出「ESC ( B」，去不掉，显示和粘贴里多出「(B」。没设 TERM 的不中（我们不给 TERM，tput 只会报错）。
- **对方**：SwiftBar #94、#121，一模一样的字样。
- **最小修法**：两处正则各加一种：`ESC` + 中间字节 `[ -/]+` + 结尾 `[0-~]`。
- **怎么验**：单测 `clean("\e[1mTitle\e(B\e[m ok") == "Title ok"`。

### A12｜P2｜中文域名显示成一串百分号（自己发现，实测）
- **位置**：`Launcher/DirectItems.swift:64`、`Launcher/Bookmarks.swift:145`，都是 `url.host()`。
- **触发**：启动器里打「中文.com」→ 第一行标题是「%E4%B8%AD%E6%96%87.com」，打开过以后「常用」里也是。打开的网址本身是对的。
- **为什么**：`host()` 默认给编码后的；写成 `percentEncoded: false` 也不行，给的是「xn--fiq228c.com」（27.3 实测）。
- **最小修法**：显示用 `url.host()?.removingPercentEncoding`。
- **怎么验**：`DirectItems` 单测加一条。

---

## B. 需真机确认

### B1｜P1 候选｜脚本读不了「提醒事项」和「通讯录」，而且不弹授权框
- **位置**：`Config/Info.plist` 有日历、麦克风、摄像头等用途说明，没有 `NSRemindersFullAccessUsageDescription`、`NSContactsUsageDescription`；`Config/KittyTools.entitlements` 也没有 `personal-information.addressbook`。
- **预计**：脚本里用 remindctl、icalBuddy 的待办、自己写的 EventKit 小程序 → 系统把请求算在 Kitty 头上，Kitty 没写说明就直接拒绝，不弹框，系统设置里也不出现 Kitty，用户没有地方能打开。
- **对方**：SwiftBar PR #549（2026-09 合并，在 26.5.1 上复现过「作为子进程就被拒」），起因 #411；xbar #709；hammerspoon #3870、#3803。
- **修法**：Info.plist 加两条说明（中英，写明「你的脚本命令要用时才问」），通讯录另加一条权利。
- **怎么验**：Dev 版跑一条脚本，`swift` 调 `EKEventStore().requestFullAccessToReminders`，看弹不弹框；改完再跑一次。

### B2｜P1 候选｜启动台抖动里点 ✕，App Store 的 App 可能一个都删不掉
- **位置**：`Launchpad/LaunchpadRecycle.swift` 用 `NSWorkspace.recycle`；`LaunchpadCatalog.swift:103` 只给 App Store 装的出 ✕。
- **疑点**：本机三个 App Store 装的 App 都归 `root:wheel`。Pearcleaner #222 里直接移到废纸篓报 513「没有权限」，#7 里走访达的那条路会弹管理员密码、能删掉。`recycle` 属于哪一种没验过：HANDTEST-2026-10 启动台第 9 条没勾。
- **修法（要是真删不掉）**：失败且是没权限时，改让访达删（`tell application "Finder" to delete`，会弹密码；自动化授权的说明我们已经有）。
- **怎么验**：装一个免费的 App Store 小 App，抖动里点 ✕，看是弹密码、直接成，还是岛上说「没能删掉」。标准用户（不是管理员）也试一次；再试一次它开着的时候。

### B3｜P2 候选｜iPhone / iPad App 抖动时没有 ✕
- `LaunchpadCatalog.swift:77` 认 App Store 靠 `Contents/_MASReceipt`；iPhone App 的包是 `Wrapper/` 结构，没有 `Contents`。Pearcleaner #7、#235、#424 都栽在这个结构上。本机没有这种 App。
- **怎么验**：装一个 iPhone App，看有没有 ✕、分类和中文名对不对。

### B4｜P2 候选｜字体菜单很长的 App，排在后面的菜单搜不到
- `AppShortcuts/MenuShortcuts.swift:52、55`：整次 1 秒、一个菜单最多 300 项，按菜单顺序读。排版软件的「字体」子菜单几百上千项，读它就可能用掉大半秒，后面的「窗口」「帮助」没读到，也不说没读完（`MenuSearch.read` 没看 `finished`）。
- **对方**：SuperCmd #669（Illustrator 的「效果」「窗口」菜单搜不到）。
- **修法**：先读完每个菜单的第一层，再回头读子菜单。
- **怎么验**：Illustrator、Word、Pages 里呼出启动器，搜最后一个菜单里的一项。

### B5｜P2 候选｜打「eject」时，断了的网络盘可能卡住 App
- `Launcher/SystemCommands.swift:317` 在主线程列宗卷、读属性。
- **怎么验**：挂一个 SMB 盘，拔网线，打「eject 」看卡不卡。

---

## C. 他们做得更好、值得考虑的

PLAN §10 里按关键词找过，都没有「不做」的决定。

1. **启动台删 App 后，岛上给「撤销」**。启动器的「移到废纸篓」已经有（`LauncherModel+QuickLook.swift:55、92`），启动台只说「已移到废纸篓」。直接用同一个 `putBack`。等 B2 有结论再做：要管理员密码才删掉的放不回来。
2. **空着时按 ↑ 翻出上次打过的话**。SuperCmd #440（2 个赞，3 条评论）和 #441，Wox #1050（17 条评论）。我们收起后 90 秒内会留着上次的查询，之后就没了；空着时按 ↑ 现在是挪选中，要选个键（比如 ⌥↑）。
3. **启动器里卸载 App**。SuperCmd #243、#364，PR #379 已合并。我们没有。Pearcleaner 的教训很明确：按名字找残留文件会误删别的 App 的东西（见 D），所以就算做，也只把 App 本身移到废纸篓。

---

## D. 他们踩过、我们已经挡住的

脚本
- 输出超过 64 KB 就卡死，或后台进程不退就一直等（SwiftBar #313、hammerspoon #3106、xbar #523）→ 输出写临时文件，`Shell/Subprocess.swift:44、151`
- 中文被切成半个字（SwiftBar PR #502）→ `Subprocess.swift:208`
- 输出太多，内存涨到几 GB（SwiftBar #605、xbar #629、SuperCmd #560）→ 1 MB 上限、4 倍就停，`ScriptRunner.swift:33`、`Subprocess.swift:110`
- 停不掉不理 SIGTERM 的脚本（SwiftBar #604）→ `Subprocess.swift:34`
- 找不到 Homebrew 的命令（SwiftBar #77、#79、#307，xbar #36、#207、#531，hammerspoon #3599）→ 读登录 shell 的 PATH，再补 `/opt/homebrew/bin` 和 `/usr/local/bin`，`ScriptCommand.swift:673`
- `.zshrc` 里打印的东西混进 PATH（SwiftBar #176、#269、#407）→ `ScriptCommand.swift:685`
- 没有 LANG，中文乱码（xbar #141、#146、#369）→ `ScriptCommand.swift:720`
- 参数里有空格、引号、$ 就坏（SwiftBar #53、#366、#426，xbar #165、#399、#407、#786，hammerspoon #3701）→ 参数直接交给程序、不拼命令行，`ScriptRunner.swift:58`
- 没有可执行权限、不认第一行的解释器（SwiftBar #163，xbar #694、#721，sol #303）→ `ScriptRunner.swift:53`
- 文件夹、说明文件被当成脚本跑（xbar #189、#651，SwiftBar #115、#141）→ `ScriptLibrary.swift:104–125`
- 相对路径找不到旁边的文件（SwiftBar #378、xbar #280）→ 工作目录是脚本所在文件夹，`ScriptRunner.swift:61`
- 同一个脚本连按跑好几份（xbar #456）→ `LauncherModel+Scripts.swift:28`
- 跑完结果一闪就没（SuperCmd #436）→ 岛上带「看输出」，`LauncherModel+Scripts.swift` 的 `deliver`
- 脚本往自己的窗口里发键（SuperCmd PR #450）→ 先收起再跑，`LauncherModel+Scripts.swift:39`

启动器
- 文件搜索进去出不来（sol #154、#233）→ Esc 先清空、再收起；90 秒后不留
- 搜索词里的 # 没转码（Wox #4360、hammerspoon #2398）→ `WebSearch.swift:202`
- 关掉 Spotlight 就没有 App（Pearcleaner #628）→ 直接读应用程序文件夹，`AppCatalog`
- 找不到时一两秒才返回（hammerspoon #3450、#3654）→ 按路径认 App，不按名字找
- 「WeChat」对上别的同名前缀 App（hammerspoon #3447）→ 同上
- 呼出时切英文输入（SuperCmd #662）→ 已有，设置 › 启动器「呼出时切到英文输入法」，`Shell/CommandTextField.swift:228`
- 时区换算（SuperCmd #632）→ `TimeQuery.swift`；推出全部磁盘（#624）→ `ejectall`；最近的文件（#299）→ 单打「open」
- 收藏里的文件看一眼会不会弹授权框 → 不会：只看在不在（stat）不触发，归档 PLAN-batches-2026-10:48 实测过

删 App
- 连带删了别的 App 的文件（Pearcleaner #8、#144、#170、#199、#280、#571、#616、#618）→ 只动 App 本身
- 删没删成都从列表里拿掉（Pearcleaner #48、#91、#179）→ 成了才改布局，`Launchpad.swift` 的 `delete`
- 系统 App 也能点删（Pearcleaner #37）→ `LaunchpadCatalog.swift:77`
- 撤销时盖掉同名的（Pearcleaner PR #634）→ `FileMoves.rename`，原处有同名就报错

---

## E. 以后改动前该查的关键词

- **SwiftBar**：stderr、PATH、login shell、stale / wake、terminate、streamable、ANSI、utf8、permissions
- **xbar**：environment、param quotes、shebang、terminal=false、high memory、refresh crash、plugin folder
- **SuperCmd**：script command、menu item search、IME、uninstall、app discovery、hide window、recent
- **hammerspoon**：hs.task blocks、hs.execute environment、launchOrFocus、calendar / reminders permission、two instances
- **Pearcleaner**：App Store、admin / 513、iOS app / Wrapper、unrelated files、undo、password dialog
- **sol / ueli / Wox**：file search stuck、bookmarks crash、url encode、calculator comma、拼音、last command

---

## F. 对第一轮的更正

- `findings/launcher.md` D 节「停不掉的 1 秒后强制结束」只说对一半：
  - 停止 / 超时时，脚本起的子进程也会一起收到 SIGTERM（实测：`terminate()` 后孙进程也没了）。所以 `ScriptRunner.swift:6` 的 ponytail 注释「它起的子进程可能留着跑完」不准，可以改掉。
  - 1 秒后的强制结束（`Subprocess.swift:40`）只杀脚本自己。脚本和子进程都不理 SIGTERM 时，子进程会留下。改成 `kill(-pid, SIGKILL)` 就全收（子进程自成一组，实测）。很少见，不单列。
