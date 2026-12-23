# A2 启动器、翻译（mac 0.12.0 → Windows）

**怎么读这份**：mac 一律指提交 `f50c5fbe`（= 0.12.0），代码路径省掉 `macos/KittyTools/`；Windows 指分支 `claude/win-v47-launch` 切出来时的样子（`d20f762e`），
路径省掉 `KittyTools/`（App 工程）或写全 `KittyTools.Core/`。「更新日志」指 `changelog.json` 0.12.0 那 96 条的序号。
字号换算照旧（mac 11 / 13 / 15 / 20 / 28 / 等宽 12 → `Theme.Size` 的 12 / 14 / 16 / 20 / 28 / 12）；间距、圆角、色块大小照 mac 的数。
每一条的写法：mac 是什么样（逐个细节）→ Windows 现在 → 怎么做。细节号（L1.1、T3.5……）给 `PLAN-v49.md` §7 的核对表用。

**读了哪些**：`2f411010..f50c5fbe` 里动过 `Launcher/`、`Translate/`、`Screenshot/TranslationCard.swift`、设置 › 启动器 / 翻译的提交：
`19290123`（界面做减法第一批：A4 A5 C2）、`d46bb93a`（第二批：六种颜色、六档字号，底子已由主会话接好）、`fee00e1d`（搜索范围，#107）、`c0771178` `af032137` `4de580a6`（打字性能；搜窗口归 windows 块）、
`dede4f33`（阿里云翻译）、`f1cd7768`（盖回原图、单词走浮窗、新装默认）、`c8e486a1`（盖回字号）、`8598600b`（日志第 3 批里启动器和翻译那几行）、
`55c4f8d8`（服务列表收成一行，归 settings 块）、`9f27f97a`（系统翻译写明离线，Windows 没有系统翻译）、`dba10978` `cc797303`（SwiftUI 的重画，见 §三）；
规矩读了 `mac-translate/rule.md`、`mac-whisker/launcher.md`、`translate.md`，拍板读了 `macos/PLAN.md`「界面做减法」「文件搜索」「盖回：macOS 27.3 的行框」「阿里云」几节，手测读了 `HANDTEST.md` 对应的几批。

---

## 一、启动器

### L1 不逐行写「应用」，底栏左边平时空着（更新日志 88，`19290123` A4）

- **mac**（`Launcher/LauncherPanelView.swift`）
  - L1.1 App 行右边**不写种类**（`Text(item.kind == .app ? "" : item.kindTitle)`）：App 是默认情况，整列「应用」等于没说。命令、网址、文件、系统、脚本、计算、进程、片段……照旧写。
  - L1.2 读屏照旧念「标题, 应用」（`accessibilityLabel`）；键盘换选中时的播报也照旧带种类（`kindTitle` 没删）。
  - L1.3 按住 ⌘ 150 ms：App 行照样换成 ⌘1–9 键帽（空的那格换键帽，每行错开 15 ms）。
  - L1.4 底栏左边**平时空着**：原来的「种类色块 + 种类」整个删掉（`familySymbol` 也删了）。只在这几种情况有东西：就地提示（「✓ 已加入收藏」、上膛说明、「移除常用」带撤销）、多选的「已选 N 个」+「取消 Esc」、有新版本时「更新到 x」（就地提示出来时让开）、脚本确认页 / 输出页（色块 + 「从网上下载的脚本」/「脚本输出」照旧）。
  - L1.5 底栏右边不变：主动作 ↩（强调色实心键帽；等确认时危险色；参数没填够时次要色）、「操作 ⌘K」；多选时主动作换成批量的。
  - L1.6 底栏高 36、左右 16、字号 caption、顶上发丝线，都没变。空搜索框一行都没有时（isBare）连底栏一起收掉，没变。
- **Windows 现在**：`Launcher/LauncherRowView.cs` 每行右边写 `context.KindName`（App 写「应用」）；`Launcher/LauncherPanel.xaml.cs` 的 `UpdateFooter` 每次画种类色块 + 种类名（`Footer.Status = KindName(item)`）；读屏名带种类。
- **怎么做**：行里 App 的种类给空串（读屏名照旧用 `KindName`）；`UpdateFooter` 的平常一支不再画色块、不写种类；就地提示、多选、更新、脚本页照旧。`PanelFooter` 的状态字空着时要连它占的间距一起收，「更新到 x」才贴着左边线。

