# windows/AGENTS.md

Kitty Tools 的 **Windows 原生版**（C# + WinUI 3，2026-10-23 立项）。在 `windows/` 下工作时以本文件和各版方案为准：根目录的 `AGENTS.md` 和 `.claude/` 里的 mac 规则只管 `macos/`，在这里只当行为规格读——而且只读方案里点名的那几节。

## 全程自主（2026-10-24 起）

用户的要求：**「全部开始，直至全部完成所有需求」**。从现在起不再一批一停，按下面的顺序一直做到底。

### 顺序

1. `PLAN-v2.md` 第 3–6 批（第 1、2 批已经做完，结论见它的 §2b）→ 版本 0.2.0
2. `PLAN-v3.md` 第 1–6 批 → 0.3.0
3. `PLAN-v4.md`（录屏和录音）第 1–4 批 → 0.4.0
4. `PLAN-v5.md`（和 Mac 互通的同步）第 1–3 批 → 0.5.0
5. 写「全部完成报告」（已做完；第六版第 0 批把它改写成 `STATUS.md`）。
6. `PLAN-v6.md`（收尾与优化）第 0–7 批 → 0.6.0。2026-10-25 起做这一步：每批开始前照样先修 `REVIEW.md` 的「待修」。
7. 第 7 批做完就停，等审查方。之后审查方再往 `REVIEW.md` 加「待修」，照样一条一条修、修完一条推一次。
8. `PLAN-v7.md`（界面对齐 mac；2026-10-26 用户拍板 U1–U6 全部按推荐）第 1–6 批 → 0.7.0。v6 第 6 批剩下的几项做完后开始；其中第 1 项「主题资源」不在 v6 里做，并进 v7 第 1 批。每批开始前照样先修 `REVIEW.md` 的「待修」。

9. `PLAN-v8.md`（跟上 mac 0.7.0 的新功能：截图历史、标注遮罩、速查表；2026-10-26 用户定）：**审查方在 Mac 上写代码**（不编译）推上来，你们负责编译、单测、截图、手测，编译错直接修。和 v7 并行，文件归属看 `REVIEW.md`「v8 分工」。
10. `PLAN-v9.md`（补齐和 mac 的功能差距，2026-10-27 写的拍板页）：**用户拍板之前别动**；拍板后照里面 §0 定的分工和 §10 的分批做。在这之前先修 `REVIEW.md` 的 R41–R52、R24。
11. `PLAN-v10.md`（2026-10-29 用户「全部按推荐」）：**先收口发 0.1.0**——照 `REVIEW.md`「0.1.0 收口（PLAN-v10）」在真机上走冒烟和优先手测、问题记在那一节、审查方按条修，**这期间不加新功能**；打完包再照 PLAN-v10 §3 做 0.2.0（剩下的 PLAN-v9 第 1、6、7、8 批）。**2026-10-30 改了：没有 0.2.0，windows-next 上做完的那几批已并进 `windows`、跟 0.1.0 一起发**，收口对着合并后的代码重来一遍（REVIEW「0.1.0 收口」开头那条）。分工（D5）：纯逻辑 / Core / 设置页 / 文案审查方在 Mac 写；窗口、合成、抓屏、输入钩子这类要在屏幕上看效果的你们边写边验。

12. `PLAN-v11.md`（0.1.0 之后还没做的；2026-11-03 用户「全部按推荐」）：先 0.1.1（第 1–4 批：mac 0.7.1 修掉的同类问题、REVIEW 剩下的小条、回归清单），再 0.2.0（第 5–8 批：和 mac 0.8.0 一起做的新功能、还没对齐的几处），便签之后单独立项。分工照 D10（同 PLAN-v10 D5），每批审查方写好的部分和留给你们的写在 `REVIEW.md`「PLAN-v11」。

13. `PLAN-v12.md`（跟上 mac：先把 Windows 还没有的功能做出来；2026-11-05 用户「先把未实现的功能实现」，不是拍板页）：第 1–2 批（汇率换算、面板位置、长截图控速、工具栏靠右）进 0.2.0，第 3–6 批（状态屏、提醒）是 0.3.0，便签之后出 PLAN-v13。分工同上，每批交接写在 `REVIEW.md`「PLAN-v12」。PLAN-v11 第 5 批（等 mac 0.8.0）不再挡 0.2.0。

14. `PLAN-v13.md`（便签，2026-11-05 用户「现在不检查，最后一次性检查」）：第 1–8 批 + 复查都是审查方在 Mac 上写的、没编译。
    **核验照 `REVIEW.md`「PLAN-v13」一节顶上的指令做**（它覆盖 PLAN-v12 第 1–7 批 + 复查和 PLAN-v13 全部），便签是 0.4.0。

15. `PLAN-v15.md`（截图拷贝为文件，2026-11-06 用户「全部按推荐」，同 mac）：审查方在 Mac 上写完、没编译，核验照 `REVIEW.md`「PLAN-v15」。

16. `PLAN-v16.md`（跟上 mac 0.7.1 之后的新东西，2026-11-07 用户「让 windows agent 实现」）：**这一版你们自己写、自己编译、自己验**，五批（翻译反馈四条 = `PLAN-v14.md` 整份、截图和钉图、启动器和设置窗、状态屏和提醒跟进、上一轮核验留下的），照每一批的流程走；开始前先核验完 PLAN-v15。交接写在 `REVIEW.md`「PLAN-v16」，手测从 1156 起。

17. `PLAN-v17.md`（按应用停用快捷键，2026-11-10 用户「全部按推荐」，同 mac）：**PLAN-v16 做完再做**，一批，同样你们自己写、自己编译、自己验；
    交接写在 `REVIEW.md`「PLAN-v17」。

