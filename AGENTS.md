# AGENTS.md

`main` 分支只放介绍：`README.md`（英文版 `README.en.md`）、`docs/images/` 里的截图，以及官网（`docs/`，2026-11-03 起；英文页在 `docs/en/`）。Homebrew Cask 不放这里，在单独的仓库 github.com/YyAdnBug/homebrew-kitty-tools（2026-12-14 收 PR #95 / #96：tap 是整仓克隆，放这里会连开发分支和全部 tag 一起拉下来），每版由 macos 分支的 `macos/publish-homebrew.sh` 更新；README 和下载页里写的安装命令是 `brew install --cask yyadnbug/kitty-tools/kitty-tools`。**不在这里写 App 的代码**（2026-10-30 起）：

- macOS 版：`macos` 分支，指引在那边的 `AGENTS.md`（Claude Code 经 `CLAUDE.md` 导入）。
- Windows 版：`windows` 分支，指引在 `windows/AGENTS.md`。

要改介绍或截图就在这里改；功能有了变化，README 里对应的那段和官网的功能页跟着改，中英两份都改。指引用中文写。

## 官网

GitHub Pages 从 main 分支的 `docs/` 发布，地址 https://yyadnbug.github.io/kitty-tools/ 。拍板记录：https://claude.ai/artifact/KNNma2uaaJyA8e8JEGeSYW （24 项全部按推荐）。