### L2 搜索范围：另加文件夹、外接盘（更新日志 17，`fee00e1d`，issue #107）

- **mac**（`Launcher/FileSearch.swift`、`Settings/FileScopePage.swift`、`Settings/LauncherTab.swift`、`Settings/SettingsIndex.swift`）
  - L2.1 偏好 `Prefs.launcherFileFolders`：绝对路径数组、按加的先后；**不注册默认值**——不导出、不同步（路径跟着这台电脑），默认一个都没有。清空时把键整个删掉。
  - L2.2 查询范围 `scopes(home, folders, mounted)`：主目录打头；`/Volumes/X` 下的 X 没挂着就跳过；已在别的范围里的不重复加；盖住别的范围的换掉它们（加了 `/Users` 就只剩 `/Users`）。连没连着**只比挂载表、不碰盘**，在 Spotlight 的队列上算。
  - L2.3 滤结果 `isExcluded(path, home, folders)`：按**最深的那个范围**算；落在主目录里的照旧滤 `~/Library`（iCloud 云盘、第三方云盘除外），落在另加的文件夹里只滤 `excludedFolders`（node_modules、build、dist、target、out……，不含最后一段）；范围自己那一层不算结果；不在任何范围里的滤掉。
  - L2.4 哪些搜索用它：`open 词`、`find 词`、空格开头，和只打关键词 / 一个空格时的「最近打开和下载的文件」。
  - L2.5 设置 › 启动器「文件搜索」一组，权限那一行下面多一行推进行「搜索范围 ›」，行尾「只搜主目录」/「主目录和另加的 N 个文件夹」（英文单复数）。
  - L2.6 子页（`SubpageForm`）：页头那一句 = 行尾同一句。一节列表，组标题「另外搜这些文件夹」+ ⓘ，标题右边「＋ −」；「−」没选中时灰；「＋」提示「添加文件夹」、「−」提示「移除所选的文件夹」；⌫ 删选中的。
  - L2.7 空的时候一行灰字「没有另加的文件夹」。
  - L2.8 每行 28 高：盘 / 文件夹符号（次要色，格子宽 16）、名字（路径最后一段）、路径（次要色、`~` 缩写、中间截断）；那块盘没挂着时路径后面写「（未连接）」；悬停全路径；整行合成一个读屏元素。
  - L2.9 「＋」的打开面板：只能选文件夹、可多选、从 `/Volumes` 开始、按钮「添加」、说明「选中的文件夹连同子文件夹都会被搜到」；已经在名单里的不重复加。加的那一刻在主线程外读一下（让系统当场问「可移除的宗卷」授权）。
  - L2.10 组脚注：「添加外接盘上的文件夹时，系统可能会问一次能不能访问。」（mac 的授权，Windows 没有。）
  - L2.11 挂上 / 推出盘时重读挂载表，「（未连接）」当场变。
  - L2.12 ⓘ：「「open」「find」和空格开头的文件搜索也搜这些文件夹和它们的子文件夹。node_modules、build 这类目录照旧不搜。盘没连接时跳过。外接盘要被 Spotlight 建了索引才搜得到。」
  - L2.13 一个都没搜到时那一行（「打开 Spotlight 设置」）的副标题：「搜的是主目录和设置里另加的文件夹，不含 build、dist 这类目录」。
  - L2.14 设置搜索登记两条：`launcher.fileScope`「搜索范围」词「文件搜索,搜文件,范围」（在启动器页外面）；`launcher.fileFolders`「另外搜这些文件夹」词「外接盘,移动硬盘,外置硬盘,固态硬盘,U 盘,/Volumes,自定义目录,搜索目录,搜索范围,文件搜索,搜文件」（在子页里）。单测：搜「外接盘」「/Volumes」「自定义目录」第一条都是后者。
  - L2.15 单测期望值（`FileSearchTests`）：
    - `isExcluded`，folders = [`/Volumes/SSD`、`/Volumes/Work Disk/Projects`、`~/Library/Notes`]：留 `/Volumes/SSD/a.pdf`、`/Volumes/SSD/deep/er/b.md`、`/Volumes/Work Disk/Projects/x/build`（最后一段不算）、`~/Library/Notes/n.txt`、`~/Downloads/a.dmg`；
      滤 `/Volumes/SSD` 自己、`/Volumes/SSD/app/node_modules/x.js`、`/Volumes/Work Disk/other.txt`、`/Volumes/SSD2/a.pdf`、`~/Library/Caches/x.db`、`/Applications/Safari.app`、`~/Library/Notes/build/x.o`；另加「/」时主目录里仍按主目录的规矩。
    - `scopes`：挂着 SSD，[`/Volumes/SSD/Work`、`/Volumes/Gone/x`、`~/Code`、`/Users/Shared`] → [主目录、`/Volumes/SSD/Work`、`/Users/Shared`]；[`/Volumes/SSD/Work`、`/Volumes/SSD`] → [主目录、`/Volumes/SSD`]；[`/Users`] → [`/Users`]。