18. `PLAN-v18.md`（mac 0.7.3 之后的 107 个提交要不要跟；2026-11-13 用户「给我命令吧，我让 windows agent 开始实现」= D1–D13 按推荐）：
    你们自己写、自己编译、自己验。**0.2.0 收口**的五条接在 R69–R74 后面、打包之前做；0.2.0 打完包从那个提交切出 `windows-0.2.0`
    （真机清单查出来的修在那里、再拣回 `windows`），`windows` 接着做 0.3.0：先第 19 条，再照 PLAN-v18 §3 第 1–8 批（PLAN-v17 并进第 3 批）。
    怎么做、每批记什么在 `REVIEW.md`「PLAN-v18」。**2026-11-14 用户：PLAN-v19 和第 1–8 批都并进 0.2.0**（不单发 0.3.0），`windows-0.2.0` 跟着指过来。

19. `PLAN-v19.md`（同步直接连 WebDAV 服务器，issue #18，同 mac 0.9.0；2026-11-13 用户「全部按推荐」）：**审查方在 Mac 上写代码**（不编译），
    你们在 0.2.0 打完包、切出 `windows-0.2.0` 之后编译、单测、截图、手测，算 0.3.0 最先的一批；核验照 `REVIEW.md`「PLAN-v19」。

20. `PLAN-v20.md`（mac 还有、Windows 还没有的：长截图小滚动区、长图标注补齐、插件和保持唤醒、启动器小补、便签和 REVIEW 留下的、
    框选时识别元素；2026-11-14，照推荐直接做）：你们自己写、自己编译、自己验，交接写在 `REVIEW.md`「PLAN-v20」，手测从 1318 起。
21. `PLAN-v21.md`（设置、快捷键、功能开关和启动器收藏的同步；两边键名的对照表；2026-11-15，D1–D8 用户「照推荐」，四批做完）：
    交接写在 `REVIEW.md`「PLAN-v21」，手测 1357–1367。
22. `PLAN-v22.md`（折叠的翻译服务不自动翻译、点开才翻，同 mac；2026-11-15 用户「全部按推荐」）：你们自己写、自己编译、自己验，
    一批，排在手头那一版之后；交接写在 `REVIEW.md`「PLAN-v22」，手测接着 `HANDTEST.md` 末尾编。
23. `PLAN-v23.md`（设置窗的交互再对一遍 mac，2026-11-15 用户「再查一遍、对齐」）：对照表在 §1，四批，你们自己写、自己编译、自己验；
    交接写在 `REVIEW.md`「PLAN-v23」，手测从 1384 起。
24. `PLAN-v24.md`（截图一个选区跨两块屏，2026-11-22 用户反馈多屏框选；同日用户「照推荐做」）：先核验 `REVIEW.md` R113（审查方在 Mac 上写的小修：
    鼠标到哪块屏、键盘和放大镜跟到哪块屏，手测 1769–1777），再做这一版。Core 的 `ScreenSpan` 和单测审查方写好了（没编译），
    窗口那一半你们自己写、自己编译、在两块屏上验；交接写在 `REVIEW.md`「PLAN-v24」。
25. `PLAN-v25.md`（启动器搜不到文件：放开范围、修退路、补提示、装了 Everything 就用它；2026-11-23 外部反馈，同日用户「就按推荐来」）：
    三批审查方在 Mac 上全写了（**没编译**），你们编译、单测、照 `REVIEW.md`「PLAN-v25」（R114）的交接先核对再真机测；手测 1800–1829。
    （第 24 条 PLAN-v24 在 `claude/win-multiscreen-shot` 分支上，两边并回 `windows` 时都留着。）
26. `PLAN-v26.md`（跟上 mac 0.10.0–0.10.3、收口挂着的分支、优化；2026-11-25 用户「给 windows 指令，同步和优化最近的需求开始实现」）：
    你们自己写、自己编译、自己验，十三批（第 0 批先核验 R112 和第 24、25 条那两条分支、并进来，第 1 批修和 mac 0.10.x 的同步互通）；
    拍板题 D1–D5 没回之前照推荐做。开工指令在 `REVIEW.md`「PLAN-v26」顶上，手测从 1830 起。（第 24、25 条在各自的分支上，并进来时三条都留、按号排。）
27. `PLAN-v27.md`（三条反馈，2026-11-26）：§1 启动器打 cmd 搜不到系统工具、应用别名不列出装的应用是 bug，审查方在 Mac 上修了（`REVIEW.md` R115，**没编译**）：
    分支 `claude/win-v26-df962e`（已合进 PLAN-v26 做完的 `windows`，并回来是干净的）：先把它并进本地 `windows`，核对、编译、单测、手测 2030–2045，过了再推。
    §2 支持 Windows 10、§3 灵动岛样式的提示 **2026-11-26 用户「全部按推荐」**（W1–W4、I1–I5 都是 A），同日「我们来实现，windows agent 核验」：
    代码审查方也在 Mac 上写了（R116，没编译），你们编译、核验、在 Win10 虚拟机里测；开工指令和交接都在 `REVIEW.md`「PLAN-v27」，版本 0.5.0。
28. `PLAN-v28.md`（设置窗照 mac 0.10.1 的设置改版再对一遍，2026-11-27 用户「设置界面还有好多和 macos 不一致」）：你们自己写、自己编译、自己验，五批；
    拍板题 D1–D3 没回之前照推荐做。mac 的逐行规格拷在 `reference/mac-settings/`，最后以 `origin/macos` 的代码为准。开工指令在 `REVIEW.md`「PLAN-v28」，手测从 2100 起，和 PLAN-v27 一起进 0.5.0。
