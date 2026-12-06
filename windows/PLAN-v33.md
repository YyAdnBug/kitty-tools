# Kitty Tools Windows 版：第三十三版方案（插件「资源管理器右键」）

2026-12-06。用户：「继续查找，继续对齐 macOS，直至全部完成。你可以开启多个会话」；之后在拍板页 https://claude.ai/artifact/DD9ngF2bzEQUBYPwsSm542 选了「全部按推荐」，
其中 **D2 = A**：把 mac 的「访达右键」插件做成 Windows 的「资源管理器右键」插件——经典右键菜单（Win11 在「显示更多选项」里）放这些项，压缩解压用系统自带的 tar；
Win11 的新菜单要打包签名，先不做。

**状态：审查方在 Mac 上写完了，一行没编译、没跑单测、没上机**；Windows 这边核验（编译、单测、手测 2510–2569）。交接在 `REVIEW.md`「PLAN-v33」（R146–R153），
进 0.6.0（还没发布；版本号不改，更新日志在本页末尾，主会话收进 `changelog.json`）。起点是 `claude/win-align-fc540b`（`47ef3ab6`，PLAN-v29–v31）。

## 0. 对照的 mac

`git log origin/macos -- macos/KittyTools/FinderMenu macos/KittyToolsFinder`：0.8.0 `1407f417`（扩展、拷贝路径）`8eb2fb05`（新建文件）`b1157adb`（建好进入改名、叫法）
`f737577a`（拷贝名称、移动 / 复制到）`dbf48b7e`（压缩、解压到这里）`a066b445` `5f1c6936` `7a4f66ef`（说原因、不丢东西）`9e06e60a`（进度条）；
0.9.0 `c3328f29`（RAR）`0343343c` `ac910a3d` `3c8da2fa`（压缩时跳过）；0.10.0 `38eaacb1`（TAR.GZ）`61de1774`（撞名、放不下、解压后移到废纸篓、撤销）`117dba19`（拷贝图中文字）
`bef7c947`（工具栏按钮）；0.10.1 `cfde4812`（⌘X ⌘V）；0.10.4 `d074953d` `2970faa2` `4cbe71b3`（更多格式、其他格式和选项、密码、压完移走原件）。
最终样子：`origin/macos` 的 `FinderMenu/`（`Archives.swift`、`CompressOptions.swift`、`FileMoves.swift`、`FinderLink.swift`、`FinderMenuItem.swift`、`NewFile.swift`）、
`KittyToolsFinder/FinderMenu.swift`、`Settings/FinderMenuTab.swift`、`Settings/CompressSkipPage.swift`；偏好键 `Storage/Prefs.swift` 的 `finderMenu*` / `finderCompress*`，设置项 id `finderMenu.*`。

## 1. 清单

规模：小 = 一两天以内；中 = 一批里的一块。

### 菜单和收请求（M）

| # | mac 做了什么 | Windows 现在 | 怎么做 | 规模 |
|---|---|---|---|---|
| M1 | 访达扩展（FinderSync）在右键第一层加几项，能收进一个「Kitty Tools ▸」；要用户去系统设置打开扩展 | 没有 | 经典右键菜单的静态动词：HKCU\Software\Classes 下 `*\shell`（文件）、`Directory\shell`（文件夹）、`Directory\Background\shell`（空白处）各一个级联「Kitty Tools」（`MUIVerb` + 空的 `SubCommands` + 下一层 `shell`，「压缩为」再套一层；键名 = `Paths.RunValueName`，Dev 版另一套）。插件添加时写、移除时删干净、卸载时删；exe 换了地方重写。不要管理员、不要授权 | 中 |
| M2 | 点了用 App 的网址把动作交给常驻的 App（带凭证），App 没开会被打开 | 没有 | 命令行 `KittyTools.exe --explorer 动作 "%1"`（空白处 `"%V"`）。在跑的那份经单实例管道收（第一行 `explorer`、动作、每行一个路径）；没在跑就照常起来、外壳起好后自己做 | 小 |
| M3 | 选了几样一次交过来（一次最多 2000） | 没有 | 命令行动词每样起一个进程（文档没有一次交几样的写法）：都转给在跑的那份，**攒 0.3 秒**（上一个转来后这么久没有新的）合成一批；`MultiSelectModel = Player`（不写的话超过 15 样菜单就没了，Player 上限 100） | 小 |
| M4 | 按类型才出的项：拷贝图中文字（都是图片）、解压（都是压缩包） | 没有 | `AppliesTo`（高级查询语法 `System.FileExtension:=".png" OR …`）；解压认的扩展名跟着这台电脑的 tar（M5）。App 那边再筛一遍（不是图片、不是包的说一声） | 小 |
| M5 | 系统 tar（bsdtar 3.5.3）能写 zip、7z、tar.*、iso | 没有 | App 起来问一次 `tar --version`：Windows 10 是 3.3.2、只带 zlib（ZIP、TAR、TAR.GZ、ISO）；Windows 11 带 liblzma、bz2lib、libzstd（多 7Z、TAR.XZ、TAR.BZ2，能解 TAR.ZST）。菜单的格式、对话框的格式、「解压」认的扩展名都按它 | 小 |