- **Windows 现在**（`Launcher/LookupServices.cs` `FileSearch`、`KittyTools.Core/FileSearchFilter.cs`、`FileSearchHints.cs`、`Launcher/SearchIndexStatus.cs`）：和 mac 的起点不一样——**本来就搜整个系统索引**，开着 Everything 时搜全部本地盘。
  索引那条路对不在索引里的常用文件夹（桌面、下载、文稿……）限时扫一遍；每条结果过 `FileSearchFilter.IsExcluded`（系统目录、AppData、ProgramData、隐藏目录、依赖目录）。
  所以缺的只有两种：① 不在索引里的位置（外接盘、网络盘、没让系统索引的本地盘；Everything 也不收网络盘和 FAT 盘）；② 被「系统目录」规则挡掉的（`Program Files`、`ProgramData`、`AppData` 里的）。
- **怎么做**
  - 名单 `LauncherFileFolders`（键名照 mac），只留这台电脑：不进导出、不进同步（`SettingsSyncTests` 条数不变）。
  - 纯函数放 `KittyTools.Core/FileScope.cs`：`IsConnected`（盘符比连着的盘的名单、网络路径 `\\server\share` 算连着、不碰盘）、`Scopes`（去重、去没连着的、父文件夹换掉子文件夹）、`Root`（最深的那个范围）；`FileSearchFilter.IsExcluded` 多收一份名单：落在另加的文件夹里的只滤依赖目录。
  - 查询：索引 / Everything 照旧先查；另加的文件夹里**不在索引里的**（或索引用不了、Everything 没开时的全部）在线程池里限时限量扫，单独计时、能取消，卡住的网络盘不拖累索引那份结果。
  - 设置那一行和「建了索引的位置」摆在一起；行尾那一句按 Windows 的实情写（见 `PLAN-v49.md` §2）。

### L3 打字性能（`c0771178`、`af032137`，`4de580a6` 里的一部分）