29. `PLAN-v29.md`（跟上 mac 0.10.4–0.10.6、收口挂着的分支，2026-12-06 用户「没有对齐的就开始对齐吧」，后来又说「所有的功能都在当前电脑实现，然后我让 Windows 的 Agent 去核对」）：
    第 1–9 批和 R123–R127 **全是审查方在 Mac 上写的、没编译**，你们的活是核验：先把 `origin/claude/win-align-fc540b` 快进进 `windows`，第 0 批并 `origin/claude/issue-68-win-cad-clipboard-13b38a`（带着 issue #66 那条，R117–R122）、
    核验 R123–R127，然后一批一批核验第 1–9 批。要用户定的 Q1–Q3 没回之前照推荐做（Q4 选了 A）。开工指令在 `REVIEW.md`「PLAN-v29」，手测 2170–2379，版本 0.6.0（审查方已经改好版本号和更新日志）。
30. `PLAN-v30.md`（小项补齐：片段自己的不展开名单、启动器移到回收站后撤销、读屏念选中的那一项、跨屏框选的窗口那一半、提醒认专注模式查过了不做；2026-12-06 用户「继续对齐 macOS，直至全部完成」）：
    **审查方在 Mac 上写的、没编译**，PLAN-v29 核完以后核验；交接在 `REVIEW.md`「PLAN-v30」（R128–R132，R131 要两块屏），手测 2380–2429，进 0.6.0。
31. `PLAN-v31.md`（插件「平滑滚动」「睡眠关蓝牙」，跟上 mac 0.10.0–0.10.6，2026-12-06 用户「继续对齐 macOS，直至全部完成」）：**审查方在 Mac 上写的、没编译**，
    你们编译、单测、真机核验（低级鼠标钩子、WMI / DDC/CI 调亮度、`Windows.Devices.Radios`），交接在 `REVIEW.md`「PLAN-v31」（R136–R141），手测 2430–2479，进 0.6.0。
32. `PLAN-v32.md`（插件「App 快捷键」、启动器搜前台程序的菜单项，跟上 mac 0.10.0–0.10.2，2026-12-06 用户「继续对齐 macOS，直至全部完成」）：**审查方在 Mac 上写的、没编译**，
    你们编译、单测、真机核验（经典菜单和 UI Automation 读菜单、Raw Input + 低级鼠标钩子认「单独按住」、不激活的面板），交接在 `REVIEW.md`「PLAN-v32」（R142–R145），手测 2480–2509，进 0.6.0。
33. `PLAN-v33.md`（插件「资源管理器右键」，mac 访达右键，2026-12-06 用户在拍板页选 D2 = A：经典右键菜单 + 系统自带的 tar，Win11 新菜单先不做）：**审查方在 Mac 上写的、没编译**，
    你们编译、单测、在 Win10 和 Win11 上真机核验（注册表里的级联菜单、单实例收右键、系统 tar 的版本和代码页），交接在 `REVIEW.md`「PLAN-v33」（R146–R153），手测 2510–2569，进 0.6.0。
34. `PLAN-v34.md`（顶部胶囊的活动：录屏录音计时、一小时内的提醒倒数、正在播放，只在提示在顶部时挂；2026-12-06 拍板页 D3「全部按推荐」）：**审查方在 Mac 上写的、没编译**，
    你们编译、单测、真机核验（系统媒体会话 `Windows.Media.Control`、提示窗口里换胶囊 / 卡片），交接在 `REVIEW.md`「PLAN-v34」（R154–R158），手测 2570–2609，进 0.6.0。
35. `PLAN-v35.md`（晾衣绳：「截完图放哪」第三档，截完的图挂在屏幕顶上一排；抢先体验：关于页一个开关，也收 windows-v* 的预发布；2026-12-06 用户在拍板页选 D4 D5「全部按推荐」）：
    **审查方在 Mac 上写的、没编译**，你们编译、单测、真机核验，交接在 `REVIEW.md`「PLAN-v35」（R160–R165），手测 2610–2639，进 0.6.0。
36. `PLAN-v36.md`（发动画表情包 `emoji-pack-1-win`，2026-12-06 用户在拍板页 D6「发」）：release 审查方已经发了（预发布、不标 latest）；放开「动画表情」那一格和「自动下载动画表情」的代码**审查方在 Mac 上写的、没编译**，
    你们编译、真下载一个核缓存和断网时的样子，交接在 `REVIEW.md`「PLAN-v36」（R166–R167），手测 2640–2649（外加 1544–1553、1555），进 0.6.0。
37. `PLAN-v37.md`（英文界面，2026-12-06 用户在拍板页 D1「全部按推荐」：字典表中文当键、设置 › 通用「语言」、新装跟系统、升级保持中文）：分 A–E 五块。**A（查表、mac 译文导入、语言设置、外壳样板）审查方在 Mac 上写的、没编译**，
    你们先单独核验 A（编译、`L10nTests`、中文界面截图逐张不变、`KITTY_LANGUAGE=en` 看英文），交接在 `REVIEW.md`「PLAN-v37」R168–R171，手测 2650–2669；B–E 按区域抽字（约定在 PLAN-v37 §3），各自的交接写在同一节（R172–R189），最后是漏网检查（R190–R191，手测 2750–2759），进 0.6.0。
