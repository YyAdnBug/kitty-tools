# Kitty Tools Windows 版：第三十一版方案（插件「平滑滚动」「睡眠关蓝牙」）

2026-12-06。用户：「继续查找，继续对齐 macOS，直至全部完成。你可以开启多个会话」。之前又说过「所有的功能都在当前电脑实现，然后我让 Windows 的 Agent 去核对」。
mac 的插件里平滑滚动、睡眠关蓝牙 Windows 一直「先不跟」（PLAN-v26 §3、PLAN-v29 §3），这一版跟上。

**状态：审查方在 Mac 上写完了，一行没编译、没跑单测、没上机**；Windows 这边核验（编译、单测、手测 2430–2479）。交接在 `REVIEW.md`「PLAN-v31」（R136–R141），
进 0.6.0（还没发布；版本号不改，更新日志在本页末尾，主会话收进 `changelog.json`）。起点是 `claude/win-align-fc540b`（PLAN-v29 第 1–9 批）。

## 0. 对照的 mac

- 平滑滚动：0.10.0 `f9252831`（新插件）、0.10.1 `02681c21`（按修饰键缩放先停滑、钉图滚轮缩放幅度）、0.10.1 `2614ae4a`（认出妙控鼠标，Windows 不适用）、
  0.10.1 `e4585d3c` / 0.10.2 `2f28573d`（说明收进 ⓘ、两条滑块的「恢复默认」）、0.10.3 `bd4141a8` + `78b95f4d`（issue #50：滑着换窗口，剩下那段留在原来的窗口）、
  0.10.5 `b0504b6e`（点击不等拦截）、0.10.6 `28ba3264`（issue #71：屏幕边上拨滚轮调亮度、音量）。最终样子：`origin/macos` 的 `SmoothScroll/`、`Settings/SmoothScrollTab.swift`。
- 睡眠关蓝牙：0.10.0 `a61fe002`（新插件）。最终样子：`BluetoothSnooze/BluetoothSnooze.swift`、`Settings/BluetoothSnoozeTab.swift`。
- 插件的介绍（一句话、后台、授权、启动器里的词）：`Shell/Plugin.swift`、`Shell/Feature.swift`；设置项 id：`Settings/SettingsIndex.swift` 的 `smoothScroll.*`、`bluetoothSnooze.*`；
  偏好键：`Storage/Prefs.swift`；哪些同步：`Storage/SettingsSync.swift` 的 `localKeys`（反向、边上的滚轮、两个插件添没添加都留在本机）。

## 1. 清单

规模：小 = 一两天以内；中 = 一批里的一块。

### 平滑滚动（S）