### 动作（A）

| # | mac 做了什么 | Windows 现在 | 怎么做 | 规模 |
|---|---|---|---|---|
| A1 | 拷贝路径 / 名称（几样一行一个，刘海岛说一声，记进剪贴板历史） | 资源管理器自己的「复制为路径」带引号 | 同 mac：不加引号、一行一个；记进剪贴板历史，底部提示「已拷贝路径」「已拷贝名称」 | 小 |
| A2 | 新建文件 ▸（五种自带、模板、自定义后缀、从剪贴板新建），建好选中、改名 | 系统「新建」有文本文档 | 只做「新建文本文件」（`文本文件.txt`，重名「 (2)」），建好用 `SHOpenFolderAndSelectItems(OFASI_EDIT)` 选中进改名 | 小 |
| A3 | 拷贝图中文字（先认码） | 没有 | 走现有识字（`OcrService`）：一张图先认码，几张图的字按顺序接起来 | 小 |
| A4 | 移动到 ▸ / 复制到 ▸（常用文件夹 + 选择文件夹…），不覆盖、跨盘先拷到临时名、停得住，做完带撤销 | 没有 | 点了弹系统的选文件夹框；同 mac 的「不丢东西」：重名「 (2)」、同盘改名、跨盘先拷到「.kitty-…」再落正式名字、停了只删临时名、原件删不掉照实说；联接点 / 符号链接不跟进去。进度、停止、「撤销」（移动的挪回原处，复制的把复制出来的移到回收站）在底部提示上 | 中 |
| A5 | 压缩为 ▸ ZIP / 7Z / TAR.GZ / 其他格式和选项…；不同文件夹同名的不打；跳过 Mac 杂文件；「压缩时跳过」 | 没有 | 同 mac（Core `TarArchives`）：名字、跳过（自己走目录找出确切路径交给 tar -X，不用 --exclude 的通配）、先打成 ASCII 临时名再落正式名字；7Z 只在 tar 带 liblzma 时出 | 中 |
| A6 | 其他格式和选项…：格式、级别、ZIP / DMG 密码、分别压缩、压完移走原件（先检查） | 没有 | 小窗口 + 对话框：格式（这台电脑写得了的）、级别、分别压缩、压完把原件移到回收站（先解到标准输出检查一遍；有跳过的不移）。**不给密码**（§2 第 4 条） | 小 |
| A7 | 解压到这里 / 解压到…（⌥）：先解进隐藏临时文件夹，一样放旁边、几样放进同名文件夹；带密码的问；放不下给「放到下载」「选择位置…」；解完可移到废纸篓 | 没有 | 同 mac；「解压到…」直接是菜单里一项（静态菜单看不了 Alt）。另外把包的「来自网络」标记（Zone.Identifier）写到解出来的每个文件上 | 中 |
| A8 | 进度、停止在刘海岛上；超过 1 秒才挂 | — | 底部提示（`NoticeHost.ShowProgress`）；一条队（`ExplorerQueue`）；进度看 tar 进程读了多少字节（`GetProcessIoCounters`） | 小 |

### 设置（S）

| # | 做了什么 |
|---|---|
| S1 | `Shell/Feature.cs`：`Feature.FinderMenu`（键 `finderMenu`，同 mac 排在保持唤醒前面）、一句话、后台、启动器里的词；全部插件里一张卡，石板蓝色块，图标 `icons/feature/kitty.finder.menu.svg`（从 mac 拷来、重新生成 `FeatureIcons.cs`） |
| S2 | 设置 › 资源管理器右键（`Settings/SettingsWindow.ExplorerMenu.cs`）：「资源管理器右键」（在哪右键、系统自带的 tar 能做什么）、「新建文件」「拷贝」「整理文件」「压缩和解压」每项一个开关、「压缩时跳过 ›」子页（常见的两组开关 + 另外跳过的列表）、「解压后把压缩包移到回收站」、移除插件 |
| S3 | 设置键照 mac：`finderMenuNewFile` `…CopyPath` `…CopyName` `…CopyText` `…Transfer` `…Compress` `…Extract`（默认都开，同 mac defaultOn）、`finderCompressSkip`（默认空）、`finderTrashAfterExtract`（默认关）**和 mac 同步**（Shared +9，并进 v30–v35 之后 116）、跟着导出导入；添没添加留在本机（mac `syncsAddition` = false）；「其他格式和选项…」上次选的三样是这台电脑的，不导出不同步 |
| S4 | `SettingsIndex`：页 `finderMenu`、子页 `skip`，行 `finderMenu.menu` / `newFile` / `copy` / `organize` / `archive` / `skip`（id 同 mac，Windows 没有的三组不登记） |

## 2. 替用户定的