38. **0.6.0 一起核验**（2026-12-07）：PLAN-v29–v37 全都写完了、都没编译，在 `origin/claude/win-align-fc540b` 上并好了；核验顺序、同步表现在的条数、拍板不做的几项都在 `REVIEW.md` 顶上「0.6.0 核验总顺序」。版本号和更新日志（39 条，带英文）审查方写好了，核完打包、不发布。（后来合进 0.5.0 发布了，见 `REVIEW.md`「0.5.0 发布」。）
39. `PLAN-v38.md`–`PLAN-v45.md`（跟上 mac 0.11.0、样式布局整体对齐 mac，2026-12-11 用户「windows 的功能也要开始对齐 macos…直至全部完成，完成我会让 windows 验证」「注意整个样式和布局都要对齐 macOS」）：
    分七块（剪贴板卡片 / 置顶、剪贴板转换 / 粘贴队列 / 托盘、启动器与翻译、截图 / 晾衣绳、录制、设置窗整个改成 mac 的侧栏 + 分组表单、插件与其他），**全是审查方在 Mac 上写的、一行没编译、没跑单测、没上机**，
    并在 `claude/win-v38` 上。核验照 `REVIEW.md` 顶上「PLAN-v38」的总顺序（先编过、单测全过，再块 6 → 块 1–5 → 块 7 逐块核），交接 R192–R247，手测 2800–3289。版本 **0.6.0**（版本号、更新日志审查方写好了），核完打包、**不发布**。
40. **只冻结鼠标所在的屏幕**（2026-12-20，0.6.0 发布之后，用户「两边都加」，同 mac `claude/freeze-one-screen`）：设置 › 截图 › 高级一个开关，**审查方在 Mac 上写的、没编译**，
    在 `claude/win-freeze-one-screen` 上（一个提交）。并进 `windows` 后编译、单测，在两块屏上核验；交接在 `REVIEW.md` 顶上 R248，手测 3460–3465。更新日志留给下一版（R248 里写了那一条的中英文）。
41. `PLAN-v47.md`–`PLAN-v58.md`（跟上 mac 0.12.0，2026-12-22 用户「windows 开启多会话。对齐 macos 最近所有的功能」）：`PLAN-v47.md` 是总表，分十一块（剪贴板和片段插件、启动器与翻译、截图、长截图拼接和截图上传、录屏带摄像头、
    设置窗、主界面和托盘、窗口布局和窗口切换器、鼠标按键和平滑滚动、顶部胶囊的文件暂存和便签、日志 / 诊断包 / 测试版频道），**全是审查方在 Mac 上写的、一行没编译、没跑单测、没上机**，
    并在 `claude/win-v47` 上。核验照 `REVIEW.md` 顶上「PLAN-v47」的总顺序（先编过、单测全过，再从设置窗起逐块核），交接 R249–R336，手测 3470–4129。版本 **0.7.0**（版本号、更新日志审查方写好了），核完打包、**不发布**。
    **2026-12-25 在 Windows 上编过、单测全过、逐块核过**，包打好了，结果和没测的在 `REVIEW.md` 顶上「Windows 上的核验结果」。
42. `PLAN-v59.md`（识字换成随包的 PP-OCRv6 + ONNX Runtime，Windows 识字留作退路；2026-12-19 用户「写接入方案」，起因是真机反馈识字不好用）：
    **你们自己写、自己编译、自己验**，三批；原型和对比试验在 `reference/ppocr/`（审查方在这台 Windows 上编过、跑过、AOT 发布过）。
    Q1–Q4 用户 2026-12-28「全部按推荐」（从 `windows` 切 `windows-ocr`，核完再并回、单独做一版，打好包就停、**不发布**）。交接在 `REVIEW.md`「PLAN-v59」（R337–R341），手测 5375–5392。
    **2026-12-31 Claude 在 Windows 上做完**；同日用户「并回 windows」，和 0.8.0 合在一起，进 0.8.0（并回之前单独打过 0.7.6 的包，没发布）。
43. `PLAN-v60.md`（增量翻译、附加请求参数；2026-12-28 用户提的，同日「全部按推荐」，**2026-12-30 用户改定：增量翻译接上后整篇重翻**，**mac 还没有、Windows 先做**）：Claude 在 Windows 上写完、编过、自检过，在 `windows` 上，
    进 0.7.2。交接和没测的在 `REVIEW.md`「PLAN-v60」（R342、R343），手测 4191–4214；更新日志写在 0.7.2。
44. `PLAN-v61.md`（刘海岛做成插件：刘海 / 胶囊两种外形、空闲时也显示、点开快捷动作，交互和动效照 mac；2026-12-30 用户「按方案开始做。但是所有的交互动态形式你都要和macOS对齐」）：
    Claude 在 Windows 上写完、编过、逐帧自检过。交接和没测的在 `REVIEW.md`「PLAN-v61」（R353），手测 4248–4272。
45. `PLAN-v62.md`–`PLAN-v74.md`（跟上 mac 0.12.1，动画和交互逐处对齐，2026-12-31 用户「再次开启多个会话让 Windows 的版本对齐 macOS……动画效果并没有和 macOS 对齐，还有其他一些交互也没有对齐……一次性全部对齐掉」）：
    `PLAN-v62.md` 是总表，分十二块（截图、识字、钉图、录制、刘海岛、剪贴板、启动器、翻译、便签和同步、状态屏和提醒、设置、滚动和窗口）。**审查方在 Mac 上写的代码，没编译**，在 `claude/win-v62` 上并好了；
    你们负责编译、单测、逐帧自检和真机，照 `REVIEW.md` 顶上「PLAN-v62」的顺序（R357–R478，手测 4295–5374）。做成 0.8.0，核完就停、**不发布**。
    **2026-12-31 在 Windows 上编过、单测全过、逐帧和逐块核过**，同日用户说发布，已发 0.8.0；结果和没测的在 `REVIEW.md`「0.8.0 发布」「Windows 上的核验结果」。
46. `PLAN-v75.md`（图标和 mac 统一成一套，2027-01-01 用户「macOS 的 icon 跟 Windows 的 icon 都没有对齐……可能是两套 icon」）：自己画的图标字体换掉 Segoe，色块颜色、App 图标一起对齐。
    审查方在 Mac 上写的，2027-01-01 用户「直接提交到 Windows 分支，让 Windows 发一个新包」；同日在 Windows 上编过、单测全过、逐张看过（图标小了一圈的几处按 mac 点数 × 1.29 补齐），已发 **0.8.1**。结果和没测的在 `REVIEW.md`「0.8.1 发布」，交接 `REVIEW.md` R479，手测 5393–5404。