| # | mac 做了什么 | Windows 现在 | 怎么做 | 规模 |
|---|---|---|---|---|
| S1 | 普通鼠标的滚轮像触控板那样滑着滚：每格加进「还没滚完的」，一帧帧放出去（指数逼近，τ 由「平滑程度」定），整数像素零头攒着补；往回拨扔掉剩下的；滚轮抖一下（一串里夹一格反向）不理 | 没有 | 纯函数照搬进 `Core/ScrollSmoothing.cs`（`ScrollSettings`、`Decide`、`Halts`、`ScrollMotion`、`WheelBounce`），单位换成滚轮单位（一格 120 × 滚动距离 50–300%）；执行层 `SmoothScroll/ScrollHook.cs`：WH_MOUSE_LL 钩子线程 + 注入线程（SendInput，`dwExtraInfo` 记号 'KTSC'，约 120 帧 / 秒，高精度可等待计时器） | 中 |
| S2 | 鼠标能单独上下 / 左右反向；触控板不变（连续的、带阶段的放过；妙控鼠标只反向） | 没有 | 一格一格的（delta 是 120 的整数倍）才归它管；不是整数倍的（精确式触控板、高分辨率滚轮）原样放过、也不反向；别的程序注入的（远程控制、自动化、我们自己的帧）原样放过。反向的那一格吞掉、当场发反过来的 | 小 |
| S3 | ⌥ 临时不平滑；⇧ 改成左右滚（照样平滑）；⌘ / ⌃ 交给 App 缩放；按着修饰键拨一格先停掉滑着的那段 | 没有 | Alt 不平滑、Ctrl 不平滑（缩放），反向照样；**Shift 照样平滑、仍是竖着的滚轮**（替用户定的 1）；不归平滑管、有距离的一格先停 | 小 |
| S4 | 游戏（App 分类）、13 个虚拟机 / 远程桌面自动照原样；停用名单；Kitty 启动台、截图框选当 key 时不平滑 | 没有 | 自带 20 个 exe（远程桌面、Hyper-V、沙盒、VMware、VirtualBox、TeamViewer、AnyDesk、VNC、Parsec、Moonlight、Citrix、RustDesk、ToDesk、向日葵）；游戏 = 全屏 D3D / 放映（`SHQueryUserNotificationState`，同 设置 › 快捷键 的全屏游戏，换前台时查、之后最多一秒再查）；停用名单存 exe 名（同剪贴板「不记录这些应用」那张表）；我们自己的截图框选、长截图在跑时照原样 | 小 |
| S5 | 滑着时换窗口，剩下那段留在原来的窗口（issue #50）；点击不被拖慢（0.10.5：鼠标按下只听不拦） | 没有 | 每格记下光标下的顶层窗口；光标还在它上面时 SendInput，挪走了 PostMessage(WM_MOUSEWHEEL) 投回拨那一格时光标下的窗口；换了地方（另一个顶层窗口、挪开 40 像素以上）扔掉剩下的。**低级钩子线程上只有钩子**：鼠标按下只看一眼「在滑吗」、投一个「停」、立刻放行；不发事件、不碰窗口（WindowFromPoint 可能等别的程序回话，放在注入线程） | 中 |
| S6 | 屏幕边上拨滚轮调亮度 / 音量（issue #71）：四条边各选关 / 亮度 / 音量，几块屏只认外沿，按着修饰键、停用的 App 里照常滚 | 没有 | 认边、算方向是纯函数（`EdgeAt`、`EdgeStep`）；音量发系统的音量键（同启动器 volup，出系统的音量浮窗，一格 2%）；亮度 `SmoothScroll/Brightness.cs`：指针下那块屏先问 DDC/CI（dxva2），不答再 WMI（`WmiMonitorBrightnessMethods`，笔记本自己的屏），一格一成；调完底部轻提示写百分比；**一块能调的屏都没有时「亮度」那一档不出**、已经选了的当关 | 中 |
| S7 | 设置页：平滑程度、滚动距离（+ 恢复默认）、上下 / 左右反向、屏幕边上的滚轮、停用名单、权限（辅助功能）；别的改滚轮的工具开着时橙字 | 没有 | `Settings/SettingsWindow.SmoothScroll.cs`，四组同 mac；Windows 没有「权限」（低级钩子不要授权），钩子装不上、别的改滚轮的工具（SmoothScroll、X-Mouse Button Control、WizMouse、KatMouse）开着时页头下面橙字 | 小 |

### 睡眠关蓝牙（B）

| # | mac 做了什么 | Windows 现在 | 怎么做 | 规模 |
|---|---|---|---|---|
| B1 | 合上盖子睡下去时关蓝牙（`willSleep`），「只在合上盖子时关」关掉 = 每次睡眠都关；接着外接显示器时不关 | 没有 | 睡眠用现有的电源通知（`PBT_APMSUSPEND`，`HiddenWindow`）；合盖用 `RegisterPowerSettingNotification(GUID_LIDSWITCH_STATE_CHANGE)`（注册时先报一次现在的状态）；外接显示器看 `QueryDisplayConfig` 亮着的路径里有没有不是内屏的（`BluetoothSnoozeRules.HasExternalDisplay`） | 小 |
| B2 | 醒来只打开睡前自己关掉的（先记再关）；5 秒没开再试一次，再 5 秒刘海岛说一声；插件启动、移除时也看那一笔 | 没有 | 同 mac：`BluetoothSnoozeHeld` 先存再关；`PBT_APMRESUMEAUTOMATIC` / `PBT_APMRESUMESUSPEND` 打开、两次核对，第二次还没开底部轻提示带「打开设置」 | 小 |
| B3 | 开关蓝牙：私有的 IOBluetooth；要蓝牙授权 | 没有 | `Windows.Devices.Radios`（`Radio.RequestAccessAsync` → `GetRadiosAsync` 取 `RadioKind.Bluetooth` → `SetStateAsync`）。**没有包身份的桌面程序能用**（常见的那段 PowerShell 开关蓝牙脚本就是这么调的，powershell.exe 没有包身份）；要 设置 › 隐私和安全性 › 无线电「允许应用控制设备无线电」开着，没开时这个插件什么都不做、设置页「去打开」（`ms-settings:privacy-radios`） | 小 |
| B4 | 只在 MacBook 上有（有盖子、接口在） | 没有 | `GetPwrCapabilities` 的 `LidPresent`：台式机上这个插件不出现（`Features.IsAvailable`：不进全部插件、启动器，开关读成关） | 小 |
| B5 | 设置页：两个开关、「上次」那一行、权限 | 没有 | `Settings/SettingsWindow.BluetoothSnooze.cs`，同 mac；「上次」那一行是纯函数（`BluetoothSnoozeRules.History`） | 小 |

