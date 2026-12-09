---
name: mac-dock-preview
description: 程序坞预览（第九族）的行为红线速查：私有接口和退路、听程序坞、列窗口、缩略图、切 / 关窗口、面板和时机（按鼠标位置收、不用滚动）、默认关和授权、内存、测试口径。改 KittyTools/DockPreview/** 或 Settings/DockPreviewTab.swift 前先读。
---

# mac-dock-preview（速查）

完整规矩在同目录 `rule.md`；长相和动效在 `mac-whisker` 技能的 `dock-preview.md`。动手前读全文；下面只是最容易被忘的几条。

- 私有接口只在 `WindowServer.swift`，运行时 `dlsym`、取不到就退回公开做法；**加新的私有接口先问用户**；第一次取符号在主线程（`prepare()`）。
- 「当 key」事件：0x100 清零、只发按下、坐标在窗口外很远（AltTab 踩过的坑），别改回老写法。
- 程序坞是 LSUIElement、没有启动通知：靠每 5 秒体检重挂。图标位置用之前 `currentFrame` 重读。
- 收不收按鼠标位置（弹着时 0.1 s 一次 `keepsOpen` + `Linger`），**不用追踪区进出**；面板永不当 key，**不用滚动视图**，放不下换行。
- 不在任何桌面上的窗口不列；缩略图一扇扇串行截；配进程先解开链接（Safari 是链接）。
- 功能开关默认关；空闲回收时收着的面板整块放掉。
- 单测只测纯函数；探针 `TEST_RUNNER_KITTY_DOCK_PROBE=1`（内存那项在屏幕右上角放一块几乎透明的面板约两秒）；截图自检 `SnapshotProbeTests.dockPreview()`；不切 / 关窗口、不挪鼠标。
- ⌘Tab 时（`SwitcherWatcher`）：系统切换器照旧、只读它的选中（`AXProcessSwitcherList`），只在按着 ⌘ 时找；切换器开着时不按鼠标位置收，点一张先发 Esc 收起系统切换器。
- 点图标收起前台 App（`DockClick`，issue #75，默认关）：全局鼠标监听**只听不吞**、松开后 0.15 秒再收；隐藏（默认）的恢复交给程序坞；最小化记下收了哪几扇；「有多扇窗口时」全部收起 / 只收最前面的 / 不收（只有一扇才收）；记录里还有最小化着的就单击还原（不看屏上还有没有窗口）；双击的第二下接着第一下做（收起 → 收剩下的，还原 → 还原全部），别让它把第一下取消了就算完；全屏、Kitty 自己照系统原样，访达只在隐藏时不收。