47. `PLAN-v76.md` 和 `PLAN-v76-<块>.md` 七份（跟上 mac 0.12.1 之后的改动，2027-01-02 用户「mac又有修改，开始同步吧」）：截图局部放大、录制上传和转 GIF 三档、资源管理器右键、底栏的钮、提醒认汉字数字、设置窗、切换器收键盘。
    **审查方在 Mac 上写的，没编译**，在 `claude/win-v76` 上并好了；你们编译、单测、真机，照 `REVIEW.md` 顶上「PLAN-v76」的顺序（R480–R551，手测 5405 起）。做成 **0.9.0**，核完就停、**不发布**。

`PLAN.md` 是第一版的规格，后面几版没提到的地方照它。

### 每一批的流程

1. **开始前**：`git fetch origin && git rebase origin/windows`，读一遍 `windows/REVIEW.md`。审查方会随时往里面加「待修」的条目：有就**先修完**，把条目改成「已修（提交号）」，再做这一批。
2. **做**：按方案里那一批的内容和验收做。
3. **结束**：过一遍下面的自查清单 → 提交（正文就是报告）→ `git fetch origin && git rebase origin/windows` → 推送 → 截图推到 `windows-shots` 分支的 `<版本>-batch-<N>/` 目录 → **直接开始下一批**，不等审查。

### 每批结束的自查清单

1. `dotnet test` 全过；这一批新加的纯函数都有单测。
2. Release AOT 发布 x64 和 ARM64，**零 trim / AOT 警告**；发布目录里有 `KittyTools.pri` 和 `Microsoft.UI.Xaml.Controls.pri`（第二版第 2 批的构建检查会管）。
3. 跑一遍内存探针（`KITTY_MEMORY_PROBE=1`），和上一批比：哪一项涨了超过 5 MB 要在报告里解释。
4. 空闲 CPU（只有托盘、静置 60 s）为 0。
5. 新界面：浅色、深色、高对比度各截一张；只有图标的按钮都有读屏名字；代码里写死的颜色数量不增加（第二版第 3 批会清到只剩截图 HUD 那一套）。
6. 新加的日志里没有剪贴板内容、原文、译文、URL、请求头、密钥（`LogContentTests` 过了）。
7. `HANDTEST.md` 末尾另起一节写这批的手测（编号接着往下排），自己走一遍。发版前走它开头的「真机回归清单」（2026-11-03 起；到 0.1.0 为止的旧条目原样归档在 `docs/archive/HANDTEST-2026-11.md`，「HANDTEST N」N ≤ 811 去那里找）。
8. 报告写全：做了什么；怎么验的；量到的数；和方案不一样的地方（「替用户定的」）；没做成的、没测的。

### 遇到问题怎么办（都不停下来）

- **方案里写了退路的**：用退路，报告里说明。
- **方案里没写到的**：按「和 mac 版的行为最接近 + 符合 Windows 习惯」自己定，写进报告的「替用户定的」，继续。
- **试了做不出来的**：写进报告的「没做成」（原因、试过什么），在 `HANDTEST.md` 里标「待定」，**跳过，继续下一项**；全部做完后在最终报告里汇总。
- **条件不够测不了的**（第二块屏、Word、ARM64 真机、某个服务的 key、真的 Mac）：照样做，报告里写「没测」，继续。
- **构建或测试红了**：先修，修不好就回到上一个能过的状态，把这一项按「没做成」处理。**不许为了让测试变绿去删测试、改断言。**

### 只有这几种情况停下来问用户

- 要加一个**不是微软的**包，而且找不到替代做法；
- 要**发布** release、打 tag；
- 要**强推**、删分支、动 `main` 或 `macos`；
- 要用用户**真实的**账号、密钥、数据或同步文件夹（测试一律用临时目录和假数据）。

除此之外一律不停。

### 版本和发布

- **版本号从 0.1.0 重新算（2026-10-27 用户定）**：之前的 0.1.0–0.7.0 都是内部版本、一个都没发过，更新日志已经合成对外的第一版 0.1.0。主打剪贴板、截图、翻译；启动器和录屏原定这一版默认关，2026-10-29 PLAN-v10 D2 改成默认开（冒烟过不了的那个再改回关）。之后的方案照这个往下排：PLAN-v9 做完是 0.2.0。各 PLAN 里写的 0.2.0–0.8.0 是旧的编号，只当历史看。
- 每一版的最后一批：改 `Directory.Build.props` 的版本号，在 `KittyTools/Resources/changelog.json` 加这一版的条目（type 只用 feat / fix / perf / ui；每版带 `summaryEn`、每条带 `textEn`，关于页的英文界面读它们，PLAN-v37 E），跑 `build-release.ps1` 把 x64 / ARM64 的 zip 和 `.sha256` 准备好，报告里写产物路径。
- **发版前对着真 GitHub 验一次更新的下载**（2026-10-30 起；当时发的 0.1.0 / 0.1.1 的 App 内更新一点就失败，只有真地址才碰得到。那两个 release 用户让删了，修好后重发了 0.1.0）：用新打的包跑 `KittyTools.exe --update-live=<已经发出去的上一版>`，退出码 0、`%TEMP%\kitty-update-live\report.txt` 写着 ok 才算过（`App/UpdateLive.cs`）。
- **测试版**（抢先体验，PLAN-v58 §2、`build-beta.ps1` 文件头）：只在固定标签 `windows-beta` 的 release 上，跑 `windows/build-beta.ps1` 看过、**用户点头**以后带 `-Publish` 发；版本号不动、不写 `changelog.json`、不上 GitCode。提交标题会给用户看，写成用户看得懂的话。没有「转正」：照常发同号的正式版。不再发 `windows-v*-beta.N`。
- **不发布**。发布由用户决定；发布时一律 `--latest=false`（mac 版的更新检查只认 latest 且只认 `macos-v*`，Windows 版成了 latest，mac 用户就收不到更新了）。