### 插件的框架（P）

| # | 做了什么 |
|---|---|
| P1 | `Shell/Feature.cs`：`Feature.BluetoothSnooze`、`Feature.SmoothScroll` 加在保持唤醒后面（同 mac 的顺序），键 `bluetoothSnooze` / `smoothScroll`（同 mac rawValue），一句话、后台、授权、启动器里的词照 mac；新加 `IsAvailable`（`IsOn`、`Plugins` 都看它） |
| P2 | 全部插件页一张卡（色块用各自的功能图标：`icons/feature/kitty.smooth.scroll.svg`、`kitty.bluetooth.snooze.svg` 从 mac 拷来、`swift icons/build-icons.swift windows` 重新生成 `FeatureIcons.cs`），家族色照 mac（橄榄绿、午夜蓝）；启动器「添加…插件」那一行的色块、图标跟着插件走（原来写死保持唤醒的） |
| P3 | 起停：`ShellRuntime` 启动时和 `ApplyFeatures` 调 `BluetoothSnoozeHost.Apply()` / `SmoothScrollHost.Apply()`；设置、前台、屏幕、醒来它们自己听（`SettingsService.Changed`、`HiddenWindow.Message`、`SetWinEventHook`） |
| P4 | 设置：键名照 mac Prefs；**和 mac 同步**的是 `smoothScrollStrength`、`smoothScrollSpeed`、`bluetoothSnoozeLidOnly`、`bluetoothSnoozeReopen`（Shared，102 项）；停用名单存 exe 名、只在 Windows 之间同步（C 组 `SmoothScrollExcludedApps`，22 项）；反向、边上的滚轮、两个插件添没添加留在本机（同 mac localKeys）。导出导入带程度、距离、反向、四条边、两个开关（键同 mac），停用名单另起 `smoothScrollExcludedExes`（同 `hotKeyBlockedExes`）；蓝牙那三个账（关了没开、上次关 / 开的时刻）不导出 |
| P5 | 设置项登记：`SettingsIndex` 加两页的 8 行（id 同 mac），侧栏搜索搜得到；两页从全部插件推进去（`SettingsSidebar.PluginPages`） |

## 2. 替用户定的

1. **Shift + 滚轮照样平滑、仍是竖着的滚轮**（mac 换成横向）：Windows 上「Shift + 滚轮 = 左右滚」是各个程序自己做的（浏览器、Office、资源管理器），发出去的每一帧 Shift 还按着，
   程序照它自己的习惯左右滚；替它换成横向的话，有的程序会再换回去（Shift + 横向滚轮在一些程序里是竖着滚）。不支持 Shift 横滚的程序里 Shift + 滚轮就是平滑的竖着滚。
2. **认触控板只看 delta 是不是 120 的整数倍**（mac 看「连续 / 带阶段」和发送设备）：Windows 的低级钩子拿不到是哪台设备发的。精确式触控板发的是 1 / 40 这类小 delta，原样放过；
   带高分辨率滚轮的鼠标（罗技 MX 这类开着高分辨率）一样放过、**也不反向**；有的老触控板驱动发 120 的整数倍，会被当成鼠标滚轮平滑。真要分设备得另开 Raw Input 对上每个事件，等真机反馈（`ponytail:`）。