1. **只有经典右键菜单**：Windows 11 第一层的新菜单要 IExplorerCommand + 稀疏包（打包签名），不做；Win11 上在「显示更多选项」（Shift + F10、按住 Shift 右键）里。
2. **多选每样一个进程、攒 0.3 秒合一批**（不是 COM 的 DropTarget：AOT 下要自己写 COM 服务器、注册 CLSID）：`MultiSelectModel = Player`，一次最多 100 样（系统给命令行动词的上限）。
   攒批按「上一个转来后 0.3 秒没有新的」算；机器很卡、几个进程隔得久时会拆成两批（`ponytail:`，看到再放宽）。
3. **级联子菜单的写法用 `SubCommands = ""` + 下一层 `shell`**（Windows 7 起大家都这么写；文档里的 `ExtendedSubCommandsKey` 写法自相矛盾，见 REVIEW R146）。
4. **ZIP 不能设密码**：Windows 10 / 11 自带的 tar 版本行里都没有加密库（libarchive 的 AES 要它；3.8 起的版本行里有 `cng/`），7z 收了密码却不加密（mac 实测）。
   系统 tar 哪天带了加密库再加（版本行里认 `cng/`）。解压带密码的 zip 照问（ZipCrypto tar 自己解，AES 的没有加密库会说解不开）。
5. **格式按这台电脑的 tar 来**：Windows 10 只有 ZIP、TAR.GZ、TAR、ISO（7Z、TAR.XZ、TAR.BZ2 不出，「解压」不认 .7z / .xz / .bz2 / .zst）；没有 DMG（Mac 的）、没有单个文件的 .gz / .xz 解压（系统 tar 只认包）。
6. **重名加「 (2)」**（Windows 资源管理器的写法；mac 是「 2」）：`文本文件 (2).txt`、`资料 (2).tar.gz`、`归档 (2).zip`。
7. **新建文件只有「新建文本文件」**：系统「新建」里已经有 Word / Excel / 文件夹；mac 的模板文件夹、自定义后缀、从剪贴板新建先不做。
8. **移动到 / 复制到点了直接弹选文件夹框**：静态菜单列不出常用文件夹（列也行：写注册表时一起写，但要跟着设置、最近选过的重写）；mac 的常用文件夹、最近 3 个先不做。
9. **「解压到…」是菜单里单独一项**（mac 按住 ⌥ 换）：静态菜单看不了修饰键。
10. **解出来的文件带上「来自网络」的标记**（Zone.Identifier）：资源管理器自己解 zip 就这么做；系统 tar 不管，不写的话包里的程序打开时不再有 SmartScreen 的提醒。
11. **文件名受系统代码页限制**：系统 tar 按 ANSI 代码页读命令行和清单（中文系统是 936），代码页里没有的字（emoji、别的语言的字）传不进去：选中的名字带这种字时说「先改个名」；
    「压缩时跳过」里带这种字的路径照压不跳。tar 的当前目录用进程的工作目录给、压缩包先落 ASCII 临时名，命令行里只剩选中的那几样的名字。（Windows 那边实测 tar 认 Unicode 的话把这道检查拿掉，REVIEW R149。）
12. **mac 的这几项 Windows 不做**：剪切 / 粘贴（资源管理器自己有）、⌘X ⌘V、发送替身到桌面（「发送到 › 桌面快捷方式」）、修复乱码文件名、切换隐藏文件、隐藏 / 扩展名（资源管理器「查看」里有）、
    拷贝哈希、彻底删除（Shift + Delete）、在 App 中打开（Win11 自己有「在终端中打开」）、转文字（Windows 没有这个插件）、工具栏按钮（资源管理器没有给扩展的工具栏）。设置里没有对应的几组。
13. **只差大小写的两份解出来只剩后一个**（mac 另存一份「 2」）：NTFS 不分大小写，tar 照样说成功；`ponytail:`，有人碰到再做。
14. **截图自检（`--ui-snapshots`）没加这一页**：拍的时候要添加插件，会真的写一次右键菜单。手动截图（设置 › 插件 › 资源管理器右键）。

## 3. 没做的

- Win11 新菜单（§2 第 1 条）；mac 那几项（§2 第 12 条）；ZIP 密码（§2 第 4 条）。
- 新功能标记（WhatsNew）：没挂，主会话发版时挑。

## 4. 更新日志（主会话收进 `changelog.json` 的 0.6.0）

```json
{ "type": "feat", "text": "新插件「资源管理器右键」：在资源管理器里右键多一项「Kitty Tools」（Windows 11 在「显示更多选项」里）：拷贝路径和名称、新建文本文件、拷贝图中文字、移动到 / 复制到（能撤销）、压缩为 ZIP / TAR.GZ（Windows 11 还有 7Z 等更多格式）和解压到这里；压缩时能跳过 node_modules 这类文件夹，压完能把原件移到回收站；进度和停止在底部提示上" }
```

summary 里可以加一句：「新插件资源管理器右键」。