### 现状文档 `STATUS.md`

第六版第 0 批起，「全部完成报告」改成 `windows/STATUS.md`，写的是**现状**，不是历史。每批收尾时更新：

- 现在能做什么；
- 最新的数字（口径见 `PLAN-v6.md` §0）：空闲内存、四个功能各用一次后的内存、冷启动、发布体积（不含 pdb）；
- 没做成的、没测的、替用户定的；
- `HANDTEST.md` 里还标着「待定」「没测」的条目，也就是给用户的真机手测清单。

## 先读

- **`PLAN-v2.md`**：第一版的审查结果、UI 风格（§3）、系统优化（§4）、自动更新（§5）、分批（§6）。§2b 是第 1、2 批之后定下来的结论。**后面几版的界面都要守 §3 的视觉规矩**；和 `PLAN-v7.md` 冲突的地方以 v7 为准。
- **`PLAN-v3.md`**：第三版（数据安全、翻译 / 剪贴板 / 启动器 / 截图补齐）。§1.5 的「互通约定」是给第五版铺路的，第三版就要照着做。
- **`PLAN-v4.md`**：第四版（录屏、录音）。
- **`PLAN-v5.md`**：第五版（和 Mac 互通的同步）。mac 的源码在 `reference/mac-sync/`。
- **`PLAN-v6.md`**：第六版（收尾与优化）。§0 的规矩（数字口径、录屏只录测试窗口、COM 写法、删比加好）这一版起一直有效。
- **`PLAN-v7.md`**：第七版（界面对齐 mac）。§2 的刻度和共用部件定下来以后，所有界面都从那里取；规格是 mac 的 Whisker（`.claude/skills/mac-whisker/`），只读方案里点名的章节。
- **`PLAN-setup-inno.md`**：安装程序换成 Inno Setup 7（2026-10-27，REVIEW R65，0.1.0 打包之前做）。`PLAN-setup.md` 被它取代，只当历史看。
- **`PLAN-setup.md`**：exe 安装程序（2026-10-26）。**已交接**：Claude 在单独的会话里写完了（`616840b`，没编译过），先做 `REVIEW.md` 的 R36（真机验收）、R37、R38。从现在起 `windows/KittyTools.Setup/`、`KittyTools.Core/SetupPayload.cs`、`SetupRules.cs`、`KittyTools.Tests/SetupTests.cs`、`tools/setup-e2e.ps1` 归你们维护，规矩照方案 §1–§2 和 §7 记下的改动。
- `PLAN.md`：第一版的规格。
- 做到哪一批，就读那一批引用的 mac 源码和规则章节（只看行为，不搬 AppKit 的做法）。

## 红线

- **只改 `windows/` 里的文件。** 根目录 `.gitignore` 要加东西时在报告里说明；`macos/`、根目录的 `AGENTS.md` / `CLAUDE.md`、`.claude/` 一律不动。
- **依赖只用微软自家的包**（PLAN §2）。例外（用户 2026-10-27 定）：打包用 Inno Setup 7，只在 `build-release.ps1` 里调 `ISCC.exe`，不进 App（`PLAN-setup-inno.md`）。
- **Native AOT，发布构建零 trim / AOT 警告。** 不用反射、`dynamic`、`{Binding}`、运行时 COM 互操作（COM 走 CsWin32 生成的、AOT 能用的写法；CsWin32 生成不了的接口，自己用函数指针按 vtable 调，参考第二版第 1 批报告里图标那一条的处理）。
- **日志只记发生了什么、多少、多久、哪一种**，不记剪贴板内容、原文译文、搜的词、便签、片段、**文件名和路径、窗口标题**、网址、请求头、密钥。别的程序写 exe 名（`Log.Exe`）；错误写 `Log.Error("…", ex)`（只有类型和错误码），不写 `ex.Message`；给用户看的错误信息里同样不出现网址、请求头、密钥。
  一行是 `Log.Info("<前缀>.<事件> 键=值")`，前缀登记在 Core `LogAreas`。单测 `LogContentTests` 扫源码守着；名字像内容、其实不是的，写一行 `// 日志可记 <名字>：<为什么>`。每个用户动作、后台活、出错各一行，高频的只记开始、结束和汇总。
- **密钥只进凭据管理器**；内置智谱 key 只在不入库的 `Secrets.props` 里。
- **测试不碰用户的真实数据**：数据库、设置、凭据、同步文件夹一律用临时目录或 `.Dev` 那一套。
- 刻意的简化写 `// ponytail:` 注释，写明上限和升级路径。每个入口文件头部写注释说明用途。
- 界面文案不提其他产品。
- **结束进程只按自己起的那个 PID**，不按进程名（`taskkill /im`、`Stop-Process -Name`）：按名字会把用户正在用的那份 Kitty Tools、或者别的 agent 正在跑的测试一起杀掉。

## 和 mac 版统一什么（2026-10-26）

用户定的方向：**界面尽量和 mac 一致**（`PLAN-v7.md`，U1–U6 已拍板）。方案没写到、拿不准的界面问题，按下面两张单子判断。

**2026-12-11 用户收紧了**：「注意整个样式和布局都要对齐 macOS。如果实在有不能对齐的就标注出来。现在 Windows 设置界面就和 macOS 不一样」。从 PLAN-v38 起：