3. **别的程序注入的滚轮一概放过**（mac 只放过自己的）：远程控制、自动化工具、老触控板驱动用 SendInput 发的滚轮不是手拨的，平滑它们会滑两遍。
4. **游戏 = 全屏 D3D / 放映**（`SHQueryUserNotificationState` 的 3 / 4，同 设置 › 快捷键「全屏游戏」；mac 看 App 自己写的分类）：Windows 的 exe 没有分类。窗口化的游戏自己加进停用名单。
   自带的停用名单比 mac 多了国内常用的远程控制（ToDesk、向日葵、RustDesk）。
5. **滑着时光标挪到别的窗口，剩下那段用 PostMessage 投回原来的窗口**（mac 是 postToPid）：SendInput 只能发给光标下的窗口；老式 Win32 和浏览器认投来的 WM_MOUSEWHEEL，
   不认的程序（部分 WinUI / UWP）剩下那截就停了——至少不会滚到别的窗口里去。投的坐标是物理像素，DPI 没感知的老程序在高缩放下可能落到旁边的子窗口（`ponytail:`）。
6. **帧率固定 120 帧 / 秒**（mac 按最快那块屏）：注入线程用高精度可等待计时器（Windows 10 1803 起；没有就退回普通的，约 64 帧）。60 Hz 屏上多发一倍的帧无害（程序按 delta 累加）。
7. **音量一格一档 = 系统音量键（2%）**，出系统的音量浮窗（mac 一格是系统的一档 1/16）；**亮度一格一成**，调指针下那块屏：DDC/CI 先、WMI 后；调完的百分比写在底部轻提示上
   （Windows 的亮度浮窗只给硬件键）。**一块能调的屏都没有**（台式机接的显示器没开 DDC/CI）时设置里没有「亮度」、已选了的当关（不吞滚轮）。
8. **平滑滚动没有「权限」一组**：低级鼠标钩子不要授权。以管理员身份运行的程序在前台时系统不把输入交给普通程序的低级钩子（UIPI），那里照系统原样，停用名单的 ⓘ 里写明。
9. **睡眠关蓝牙要的「权限」是「允许应用控制设备无线电」**（mac 是蓝牙授权）：没开时页面最上面一组「权限」说清楚、「去打开」；从系统设置回来（设置窗重新激活）再问一次。
10. **睡前不等关蓝牙做完**（同 mac 的 ponytail）：`PBT_APMSUSPEND` 里发出 `SetStateAsync` 就返回；实测关不及时再改成等它最多一秒半。
11. **只在有盖子的电脑上有**：看 `GetPwrCapabilities` 的 `LidPresent`（Surface 这类键盘盖的机器也算有）。
12. 截图自检（`--ui-snapshots`）**没加这两页**：拍的时候要添加插件，平滑滚动会在测试档里真的装上鼠标钩子（拍的那几秒里用户的滚轮被平滑），睡眠关蓝牙会问一次无线电授权。
    手动截图（设置 › 插件 › 平滑滚动 / 睡眠关蓝牙）。

## 3. 没做的

- mac 0.10.1 认妙控鼠标（`2614ae4a`）：Windows 没有妙控鼠标的驱动场景，不适用。
- mac 的平滑滚动实机自检（liveProbe / record）：没搬，HANDTEST 里真机走；要的话照 `InputBlock` 的 Probe 模式加（钩子只认带记号的注入事件）。
- 新功能标记（WhatsNew）：没挂，主会话发版时挑。

## 4. 更新日志（主会话收进 `changelog.json` 的 0.6.0）

```json
{ "type": "feat", "text": "新插件「平滑滚动」：普通鼠标的滚轮像触控板那样滑着滚，滑多久、拨一格滚多远都能调；鼠标能单独上下、左右反向（触控板不变）；按住 Alt 临时不平滑；虚拟机、远程桌面、全屏的游戏自动照原样，别的程序也能加进停用名单；鼠标指针顶在屏幕边上拨滚轮能调亮度、音量" },
{ "type": "feat", "text": "新插件「睡眠关蓝牙」：合上盖子睡下去时关掉蓝牙，放进包里不会被蓝牙鼠标、键盘弄醒，醒来只打开睡前自己关掉的蓝牙；接着外接显示器时不关，也能改成每次睡眠都关。只在笔记本上有，要在系统设置里允许应用控制无线电" }
```

summary 里可以加一句：「新插件平滑滚动、睡眠关蓝牙」。