- **mac**：0.11.0 用户说「打字会卡顿，之前不会」。三处根因 + 两处热点：
  - L3.1 第一次打够两个字时现算全部设置项的搜索词（折叠、拼音、另一种语言），1.4 s。→ 开机闲下来（预热）先算好；设置搜索框、启动器共用一份。
  - L3.2 读另一种语言那一份每次都把整张英文表重读一遍（Foundation 的毛病）。→ 查缓存着的表。
  - L3.3 每打一个字扫一遍设置项约 20 ms（每行每档各折叠一次、忽略大小写地比）。→ 标题、搜索词折好存着，前三档直接比折过的；第 4 档要的「标题里的字」先算好。
  - L3.4 查询在每一项上各折一遍、切一遍词。→ 每次按键只做一次（`LauncherMatch.Query { whole, tokens }`），`rank`、设置项、菜单项共用。
  - L3.5 `tier` 先看名字里有没有这个词，有了再切词看是不是词首（绝大多数名字没有，不用切）；找子串按 UTF-8 字节比（Swift 的 `String.contains` 慢）。
  - L3.6 改高度的动画：原来「连着打」（两个字隔得近）才不动画，慢慢打、输入法上字时每个字都起一段、动画的每一帧把面板重排一遍。→ **打字引起的一律直接到位**：离上一个字不到 0.2 s 就算打字引起的（第一个字、慢慢打的都算），⌘K 开着也一样；后来才到的结果（文件、菜单项、汇率）照旧动画。
    单测：`isTyping(100, now: 100)`、`(100, 100 + 间隔/2)` 为真；`(100, 100 + 间隔)`、`(0, 100)` 为假。
  - L3.7 子串比较的对照表（`byteContains` 和 `String.contains` 一样）：names = [visual studio code, 系统设置, xitongshezhi, cafe, 空串, ａｂｃ] × parts = [studio, code, 设置, 系统设, shez, zz, 空串, Café, ＡＢ, e]。
- **Windows 现在**：英文表是进程里的字典，L3.2 没有；字符串是 UTF-16、`Contains(…, Ordinal)` 本来就是按码元比，L3.5 后半不用做。其余**都有同样的毛病**，还多两处自己的：
  - `KittyTools.Core/LauncherMatch.Score` 每项折一遍查询、切一遍词；`Tier` 先切词再看有没有；`LauncherUsage.Boost` 每项再折一遍查询。
  - `KittyTools.Core/SettingsIndex` 的 `Rank`、`Loosely`、`AppearsInOrder`、`Probe` 每项每次现算（折叠、拼音、中英两份）。
  - `Launcher/LauncherActions.Items()` 每打一个字把五十来条内置动作整张重建一遍（每条要算中英两份名字、拼音、缩写）；`Launcher/SettingsPages` 同样。
  - `LauncherModel.UsedLocations` 每打一个字对每个用过的路径 `Directory.Exists`（在界面线程上：外接盘休眠、网络盘断了要等几秒）。
  - `LauncherPanel.xaml.cs` 的 `AnimatesHeight` 还是「连着打才不动画」。
- **怎么做**：逐个照做，见 `PLAN-v49.md` §1；单测配 `LauncherQuery` 和「折好的和原来的结果一样」。

### L4 字号和颜色（`d46bb93a` A6，更新日志 91 92）

- L4.1 mac 现在每个字（`LauncherPanelView.swift`）：搜索框 heading 20；行标题 title 15 medium；副标题 body 13；种类 caption 11；分组标题 caption 11 semibold；底栏 caption 11；
  计算结果 figure 28 semibold rounded、算式 body 13 等宽、按住修饰键时的说明 body 13；出错那一行 body 13；空结果 body 13；脚本页标题 title 15 medium、小字和说明 caption 11、正文 code 12 等宽；⌘Y 预览没东西时 body 13。
- L4.2 行里的箭头 11 semibold、勾选圆 15、种类色块 24：是符号，不归六档管。
- L4.3 分组标题、种类的灰是 `metaText`（`Shell/Style.swift:440`：macOS 15 就是 tertiary，26 起玻璃上换成定死的黑 0.6 / 白 0.62）。Windows 的底不是玻璃，照旧用 `Theme.TertiaryText()`。
- L4.4 种类色块的颜色按家族走六种（`Theme.Family.For`，主会话接好了）；计算、货币 = 蓝，设置项 = 那一页的颜色，提醒 = 黄，状态屏 = 靛，文件搜索的提示 = 灰，权限类提示 = 橙（语义色）。
- **Windows 现在**：字号从 `Styles.xaml` 的键取，值已经落在六档上，但行标题是 14（mac 15 → 16）、副标题 14、种类 / 分组 12。**怎么做**：换成 `Theme.Size.*`，行标题 16；出错行、空结果 14。

### L5 旧账两条