- **样式和布局一律照 mac**，包括设置窗：**推翻 PLAN-v7 U6**，设置窗不再是 Windows 11 设置的样子（NavigationView + 设置卡），改成 mac 的侧栏 + 分组表单（侧栏、页头、分组、行高、说明文字的位置、推进行、子页的返回钮、「高级」都照 mac，PLAN-v44）。
- 「和 Windows 用户已经习惯的做法冲突」**不再是样式、布局不一样的理由**；键盘习惯（Alt + ←、Delete 删、Ctrl 的写法）可以**另外加上**，但不能拿它换掉 mac 的样子。
- 留下的不一样只能是**做不到**：系统画的（标题栏的三个钮、DWM 的圆角和阴影、右键菜单、文件对话框、通知）、mac 的字体和 SF 符号在 Windows 上不能用、要放弃系统材质 / 阴影 / 无障碍才做得到的。每一条都写进 `MAC-DIFF.md`「长期例外」并写明**为什么做不到**；MAC-DIFF 里原来那些「照 Windows 习惯」的长期例外，逐条改成照 mac，或者补上做不到的原因。
- 下面「跟 Windows 走」那张单子照这个读：「设置窗的外壳」一条作废；其余几条只因为是系统画的或者做不到才留着。

**跟 mac 走**（规格是 Whisker：`.claude/skills/mac-whisker/`；尺寸、字号、颜色怎么换算看 PLAN-v7 §2）：

- **品牌**：App 图标、角色、品牌粉、家族色、翻译服务的标识色和 logo。
- **功能和行为**：怎么去重、怎么排序、怎么出结果、有哪些快捷动作、怎么撤销，以及各项默认值。
- **布局**：剪贴板是单列透镜，启动器是单行，翻译浮窗分三层，还有搜索线、「动词 + 键帽」的底栏、两段式截图工具栏。
- **图标**（PLAN-v75）：每个图标和 mac 那处是同一个意思、同一个样子。全部从 `Shell/Glyphs.cs` 取（每个常量写着对应的 mac 符号），字在随包的 `Resources/KittyIcons.ttf`（App.xaml 的 `SymbolThemeFontFamily`）；不走 XAML 字体的用 `Shell/IconShape.cs` 或 `MenuBitmaps` 照 `Shell/IconPaths.cs` 画。色块里的功能图标照旧是两边共用的 `Shell/FeatureIcons.cs`。
  **不要直接写 Segoe 的码点，也不要在代码里另画**：字体里没有的先在 Mac 上加（`icons/ui/<名字>.svg` + `codepoints.txt` 一行，跑 `swift -O icons/build-icons.swift ui`），单测 `IconFontTests` 会查。SF 符号只许用在 Apple 平台，新图标自己画，不描它的轮廓。
  **字号写 mac 的点数 × 1.29**（这套字四周留边，直接写点数会小两成；PLAN-v75 §1），截图和录制的深色栏用 `SelectionOverlayWindow.BarGlyphSize`。
- **刻度**：间距、各种文字用多大的字、颜色的值、强调色 8 色，以及强调色只用在哪些地方。
- **动效**：七条曲线和它们的用法；回弹（bounce）不超过 0.25；系统关了动画效果时只留淡入淡出。
- **文案**：功能名、设置项的名字和分组、提示语、更新日志的写法。同一个动作，全 App 用同一个名字、同一个图标。
- **数据**：导出、同步、片段占位符的格式（PLAN-v3 §1.5、PLAN-v5）。

**跟 Windows 走**（系统画的东西，或者 Windows 用户靠手感记住的东西）：

- **窗口外壳**：DWM 画的 8 圆角、系统阴影、亚克力 / Mica；窗口退场不淡出（PLAN-v7 §1）。
- ~~**设置窗的外壳**：Windows 11 设置的样子，NavigationView + 设置卡（U6）；里面的内容对齐 mac。~~ 2026-12-11 作废，改成 mac 的侧栏 + 分组表单（见上）。
- **字体**：Segoe UI Variable、Cascadia Mono。
- ~~**图标字体**：Segoe Fluent Icons。~~ 2027-01-01 作废（PLAN-v75，用户要两边是一套图标）：图标跟 mac 走，见上面。
- **常驻入口**：托盘，不是菜单栏。刘海岛 2026-12-30 起照 mac 做（PLAN-v61）：插件「刘海岛」，外形能选刘海或胶囊。
- **快捷键**：写成 `Ctrl + Shift + S`，不写 ⌘ ⌥ 这些符号。默认键避开 Windows 和常用软件已经占用的组合，PLAN.md 里定过的照旧。
- **系统自己的东西**：右键菜单、文件对话框、通知、开始菜单、读屏（UIA），都用系统的。

**两边冲突时**：

- 先照 mac 做。
- 只有两种情况按 Windows 来，并在报告的「替用户定的」里写清楚：
  - 做到 mac 那样，要放弃系统的材质、阴影或无障碍；
  - 和 Windows 用户已经习惯的做法冲突。
- mac 后来新加的功能（比如截图历史、长图标注）：功能跟上，界面按上面两张单子画。
- 现在实际和 mac 不一样的地方（长期例外 / 还没对齐）记在 `MAC-DIFF.md`，改了界面顺手更新那一页。

## 提交、分支、截图