- **纯静态、零依赖**：手写 HTML，一份 `docs/assets/site.css`、一份 `docs/assets/site.js`，不用框架、不用构建、不引第三方（字体用系统字体）。`docs/.nojekyll` 让 Pages 不跑 Jekyll。
- **页面**：首页 `docs/index.html`，功能 `features/`、下载 `download/`、更新日志 `changelog/`、常见问题 `faq/`（隐私是其中 `#privacy` 一节），`404.html`；另有五个主要功能的单独页 `features/{clipboard,screenshot,translate,launcher,record}/`（2026-12-28，给搜索引擎用：一页只讲一件事，怎么用三步、几个要点、常见问题；全部细节仍在 `features/` 那一页）。页头页脚每页各有一份，改导航要改二十一处（中英各十页加 404）。404 页在任意深的地址上出现，靠开头一段脚本把 `<base>` 定到站点根；它只有一份，中英两句都写着。
- **英文版**（2026-11-16，随 mac 0.10.0 的英文界面）：`docs/en/` 下十页和中文页一一对应，`<html lang="en">`；每页 `<head>` 有 `hreflang` 互指（`zh-CN`、`en`、`x-default` 指中文，写完整地址），页头右边一个语言切换的字链；不按浏览器语言自动跳转。**改了中文页的介绍，英文页同一处跟着改**（README 同理：`README.md` 中文、`README.en.md` 英文，最上面互相链接）。英文的说法照 macos 分支 `macos/TRANSLATION.md` 的口径和术语表（Launcher、Clipboard History、the Notch、Finder Menu、Status Screen 这些首字母大写，撇号用 ’），不拿别的 App 比。英文页的截图在 `docs/assets/shots/en/`，README 的在 `docs/images/en/`。
- **搜索**（2026-12-28）：每页 `<title>` 先写功能词再写「· Kitty Tools」，`description` 一段话说清能做什么；每页一条指向自己的 `canonical`；首页（中英）有 `SoftwareApplication` 结构化数据，不写版本号、不编评分。加一页要同时：中英各一份、`canonical`、`hreflang` 三条、`sitemap.xml`、从首页或功能页链过去。`docs/google9cfc321350eeaadc.html` 是 Google Search Console 的验证文件，一个字不改、别删（删了验证失效），不进 sitemap。GitHub 仓库的简介和 20 个标签（topics）也是给搜索用的（GitHub 只搜仓库名、简介、标签），功能有大变化时跟着改。
- **发版后官网不用改**：下载按钮和版本号在浏览器里读 GitHub 的 release 列表（Mac 取版本号最大的 `macos-v*` 里的 `_arm64.dmg`，Windows 取最大的 `windows-v*`，不用 `releases/latest`，Windows 的 release 不标 latest）；更新日志读两个平台最新发版 tag 上的 `changelog.json`（Mac：`macos/KittyTools/Resources/changelog.json`，Windows：`windows/KittyTools/Resources/changelog.json`；发布列表读不到时退回 `macos` / `windows` 分支）。英文页读两个平台每版的 `summaryEn` 和每条的 `textEn`，缺了退回中文；Mac 条目的功能名（`scope`）的英文不在 changelog.json 里，`site.js` 里抄了一张对照表（取自 App 的 `Localizable.xcstrings`），**App 的更新日志用了新的功能名时补一行**；Windows 0.7.0 起的条目自己带 `scope` 和 `scopeEn`。读不到时按钮仍链到 GitHub 发布页。所以发布资源的命名（`_arm64.dmg`、`-windows-x64-setup.exe`、`-windows-arm64-setup.exe`、`.zip`）和两份 changelog.json 的位置、格式不能随便改，改了要同步改 `site.js`。
- **国内下载（GitCode 镜像，2026-11-25）**：同样的文件由 macos 分支的 `macos/publish-gitcode.sh` 搬到 https://gitcode.com/yyandbug/kitty-tools/releases （附件名和 GitHub 一样）。只在中文页加：README.md 两处「打不开 GitHub 的话，到 GitCode 镜像下载」和顶上一个链接，中文下载页每张卡一个「国内下载（GitCode）」（`data-gc`，`site.js` 读 GitCode 的接口填成那个文件）；英文 README 和英文页不加（拍板 C1，这一条是「中英一起改」的例外）。GitHub 的接口读不到时，`site.js` 的主按钮和版本信息也换成 GitCode 的（中英页都是）。
- **截图**：`docs/assets/shots/`，由探针 `tools/WebsiteShotsTests.swift` 出 PNG（屏上截带毛玻璃的面板、屏外渲染全屏类；2026-12-28 起放在 main，不进 macos 分支：用的时候从要拍的那个 `macos-v*` tag 开一个 worktree，把它拷进 `macos/KittyToolsTests/` 跑，命令在文件头），再用 `swift tools/site-shots.swift <出图目录>` 转成 AVIF（面板，浅深各一张，另有 @1x PNG 兜底）和 JPEG（全屏类），README 的 `docs/images/` 也由它一起转出来。界面变了只重拍变了的：出图目录里只留那几张再转；探针改了拷回 `tools/`。图里只用探针里写死的示例数据。**功能页每一节、README 每一个功能都要有图**（2026-12-30 补齐，用户嫌缺图）：加了功能就在探针里加一张，名字写进文件头；README 要用的面板、窗口另在 `site-shots.swift` 的 `readme` 名单里登记。只有 Windows 有的（顶部胶囊）这台 Mac 拍不了，还缺。英文那一套加 `-testLanguage en -testRegion US` 跑，转的时候带第二个参数 `en`（写进 `shots/en/` 和 `docs/images/en/`，不碰壁纸）。面板背后的底 `docs/assets/wallpaper-*.avif` 是同一个探针画的，换图时一起换。
- **其他素材**：「探头」是照 `macos/brand-icons.swift` 的几何手抄的内联 SVG（首页两处、404 一处）；功能图标是两个平台共用的 `icons/feature/*.svg`（macos 分支）拷过来的，当 CSS 遮罩用；`dmg-window.jpg` 是 DMG 背景加图标合成的；`og.png` 是 1200 × 630 的分享卡片。
- **换域名**：在 `docs/` 加 `CNAME`、域名商加解析；页面都是相对路径，只有 `og:image`、`hreflang`、`canonical`、首页的结构化数据和 `sitemap.xml` 里写着完整地址，要一起改。
- **本地预览**：`python3 -m http.server 8765 --directory docs`，打开 http://localhost:8765/ 。桌面宽度和手机宽度（375）、浅色深色都看一遍；界面和文案不提其他产品，说法以两个平台的 changelog.json 为准。
