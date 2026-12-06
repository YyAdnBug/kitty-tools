# Kitty Tools Windows 版：第三十六版方案（发动画表情包 `emoji-pack-1-win`）

2026-12-06。用户让 Windows 全部对齐 mac，在拍板页 https://claude.ai/artifact/DD9ngF2bzEQUBYPwsSm542 选了「全部按推荐」；其中 **D6** 的推荐是
「发：我下原文件、生成、发一个预发布 release、把『动画表情』放出来」——REVIEW R107「要用户点头的」那两步（下约 1.6 GB 原文件、发 release）的点头。

**状态：release 审查方已经发了（真的在 GitHub 上）；放开入口的代码在 Mac 上写的，没编译、没跑单测、没上机。** Windows 那边核验：交接在 `REVIEW.md`「PLAN-v36」（R166–R167），
手测 `HANDTEST.md` 2640–2649（外加 0.3.0 起藏着没走的 1544–1553、1555）。版本进 **0.6.0**（这一版要加的一行更新日志在 §4，主会话并的时候收进 `changelog.json`）。
起点：`claude/win-align-fc540b`。

- **mac 的样子**：0.8.0 `0ae83a05`（挑的系统表情有动画版时自动下载）、`2ea952b0`（「动画表情」气泡，照系统表情面板排），release `emoji-pack-1`（747 个附件：746 个 HEICS + LICENSE.txt，
  正式版、不标 latest，tag 打在当时 `macos` 的头 `02e74ee1`）；设置改版 S5 起「自动下载动画表情」的说明在那一行的 ⓘ 里（`StatusPresetDetail.swift` 的 `EmojiPackToggle`）。
- **Windows 原来**：R107（2026-11-17）代码、对照表、生成脚本都好了，0.3.0 用户说「这次不发」，`EmojiPack.IsPublished` 写死 false：没有「动画表情」那一格、两页都没有那个开关、一个下载请求都不发。

## 1. 清单

| # | 做什么 | 怎么做 | 交接 |
|---|---|---|---|
| 1 | **下原文件** | microsoft/fluentui-emoji-animated（MIT）的 746 个默认肤色动画 PNG，共 1.69 GB。仓库是 Git LFS（本机没 git-lfs、不装），从 `media.githubusercontent.com` 逐个下（`Drooling face` 那一个回 404，走 LFS 的 batch 接口拿地址），摆在仓库外 `~/Desktop/yy/Codes/Tauri/emoji-src/assets/<名字>/…`（同 mac 的摆法、不进仓库）。下好按 LFS 指针里的 sha256 和大小逐个核过 | R166 |
| 2 | **生成** | 现成的 `swift windows/tools/status-emoji.swift --pack … --catalog …`（没改脚本）：一个表情一张 160 像素、12 帧每秒的帧图集 PNG，帧信息写在 tEXt 块里 | R166 |
| 3 | **无损再压** | R107 写的是在 Windows 上跑 `png-squeeze.cs`；这台没 dotnet，用同一个算法的一次性 numpy 版（不进仓库），−20.8 %（522 → 413 MB），像素不变 | R166 |
| 4 | **核对** | 746 个全部：ImageIO 解压前 / 压后像素逐字节一样；照 Core `EmojiPackFile.Read` 的口径核结构、CRC、tEXt、宽高、帧数、3 MB 上限 | R166 |
| 5 | **发 release** | `emoji-pack-1-win`，预发布、不标 latest，747 个附件共 412,917,206 字节（约 413 MB）；标题、说明照 mac `emoji-pack-1` | R166 |
| 6 | **放开** | 删掉 `IsPublished`；「动画表情」那一格、设置 › 状态屏「动画」和 设置 › 提醒「图标」的「自动下载动画表情」回来；说明照 mac S5 放进那一行的 ⓘ | R167 |
| 7 | **文档** | `MAC-DIFF.md`「状态屏」那条改成发了、「还没对齐」里的表情包那条拿掉（换成「表情用到时才下载」没跟）；本文件、REVIEW、HANDTEST、AGENTS「顺序」36 | — |

## 2. 替用户定的

1. **预发布、不标 latest**（拍板页 D6 写的「预发布」；mac 的 `emoji-pack-1` 是正式版、不标 latest）。两边的更新检查都只认自己的 tag 前缀（`macos-v*` / `windows-v*`），
   两边的「抢先体验」（mac 0.10.5、Windows PLAN-v35）认预发布，但同样先看 tag 前缀（Windows `UpdateReleases.TagPrefix`），所以它不会被当成任何一边的更新。
2. **tag 打在 `origin/windows` 当时的头 `e0840fe7`**（同 mac 打在当时的主线头；先建成草稿、747 个传完逐个比过名字和大小再放出来）；没有推 `windows`、没动别的 release。
3. **在 Mac 上压**（不等 Windows 跑 png-squeeze）：release 发出去就是那一份，等 Windows 压完再换要把 746 个附件重传一遍；算法照抄、ImageIO 另核了一遍像素。
4. **上游同名的那一个**：`Person wrestling` 的 Medium-Light 文件夹里有一个文件名少了肤色后缀，编号和 Default 那个撞成 `person-wrestling`，取 Default 的（同对照表）。
5. **说明挪进 ⓘ**：原来写在两节的说明里（状态屏「动画」节拼在后面、提醒「图标」节就是它），照 mac 设置改版 S5 挪进开关那一行的 ⓘ，两节的说明跟 mac 一样（「动画」只剩关了系统动画效果那句，「图标」没有）。
   「一个约 0.5 MB」照实际的平均（553,506 字节（约 0.55 MB））没改。
6. **「表情用到时才下载」照旧不跟**（mac 0.10.0 `eacce854`：格子里 22 个自带的也挪到表情包）：mac 没下好时垫包里的缩略图，Windows 不带缩略图，挪了以后格子里那 22 个下好之前是系统样子。
   要跟得先定格子里画什么，写在 `MAC-DIFF.md`「状态屏 › 还没对齐」。
7. **原文件和产物留着**（仓库外：原文件 `~/Desktop/yy/Codes/Tauri/emoji-src/` 1.6 GB，传上去的那份 `emoji-pack-1-win/` 413 MB，没压的 `emoji-pack-1-win-raw/` 522 MB）：
   Windows 核验出哪一个有问题时要重新生成、换附件；核完可以删（mac 发完 `emoji-pack-1` 就删了）。

## 3. 没做的

- mac 导入设置时「自动下载动画表情」从关变开会橙字提醒（`SettingsArchive.privacyLosses`）：Windows 的导入整套没有这类提醒（不只这一条），不在这一版。
- 新功能标记（WhatsNew）：没挂，主会话发版时挑。

## 4. 更新日志（0.6.0，主会话收进 `changelog.json`）

```json
{ "type": "feat", "text": "状态屏、提醒的图标格子里多了「动画表情」：七百多个会动的表情，能搜、按分类挑；挑了的第一次用到时联网下载那一个（约 0.5 MB），存在这台电脑上，没下好、没联网时先显示系统表情。不想联网可以在 设置 › 状态屏 或 设置 › 提醒 里关掉「自动下载动画表情」" }
```