- **只推 `origin`（`github.com/YyAdnBug/kitty-tools`）**，不推任何 fork。推送失败先 `git fetch origin && git rebase origin/windows` 再推；还不行就停下来报告，不要换远端。
- **分支**（2026-10-30 起）：在 `windows` 上做（原来叫 `windows-wip`，GitHub 上改名过来的；本地检出 `git branch -m windows-wip windows && git fetch origin --prune && git branch -u origin/windows windows`）；`windows-next` 上做完的那几批 2026-10-30 已并进来、随 windows-v0.1.0 发布，分支已删，以后新功能都在 `windows` 上做。`main` 只放介绍、`macos` 是 mac 版，两边都不碰、不 rebase。审查方也会往这个分支提交文档（`REVIEW.md`、方案的修订），所以推送前一定先 rebase 到 `origin/windows`。**绝不强推**，也不改写已经推上去的提交。
- **提交格式**：`<type>(win): <description>`，type 取 feat / fix / ui / refactor / docs / perf / build / chore。标题一行、70 字以内；空一行写正文，**正文就是这批的报告**。一批可以拆成几个提交，报告写在最后一个里。
- **截图**：推到孤儿分支 `windows-shots`（`git worktree add ../kitty-shots windows-shots` 之后在那个目录里提交、推送），每批一个目录、6–10 张、单张 < 500 KB；动效录 3–5 秒的短视频（mp4 < 5 MB）也放这里。
- **截图里不能有别的东西**（`windows-shots` 在公开仓库里）：只截我们自己的窗口（按窗口矩形裁，或只抓我们的 HWND）；录屏要验证时，先开一个自己的满屏测试图案窗口，只录它。整个桌面的图一律不推；推之前自己看一遍，不能出现别的 App、别的对话、IP、账号。
- **`windows-shots` 在 2026-10-25 被改写过**（删了五张拍到整个桌面的图）：下次往那里提交前，先在 `../kitty-shots` 目录里 `git fetch origin && git reset --hard origin/windows-shots`。不要 pull、也不要 rebase 本地旧的那条分支，否则删掉的图会被带回来。
- **提交信息用不带 BOM 的 UTF-8**：写进文件再 `git commit -F`；PowerShell 7 用 `Set-Content -Encoding utf8NoBOM`（5.1 的 `-Encoding UTF8` 会带 BOM）。
- 拿不准的系统行为：先查 learn.microsoft.com，或看 PowerToys 源码（MIT）怎么做。
- 用中文写文档和报告，代码注释可以写中文。

## 常用命令（仓库根目录执行）

```powershell
# 构建、单测
dotnet build windows/KittyTools.slnx -c Debug -p:Platform=x64
dotnet test windows/KittyTools.Tests

# 拉识字的模型（PP-OCRv6 small，两个 .onnx 约 31 MB，不进仓库；新检出、新 worktree 跑一次，已经有的跳过）。
# 没拉也能编能跑（识字走系统的），Release 发布缺模型会失败；build-release.ps1 自己会拉
powershell -NoProfile -ExecutionPolicy Bypass -File windows/tools/fetch-ocr-models.ps1

# 识字自检：拿一个目录的图认一遍，和答案、系统识字比，报告和行框图写到 out（windows/reference/ppocr/fixtures 是标准那一套；只在 Dev / 测试档认）
KittyTools.exe --ocr-probe=windows/reference/ppocr/fixtures --ocr-probe-out=<目录>

# 联网冒烟：真的请求内置智谱，默认不跑
$env:KITTY_LIVE_TRANSLATE = "1"; dotnet test windows/KittyTools.Tests

# AOT 发布（检查零警告、PRI 齐全）
dotnet publish windows/KittyTools/KittyTools.csproj -c Release -r win-x64

# 内存探针（每步空闲 30 s；_FAST=1 只用来调探针本身）
$env:KITTY_MEMORY_PROBE = "1"

# 打 zip + 安装包（-setup.exe）+ 各自的 .sha256 + 发布说明（产物在 windows/build/release/<版本>/）
pwsh windows/build-release.ps1

# 测试版：编、打包、拼清单和说明，不传（带 -Publish 才传，先问用户）
pwsh windows/build-beta.ps1

# 安装程序端到端（PLAN-setup §5，全程测试名 + 临时目录）
pwsh windows/tools/setup-e2e.ps1 -Zip windows/build/release/<版本>/KittyTools-<版本>-windows-x64.zip

# 改了录屏 HDR 换算的着色器 KittyTools/Recording/HdrToSdr.hlsl 以后，重新生成 HdrToSdrShaders.cs（要 Windows SDK 的 fxc）
powershell -ExecutionPolicy Bypass -File windows/tools/hdr-shader.ps1
```

在 Mac 上生成好、提交进来的素材（Windows 上不用、也没法重新生成）：

- 拼音表 `KittyTools.Core/Resources/pinyin.txt`（`swift windows/tools/pinyin-table.swift`）；
- 应用图标 `KittyTools/Resources/AppIcon.ico` 和 `installer/wizard-*.png`（`swift windows/tools/app-icon.swift`，要 Xcode；源是 mac 的 `AppIcon.icon`）；录制中、状态屏、粘贴队列、暂停记录的角标和有新版本的小圆点不出图，运行时画在托盘图标上（`Shell/MenuBitmaps.cs` 画、`Shell/Tray.cs` 换）；
- 单色的托盘图标：`KittyTools/Shell/TrayGlyph.cs` 里那段路径（`swift windows/tools/tray-icon.swift`，照 mac 的菜单栏剪影算出一行 "F1 M…"，贴进去，别手改）；
- 同步格式样本 `KittyTools.Tests/Fixtures/sync-golden.json`（`swift windows/tools/sync-golden.swift`，第五版用）。
- 图标字体 `KittyTools/Resources/KittyIcons.ttf` 和同一批图标的路径 `KittyTools/Shell/IconPaths.cs`（在仓库根跑 `swift -O icons/build-icons.swift ui`，源是 `icons/ui/`；PLAN-v75）。
- 功能图标 `KittyTools/Shell/FeatureIcons.cs`（在仓库根跑 `swift icons/build-icons.swift windows`，源是 `icons/feature/*.svg`，和 mac 共用；2026-10-30）。
- 识字认码的单测图 `KittyTools.Tests/Fixtures/barcodes/`（`swift windows/tools/barcode-fixtures.swift`，CoreImage 生成、Vision 核对；REVIEW R105）。