- L5.1 `port` 的行带项目目录（mac `Processes.portItems`）：副标题「node · PID 4321 · ~/code/site」；有窗口的应用（mac 程序坞里的）不写；根目录不写（守护进程都在那）；目录也进搜索名；取不到就不写。Windows 主界面那一页已经有（`HomeDetail.ProjectDirectory`、`RunningProcesses.WorkingDirectory`），启动器的行没有。
- L5.2 「在文件里搜「x」」（mac `LauncherModel.assemble` 的 `fallback`）：`head`（剪贴板 / 翻译 / ip / 计算 / 关键词提示这些固定行）、本地结果都是空的、不是明写的网址、`open` 命令没关掉时才出。Windows 在有固定行时也出。

### L6 日志（`8598600b`）

- L6.1 每次执行一行：哪一类、第几条 / 共几条、搜了几个字、带不带命令前缀；不记标题、目标、搜的词。

---

## 二、翻译

### T1 阿里云翻译（更新日志 27，`dede4f33`）

- **服务**（`Translate/TranslateService.swift`、`Providers/CloudProviders.swift`、`Translate/Signing.swift`）
  - T1.1 种类 `aliyun`，在内置服务表里排在 `bilibili` 后面、`ai` 前面；默认名「阿里云翻译」（Alibaba Cloud Translate）；设置「+」菜单在「要填密钥」那一节；加进来是关着的。
  - T1.2 密钥两格：`accessKeyId`「AccessKey ID」、`accessKeySecret`「AccessKey Secret」，只进钥匙串；没填齐 → 配置类错误「请先在设置里填写阿里云的 AccessKey ID 和 AccessKey Secret」（只给「打开设置」）。
  - T1.3 请求：`POST https://mt.cn-hangzhou.aliyuncs.com/`，正文 `FormatType=text&Scene=general&SourceLanguage=<auto 或码>&TargetLanguage=<码>&SourceText=…`（表单编码），超时 30 s；一次最多 5000 字，超了不发、直接报「原文超过这个服务的长度上限（5000 字）」（服务类；传统接口都不切段，切段只有大模型有）。
  - T1.4 头（都小写、全部进签名）：`host`、`content-type: application/x-www-form-urlencoded`、`x-acs-action: TranslateGeneral`、`x-acs-version: 2018-10-12`、`x-acs-date`（UTC，`yyyy-MM-ddTHH:mm:ssZ`）、`x-acs-signature-nonce`（UUID 去横线、小写）、`x-acs-content-sha256`（正文哈希）。
  - T1.5 签名 ACS3-HMAC-SHA256：规范请求 = `POST\n/\n<query>\n` + 每个头 `<名>:<去头尾空白的值>\n`（按名排序）+ `\n` + `<名用 ; 连>` + `\n` + `<正文哈希>`；
    待签 = `ACS3-HMAC-SHA256\n` + sha256hex(规范请求)；签名 = hex(HMAC-SHA256(Secret, 待签))；`Authorization: ACS3-HMAC-SHA256 Credential=<id>,SignedHeaders=<…>,Signature=<…>`。
  - T1.6 语言码：简体 `zh`、繁体 `zh-tw`、挪威语 `no`、源语言没定 `auto`，其余原样（印尼 id、希腊 el、希伯来 he、乌克兰 uk 照发，官方表里没有乌克兰，发了由它报「不支持这个语言方向」）。
  - T1.7 回包：`Code` 是字符串或数字；`200` → `Data.Translated`；4xx 也读正文里的 `Code`、`Message`，没有 `Code` 用 HTTP 状态码。不是流式、一次出整段。
  - T1.8 错误（配置类只给「打开设置」，服务类给「重试」、只有它一家启用时另给「换一个免费服务」）：
    - 配置：`InvalidAccessKeyId`（`.NotFound` `.Inactive`）「阿里云的 AccessKey ID 不对或已停用」；`SignatureDoesNotMatch` `IncompleteSignature`「阿里云的 AccessKey Secret 不对」；`10010`「这个阿里云账号还没有开通机器翻译，先到阿里云控制台开通」；
      `10009` `Forbidden.RAM` `Forbidden.NoPermission` `NoPermission` `Forbidden`「这个 AccessKey 没有机器翻译的权限：RAM 用户要授权 AliyunMTFullAccess」；码里有 `Region`「阿里云的地域不对：这里用的是华东 1（杭州）的接入点」。
    - 服务：`10013`「阿里云账号欠费，或者还没有开通机器翻译」；`10005`「阿里云翻译不支持这个语言方向」；`10006`「阿里云翻译认不出原文是哪种语言」；`10008`「原文超过这个服务的长度上限（5000 字）」；`10001`「阿里云翻译请求超时，请重试」；
      `10002` `10007` `10011` `10012` `19999`「阿里云翻译系统出错，请重试」；`InvalidTimeStamp.Expired` `InvalidTimeStamp.Format`「这台 Mac 的时间不准，校准后再试」；`Throttling*`「请求太频繁，稍后再试」；
      别的「阿里云翻译出错（错误码 X）」，有原话再接「：原话」（最多 160 字）。
  - T1.9 测试向量（照抄）：
    - 官方示例：id `YourAccessKeyId`、secret `YourAccessKeySecret`、query `ImageId=win2019_1809_x64_dtc_zh-cn_40G_alibase_20230811.vhd&RegionId=cn-shanghai`、空正文，头 host `ecs.cn-shanghai.aliyuncs.com`、action `RunInstances`、date `2023-10-26T10:22:32Z`、nonce `3156853299f313e23d1673dc12e1703d`、version `2014-05-26`
      → 签名 `06563a9e1b43f5dfe96b81484da74bceab24a1d853912eee15083a6f0f3283c0`。
    - 我们发的那种：正文 `FormatType=text&Scene=general&SourceLanguage=auto&TargetLanguage=zh&SourceText=Hello`、id `LTAIexample`、secret `aliyunSecret`、时刻 unix 1790000000（`2026-09-21T14:13:20Z`）、nonce 同上
      → 正文哈希 `69ed466d05668a53bfc7c326a99b8facc83b8711da998335a4241b36ffe2b939`，签名 `6da1f1911d9daa65eb9098207b92b2cee6a3a3a20d853979c0e0c48953c744b2`。
  - T1.10 单测里的错误映射：404 InvalidAccessKeyId.NotFound → 配置；400 SignatureDoesNotMatch、200 Code 10010、403 Forbidden.RAM、400 InvalidRegionId → 配置；200 10013 → 服务；400 Throttling.User → 「请求太频繁…」；502 空 JSON → 「…（错误码 502）」；400 Unknown.Thing + boom → 「…（错误码 Unknown.Thing）：boom」。
- **界面**（`Settings/TranslateServiceDetail.swift`、`ProviderCardView.swift`）
  - T1.11 详情页第一组多一行「开通和密钥」，副标题「先开通机器翻译，再建一个只授权机器翻译的 RAM 用户、用它的 AccessKey」，ⓘ「RAM 用户在 访问控制 › 用户 里建，授权 AliyunMTFullAccess。主账号的 AccessKey 能动整个账号，不建议填。」；行尾两颗按钮：「开通」→ `https://mt.console.aliyun.com/basic`、「建 AccessKey」→ `https://ram.console.aliyun.com/users`。
  - T1.12 这一组的脚注：「要翻译的文字会发到阿里云（华东 1 杭州）的服务器。每月前 100 万字符免费，超出后按量收费、记在你的阿里云账单上。」
  - T1.13 图标：没有内置标志，用官网图标（`https://aliyun.com/`），取到之前橙 `#FF6A00` 底、白字「阿」；品牌色同样。
  - T1.14 设置搜索词加「阿里云,阿里翻译,机器翻译,AccessKey」（在「翻译服务」那一行；英文 `search.translate.services` 已经带 Alibaba Cloud、Aliyun、Machine Translation、AccessKey）。
- **导出、同步**：T1.15 没有新加「请求发到哪」的字段，`routing` 不变、文件格式不升；导出（勾了密钥）只带那两格，导入只收那两格（文件里多出来的 `apiKey` 不要）；同步里编解码一字节不差、不带明文密钥。

### T2 盖回原图：一键改在浮窗里看、单词走浮窗、新装默认（更新日志 13，`f1cd7768`）

- T2.1 译文卡片（截图页里盖回以后挂着的那条窄栏 / 卡片）右上角，从右往左：关闭、拷贝、**在浮窗里看**（窗口图标）、看原文；每颗 24 × 24、间隔 2、图标 12 medium。
- T2.2 点「在浮窗里看」：卡片收起、图换回没贴译文的那张，然后走「在浮窗里看」的那条路（识字、浮窗翻译；画的标注照旧叠上）；**只这一次，不改设置**。
- T2.3 就地盖回时，认出来的只有**一个词**、或 2–3 个词且系统词典有这个词组（ice cream、give up）→ 不盖回，直接出翻译浮窗、带查词；图上的扫光先收掉。
- T2.4 只有截图页就地翻时这么判断；翻译浮窗上点的「盖回原图」照盖（用户明说要盖）。
- T2.5 两样查词（系统词典、大模型按词典回答）都关着时不改道，照旧盖回。
- T2.6 新装第一次启动把 `translateScreenshotOverlay` 写成 true（盖回原图）；**注册的默认值仍是 false**，已经存过的不换，升级上来的不碰（同「新装把功能开关写进偏好」那一套）。
- T2.7 单测：`serendipity`、`翻译` → 走浮窗；「Open the settings to choose a service.」→ 不走；两样查词都关 → 不走。

### T3 原文框跟着字数长（更新日志 89，`19290123` A5）

- T3.1 高度：一行起步、最多四行，再多在框里滚。一行的高按中文字「字」量；内容只量前 2000 字，末尾是换行时补一个空格（空的那一行也算）；`高 = min(max(内容, 一行), 4 行) + 2 × 6`；超过四行才给滚动条。
- T3.2 量的宽 = 浮窗宽 − 24（框左右各 12）；字号变了（⌘+ / ⌘-）、浮窗拖宽了都重新量。
- T3.3 输入法组字时按框里整段（含拼音）量：拼音打到折行框也长高。
- T3.4 框底下那排按钮（朗读、复制、记成便签、清空 ｜ 收藏、替换原文、盖回原图、「翻译 ↩」）：**有字、正在组字、或者还有主结果时才在**，淡入；字删光了、译文还在时留着（收藏、替换原文、盖回原图说的是译文）；点「清空」一起收。定高 24，「翻译 ↩」弹出收回时框不跟着变。
- T3.5 占位「输入或粘贴文字，↩ 翻译，⇧↩ 换行」（划词没取到字时「没取到选中的文字，可以直接输入或粘贴」）：一打字当场没、不淡出；回来时淡入。位置就是第一个字的位置。
- T3.6 折行、有字没字、按钮出现：框和下面的卡片都按 settle 平滑让开；浮窗的高度跟着（变化 8 以上带动画，正在出字时直接到位）。
- T3.7 划一大段字呼出：一出来就是四行高，不是先一行再跳。
- T3.8 一行高的框里系统「始终显示滚动条」也不出滚动条（放得下就不给）。
- T3.9 方向说明（「原文已是 X，改译成 Y」「检测到 X，仍按 Y 翻译」）在框和按钮之间，caption、次要色、左右 12；淡入、展开。
- T3.10 内边距：框的上下各 8，三样之间 6；按钮排左 10、右 12。
- T3.11 浮窗最矮 220 不变；空的浮窗因此只有顶栏 + 一行原文框 + 空状态 200。

### T4 盖回的字号按像素量（更新日志 43，`c8e486a1`）

- T4.1 来由：macOS 27.3 起 Vision 给每行的行框忽高忽低（同一段 14–20.8），多行段原来不量墨迹、字号按「行框 × 0.95」还原，于是大一号、段与段不一样。
- T4.2 改法：切行时一并交回每行有字的排数；**多行段每行都量到时，取最高的一行当字的墨迹高**（没有降部的行矮一截：`customers.` 9、满行 16），中文译文按它还原字号；行距紧、上下行连在一起、行数对不上时照旧退回行框 × 0.95。
- T4.3 单行段照旧用单行那套；正文判定、非中日韩译文的基准（行高 × 0.9）、去字范围不动。
- T4.4 单测（`ScreenshotOverlayTests.inkMetricsReadTheText` 那一组）：基线照旧对得上，行高（有字的排数）也对。

### T5 空状态换成猫（更新日志 90，`19290123` C2）

- T5.1 翻译浮窗还没翻译时「划词、截图或输入后开始翻译」：标题下面三行（划词翻译、截图翻译、输入翻译，各宽 200：名字次要色 body，右边键帽 / 灰字「未设置」），猫趴在浮窗底边；四周只留左右和上 20，底下不留。
- T5.2 翻译历史「还没有收藏」「翻译完按 ⌘D 收藏，收藏就是生词本」、「还没有翻译历史」「翻译过的原文和译文会记在这里」：同样是猫。
- T5.3 历史「没有匹配的记录」、浮窗的出错 / 没服务 / 只能查单词：照旧符号，四周 20。

### T6 服务方块的颜色和首字母（旧账）

- T6.1 品牌色（`ServiceTile.color`）：智谱 `3D5AFE`、百度 `2932E1`、有道翻译 / 有道词典 `E1251B`、Google `4285F4`、DeepL `0F2B46`、微软 `0078D4`、火山 `1664FF`、腾讯 `0052D9`、哔哩哔哩 `00A1D6`、阿里云 `FF6A00`；
  自己加的 AI：Anthropic 协议 `D97757`、Azure 协议 `0078D4`、OpenAI 协议名字里有 gemini `4F7DF3`；名字里有 gpt 或 openai `10A37F`；其余按名字算色相：`h = (h × 31 + 码位) & 0xFFFF` 逐个 Unicode 标量、`h % 360` 度，饱和 0.55、亮度 0.85。
- T6.2 首字母（`monogram`）：名字（去掉括号说明、头尾空白）第一个字不是 ASCII 就用它（智谱 → 智），否则取第一个字母、大写；一个字母都没有就用第一个字符，空的写「?」。
- T6.3 色块：上面是品牌色、下面混 15% 黑的竖向渐变；字是边长 × 0.55、特粗、圆体、白。

### T7 字号六档（更新日志 92，`d46bb93a`）

- T7.1 原文 title 15 × 字号倍数；占位同；译文 title 15 × 倍数，读音行同。
- T7.2 语言胶囊的语言名 body 13 medium、「自动」caption 11 semibold；复制即译胶囊 caption 11 medium；顶栏图标、原文那一排图标和字 body 13 medium；「翻译 ↩」body 13 semibold。
- T7.3 卡片：服务名 body 13 semibold（原 12）、模型 caption 11、思考中 caption 11 medium、截断 / 没翻说明 caption 11、错误行和它的按钮 body 13。
- T7.4 历史：搜索框 body 13、范围胶囊 caption 11 medium、分组标题 caption 11 semibold、原文 body 13、译文 caption 11、时间 caption 11。
- T7.5 空状态：标题 title 15 semibold、说明 body 13、三行快捷键 body 13。

### T8 日志（`8598600b`）

- T8.1 每次翻译一行：字数、检测到的语言 → 目标语言、几个服务（折叠几个）、查词、不用缓存。
- T8.2 每个服务一行：用缓存；好了 = 多少毫秒、多少字；没成 = 种类 + 状态码 + 截断。不记原文、译文、网址、服务起的名字。

---

## 三、不在这一块 / 不适用

- N1 `4de580a6` 启动器搜开着的窗口（更新日志 16）→ windows 块。
- N2 `55c4f8d8` 设置里翻译服务列表收成一行「翻译服务 ›」→ settings 块。
- N3 `9f27f97a` 系统翻译写明离线、搜「本地翻译」「离线」找得到：Windows 没有系统自带的翻译接口，没有这个服务。
- N4 `dba10978`（翻译浮窗、便签墙静止时不重画）、`cc797303`（启动器行的身份）是 SwiftUI 的重画机制，Windows 的列表和卡片是自己建的元素，没有那一层。
- N5 macOS 的「可移除的宗卷」授权（L2.9 后半、L2.10）、玻璃材质上换深的灰字（L4.3）。
