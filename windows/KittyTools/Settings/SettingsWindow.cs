// 设置窗：照 mac 的设置窗（PLAN-v44，2026-12-11 推翻 PLAN-v7 U6 的 Windows 11 设置样子）：左边整高的侧栏（搜索、分组、色块的行），
// 右边工具栏（有上一级时的 ‹ + 页名）、钉住的页头（一句说明 + 总开关；页名只在工具栏里，PLAN-v53）、分组表单。外壳在 SettingsWindow.Sidebar.cs，Mica 透在侧栏下面。
// 2026-10-29 用户要求各页的布局和 mac 一致：侧栏同序、顶上「搜索设置」、关于用 App 图标、记住上次的页；
// 每组的说明写在组下面（脚注）；功能的总开关在页头右边，功能关着时下面变灰（同 mac gated）；和 mac 不一样的地方见 MAC-DIFF.md。
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using KittyTools.Infrastructure;
using KittyTools.Core;
using KittyTools.Ui;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.Windows.Storage.Pickers;
using Windows.System;
using Windows.UI;
using Windows.UI.Core;
using Windows.Win32;

namespace KittyTools;

internal sealed partial class SettingsWindow : Window
{
    private readonly Grid _shell;
    private readonly TextBox _search;
    private readonly ScrollViewer _scroll;

    /// <summary>表单那一栏（滚的那一块）；建「高级…」表单时暂时换成表单里那一栏（ShowAdvancedSheet）。</summary>
    private StackPanel _content;

    /// <summary>页头（PLAN-v44：mac 的页头在表单外面，表单在它下面滚）。</summary>
    private readonly StackPanel _pinned;
    private readonly Windows.Win32.Foundation.HWND _hwnd;
    private readonly int _width;
    private readonly int _height;

    private bool _firstRun;
    private bool? _microphoneAllowed;

    /// <summary>通用页「登录时自动打开」画的是哪种（<see cref="LoginState"/>）：从 Windows 设置回来不一样了就重画。</summary>
    private (bool On, bool Blocked) _login;

    // 功能关着时这一页变灰（mac gated(by:)）：从 _gateFrom 起加的都变灰、不接点击，_ungated 里的（清空、导出这类管数据的）除外。跟着这一页走（PageForm）。
    private Feature? _gateFeature
    {
        get => _page.GateFeature;
        set => _page.GateFeature = value;
    }

    private int _gateFrom
    {
        get => _page.GateFrom;
        set => _page.GateFrom = value;
    }

    private HashSet<UIElement> _ungated => _page.Ungated;

    /// <summary>侧栏点了哪一页、右边换到了哪一页（Core SettingsPick：点下去先挪选中块，下一拍才建新的一页）。</summary>
    private readonly SettingsPick _pick = new("general");

    /// <summary>右边此刻是哪一页；直接换到一页时，侧栏点了还没换过去的那一下作废。</summary>
    private string _currentPage
    {
        get => _pick.Page;
        set => _pick.Go(value);
    }

    private string? _recordingActionValue;

    /// <summary>正在录哪个快捷键；录着的时候设置先不同步（PLAN-v21，mac isBusy）。</summary>
    private string? _recordingAction
    {
        get => _recordingActionValue;
        set
        {
            var was = _recordingActionValue is not null;
            _recordingActionValue = value;
            RecordingHotKey = value is not null;
            // 录着的时候全局热键全停（PLAN-v23 H1，mac center.suspend）：不然按到别的动作的键，那个动作直接触发、录不上
            if (was != RecordingHotKey)
            {
                ShellRuntime.Instance?.HotKeys.Hold(RecordingHotKey, SettingsService.Current);
            }
        }
    }

    /// <summary>设置窗里正在录快捷键。</summary>
    internal static bool RecordingHotKey { get; private set; }

    // REVIEW R44：别处存了设置（截图记上次区域、翻译窗记位置、托盘里的开关、同步……）时不当场重建这一页，
    // 只记下来，等窗口下次显示、或者从别的窗口切回来时再建；在这一页里自己改的，控件已经是新值，不用重建。
    private bool _stale;
    private bool _active;

    // 侧栏顺序同 mac：通用 ｜ 剪贴板 / 启动器 / 翻译 ｜ 截图 / 录制 ｜ 插件 ｜ 快捷键 / 关于（mac 独有的几页没有；分组见 Core SettingsSidebar）。
    // 插件的页（片段、便签、提醒、状态屏、保持唤醒……）不进侧栏，从「插件」推进去（PLAN-v44 复查，同 mac SettingsPage 的先后：插件页在片段前面）。
    // 色块是和 mac 共用的功能图标（FeatureIcons，PLAN-v10 §6）。
    private static readonly (string Tag, string Title, string Glyph)[] Pages =
    {
        ("general", "通用", FeatureIcons.General),
        ("clipboard", "剪贴板", FeatureIcons.Clipboard),
        ("launcher", "启动器", FeatureIcons.Launcher),
        ("translate", "翻译", FeatureIcons.Translate),
        ("screenshot", "截图", FeatureIcons.Screenshot),
        ("record", "录制", FeatureIcons.Record),
        // 插件（PLAN-v28 D2，同 mac 0.10.3）：侧栏只留一行「插件」，点进去是全部插件；便签、提醒、状态屏、保持唤醒这些插件的页从那里推进去
        ("plugins", "插件", Glyphs.PuzzleFilled),
        // 片段（PLAN-v29 C1，mac SnippetsTab；PLAN-v48 起是插件，同 mac 排在插件最前面）
        ("snippets", "片段", FeatureIcons.Snippets),
        ("notes", "便签", FeatureIcons.Notes),
        ("reminders", "提醒", FeatureIcons.Reminders),
        ("statusScreen", "状态屏", FeatureIcons.StatusScreen),
        // 窗口切换器、窗口布局（插件，PLAN-v55）：也从全部插件推进去
        ("windowSwitcher", "窗口切换器", FeatureIcons.DockPreview),
        ("windowLayout", "窗口布局", WindowLayoutGlyphs.Plugin),
        ("island", "刘海岛", FeatureIcons.Island),
        ("keepAwake", "保持唤醒", FeatureIcons.KeepAwake),
        // PLAN-v31 插件（同 mac 排在保持唤醒后面）：也从全部插件推进去
        ("bluetoothSnooze", "睡眠关蓝牙", FeatureIcons.BluetoothSnooze),
        ("smoothScroll", "平滑滚动", FeatureIcons.SmoothScroll),
        // App 快捷键（插件，PLAN-v32）：同保持唤醒，从全部插件推进去
        ("appShortcuts", "App 快捷键", FeatureIcons.AppShortcuts),
        // PLAN-v33 插件（mac 访达右键）：也从全部插件推进去
        ("finderMenu", "资源管理器右键", FeatureIcons.FinderMenu),
        ("hotkeys", "快捷键", FeatureIcons.Hotkeys),
        ("about", "关于", FeatureIcons.About),
    };

    /// <summary>侧栏「搜索设置」里的字；侧栏上次按什么排的（没变就不重排）。</summary>
    private string _sidebarQuery = string.Empty;
    private string _sidebarSignature = string.Empty;

    /// <summary>设置窗里此刻标「新」的（PLAN-v16 G3：看着的那页不闪掉，换页才没）。</summary>
    private HashSet<string> _whatsNewShown = new();

    /// <summary>侧栏「搜索设置」按页名和这些词筛（同 mac SettingsPage.keywords，换成 Windows 上的说法）。</summary>
    private static readonly Dictionary<string, string[]> PageKeywords = new()
    {
        ["general"] = new[]
        {
            "外观", "浅色", "深色", "暗黑", "主题", "跟随系统", "强调色", "主题色", "颜色", "开机", "登录", "自启", "启动", "权限", "麦克风",
            "隐私", "导出", "导入", "备份", "恢复", "迁移", "换电脑", "配置", "功能", "模块", "关闭", "停用", "启用", "不用",
            "同步", "OneDrive", "云盘", "多台", "几台", "另一台", "数据", "数据目录", "目录", "文件夹", "卸载", "移除",
            "插件", "添加",
            "提示", "轻提示", "通知", "灵动岛", "刘海", "顶部",
            // 没添加的插件的词不写在这里：Core SettingsSearch.Matching 把它们算成插件页对上（PLAN-v23 W5；PLAN-v44 复查同 mac 插件页改版 A4，原来是通用页）
        },
        ["plugins"] = new[] { "插件", "扩展", "添加", "移除", "更多功能", "全部插件", "新插件" },
        // PLAN-v31，同 mac SettingsPage.keywords
        ["bluetoothSnooze"] = new[]
        {
            "蓝牙", "Bluetooth", "睡眠", "休眠", "合盖", "盖子", "唤醒", "误唤醒", "鼠标", "键盘", "耳机", "外接显示器", "包里", "插件", "移除",
        },
        ["smoothScroll"] = new[]
        {
            "平滑", "平滑滚动", "滚动", "滚轮", "鼠标", "顺滑", "smooth", "scroll", "反向", "方向", "惯性", "距离", "速度", "停用", "游戏", "虚拟机", "远程桌面", "亮度", "音量", "边缘",
            "插件", "移除",
        },
        // App 快捷键（PLAN-v32，mac SettingsPage.appShortcuts 的词，⌘ 换成 Windows 的键）
        ["appShortcuts"] = new[] { "按住", "长按", "Ctrl", "Alt", "Win", "菜单", "菜单栏", "快捷键列表", "快捷键提示", "当前程序", "多久", "插件", "移除" },
        // PLAN-v33，同 mac SettingsPage.keywords（访达换成资源管理器）
        ["finderMenu"] = new[]
        {
            "右键", "右键菜单", "上下文菜单", "资源管理器", "访达", "拷贝路径", "复制路径", "名称", "新建", "文本文件", "移动", "复制", "压缩", "解压", "zip", "7z",
            "tar", "tar.gz", "tgz", "识字", "图中文字", "跳过", "插件", "移除",
        },
        // PLAN-v55：切换器的词照 mac 程序坞预览那一页里说切换窗口的
        ["windowSwitcher"] = new[]
        {
            "切换窗口", "窗口切换", "任务切换", "窗口", "缩略图", "预览", "最小化", "桌面", "Alt Tab", "Alt+Tab", "switcher", "windows", "插件", "移除",
        },
        // PLAN-v55，同 mac SettingsPage.keywords（辅助功能去掉：Windows 不用授权）
        ["windowLayout"] = new[]
        {
            "窗口", "分屏", "半屏", "左半屏", "右半屏", "四分之一", "三分之一", "三分之二", "最大化", "几乎最大化", "居中", "还原", "换屏", "上一块屏幕",
            "下一块屏幕", "显示器", "快捷键", "window", "snap", "tile", "maximize", "插件", "移除",
        },
        // PLAN-v61，同 mac SettingsPage.keywords（日程、音量那些 Windows 没有）
        ["island"] = new[]
        {
            "刘海", "灵动岛", "顶部胶囊", "胶囊", "那一张", "快捷动作", "排序", "最近的提示", "正在播放", "音乐", "封面", "切歌", "自动展开", "一直显示",
            "常驻", "暂存", "关闭刘海", "关掉刘海", "island", "notch", "插件", "移除",
        },
        ["keepAwake"] = new[]
        {
            "awake", "caffeinate", "防息屏", "防止睡眠", "不睡眠", "唤醒", "咖啡因", "屏幕", "屏幕常亮", "熄屏", "睡眠", "定时", "时段", "工作日", "全天",
            "下载", "后台任务", "插件", "移除",
        },
        ["clipboard"] = new[]
        {
            "历史", "天数", "保留", "永久", "图片", "占用", "预览", "链接", "网页", "网站", "格式", "纯文本", "识别", "文字", "OCR", "隐私",
            "密钥", "银行卡", "清空", "退出", "锁屏", "排除", "应用", "程序", "收藏", "收藏夹", "密码", "敏感", "标题", "透镜", "单击",
            "双击", "点击", "粘贴", "位置", "面板位置", "鼠标", "跟随鼠标", "上次位置", "面板大小", "恢复默认大小", "宽度", "行数",
        },
        // 片段（PLAN-v29 C1，mac SettingsPage.snippets 的词；「片段」从剪贴板的词里挪过来；PLAN-v48 起是插件）
        ["snippets"] = new[]
        {
            "片段", "模板", "常用语", "关键词", "展开", "自动展开", "替换", "缩写", "文本扩展", "文字替换", "邮箱", "签名", "占位符", "填空",
            "光标", "不展开", "密码管理器", "输入法", "插件", "移除",
        },
        ["launcher"] = new[]
        {
            "英文", "输入法", "书签", "浏览历史", "历史", "浏览器", "Edge", "Chrome", "Firefox", "Brave", "索引", "搜索", "引擎",
            "快捷链接", "关键词", "兜底", "使用记录", "常用", "最近", "收藏", "文件", "open", "find", "按键", "速查",
            "位置", "面板位置", "鼠标", "跟随鼠标", "上次位置", "面板大小", "恢复默认大小", "宽度", "行数",
            "脚本", "脚本命令", "命令", "别名", "写法", "AI", "新建脚本", "导入",
        },
        ["translate"] = new[]
        {
            "语言", "第一语言", "第二语言", "字号", "换行", "自动复制", "复制即译", "历史", "导出", "CSV", "Anki", "位置", "浮窗位置",
            "鼠标", "清空", "服务", "密钥", "查词", "词典", "单词", "音标", "例句", "生词本", "收藏", "智谱", "OpenAI", "Anthropic",
            "DeepL", "Google", "百度", "有道", "微软", "火山", "腾讯", "AI", "模型", "按键", "速查",
            "面板大小", "恢复默认大小", "朗读", "真人发音", "发音", "美音", "英音", "有道词典", "截图翻译", "盖回", "原位",
            "哔哩哔哩", "Index",
        },
        ["screenshot"] = new[]
        {
            "保存", "存储", "目录", "文件夹", "快门", "声音", "缩略图", "识字", "换行", "二维码", "标注", "长截图", "钉图", "截图历史", "按键", "速查",
            "工具栏", "靠右", "居中", "位置", "原色", "压暗", "滤镜", "取色", "颜色", "粉色",
            "拷贝", "复制", "文件", "PNG", "对拷线", "远程",
        },
        ["record"] = new[]
        {
            "录屏", "录音", "视频", "保存", "文件夹", "系统声音", "麦克风", "来源", "立即开始", "控制条", "帧率", "点按", "按键", "速查",
            "清晰度", "分辨率", "画质", "文件大小", "体积", "压缩", "倒数", "光标", "只显示快捷键",
            // 用户的说法（PLAN-v41，mac f0c40a27 S1：搜「GIF」停在录制页）；PLAN-v43：录成 GIF 在录制条上、不是设置的一行，修剪在视频卡上
            "GIF", "动图", "修剪", "剪辑",
        },
        ["statusScreen"] = new[]
        {
            "告示", "清洁", "擦屏幕", "请勿触碰", "马上回来", "防误触", "熄屏", "透出", "拦住", "拦截", "键盘", "鼠标", "退出", "密码", "Esc", "图标", "动画", "表情",
            "电源", "不睡眠", "常亮", "屏幕常亮", "自动结束", "选择状态", "插件", "移除",
        },
        ["notes"] = new[]
        {
            "便签", "笔记", "备忘", "便利贴", "快速记一条", "屏幕边缘", "药丸", "浮动", "Markdown", "引用", "字号", "行距", "任务", "导出", "导入", "最近删除", "归档", "插件", "移除",
        },
        ["reminders"] = new[]
        {
            "提醒", "定时", "闹钟", "喝水", "休息", "护眼", "久坐", "走走", "稍后", "催促", "错过", "全屏", "边框", "声音", "提示音", "朗读",
            "一次", "每天", "每周", "每月", "工作日", "间隔", "暂停", "插件", "移除",
        },
        ["hotkeys"] = new[]
        {
            "快捷键", "热键", "冲突", "录制", "恢复默认", "速查", "按键", "钉图", "停用", "游戏", "全屏", "截图时", "工具栏", "连按", "双击", "屏蔽", "不响应",
        },
        ["about"] = new[] { "版本", "更新", "日志", "发布", "检查更新", "自动检查", "欢迎", "引导" },
    };

    public SettingsWindow()
    {
        Title = T("{0} 设置", Paths.ProductName);
        _page = new PageForm();
        _content = _page.Content;
        // 表单那一栏：左右 20（mac 分组表单的边距；右边让出滚动条那一截）
        _scroll = new ScrollViewer
        {
            Content = _content,
            Padding = new Thickness(20, 10, 12, 28),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        // 页头的边距同 mac pageHeaderInsets（左右 20、上 14、下 2）
        _pinned = new StackPanel { Padding = new Thickness(20, 14, 20, 2) };

        // 侧栏顶上「搜索设置」（mac .searchable(placement: .sidebar)）：按页名和每页的关键词筛侧栏，最上面列对上的设置项。
        // 套无边框输入框的样子（PLAN-v7：不要 Fluent 的描边和聚焦时底部那道强调线；PLAN-v44 复查外壳 7）
        _search = new TextBox { PlaceholderText = T("搜索设置"), Style = Theme.Style("Kitty.InputStyle") };
        AutomationProperties.SetName(_search, T("搜索设置"));
        _search.TextChanged += (_, _) =>
        {
            if (_search.Text.Trim() != _sidebarQuery)
            {
                FilterPages(_search.Text);
            }
        };
        _search.KeyDown += (_, args) =>
        {
            // 搜索框里 Esc 先清空（同 mac 的搜索框）
            if (args.Key == VirtualKey.Escape && _search.Text.Length > 0)
            {
                args.Handled = true;
                _search.Text = string.Empty;
            }
            else if (args.Key == VirtualKey.Enter && _sidebarQuery.Length > 0)
            {
                // Enter 打开最上面那一条（mac onSubmit，2027-01-01，原来按了没反应）：有对上的设置项就落到那一行，只对上页名的去那一页
                args.Handled = true;
                if (SearchResults(_sidebarQuery).FirstOrDefault() is { } item)
                {
                    OpenItem(item.Id);
                }
                else if (ListedPages(_sidebarQuery).FirstOrDefault() is { } page)
                {
                    SelectPage(page);
                }
            }
        };

        _shell = BuildShell();
        foreach (var (tag, _, glyph) in Pages)
        {
            _pageItems[tag] = MakeSidebarRow(tag, glyph);
        }

        RebuildSidebar(force: true);

        _shell.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(OnRecordKeyDown), handledEventsToo: true);
        _shell.AddHandler(UIElement.KeyUpEvent, new KeyEventHandler(OnRecordKeyUp), handledEventsToo: true);
        // 子页回上一层（PLAN-v23 W3，mac 工具栏「‹」/ ⌘[）：Alt + ←、键盘上的「后退」键、鼠标的后退侧键
        _shell.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(OnBackKeyDown), handledEventsToo: true);
        _shell.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(OnBackPointerPressed), handledEventsToo: true);

        Content = _shell;
        // 内容通到标题栏（PLAN-v44：mac 的侧栏通到窗口顶，顶上那一条拖动窗口）
        ExtendIntoTitleBar();
        // 用 XAML 自带的 MicaBackdrop：深浅色跟着 _shell 的 RequestedTheme（设置里选的外观）走，窗口不在前台时
        // 系统换成纯色，同 Windows 设置。R31 去掉的是以前自己写的 MicaThemeBackdrop：没重写
        // OnDefaultSystemBackdropConfigurationChanged，基类对着不是它自己挂上的目标返回 E_INVALIDARG、进程闪退
        // （同 AcrylicBackdrop 5654a6b1；2026-11-15 把旧类放回来反复开关、换外观，几秒就崩，加上空的重写就不崩）。
        // 同 AcrylicBackdrop，放在 Content 之后。
        SystemBackdrop = UsesMica ? new MicaBackdrop() : null;

        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        _hwnd = (Windows.Win32.Foundation.HWND)hwnd;
        var scale = PInvoke.GetDpiForWindow(_hwnd) / 96.0;
        // 默认大小同 mac（780 × 600，SettingsWindow.swift setContentSize）
        _width = (int)Math.Round(780 * scale);
        _height = (int)Math.Round(600 * scale);
        AppWindow.Resize(new Windows.Graphics.SizeInt32(_width, _height));
        // 最小尺寸同 mac SettingsWindow.minSize（700 × 460）；位置和大小记在这台电脑，没记过才居中（PLAN-v23 W2）
        if (AppWindow.Presenter is OverlappedPresenter overlapped)
        {
            overlapped.PreferredMinimumWidth = (int)Math.Round(700 * scale);
            overlapped.PreferredMinimumHeight = (int)Math.Round(460 * scale);
        }

        _placed = RestoreBounds();
        AppWindow.Changed += (_, args) =>
        {
            if ((args.DidPositionChange || args.DidSizeChange) && _everShown && AppWindow.IsVisible &&
                AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Restored })
            {
                var position = AppWindow.Position;
                var size = AppWindow.Size;
                SettingsService.Current.SettingsWindowBounds = new List<int> { position.X, position.Y, size.Width, size.Height };
                _boundsChanged = true;
            }
        };
        // 标题栏左上角的图标（2026-10-29 用户反馈：以前传 exe 路径，SetIcon 不认，显示的是系统默认图标）。
        AppWindow.SetIcon(Paths.AppIconFile);
        Theme.ApplyTitleBar(AppWindow);

        // 上次停在的那一页（PLAN-v23 W1，同 mac SettingsNavigation.init）：没有这一页、或者是没添加的插件的页就回通用
        var last = SettingsService.Current.SettingsLastPage;
        BuildPage(last is not null && Pages.Any(page => page.Tag == last) && !AbsentPlugins().Contains(last) ? last : "general");
        if (Syncer.Instance is { } syncer)
        {
            syncer.Changed += OnSyncChanged;
            _releases.Add(() => syncer.Changed -= OnSyncChanged);
        }

        // 从轻提示 / 托盘点了「更新」、或者下载结束：开着的关于页那一行跟着换（以前停在「更新并重新打开」，PLAN-v11 825 手测）。
        // 关掉只是藏起来，空闲回收时才真的关（Release）：挂在静态事件上的都进收尾表退掉，不然关掉的那扇连同整棵页面一直放不掉
        UpdateService.Changed += RefreshUpdateRow;
        _releases.Add(() => UpdateService.Changed -= RefreshUpdateRow);
        BluetoothSnoozeHost.Changed += RefreshRadioPage;
        _releases.Add(() => BluetoothSnoozeHost.Changed -= RefreshRadioPage);
        // 录着时「更新并重新打开」是灰的（mac blocker），开始、录完都要跟上
        void UpdateRowLater() => DispatcherQueue.TryEnqueue(RefreshUpdateRow);
        RecordingHost.Changed += UpdateRowLater;
        AudioHost.Changed += UpdateRowLater;
        _releases.Add(() =>
        {
            RecordingHost.Changed -= UpdateRowLater;
            AudioHost.Changed -= UpdateRowLater;
        });
        // 探头猫只在设置窗在前台、显示着、没锁屏时动（mac appearsActive、ScreenWake）
        PeekingCat.Active = () => _active && AppWindow.IsVisible && SessionLock.IsLocked() != true;
        // 快捷键页：按下哪个全局快捷键，那一行亮一下（设置焕新 A7）
        if (ShellRuntime.Instance?.HotKeys is { } hotKeys)
        {
            hotKeys.Pressed += OnHotKeyPressed;
            _releases.Add(() => hotKeys.Pressed -= OnHotKeyPressed);
        }

        Activated += OnWindowActivated;
        Closed += OnWindowClosed;
        // R34：设置窗反复开关每次 +5 MB。改成「关 = 隐藏」，再打开还是这一扇，不再重复分配 XAML 树（空闲两分钟后才真的关掉，见 Release）。
        AppWindow.Closing += (_, args) =>
        {
            if (_releasing)
            {
                return;
            }

            args.Cancel = true;
            HideInsteadOfClosing();
        };
    }

    /// <summary>
    /// 真的关掉时要做的收尾（退订静态事件这类），OnWindowClosed 里挨个跑一遍。别写成 Closed += (_, _) => …：
    /// 挂在窗口自己事件上、不摘掉的处理函数会让关掉的窗口放不掉。
    /// </summary>
    private readonly List<Action> _releases = new();

    /// <summary>选中的分段：窗口在前台是强调色、退到后台是中性灰（mac）。进出前台时换；窗口在后台时重建了页（同步改了设置）也走一遍。</summary>
    private void MarkSegments()
    {
        var controls = new List<Control>();
        CollectControls(Content, controls);
        foreach (var segment in controls.OfType<Microsoft.UI.Xaml.Controls.Primitives.ToggleButton>())
        {
            SettingsUi.SegmentActive(segment, _active);
        }
    }

    private void OnWindowActivated(object sender, Microsoft.UI.Xaml.WindowActivatedEventArgs args)
    {
        _active = args.WindowActivationState != WindowActivationState.Deactivated;
        // 侧栏选中块：在前台是强调色、在后台退成中性浅灰（mac controlActiveState）
        UpdateNavSelection();
        MarkSegments();
        if (!_active)
        {
            PeekingCat.RestAll();
        }

        // 设置窗失去前台就不录了（PLAN-v23 H2，mac didResignKey）：XAML 的焦点不因窗口失活而丢，不停的话热键一直停着
        if (!_active && _recordingAction is { } recording)
        {
            StopRecording(recording, null);
        }

        // 离开设置窗时才记「上次停在哪一页」（mac didResignKey → remember，不在换页时写）；最小化了就不留着切走的那一页
        if (!_active && !IsClosed && _everShown)
        {
            RememberLastPage();
            if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized })
            {
                DropParked();
            }
        }

        // 从 Windows 设置里改了麦克风权限、启动项回来：通用页那两行跟上（mac 窗口变成 key 时刷新）。
        var systemChanged = _active && _currentPage == "general" && (_microphoneAllowed != MicrophoneAllowed() || _login != LoginState());
        if (_active && (_stale || systemChanged) && _recordingAction is null)
        {
            BuildPage(_currentPage);
        }

        if (_active)
        {
            RecheckRadio();
            // 刚在别处改过脚本、开过一次浏览器：回来就跟上（mac LauncherTab.recheck）
            if (_everShown && _currentPage == "launcher")
            {
                _ = RefreshBrowsersAsync(SettingsService.Current);
            }

            if (_everShown && (_currentPage == "launcher" || (_currentPage == "finderMenu" && _subpage == ExplorerScriptsSub)))
            {
                ScriptLibrary.Refresh();
            }
        }
    }

    private void OnWindowClosed(object sender, WindowEventArgs args)
    {
        IsClosed = true;
        StopPageTimers();
        _later.Clear();
        DropParked();
        foreach (var release in _releases)
        {
            release();
        }

        _releases.Clear();
        // 计时器是系统的对象，Tick 里抓着这扇窗口，窗口又拿着它：停了还不够，要放手（下面同理）
        foreach (var timer in new[] { _pickTimer, _laterTimer, _parkTimer, _detailTimer, _ringTimer, _updateTicker, _messageTimer })
        {
            timer?.Stop();
        }

        (_pickTimer, _laterTimer, _parkTimer) = (null, null, null);
        (_detailTimer, _ringTimer, _updateTicker, _messageTimer) = (null, null, null, null);
        // 挂在窗口自己的 Activated、Closed 上的必须摘掉：Window 是原生对象，处理函数抓着这扇窗口就成了 .NET 认不出的环，
        // 关掉的窗口一扇都放不掉（2026-12-25 用空窗口逐项试出来的；开关 8 轮少占约 20 MB，量法看 KITTY_MEMORY_PROBE_CYCLES）
        Activated -= OnWindowActivated;
        Closed -= OnWindowClosed;
        PeekingCat.Active = null;
        // R27：设置页的卡片 / 键帽 / 缩略图都是代码建的，关窗后放掉，别等下一次开才回收。
        _content.Children.Clear();
        _pinned.Children.Clear();
        _sidebarRows.Children.Clear();
        _sheetHost.Children.Clear();
        Log.Info("settings.closed");
        GC.Collect(2, GCCollectionMode.Optimized, blocking: false, compacting: false);
    }

    /// <summary>空闲回收时真的关掉（PLAN-v26 G2，同 mac 0.10.3 5bccbef1）：Closing 不再拦，Closed 里放掉整棵页面，ShellRuntime 丢掉引用。</summary>
    private bool _releasing;

    public void Release()
    {
        _releasing = true;
        Close();
    }

    private void HideInsteadOfClosing()
    {
        IsClosed = false;
        // 引导开着就关窗也算走完（mac onboardingClosed）：不收的话下次打开设置它还盖着
        _closeOnboarding?.Invoke(false);
        // 切走时放着的那一页、改回默认的删掉了的选项：窗口关掉（藏起来）就不留了
        DropParked();
        RecheckRetired();
        StopPreviews();
        if (_recordingAction is { } recording)
        {
            StopRecording(recording, null);
        }

        // 停在刚新建、什么都没填的那一条上就关窗：也不留（再打开是列表）
        FlushDetail();
        var open = _detail;
        _detail = null;
        if (LeaveDetail())
        {
            _stale = true;
        }
        else
        {
            // 再打开还停在这一条：离开它的时候照样要看是不是空的（LeaveDetail）
            _detail = _shownDetail = open;
        }

        if (_boundsChanged || _pick.ShouldRemember(SettingsService.Current.SettingsLastPage))
        {
            _boundsChanged = false;
            SettingsService.Current.SettingsLastPage = _currentPage;
            SaveOwn();
        }

        AppWindow.Hide();
        Log.Info("settings.hidden");
        // 藏起来之后两分钟没再用别的面板：空闲回收把它真的关掉（G2）
        IdleReclaimer.Schedule();
    }

    public bool IsClosed { get; private set; }

    private bool _everShown;

    /// <summary>窗口已经摆好位置了（记着上次的、或者第一次打开时居中过）：之后每次打开留在原处，不再挪回正中。</summary>
    private bool _placed;

    /// <summary>挪过、拉过大小，关窗（隐藏）时存一次。</summary>
    private bool _boundsChanged;

    /// <summary>照上次记的位置和大小摆（标题栏那一条不在任何一块屏上就不用，居中）。</summary>
    private bool RestoreBounds()
    {
        if (SettingsService.Current.SettingsWindowBounds is not [var x, var y, var width, var height] || width <= 0 || height <= 0)
        {
            return false;
        }

        var titleBar = new Windows.Graphics.RectInt32(x, y, width, Math.Min(height, 40));
        if (DisplayArea.GetFromRect(titleBar, DisplayAreaFallback.None) is null)
        {
            return false;
        }

        AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(x, y, width, height));
        return true;
    }

    /// <summary>page 不给 = 上次停在的那一页（同 mac 记住上次的页；欢迎页总在通用）。</summary>
    public void ShowPage(bool welcome, string? page = null, string? service = null)
    {
        Motion.Refresh();
        _firstRun = welcome;
        var explicitPage = page is not null;
        page ??= welcome ? "general" : _currentPage;
        // 开着对话框（编辑一条、确认框、速查表）、引导时不换页：换页会把底下那页连同对话框里没存的输入一起拆掉（同 mac show(page:) 看 attachedSheet）
        if (_onboardingOpen || (_content.XamlRoot is { } openRoot && VisualTreeHelper.GetOpenPopupsForXamlRoot(openRoot).Count > 0))
        {
            page = _currentPage;
            service = null;
        }
        else if (explicitPage && service is null && (_subpage is not null || RouteDepth() > 0))
        {
            // 指明了一页就是那一页的最上层（mac 2027-01-01：托盘「管理提醒…」原来会落在上次开着的那条提醒的详情里）；没指明的停在原来的地方
            PopToRoot();
            _stale = true;
        }

        // R34：同一页反复开关不重建 XAML 树（每次重建约 +5 MB）；换页或第一次才建。
        if (service is not null)
        {
            // 翻译错误卡的「打开设置」：直达那个服务的详情（压在「翻译服务」子页上面，‹ 回那张列表）。
            SetSubpage("translate", "services");
            _serviceDetail = service;
        }

        if (welcome || _stale || page != _currentPage || _content.Children.Count == 0 || service is not null)
        {
            BuildPage(page);
        }

        Log.Info($"settings.page {page}");
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.Restore();
        }

        if (!_everShown)
        {
            _everShown = true;
            AppWindow.Show();
            Activate();
        }

        if (!_placed)
        {
            _placed = true;
            var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
            AppWindow.Move(new Windows.Graphics.PointInt32(
                area.X + Math.Max(0, (area.Width - _width) / 2),
                area.Y + Math.Max(0, (area.Height - _height) / 2)));
        }
        Foreground.Restore(_hwnd);
        // 焦点给内容区，不落在左栏第一项上（REVIEW R10：鼠标打开时不该有焦点框）。
        _scroll.Focus(FocusState.Programmatic);
        Log.Info($"settings.show firstRun={welcome}");
    }

    private static readonly bool UsesMica = Microsoft.UI.Composition.SystemBackdrops.MicaController.IsSupported();

    private static Brush PageBackground()
        => UsesMica
            ? new SolidColorBrush(Colors.Transparent)
            : Theme.Brush("Kitty.PageBackground", Theme.EffectiveTheme == ElementTheme.Dark
                ? Theme.Argb(255, 32, 32, 32)
                : Theme.Argb(255, 243, 243, 243));

    /// <summary>建页时网页搜索 / 翻译服务的那一份：同步落下来会换成新的一份，比引用就知道页面旧了（第四轮体检 E19）。</summary>
    private List<KittyTools.Core.SearchEngine>? _shownEngines;

    private List<TranslateServiceConfig>? _shownServices;

    /// <summary>状态屏页、提醒页建页时设置里的那两张列表（同步换了就重建，PLAN-v12 第 7 批）。</summary>
    private List<KittyTools.Core.StatusPreset>? _shownStatuses;

    private List<KittyTools.Core.Reminder>? _shownReminders;

    /// <summary>
    /// 一轮同步结束：开着的那一页上的列表、程序名单被同步换了，就重建这一页（第四轮体检 E19，mac 设置页跟着偏好走）。
    /// 窗口在后台时照旧等切回来；开着对话框 / 下拉框、正在录快捷键时先不动——改完存的时候 Save 会发现列表换过了。
    /// </summary>
    private void OnSyncChanged() => DispatcherQueue.TryEnqueue(() =>
    {
        if (IsClosed || _recordingAction is not null)
        {
            return;
        }

        if (_currentPage == "general")
        {
            // 通用页「同步 ›」那一行的行尾、同步那一页的页头和各行：原地重写（KeepSyncRowsFresh）
            _page.Status?.Invoke();
            return;
        }

        var replaced = _currentPage switch
        {
            "launcher" => !ReferenceEquals(SettingsService.Current.LauncherSearchEngines, _shownEngines),
            "translate" => TranslateServiceStore.Instance is { } store && !ReferenceEquals(store.Services, _shownServices),
            "statusScreen" => !ReferenceEquals(SettingsService.Current.StatusScreenPresets, _shownStatuses),
            "reminders" => !ReferenceEquals(SettingsService.Current.Reminders, _shownReminders),
            _ => _page.ListReplaced?.Invoke() == true,
        };
        if (!replaced)
        {
            return;
        }

        if (!_active)
        {
            _stale = true;
            return;
        }

        if (_content.XamlRoot is { } root && VisualTreeHelper.GetOpenPopupsForXamlRoot(root).Count > 0)
        {
            return;
        }

        Log.Info($"settings.sync-refresh {_currentPage}");
        BuildPage(_currentPage);
    });

    /// <summary>设置在别处被存了（不是外观 / 强调色 / 功能开关变了）：窗口不在前台时记一下，切回来再重建。</summary>
    public void MarkStale()
    {
        if (_savingOwn)
        {
            return;
        }

        // 切走时放着的那一页是照存之前的值建的：设置存过一次就不能再原样挂回来
        DropParked();
        _page.Status?.Invoke();
        if (!_active)
        {
            _stale = true;
        }
    }

    public void RefreshTheme()
    {
        DropParked();
        _shell.RequestedTheme = Theme.ElementTheme;
        _shell.Background = PageBackground();
        RepaintShell();
        Theme.ApplyTitleBar(AppWindow);
        if (_recordingAction is null)
        {
            BuildPage(_currentPage);
        }
    }

    /// <summary>建一页的内容（各页的 Build…；子页、「高级」由它们自己看 _subpage）。</summary>
    private void BuildBody(string page)
    {
        // 插件没添加（移除了、从搜索 / 上次停的页过来、这台电脑上没有）：回到插件页（同 mac，插件的页只在添加了时进得来）
        if (Features.ForPage(page) is { } plugin && Features.IsPlugin(plugin) && !Features.IsOn(plugin))
        {
            _currentPage = "plugins";
            _detail = null;
            BuildPluginsPage();
            return;
        }

        switch (page)
        {
            case "hotkeys":
                BuildHotKeys();
                FollowYields();
                _page.Returns.Add(FollowYields);
                break;
            case "clipboard":
                BuildClipboard();
                break;
            case "snippets":
                BuildSnippets();
                break;
            case "translate":
                BuildTranslate();
                break;
            case "launcher":
                BuildLauncher();
                break;
            case "screenshot":
                BuildScreenshot();
                break;
            case "record":
                BuildRecord();
                break;
            case "statusScreen":
                BuildStatusScreen();
                break;
            case "notes":
                BuildNotes();
                break;
            case "reminders":
                BuildReminders();
                break;
            case "keepAwake":
                BuildKeepAwake();
                break;
            case "bluetoothSnooze":
                BuildBluetoothSnooze();
                break;
            case "smoothScroll":
                BuildSmoothScroll();
                break;
            case "appShortcuts":
                BuildAppShortcuts();
                break;
            case "finderMenu":
                BuildExplorerMenu();
                break;
            case "windowSwitcher":
                BuildWindowSwitcher();
                break;
            case "windowLayout":
                BuildWindowLayout();
                break;
            case "island":
                BuildIsland();
                break;
            case "plugins":
                BuildPluginsPage();
                break;
            case "about":
                BuildAbout();
                break;
            default:
                BuildGeneral();
                break;
        }
    }

    /// <summary>
    /// 侧栏搜索用的每一页；快捷键页另带此刻开着的全部动作名（同 mac HotKeyAction.allCases.filter(\.isActive).map(\.title)）。
    /// 页的词对上、或者这页登记的任一行对上，都算这一页（PLAN-v28 X3，mac SettingsPage.matches）。
    /// </summary>
    // 搜索中英都认（PLAN-v37 C）：页名、关键词都带上中文原文和英文（Core SettingsSearch.Page）
    private static List<SettingsSearchPage> SearchPages() => Pages
        .Select(page => SettingsSearch.Page(page.Tag, page.Title, PageTitle(page.Tag), (page.Tag == "hotkeys"
            ? PageKeywords[page.Tag].Concat(SettingsDefaults.DefaultHotKeys
                .Select(definition => definition.Action)
                .Where(Features.IsOnFor)
                .Select(SettingsDefaults.RowTitle)) // 中文原文（B：RowTitle 交中文，显示用 RowTitleShown）：SearchForms 再配上当前语言和英文
            : PageKeywords[page.Tag]).Concat(SettingsIndex.PageWords(page.Tag))))
        .ToList();

    /// <summary>
    /// 侧栏搜索时列的页（PLAN-v41 复查 A1，同 mac SettingsPage.listed）：页的词对上的，加上搜到的那些行所在的页（全部的，不止「设置项」里列的那几条）——
    /// 搜「jtfy」「这些停用」这种只有放宽的两档认得出的，侧栏也留着那一页、点了结果搜索词不被清掉。打字时停到哪一页照旧只看页的词（PageFor）。
    /// </summary>
    private static List<string> ListedPages(string query)
    {
        var pages = SettingsSearch.Matching(SearchPages(), query, AbsentPlugins());
        var rowPages = SettingsIndex.Matching(query, SearchablePages(), Shown, int.MaxValue).Select(item => item.Page).ToHashSet();
        return rowPages.Count == 0 ? pages : Pages.Select(page => page.Tag).Where(tag => pages.Contains(tag) || rowPages.Contains(tag)).ToList();
    }

    /// <summary>没添加的插件的页：侧栏、搜索里都没有它（同 mac SettingsPage.absentPlugins）。</summary>
    private static HashSet<string> AbsentPlugins()
        => Enum.GetValues<Feature>().Where(plugin => Features.IsPlugin(plugin) && !Features.IsOn(plugin)).Select(Features.Key).ToHashSet(); // 这台电脑上没有的也算（PLAN-v31）

    /// <summary>
    /// 子页回上一层（PLAN-v23 W3，mac SettingsBackButton / ⌘[）：翻译服务详情 → 翻译服务、怎么写脚本 → 脚本命令、启动器的子页 → 启动器、
    /// 功能 → 通用，PLAN-v28 的子页和「高级」→ 页本身。不在子页、正在录快捷键、开着对话框或菜单时不动。
    /// </summary>
    private bool GoBack()
    {
        if (_recordingAction is not null ||
            _content.XamlRoot is { } root && VisualTreeHelper.GetOpenPopupsForXamlRoot(root).Count > 0)
        {
            return false;
        }

        if (_detail is not null)
        {
            CloseDetail();
        }
        else if (_currentPage == "translate" && _serviceDetail is not null)
        {
            CloseServiceDetail();
        }
        else if (_subpage is { } sub)
        {
            // 怎么写脚本 → 脚本命令；别的子页、「高级」回到页本身（PLAN-v28 X2）
            OpenSubpage(_currentPage, SettingsIndex.Parent(_currentPage, sub));
        }
        else if (_currentPage != "plugins" && SettingsSidebar.PluginPages.Contains(_currentPage))
        {
            // 插件的页 → 全部插件（PLAN-v28 D2）
            BuildPage("plugins");
        }
        else
        {
            return false;
        }

        Log.Info("settings.back");
        return true;
    }

    private void OnBackKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var altLeft = e.Key == VirtualKey.Left && IsDown(VirtualKey.Menu) && !IsDown(VirtualKey.Control) && !IsDown(VirtualKey.Shift);
        if ((altLeft || e.Key == VirtualKey.GoBack) && GoBack())
        {
            e.Handled = true;
        }
    }

    private void OnBackPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        // 快捷键页「添加别的键…」等着按一下鼠标键（PLAN-v56）
        if (TakesMouseButton(e))
        {
            e.Handled = true;
            return;
        }

        var pressed = e.GetCurrentPoint(_shell).Properties;
        if (pressed.IsLeftButtonPressed)
        {
            StopRecordingAt(e.OriginalSource as DependencyObject);
        }

        if (pressed.IsXButton1Pressed && GoBack())
        {
            e.Handled = true;
        }
    }

    /// <summary>
    /// 侧栏「搜索设置」：只留页名或关键词对得上的页；页名里有搜的字的优先，否则当前页不在结果里就跳到第一个
    /// （同 mac SettingsPage.page(for:current:)，规则在 Core SettingsSearch）。
    /// </summary>
    private void FilterPages(string text)
    {
        var query = text.Trim();
        _sidebarQuery = query;
        RebuildSidebar();
        var target = SettingsSearch.PageFor(SearchPages(), query, _currentPage, AbsentPlugins());
        if (_recordingAction is not null)
        {
            return;
        }

        if (target != _currentPage)
        {
            _serviceDetail = null;
            _launcherSubpage = null;
            _featuresPage = false;
            BuildPage(target);
        }

        // 落到（或本来就在）插件页、对上了一个没添加的插件：退回列表、描出那一行（mac hiddenPlugin / focusedPlugin，插件页改版 A4）
        if (target == "plugins" && SettingsSearch.HiddenMatch(SearchPages(), query, AbsentPlugins()) is { } plugin)
        {
            if (_detail is not null)
            {
                _detail = null;
                BuildPage(target);
            }

            RingPlugin(plugin);
        }
    }

    /// <summary>
    /// 功能页（设置焕新 A3）：总开关在页头右边（PageHeader 画），这里记下从哪一行起跟着它变灰，第一组第一行「快捷键 ›」
    /// （PLAN-v29 G5，mac HotKeysLink）：行尾这一族主快捷键的键帽（没设不画），点了换到快捷键页、落到那一行描两秒；功能关着时跟着变灰。
    /// </summary>
    private void AddFeatureToggle(Feature feature)
    {
        _gateFeature = feature;
        _gateFrom = _content.Children.Count;
        if (PrimaryHotKey(feature) is { } action)
        {
            _content.Children.Add(HotKeysLink(action));
        }
    }

    /// <summary>「快捷键 ›」那一行（mac HotKeysLink）：行尾是 action 的键帽（没设不画），点了换到快捷键页、落到它那一节。插件页也用。</summary>
    private Button HotKeysLink(string action)
    {
        var shortcut = HotKeyManager.FormatFor(action);
        var row = SettingsUi.PushRow(PageTitle("hotkeys"), string.Empty, null, false, () => OpenHotKey(action),
            keys: shortcut == "未设置" ? null : SettingsUi.KeyCaps(shortcut), leading: PushTile(FamilyForPage("hotkeys"), FeatureIcons.Hotkeys));
        // 读屏的值念这一族的主快捷键（mac accessibilityValue(value ?? keys)）
        if (shortcut != "未设置")
        {
            AutomationProperties.SetItemStatus(row, shortcut);
        }

        return row;
    }

    /// <summary>页头右边的总开关（mac FeatureSwitch）：和 通用 › 功能 那一排绑同一个开关；拨了整页重画成变灰 / 不变灰。</summary>
    private ToggleSwitch FeatureSwitch(Feature feature)
    {
        var title = T("启用{0}", Features.Title(feature));
        var toggle = SettingsUi.Toggle(Features.IsOn(feature), isOn =>
        {
            Features.Set(feature, isOn);
            BuildPage(_currentPage);
            // 整页重画了：键盘焦点放回新的那个总开关上（mac 拨完焦点还在开关上，A3）
            if (_headerSwitch is { } fresh)
            {
                fresh.Loaded += Refocus;
            }
        }, title);
        _headerSwitch = toggle;
        return toggle;

        static void Refocus(object sender, RoutedEventArgs e)
        {
            var toggle = (ToggleSwitch)sender;
            toggle.Loaded -= Refocus;
            // Programmatic：焦点框照上一次的输入方式（鼠标拨的不出框，键盘拨的出）
            toggle.Focus(FocusState.Programmatic);
        }
    }

    /// <summary>这一页页头上的总开关（拨了整页重画后把焦点放回去）。</summary>
    private ToggleSwitch? _headerSwitch
    {
        get => _page.HeaderSwitch;
        set => _page.HeaderSwitch = value;
    }

    /// <summary>这一族的主快捷键（mac HotKeyAction.primary(of:)：快捷键页里这个功能排最前的那一项）；没有「快捷键 ›」那一行的功能是 null。</summary>
    private static string? PrimaryHotKey(Feature feature) => feature switch
    {
        Feature.Clipboard => HotKeyActions.Clipboard,
        Feature.Snippets => HotKeyActions.Snippets,
        Feature.Launcher => HotKeyActions.Launcher,
        Feature.Translate => HotKeyActions.SelectionTranslate,
        Feature.Screenshot => HotKeyActions.Screenshot,
        Feature.Recording => HotKeyActions.Record,
        _ => null,
    };

    /// <summary>换到快捷键页、落到这一行描两秒（同搜索落行的 Ring）。开着对话框、正在录快捷键时不动。</summary>
    private void OpenHotKey(string action)
    {
        if (_recordingAction is not null || HasOpenPopups())
        {
            return;
        }

        ShowHotKeyKind(VisibleHotKeySections().FirstOrDefault(section => section.Actions.Contains(action)).Kind);
        BuildPage("hotkeys", whole: true);
        // 滚到这一族所在的那一节、描节标题（mac HotkeysTab focusedHotKeys：滚到节、节标题描一圈）；找不到节时描那一行
        if ((_hotKeySections.TryGetValue(action, out var header) ? header : _hotKeyCards.GetValueOrDefault(action)) is { } target)
        {
            // 晚一拍再滚：页面刚建好时还没排好（同 OpenItem）
            DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
            {
                if (target.XamlRoot is not null)
                {
                    Ring(target);
                }
            });
        }
    }

    /// <summary>功能关着时也能用的（清空、导出这类管数据的：关掉剪贴板的人可能正想清空它，同 mac）。</summary>
    private T Ungated<T>(T element) where T : UIElement
    {
        _ungated.Add(element);
        return element;
    }

    private void ApplyGate()
    {
        if (_gateFeature is not { } feature || Features.IsOn(feature))
        {
            return;
        }

        for (var index = _gateFrom; index < _content.Children.Count; index++)
        {
            var child = _content.Children[index];
            if (!_ungated.Contains(child))
            {
                // 只淡行里的内容，分组框不淡（mac FeatureGate，PLAN-v44 复查外壳 1）；带 ⓘ 的说明照样点得开
                SettingsUi.SetEnabled(child, false);
                DisableControls(child);
            }
        }
    }

    /// <summary>变灰的那几块里的控件也停用：Tab 走不进去、键盘拨不动（mac 的 .disabled）。页是代码建的，Panel / Border 往下找就够。</summary>
    private static void DisableControls(UIElement element) => SetControlsEnabled(element, false);

    /// <summary>一块里的控件停用 / 恢复；ⓘ 跳过：功能、上一级开关关着时说明照样看得到（mac InfoButton 的 .environment(\.isEnabled, true)）。</summary>
    private static void SetControlsEnabled(UIElement element, bool enabled)
    {
        switch (element)
        {
            case Button info when SettingsUi.IsInfo(info):
                break;
            case Control control:
                control.IsEnabled = enabled;
                break;
            case Panel panel:
                foreach (var child in panel.Children)
                {
                    SetControlsEnabled(child, enabled);
                }

                break;
            case Border { Child: { } child }:
                SetControlsEnabled(child, enabled);
                break;
        }
    }

    /// <summary>跟着别的开关变灰 / 恢复的一行（mac .disabled(…)）：卡变淡、不接点击，里面的开关、下拉也停用。</summary>
    private static void SetCardEnabled(Border card, bool enabled)
    {
        SettingsUi.SetEnabled(card, enabled);
        SetControlsEnabled(card, enabled);
    }

    /// <summary>App 图标（侧栏「关于」、关于页的大图标）：从 exe 里取一张 PNG，取到之前是空的。</summary>
    private Image AppIconImage(double size)
    {
        var image = new Image { Width = size, Height = size, Stretch = Stretch.Uniform };
        AutomationProperties.SetAccessibilityView(image, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        // 侧栏的那个在窗口句柄拿到之前就建了：按系统缩放取（多屏缩放不一样时最多糊一点）。
        _ = LoadAppIconAsync(image, PInvoke.GetDpiForSystem() / 96.0, size);
        return image;
    }

    private static async Task LoadAppIconAsync(Image image, double scale, double size)
    {
        // ico 里 64 往上只有 256 一档（windows/tools/app-icon.swift）。要的像素超过 64 时直接取 256 那张、交给 XAML 缩小；
        // 按原尺寸要的话（关于页 128），系统挑离得最近的 64 那张放大两倍，很糊（2026-10-30 用户真机报的）。
        // 直接从 exe 取（LoadPngFromIconFile）：LoadPng 对 exe 拿不到图标位置，一律是 32 那张放大，这个修复原来没生效。
        // ponytail: 超过 256 像素（128 的图标在 250% 缩放下）还是从 256 放大，到时候 ico 加一档 512。
        var pixels = MonitorLayout.Pixels(size, Math.Max(1.0, scale));
        var png = await Task.Run(() => ShellIcons.LoadPngFromIconFile(Paths.ExecutablePath, 0, pixels > 64 ? 256 : pixels));
        if (png is { Length: > 0 })
        {
            image.Source = IconSource(png);
        }
    }

    /// <summary>
    /// 这台电脑上桌面应用能不能用麦克风：设置 › 隐私和安全性 › 麦克风 里的总开关和「允许桌面应用访问你的麦克风」，
    /// 有一个关着就是不能（读注册表里系统记的那两个值；读不到当能用）。
    /// </summary>
    internal static bool MicrophoneAllowed()
    {
        const string store = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone";
        try
        {
            static bool Denied(Microsoft.Win32.RegistryKey root, string path)
            {
                using var key = root.OpenSubKey(path, writable: false);
                return string.Equals(key?.GetValue("Value") as string, "Deny", StringComparison.OrdinalIgnoreCase);
            }

            return !Denied(Microsoft.Win32.Registry.LocalMachine, store) &&
                   !Denied(Microsoft.Win32.Registry.CurrentUser, store) &&
                   !Denied(Microsoft.Win32.Registry.CurrentUser, store + @"\NonPackaged");
        }
        catch (Exception ex)
        {
            Log.Warn($"settings.microphone-consent {ex.GetType().Name}");
            return true;
        }
    }

    /// <summary>
    /// 设置 › 通用（PLAN-v28 §1.1，照 mac GeneralTab）：功能 ›、插件 ›、主界面 › ｜ 语言、外观、强调色、登录时打开 ｜ 提示 ｜ 顶部胶囊 ｜
    /// 权限 ›、同步 ›、备份与导出导入 ›（缺授权时这一组排在最前）｜ 移除 ｜ 高级…。mac 的「菜单栏」一组 Windows 没有，「自动检查更新」在关于页（同 mac），见 MAC-DIFF.md。
    /// </summary>
    private void BuildGeneral()
    {
        // 麦克风的权限、启动项每次建通用页（和它的子页）时现查；从 Windows 设置改了回来，Activated 里比这两个值决定重不重建
        _microphoneAllowed = MicrophoneAllowed();
        _login = LoginState();
        switch (_subpage)
        {
            case "features":
                BuildFeaturesPage();
                return;
            case "permissions":
                BuildGeneralPermissions();
                return;
            case "sync":
                BuildGeneralSync();
                return;
            case "backup":
                BuildGeneralBackup();
                return;
            case SettingsIndex.Advanced:
                BuildGeneralAdvanced();
                return;
            case "home":
                BuildGeneralHome();
                return;
            case "external":
                BuildExternalNotices();
                return;
        }

        AddHeader(PageHeader("general"));
        if (_firstRun)
        {
            // 首次安装：盖一层三屏的欢迎引导（SettingsWindow.Onboarding.cs，照 mac OnboardingView），没走完的下次接着开。
            _firstRun = false;
            ShowOnboardingWhenReady(firstRun: true);
        }

        // 缺授权时「权限、同步、备份与导出导入」这一组挪到页面最上面（mac GeneralTab.form：missing > 0 时第一组）
        var missing = MissingPermissions();
        if (missing > 0)
        {
            AddGeneralSubpageRows(missing);
            _content.Children.Add(new Border { Height = 8 });
        }

        // 功能（PLAN-v18 L4：收成一行「功能 ›」，写开着几个、关着哪几个，开关在子页里）
        Anchor("general.features", AddSubpageRow(T("功能"), SettingsSummary.Features(Features.Listed.Select(feature => (Features.Title(feature), Features.IsOn(feature))).ToList()),
            () => OpenFeaturesPage(true)));
        // 插件 ›（PLAN-v28 D2）：推进全部插件那一页
        var addedPlugins = Features.Plugins.Where(Features.IsOn).Select(Features.Title).ToList();
        // 小字写添加了几个（mac GeneralTab：「添加了 N 个」/「还没添加；…都在里面」，行尾不写）
        Anchor("general.plugins", AddSubpageRow(T("插件"), addedPlugins.Count == 0 ? T("还没添加；便签、提醒、保持唤醒这些都在里面") : T("添加了 {0} 个", addedPlugins.Count),
            () => BuildPage("plugins"), look: ("general", Glyphs.PuzzleFilled)));
        AddHomeRow(); // 主界面 ›（PLAN-v29 M1，SettingsWindow.Home.cs）
        BuildGeneralRest(missing);
    }

    /// <summary>通用页里点进去的「功能」子页开着。</summary>
    private bool _featuresPage
    {
        get => _subpage == "features";
        set
        {
            if (value)
            {
                SetSubpage("general", "features");
            }
            else if (_subpage == "features")
            {
                _subpage = null;
            }
        }
    }

    private void OpenFeaturesPage(bool open) => OpenSubpage("general", open ? "features" : null);

    /// <summary>设置 › 通用 › 功能（PLAN-v18 L4，mac FeaturesPage）：各功能一个开关。</summary>
    private void BuildFeaturesPage()
    {
        AddSubpageHeader("general", "features", T("不用的整个关掉，用的时候再打开"));
        foreach (var feature in Features.Listed)
        {
            var card = SettingsUi.Card(
                Features.Title(feature),
                Features.Blurb(feature),
                SettingsUi.Toggle(Features.IsOn(feature), isOn =>
                {
                    // 不重建这一页：这一页只有这排开关跟着功能变，它自己已经拨过去了（以前重建两遍，整页的开关都闪）。
                    // 热键、托盘菜单在 ShellRuntime.OnSettingsChanged 里跟着换；功能自己那一页是点进去时才建的。
                    // 侧栏跟着挪组（关着的进「已关闭」，PLAN-v16 G2）。
                    Features.Set(feature, isOn);
                    RebuildSidebar();
                }, Features.Title(feature)),
                leading: FeatureTile(feature));
            // 同步里「去打开」过来描这一行
            card.Tag = "feature:" + Features.Key(feature);
            _content.Children.Add(card);
        }

        _content.Children.Add(SettingsUi.Footnote(
            T("关掉的功能不出现在快捷键、托盘菜单和启动器里，也不在后台运行；它的数据和设置都留着，打开就回来。")));
        // 第二组「插件 ›」（mac FeaturesPage）：功能和插件互相指一下
        _content.Children.Add(new Border { Height = 8 });
        _content.Children.Add(SettingsUi.PushRow(T("插件"), T("便签、提醒、保持唤醒这些在「插件」里添加"), null, false, () => BuildPage("plugins"),
            leading: PushTile("general", Glyphs.PuzzleFilled)));
    }

    /// <summary>
    /// 通用页「功能」那一组下面的部分（PLAN-v28 §1.1，PLAN-v44 复查照 mac GeneralTab.form）：语言、外观、强调色、登录时打开 ｜ 提示（PLAN-v29 G1）｜
    /// 顶部胶囊 ｜ 权限 ›、同步 ›、备份与导出导入 ›（缺授权时这一组在页面最上面，missing）｜ 移除 ｜ 高级…。
    /// </summary>
    private void BuildGeneralRest(int missing)
    {
        // 语言（PLAN-v37 A，SettingsWindow.Language.cs）、外观、强调色、登录时自动打开（mac 这一组没有组标题，空一截隔开）
        _content.Children.Add(new Border { Height = 8 });
        AddLanguageRow();
        _content.Children.Add(Anchor("general.appearance", AppearanceRow()));
        var followsSystem = SettingsService.Current.Accent == "system";
        _content.Children.Add(Anchor("general.accent", SettingsUi.Card(
            T("强调色"),
            followsSystem ? T("跟随 设置 › 个性化 › 颜色 里的强调色") : T("右键菜单和焦点框仍跟系统"),
            AccentPicker(),
            info: followsSystem ? null : T("右键菜单、焦点框这些由系统绘制，仍使用系统强调色。"))));
        // 系统的「启动」里把它关着时多一行，只有一句话和一颗按钮（mac 登录项要用户允许的那一行）
        var openStartup = new Button { Content = T("打开启动设置"), VerticalAlignment = VerticalAlignment.Center };
        openStartup.Click += (_, _) => LauncherOpeners.Start("ms-settings:startupapps");
        var blocked = SettingsUi.Card(string.Empty, T("需要在 设置 › 应用 › 启动 里打开 Kitty Tools"), openStartup);
        void ShowBlocked() => blocked.Visibility = _login is (true, true) ? Visibility.Visible : Visibility.Collapsed;
        // 看注册表里实际有没有（mac 看系统的登录项）：便携版引导里去掉勾、别处删了 Run 项时，记着的那个设置不准
        Anchor("general.login", AddToggle(T("登录时自动打开"), string.Empty,
            _login.On,
            isOn =>
            {
                if (!Autostart.Set(isOn))
                {
                    NoticeHost.Show(T("没能写入开机启动"), T("注册表 Run 项写入失败"), NoticeTone.Error);
                    // 开关回到实际的样子（mac 拨完现读一遍）
                    BuildPage("general");
                    return;
                }

                _login = LoginState();
                ShowBlocked();
            }));
        ShowBlocked();
        _content.Children.Add(blocked);

        BuildNoticeRows();

        // 权限、同步、备份与导出导入（推进去的子页，行尾写现在的状态）：不缺授权时在「提示」下面（mac subpageRows）
        if (missing == 0)
        {
            _content.Children.Add(new Border { Height = 8 });
            AddGeneralSubpageRows(missing);
        }

        // Windows 才有：没装进开始菜单的便携版也要能干净地拿掉（MAC-DIFF.md）。危险操作不进「高级」。
        // 照 mac 同类危险操作（截图历史「现在清空…」）：一行，行尾一颗危险色按钮
        var uninstall = new Button { Content = T("移除…"), Foreground = Theme.Critical(), VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(uninstall, T("从这台电脑移除 Kitty Tools"));
        uninstall.Click += (_, _) => _ = UninstallAsync();
        _content.Children.Add(new Border { Height = 8 });
        _content.Children.Add(Anchor("general.uninstall", SettingsUi.Card(
            T("从这台电脑移除 Kitty Tools"),
            T("删掉快捷方式、开机启动和保存的密钥"),
            uninstall,
            info: T("开始菜单快捷方式、开机启动和凭据管理器里保存的密钥会删掉；数据可以留着。"))));
        AddAdvancedRow("general");
    }

    /// <summary>「权限 ›」「同步 ›」「备份与导出导入 ›」三行推进行（mac GeneralTab.subpageRows）：行尾写现在的状态。</summary>
    private void AddGeneralSubpageRows(int missing)
    {
        AddSubpageRow(T("权限"), string.Empty, () => OpenSubpage("general", "permissions"),
            new SettingsSummary.RowValue(PermissionsValue(missing), missing > 0));
        var sync = AddSubpageRow(T("同步"), string.Empty, () => OpenSubpage("general", "sync"), SyncValue());
        _page.Status += () => SettingsUi.SetPushValue(sync, SyncValue());
        AddSubpageRow(T("备份与导出导入"), string.Empty, () => OpenSubpage("general", "backup"), BackupValue());
    }

    /// <summary>
    /// 缺几项授权（mac GeneralTab.missingPermissions：开着的功能用得着、却没给的）。Windows 上截图、粘贴回原程序都不用授权，只有麦克风：
    /// 录制开着、系统里不让桌面应用用麦克风时算 1 项。mac 不算麦克风（它是用到时才问，新装的人没问过）；Windows 没有「还没问过」这一态，
    /// 关着就是用户在系统里关的，录屏、录音带不上声音，所以算。
    /// </summary>
    private int MissingPermissions() => _microphoneAllowed == false && Features.IsOn(Feature.Recording) ? 1 : 0;

    /// <summary>「登录时自动打开」现在的样子：注册表里有没有、系统的「启动」里关没关着。</summary>
    private static (bool On, bool Blocked) LoginState() => (Autostart.IsEnabled(), Autostart.IsBlocked());

    /// <summary>「权限 ›」行尾、子页页头那一句（mac permissionsValue）。</summary>
    private static string PermissionsValue(int missing) => missing == 0 ? T("都已允许") : T("缺 {0} 项", missing);

    /// <summary>
    /// 设置 › 通用 › 权限（mac GeneralPermissionsPage）：Windows 只有麦克风一行（mac 另有辅助功能、屏幕录制、剪贴板访问，Windows 都不用授权）。
    /// 行的样子同 mac PermissionRow：24 色块 + 名字 + 一句，右边已授权一个绿勾、没授权「打开设置」+ 橙色「!」。
    /// </summary>
    private void BuildGeneralPermissions()
    {
        var missing = MissingPermissions();
        AddSubpageHeader("general", "permissions", PermissionsValue(missing), missing > 0);
        var granted = _microphoneAllowed == true;
        var status = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
        if (!granted)
        {
            // 系统里关着：Windows 不再弹框，只能去 设置 › 隐私和安全性 › 麦克风 里打开（同 mac 剪贴板访问那一行的「打开设置」）
            var open = new Button { Content = T("打开设置") };
            AutomationProperties.SetName(open, T("打开麦克风的隐私设置"));
            open.Click += (_, _) => LauncherOpeners.Start("ms-settings:privacy-microphone");
            status.Children.Add(open);
        }

        status.Children.Add(PermissionMark("microphone", granted));
        _content.Children.Add(Anchor("general.microphone", SettingsUi.Card(
            T("麦克风"),
            granted ? T("录屏、录音时录下你的声音") : T("现在不让桌面应用用麦克风"),
            status,
            // 麦克风是录制用的：录制那一色（mac Permissions.Kind.color）
            leading: KindTile.Create("record", FeatureIcons.RecordAudio, 24),
            problem: !granted,
            info: granted ? null : T("到 设置 › 隐私和安全性 › 麦克风 里打开「允许桌面应用访问你的麦克风」。"))));
    }

    /// <summary>授权行最右边那个标记：已授权绿色实心勾，没授权橙色「!」（mac PermissionStatus checkmark.circle.fill / exclamationmark.circle.fill）。</summary>
    /// <remarks>
    /// kind：这扇窗开着时从没授权变成授权（去系统设置里打开了回来），「!」换成勾、换上的弹一下（mac contentTransition(.symbolEffect(.replace)) +
    /// symbolEffect(.bounce, value: granted)）。页面是重建的：先摆原来那个符号，排进页面那一刻再换。
    /// </remarks>
    private FontIcon PermissionMark(string kind, bool granted)
    {
        static string Glyph(bool allowed) => allowed ? Glyphs.CheckCircle : Glyphs.Error;
        var mark = new FontIcon
        {
            Glyph = Glyph(granted),
            FontSize = 16,
            Foreground = granted ? Theme.Success() : Theme.Caution(),
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(mark, granted ? T("已授权") : T("未授权"));
        if (_permissionsShown.TryGetValue(kind, out var before) && before != granted)
        {
            mark.Glyph = Glyph(before);
            mark.Loaded += (_, _) => Motion.SwapCheer(mark, Glyph(granted));
        }

        _permissionsShown[kind] = granted;
        return mark;
    }

    /// <summary>
    /// 通用「提示」一组（PLAN-v29 G1，mac GeneralTab「提示」a200851e）：停多久、全屏时藏起来、截图录屏时藏起来（键照 mac，和 mac 互认）。规则在 Core NoticeRules，用在 Shell/Notice.cs。
    /// </summary>
    private void BuildNoticeRows()
    {
        var settings = SettingsService.Current;
        _content.Children.Add(SettingsUi.Section(L10n.Id("general.notices", "提示")));
        // 下拉（同 mac；原来是分段）
        Anchor("general.noticeLength", AddCombo(T("提示停多久"), string.Empty,
            new[] { T("短"), T("标准"), T("长") },
            Array.IndexOf(NoticeRules.Lengths, settings.NoticeLength) is var length and >= 0 ? length : 1,
            index =>
            {
                settings.NoticeLength = NoticeRules.Lengths[index];
                SettingsService.Save();
            }, T("带按钮的、出错的跟着变长变短，进行中的不算。")));
        Anchor("general.hidesInFullScreen", AddToggle(T("全屏时藏起来"), string.Empty, settings.NoticeHidesInFullScreen, isOn =>
        {
            settings.NoticeHidesInFullScreen = isOn;
            SettingsService.Save();
        }, T("看视频、玩游戏时提示不出现；到点的提醒照常出现。")));
        Anchor("general.hidesFromCapture", AddToggle(T("截图、录屏时藏起来"), string.Empty, settings.NoticeHidesFromCapture, isOn =>
        {
            settings.NoticeHidesFromCapture = isOn;
            SettingsService.Save();
        }, T("开着时截图、录屏、共享屏幕都拍不到提示和刘海岛，别的程序也一样。长截图时一直不拍。")));
        // 其他 App 发来的提示（PLAN-v45 R241，mac 通用「提示」最下面那一行）：推进去一页
        AddSubpageRow(T("其他 App 发来的提示"), string.Empty, () => OpenSubpage("general", "external"),
            new SettingsSummary.RowValue(ExternalSummary(), false));
    }

    /// <summary>通用 › 同步 那一行的行尾（mac SyncSection 的口径）。</summary>
    private static SettingsSummary.RowValue SyncValue()
    {
        var settings = SettingsService.Current;
        var status = Syncer.Instance?.Status;
        return SettingsSummary.Sync(settings.SyncEnabled && !string.IsNullOrEmpty(settings.SyncFolder), status?.State, status?.LastSync ?? 0, DateTimeOffset.Now);
    }

    /// <summary>通用 › 备份与导出导入 那一行的行尾：最近一份每日备份的时刻。</summary>
    private static SettingsSummary.RowValue BackupValue()
    {
        var latest = ArchiveService.BackupFiles("Kitty Tools 自动备份 *.json")
            .Select(path => (DateTime?)File.GetLastWriteTime(path))
            .Max();
        return SettingsSummary.Backup(SettingsService.Current.DailyBackup, latest,
            ArchiveService.DailyProblem is not null || ArchiveService.CopyProblem is not null, DateTime.Now);
    }

    /// <summary>设置 › 通用 › 同步（PLAN-v28 X2）：页头一句现在的状态，下面是原来那一节（对话框、按钮都照旧）。</summary>
    private void BuildGeneralSync()
    {
        // 页头一句同推进行行尾（mac SubpageForm status：关 / x 分钟前 / 停了 …），细的状态在下面那一行
        AddSubpageHeader("general", "sync", SyncValue);
        BuildSyncSection();
    }

    /// <summary>设置 › 通用 › 备份与导出导入（PLAN-v28 X2）：导出 / 导入那一行、每天自动备份、已有的备份、另存一份到。</summary>
    private void BuildGeneralBackup()
    {
        // 页头一句同推进行行尾（mac：自动备份关着 / 没备成 / 还没有备份 / 今天 09:12）
        AddSubpageHeader("general", "backup", BackupValue);
        _content.Children.Add(SettingsUi.Section(T("导出与导入")));
        var transfer = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        var export = new Button { Content = T("导出…") };
        export.Click += (_, _) => _ = ExportArchiveAsync();
        var import = new Button { Content = T("导入…") };
        import.Click += (_, _) => _ = ImportArchiveAsync();
        transfer.Children.Add(export);
        transfer.Children.Add(import);
        _content.Children.Add(Anchor("general.transfer", SettingsUi.Card(
            T("设置与数据"),
            T("存成一个文件，换电脑、重装后导回来"),
            transfer,
            info: T("设置、快捷键、翻译服务、网页搜索、片段和文字收藏、生词本、便签存成一个文件。普通历史、图片和文件类的收藏不在文件里；截图的存储文件夹、登录时打开和系统权限要在新电脑上重新设。"))));
        // 每天自动备份的几行和「设置与数据」在同一组「导出与导入」里（mac TransferSection 只有一组）
        BuildBackupRows();
    }

    /// <summary>设置 › 通用 › 高级：触控板触感、数据目录（挤压弹开删掉了，改过的人才看得到）。</summary>
    private void BuildGeneralAdvanced()
    {
        AddAdvancedHeader("general");
        // 删掉了的选项（PLAN-v73）：改过才列
        RetiredRow("general.squeeze", () => AddToggle(T("呼出面板时挤压弹开"), string.Empty,
            SettingsService.Current.PanelSqueezeEntrance,
            isOn =>
            {
                SettingsService.Current.PanelSqueezeEntrance = isOn;
                SettingsService.Save();
            }, T("剪贴板、启动器和翻译浮窗都这样；系统关了动画效果时不弹。")));
        Anchor("general.haptics", AddToggle(T("触控板触感"), string.Empty, SettingsService.Current.Haptics, isOn =>
        {
            SettingsService.Current.Haptics = isOn;
            SettingsService.Save();
        }, T("截图框选时吸到窗口边、屏幕边，角落缩略图拉到能甩走，刘海岛切歌、展开，都会轻轻震一下。要 Windows 11 24H2 和带触感的触控板或鼠标，没有的话开着也不影响。")));
        var reveal = new Button { Content = T("在资源管理器中显示") };
        AutomationProperties.SetName(reveal, T("在资源管理器中显示数据目录"));
        reveal.Click += (_, _) => OpenDataDirectory();
        // 数据目录自己一组（mac GeneralTab 高级：动效 ｜ 数据目录）
        _content.Children.Add(new Border { Height = 8 });
        _content.Children.Add(Anchor("general.dataFolder", SettingsUi.Card(
            T("数据目录"), T("数据库、图片、日志和每日备份都在这里"), reveal,
            info: T("剪贴板历史、便签、截图历史和每天的自动备份都存在这个文件夹里。"))));
    }

    /// <summary>
    /// 导出：按类别勾选，可选密码（第三版 §2.2；PLAN-v44 复查照 mac ExportSheet）：页头「导出设置与数据」+「勾选要写进文件的内容。」，
    /// 每类下面一句写里面有什么（没内容的那一类不勾、勾选框灰着），一条线下面单独一个「包含翻译服务的密钥」开关，勾上才要密码、输两遍，
    /// 「密码不会存在任何地方」；密码不够长、两次不一样时那句换成橙字，「导出…」灰着。
    /// </summary>
    private async Task ExportArchiveAsync()
    {
        try
        {
            // 先照现在的样子组一份全的（不带密钥）：每类有几条、有没有内容、有没有存过密钥都从它看
            var full = ArchiveService.Build(Enum.GetValues<ArchiveSection>(), password: null);
            var hasSecrets = ArchiveService.HasSecrets(full);
            var checks = new Dictionary<ArchiveSection, CheckBox>();
            var panel = new StackPanel { Spacing = 10, MinWidth = 400, MaxWidth = 460 };
            foreach (var section in Enum.GetValues<ArchiveSection>())
            {
                var empty = ExportIsEmpty(section, full);
                var check = new CheckBox
                {
                    Content = TransferLabel(SectionTitle(section), ExportDetail(section, full)),
                    IsChecked = !empty,
                    IsEnabled = !empty,
                };
                checks[section] = check;
                panel.Children.Add(check);
            }

            panel.Children.Add(new Border { Height = 1, Background = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0)) });
            var includeSecrets = new CheckBox();
            panel.Children.Add(includeSecrets);
            // 密码两格和下面那句，和勾选框的字左对齐（mac TransferLabel.indent）
            var password = new PasswordBox { PlaceholderText = T("密码（至少 {0} 位）", SettingsArchive.MinPasswordLength) };
            AutomationProperties.SetName(password, T("密码"));
            var confirmation = new PasswordBox { PlaceholderText = T("再输一次") };
            AutomationProperties.SetName(confirmation, T("再输一次"));
            var passwordNote = new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap };
            var passwords = new StackPanel { Spacing = 6, Margin = new Thickness(28, 0, 0, 0) };
            passwords.Children.Add(password);
            passwords.Children.Add(confirmation);
            passwords.Children.Add(passwordNote);
            panel.Children.Add(passwords);

            var dialog = new ContentDialog
            {
                RequestedTheme = Theme.ElementTheme,
                Title = SettingsUi.Header(T("导出设置与数据"), T("勾选要写进文件的内容。"), Glyphs.Export, "general"),
                PrimaryButtonText = T("导出…"),
                CloseButtonText = T("取消"),
                DefaultButton = ContentDialogButton.Primary,
                Content = EdgeScroll.ToRightEdge(new ScrollViewer { Content = panel, MaxHeight = 480 }),
                XamlRoot = _shell.XamlRoot,
            };

            bool CanIncludeSecrets() => checks[ArchiveSection.Services].IsChecked == true && hasSecrets;
            bool Seals() => includeSecrets.IsChecked == true && CanIncludeSecrets();

            // 勾选、密码一变就跟上：密钥那一项能不能勾、那句写什么，密码框露不露，「导出…」能不能点（mac canExport）
            void Refresh()
            {
                includeSecrets.IsEnabled = CanIncludeSecrets();
                includeSecrets.Content = TransferLabel(T("包含翻译服务的密钥"),
                    checks[ArchiveSection.Services].IsChecked != true ? T("要先勾选「翻译服务」")
                    : !hasSecrets ? T("这些服务还没有存密钥")
                    : T("勾上后设一个密码，密钥加密后写进文件，导入时输同一个密码；不勾就只导出服务，不带密钥"));
                passwords.Visibility = Seals() ? Visibility.Visible : Visibility.Collapsed;
                var mismatch = password.Password.Length > 0 && password.Password.Length < SettingsArchive.MinPasswordLength
                    ? T("密码至少 {0} 位", SettingsArchive.MinPasswordLength)
                    : confirmation.Password.Length > 0 && confirmation.Password != password.Password
                        ? T("两次输入的密码不一样")
                        : null;
                passwordNote.Text = mismatch ?? T("密码不会存在任何地方；忘了的话，重新导出一份就行。");
                passwordNote.Foreground = mismatch is null ? Theme.SecondaryText() : Theme.Caution();
                dialog.IsPrimaryButtonEnabled = checks.Values.Any(box => box.IsChecked == true) &&
                    (!Seals() || password.Password.Length >= SettingsArchive.MinPasswordLength && password.Password == confirmation.Password);
            }

            foreach (var box in checks.Values)
            {
                box.Click += (_, _) => Refresh();
            }

            includeSecrets.Click += (_, _) => Refresh();
            password.PasswordChanged += (_, _) => Refresh();
            confirmation.PasswordChanged += (_, _) => Refresh();
            Refresh();
            // 存好了才收：没选地方、没写成就停在表单上，勾好的和输了两遍的密码都还在（mac export）
            string? written = null;
            dialog.PrimaryButtonClick += async (_, args) =>
            {
                args.Cancel = true;
                var deferral = args.GetDeferral();
                written = await SaveArchiveAsync(
                    checks.Where(pair => pair.Value.IsChecked == true).Select(pair => pair.Key).ToList(),
                    Seals() ? password.Password : null);
                args.Cancel = written is null;
                deferral.Complete();
            };
            if (await dialog.ShowAsync() == ContentDialogResult.Primary && written is not null)
            {
                NoticeHost.ShowWith(T("已导出"), Path.GetFileName(written), NoticeTone.Success, Glyphs.Export, null, NoticeActions.Reveal(written));
            }
        }
        catch (Exception ex)
        {
            Log.Error("settings.export-failed", ex);
            NoticeHost.Show(T("没能导出"), ErrorText.For(ex), NoticeTone.Error);
        }
    }

    /// <summary>选存到哪、写出去，返回写好的路径；没选、没写成是 null（没写成的在提示里说了）。不抛。</summary>
    private async Task<string?> SaveArchiveAsync(IReadOnlyCollection<ArchiveSection> sections, string? password)
    {
        try
        {
            // 导入时不肯全收的别写出去（mac exportProblem）：说清哪一类多了、先取消勾选什么
            var archive = ArchiveService.Build(sections, password);
            if (archive.ExportProblem() is { } problem)
            {
                NoticeHost.Show(T("没能导出"), problem, NoticeTone.Warning);
                return null;
            }

            var picker = new FileSavePicker(AppWindow.Id)
            {
                SuggestedFileName = T("Kitty Tools 设置 {0:yyyy-MM-dd}", DateTime.Now),
                DefaultFileExtension = ".json",
            };
            picker.FileTypeChoices.Add(T("JSON 文件"), new List<string> { ".json" });
            var file = await picker.PickSaveFileAsync();
            if (file is null || string.IsNullOrEmpty(file.Path))
            {
                return null;
            }

            if (ArchiveService.WriteFile(file.Path, archive) is { } path)
            {
                return path;
            }

            NoticeHost.Show(T("没能导出"), T("文件写不进去（盘满了、被占着，或者没有写那个文件夹的权限）"), NoticeTone.Error);
        }
        catch (Exception ex)
        {
            Log.Error("settings.export-failed", ex);
            NoticeHost.Show(T("没能导出"), ErrorText.For(ex), NoticeTone.Error);
        }

        return null;
    }

    /// <summary>导出、导入表单里一类的名字 + 下面一句小字（mac TransferLabel）。</summary>
    private static StackPanel TransferLabel(string title, string detail)
    {
        var label = new StackPanel { Spacing = 1 };
        label.Children.Add(new TextBlock { Text = title });
        label.Children.Add(new TextBlock
        {
            Text = detail,
            FontSize = 12,
            Foreground = Theme.SecondaryText(),
            TextWrapping = TextWrapping.Wrap,
        });
        return label;
    }

    /// <summary>片段与收藏、生词本、便签可能一条都没有（便签这次用不了也算）：没东西可导出，不勾（mac ExportSheet.isEmpty）。</summary>
    private static bool ExportIsEmpty(ArchiveSection section, SettingsArchive archive) => section switch
    {
        ArchiveSection.Clips => (archive.Clips?.Count ?? 0) == 0 && (archive.ClipGroups?.Count ?? 0) == 0,
        ArchiveSection.Vocabulary => (archive.Vocabulary?.Count ?? 0) == 0,
        ArchiveSection.Notes => NoteStore.Instance is not { } notes || notes.Book.Exportable.Count == 0,
        _ => false,
    };

    /// <summary>
    /// 导出表单里每一类下面那句（mac ExportSheet.detail）。设置、快捷键 Windows 整类写进文件（mac 只写改过的），所以写一共几项。
    /// </summary>
    private static string ExportDetail(ArchiveSection section, SettingsArchive archive)
    {
        switch (section)
        {
            case ArchiveSection.Preferences:
                return T("各页的设置，共 {0} 项", archive.WindowsPreferences?.Count ?? 0);
            case ArchiveSection.Hotkeys:
                return T("全局快捷键，共 {0} 个", archive.WindowsHotkeys?.Count ?? 0);
            case ArchiveSection.Services:
                return T("{0} 个服务的名称、地址、模型和开关", archive.TranslateServices?.Count ?? 0);
            case ArchiveSection.Engines:
                return T("{0} 条", archive.SearchEngines?.Count ?? 0);
            case ArchiveSection.Clips:
            {
                var (count, groups) = (archive.Clips?.Count ?? 0, archive.ClipGroups?.Count ?? 0);
                var kept = count == 0 && groups == 0 ? T("还没有片段或文字类的收藏")
                    : groups > 0 ? T("{0} 条文字、{1} 个收藏夹，原样写进文件（不加密、不带格式）", count, groups)
                    : T("{0} 条文字，原样写进文件（不加密、不带格式）", count);
                // 图片、文件类的收藏不进文件：说一声各有几条
                var retained = ClipboardService.Instance?.Store is { } clips
                    ? clips.Items.Where(ClipboardStore.IsRetained).ToList()
                    : new List<ClipEntry>();
                var images = retained.Count(entry => entry.Kind == ClipKind.Image);
                var files = retained.Count(entry => entry.Kind == ClipKind.Files);
                var skipped = new List<string>();
                if (images > 0)
                {
                    skipped.Add(T("{0} 张图片", images));
                }

                if (files > 0)
                {
                    skipped.Add(T("{0} 个文件", files));
                }

                return skipped.Count == 0 ? kept : L10n.Clauses(new[] { kept, T("另有 {0}类的收藏不在文件里", L10n.List(skipped)) });
            }
            case ArchiveSection.Vocabulary:
            {
                var count = archive.Vocabulary?.Count ?? 0;
                return count == 0 ? T("还没有收藏的翻译") : T("{0} 条收藏的翻译，原样写进文件（不加密）", count);
            }
            default:
                if (NoteStore.Instance is not { } store)
                {
                    return T("便签这次用不了，不带这一类");
                }

                var notes = store.Book.Exportable.Count;
                return notes == 0 ? T("还没有便签") : T("{0} 条便签的文字，原样写进文件（不加密）；图片和「最近删除」里的不带", notes);
        }
    }

    /// <summary>导入：选文件 → 读出来（不是我们的文件只提示）→ 列出里面有哪几类、要先说的，确认后先备份再合并（第三版 §2.2、PLAN-v9 G3）。</summary>
    private async Task ImportArchiveAsync()
    {
        try
        {
            var picker = new FileOpenPicker(AppWindow.Id);
            picker.FileTypeFilter.Add(".json");
            var file = await picker.PickSingleFileAsync();
            if (file is null || string.IsNullOrEmpty(file.Path))
            {
                return;
            }

            if (await ReadArchiveAsync(file.Path) is { } archive)
            {
                await ReviewAndApplyAsync(archive, restoring: null);
            }
        }
        catch (Exception ex)
        {
            Log.Error("settings.import-failed", ex);
            NoticeHost.Show(T("没能导入"), ErrorText.For(ex), NoticeTone.Error);
        }
    }

    /// <summary>读一个导出 / 备份文件；太大、不是我们的文件时提示并返回 null。</summary>
    private static async Task<SettingsArchive?> ReadArchiveAsync(string path)
    {
        var info = new FileInfo(path);
        if (!info.Exists || info.Length > SettingsArchive.MaxFileBytes)
        {
            NoticeHost.Show(T("文件太大"), T("导出文件最多 32 MB"), NoticeTone.Warning);
            return null;
        }

        // 格式比自己新的说「先更新」，读不出的说读不出（R85，同 mac 那三句）
        var (archive, failure) = SettingsArchive.Read(await File.ReadAllTextAsync(path));
        if (archive is null)
        {
            NoticeHost.Show(SettingsArchive.FailureText(failure), failure == SettingsArchive.ReadFailure.Newer ? string.Empty : T("换一个文件试试"),
                NoticeTone.Error);
        }

        return archive;
    }

    /// <summary>
    /// 导入 / 从备份恢复的确认（PLAN-v9 G3，照 mac ImportSheet）：只列文件里有的几类（各写清是整类换掉还是合并，默认都勾），
    /// 翻译服务会连到的自己填的主机一行一个（不省略）贴在它下面，带密钥时一个密码框，会让历史留得更少、隐私变弱的橙字先说；
    /// 导入时最后一句提醒只导入信得过的文件。确定时先核密码、把现在的存一份（不成就停在表单上，什么都没写），再合并勾上的几类。
    /// restoring：从备份恢复时是那一份的名字（页头和按钮换成「恢复」，不出「信得过」那句）。
    /// </summary>
    private async Task ReviewAndApplyAsync(SettingsArchive archive, string? restoring)
    {
        var settings = SettingsService.Current;
        var panel = new StackPanel { Spacing = 8, MinWidth = 400, MaxWidth = 460 };
        panel.Children.Add(new TextBlock
        {
            Text = restoring is null
                ? settings.DailyBackup
                    ? T("导入不能撤销；动手之前会先把现在的存一份，设置和快捷键可以用「从备份恢复」换回去。")
                    : T("导入不能撤销。")
                : settings.DailyBackup
                    ? T("恢复不能撤销；动手之前会先把现在的存一份，设置和快捷键可以用「从备份恢复」换回去。")
                    : T("恢复不能撤销。"),
            TextWrapping = TextWrapping.Wrap,
            Foreground = Theme.SecondaryText(),
        });

        var checks = new Dictionary<ArchiveSection, CheckBox>();
        void Offer(ArchiveSection section, bool present, string detail)
        {
            if (!present)
            {
                return;
            }

            var check = new CheckBox { IsChecked = true, Content = TransferLabel(SectionTitle(section), detail) };
            checks[section] = check;
            panel.Children.Add(check);
        }

        TextBlock Line(string text, Brush color) => new()
        {
            Text = text,
            FontSize = 12,
            Foreground = color,
            TextWrapping = TextWrapping.Wrap,
        };

        // Mac 的文件：设置只拿状态屏的状态和提醒（R82），快捷键不导
        if (archive.WindowsSettings is { Count: > 0 })
        {
            Offer(ArchiveSection.Preferences, true, T("整类换成文件里的"));
        }
        else
        {
            Offer(ArchiveSection.Preferences, archive.MacLists is not null, T("只导状态屏的状态和提醒（按 id 合并、本机的不删）；别的 Mac 设置不导"));
        }

        Offer(ArchiveSection.Hotkeys, archive.WindowsKeys is { Count: > 0 }, T("{0} 个：整类换成文件里的", archive.WindowsKeys?.Count ?? 0));
        Offer(ArchiveSection.Services, archive.TranslateServices is { Count: > 0 },
            T("{0} 个：已有的按文件更新，没有的加上；现在的服务不会删", archive.TranslateServices?.Count ?? 0));

        // 紧跟在「翻译服务」下面、跟着它收放（mac hostList）：一行一个、折行不截断，多了在框里滚
        FrameworkElement? hosts = null;
        if (checks.ContainsKey(ArchiveSection.Services) && ImportReview.Addresses(archive) is { Count: > 0 } addresses)
        {
            var list = new StackPanel { Spacing = 2 };
            list.Children.Add(Line(T("要翻译的文字和密钥会发到这些地址（共 {0} 个）：", addresses.Count), Theme.SecondaryText()));
            foreach (var address in addresses)
            {
                var line = Line(address, Theme.SecondaryText());
                line.IsTextSelectionEnabled = true;
                list.Children.Add(line);
            }

            hosts = addresses.Count > 8
                ? new ScrollViewer { MaxHeight = 126, Content = list, Margin = new Thickness(28, 0, 0, 0), Padding = new Thickness(0, 0, 16, 0) }
                : new Border { Child = list, Margin = new Thickness(28, 0, 0, 0) };
            panel.Children.Add(hosts);
        }

        Offer(ArchiveSection.Engines, archive.SearchEngines is { Count: > 0 },
            T("{0} 条：已有的按文件更新，没有的加上；现在的不会删", archive.SearchEngines?.Count ?? 0));
        Offer(ArchiveSection.Clips, archive.Clips is { Count: > 0 },
            T("{0} 条文字：同样的文字不重复加，只补上收藏、片段和收藏夹；现在的不会删", archive.Clips?.Count ?? 0));
        Offer(ArchiveSection.Vocabulary, archive.Vocabulary is { Count: > 0 }, T("{0} 条：已有的不重复加；现在的不会删", archive.Vocabulary?.Count ?? 0));
        Offer(ArchiveSection.Notes, archive.Notes is { Count: > 0 },
            NoteStore.Instance is null
                ? T("便签这次用不了，这一类会跳过")
                : T("{0} 条：没有的加上；两边都有的留改得晚的，换下来的那一版进「最近删除」", archive.Notes?.Count ?? 0));
        if (checks.Count == 0)
        {
            NoticeHost.Show(T("这个文件里没有能导入的"), T("Mac 导出的文件里的设置和快捷键不导（两边的含义不一样）"), NoticeTone.Warning);
            return;
        }

        PasswordBox? password = null;
        StackPanel? secretsForm = null;
        var passwordNote = Line(string.Empty, Theme.SecondaryText());
        void SayPassword(string? problem)
        {
            passwordNote.Text = problem ?? T("不填就只导入服务，不导入密钥。");
            passwordNote.Foreground = problem is null ? Theme.SecondaryText() : Theme.Caution();
        }

        if (archive.Secrets is not null && checks.ContainsKey(ArchiveSection.Services))
        {
            password = new PasswordBox { PlaceholderText = T("导出时设的密码") };
            AutomationProperties.SetName(password, T("导出时设的密码"));
            password.PasswordChanged += (_, _) => SayPassword(null);
            SayPassword(null);
            secretsForm = new StackPanel { Spacing = 6 };
            secretsForm.Children.Add(new Border { Height = 1, Margin = new Thickness(0, 0, 0, 4), Background = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0)) });
            secretsForm.Children.Add(new TextBlock { Text = T("文件里带着加密的密钥") });
            secretsForm.Children.Add(password);
            secretsForm.Children.Add(passwordNote);
            panel.Children.Add(secretsForm);
        }

        // 「设置」那一类会带来的：历史留得更少、隐私保护变弱（橙字），会添加的插件；取消勾选「设置」就收起（mac 同）
        var effects = new StackPanel { Spacing = 8 };
        var current = ArchiveService.Build(new[] { ArchiveSection.Preferences });
        foreach (var cut in ImportReview.HistoryCuts(archive, current))
        {
            effects.Children.Add(Line(cut, Theme.Caution()));
        }

        if (ImportReview.PrivacyLosses(archive, current) is { Count: > 0 } losses)
        {
            effects.Children.Add(Line(restoring is null
                ? T("导入后隐私保护会比现在弱：{0}。", L10n.Clauses(losses))
                : T("恢复后隐私保护会比现在弱：{0}。", L10n.Clauses(losses)), Theme.Caution()));
        }

        var added = ImportReview.AddedPlugins(archive, current);
        var addedTitles = Features.Plugins.Where(plugin => added.Contains(Features.Key(plugin))).Select(Features.Title).ToList();
        if (addedTitles.Count > 0)
        {
            effects.Children.Add(Line(restoring is null
                ? T("导入后会添加插件：{0}。", L10n.List(addedTitles))
                : T("恢复后会添加插件：{0}。", L10n.List(addedTitles)), Theme.SecondaryText()));
        }

        if (effects.Children.Count > 0)
        {
            panel.Children.Add(effects);
        }

        if (restoring is null)
        {
            panel.Children.Add(Line(
                T("只导入自己导出的、或信得过的人给的文件：设置会照文件改；翻译服务和网页搜索的地址也照文件里的，要翻译的文字、密钥和搜索的内容会发到那里；快捷链接能打开任意网址和文件。"),
                Theme.SecondaryText()));
        }

        // 页头第二行：这个文件是哪来的（看得出选的是不是那一个）
        var source = archive is { Version: { Length: > 0 } version, ExportedAt: { } exported }
            ? T("Kitty Tools {0} 在 {1} 导出的文件。", version, T("{0:yyyy年M月d日 HH:mm}", exported.LocalDateTime))
            : string.Empty;
        var dialog = new ContentDialog
        {
            RequestedTheme = Theme.ElementTheme,
            // 页头照 mac ImportSheet：「导入设置与数据」（下面一句是哪来的）/「从备份恢复」（下面一句是哪一份），40 色块
            Title = restoring is null
                ? SettingsUi.Header(T("导入设置与数据"), source, Glyphs.Import, "general")
                : SettingsUi.Header(T("从备份恢复"), restoring, Glyphs.History, "general"),
            PrimaryButtonText = restoring is null ? T("导入") : T("恢复"),
            CloseButtonText = T("取消"),
            DefaultButton = ContentDialogButton.Primary,
            Content = EdgeScroll.ToRightEdge(new ScrollViewer { Content = panel, MaxHeight = 480 }),
            XamlRoot = _shell.XamlRoot,
        };

        bool Chosen(ArchiveSection section) => checks.TryGetValue(section, out var box) && box.IsChecked == true;
        void Refresh()
        {
            dialog.IsPrimaryButtonEnabled = checks.Values.Any(box => box.IsChecked == true);
            var services = Chosen(ArchiveSection.Services) ? Visibility.Visible : Visibility.Collapsed;
            if (hosts is not null)
            {
                hosts.Visibility = services;
            }

            if (secretsForm is not null)
            {
                secretsForm.Visibility = services;
            }

            effects.Visibility = Chosen(ArchiveSection.Preferences) ? Visibility.Visible : Visibility.Collapsed;
        }

        foreach (var box in checks.Values)
        {
            box.Click += (_, _) => Refresh();
        }

        // 先核密码、再存一份现在的，都成了表单才收、才开始写；哪一步不成就停在表单上，这时什么都还没写（mac install）
        Dictionary<string, string>? secrets = null;
        dialog.PrimaryButtonClick += (_, args) =>
        {
            secrets = null;
            if (password is { Password.Length: > 0 } && Chosen(ArchiveSection.Services))
            {
                secrets = ArchiveCrypto.Unseal(archive.Secrets!, password.Password, archive.TranslateServices!);
                if (secrets is null)
                {
                    Log.Warn("archive.import-refused password");
                    args.Cancel = true;
                    SayPassword(T("密码不对（也可能是文件里的翻译服务被改动过）"));
                    secretsForm?.StartBringIntoView();
                    return;
                }
            }

            if (ArchiveService.BackupBeforeImport() is null)
            {
                args.Cancel = true;
                NoticeHost.Show(T("没能先把现在的存一份"), restoring is null ? T("所以没有导入") : T("所以没有恢复"), NoticeTone.Error);
            }
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        var chosen = checks.Keys.Where(Chosen).ToList();
        var (outcome, error) = ArchiveService.Apply(ArchiveService.Only(archive, chosen), secrets);
        if (error is not null)
        {
            NoticeHost.Show(restoring is null ? T("导入没成功") : T("恢复没成功"), error, NoticeTone.Error);
            return;
        }

        // 照新的保留天数、图片上限当场清（mac transfer.applied）；只有这次导了设置才归到导入头上说
        var pruned = ClipboardService.Instance?.EnforceLimits() ?? 0;
        // 只勾了便签、便签这次又用不了：一类都没导进去，不能说「已导入」（mac title / summary）
        if (outcome.NotesSkipped && chosen.Count == 1)
        {
            NoticeHost.Show(restoring is null ? T("没有导入") : T("没有恢复"), T("便签这次用不了"), NoticeTone.Warning);
            return;
        }

        NoticeHost.ShowWith(
            restoring is null ? T("已导入") : T("已恢复"),
            T("{0} 类", chosen.Count - (outcome.NotesSkipped ? 1 : 0)) + (outcome.Secrets > 0 ? T("，含密钥") : string.Empty) +
            (pruned > 0 && chosen.Contains(ArchiveSection.Preferences) ? T("，清理了 {0} 条历史", pruned) : string.Empty) +
            (outcome.ClipsAdded + outcome.WordsAdded > 0 ? T("，新增片段 / 收藏 {0} 条、生词 {1} 条", outcome.ClipsAdded, outcome.WordsAdded) : string.Empty) +
            (outcome.NotesUnsaved
                ? T("；便签没存上，稍后会自动再试")
                : outcome.NotesSkipped
                    ? T("；便签这次用不了，没导")
                    : outcome.NotesAdded + outcome.NotesUpdated > 0
                        ? T("，便签新增 {0} 条、更新 {1} 条", outcome.NotesAdded, outcome.NotesUpdated)
                        : string.Empty),
            outcome.NotesSkipped || outcome.NotesUnsaved ? NoticeTone.Warning : NoticeTone.Success, Glyphs.Import, null);
        BuildPage("general");
    }

    /// <summary>
    /// 每天自动备份的三行（PLAN-v9 G2，照 mac TransferSection.backupRows）：开关；已有的备份 +「从备份恢复」；另存一份到（开关开着时）。
    /// 备份在这台电脑上，不跟着导出导入走。
    /// </summary>
    private void BuildBackupRows()
    {
        var settings = SettingsService.Current;
        Border? mirror = null;
        Anchor("general.backup", AddToggle(T("每天自动备份"),
            T("每天在这台电脑上存一份，留 {0} 份", ArchiveService.DailyKeep),
            settings.DailyBackup,
            isOn =>
            {
                settings.DailyBackup = isOn;
                SettingsService.Save();
                if (isOn)
                {
                    ShellRuntime.ScheduleBackup();
                }

                // 不整页重建：「另存一份到」跟着露出 / 收起（mac $backsUp.revealsRows）
                if (mirror is not null)
                {
                    ShowRows(animate: true, (mirror, isOn));
                }
            }, T("导入前也会先存一份，设置和快捷键导错了能换回去。不含密钥。")));

        var copies = ArchiveService.BackupFiles("Kitty Tools 自动备份 *.json")
            .Concat(ArchiveService.BackupFiles("Kitty Tools 导入前 *.json"))
            .Select(path => (Path: path, Title: ImportReview.BackupTitle(path, DateTime.Now), At: File.GetLastWriteTime(path)))
            .Where(copy => copy.Title is not null)
            .OrderByDescending(copy => copy.At)
            .ToList();
        var restore = new DropDownButton { Content = T("从备份恢复"), IsEnabled = copies.Count > 0 };
        var menu = new MenuFlyout();
        foreach (var copy in copies)
        {
            var item = new MenuFlyoutItem { Text = copy.Title ?? string.Empty };
            item.Click += async (_, _) =>
            {
                try
                {
                    if (await ReadArchiveAsync(copy.Path) is { } archive)
                    {
                        await ReviewAndApplyAsync(archive, copy.Title);
                    }
                }
                catch (Exception ex)
                {
                    Log.Error("settings.restore-failed", ex);
                    NoticeHost.Show(T("没能恢复"), ErrorText.For(ex), NoticeTone.Error);
                }
            };
            menu.Items.Add(item);
        }

        restore.Flyout = menu;
        var latest = copies.FirstOrDefault();
        // 「最近一份：今天 09:12，共 5 份」（mac SettingsBackup.summary：写的时刻按「今天 / 昨天 HH:mm / 几月几日」说，不另带日期）
        var copiesCard = SettingsUi.Card(
            T("已有的备份"),
            latest.Title is null
                ? T("还没有备份")
                : T("最近一份：{0}，共 {1} 份", SettingsSummary.Backup(true, latest.At, false, DateTime.Now).Text, copies.Count),
            restore);
        // 这台电脑上那份没备成：橙字另起一行挂在这里（mac TransferSection.backupRows）
        if (settings.DailyBackup && ArchiveService.DailyProblem is { } dailyProblem)
        {
            AddProblemLine(copiesCard, dailyProblem);
        }

        _content.Children.Add(Anchor("general.restore", copiesCard));

        var folder = settings.BackupCopyFolder;
        var controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        if (!string.IsNullOrEmpty(folder))
        {
            // 不去碰那个文件夹（可能是卡住的网络盘）：名字只取路径最后一段，图标用符号（同 mac）。
            var name = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
            name.Children.Add(new FontIcon { Glyph = Glyphs.OpenFolder, FontSize = 14, Foreground = Theme.SecondaryText() });
            name.Children.Add(new TextBlock
            {
                Text = Path.GetFileName(folder.TrimEnd('\\', '/')) is { Length: > 0 } last ? last : folder,
                MaxWidth = 180,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = Theme.SecondaryText(),
            });
            ToolTipService.SetToolTip(name, folder);
            controls.Children.Add(name);
            var stop = new HyperlinkButton { Content = T("不再另存"), VerticalAlignment = VerticalAlignment.Center };
            SettingsUi.PressText(stop);
            ToolTipService.SetToolTip(stop, T("已经存过去的文件不会删"));
            stop.Click += (_, _) =>
            {
                settings.BackupCopyFolder = null;
                ArchiveService.CopyProblem = null;
                SettingsService.Save();
                BuildPage("general");
            };
            controls.Children.Add(stop);
        }

        var choose = new Button { Content = string.IsNullOrEmpty(folder) ? T("选择…") : T("更改…") };
        choose.Click += async (_, _) =>
        {
            try
            {
                var picker = new FolderPicker(AppWindow.Id);
                var result = await picker.PickSingleFolderAsync();
                if (result is null || string.IsNullOrEmpty(result.Path))
                {
                    return;
                }

                settings.BackupCopyFolder = result.Path;
                ArchiveService.CopyProblem = null;
                SettingsService.Save();
                // 选完当场存一份过去（同 mac）；在后台，免得卡在网络盘上。
                var target = result.Path;
                ArchiveService.CopyProblem = await Task.Run(() => ArchiveService.CopyLatestDaily(target));
                BuildPage("general");
            }
            catch (Exception ex)
            {
                Log.Error("settings.backup-folder-failed", ex);
            }
        };
        controls.Children.Add(choose);
        // 「不加密」留在副标题里：这是那句必须先知道的（mac 规格 §5.1）；没存过去的原因另起一行橙字，不顶掉它（mac BackupFolderRow）
        var description = string.IsNullOrEmpty(folder)
            ? T("再存一份到别处，文件不加密")
            : T("每天那份也存到这里，文件不加密");
        // ⓘ 照 mac 原句（「iCloud 云盘」换成 OneDrive；导出的文件带便签，ArchiveService 的七类）
        mirror = SettingsUi.Card(
            T("另存一份到"),
            description,
            controls,
            info: string.IsNullOrEmpty(folder)
                ? T("再选一个文件夹（比如 OneDrive 里的），每天那份也存过去，硬盘坏了、换电脑时还在。片段、收藏、生词和便签原样写在里面。")
                : T("文件名末尾的 {0} 是这台电脑的编号，几台电脑可以共用一个文件夹。片段、收藏、生词和便签原样写在里面。", ArchiveService.DeviceTag));
        if (ArchiveService.CopyProblem is { } problem)
        {
            AddProblemLine(mirror, problem);
        }

        // 自动备份关着时不显示（建着、收起，开关拨开时露出来）
        mirror.Visibility = settings.DailyBackup ? Visibility.Visible : Visibility.Collapsed;
        _content.Children.Add(Anchor("general.mirror", mirror));
    }

    /// <summary>
    /// 一行的副标题下面另起一行橙字（mac 行 label 里再一个 Text 染橙：状态和问题两行都在，同步那一行、备份的两行）；读屏的名字也带上它。
    /// </summary>
    private static TextBlock AddProblemLine(Border card, string problem)
    {
        var line = new TextBlock
        {
            Text = problem,
            FontSize = Theme.FontSize("Kitty.FontSize.Label"),
            Foreground = Theme.Caution(),
            TextWrapping = TextWrapping.Wrap,
        };
        if (SettingsUi.DescriptionLabel(card)?.Parent is StackPanel lines)
        {
            lines.Children.Add(line);
            AutomationProperties.SetName(card, T("{0}，{1}", AutomationProperties.GetName(card), problem));
        }

        return line;
    }

    /// <summary>
    /// 设置 › 通用 › 同步（PLAN-v5 §4.4；布局照 mac SyncSection）：没开时一行「连接服务器…」（WebDAV，PLAN-v19，对话框在
    /// SettingsWindow.SyncServer.cs）+「选择文件夹…」；开着时文件夹或服务器 +「停止同步」+
    /// 「立即同步」（等确认时换成「继续同步」），说明是状态，出了问题橙字；下面各类（PLAN-v12 加了状态屏的状态和提醒，六类）各一个开关，跟着的功能关着时说一声；最后是其他电脑。
    /// mac 另外能同步设置、便签和启动器收藏，Windows 这一版只有这六类（MAC-DIFF.md）。
    /// </summary>
    private void BuildSyncSection()
    {
        // 没开时是「在几台电脑之间同步」那一行，开着时是文件夹 / 服务器那一行：同一个登记项
        const string SyncRow = "general.sync";
        var settings = SettingsService.Current;
        // 组标题的 ⓘ 照 mac SyncSection 原句（密钥不同步写在「翻译服务」那一行）
        _content.Children.Add(SettingsUi.Section(T("同步"), null,
            T("勾上的几类在几台电脑之间保持一样，取消一类只是不再同步它。每台电脑只往自己的那份里写、读所有电脑的，改动一般几十秒到几分钟传过去（看同步盘多快；连服务器时大约一分钟一轮，三台起慢一些）。两台都改了同一条时，后改的留下（便签的另一版放进「最近删除」）；别处删掉的片段、收藏和生词，这台电脑上只是不再收藏；一轮要删的太多会先停下来问。停止同步后，文件夹里的东西留着，这台电脑上的也不动。")));
        var status = Syncer.Instance?.Status;
        if (!settings.SyncEnabled || string.IsNullOrEmpty(settings.SyncFolder))
        {
            // 选了文件夹、正在看里面有什么时两个按钮灰着（mac isBusy）
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
            var connect = new Button { Content = T("连接服务器…"), IsEnabled = !_syncLooking };
            connect.Click += (_, _) =>
            {
                WhatsNewHost.TouchSection("general", "同步");
                _ = ConnectSyncServerAsync();
            };
            buttons.Children.Add(connect);
            var choose = new Button { Content = T("选择文件夹…"), IsEnabled = !_syncLooking };
            choose.Click += (_, _) => _ = PickSyncFolderAsync();
            buttons.Children.Add(choose);
            // 照 mac offRow：长副标题、没有 ⓘ；看文件夹那一会儿换成「正在看这个文件夹…」
            _content.Children.Add(Anchor(SyncRow, SettingsUi.Card(
                T("在几台电脑之间同步"),
                _syncLooking
                    ? T("正在看这个文件夹…")
                    : T("选一个几台电脑都看得到的空文件夹（比如在 OneDrive 里新建一个），或者连一个 WebDAV 服务器；每台选同一个"),
                buttons)));
        }
        else
        {
            var folder = settings.SyncFolder ?? string.Empty;
            var server = Syncer.IsServer ? settings.SyncServer : null;
            var controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
            var name = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
            name.Children.Add(new FontIcon
            {
                Glyph = server is null ? Glyphs.OpenFolder : Glyphs.Server,
                FontSize = 14,
                Foreground = Theme.SecondaryText(),
            });
            name.Children.Add(new TextBlock
            {
                Text = server is null ? ShellIcons.DisplayName(folder) : SyncServerName(server),
                MaxWidth = 180,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = Theme.SecondaryText(),
            });
            // 服务器那一行悬停看整个网址和用户名（同 mac）
            ToolTipService.SetToolTip(name, server is null ? folder : T("{0}（{1}）", server, settings.SyncServerUser));
            controls.Children.Add(name);
            if (server is not null && server.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            {
                // 没加密的连接（mac 0.10.1 U2）：密码和同步的内容在网上都是明文。带开锁的符号（mac lock.open）：别和旁边能点的「停止同步…」看成一样的文字按钮
                var plain = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
                plain.Children.Add(new FontIcon { Glyph = Glyphs.Unlocked, FontSize = 12, Foreground = Theme.Caution() });
                plain.Children.Add(new TextBlock { Text = T("未加密"), FontSize = 12, Foreground = Theme.Caution() });
                ToolTipService.SetToolTip(plain, T("这个服务器的地址是 http，密码和同步的内容在网上都是明文的"));
                AutomationProperties.SetName(plain, T("未加密"));
                controls.Children.Add(plain);
            }

            var stop = new HyperlinkButton { Content = server is null ? T("停止同步") : T("停止同步…"), VerticalAlignment = VerticalAlignment.Center };
            SettingsUi.PressText(stop);
            ToolTipService.SetToolTip(
                stop, server is null ? T("文件夹里的东西留着，这台电脑上的也不动") : T("服务器上的东西留着，这台电脑上的也不动；凭据管理器里的密码和这台电脑上的副本会删掉"));
            stop.Click += async (_, _) =>
            {
                // 连服务器时先确认（mac 0.10.1 U2）：停了要重新填密码、整份重新下载镜像
                if (server is not null && !await ConfirmStopServerAsync())
                {
                    return;
                }

                Syncer.Instance?.ForgetServer();
                settings.SyncEnabled = false;
                SettingsService.Save();
                BuildPage("general");
            };
            controls.Children.Add(stop);
            // 这三颗和橙字出不出、写什么都由 ShowSyncState 管
            var update = new Button { Content = T("更新密码…"), Visibility = Visibility.Collapsed };
            update.Click += (_, _) => _ = UpdateSyncPasswordAsync();
            controls.Children.Add(update);
            // 刹车停下的那一类：用户看过要删几条之后放行这一轮，和「立即同步」换着出
            var resume = new Button { Content = T("继续同步"), Visibility = Visibility.Collapsed };
            resume.Click += (_, _) => Syncer.Instance?.ConfirmDeletions();
            controls.Children.Add(resume);
            var now = new Button { Content = T("立即同步") };
            now.Click += (_, _) => _ = Syncer.Instance?.RoundAsync(manual: true);
            controls.Children.Add(now);

            // 状态一行，出问题时另起一行橙字（两行都在，mac folderRow）
            var title = server is null ? T("同步文件夹") : T("同步服务器");
            var folderCard = SettingsUi.Card(title, SyncStatusLine(status), controls);
            var trouble = AddProblemLine(folderCard, string.Empty);
            trouble.Visibility = Visibility.Collapsed;
            var peers = SettingsUi.Card(T("其他电脑"), SyncPeersLine(status, server is not null));
            _content.Children.Add(Anchor(SyncRow, folderCard));
            KeepSyncRowsFresh(() => ShowSyncState(title, folderCard, trouble, peers, update, resume, now));

            // 先后照 mac SyncSection：设置与快捷键排第一，再便签、片段和收藏、生词本、网页搜索、翻译服务、状态屏的状态、提醒、启动器收藏
            AddSyncSettingsPart();
            // 便签（PLAN-v13）：没有账本，第一次合在选文件夹时已经问过，勾上不再问
            AddSyncPart(Core.Notes.NoteSyncFolder.NotesPart, T("便签"), T("连同正文里的图片"), Feature.Notes,
                settings.SyncNotes, value => settings.SyncNotes = value, asks: false);
            // 剪贴板开着、片段插件添加着，哪个都同步（PLAN-v29 C1、PLAN-v48，mac clipsDetail）
            AddSyncPart(Core.Sync.ClipSync.Kind, T("片段和收藏"), T("文字的片段、收藏和收藏夹；图片和文件的收藏不同步"), Feature.Clipboard,
                settings.SyncClips, value => settings.SyncClips = value, also: Feature.Snippets);
            AddSyncPart(Core.Sync.VocabularySync.Kind, T("生词本"), T("翻译里收藏的词句"), Feature.Translate,
                settings.SyncVocabulary, value => settings.SyncVocabulary = value);
            AddSyncPart(Core.Sync.EngineSync.Kind, T("网页搜索与快捷链接"), T("启动器里的网页搜索和快捷链接"), Feature.Launcher,
                settings.SyncEngines, value => settings.SyncEngines = value);
            // 设置、翻译服务、提醒、启动器收藏四行是「短副标题 + ⓘ」（mac SyncSection.part 的 info）
            AddSyncPart(Core.Sync.ServiceSync.Kind, T("翻译服务"), T("服务、顺序和设置，密钥不同步"), Feature.Translate,
                settings.SyncServices, value => settings.SyncServices = value, info: T("别的电脑上要自己填一次密钥。"));
            AddSyncPart(Core.Sync.StatusPresetSync.Kind, T("状态屏的状态"), T("状态屏里自己写的那几个状态"), Feature.StatusScreen,
                settings.SyncStatuses, value => settings.SyncStatuses = value);
            AddSyncPart(Core.Sync.ReminderSync.Kind, T("提醒"), T("提醒和各自的时间，几台都会响"), Feature.Reminders,
                settings.SyncReminders, value => settings.SyncReminders = value,
                info: T("有哪些提醒、各自的时间和方式都同步；几台都开着时几台都响。"));
            AddSyncPart(Core.Sync.LauncherFavoriteSync.Kind, T("启动器收藏"), T("空搜索框里收藏的那几个"), Feature.Launcher,
                settings.SyncLauncher == true, value => settings.SyncLauncher = value,
                info: T("这台没装的应用不显示，装上就回来。只在 Windows 电脑之间同步。"));

            _content.Children.Add(Anchor("general.syncPeers", peers));
        }

        // 页脚只留「文件不加密」这一句（PLAN-v28 X6：页脚只留三种）
        _content.Children.Add(SettingsUi.Footnote(T("同步文件夹（连服务器时是服务器上那个文件夹）里是不加密的文本文件和图片，能打开它的人都看得到。")));
    }

    /// <summary>
    /// 开着同步的这一页跟着走（mac 看着 NoteSyncer 的状态和每分钟的 tick）：一轮开始、结束（OnSyncChanged），设置存过，和每过一分钟
    /// （「3 分钟前」自己往前走）各重写一遍；同步在别处关掉了就整页重建。
    /// </summary>
    private void KeepSyncRowsFresh(Action show)
    {
        var page = _page;
        show();
        _page.Status += () =>
        {
            if (Syncer.Instance?.Enabled != false)
            {
                show();
                return;
            }

            DispatcherQueue.TryEnqueue(() =>
            {
                if (ReferenceEquals(page, _page))
                {
                    RebuildIfShowing("general", "sync");
                }
            });
        };
        var minute = DispatcherQueue.CreateTimer();
        minute.Interval = TimeSpan.FromMinutes(1);
        minute.Tick += (_, _) => page.Status?.Invoke();
        minute.Start();
        _pageStops.Add(minute.Stop);
    }

    /// <summary>文件夹 / 服务器那一行的状态、橙字、按钮和「其他电脑」照此刻的重写一遍（不重建：焦点、滚动都不动）。</summary>
    private void ShowSyncState(string title, Border card, TextBlock trouble, Border peers, Button update, Button resume, Button now)
    {
        var status = Syncer.Instance?.Status;
        var line = SyncStatusLine(status);
        SettingsUi.SetDescription(card, line);
        SettingsUi.SetDescription(peers, SyncPeersLine(status, Syncer.IsServer));
        // 正合着的这一会儿橙字和按钮不动：停着的时候每 20 秒也合一轮，不然它们跟着闪
        if (status?.State != "syncing")
        {
            var problem = status?.State switch
            {
                "confirm" => T("这一轮要删掉 {0} 条（便签是放进「最近删除」），先停下来等你确认", status.PendingDeletions),
                "stopped" or "busy" => status.Detail,
                _ => string.Empty,
            };
            trouble.Text = problem;
            trouble.Visibility = problem.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            update.Visibility = Syncer.IsServer && status?.NeedsPassword == true ? Visibility.Visible : Visibility.Collapsed;
            var waiting = status?.State == "confirm";
            var (hidden, shown) = waiting ? (now, resume) : (resume, now);
            var focused = hidden.FocusState;
            hidden.Visibility = Visibility.Collapsed;
            shown.Visibility = Visibility.Visible;
            if (focused != FocusState.Unfocused)
            {
                // 藏起来的那颗拿着焦点：交给换上来的（晚一拍：刚露出来的还拿不到焦点）
                DispatcherQueue.TryEnqueue(() => shown.Focus(focused));
            }
        }

        AutomationProperties.SetName(card, trouble.Text.Length > 0 ? T("{0}，{1}", T("{0}，{1}", title, line), trouble.Text) : T("{0}，{1}", title, line));
        AutomationProperties.SetName(peers, T("{0}，{1}", T("其他电脑"), SettingsUi.DescriptionOf(peers)));
    }

    /// <summary>其他电脑：名字（多久之前有改动）（mac peersLine；时刻是那台子文件夹里最后一次有文件变的时候）。</summary>
    private static string SyncPeersLine(SyncStatus? status, bool server)
        => status is { Peers.Count: > 0 }
            ? L10n.List(status.Peers.Select(peer => peer.Seen > 0
                ? T("{0}（{1}有改动）", peer.Name, SyncAgo(DateTimeOffset.FromUnixTimeMilliseconds(peer.Seen).ToLocalTime()))
                : peer.Name))
            : status is { LastSync: > 0 }
                ? server
                    ? T("还没有——在另一台电脑的 设置 › 通用 › 同步 里连同一个服务器上的同一个文件夹")
                    : T("还没有——在另一台电脑的 设置 › 通用 › 同步 里选同一个文件夹")
                : T("同步一轮之后列在这里");

    /// <summary>已经有别的电脑在同步（勾上一类要不要先问一句；现看，开着这一页时第一轮才合完）。</summary>
    private static bool HasSyncPeers => Syncer.Instance?.Status.Devices.Count > 0;

    /// <summary>
    /// 同步的一类：勾上才同步；它跟着的功能关着时说一声（勾着也先不同步，Syncer 里同样这么判断）。
    /// 勾上一类会是它第一次合、文件夹里又已经有别的电脑时，先问「合在一起？」（同 mac SyncSection.part）；不合就把开关拨回去。
    /// </summary>
    /// <remarks>also：这一类还跟着的另一个功能（片段与收藏跟着剪贴板、片段，PLAN-v29 C1）：哪个开着都同步，都关着才说先不同步。
    /// asks：第一次合之前问一句「合在一起？」（便签在选文件夹时问过了，不再问）。</remarks>
    private void AddSyncPart(string kind, string title, string detail, Feature feature, bool value, Action<bool> set, Feature? also = null,
        string? info = null, bool asks = true)
    {
        var toggle = SettingsUi.Toggle(value, async isOn =>
        {
            if (isOn && asks && HasSyncPeers && Syncer.Instance?.Joins(kind) == true &&
                !await ConfirmJoinAsync(T("「{0}」和已经在同步的电脑合在一起？", title), null))
            {
                BuildPage("general");
                return;
            }

            set(isOn);
            SettingsService.Save();
            if (isOn)
            {
                _ = Syncer.Instance?.RoundAsync();
            }
        }, title);
        FrameworkElement control = toggle;
        // 跟着的那一个关着：开关左边一颗小按钮直接过去（mac d6f136a3；跟着两个的「片段和收藏」说不清去哪一个，照 mac 不给）
        if (also is null && !Features.IsOn(feature))
        {
            var plugin = Features.IsPlugin(feature);
            var go = new Button { Content = plugin ? T("去添加") : T("去打开"), Padding = new Thickness(8, 2, 8, 3), FontSize = 12, MinHeight = 0, VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(go, T("{0}：{1}", Features.Title(feature), plugin ? T("去添加") : T("去打开")));
            go.Click += (_, _) => OpenRow(plugin ? "plugins" : "general", plugin ? null : "features", (plugin ? "plugin:" : "feature:") + Features.Key(feature));
            control = SettingsUi.Beside(go, toggle);
        }

        AddCard(SettingsUi.Card(title, SyncPartDetail(detail, feature, also), control, info: info));
    }

    /// <summary>同步一类的那一句：跟着的功能都关着时说先不同步，去哪打开是开关左边的按钮（mac SyncSection.partDetail / clipsDetail）。</summary>
    private static string SyncPartDetail(string detail, Feature feature, Feature? also)
    {
        if (Features.IsOn(feature) || (also is { } other && Features.IsOn(other)))
        {
            return detail;
        }

        return also is not null
            // 跟着两个的只有「片段和收藏」：剪贴板是功能、片段是插件（PLAN-v48，mac clipsDetail）
            ? T("剪贴板关着、片段插件没添加，先不同步；打开剪贴板或添加片段插件就接着同步")
            : Features.IsPlugin(feature)
                // 便签、提醒、状态屏是插件（PLAN-v44 复查，mac partDetail 插件那句）
                ? T("{0}插件没添加，先不同步", Features.Title(feature))
                : T("{0}关着，先不同步", Features.Title(feature));
    }

    /// <summary>
    /// 「设置与快捷键」（PLAN-v21）：settings 和 windows-settings 两类一个开关，不跟着哪个功能。勾上时还没合过、文件夹里又有别的电脑，
    /// 先问：第一次合是整个跟着别的电脑（D7，同 mac）。升级上来、已经开着同步的人这一行先不勾（SyncSettings 是 null），说一句是新的。
    /// </summary>
    private void AddSyncSettingsPart()
    {
        var settings = SettingsService.Current;
        // 短副标题 + ⓘ（mac：「各页的设置、快捷键和功能开关」，ⓘ 写跟着这台电脑的不同步）
        var detail = settings.SyncSettings is null
            ? T("新：这一版起能同步各页的设置、快捷键和功能开关了。已经开着同步的先不勾，勾上时先问一句")
            : T("各页的设置、快捷键和功能开关");
        Anchor("general.syncSettings", AddToggle(T("设置与快捷键"), detail, settings.SyncSettings == true, async isOn =>
        {
            if (isOn && HasSyncPeers && Syncer.Instance?.Joins(Core.Sync.SettingsSync.WindowsKind) == true &&
                !await ConfirmJoinAsync(SettingsJoinTitle, null, SettingsJoinNote))
            {
                BuildPage("general");
                return;
            }

            settings.SyncSettings = isOn;
            SettingsService.Save();
            if (isOn)
            {
                _ = Syncer.Instance?.RoundAsync();
            }
        }, T("开机启动、窗口位置、文件夹、麦克风这些跟着这台电脑的不同步。和 Mac 只同步两边都有的设置，快捷键只在 Windows 电脑之间同步。")));
    }

    /// <summary>「合在一起后……」：第一次选文件夹时、勾上还没合过的一类时共用（mac SyncSection.joinNote，去掉 Windows 不同步的几类）。</summary>
    private static string JoinNote =>
        T("合在一起后，这台电脑上的便签、片段、收藏、生词、网页搜索、翻译服务、状态屏的状态、提醒和启动器收藏会和它们的一起出现在每台电脑上（同样的不重复）；设置、快捷键、功能开关换成已经在同步的那几台的——剪贴板的保留天数、「不记录」的应用也跟着换，超出新保留天数的历史会清掉。之后同一条两边都改过的，后改的留下。");

    private static string SettingsJoinTitle => T("「设置与快捷键」和已经在同步的电脑合在一起？");

    /// <summary>勾上「设置与快捷键」时那一句（mac joinNote 里设置那半句，加上 Windows 才有的：关掉的功能会打开）。</summary>
    private static string SettingsJoinNote =>
        T("合在一起后，这台电脑的设置、快捷键、功能开关换成已经在同步的那几台的——剪贴板的保留天数、「不记录」的应用也跟着换，超出新保留天数的历史会清掉；这台关掉、它们没动过的功能会重新打开。之后同一项两边都改过的，后改的留下。");

    private Task<bool> ConfirmJoinAsync(string title, string? lead) => ConfirmJoinAsync(title, lead, JoinNote);

    private async Task<bool> ConfirmJoinAsync(string title, string? lead, string note)
        => await JoinDialog(title, lead, note).ShowAsync() == ContentDialogResult.Primary;

    private ContentDialog JoinDialog(string title, string? lead, string note) => new()
    {
        RequestedTheme = Theme.ElementTheme,
        Title = title,
        Content = new TextBlock { Text = (lead ?? string.Empty) + note, TextWrapping = TextWrapping.Wrap, MaxWidth = 420 },
        PrimaryButtonText = T("合在一起"),
        CloseButtonText = T("取消"),
        DefaultButton = ContentDialogButton.Primary,
        XamlRoot = _shell.XamlRoot,
    };

    /// <summary>自检用（PLAN-v21 第 4 批截图）：打开勾上「设置与快捷键」时那一问，截完调用方 Hide。</summary>
    internal ContentDialog ShowSettingsJoinForProbe()
    {
        var dialog = JoinDialog(SettingsJoinTitle, null, SettingsJoinNote);
        _ = dialog.ShowAsync();
        return dialog;
    }

    /// <summary>「刚刚」「3 分钟前」「今天 09:12」「12 月 3 日 09:12」：上次同步、其他电脑上次有改动共用（mac SyncSection.ago）。</summary>
    private static string SyncAgo(DateTimeOffset at)
    {
        var minutes = (DateTimeOffset.Now - at).TotalMinutes;
        return minutes < 1 ? T("刚刚")
            : minutes < 60 ? T("{0} 分钟前", (int)minutes)
            : at.Date == DateTime.Today ? T("今天 {0:HH:mm}", at)
            : T("{0:M 月 d 日 HH:mm}", at);
    }

    /// <summary>状态：上次同步的时刻（第一轮还没完时说正在同步）。</summary>
    private static string SyncStatusLine(SyncStatus? status)
    {
        var clauses = new List<string>();
        if (status is { LastSync: > 0 })
        {
            clauses.Add(T("上次同步：{0}", SyncAgo(DateTimeOffset.FromUnixTimeMilliseconds(status.LastSync).ToLocalTime())));
        }
        else
        {
            clauses.Add(status?.State == "syncing" ? T("正在同步…") : T("还没同步过"));
        }

        // 连服务器时（PLAN-v19）：还有几个没拿下来、没传上去（几句用 L10n.Clauses 接：中文「；」，英文「; 」）
        if (status is { Downloading: > 0 })
        {
            clauses.Add(T("还有 {0} 个文件没从服务器拿下来", status.Downloading));
        }

        if (status is { Uploading: > 0 })
        {
            clauses.Add(T("还有 {0} 个等着传上去", status.Uploading));
        }

        return L10n.Clauses(clauses);
    }

    /// <summary>服务器那一行：文件夹的名字（同文件夹那一行；整个网址和用户名悬停看），地址就是根的时候是主机名（同 mac SyncSection.shown）。</summary>
    private static string SyncServerName(string server)
    {
        if (!Uri.TryCreate(server, UriKind.Absolute, out var url))
        {
            return server;
        }

        var name = Uri.UnescapeDataString(url.AbsolutePath.TrimEnd('/').Split('/').Last());
        return name.Length == 0 ? url.Host : name;
    }

    /// <summary>选了同步文件夹、正在主线程外看里面有什么（mac SyncSection.looking）。</summary>
    private bool _syncLooking;

    private async Task PickSyncFolderAsync()
    {
        try
        {
            var picker = new FolderPicker(AppWindow.Id);
            var folder = await picker.PickSingleFolderAsync();
            if (folder is null || string.IsNullOrEmpty(folder.Path))
            {
                return;
            }

            // 空文件夹才开（或者已经有我们的标记）；否则提示。在后台看：可能是卡住的网络盘（同 mac「这一节不去碰那个文件夹」）。
            // 看的这一会儿那一行写「正在看这个文件夹…」、两个按钮灰着（mac looking / isBusy）
            var disk = new Core.Sync.SyncDisk(folder.Path);
            var own = SyncDevice.Instance?.Id;
            _syncLooking = true;
            RebuildIfShowing("general", "sync");
            (string? Marker, bool Foreign, int Others) seen;
            try
            {
                seen = await Task.Run(() =>
                {
                    var found = disk.Marker();
                    return (found, found is null && disk.LooksForeign(), disk.DeviceIds().Count(id => id != own));
                });
            }
            finally
            {
                _syncLooking = false;
                RebuildIfShowing("general", "sync");
            }

            var (marker, foreign, others) = seen;
            if (marker is null && foreign)
            {
                NoticeHost.Show(T("这个文件夹里已经有别的东西了"), T("请新建一个空文件夹来同步"), NoticeTone.Warning);
                return;
            }

            // 已经有别的电脑在用这个文件夹：先问合不合在一起（同 mac）。
            if (marker is not null && others > 0 &&
                !await ConfirmJoinAsync(T("和这个文件夹里的合在一起？"), T("这个文件夹里已经有 {0} 台电脑在同步。", others)))
            {
                return;
            }

            // 以前连过服务器（PLAN-v19）：密码、镜像清掉再换成文件夹
            Syncer.Instance?.ForgetServer();
            SettingsService.Current.SyncFolder = folder.Path;
            SettingsService.Current.SyncEnabled = true;
            // PLAN-v21：第一次开同步的人设置与快捷键、启动器收藏也勾上（升级上来已经开着的才先不勾）
            SettingsService.Current.SyncSettings ??= true;
            SettingsService.Current.SyncLauncher ??= true;
            SettingsService.Save();
            _ = Syncer.Instance?.RoundAsync();
            BuildPage("general");
        }
        catch (Exception ex)
        {
            Log.Error("settings.sync-folder-failed", ex);
        }
    }

    private static string SectionTitle(ArchiveSection section) => section switch
    {
        ArchiveSection.Preferences => T("设置"),
        ArchiveSection.Hotkeys => T("快捷键"),
        ArchiveSection.Services => T("翻译服务"),
        ArchiveSection.Engines => T("网页搜索与快捷链接"),
        ArchiveSection.Clips => T("片段与收藏"),
        ArchiveSection.Notes => T("便签"),
        _ => T("生词本"),
    };

    /// <summary>
    /// 设置 › 剪贴板（照 mac ClipboardTab）：快捷键 ›、Win+V、面板的样子（样式、位置、原地展开、列表里的图、链接预览）｜ 历史 ｜ 粘贴 ｜
    /// 隐私（自动清空是一个下拉）｜ 不记录这些应用 ｜ 高级…（面板大小、识字）。「暂停记录」只在托盘菜单里（D7）。
    /// 第一屏是第一组和「历史」，往下的分两批晚一拍建（Later，同 mac buildsLaterSections(batches: 2)）。
    /// </summary>
    private void BuildClipboard()
    {
        if (_subpage == SettingsIndex.Advanced)
        {
            BuildClipboardAdvanced();
            return;
        }

        AddHeader(PageHeader("clipboard"));
        AddFeatureToggle(Feature.Clipboard);
        // 用 Win+V 打开剪贴板（issue #66，Windows 独有，默认关）：怎么呼出面板，同 mac 这一类放在第一组「快捷键 ›」下面（原来在「粘贴」组第一行）。
        // 这台电脑自己的设置；存了以后 ShellRuntime 按热键签名重注册，钩子跟着起停。
        Anchor("clipboard.winV", AddToggle(T("用 Win+V 打开剪贴板"), T("按 Win+V 打开这里的剪贴板，不再弹系统自带的"),
            SettingsService.Current.ClipboardWinV,
            isOn =>
            {
                SettingsService.Current.ClipboardWinV = isOn;
                SettingsService.Save();
            }, T("以管理员身份运行的窗口里按 Win+V，打开的还是系统的。系统自带的剪贴板历史照样在后台记，用不着可以在 Windows 设置 › 系统 › 剪贴板 里关掉。")));
        AddClipboardLookRows();
        var service = ClipboardService.Instance;
        if (service is null)
        {
            _content.Children.Add(new TextBlock
            {
                Text = T("剪贴板数据库打不开，这一页暂时用不了。看看数据目录里的 kitty.sqlite3 是不是被占着。"),
                TextWrapping = TextWrapping.Wrap,
                Foreground = Theme.SecondaryText(),
            });
            return;
        }

        var settings = SettingsService.Current;

        // 历史：管数据的（保留多久、占多少），功能关着也能改（同 mac：这一组不跟着变灰）
        _content.Children.Add(Ungated(SettingsUi.Section(T("历史"))));
        // 两个上限：换到会删掉东西的那一档先问，取消回原值（第四轮体检 E4，mac ClipboardTab.limited）。
        var days = new[] { 1, 7, 30, 90, 365, 0 };
        // 档名同 mac：1 天 / 1 周 / 1 个月 / 3 个月 / 1 年 / 永久
        var dayTitles = new[] { T("1 天"), T("1 周"), T("1 个月"), T("3 个月"), T("1 年"), T("永久") };
        _content.Children.Add(Ungated(Anchor("clipboard.retention", SettingsUi.Card(T("保留普通历史"), string.Empty, LimitCombo(
            dayTitles,
            // 不在档位上的（导进来的、旧版本存的 14 天这种）显示成规整后的那一档（同 mac Prefs 迁移：往上取最近的一档，超过一年算永久）；
            // 启动时已经规整过（SettingsService.Load），这里兜一下
            Array.IndexOf(days, RetentionChoice.Normalize(settings.ClipboardRetentionDays)),
            T("保留普通历史"),
            index => ClipboardPrune(service,
                new RetentionLimits(days[index], (long)settings.ClipboardImageBudgetMB * 1_048_576),
                T("保留普通历史改成「{0}」？", dayTitles[index])),
            index =>
            {
                settings.ClipboardRetentionDays = days[index];
                SettingsService.Save();
                ReportCleanup(service.EnforceLimits());
            }), info: T("收藏和片段一直留着，不算在里面。")))));

        // 图片占用：256 MB / 512 MB / 1 GB / 2 GB / 5 GB / 不限（= PLAN-v9 C2；256 MB 同 mac 58c91673、issue #19，REVIEW R89）；
        // 存着别的值（旧的 128）照原值算，多显示一项，换了就没了。
        var budgets = new List<(int Value, string Title)> { (256, "256 MB"), (512, "512 MB"), (1024, "1 GB"), (2048, "2 GB"), (5120, "5 GB"), (0, T("不限")) };
        if (budgets.All(budget => budget.Value != settings.ClipboardImageBudgetMB))
        {
            budgets.Insert(0, (settings.ClipboardImageBudgetMB, $"{settings.ClipboardImageBudgetMB} MB"));
        }

        _content.Children.Add(Ungated(Anchor("clipboard.imageBudget", SettingsUi.Card(T("图片最多占用"), string.Empty, LimitCombo(
            budgets.Select(budget => budget.Title).ToArray(),
            budgets.FindIndex(budget => budget.Value == settings.ClipboardImageBudgetMB),
            T("图片最多占用"),
            index => ClipboardPrune(service,
                new RetentionLimits(settings.ClipboardRetentionDays, (long)budgets[index].Value * 1_048_576),
                T("图片最多占用改成「{0}」？", budgets[index].Title)),
            index =>
            {
                settings.ClipboardImageBudgetMB = budgets[index].Value;
                SettingsService.Save();
                ReportCleanup(service.EnforceLimits());
            }), info: T("只算普通历史里的图片，收藏的不算。")))));
        // 「普通 X · 留下的 Y」（mac imageUsage，体检 B2）：只有普通的算进「图片最多占用」，收藏和片段里的图分开写
        string ImageUsage()
        {
            var retained = service.Store.Items.Where(ClipboardStore.IsRetained).Sum(item => (long)item.ImageBytes);
            return T("普通 {0} · 留下的 {1}", ByteText(service.Store.OrdinaryImageBytes), ByteText(retained));
        }

        var usage = new TextBlock { Text = ImageUsage(), Foreground = Theme.SecondaryText(), VerticalAlignment = VerticalAlignment.Center };
        _content.Children.Add(Ungated(Anchor("clipboard.imageUsage", SettingsUi.Card(T("图片当前占用"), string.Empty, usage))));
        // 切走又切回来（这一页先放着，没重建）：现读一遍
        _page.Returns.Add(() => usage.Text = ImageUsage());
        Later(() => AddClipboardPasteAndPrivacy(service));
        Later(() =>
        {
            // 不记录这些应用里的复制
            AddAppList("clipboard.excludedApps", T("不记录这些应用里的复制"), T("密码管理器通常会自己标记「不要记录」，这里只是兜底。"),
                () => settings.ClipboardExcludedApps, "clipboard", T("没有排除的应用"), T("不记录"));
            AddAdvancedRow("clipboard");
        });
    }

    /// <summary>剪贴板页「粘贴」「隐私」两组（第一屏以下的第一批）。</summary>
    private void AddClipboardPasteAndPrivacy(ClipboardService service)
    {
        var settings = SettingsService.Current;
        // 粘贴
        _content.Children.Add(SettingsUi.Section(T("粘贴")));
        Anchor("clipboard.pasteOnClick", AddToggle(T("单击条目直接粘贴"), string.Empty,
            settings.ClipboardPasteOnClick,
            isOn =>
            {
                settings.ClipboardPasteOnClick = isOn;
                SettingsService.Save();
            }, T("想先看内容用 ↑↓；Ctrl 单击、Shift 单击照常多选。")));
        Anchor("clipboard.pastePlain", AddToggle(T("默认粘贴为纯文本"), T("Enter 粘贴纯文本，Shift+Enter 保留格式"),
            settings.ClipboardPastePlain,
            isOn =>
            {
                settings.ClipboardPastePlain = isOn;
                SettingsService.Save();
            }, T("文字的格式总是记下来。")));

        // 隐私：清空这几样功能关着也能用（同 mac，只有「不记录疑似密钥」跟着变灰）
        _content.Children.Add(Ungated(SettingsUi.Section(T("隐私"))));
        Anchor("clipboard.blockSensitive", AddToggle(T("不记录疑似密钥和银行卡号"), string.Empty,
            settings.ClipboardBlockSensitive,
            isOn =>
            {
                settings.ClipboardBlockSensitive = isOn;
                SettingsService.Save();
            }));
        // 自动清空（PLAN-v28 X7：退出时、锁屏时两个开关合成一个下拉，键不变、只写变了的那个）
        Ungated(Anchor("clipboard.autoClear", AddCombo(T("自动清空普通历史"), T("收藏和片段不清"), AutoClearChoice.Titles,
            AutoClearChoice.Index(settings.ClipboardClearOnQuit, settings.ClipboardClearOnLock),
            index =>
            {
                var (onQuit, onLock) = AutoClearChoice.Writes(settings.ClipboardClearOnQuit, settings.ClipboardClearOnLock, index);
                if (onQuit is { } quit)
                {
                    settings.ClipboardClearOnQuit = quit;
                }

                if (onLock is { } locked)
                {
                    settings.ClipboardClearOnLock = locked;
                }

                SettingsService.Save();
            })));
        // 隐私框里的一行，右边一颗危险色按钮（mac DangerButton 在「隐私」那一节里）
        var clear = new Button
        {
            Content = T("立即清空普通历史…"),
            Foreground = Theme.Critical(),
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        clear.Click += async (_, _) =>
        {
            var dialog = new ContentDialog
            {
                RequestedTheme = Theme.ElementTheme,
                Title = T("清空所有普通历史？"),
                Content = T("收藏和片段会保留"),
                PrimaryButtonText = T("清空"),
                CloseButtonText = T("取消"),
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = _content.XamlRoot,
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            {
                return;
            }

            var removed = service.Store.ClearOrdinary();
            // 同 mac：一条都没有时不说「已清空」（PLAN-v23 L6）
            if (removed > 0)
            {
                NoticeHost.ShowWith(T("已清空普通历史"), T("删了 {0} 条，收藏和片段留着", removed), NoticeTone.Success, Glyphs.Delete, null);
            }
            else
            {
                NoticeHost.ShowWith(T("没有可清空的普通历史"), string.Empty, NoticeTone.Normal, Glyphs.Delete, null);
            }

            BuildPage("clipboard");
        };
        _content.Children.Add(Ungated(Anchor("clipboard.clearNow", SettingsUi.Row(clear))));
    }

    /// <summary>
    /// 剪贴板页第一组里、「快捷键 ›」下面那几行（PLAN-v44，同 mac 44d44fe1，原来在「高级」里不好找）：
    /// 面板样式（PLAN-v39，缩略图）、面板位置（缩略图）、选中时原地展开预览、列表里直接显示图片、链接显示网页标题和图片。
    /// 选了卡片样式时只管列表的三行变灰（mac ClipboardTab .disabled(panelStyle == "cards")：位置、原地展开、列表里的图片；「高级…」里的面板大小同样）。
    /// </summary>
    private void AddClipboardLookRows()
    {
        var settings = SettingsService.Current;
        var listOnly = new List<Border>();
        // 面板样式（PLAN-v39，mac issue #88 PanelStyleRow）：列表 / 屏幕底部一排卡片；下次打开面板时生效，开着的那块收起（同 mac 换样式时收起）
        var styles = new[] { "list", "cards" };
        Anchor("clipboard.style", AddCard(Thumbnails.Row(T("面板样式"), Thumbnails.NoCaption,
            T("卡片样式固定在屏幕底部、横跨整块屏幕，「面板位置」「面板大小」只管列表。"),
            new[] { T("列表"), T("卡片") }, index => Thumbnails.PanelStyle(styles[index]),
            Math.Max(0, Array.IndexOf(styles, settings.ClipboardStyle)),
            index =>
            {
                settings.ClipboardStyle = styles[index];
                SettingsService.Save();
                OverlayHost.HideKind(OverlayKind.Clipboard);
                // 只管列表的几行原地变灰 / 变回来（不整页重建：重建时整页的开关都闪一下，2026-10-29 用户反馈）
                foreach (var card in listOnly)
                {
                    SetCardEnabled(card, styles[index] != "cards");
                }
            })));
        listOnly.Add(Anchor("clipboard.panelPosition", AddPanelPositionRow(T("面板位置"), settings.ClipboardPanelPosition, value => settings.ClipboardPanelPosition = value)));
        // PLAN-v48（mac 3c77e725）：搜索框右边那一排范围标签，在 SettingsWindow.ClipTabs.cs
        listOnly.Add(AddClipboardListTabsRow());
        // PLAN-v29 C5（mac 89a2c699）：「显示透镜」改名，副标题删了（标题已经说清）
        // 下面两行 PLAN-v73 起是缩略图（mac d6f136a3）：图说清了，没有说明也没有 ⓘ
        listOnly.Add(Anchor("clipboard.lens", AddCard(Thumbnails.Row(T("选中时原地展开预览"), Thumbnails.NoCaption, null,
            new[] { T("原地展开"), T("只高亮") }, index => Thumbnails.ClipboardLens(expands: index == 0), settings.ClipboardShowLens ? 0 : 1,
            index =>
            {
                settings.ClipboardShowLens = index == 0;
                SettingsService.Save();
            }))));
        listOnly.Add(Anchor("clipboard.imageRows", AddCard(Thumbnails.Row(T("列表里直接显示图片"), Thumbnails.NoCaption, null,
            new[] { T("显示图片"), T("只有图标") }, index => Thumbnails.ClipboardImageRows(shows: index == 0), settings.ClipboardImageRows ? 0 : 1,
            index =>
            {
                settings.ClipboardImageRows = index == 0;
                SettingsService.Save();
            }))));
        // 「链接显示网页标题和图片」卡片样式里也管用，不变灰（同 mac）
        Anchor("clipboard.linkPreview", AddToggle(T("链接显示网页标题和图片"), T("选中链接时联网读取"),
            settings.LinkPreviews,
            isOn =>
            {
                settings.LinkPreviews = isOn;
                SettingsService.Save();
                if (!isOn)
                {
                    LinkPreviewService.Clear();
                }
            }, T("本机、内网和带登录令牌的网址不读。")));
        if (settings.ClipboardStyle == "cards")
        {
            foreach (var card in listOnly)
            {
                SetCardEnabled(card, false);
            }
        }
    }

    /// <summary>占用多少（「图片当前占用」那一行，mac .byteCount(style: .file)）：KB / MB / GB，按资源管理器的 1024 进位。</summary>
    private static string ByteText(long bytes) => bytes switch
    {
        < 1_048_576 => $"{Math.Ceiling(bytes / 1024.0):F0} KB",
        < 1_073_741_824 => $"{bytes / 1_048_576.0:F1} MB",
        _ => $"{bytes / 1_073_741_824.0:F2} GB",
    };

    /// <summary>
    /// 设置 › 剪贴板 › 高级：面板大小、识字（面板位置、透镜、图片行、链接预览 PLAN-v44 挪到页上第一组）。
    /// 卡片样式横跨屏幕、高度固定，面板大小不看这里，变灰（PLAN-v39，mac 9bc677a5）。
    /// </summary>
    private void BuildClipboardAdvanced()
    {
        AddAdvancedHeader("clipboard");
        var settings = SettingsService.Current;
        // 两组「面板」「内容」（mac ClipboardTab 的「高级…」）
        _content.Children.Add(SettingsUi.Section(T("面板")));
        var sizeCard = Anchor("clipboard.panelSize", AddPanelSizeCard(
            () => settings.ClipboardPanelWidth is not null || settings.ClipboardPanelRows is not null,
            () =>
            {
                settings.ClipboardPanelWidth = null;
                settings.ClipboardPanelRows = null;
            }));
        if (settings.ClipboardStyle == "cards")
        {
            SetCardEnabled(sizeCard, false);
        }

        _content.Children.Add(SettingsUi.Section(T("内容")));
        Anchor("clipboard.ocr", AddToggle(T("识别图片中的文字，用于搜索"), string.Empty,
            settings.ClipboardImageOcr,
            isOn =>
            {
                settings.ClipboardImageOcr = isOn;
                SettingsService.Save();
                if (isOn)
                {
                    OcrQueue.Kick();
                }
            }, T("图片进历史后在这台电脑上识别里面的文字，搜索时也搜它；不上传。")));
    }

    /// <summary>
    /// 一张程序名单（剪贴板「不记录」、片段「不展开」PLAN-v30 §1、平滑滚动的停用名单 PLAN-v31、保持唤醒「这些 App 开着时」共用）：照 mac 的名单
    /// （List(selection:)）——组标题右边「+ −」（PLAN-v53，原来在列表下面），「+」从正在运行的程序里选、或浏览一个 exe；下面连成一个框的列表，
    /// 一行图标 + 名字，没有先后、不能拖；点一行（或键盘落上去）那一行铺上选中底，「−」或 Delete 移除。
    /// 存的还是 exe 名（同步、导出的格式不动）；图标和显示名从正在运行的同名程序里取，没在运行的写 exe 名（悬停看 exe 名）。
    /// id 是登记表的那一项（锚点挂在组标题上），改完重建 page 那一页。read 现读设置里那张名单：同步会整份换掉它，加、删的那一下
    /// 再读一遍，不去改建页面时的那份（改了也存不下来）。commit 是「浏览 exe…」那个框的按钮字（mac chooseApps(prompt:)）。
    /// </summary>
    private void AddAppList(string id, string title, string? info, Func<List<string>> read, string page, string empty, string commit)
    {
        var running = RunningApps();
        var listName = T("程序名单");
        var apps = read();
        _page.ListReplaced = () => !ReferenceEquals(read(), apps);
        var has = apps.ToHashSet(StringComparer.OrdinalIgnoreCase);
        _content.Children.Add(Anchor(id, (FrameworkElement)SettingsUi.Section(title, null, info,
            ListEditBar(listName, AddAppButton(running, has, Add, commit), T("移除所选的程序")))));
        var rows = new List<Border>();
        foreach (var app in apps)
        {
            var (row, _) = AppListRow(app, running);
            // 「−」和 Delete 走这一项（ListEditBar / ListKey 认「删除」）
            SettingsUi.RememberAction(row, T("删除"), true, () =>
            {
                read().RemoveAll(value => string.Equals(value, app, StringComparison.OrdinalIgnoreCase));
                SettingsService.Save();
                BuildPage(page);
            });
            rows.Add(row);
        }

        // 空着时框里一行次要字（mac 列表里的那一行）
        _content.Children.Add(rows.Count == 0
            ? (UIElement)SettingsUi.Row(new TextBlock { Text = empty, Foreground = Theme.SecondaryText() }, vertical: 8)
            : ReorderableList(rows, listName, null));

        void Add(string exe)
        {
            var name = Path.GetFileName(exe);
            var current = read();
            if (name.Length == 0 || current.Any(value => string.Equals(value, name, StringComparison.OrdinalIgnoreCase)))
            {
                return;
            }

            current.Add(name);
            SettingsService.Save();
            BuildPage(page);
        }
    }

    /// <summary>
    /// 名单里一个程序的一行（mac AppListRow，行高 36）：16 的图标 + 名字（trailing 放在右边：停用快捷键那一行的「停哪些」）；悬停看 exe 名。
    /// 行里垫一块藏着的选中底（四边各缩 4、圆角 5，mac List 选中的样子），PickListRow 点到哪一行就露哪一行的。
    /// </summary>
    private (Border Row, string Title) AppListRow(string exe, List<(string Path, string Name)> running, FrameworkElement? trailing = null)
    {
        var path = running.FirstOrDefault(item => string.Equals(Path.GetFileName(item.Path), exe, StringComparison.OrdinalIgnoreCase)).Path;
        var line = new Grid { ColumnSpacing = 8 };
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var icon = new Border { Width = 16, Height = 16, VerticalAlignment = VerticalAlignment.Center, Child = new FontIcon { Glyph = Glyphs.File, FontSize = 14, Foreground = Theme.SecondaryText() } };
        if (path is not null)
        {
            _ = LoadAppIconAsync(icon, path);
        }

        line.Children.Add(icon);
        var title = path is null ? Path.GetFileNameWithoutExtension(exe) : AppDisplayName(path);
        var name = new TextBlock { Text = title, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxLines = 1 };
        Grid.SetColumn(name, 1);
        line.Children.Add(name);
        if (trailing is not null)
        {
            trailing.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(trailing, 2);
            line.Children.Add(trailing);
        }

        var row = SettingsUi.Row(line);
        AddPickedMark(row);
        ToolTipService.SetToolTip(row, exe);
        AutomationProperties.SetName(row, T("{0}，{1}", title, exe));
        return (row, title);
    }

    /// <summary>名单标题右边「+」的菜单：正在运行的程序（已经在名单里的灰着，同 mac）+「浏览 exe…」（能多选，按钮上写 commit）。</summary>
    private Button AddAppButton(List<(string Path, string Name)> running, IReadOnlySet<string> has, Action<string> add, string commit)
    {
        var button = new Button();
        AutomationProperties.SetName(button, T("添加程序"));
        ToolTipService.SetToolTip(button, T("添加程序"));
        var menu = new MenuFlyout { Placement = Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.BottomEdgeAlignedRight };
        var runningMenu = new MenuFlyoutSubItem { Text = T("正在运行的程序") };
        foreach (var (path, name) in running.Take(40))
        {
            var item = new MenuFlyoutItem { Text = name, IsEnabled = !has.Contains(Path.GetFileName(path)) };
            item.Click += (_, _) => add(path);
            runningMenu.Items.Add(item);
        }

        if (runningMenu.Items.Count == 0)
        {
            runningMenu.Items.Add(new MenuFlyoutItem { Text = T("（没有找到）"), IsEnabled = false });
        }

        menu.Items.Add(runningMenu);
        var browse = new MenuFlyoutItem { Text = T("浏览 exe…") };
        browse.Click += async (_, _) =>
        {
            var picker = new FileOpenPicker(AppWindow.Id) { CommitButtonText = commit };
            picker.FileTypeFilter.Add(".exe");
            var picked = await picker.PickMultipleFilesAsync();
            if (picked is null)
            {
                return;
            }

            foreach (var file in picked)
            {
                if (!string.IsNullOrEmpty(file.Path))
                {
                    add(file.Path);
                }
            }
        };
        menu.Items.Add(browse);
        button.Flyout = menu;
        return button;
    }

    /// <summary>正在运行、有窗口的程序（去重，按显示名排）：给名单的「+」用。</summary>
    private static List<(string Path, string Name)> RunningApps()
    {
        var apps = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var process in System.Diagnostics.Process.GetProcesses())
        {
            try
            {
                if (process.MainWindowHandle == IntPtr.Zero || process.Id == Environment.ProcessId)
                {
                    continue;
                }

                var path = process.MainModule?.FileName;
                if (!string.IsNullOrEmpty(path) && !apps.ContainsKey(path))
                {
                    apps[path] = AppDisplayName(path);
                }
            }
            catch (Exception)
            {
                // 别的用户 / 提权进程读不到模块路径：跳过。
            }
            finally
            {
                process.Dispose();
            }
        }

        return apps.Select(pair => (pair.Key, pair.Value)).OrderBy(app => app.Value, StringComparer.CurrentCulture).ToList();
    }

    private static string AppDisplayName(string path)
    {
        try
        {
            var description = System.Diagnostics.FileVersionInfo.GetVersionInfo(path).FileDescription;
            return string.IsNullOrWhiteSpace(description) ? Path.GetFileNameWithoutExtension(path) : description.Trim();
        }
        catch (Exception)
        {
            return Path.GetFileNameWithoutExtension(path);
        }
    }

    private static async Task LoadAppIconAsync(Border host, string path)
    {
        var size = host.Width;
        var png = await Task.Run(() => ShellIcons.LoadPng(path, 1.5, size));
        if (png is not null)
        {
            host.Child = null;
            host.Background = new ImageBrush { ImageSource = IconSource(png), Stretch = Stretch.Uniform };
        }
    }

    /// <summary>
    /// 设置 › 启动器 › 网页搜索与快捷链接（PLAN-v18 L4，mac WebSearchPage 8bbc2f8d）：以前铺在启动器页上，收成一行、点进来编辑。
    /// 每条一个兜底开关、能新建和编辑、拖动排序，有问题的橙字写出来；下面是「有本地结果时也显示兜底搜索」。
    /// 整页就是一张列表：「+」在页头右边（PLAN-v53），点一行推进详情，没有「−」（删除在详情页底部、右键、Delete）。
    /// </summary>
    private void BuildWebSearchPage()
    {
        // 详情页（PLAN-v23 E1）：那一条还在就推进它，不在了回列表
        if (_detail is { Page: "launcher-web" } open)
        {
            var current = SettingsService.Current.LauncherSearchEngines ?? WebSearch.Defaults();
            if (current.FirstOrDefault(item => item.Id == open.Id) is { } shown)
            {
                BuildEngineDetail(shown);
                return;
            }

            _detail = null;
        }

        var settings = SettingsService.Current;
        var engines = (settings.LauncherSearchEngines ?? WebSearch.Defaults()).Select(Copy).ToList();
        _shownEngines = settings.LauncherSearchEngines;

        void Save()
        {
            // 页面开着时同步换了列表（第四轮体检 E19）：别拿建页时那份把别的电脑刚改的盖掉，换成新的再让用户改。
            if (!ReferenceEquals(settings.LauncherSearchEngines, _shownEngines))
            {
                NoticeHost.Show(T("网页搜索刚从别的电脑同步过来"), T("这一页换成了最新的，再改一次"), NoticeTone.Warning);
                BuildPage("launcher");
                return;
            }

            settings.LauncherSearchEngines = engines;
            _shownEngines = engines;
            SettingsService.Save();
        }

        // 增删、挪位置、改名要重画这一节；只拨兜底开关的不重画（Save），免得整页的开关都闪一下。
        void Persist()
        {
            Save();
            BuildPage("launcher");
        }

        var add = new Button();
        AutomationProperties.SetName(add, T("添加搜索或快捷链接"));
        ToolTipService.SetToolTip(add, T("添加搜索或快捷链接"));
        var addMenu = new MenuFlyout { Placement = Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.BottomEdgeAlignedRight };
        foreach (var preset in WebSearch.Presets.Where(preset => engines.All(engine => engine.Id != preset.Id)))
        {
            var item = new MenuFlyoutItem { Text = T("{0}（{1}）", WebSearch.Title(preset), preset.Keyword) };
            item.Click += (_, _) =>
            {
                engines.Add(Copy(preset));
                Persist();
            };
            addMenu.Items.Add(item);
        }

        if (addMenu.Items.Count > 0)
        {
            addMenu.Items.Add(new MenuFlyoutSeparator());
        }

        // 页头那一句是现状（mac WebSearchPage：摘要，空着时「还没有」）；「+」空着时也在（mac 拍板 5），启动器关着时停用
        add.Flyout = addMenu;
        add.IsEnabled = Features.IsOn(Feature.Launcher);
        AddSubpageHeader("launcher", "web", engines.Count == 0 ? T("还没有") : WebSearch.Summary(engines),
            trailing: ListEditBar(T("网页搜索与快捷链接（拖动排序）"), add));

        var custom = new MenuFlyoutItem { Text = T("自定义搜索或快捷链接…") };
        custom.Click += (_, _) =>
        {
            // 新建 = 先加进列表、再推进它的详情（同 mac）
            var engine = new KittyTools.Core.SearchEngine
            {
                Id = "custom-" + Guid.NewGuid().ToString("N")[..8],
                Name = string.Empty,
                Keyword = string.Empty,
                UrlTemplate = "https://",
                Fallback = false,
            };
            engines.Add(engine);
            _detail = ("launcher-web", engine.Id);
            Persist();
        };
        addMenu.Items.Add(custom);

        // 「有本地结果时也显示兜底搜索」和列表在同一个框里（mac WebSearchPage 同一个 Section；复查启动器 7、L506）
        var fallbackRow = SettingsUi.Card(T("有本地结果时也显示兜底搜索"), string.Empty, SettingsUi.Toggle(settings.LauncherFallbackAlways, isOn =>
        {
            settings.LauncherFallbackAlways = isOn;
            SettingsService.Save();
        }, T("有本地结果时也显示兜底搜索")), info: T("没有本地结果时，列表里开着兜底的搜索接着用你打的字搜；打开这一项，有本地结果时它们也列在最后。"));
        if (engines.Count == 0)
        {
            // 整个列表空着：探头猫 + 正中一颗「添加…」（设置焕新 A6，mac WebSearchPage 的 EmptyIllustration）
            var first = SettingsUi.TintButton(T("添加…"));
            first.Flyout = addMenu;
            // 这一页上面没有组标题：给猫冒出框沿的那一截让出地方
            _content.Children.Add(new Border { Height = 28 });
            _content.Children.Add(SettingsUi.EmptyList(T("还没有网页搜索"), T("加一个网址，在启动器里输关键词就能直接搜"), fallbackRow, [first]));
        }
        else
        {
            var engineRows = engines.Select((_, index) => EngineRow(engines, index, Persist, Save)).ToList();
            var list = ReorderableList(engineRows, T("网页搜索与快捷链接（拖动排序）"), order =>
            {
                var reordered = order.Select(index => engines[index]).ToList();
                engines.Clear();
                engines.AddRange(reordered);
                Persist();
            });
            _content.Children.Add(ListInBox(list, engineRows, fallbackRow));
        }

        // 右键能上移、下移、删除那句在每一行的读屏提示里（EngineRow），页脚照 mac 原句（复查 L942）
        _content.Children.Add(SettingsUi.Footnote(
            T("网址里有 {query} 的是搜索（「关键词 空格 内容」直达，开关 = 没有本地结果时兜底），没有的是快捷链接。拖动调整顺序，搜索的关键词重复时用靠前的；点一行编辑。")));
    }

    /// <summary>
    /// 有序列表和跟在它下面的几行放进同一个分组框（mac 分组表单里一个 Section：List、Toggle 各是一行，行间细线）：
    /// 列表的行去掉自己的外框（框由这里画），部件之间隔一条发丝线。
    /// </summary>
    private static Border ListInBox(ListView list, IReadOnlyList<Border> rows, params Border[] after)
    {
        foreach (var row in rows)
        {
            // 框线由外面画；第一行的上圆角留着（底色别盖住框的圆角），下面不圆
            row.BorderThickness = new Thickness(0);
            row.CornerRadius = new CornerRadius(row.CornerRadius.TopLeft, row.CornerRadius.TopRight, 0, 0);
        }

        var hairline = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0));
        var column = new StackPanel();
        column.Children.Add(list);
        foreach (var row in after)
        {
            row.BorderThickness = new Thickness(0);
            row.CornerRadius = new CornerRadius(0);
            row.Background = null;
            column.Children.Add(new Border { Height = 1, Margin = new Thickness(12, 0, 12, 0), Background = hairline });
            column.Children.Add(row);
        }

        return new Border
        {
            Background = SettingsUi.BoxBackground(),
            BorderBrush = hairline,
            BorderThickness = new Thickness(1),
            CornerRadius = Theme.Corner("Kitty.Corner.Card"),
            Child = column,
        };
    }

    /// <summary>
    /// 设置 › 启动器（PLAN-v28 §1.6，照 mac LauncherTab）：快捷键 ›、面板位置 ｜ 空搜索框里列出常用 ｜ 浏览器书签与历史 ｜ 文件搜索 ｜
    /// 应用 ›、网页搜索与快捷链接 ›、脚本命令 ›、命令和别名 › ｜ 按键 ｜ 高级…（英文输入法、面板大小、清空使用记录）。
    /// </summary>
    private void BuildLauncher()
    {
        // 点进去的子页（PLAN-v18 L2 L4、PLAN-v28）
        switch (_subpage)
        {
            case "commands":
                BuildLauncherCommands();
                return;
            case "web":
                BuildWebSearchPage();
                return;
            case "apps":
                BuildLauncherApps();
                return;
            case "scripts":
                BuildLauncherScripts();
                return;
            case "script-guide":
                BuildScriptGuide();
                return;
            case FileScopeSub:
                BuildFileScope();
                return;
            case SettingsIndex.Advanced:
                BuildLauncherAdvanced();
                return;
        }

        AddHeader(PageHeader("launcher"));
        AddFeatureToggle(Feature.Launcher);
        var settings = SettingsService.Current;
        // 面板位置（PLAN-v44，同 mac 777a276e：挪出「高级」，放在第一组）
        Anchor("launcher.panelPosition", AddPanelPositionRow(T("面板位置"), settings.LauncherPanelPosition, value => settings.LauncherPanelPosition = value));

        // 空搜索框里列出常用（PLAN-v16 L1，mac adc47977）：挪到启用下面
        _content.Children.Add(SettingsUi.Section(T("搜索")));  // mac LauncherTab 这一组有组标题
        Anchor("launcher.frequent", AddToggle(T("空搜索框里列出常用"), string.Empty,
            settings.LauncherShowsFrequent, isOn =>
            {
                settings.LauncherShowsFrequent = isOn;
                SettingsService.Save();
            }, T("启动器按用过的次数和时间排序，空搜索框里先列收藏（Ctrl+D 加入），再列「常用」。在「常用」里选中一项按 Ctrl+Delete 可以单独移除，Ctrl+Z 撤销。关掉后排序照样按用过的学。")));

        // 浏览器书签与历史
        _content.Children.Add(Anchor("launcher.browsers", (FrameworkElement)SettingsUi.Section(T("浏览器书签与历史"), null, T("只列这台电脑上装了的浏览器。"))));
        var installed = Browsers.Installed();
        if (installed.Count == 0)
        {
            _content.Children.Add(SettingsUi.Card(T("没有找到浏览器"), T("装了 Edge、Chrome、Firefox 这些之后会列在这里")));
        }

        foreach (var browser in installed)
        {
            AddBrowserRows(settings, browser);
        }

        // 后台读浏览器数据，读完原地改各行的条数（不重建整页：以前读完整页重画，开关全闪一下、滚动跳回顶部）。
        _ = RefreshBrowsersAsync(settings);

        // 文件搜索（PLAN-v25：索引的状态写在第一行的说明里；装了 Everything 并且它在运行时用它）
        _content.Children.Add(SettingsUi.Section(T("文件搜索"), null,
            T("「open 文件名」搜文件并打开，「find 文件名」在资源管理器中显示，空格开头同 open；没有匹配的结果时，最后也有一行「在文件里搜」。搜的是 Windows 搜索建了索引的所有位置（不含系统文件夹和 node_modules 这类），点「建了索引的位置」可以选「增强」或加位置；外接盘、网络盘和别的文件夹在「搜索范围」里另加；搜索服务没开时只找桌面、文档这几个文件夹。装了 Everything 并且它在运行时改用它搜：所有本地硬盘、更快。文件名要用汉字搜，拼音搜不到。")));
        var indexCard = SettingsUi.Card(
            T("建了索引的位置"), T("正在读取 Windows 搜索的状态…"), null,
            () => LauncherOpeners.Start("ms-settings:cortana-windowssearch"));
        _content.Children.Add(Anchor("launcher.fileSearch", indexCard));
        var everythingCard = Anchor("launcher.everything", AddToggle(T("装了 Everything 并且它在运行时用它搜"), T("正在查找 Everything…"),
            settings.LauncherUseEverything,
            isOn =>
            {
                settings.LauncherUseEverything = isOn;
                SettingsService.Save();
            }));
        AddFileScopeRow();
        _ = FillFileSearchStatusAsync(indexCard, everythingCard);

        // 应用、网页搜索与快捷链接、脚本命令、命令和别名：四行推进连在一组（PLAN-v28 §1.6）
        _content.Children.Add(new Border { Height = 8 });
        // 别名数写在小字里、行尾不再重复（复查启动器 5）
        Anchor("launcher.apps", AddSubpageRow(SettingsIndex.SubpageTitle("launcher", "apps"), AppsSummary(settings), () => OpenLauncherSubpage("apps")));
        Anchor("launcher.webSearch", AddSubpageRow(T("网页搜索与快捷链接"), WebSearch.Summary(settings.LauncherSearchEngines ?? WebSearch.Defaults()),
            () => OpenLauncherSubpage("web")));
        AddScriptsRow();
        AddCommandsRow();

        _content.Children.Add(new Border { Height = 8 });
        Anchor("launcher.keys", AddShortcutsRow("launcher", T("启动器里的按键"), T("Enter 打开，Ctrl+K 看全部操作"),
            T("能搜应用、Windows 设置、文件、书签、网址、路径、算式（也能换算单位和进制）和系统命令（lock、quit、kill 这些）。")));
        AddAdvancedRow("launcher");
    }

    /// <summary>设置 › 启动器 › 高级：呼出时切到英文输入法、面板大小、清空使用记录（管数据，功能关着也能清）。面板位置 PLAN-v44 挪到页上第一组。</summary>
    private void BuildLauncherAdvanced()
    {
        AddAdvancedHeader("launcher");
        var settings = SettingsService.Current;
        Anchor("launcher.romanInput", AddToggle(T("呼出时切到英文输入法"), T("只在搜索框里，离开后恢复"),
            settings.LauncherRomanInput,
            isOn =>
            {
                settings.LauncherRomanInput = isOn;
                SettingsService.Save();
            }, T("要搜中文时先关掉。")));
        Anchor("launcher.panelSize", AddPanelSizeCard(
            () => settings.LauncherPanelWidth is not null || settings.LauncherPanelRows is not null,
            () =>
            {
                settings.LauncherPanelWidth = null;
                settings.LauncherPanelRows = null;
            }));
        var clear = new Button { Content = T("清空使用记录…"), Foreground = Theme.Critical() };
        clear.Click += async (_, _) =>
        {
            var dialog = new ContentDialog
            {
                RequestedTheme = Theme.ElementTheme,
                Title = T("清空启动器的使用记录？"),
                Content = T("「常用」和按使用习惯的排序会从头开始学，收藏不动。"),
                PrimaryButtonText = T("清空"),
                CloseButtonText = T("取消"),
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = _content.XamlRoot,
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            {
                return;
            }

            LauncherUsageStore.Instance?.Clear();
            NoticeHost.ShowWith(T("已清空"), T("「常用」从头开始学"), NoticeTone.Success, Glyphs.History, null);
        };
        // 「使用记录」单独一组：危险色的「清空使用记录…」、行尾 ⓘ + 页脚（mac LauncherTab advanced，复查启动器 8、L917）；管数据，功能关着也能清
        _content.Children.Add(Ungated(SettingsUi.Section(T("使用记录"))));
        _content.Children.Add(Ungated(Anchor("launcher.clearUsage", SettingsUi.ActionRow(clear, T("清掉的是每样东西用过几次、什么时候用的；收藏和别名不动。")))));
        _content.Children.Add(Ungated(SettingsUi.Footnote(T("「常用」和按使用习惯的排序会从头开始学，收藏不动。"))));
    }

    /// <summary>
    /// 能拖动排序的一列卡（mac 有序列表的 .onMove，N12：翻译服务、网页搜索）：有几行就多高、跟着页面滚，不在列表里滚；
    /// 拖完按新顺序回调（旧的下标，按新的先后排）。右键菜单里的上移 / 下移照旧。
    /// 容器自己建成 ListViewItem（不用 Style：少一处 AOT 下的类型名转换），去掉内边距、两张卡之间空 8 同页面别的卡。
    /// </summary>
    /// <summary>
    /// 有序列表（翻译服务、网页搜索、状态、提醒；mac orderedList）：拖动排序；键盘（PLAN-v23 L1）Enter 打开、Delete 删（自己加的先确认，
    /// 同右键菜单）、Alt + ↑ / ↓ 上移下移，挪完 / 删完焦点留在列表里那个位置上。
    /// moved 是 null：没有先后的名单（mac 不记录 / 不展开 / 停用快捷键的程序：List(selection:) 不排序），不能拖。
    /// </summary>
    private ListView ReorderableList(IReadOnlyList<Border> rows, string name, Action<IReadOnlyList<int>>? moved)
    {
        var list = new ListView
        {
            SelectionMode = ListViewSelectionMode.None,
            CanDragItems = moved is not null,
            CanReorderItems = moved is not null,
            AllowDrop = moved is not null,
            Padding = new Thickness(0),
            // 换页时整张列表当场在那儿；只留拖动排序时别的行让位
            ItemContainerTransitions = new() { new Microsoft.UI.Xaml.Media.Animation.ReorderThemeTransition() },
        };
        ScrollViewer.SetVerticalScrollMode(list, ScrollMode.Disabled);
        ScrollViewer.SetVerticalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
        // 行是自己画的卡（框、行间线）：ListViewItem 指上去、按下去、选中时系统那层底色清掉（轻量样式的键，PLAN-v44 复查 B8，Windows 上核对）；
        // 键盘焦点框照旧是系统的
        var clear = new SolidColorBrush(Colors.Transparent);
        foreach (var key in new[]
                 {
                     "ListViewItemBackgroundPointerOver", "ListViewItemBackgroundPressed", "ListViewItemBackgroundSelected",
                     "ListViewItemBackgroundSelectedPointerOver", "ListViewItemBackgroundSelectedPressed",
                 })
        {
            list.Resources[key] = clear;
        }

        // 行按圆角裁出来的四个小缺口（行和行交界处框的左右两边断一下）：模板读的是这个键，不读 ListViewItem 自己的 CornerRadius
        list.Resources["ListViewItemCornerRadius"] = new CornerRadius(0);
        AutomationProperties.SetName(list, name);
        var focus = _listFocus is { } wanted && wanted.Name == name ? Math.Clamp(wanted.Index, 0, Math.Max(0, rows.Count - 1)) : -1;
        if (focus >= 0)
        {
            _listFocus = null;
        }

        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index];
            var position = index;
            // 行连成一个框（PLAN-v44，mac 分组表单里的 List）：行和行之间不空，JoinRows 画框和行间细线
            var item = new ListViewItem
            {
                Content = row,
                Tag = index,
                Padding = new Thickness(0),
                MinHeight = 0,
                CornerRadius = new CornerRadius(0),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };
            // 「−」删的是最后选到的那一行（键盘焦点落在它上面、或者右键点过它）
            item.GotFocus += (_, _) => PickListRow(name, row);
            item.RightTapped += (_, _) => PickListRow(name, row);
            // 读屏落在这一项上时读卡的名字（卡自己的名字 + 说明）
            AutomationProperties.SetName(item, AutomationProperties.GetName(row));
            item.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler((_, e) =>
            {
                if (ReferenceEquals(e.OriginalSource, item) && _recordingAction is null &&
                    ListKey(e.Key, IsDown(VirtualKey.Menu), row, name, position))
                {
                    e.Handled = true;
                }
            }), handledEventsToo: true);
            if (index == focus)
            {
                void Focus(object sender, RoutedEventArgs args)
                {
                    item.Loaded -= Focus;
                    item.Focus(FocusState.Keyboard);
                }

                item.Loaded += Focus;
            }

            list.Items.Add(item);
        }


        SettingsUi.JoinRows(rows);
        list.DragItemsCompleted += (_, _) =>
        {
            var order = list.Items.OfType<ListViewItem>().Select(item => item.Tag is int index ? index : -1).ToList();
            if (moved is not null && order.All(index => index >= 0) && !order.SequenceEqual(Enumerable.Range(0, order.Count)))
            {
                moved(order);
            }
        };
        return list;
    }

    /// <summary>每张列表最后选到的那一行（「−」删它）和它的「−」按钮（跟着这一页走）。</summary>
    private Dictionary<string, Border> _listPicked => _page.ListPicked;

    private Dictionary<string, Button> _listRemove => _page.ListRemove;

    private void PickListRow(string name, Border row)
    {
        // 程序名单的行带一块选中底（AppListRow）：点了 / 键盘落上去的那一行铺上，原来那一行撤掉（mac List 的选中）；别的列表没有这块，不变
        if (_listPicked.TryGetValue(name, out var old))
        {
            ShowPicked(old, false);
        }

        _listPicked[name] = row;
        ShowPicked(row, true);
        if (_listRemove.TryGetValue(name, out var minus))
        {
            minus.IsEnabled = true;
        }
    }

    private const string PickedMarkName = "KittyListPicked";

    /// <summary>名单的一行垫一块藏着的选中底（四边各缩 4、圆角 5，mac List 选中的样子）：「−」删的是哪一行看得见。</summary>
    private static void AddPickedMark(Border row)
    {
        if (row.Child is Grid grid)
        {
            grid.Children.Insert(0, new Border
            {
                Name = PickedMarkName,
                // 列表的行左右 12、上下 4（JoinRows）
                Margin = new Thickness(-8, 0, -8, 0),
                CornerRadius = new CornerRadius(5),
                Background = Theme.Brush("Kitty.Accent", Theme.AccentColor),
                Opacity = 0.2,
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed,
            });
        }
    }

    private static void ShowPicked(Border row, bool picked)
    {
        if (row.Child is Grid grid && grid.Children.OfType<Border>().FirstOrDefault(child => child.Name == PickedMarkName) is { } mark)
        {
            mark.Visibility = picked ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    /// <summary>
    /// 列表的「+ −」（mac ListEditBar，PLAN-v53）：放进组标题右边（SettingsUi.Section 的 trailing），整页就是一张列表的放进页头行尾。每格 24 × 20、
    /// 中间一道 14 高的竖线、没有底（mac .borderless：指上去不变）。「+」是这张列表的添加按钮 / 菜单；「−」删最后选到的那一行，没选过时灰着。
    /// removeTitle 不给 = 没有「−」：点一行就推进详情页的列表（提醒、翻译服务、网页搜索、状态）鼠标点不出选中，「−」会一直灰着——删除在详情页底部、
    /// 右键、键盘落到那一行按 Delete。list 是 ReorderableList 的名字。
    /// </summary>
    private FrameworkElement ListEditBar(string list, Button add, string? removeTitle = null)
    {
        _listPicked.Remove(list);
        _listRemove.Remove(list);
        var bar = new StackPanel { Orientation = Orientation.Horizontal };
        Cell(add, Glyphs.Add);
        bar.Children.Add(add);
        if (removeTitle is null)
        {
            return bar;
        }

        var minus = new Button { IsEnabled = false };
        Cell(minus, Glyphs.Remove);
        AutomationProperties.SetName(minus, removeTitle);
        ToolTipService.SetToolTip(minus, removeTitle);
        minus.Click += (_, _) =>
        {
            if (_listPicked.TryGetValue(list, out var row))
            {
                SettingsUi.RunAction(row, T("删除"));
            }
        };
        _listRemove[list] = minus;
        bar.Children.Add(new Border { Width = 1, Height = 14, VerticalAlignment = VerticalAlignment.Center,
            Background = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0)) });
        bar.Children.Add(minus);
        return bar;

        static void Cell(Button button, string glyph)
        {
            button.Content = new FontIcon { Glyph = glyph, FontSize = 12 };
            button.Width = 24;
            button.Height = 20;
            button.MinWidth = 0;
            button.MinHeight = 0;
            button.Padding = new Thickness(0);
            button.BorderThickness = new Thickness(0);
            button.CornerRadius = new CornerRadius(4);
            button.VerticalAlignment = VerticalAlignment.Center;
            SettingsUi.Plain(button);
        }
    }

    /// <summary>键盘挪 / 删了一行：重建出来的同名列表把焦点放到这个位置（PLAN-v23 L1）。</summary>
    private (string Name, int Index)? _listFocus;

    /// <summary>有序列表里的一行按了键：Enter 打开、Delete 删、Alt + ↑ / ↓ 挪；动了的话记下重建后焦点放哪（SettingsProbe 也从这里走）。</summary>
    private bool ListKey(VirtualKey key, bool alt, Border row, string name, int position)
    {
        bool Remember(int index)
        {
            _listFocus = (name, index);
            return true;
        }

        return key switch
        {
            VirtualKey.Enter when !alt => SettingsUi.Open(row),
            VirtualKey.Delete when !alt => Remember(position) && SettingsUi.RunAction(row, T("删除")),
            VirtualKey.Up when alt => Remember(position - 1) && SettingsUi.RunAction(row, T("上移")),
            VirtualKey.Down when alt => Remember(position + 1) && SettingsUi.RunAction(row, T("下移")),
            _ => false,
        };
    }

    /// <summary>这一页浏览器各行「读到几条」的原地刷新（BuildPage 换页时清空）。</summary>
    private List<Action> _browserRefreshers => _page.BrowserRefreshers;

    private static KittyTools.Core.SearchEngine Copy(KittyTools.Core.SearchEngine engine) => new()
    {
        Id = engine.Id,
        Name = engine.Name,
        Keyword = engine.Keyword,
        UrlTemplate = engine.UrlTemplate,
        Fallback = engine.Fallback,
    };

    /// <summary>
    /// 一家浏览器（mac browserRows）：书签开关，开着时下面写读到了几条（没读到是橙字）；书签开着时下面缩进一行「也搜浏览历史」（默认关）。
    /// </summary>
    private void AddBrowserRows(Settings settings, BrowserInfo browser)
    {
        // 开关一变只原地改这两行（说明文字、历史那一行露不露），不重建整页（2026-10-29 用户反馈：别的开关跟着闪）。
        // 行首 16 的浏览器图标（mac browserRows，复查启动器 6、L908）：图标 16 + 间距 8 = 下面「也搜浏览历史」缩进的 24
        var browserIcon = new Image { Width = 16, Height = 16, Stretch = Stretch.Uniform };
        AutomationProperties.SetAccessibilityView(browserIcon, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        _ = LoadBrowserIconAsync(browserIcon, browser);
        var bookmarkCard = SettingsUi.Card(
            browser.Name,
            string.Empty,
            leading: browserIcon,
            control: SettingsUi.Toggle(Browsers.BookmarkIds(settings).Contains(browser.Id), isOn =>
            {
                var ids = Browsers.BookmarkIds(settings).Where(id => id != browser.Id).ToList();
                if (isOn)
                {
                    ids.Add(browser.Id);
                }

                settings.LauncherBookmarkBrowsers = ids;
                SettingsService.Save();
                RefreshAllBrowserRows();
                _ = RefreshBrowsersAsync(settings);
            }, T("读 {0} 的书签", browser.Name)));
        if (bookmarkCard.Child is Grid bookmarkGrid)
        {
            bookmarkGrid.ColumnSpacing = 8;
        }

        var historyCard = SettingsUi.Card(
            T("也搜浏览历史"),
            string.Empty,
            SettingsUi.Toggle((settings.LauncherHistoryBrowsers ?? new List<string>()).Contains(browser.Id), isOn =>
            {
                var ids = (settings.LauncherHistoryBrowsers ?? new List<string>()).Where(id => id != browser.Id).ToList();
                if (isOn)
                {
                    ids.Add(browser.Id);
                }

                settings.LauncherHistoryBrowsers = ids;
                SettingsService.Save();
                RefreshAllBrowserRows();
                _ = RefreshBrowsersAsync(settings);
            }, T("也搜 {0} 的浏览历史", browser.Name)));
        SettingsUi.MarkChild(historyCard);
        _content.Children.Add(bookmarkCard);
        _content.Children.Add(historyCard);

        // 读到几条写在名字下面（mac browserRows）；书签关着时只有名字、历史那一行不露。
        void Refresh()
        {
            var bookmarksOn = Browsers.BookmarkIds(settings).Contains(browser.Id);
            var (bookmarkText, bookmarkProblem) = bookmarksOn
                ? StatusText(BrowserIndex.Status(browser.Id, history: false), false, T("书签文件里一条书签都没有"), T("没找到书签文件：先在 {0} 里存一个书签", browser.Name))
                : (string.Empty, false);
            SettingsUi.SetDescription(bookmarkCard, bookmarkText, bookmarkProblem);
            historyCard.Visibility = bookmarksOn ? Visibility.Visible : Visibility.Collapsed;
            var historyOn = (settings.LauncherHistoryBrowsers ?? new List<string>()).Contains(browser.Id);
            var (historyText, historyProblem) = historyOn
                ? StatusText(BrowserIndex.Status(browser.Id, history: true), true, T("浏览历史里还没有常去的网页"), T("没找到浏览历史文件：先打开一次 {0}", browser.Name))
                : (T("去过两次以上或手输过的网页，排在书签后面"), false);
            SettingsUi.SetDescription(historyCard, historyText, historyProblem);
        }

        _browserRefreshers.Add(Refresh);
        Refresh();
    }

    /// <summary>
    /// 浏览器的图标（mac NSWorkspace.icon(forFile:)）：exe 照系统 App Paths 里登记的找（Edge msedge.exe、Chrome chrome.exe……），
    /// 在线程池里读注册表、取图标。ponytail：只认 App Paths，没登记的（绿色版）不画图标，要更全再查 StartMenuInternet。
    /// </summary>
    private static async Task LoadBrowserIconAsync(Image image, BrowserInfo browser)
    {
        var exe = browser.Id switch
        {
            "edge" => "msedge.exe",
            "chrome" => "chrome.exe",
            "firefox" => "firefox.exe",
            "brave" => "brave.exe",
            "vivaldi" => "vivaldi.exe",
            "opera" => "opera.exe",
            _ => null,
        };
        if (exe is null)
        {
            return;
        }

        var pixels = MonitorLayout.Pixels(16, Math.Max(1.0, PInvoke.GetDpiForSystem() / 96.0));
        var png = await Task.Run(() =>
        {
            try
            {
                foreach (var hive in new[] { Microsoft.Win32.Registry.CurrentUser, Microsoft.Win32.Registry.LocalMachine })
                {
                    using var key = hive.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + exe);
                    if (key?.GetValue(null) is string path && path.Trim('"') is var file && File.Exists(file))
                    {
                        return ShellIcons.LoadPngFromIconFile(file, 0, pixels);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warn($"settings.browser-icon {ex.GetType().Name}");
            }

            return null;
        });
        if (png is { Length: > 0 })
        {
            image.Source = IconSource(png);
        }
    }

    private void RefreshAllBrowserRows()
    {
        foreach (var refresh in _browserRefreshers.ToArray())
        {
            refresh();
        }
    }

    /// <summary>开关下的说明：「已读到 N 条书签」；没读到是问题（橙字）；还没读完写「正在读取…」。</summary>
    private static (string Text, bool Problem) StatusText(BrowserStatus? status, bool history, string empty, string missing)
        => status switch
        {
            null or { State: BrowserReadState.Reading } => (T("正在读取…"), false),
            { State: BrowserReadState.Read, Count: > 0 } read => (history ? T("已读到 {0} 条历史", read.Count) : T("已读到 {0} 条书签", read.Count), false),
            { State: BrowserReadState.Read } => (empty, true),
            { State: var state } when BrowserIndex.ProblemText(state) is { } problem => (problem, true),
            _ => (missing, true),
        };

    /// <summary>开关变了、进这一页时：浏览器数据该重读就在后台读，读完还停在这一页就原地改各行的条数。</summary>
    private async Task RefreshBrowsersAsync(Settings settings)
    {
        if (await BrowserIndex.RefreshAsync(Browsers.BookmarkIds(settings), Browsers.HistoryIds(settings), force: true) &&
            _currentPage == "launcher" && !IsClosed)
        {
            RefreshAllBrowserRows();
        }
    }

    /// <summary>
    /// 一条搜索 / 快捷链接（mac EngineListRow）：名称 + 种类或橙色的问题、关键词键帽、兜底开关（快捷链接没有）；
    /// 点一行编辑，右键 编辑… / 上移 / 下移 / 删除（同 mac：行里不放 ↑↓ 按钮，排序靠拖动）。
    /// </summary>
    private Border EngineRow(List<KittyTools.Core.SearchEngine> engines, int index, Action persist, Action save)
    {
        var engine = engines[index];
        var problem = WebSearch.Problem(engine, engines);
        var controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
        if (engine.Keyword.Length > 0)
        {
            var keyCap = KeyCap.Create(engine.Keyword);
            keyCap.VerticalAlignment = VerticalAlignment.Center;
            AutomationProperties.SetName(keyCap, T("关键词 {0}", engine.Keyword));
            controls.Children.Add(keyCap);
        }

        // 快捷链接不参与兜底：开关藏起来但留位置，键帽和别的行上下对齐（mac EngineListRow）
        var fallback = SettingsUi.Toggle(engine.Fallback, isOn =>
        {
            engine.Fallback = isOn;
            save();
        }, T("「{0}」没有本地结果时兜底", WebSearch.Title(engine)));
        ToolTipService.SetToolTip(fallback, T("没有本地结果时用它搜索"));
        if (engine.IsQuicklink)
        {
            fallback.Opacity = 0;
            fallback.IsEnabled = false;
            fallback.IsHitTestVisible = false;
            AutomationProperties.SetAccessibilityView(fallback, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        }

        controls.Children.Add(fallback);
        controls.Children.Add(SettingsUi.Chevron());

        void EditAsync() => OpenDetail("launcher-web", engine.Id);

        async Task RemoveAsync()
        {
            // 预置的直接删（「+」里能加回来），自定义的先确认。
            if (!WebSearch.IsPreset(engine.Id))
            {
                var dialog = new ContentDialog
                {
                    RequestedTheme = Theme.ElementTheme,
                    Title = T("删除「{0}」？", WebSearch.Title(engine)),
                    Content = T("自定义的名称、关键词和网址删掉就找不回来了。"),
                    PrimaryButtonText = T("删除"),
                    CloseButtonText = T("取消"),
                    DefaultButton = ContentDialogButton.Close,
                    XamlRoot = _content.XamlRoot,
                };
                if (await dialog.ShowAsync() != ContentDialogResult.Primary)
                {
                    return;
                }
            }

            engines.Remove(engine);
            persist();
        }

        // 行首 24 的网站图标或种类色块（mac EngineListRow，复查 L939）
        var card = SettingsUi.Card(
            WebSearch.Title(engine),
            problem ?? WebSearch.KindTitle(engine),
            controls,
            EditAsync,
            leading: EngineTile(engine, 24),
            problem: problem is not null);
        // 没填名称时「未命名」用次要字色（mac EngineListRow）
        if (engine.Name.Trim().Length == 0 && card.Child is Grid cells &&
            cells.Children.OfType<StackPanel>().FirstOrDefault()?.Children.FirstOrDefault() is TextBlock heading)
        {
            heading.Foreground = Theme.SecondaryText();
        }

        AutomationProperties.SetHelpText(card, T("点一下或按 Enter 编辑；拖动或 Alt + 上下箭头排序；Delete 删除；右键有上移、下移和删除"));

        var menu = new MenuFlyout();
        void Add(string text, bool enabled, Action action, bool danger = false)
            => SettingsUi.AddRowAction(menu, card, text, enabled, action, danger);

        Add(T("编辑…"), true, EditAsync);
        menu.Items.Add(new MenuFlyoutSeparator());
        Add(T("上移"), index > 0, () =>
        {
            (engines[index - 1], engines[index]) = (engines[index], engines[index - 1]);
            persist();
        });
        Add(T("下移"), index < engines.Count - 1, () =>
        {
            (engines[index + 1], engines[index]) = (engines[index], engines[index + 1]);
            persist();
        });
        menu.Items.Add(new MenuFlyoutSeparator());
        Add(WebSearch.IsPreset(engine.Id) ? T("删除") : T("删除…"), true, () => _ = RemoveAsync(), danger: true);
        card.ContextFlyout = menu;
        return card;
    }

    /// <summary>
    /// 一条搜索 / 快捷链接的图标（mac SearchEngineDetail.tile）：网址的网站图标（本机浏览器的图标库、剪贴板链接预览取到的，不联网，同启动器的 SiteIcons），
    /// 没有就是种类色块——搜索是网页搜索色的放大镜，文件夹路径是通用灰的文件夹，网址快捷链接是网址青的链接。
    /// </summary>
    private static FrameworkElement EngineTile(KittyTools.Core.SearchEngine engine, double size)
    {
        var target = engine.UrlTemplate.Trim();
        var fallback = !engine.IsQuicklink ? KindTile.Create("search", Glyphs.Search, size)
            : WebSearch.IsPathLink(target) ? KindTile.Create("general", Glyphs.Folder, size)
            : KindTile.Create("url", Glyphs.Link, size);
        if (LauncherText.Host(target.Replace("{query}", "q", StringComparison.Ordinal)) is not { } host)
        {
            return fallback;
        }

        var slot = new Grid { Width = size, Height = size };
        slot.Children.Add(fallback);
        void Show()
        {
            if (SiteIcons.Peek(host, out _) is { Length: > 0 } bytes)
            {
                slot.Children.Clear();
                slot.Children.Add(new Image { Width = size, Height = size, Stretch = Stretch.Uniform, Source = IconSource(bytes) });
            }
        }

        Show();
        // 还没查过本机浏览器的图标库：后台查，查到了换上
        SiteIcons.Load([host], Show);
        return slot;
    }

    /// <summary>
    /// 一条网页搜索 / 快捷链接的详情页（PLAN-v23 E1，mac SearchEngineDetail）：页头 40 网站图标 / 种类色块 + 名称（空着写「未命名」）+ 状态
    /// （有问题橙字，没问题是种类）；一组 名称、关键词、网址、「没有本地结果时用它兜底」（只有搜索有），页脚按种类换 ｜ 删除（自定义的先确认）。
    /// 改了就存；名称空着时存的留原来的。
    /// </summary>
    private void BuildEngineDetail(KittyTools.Core.SearchEngine engine)
    {
        var draft = Copy(engine);
        var ready = false;
        var lastName = engine.Name;
        var shownName = WebSearch.DisplayName(engine);
        var icon = new ContentControl { Content = EngineTile(engine, 40), IsTabStop = false };
        var iconKey = EngineTileKey(engine);
        var (rename, hint) = AddDetailHeader(T("网页搜索与快捷链接"), WebSearch.Title(engine), icon);
        // 名称框：没改过名字的预设显示翻好的（D6：存的是中文，只翻显示），不动它就照存的留着（mac name(of:)）
        var name = new TextBox { Text = shownName, PlaceholderText = T("如 GitHub"), Width = 280 };
        var keyword = new TextBox { Text = draft.Keyword, PlaceholderText = T("可不填"), Width = 280 };
        var url = new TextBox { Text = draft.UrlTemplate, PlaceholderText = "https://example.com/search?q={query}", Width = 280 };
        AutomationProperties.SetName(name, T("名称"));
        AutomationProperties.SetName(keyword, T("关键词"));
        AutomationProperties.SetName(url, T("网址"));
        _content.Children.Add(SettingsUi.Card(T("名称"), string.Empty, name));
        _content.Children.Add(SettingsUi.Card(T("关键词"), string.Empty, keyword));
        _content.Children.Add(SettingsUi.Card(T("网址"), string.Empty, url));
        var fallback = SettingsUi.Toggle(draft.Fallback, _ => { }, T("没有本地结果时用它兜底"));
        var fallbackRow = SettingsUi.Card(T("没有本地结果时用它兜底"), string.Empty, fallback, info: T("启动器里搜不到本地的东西时，用这个网站搜你打的字。"));
        _content.Children.Add(fallbackRow);
        var footnote = (TextBlock)SettingsUi.Footnote(string.Empty);
        _content.Children.Add(footnote);
        fallback.Toggled += (_, _) =>
        {
            draft.Fallback = fallback.IsOn;
            Validate();
        };
        AddDetailDelete(T("删除"), () => WebSearch.IsPreset(engine.Id) ? null : T("删除「{0}」？", WebSearch.Title(engine)), T("自定义的名称、关键词和网址删掉就找不回来了。"), () =>
        {
            var settings = SettingsService.Current;
            settings.LauncherSearchEngines = (settings.LauncherSearchEngines ?? WebSearch.Defaults()).Where(item => item.Id != engine.Id).Select(Copy).ToList();
            _shownEngines = settings.LauncherSearchEngines;
            SaveOwn();
            BuildPage("launcher");
        });

        void Validate()
        {
            draft.Name = name.Text == shownName ? engine.Name : name.Text;
            draft.Keyword = keyword.Text.Trim();
            draft.UrlTemplate = url.Text.Trim();
            // 改了就存（E1）：名称空着时存的留原来的；别的问题照存、页头橙字（mac 同样不拦）
            var saving = Copy(draft);
            if (draft.Name.Trim().Length > 0)
            {
                lastName = draft.Name.Trim();
            }

            saving.Name = lastName;
            var list = SettingsService.Current.LauncherSearchEngines ?? WebSearch.Defaults();
            var others = list.Select(item => item.Id == engine.Id ? draft : item).ToList();
            var problem = WebSearch.Problem(draft, others);
            rename(WebSearch.Title(draft));
            hint.Text = problem ?? WebSearch.KindTitle(draft);
            hint.Foreground = problem is null ? Theme.SecondaryText() : Theme.Caution();
            // 只有搜索有兜底；页脚按种类换（mac SearchEngineDetail）
            fallbackRow.Visibility = draft.IsQuicklink ? Visibility.Collapsed : Visibility.Visible;
            footnote.Text = draft.IsQuicklink
                ? T("网址里没有 {query}：快捷链接，搜名字或关键词直接打开这个网址（也可以填 C:\\ 这类文件夹路径）。")
                : T("网址里有 {query}：搜索，输入「关键词 空格 内容」时内容替换进 {query}。");
            if (EngineTileKey(draft) != iconKey)
            {
                iconKey = EngineTileKey(draft);
                icon.Content = EngineTile(draft, 40);
            }

            if (!ready)
            {
                return;
            }

            SaveDetailSoon(() =>
            {
                var settings = SettingsService.Current;
                var current = (settings.LauncherSearchEngines ?? WebSearch.Defaults()).Select(Copy).ToList();
                var index = current.FindIndex(item => item.Id == saving.Id);
                if (index < 0)
                {
                    return;
                }

                current[index] = saving;
                settings.LauncherSearchEngines = current;
                _shownEngines = current;
                SaveOwn();
            });
        }

        name.TextChanged += (_, _) => Validate();
        keyword.TextChanged += (_, _) => Validate();
        url.TextChanged += (_, _) => Validate();
        Validate();
        ready = true;
    }

    /// <summary>详情页页头的图标画的是什么（网站的主机 / 种类）：变了才换一个（打字时不每个字重建）。</summary>
    private static string EngineTileKey(KittyTools.Core.SearchEngine engine)
    {
        var target = engine.UrlTemplate.Trim();
        return LauncherText.Host(target.Replace("{query}", "q", StringComparison.Ordinal)) is { } host ? "site:" + host
            : !engine.IsQuicklink ? "search" : WebSearch.IsPathLink(target) ? "path" : "link";
    }

    /// <summary>
    /// 用哪个麦克风（PLAN-v11 F12，mac X18；PLAN-v43 R226 起录屏、录音共用，mac 第七轮体检 N8；PLAN-v44 同 mac 44d44fe1 摆在录屏、录音两节下面、「保存到」后面）：
    /// 先画上次列出来的（AudioDevices.Known），在线程池上再列一遍、不一样才换（PLAN-v76，mac RecordTab）；还没列过时选过的那个写「正在读取…」，
    /// 列过了、没连着的写「没接着」。选了存 WASAPI 的端点 Id。
    /// </summary>
    private void AddMicrophoneDeviceRow()
    {
        var ids = new List<string?>();
        var names = new List<string>();
        var selected = Arrange(AudioDevices.Known);
        var combo = SettingsUi.Combo(names.ToArray(), selected, _ => { }, T("录屏和录音用的麦克风"));
        var filling = false;
        combo.SelectionChanged += (_, _) =>
        {
            if (filling || combo.SelectedIndex < 0 || combo.SelectedIndex >= ids.Count)
            {
                return;
            }

            SettingsService.Current.RecordMicrophoneDevice = ids[combo.SelectedIndex];
            SettingsService.Save();
        };
        _content.Children.Add(Anchor("record.microphoneDevice", SettingsUi.Card(T("录哪个麦克风"), T("录屏和录音共用"), combo,
            info: T("选的那个没接着时，这次用系统默认的输入，开录时会提示一句。录音时控制条上写着用的是哪一个。"))));
        _ = FillAsync();

        // 插拔麦克风时列表马上跟上（PLAN-v26 V3，同 mac 0.10.3）：这一页开着的时候看着录音设备，换页、关窗就停。
        // 事件在后台线程来、插一个设备会连来几下：回界面线程、攒 300 ms 再重列一次。
        var queue = DispatcherQueue;
        var refill = queue.CreateTimer();
        refill.Interval = TimeSpan.FromMilliseconds(300);
        refill.IsRepeating = false;
        void Refill(Microsoft.UI.Dispatching.DispatcherQueueTimer sender, object args) => _ = FillAsync();
        refill.Tick += Refill;
        var watching = Task.Run(() => AudioDevices.Watch(() => queue.TryEnqueue(() =>
        {
            refill.Stop();
            refill.Start();
        })));
        _pageStops.Add(() =>
        {
            refill.Stop();
            refill.Tick -= Refill;
            _ = watching.ContinueWith(task => AudioDevices.StopWatching(task.Result), TaskScheduler.Default);
        });

        // 有哪几项（换掉 ids、names），交回选着的是第几项；devices 是 null = 还没列过
        int Arrange(IReadOnlyList<(string Id, string Name)>? devices)
        {
            var saved = SettingsService.Current.RecordMicrophoneDevice;
            ids = new() { null };
            names = new() { T("跟随系统输入") };
            foreach (var (id, name) in devices ?? Array.Empty<(string Id, string Name)>())
            {
                ids.Add(id);
                names.Add(name);
            }

            if (!string.IsNullOrEmpty(saved) && (devices is null || !AudioEndpoints.IsPresent(saved, devices.Select(device => device.Id))))
            {
                ids.Add(saved);
                names.Add(devices is null ? T("正在读取…") : T("选过的麦克风（没接着）"));
            }

            return Math.Max(0, ids.FindIndex(id => string.Equals(id, saved, StringComparison.OrdinalIgnoreCase)));
        }

        async Task FillAsync()
        {
            var devices = await AudioDevices.MicrophonesAsync();
            var shown = names;
            var index = Arrange(devices);
            filling = true;
            // 一样的不重排：列表正展开着也不会被收掉
            if (!names.SequenceEqual(shown))
            {
                combo.Items.Clear();
                foreach (var name in names)
                {
                    combo.Items.Add(name);
                }
            }

            combo.SelectedIndex = index;
            filling = false;
        }
    }

    /// <summary>截图、录屏时隐藏桌面图标（PLAN-v11 F6）：截图页和录制页各一行，改的是同一个设置。</summary>
    private Border AddHideDesktopIconsToggle(string id)
        => Anchor(id, AddToggle(T("截图、录屏时隐藏桌面图标"), string.Empty,
            SettingsService.Current.CaptureHideDesktopIcons,
            value =>
            {
                SettingsService.Current.CaptureHideDesktopIcons = value;
                SettingsService.Save();
            }, T("截的那一下、录的整段藏起桌面上的图标，完了自己显示回来；桌面本身照常。截图的「框选与截取」和录制的「高级」里是同一个开关。")));

    /// <summary>
    /// 设置 › 截图（PLAN-v53，照 mac ScreenshotTab 0.12.0 的四组）：快捷键 ›、截完图放哪 ｜ 拷贝与保存（截图拷贝为、快速保存到、快门声）｜
    /// 框选与截取 ›、截图历史 › ｜ 按键（速查表和改键一行两个入口）｜ 高级…。框的时候看到什么、截下来的图长什么样在「框选与截取」里，
    /// 一年改一次的在「高级…」里（存出去的文件、计时、识字与钉图）。
    /// </summary>
    private void BuildScreenshot()
    {
        switch (_subpage)
        {
            case "capture":
                BuildScreenshotCapture();
                return;
            case "history":
                BuildScreenshotHistory();
                return;
            case "upload":
                BuildScreenshotUpload();
                return;
            case SettingsIndex.Advanced:
                BuildScreenshotAdvanced();
                return;
        }

        var settings = SettingsService.Current;
        AddHeader(PageHeader("screenshot"));
        AddFeatureToggle(Feature.Screenshot);
        // 截完图放哪（PLAN-v9 S7；PLAN-v35 D4 加了晾衣绳，同 mac 三选一、同序）：第一组，三张缩略图（设置焕新 A5），左边那句随选项换
        var placements = new[] { "card", "clothesline", "none" };
        // 晾衣绳挂的是截图历史里的条目：历史关着时说一声，右边一个链接推进去打开（mac 同一句；设置改版起历史在子页里）。
        // 是「截完图放哪」那一组里的一行（mac 组里一行：橙字 + 右边「去打开」），不是框外的字
        var historyOffLine = new Grid { ColumnSpacing = 8 };
        historyOffLine.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        historyOffLine.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        historyOffLine.Children.Add(new TextBlock
        {
            Text = T("晾衣绳挂的是截图历史，先打开截图历史"),
            FontSize = 12,
            Foreground = Theme.Caution(),
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
        });
        var openHistory = new HyperlinkButton { Content = T("去打开"), FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
        SettingsUi.PressText(openHistory);
        openHistory.Click += (_, _) => OpenSubpage("screenshot", "history");
        Grid.SetColumn(openHistory, 1);
        historyOffLine.Children.Add(openHistory);
        var historyOff = SettingsUi.Row(historyOffLine);
        void ShowHistoryOff(string placement)
            => historyOff.Visibility = placement == "clothesline" && !settings.ShotHistory ? Visibility.Visible : Visibility.Collapsed;
        Border? clotheslineReveal = null;
        Anchor("screenshot.placement", AddCard(Thumbnails.Row(T("截完图放哪"), index => PlacementNote(placements[index]),
            T("角落的缩略图可以拖出、钉图、存储。晾衣绳：鼠标停到屏幕最上沿它就出来（停在哪一段在下一行选），单击拷贝、双击改标注、拖出去发一份，点右上角的叉取下；取下不删历史。"),
            new[] { T("角落的缩略图"), T("挂到晾衣绳上"), T("都不要") },
            index => Thumbnails.Placement(placements[index]),
            Math.Max(0, Array.IndexOf(placements, settings.ShotPlacement)),
            index =>
            {
                settings.ShotPlacement = placements[index];
                SettingsService.Save();
                ShowHistoryOff(placements[index]);
                if (clotheslineReveal is not null)
                {
                    ShowClotheslineReveal(clotheslineReveal, placements[index]);
                }
            })));
        ShowHistoryOff(settings.ShotPlacement);
        _content.Children.Add(historyOff);
        clotheslineReveal = AddClotheslineRevealRow();
        ShowClotheslineReveal(clotheslineReveal, SettingsService.Current.ShotPlacement);

        static string PlacementNote(string placement) => placement switch
        {
            "none" => T("只在右下角闪一下，照样进历史"),
            "clothesline" => T("挂到屏幕顶上的绳子上，最多 8 张"),
            // 图已经画着了（mac d6f136a3：只留图说不清的那几句）
            _ => string.Empty,
        };

        // ---- 拷贝与保存。存到哪个文件夹录制也在用：截图关着也能改，这一行和组标题不变灰
        _content.Children.Add(Ungated(SettingsUi.Section(T("拷贝与保存"))));
        // 截图拷贝为（PLAN-v15，同 mac 2026-11-06）：图像（默认）/ PNG 文件。截图里的每一种「拷贝」都看它。
        // 拷成的文件跟「存成 JPG」（PLAN-v29 S5，mac 10921d2b）
        var copyKinds = new[] { "image", "file" };
        var fileKind = settings.ScreenshotSavesJpeg ? "JPG" : "PNG";
        Anchor("screenshot.copyAs", AddSegmented(T("截图拷贝为"),
            T("选 {0} 文件能粘进聊天和文件夹", fileKind),
            new[] { T("图像"), T("{0} 文件", fileKind) },
            settings.ScreenshotCopyAs == "file" ? 1 : 0,
            index =>
            {
                settings.ScreenshotCopyAs = copyKinds[index];
                SettingsService.Save();
            }, T("选 {0} 文件时，剪贴板里是一个图片文件，和复制一个文件一样：只认文件的跨电脑剪贴板工具也传得过去；只收图像的程序粘不进去。", fileKind)));
        AddPicksTextRow();
        // 快速保存到：截图和录制同一个文件夹（mac 同一个偏好、同一行），见 SaveFolderNote
        _content.Children.Add(Ungated(Anchor("screenshot.saveFolder", SaveFolderRow(
            T("快速保存到"),
            ScreenshotOutput.SaveFolder,
            SaveFolderNote(recording: false),
            T("按 Ctrl+S 或工具栏的「存储」存到这里，文件名是「截图 日期 时间.png」，重名自动加序号；录屏、录音也存这里。没选过时截图存到系统的「屏幕截图」文件夹，录屏、录音存到「视频」里的「Screen Recordings」（同系统的截图工具）。")))));
        // 快门声（PLAN-v9 S6）：右边先是「试听」，再是开关；快门声关着时「试听」是灰的（PLAN-v23 L3，mac .disabled(!shutterSound)）
        var listen = SettingsUi.Audition(T("试听快门声"), () => ShotFeedback.PlayShutter(force: true));
        listen.IsEnabled = settings.ScreenshotShutterSound;
        _content.Children.Add(Anchor("screenshot.shutter", SettingsUi.Card(T("截图时播放快门声"), string.Empty,
            SettingsUi.Beside(listen, SettingsUi.Toggle(settings.ScreenshotShutterSound, value =>
            {
                settings.ScreenshotShutterSound = value;
                SettingsService.Save();
                listen.IsEnabled = value;
            }, T("截图时播放快门声"))),
            info: T("拷贝、存储、钉图时响；系统静音、全屏游戏和演示时不响。截图翻译、识字不出声。"))));

        // ---- 推进去的两页：框选与截取、截图历史（管数据的，功能关着也点得进去）
        _content.Children.Add(Ungated(new Border { Height = 8 }));
        AddSubpageRow(T("框选与截取"), string.Empty, () => OpenSubpage("screenshot", "capture"),
            SettingsSummary.Capture(settings.ScreenshotCornerRadius, settings.ScreenshotToolbarAlign));
        Ungated(AddSubpageRow(T("截图历史"), string.Empty, () => OpenSubpage("screenshot", "history"),
            SettingsSummary.ShotHistory(settings.ShotHistory, settings.ShotHistoryDays, settings.ShotHistoryMegabytes)));
        AddUploadRow();

        // ---- 按键：速查表和改键是同一件事，一行两个入口（mac 拍板 3）；截图时的键在快捷键页改（REVIEW R97）
        _content.Children.Add(new Border { Height = 8 });
        // 两个入口之间 12（Beside 是 8）
        var shotKeys = new HyperlinkButton { Content = T("截图里的快捷键…"), Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
        SettingsUi.PressText(shotKeys);
        // 落到「截图时：标注工具」那一组（mac 2027-01-01：原来只换到快捷键页的最顶上，还得自己往下找）
        shotKeys.Click += (_, _) => OpenItem("hotkeys.shotTools");
        Anchor("screenshot.keys", Anchor("screenshot.editKeys", AddShortcutsRow("screenshot", T("框选、标注、长截图和录屏的按键"),
            T("拖动框选，数字键换标注工具，Enter 拷贝"), before: shotKeys)));
        AddAdvancedRow("screenshot");
    }

    /// <summary>
    /// 设置 › 截图 › 框选与截取（PLAN-v53，mac capturePage，原来在「高级…」和外面）：框选时（放大镜、工具栏位置、悬停时识别、保持屏幕原色、只冻结鼠标所在的屏幕、
    /// 操作提示）｜ 截下来的图（圆角、窗口阴影、鼠标指针、隐藏桌面图标）。
    /// </summary>
    private void BuildScreenshotCapture()
    {
        var settings = SettingsService.Current;
        AddSubpageHeader("screenshot", "capture", () => SettingsSummary.Capture(settings.ScreenshotCornerRadius, settings.ScreenshotToolbarAlign));

        _content.Children.Add(SettingsUi.Section(T("框选时")));
        // 放大镜、工具栏位置是缩略图（设置焕新 A5，mac LoupeThumbnail / ToolbarAlignThumbnail），左边那句随选项换
        var loupes = new[] { "full", "loupe", "off" };
        Anchor("screenshot.loupe", AddCard(Thumbnails.Row(T("框选时的放大镜"), index => index == 0 ? T("按 C 拷贝放大镜下的色值") : string.Empty,
            T("不显示色值时 C 不取色、不结束截图；标注里的吸管照常能取。"),
            new[] { T("放大镜和色值"), T("只显示放大镜"), L10n.Id("shot.loupe.off", "不显示") },
            index => Thumbnails.Loupe(loupes[index]),
            Math.Max(0, Array.IndexOf(loupes, settings.ScreenshotLoupe)),
            index =>
            {
                settings.ScreenshotLoupe = loupes[index];
                SettingsService.Save();
            })));
        var aligns = new[] { "right", "center" };
        Anchor("screenshot.toolbar", AddCard(Thumbnails.Row(T("工具栏位置"), index => index == 1 ? string.Empty : T("松手处就是 ✓"),
            T("放不下时在上方。靠右时从左上往右下拖完，✓ 就在鼠标旁边；录屏的录制条也这样摆。"),
            new[] { T("靠右"), T("居中") },
            index => Thumbnails.ToolbarAlign(aligns[index]),
            settings.ScreenshotToolbarAlign == "center" ? 1 : 0,
            index =>
            {
                settings.ScreenshotToolbarAlign = aligns[index];
                SettingsService.Save();
            })));
        // 悬停时识别（PLAN-v28 X7：窗口里的元素、也认网页里的元素两个开关合成三选一，键不变、只写变了的那个；PLAN-v73 起是缩略图）
        Anchor("screenshot.elements", AddCard(Thumbnails.Row(T("悬停时识别"), Thumbnails.NoCaption,
            T("单击截下；滚轮换一层大小。框选时按 Tab 能临时换：选「整扇窗口」的这一次认元素，选另外两样的这一次只认窗口。截图翻译、识字不认。选「网页里的也认」时，浏览器、用网页做界面的程序要被问一次才交出网页里的元素，第一次停到这种窗口上时多问一两次，那个程序会一直开着辅助功能的那一档到它退出。"),
            ElementChoice.Titles, Thumbnails.ElementDetection,
            ElementChoice.Index(settings.ScreenshotFindsElements, settings.ScreenshotFindsWebElements),
            index =>
            {
                var (finds, web) = ElementChoice.Writes(settings.ScreenshotFindsElements, settings.ScreenshotFindsWebElements, index);
                if (finds is { } on)
                {
                    settings.ScreenshotFindsElements = on;
                }

                if (web is { } webOn)
                {
                    settings.ScreenshotFindsWebElements = webOn;
                }

                SettingsService.Save();
            })));
        Anchor("screenshot.keepsColors", AddCard(Thumbnails.Row(T("框选时保持屏幕原色"), _ => T("取色时用原色"),
            T("悬停的窗口只描边、不染色，放大镜正中的像素也不染色。"),
            new[] { T("压暗屏幕"), T("保持原色") }, index => Thumbnails.KeepsColors(keeps: index == 1), settings.ScreenshotKeepsColors ? 1 : 0,
            index =>
            {
                settings.ScreenshotKeepsColors = index == 1;
                SettingsService.Save();
            })));
        // 只冻结鼠标所在的屏幕（mac captureFreezesPointerScreen，2026-12-20）
        Anchor("screenshot.pointerScreen", AddCard(Thumbnails.Row(T("只冻结鼠标所在的屏幕"), Thumbnails.NoCaption,
            T("接了几块屏时有用：按快捷键时鼠标在哪块屏，就只在那块屏上框选，选区不跨屏；还没框选时点一下其他屏幕就收起。"),
            new[] { T("所有屏幕"), T("鼠标所在") }, index => Thumbnails.FrozenScreens(onlyPointer: index == 1), settings.CaptureFreezesPointerScreen ? 1 : 0,
            index =>
            {
                settings.CaptureFreezesPointerScreen = index == 1;
                SettingsService.Save();
            })));
        Anchor("screenshot.hint", AddToggle(T("框选时显示操作提示"), string.Empty,
            settings.ScreenshotShowsHint, value =>
            {
                settings.ScreenshotShowsHint = value;
                SettingsService.Save();
            }, T("拖动框选、单击选中、双击直接拷贝这些，3 秒后自己淡出。")));

        _content.Children.Add(SettingsUi.Section(T("截下来的图")));
        // 截图圆角（PLAN-v26 S4，D5 = A：框选默认直角，单击整扇窗口跟窗口自己的圆角）：照 mac 一条滑块 0–24、一格 2，右边读数「N 点」，拖到最左写「直角」
        // （原来是 0 / 4 / … / 24 的下拉：mac 同步来的 6、10 这种不在档上的值显示成「直角」）
        static string CornerText(int radius) => radius > 0 ? T("{0} 点", radius) : T("直角");
        var cornerRadius = (int)Math.Clamp(Math.Round(settings.ScreenshotCornerRadius), 0, 24);
        var cornerReadout = new TextBlock
        {
            Text = CornerText(cornerRadius),
            Width = 48,
            TextAlignment = TextAlignment.Right,
            MaxLines = 1,
            Foreground = Theme.SecondaryText(),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var cornerSlider = new Slider
        {
            Minimum = 0,
            Maximum = 24,
            StepFrequency = 2,
            SmallChange = 2,
            LargeChange = 4,
            Value = cornerRadius,
            Width = 140,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(cornerSlider, T("截图圆角"));
        var lastCorner = cornerRadius;
        cornerSlider.ValueChanged += (_, args) =>
        {
            var next = (int)Math.Round(args.NewValue / 2) * 2;
            if (next == lastCorner)
            {
                return;
            }

            lastCorner = next;
            cornerReadout.Text = CornerText(next);
            settings.ScreenshotCornerRadius = next;
            SettingsService.Save();
        };
        // 副标题跟着「窗口截图带阴影」换（mac cornerSubtitle：开着时单击整扇窗口截的是窗口原形）
        static string CornerNote(bool shadow) => shadow ? T("拖出来的框和截图用它，整扇窗口按自己的") : T("框选的框和截出来的图都是这个圆角");
        var corners = Anchor("screenshot.corners", AddCard(SettingsUi.Card(T("截图圆角"), CornerNote(settings.ScreenshotWindowShadow),
            SettingsUi.Beside(cornerSlider, cornerReadout),
            info: T("拖到最左是直角。截出来的图四角透明（PNG），粘进不认透明的程序时四角可能是黑的或白的。单击整扇窗口截下、开着「窗口截图带阴影」时按窗口自己的圆角；录屏、长截图是直角。"))));
        // 窗口截图带阴影：两张缩略图（mac WindowShadowThumbnail）
        Anchor("screenshot.windowShadow", AddCard(Thumbnails.Row(T("窗口截图带阴影"),
            index => index == 0 ? string.Empty : T("照「截图圆角」直接裁下，没有阴影"),
            T("单独抓那一扇窗口，被别的窗口挡住的部分也截得到；选区拖动过、选了不带阴影时按「截图圆角」裁。"),
            new[] { T("带阴影"), T("不带阴影") },
            index => Thumbnails.WindowShadow(index == 0),
            settings.ScreenshotWindowShadow ? 0 : 1,
            index =>
            {
                settings.ScreenshotWindowShadow = index == 0;
                SettingsService.Save();
                SettingsUi.SetDescription(corners, CornerNote(index == 0));
            })));
        Anchor("screenshot.cursor", AddToggle(T("截图带上鼠标指针"), string.Empty,
            settings.ScreenshotCursor,
            value =>
            {
                settings.ScreenshotCursor = value;
                SettingsService.Save();
            }, T("带上的是按快捷键那一刻的指针；识字、截图翻译不带。")));
        AddHideDesktopIconsToggle("screenshot.hideDesktop");
    }

    /// <summary>设置 › 截图 › 截图历史（PLAN-v28 X2）：保留截图历史、保留多久、最多占用、打开 / 清空。两个上限改小先问照旧。</summary>
    private void BuildScreenshotHistory()
    {
        var settings = SettingsService.Current;
        AddSubpageHeader("screenshot", "history", () => SettingsSummary.ShotHistory(settings.ShotHistory, settings.ShotHistoryDays, settings.ShotHistoryMegabytes));

        // 照 mac：关掉「保留」时下面两行不显示（PLAN-v23 L4）
        Border? daysCard = null;
        Border? sizeCard = null;
        // 管数据的，截图功能关着照常能拨（mac 子页不套 gated）
        Ungated(Anchor("screenshot.history", AddToggle(T("保留截图历史"), T("能回头改标注、再钉一次"),
            settings.ShotHistory,
            value =>
            {
                settings.ShotHistory = value;
                SettingsService.Save();
                if (daysCard is not null && sizeCard is not null)
                {
                    // 开关带出的子行（设置焕新 A7，mac $x.revealsRows）
                    ShowRows(animate: true, (daysCard, value), (sizeCard, value));
                }
            }, T("截图、长截图、录屏录音都留在这里；打码会直接打进存下的图。历史只在这台电脑上，不跟着同步。"))));
        // 两个上限：换到会删掉历史的那一档先问，取消回原值（第四轮体检 E24，同剪贴板 E4）。管数据的：功能关着也能改（PLAN-v28：不进恢复默认）
        var days = new[] { 7, 30, 90, 0 };
        var dayTitles = new[] { T("7 天"), T("30 天"), T("90 天"), T("一直留着") };
        daysCard = SettingsUi.Card(T("保留"), string.Empty, LimitCombo(
            dayTitles,
            Math.Max(0, Array.IndexOf(days, settings.ShotHistoryDays)),
            T("截图历史保留多久"),
            index => ShotHistoryPrune(days[index], settings.ShotHistoryMegabytes,
                T("截图历史改成保留「{0}」？", dayTitles[index])),
            index =>
            {
                settings.ShotHistoryDays = days[index];
                SettingsService.Save();
                ShotHistory.Instance?.Prune();
            }));
        _content.Children.Add(Ungated(Anchor("screenshot.historyDays", daysCard)));
        var sizes = new[] { 1024, 2048, 5120, 0 };
        var sizeTitles = new[] { "1 GB", "2 GB", "5 GB", T("不限") };
        sizeCard = SettingsUi.Card(T("最多占用"), string.Empty, LimitCombo(
            sizeTitles,
            Math.Max(0, Array.IndexOf(sizes, settings.ShotHistoryMegabytes)),
            T("截图历史最多占用"),
            index => ShotHistoryPrune(settings.ShotHistoryDays, sizes[index],
                T("截图历史最多占用改成「{0}」？", sizeTitles[index])),
            index =>
            {
                settings.ShotHistoryMegabytes = sizes[index];
                SettingsService.Save();
                ShotHistory.Instance?.Prune();
            }));
        daysCard.Visibility = sizeCard.Visibility = settings.ShotHistory ? Visibility.Visible : Visibility.Collapsed;
        _content.Children.Add(Ungated(Anchor("screenshot.historySize", sizeCard)));
        // 照 mac：同一个框里没有标题的一行，左「打开截图历史…」、右危险色「现在清空…」
        var historyButtons = new Grid();
        var openHistory = new Button { Content = T("打开截图历史…") };
        openHistory.Click += (_, _) => ShotHistoryWindow.ShowWindow();
        historyButtons.Children.Add(openHistory);
        // 现在清空：管数据的，截图功能关着也能用（同 mac 不套 gated）。
        var clearHistory = new Button
        {
            Content = T("现在清空…"),
            Foreground = Theme.Critical(),
            IsEnabled = ShotHistory.Instance?.Items.Count > 0,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        clearHistory.Click += async (_, _) =>
        {
            if (ShotHistory.Instance is not { } history || history.Items.Count == 0)
            {
                return;
            }

            var dialog = new ContentDialog
            {
                RequestedTheme = Theme.ElementTheme,
                Title = T("清空截图历史？"),
                Content = T("{0} 条历史连同留着的原图一起删掉，不能撤销；已经存到文件夹里的文件不动。", history.Items.Count),
                PrimaryButtonText = T("清空"),
                CloseButtonText = T("取消"),
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = _content.XamlRoot,
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            {
                return;
            }

            history.Clear();
            NoticeHost.Show(T("已清空截图历史"), string.Empty, NoticeTone.Success);
            BuildPage("screenshot");
        };
        historyButtons.Children.Add(clearHistory);
        // 打开、清空分两项登记（同 mac），落到的都是这一行
        _content.Children.Add(Ungated(Anchor("screenshot.historyOpen", Anchor("screenshot.historyClear", SettingsUi.Row(historyButtons)))));
        // 会删数据：页脚留一句（PLAN-v28 X6）
        _content.Children.Add(Ungated(SettingsUi.Footnote(T("超过保留期或占用时先删最旧的；存到文件夹里的不动。"))));
    }

    /// <summary>设置 › 截图 › 高级（PLAN-v53，mac 只留一年改一次的，三组）：存出去的文件（JPG、按 100% 存）｜ 计时（延时截图倒数）｜ 识字与钉图（接换行 + 实时对照、钉图选字）。</summary>
    private void BuildScreenshotAdvanced()
    {
        AddAdvancedHeader("screenshot");
        var settings = SettingsService.Current;
        // 存出去的文件（PLAN-v29 S5，mac 10921d2b）：存储、另存为、拖出去、拷贝成文件、共享；截图历史里留的原图不跟
        _content.Children.Add(SettingsUi.Section(T("存出去的文件")));
        Action? renamed = null;
        Anchor("screenshot.jpeg", AddToggle(T("存成 JPG"), T("透明的地方铺白"),
            settings.ScreenshotSavesJpeg, value =>
            {
                settings.ScreenshotSavesJpeg = value;
                SettingsService.Save();
                renamed?.Invoke();
            }, T("存储、拖出去、拷贝成文件、共享的都是 JPG；拷贝的图像照旧是 PNG。截图历史里留的原图不变。")));
        Anchor("screenshot.oneX", AddToggle(T("高缩放的屏按 100% 大小存"), T("长宽按显示缩放缩回去"),
            settings.ScreenshotSavesOneX, value =>
            {
                settings.ScreenshotSavesOneX = value;
                SettingsService.Save();
            }, T("比如 150% 的屏，长宽各缩到三分之二。存储、拖出去、拷贝、共享的都按这个大小；截图历史里留的原图不变。")));
        // 「存成 JPG」拨了，这一行小字里那个例子的扩展名跟着变
        renamed = AddShotFileNameRow();

        _content.Children.Add(SettingsUi.Section(T("计时")));
        var delays = new[] { 5, 10 };
        Anchor("screenshot.delay", AddCombo(T("延时截图倒数"), T("从托盘、启动器或自己设的快捷键开始"), new[] { T("5 秒"), T("10 秒") },
            settings.ScreenshotDelay == 10 ? 1 : 0,
            index =>
            {
                settings.ScreenshotDelay = delays[index];
                SettingsService.Save();
            }, T("数完再冻结屏幕、开始框选，工具提示、菜单这类一按键就消失的也截得到。倒数时按 Esc 或点 ✕ 取消，点数字马上截；快捷键在快捷键页设。")));
        AddClotheslineDelayRow();

        _content.Children.Add(SettingsUi.Section(T("识字与钉图")));
        // 接换行下面的实时对照（mac JoinLinesPreview）：两段四行的识别结果（一段中文、一段英文，看两种接法），开关打开时照 OcrText.Text 分段接好；
        // 拨了换一份、淡入。同一组里的一行（mac 在那一节里）
        var joinSample = new TextBlock
        {
            Text = OcrText.Text(JoinLinesSample, settings.OcrJoinLines),
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            FontSize = 12,
            Foreground = Theme.SecondaryText(),
            TextWrapping = TextWrapping.Wrap,
        };
        var joinPreview = new Border
        {
            Child = joinSample,
            Padding = new Thickness(8),
            CornerRadius = new CornerRadius(6),
            Background = Theme.Brush("Kitty.Fill.Hover", Theme.Argb(10, 0, 0, 0)),
        };
        AutomationProperties.SetName(joinPreview, T("效果示例"));
        AutomationProperties.SetHelpText(joinPreview, joinSample.Text);
        Anchor("screenshot.joinLines", AddToggle(T("识字后把同一段里的换行接起来"), string.Empty,
            settings.OcrJoinLines,
            value =>
            {
                settings.OcrJoinLines = value;
                SettingsService.Save();
                var before = joinPreview.ActualHeight;
                joinSample.Text = OcrText.Text(JoinLinesSample, value);
                AutomationProperties.SetHelpText(joinPreview, joinSample.Text);
                // 字淡过去、框的高 settle 跟上（mac contentTransition(.opacity) + settle）
                Motion.SettleIn(joinSample);
                if (before > 0)
                {
                    joinPreview.Height = double.NaN;
                    joinPreview.Measure(new Windows.Foundation.Size(joinPreview.ActualWidth, double.PositiveInfinity));
                    Motion.HeightFrom(joinPreview, before, joinPreview.DesiredSize.Height, MotionCurve.Settle);
                }
            }, T("段和段之间保留换行：中文、日文的行直接接上，其它文字之间加空格；代码和终端里的字不接，换行和缩进照原样。识字和截图翻译都看这个。识字在本机进行，不联网；韩文、俄文等少数语言要用 Windows 的识字组件。框选里有二维码或条码时复制它的内容。")));
        _content.Children.Add(SettingsUi.Row(joinPreview));
        Anchor("screenshot.pinText", AddToggle(T("钉图上的字可以直接选"), string.Empty,
            settings.PinSelectsText, value =>
            {
                settings.PinSelectsText = value;
                SettingsService.Save();
            }, T("Ctrl+C 拷贝、Ctrl+A 全选，右键翻译、搜索、查词；空白处照旧拖着挪，按住 Alt 在哪都能挪。")));
    }

    /// <summary>
    /// 「接换行」对照的四行（mac JoinLinesPreview.sample 换成左上原点的像素）：行高 100、行距 30，两段之间空 150（大于 1.2 倍行高，算两段）。
    /// 示例故意一段中文、一段英文，不翻。
    /// </summary>
    private static readonly OcrLine[] JoinLinesSample =
    {
        new("敏捷的棕色狐狸", new RectD(100, 100, 700, 100)),
        new("跳过了懒狗。", new RectD(100, 230, 600, 100)),
        new("The quick brown", new RectD(100, 480, 750, 100)),
        new("fox jumps over it.", new RectD(100, 610, 700, 100)),
    };

    /// <summary>
    /// 设置 › 录制（PLAN-v28 §1.4，照 mac RecordTab）：启用 ｜ 录屏（清晰度、倒数、光标、显示按键、系统声音、麦克风）｜
    /// 录音（来源）｜ 保存到、录哪个麦克风（录屏录音共用，PLAN-v43；PLAN-v44 挪到两节下面）｜ 按键 ｜ 高级…（帧率、显示点按、隐藏桌面图标、立即开始录音）。
    /// 保存位置和截图同一个（没选过时录屏默认在「视频」里，同系统的截图工具，MAC-DIFF.md）。
    /// </summary>
    private void BuildRecord()
    {
        if (_subpage == SettingsIndex.Advanced)
        {
            BuildRecordAdvanced();
            return;
        }

        AddHeader(PageHeader("record"));
        AddFeatureToggle(Feature.Recording);

        // 录屏（Win10 关不掉系统画的黄框，PLAN-v27 W3：说一句在组标题的 ⓘ 里，免得以为被监控）
        var win10 = WindowsVersions.ShowsCaptureBorder(Environment.OSVersion.Version);
        // 组标题是名词（mac record.noun.screen / audio：英文 Screen Recording / Audio Recording，不是动词的 Record Screen）
        _content.Children.Add(SettingsUi.Section(L10n.Id("record.noun.screen", "录屏"), null, win10
            ? T("Windows 10 上录屏时，录的那块屏幕外面会有一圈黄框，是系统画的，录出来的视频里没有。")
            : null));
        // 左边那句随选项换（mac RecordTab.sharpnessCaption，设置焕新 A5）
        static string SharpnessNote(bool standard) => standard ? T("标准：文件小一半，小字糊一些") : T("和屏幕一样清楚，文件大一些");
        Border? sharpness = null;
        sharpness = Anchor("record.sharpness", AddSegmented(T("清晰度"), SharpnessNote(SettingsService.Current.RecordSharpness == "standard"), new[] { T("原始"), T("标准") },
            SettingsService.Current.RecordSharpness == "standard" ? 1 : 0,
            index =>
            {
                SettingsService.Current.RecordSharpness = index == 1 ? "standard" : "original";
                SettingsService.Save();
                if (sharpness is not null)
                {
                    SettingsUi.SetDescription(sharpness, SharpnessNote(index == 1));
                }
            }, T("标准清晰度把画面长边缩到 1920，大屏、高分屏上文件小一半多。录好的也可以在角落的卡上点「压缩」另存一份小的。")));
        // 录成 GIF 和右键「转成 GIF」共用（PLAN-v76，mac RecordTab record.gifSize）：左边那句随选项换
        Border? gifSize = null;
        gifSize = Anchor("record.gifSize", AddSegmented(T("GIF 大小"), GifRules.Caption(GifService.Size),
            Enum.GetValues<GifSize>().Select(size => GifRules.Title(size)).ToArray(), (int)GifService.Size,
            index =>
            {
                SettingsService.Current.RecordGifSize = GifRules.Key((GifSize)index);
                SettingsService.Save();
                if (gifSize is not null)
                {
                    SettingsUi.SetDescription(gifSize, GifRules.Caption((GifSize)index));
                }
            }, T("录成 GIF 和「转成 GIF」都用它。右键录屏的缩略图选「转成 GIF」，也能换一档再转一份。GIF 最长 1 分钟。")));
        var countdowns = new[] { 0, 3, 5 };
        Anchor("record.countdown", AddCombo(T("开始前倒数"), string.Empty, new[] { T("不倒数"), T("3 秒"), T("5 秒") },
            Math.Max(0, Array.IndexOf(countdowns, SettingsService.Current.RecordCountdown)),
            index =>
            {
                SettingsService.Current.RecordCountdown = countdowns[index];
                SettingsService.Save();
            }));
        Anchor("record.cursor", AddToggle(T("显示光标"), string.Empty,
            SettingsService.Current.RecordCursor,
            value =>
            {
                SettingsService.Current.RecordCursor = value;
                SettingsService.Save();
            }));
        // 显示按键、显示按键时（PLAN-v44，同 mac 44d44fe1：从「高级」挪到显示光标下面；开关只有 Windows 有，mac 是录制条上的按钮）
        Border? keysMode = null;
        // 登记 id 同 mac：mac 的 record.keysShown 是「显示按键时」那一行；Windows 独有的开关叫 record.showKeys
        Anchor("record.showKeys", AddToggle(T("显示按键"), T("按下的键在画面底部显示成胶囊"),
            SettingsService.Current.RecordKeys,
            value =>
            {
                SettingsService.Current.RecordKeys = value;
                SettingsService.Save();
                if (keysMode is not null)
                {
                    SetCardEnabled(keysMode, value);
                }
            }));
        keysMode = Anchor("record.keysShown", AddSegmented(T("显示按键时"), string.Empty, new[] { T("全部按键"), T("只显示快捷键") },
            SettingsService.Current.RecordKeysShortcutsOnly ? 1 : 0,
            index =>
            {
                SettingsService.Current.RecordKeysShortcutsOnly = index == 1;
                SettingsService.Save();
            }, T("全部按键会把打的字也录进去；只显示快捷键：带 Ctrl、Alt、Win 的组合键、Esc 和 F 键才进画面，打字不显示。")));
        SetCardEnabled(keysMode, SettingsService.Current.RecordKeys);
        Anchor("record.systemSound", AddToggle(T("系统声音"), T("录默认输出设备的声音"),
            SettingsService.Current.RecordSystemSound,
            value =>
            {
                SettingsService.Current.RecordSystemSound = value;
                SettingsService.Save();
            }, T("关掉只录麦克风，或者只有画面。")));
        Anchor("record.microphone", AddToggle(T("麦克风"), T("和系统声音混成一条音轨"),
            SettingsService.Current.RecordMicrophone,
            value =>
            {
                SettingsService.Current.RecordMicrophone = value;
                SettingsService.Save();
            }, T("第一次录麦克风时，要在 设置 › 隐私和安全性 › 麦克风 里允许桌面应用。")));

        _content.Children.Add(SettingsUi.Section(L10n.Id("record.noun.audio", "录音")));
        var sources = new[] { "microphone", "system", "both" };
        Anchor("record.audioSource", AddCard(Thumbnails.Row(T("来源"), Thumbnails.NoCaption,
            T("和录屏的声音分开设。麦克风用不了（设置 › 隐私和安全性 › 麦克风 里关着）时改成录系统声音。只录麦克风时锁屏照录，录了系统声音的锁屏会停。"),
            new[] { T("麦克风"), T("系统声音"), T("两者") },
            index => Thumbnails.AudioSource(sources[index]),
            Math.Max(0, Array.IndexOf(sources, SettingsService.Current.AudioSource)),
            index =>
            {
                SettingsService.Current.AudioSource = sources[index];
                SettingsService.Save();
            })));

        // 保存到、录哪个麦克风（PLAN-v44，同 mac 44d44fe1：挪到录屏、录音两节下面）。和截图的「快速保存到」是同一个文件夹（mac 同一个偏好、同一行）
        _content.Children.Add(Ungated(new Border { Height = 8 }));
        _content.Children.Add(Ungated(Anchor("record.saveFolder", SaveFolderRow(
            T("保存到"),
            string.IsNullOrWhiteSpace(SettingsService.Current.ScreenshotSaveFolder) ? RecordingHost.DefaultFolder : ScreenshotOutput.SaveFolder,
            SaveFolderNote(recording: true),
            T("文件名是「录屏 日期 时间.mp4」「录音 日期 时间.m4a」。和截图的「快速保存到」是同一个；没选过时录屏、录音存到「视频」里的「Screen Recordings」，截图存到系统的「屏幕截图」文件夹。")))));
        // 升级上来的：以前在这一页单独选过录屏文件夹的，录屏、录音照旧存那里，这一行看得见、点一下改成跟上面同一个（不悄悄丢掉那个文件夹）
        if (!string.IsNullOrWhiteSpace(SettingsService.Current.RecordDirectory))
        {
            var separate = SettingsService.Current.RecordDirectory!;
            var controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
            controls.Children.Add(FolderLabel(T("录屏、录音另存在"), separate));
            var merge = new Button { Content = T("改存到上面") };
            AutomationProperties.SetName(merge, T("录屏、录音也存到「保存到」那个文件夹"));
            merge.Click += (_, _) =>
            {
                SettingsService.Current.RecordDirectory = null;
                SettingsService.Save();
                BuildPage(_currentPage);
            };
            controls.Children.Add(merge);
            _content.Children.Add(Ungated(Anchor("record.separateFolder", SettingsUi.Card(T("录屏、录音另存在"), T("以前单独选的文件夹，录屏、录音现在还存这里"), controls))));
        }

        AddMicrophoneDeviceRow();

        _content.Children.Add(new Border { Height = 8 });
        Anchor("record.keys", AddShortcutsRow("record", T("录屏和录音的按键"),
            T("Enter 开始，再按一次快捷键停止"), T("框选和截图一样，双击选区也开始，Esc 取消。")));
        AddAdvancedRow("record");
    }

    /// <summary>设置 › 录制 › 高级：帧率、显示点按、隐藏桌面图标、按快捷键后立即开始录音（显示按键那两行 PLAN-v44 挪到页上「显示光标」下面）。</summary>
    private void BuildRecordAdvanced()
    {
        AddAdvancedHeader("record");
        // 分两组「录屏」「录音」（mac RecordTab 的「高级…」）；Windows 独有的显示点按、隐藏桌面图标归录屏
        _content.Children.Add(SettingsUi.Section(L10n.Id("record.noun.screen", "录屏")));
        Anchor("record.frameRate", AddSegmented(T("帧率"), string.Empty,
            new[] { "30 fps", "60 fps" },
            SettingsService.Current.RecordFps >= 60 ? 1 : 0,
            index =>
            {
                SettingsService.Current.RecordFps = index == 1 ? 60 : 30;
                SettingsService.Save();
            }, T("60 fps 更顺，文件大约大一半；大屏上可能录不满 60。")));
        Anchor("record.clicks", AddToggle(T("显示点按"), T("画面里画一个圈"),
            SettingsService.Current.RecordClicks,
            value =>
            {
                SettingsService.Current.RecordClicks = value;
                SettingsService.Save();
            }, T("左键粉色、右键蓝色。")));
        AddHideDesktopIconsToggle("record.hideDesktop");
        _content.Children.Add(SettingsUi.Section(L10n.Id("record.noun.audio", "录音")));
        Anchor("record.startsImmediately", AddToggle(T("按快捷键后立即开始录音"), T("关着时先出录音控制条"),
            SettingsService.Current.RecordInstantStart,
            value =>
            {
                SettingsService.Current.RecordInstantStart = value;
                SettingsService.Save();
            }, T("按快捷键（或点托盘、启动器里的「录音」）先在屏幕底部打开录音控制条，点「开始」或再按一次才开始录。")));
    }

    /// <summary>
    /// 「快速保存到」「保存到」那一行（mac SaveDirectoryRow：截图页、录制页是同一个设置 ScreenshotSaveFolder、同一行）：文件夹图标 + 资源管理器里的名字
    /// （悬停看完整路径）+ 选过时「恢复默认」+「更改…」。folder 是这一页此刻显示的位置（没选过时截图、录制各有各的系统默认位置）。
    /// </summary>
    private Border SaveFolderRow(string title, string folder, string detail, string info)
    {
        var controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        controls.Children.Add(FolderLabel(title, folder));
        if (!string.IsNullOrWhiteSpace(SettingsService.Current.ScreenshotSaveFolder))
        {
            var reset = new HyperlinkButton { Content = T("恢复默认"), VerticalAlignment = VerticalAlignment.Center };
            SettingsUi.PressText(reset);
            ToolTipService.SetToolTip(reset, T("换回系统截图、录屏的文件夹"));
            reset.Click += (_, _) =>
            {
                SettingsService.Current.ScreenshotSaveFolder = null;
                SettingsService.Save();
                BuildPage(_currentPage);
            };
            controls.Children.Add(reset);
        }

        var change = new Button { Content = T("更改…") };
        AutomationProperties.SetName(change, T("更改{0}的文件夹", title));
        change.Click += async (_, _) =>
        {
            try
            {
                var picker = new FolderPicker(AppWindow.Id);
                var result = await picker.PickSingleFolderAsync();
                if (result is not null && !string.IsNullOrEmpty(result.Path))
                {
                    SettingsService.Current.ScreenshotSaveFolder = result.Path;
                    SettingsService.Save();
                    BuildPage(_currentPage);
                }
            }
            catch (Exception ex)
            {
                Log.Error("settings.folder-picker-failed", ex);
                NoticeHost.Show(T("没能选择文件夹"), ErrorText.For(ex), NoticeTone.Error);
            }
        };
        controls.Children.Add(change);
        return SettingsUi.Card(title, detail, controls, info: info);
    }

    /// <summary>文件夹图标 + 资源管理器里的名字（最宽 200，悬停看完整路径）。</summary>
    private static FrameworkElement FolderLabel(string title, string folder)
    {
        var name = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        name.Children.Add(new FontIcon { Glyph = Glyphs.OpenFolder, FontSize = 14, Foreground = Theme.SecondaryText() });
        name.Children.Add(new TextBlock
        {
            Text = ShellIcons.DisplayName(folder),
            MaxWidth = 200,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Foreground = Theme.SecondaryText(),
        });
        ToolTipService.SetToolTip(name, folder);
        AutomationProperties.SetName(name, T("{0}：{1}", title, folder));
        return name;
    }

    /// <summary>
    /// 截图「快速保存到」、录制「保存到」的副标题（同一个文件夹，mac「录屏、录音也存这里」「和截图的「快速保存到」是同一个」）。
    /// 没选过时两边的系统默认位置不一样（截图在「屏幕截图」，录屏、录音在「视频 › Screen Recordings」，同系统的截图工具），说成「选了以后…」；
    /// 以前在录制页单独选过录屏文件夹的（RecordDirectory），截图页写出录屏、录音存在哪，录制页下面另有一行能改过来。
    /// </summary>
    private static string SaveFolderNote(bool recording)
    {
        var settings = SettingsService.Current;
        if (!recording && !string.IsNullOrWhiteSpace(settings.RecordDirectory))
        {
            return T("录屏、录音另存在「{0}」，在录制页能改", ShellIcons.DisplayName(settings.RecordDirectory!));
        }

        var chosen = !string.IsNullOrWhiteSpace(settings.ScreenshotSaveFolder);
        return (recording, chosen) switch
        {
            (false, true) => T("录屏、录音也存这里"),
            (false, false) => T("选了以后录屏、录音也存这里"),
            (true, true) => T("和截图的「快速保存到」是同一个"),
            _ => T("选了以后截图也存这里"),
        };
    }

    /// <summary>
    /// 上限类下拉框（保留天数、占用）：换到会删掉东西的那一档先弹确认，取消就回原值；不会删的照旧直接生效
    /// （第四轮体检 E4，mac ClipboardTab.limited）。preview 干跑新值：会删几条、确认的标题和那句说明。
    /// </summary>
    private ComboBox LimitCombo(
        string[] items, int selected, string automationName,
        Func<int, (int Count, string Title, string Warning)> preview, Action<int> apply)
    {
        var current = Math.Clamp(selected, 0, Math.Max(0, items.Length - 1));
        var reverting = false;
        var combo = SettingsUi.Combo(items, current, _ => { }, automationName);
        combo.SelectionChanged += async (_, _) =>
        {
            var index = combo.SelectedIndex;
            if (reverting || index < 0 || index == current)
            {
                return;
            }

            var (count, title, warning) = preview(index);
            if (count > 0)
            {
                var dialog = new ContentDialog
                {
                    RequestedTheme = Theme.ElementTheme,
                    Title = title,
                    Content = new TextBlock { Text = warning, TextWrapping = TextWrapping.Wrap, MaxWidth = 420 },
                    PrimaryButtonText = T("删除"),
                    CloseButtonText = T("取消"),
                    DefaultButton = ContentDialogButton.Close,
                    XamlRoot = _content.XamlRoot,
                };
                if (await dialog.ShowAsync() != ContentDialogResult.Primary)
                {
                    reverting = true;
                    combo.SelectedIndex = current;
                    reverting = false;
                    return;
                }
            }

            current = index;
            apply(index);
        };
        return combo;
    }

    private static (int Count, string Title, string Warning) ClipboardPrune(
        ClipboardService service, RetentionLimits limits, string title)
    {
        var (items, images) = service.Store.PruneCount(limits);
        return (items, title, Retention.PruneWarning(items, images));
    }

    private static (int Count, string Title, string Warning) ShotHistoryPrune(int days, int megabytes, string title)
    {
        var count = ShotHistory.Instance?.PruneCount(days, megabytes) ?? 0;
        return (count, title, T("会删掉 {0} 条截图历史，连同留着的原图；已经存到文件夹里的文件不动。", count));
    }

    private void ReportCleanup(int removed)
    {
        if (removed > 0)
        {
            NoticeHost.ShowWith(T("已按新上限清理"), T("删了 {0} 条旧记录", removed), NoticeTone.Normal, Glyphs.Delete, null);
        }
    }

    /// <summary>快捷键页每一行的卡（录制时原地改那一行的橙字，不重建页：重建会把焦点从录制框上拿走，按键就收不到了）。</summary>
    private Dictionary<string, Border> _hotKeyCards => _page.HotKeyCards;

    /// <summary>每一行的录制框（录制时原地换成「按下快捷键」）。</summary>
    private Dictionary<string, Button> _hotKeyBoxes => _page.HotKeyBoxes;

    /// <summary>每个录制框右边的 ⓧ（ShowBinding 跟着录没录、有没有键换）。</summary>
    private Dictionary<string, Button> _hotKeyClears => _page.HotKeyClears;

    /// <summary>快捷键页此刻看的是哪一类（顶上那排分段）；换到别的页再回来还是它。</summary>
    private HotKeyKind _hotKeyKind = HotKeyKind.Text;

    /// <summary>
    /// 设置 › 快捷键（照 mac HotkeysTab）：顶上一排分段分四类（PLAN-v53，Core HotKeyKinds），每一类里按 剪贴板与启动器 / 翻译 / 截图与录制… 分组
    /// （只列开着的功能），每行 = 家族色块 + 动作名（出问题、录制时的提示用橙字写在下面）+ 输入框样子的录制框（点一下录，✕ 清除，右键「恢复默认」）。
    /// 「截图与录制」下面接「截图时」两组；「通用」是打开主界面、自己加的、全屏游戏时停用、面板里的按键（页脚「全部恢复默认」）、鼠标按键、按应用停用。
    /// 先建前两组，剩下的全局快捷键、截图时的键、别的设置分开补：几十个录制框一次建出来要卡一下。
    /// </summary>
    private void BuildHotKeys()
    {
        var sections = VisibleHotKeySections().ToList();
        var kinds = HotKeyKinds.Shown(sections.Select(section => section.Kind), Features.IsOn(Feature.Screenshot));
        if (!kinds.Contains(_hotKeyKind))
        {
            _hotKeyKind = kinds[0];
        }

        var segments = SettingsUi.Segmented(kinds.Select(HotKeyKinds.Title).ToArray(), kinds.IndexOf(_hotKeyKind), index => PickHotKeyKind(kinds[index]), T("分类"), nextFrame: true);
        segments.HorizontalAlignment = HorizontalAlignment.Center;
        AddHeader(segments);

        var shown = sections.Where(section => section.Kind == _hotKeyKind).ToList();
        foreach (var section in shown.Take(2))
        {
            AddHotKeySection(section.Title, section.Actions);
        }

        if (shown.Count > 2)
        {
            Later(() =>
            {
                foreach (var section in shown.Skip(2))
                {
                    AddHotKeySection(section.Title, section.Actions);
                }
            });
        }

        switch (_hotKeyKind)
        {
            case HotKeyKind.Capture:
                BuildShotKeys();
                break;
            case HotKeyKind.General:
                Later(BuildHotKeyOptions);
                break;
        }
    }

    /// <summary>一组全局快捷键：组标题（功能页「快捷键 ›」过来时滚到它、描一圈，见 OpenHotKey）+ 一行一个动作。</summary>
    private void AddHotKeySection(string title, IEnumerable<string> actions)
    {
        var header = (FrameworkElement)SettingsUi.Section(title);
        _content.Children.Add(header);
        foreach (var action in actions)
        {
            _hotKeySections[action] = header;
            if (SettingsDefaults.Find(action) is { } definition)
            {
                var row = HotKeyRow(definition);
                _content.Children.Add(action == HotKeyActions.PinsClose ? Anchor("hotkeys.pinsClose", row) : row);
            }
        }
    }

    /// <summary>「通用」那一类在打开主界面下面的几组（先后同 mac HotkeysTab.generalSections，REVIEW R90）。</summary>
    private void BuildHotKeyOptions()
    {
        // 自己加的（PLAN-v69，.NewLaunch.cs）
        AddCustomHotKeys();
        // 全屏游戏时停用快捷键（Windows 独有，默认开）：单独一组、没有组标题，同 mac「输密码时加按 ⌃」那个位置
        _content.Children.Add(new Border { Height = 8 });
        Anchor("hotkeys.fullscreen", AddToggle(T("全屏游戏时停用快捷键"), T("独占全屏的游戏和演示模式里不响应"),
            SettingsService.Current.HotKeyBlockFullscreen,
            isOn =>
            {
                SettingsService.Current.HotKeyBlockFullscreen = isOn;
                SettingsService.Save();
            }, T("全屏看视频、F11 的网页不算。无边框全屏的游戏认不出来，要的话加进下面「在这些应用里停用」的名单。")));
        _content.Children.Add(new Border { Height = 8 });
        Anchor("hotkeys.panels", AddShortcutsRow(null, T("面板里的按键"), T("剪贴板、启动器、翻译浮窗和截图里按什么键，都在速查表里")));
        // 页脚左边是说明，右边「全部恢复默认」（管整页，PLAN-v29 G9，.ShotKeys.cs；mac 页脚那行右边的强调色链接，一直能点），截图关着也在
        AddResetAllHotKeys(T("点录制框后按下新组合；Esc 取消，Backspace 或 Delete 清除，右键可恢复默认。至少带 Ctrl 或 Alt，或者单独一个 F1–F24；也可以连按两下 Ctrl、Alt 或 Shift。"));
        // 鼠标按键（PLAN-v56，.MouseButtons.cs；mac 在「面板里的按键」和按应用停用之间）
        BuildMouseButtons();
        BuildHotKeyBlocks();
    }

    /// <summary>点了顶上的一段：换一类，从顶上看起、分批重新建（mac .id(shown)）。用 ←→ 换的，焦点留在新的那一排上。</summary>
    private void PickHotKeyKind(HotKeyKind kind)
    {
        var keyboard = _content.XamlRoot is { } root && FocusManager.GetFocusedElement(root) is Control { FocusState: FocusState.Keyboard };
        ShowHotKeyKind(kind);
        BuildPage("hotkeys");
        if (_pinned.Children.OfType<Border>().FirstOrDefault() is { } segments)
        {
            // 晚一拍：刚放进去的还拿不到焦点
            DispatcherQueue.TryEnqueue(() => SettingsUi.FocusSegment(segments, keyboard ? FocusState.Keyboard : FocusState.Programmatic));
        }
    }

    /// <summary>快捷键页换到这一类（还没建）：放着的那一页、正摆着的那一页是别的类，都算换了一页。</summary>
    private void ShowHotKeyKind(HotKeyKind kind)
    {
        if (_hotKeyKind == kind)
        {
            return;
        }

        _hotKeyKind = kind;
        DropParked();
        if (_builtPage == "hotkeys")
        {
            _builtPage = null;
        }
    }

    /// <summary>快捷键页每个动作所在的那一节的节标题（OpenHotKey 描它）。</summary>
    private Dictionary<string, FrameworkElement> _hotKeySections => _page.HotKeySections;

    /// <summary>
    /// 快捷键的分组（同 mac HotKeyAction.sections，和托盘菜单、速查表同名同序）：关着的功能的动作去掉、空了的节去掉；
    /// 两个功能合一节的只剩一个功能时，节标题换成它的名字。表里漏掉的新动作排进最后一节，免得加了动作这一页看不到。
    /// Kind：归快捷键页顶上哪一类，看它原本打头那个动作的功能（mac sectionLead：片段在「剪贴板与启动器」里，跟着剪贴板归文字与搜索）。
    /// </summary>
    private static IEnumerable<(string Title, List<string> Actions, HotKeyKind Kind)> VisibleHotKeySections()
    {
        var sections = new List<(string Title, List<string> Actions)>
        {
            // 片段（PLAN-v29 C1）跟剪贴板挨着；三个都开着时节名照旧
            // 粘贴下一条（PLAN-v40 R201）紧跟剪贴板
            (T("剪贴板与启动器"), new List<string> { HotKeyActions.Clipboard, HotKeyActions.PasteNext, HotKeyActions.Snippets, HotKeyActions.Launcher }),
            (T("翻译"), new List<string>
            {
                HotKeyActions.SelectionTranslate, HotKeyActions.InputTranslate, HotKeyActions.TranslateReplace,
                HotKeyActions.ScreenshotTranslate,
            }),
            (T("截图与录制"), new List<string>
            {
                HotKeyActions.Screenshot, HotKeyActions.ScreenshotLast, HotKeyActions.DelayedScreenshot, HotKeyActions.ScrollScreenshot, HotKeyActions.Ocr,
                HotKeyActions.PickColor, HotKeyActions.Record, HotKeyActions.Audio, HotKeyActions.RecordPause, HotKeyActions.PinClipboard,
                HotKeyActions.ShotHistory, HotKeyActions.Clothesline, HotKeyActions.PinsToggle, HotKeyActions.PinsClose,
            }),
            // 便签（PLAN-v13）：三项同名同序（同 mac 那一节、托盘、速查表）。
            (T("便签"), new List<string>
            {
                HotKeyActions.NoteCapture, HotKeyActions.NoteNew, HotKeyActions.NoteAll, HotKeyActions.NoteDeck,
                HotKeyActions.NoteFromSelection,
            }),
            // 提醒、状态屏各一节（同 mac，原来掉进兜底、追加在截图与录制最后，REVIEW R90）
            (T("提醒"), new List<string> { HotKeyActions.ReminderNew }),
            (T("状态屏"), new List<string> { HotKeyActions.StatusScreen }),
            // 窗口切换器、窗口布局（插件，PLAN-v55）：添加了才出
            (T("窗口切换器"), new List<string> { HotKeyActions.WindowSwitcher, HotKeyActions.WindowSwitcherApp, HotKeyActions.WindowSwitcherScreen }),
            // 保持唤醒（插件，PLAN-v20 K1）：添加了才出（Features.IsOnFor）
            (T("保持唤醒"), new List<string> { HotKeyActions.KeepAwake }),
            // App 快捷键（插件，PLAN-v32）：添加了才出
            (T("App 快捷键"), new List<string> { HotKeyActions.AppShortcuts }),
            (T("窗口布局"), WindowLayoutActions.Ids.ToList()),
            // 刘海岛（插件，PLAN-v61）
            (T("刘海岛"), new List<string> { HotKeyActions.Island }),
            // 主界面（PLAN-v10 §5）：不归哪个功能、一直在（同 mac 那一节）。
            (T("主界面"), new List<string> { HotKeyActions.Home }),
        };
        var known = sections.SelectMany(section => section.Actions).ToHashSet();
        // 没归进哪一节的（以后新加的动作）先放进「截图与录制」。
        sections[2].Actions.AddRange(SettingsDefaults.DefaultHotKeys
            .Select(definition => definition.Action)
            .Where(action => !known.Contains(action)));
        foreach (var (title, actions) in sections)
        {
            var visible = actions.Where(Features.IsOnFor).ToList();
            if (visible.Count == 0)
            {
                continue;
            }

            // 只剩一个功能时是它的名字；三个合一节的关掉一个时剩下两个连起来（「片段与启动器」，PLAN-v29 C1）
            var owners = actions.Select(Features.ForHotKey).Distinct().Select(Features.Title).ToList();
            var left = visible.Select(Features.ForHotKey).Distinct().Select(Features.Title).ToList();
            // 「打开主界面」不归哪个功能
            var page = actions[0] == HotKeyActions.Home ? null
                : Pages.FirstOrDefault(entry => Features.ForPage(entry.Tag) == Features.ForHotKey(actions[0])).Tag;
            yield return (HotKeyRules.SectionTitle(title, owners, left), visible, HotKeyKinds.Of(page));
        }
    }

    private Border HotKeyRow(HotKeyDefault definition)
    {
        var action = definition.Action;
        // 看真正用的（插件的默认键让给了别处时当没设，PLAN-v55）
        var binding = SettingsDefaults.EffectiveBinding(SettingsService.Current, action);
        var failure = binding.VirtualKey == 0 ? null : ShellRuntime.Instance?.HotKeys.FailureFor(action);
        var restore = new MenuFlyoutItem
        {
            Text = T("恢复默认"),
            // 默认键让给了别处的也能点：点了说被谁占着（RestoreHotKey）
            IsEnabled = binding.VirtualKey != definition.VirtualKey || binding.Modifiers != definition.Modifiers,
        };
        restore.Click += (_, _) => RestoreHotKey(action);
        // 「清除」也在右键菜单里（PLAN-v23 H7，mac contextMenu 两项）
        var clear = new MenuFlyoutItem { Text = T("清除"), IsEnabled = binding.VirtualKey != 0 };
        clear.Click += (_, _) => ClearHotKey(action);
        var recorder = RecorderBox(action, T("点一下后按新的组合；右键可恢复默认"), restore, clear);
        // 连按两下 Alt / Shift 的副作用、Ctrl+空格 占了输入法的切换，写在那一行下面（PLAN-v18 D6、issue #66）
        var hint = HotKeyRules.Hint(binding.VirtualKey, binding.Modifiers);
        // 要多说一句的（mac HotKeyAction.rowNote）：「粘贴下一条」什么时候用得着（PLAN-v40 R201）
        var note = action == HotKeyActions.PasteNext ? T("剪贴板 Ctrl+K「排成队列」后按它粘下一条；平时直接按 Ctrl+V 就会自动换下一条") : null;
        var card = SettingsUi.Card(
            SettingsDefaults.RowTitleShown(action), failure ?? hint ?? note ?? string.Empty, recorder, leading: HotKeyTile(action), problem: failure is not null);
        _hotKeyCards[action] = card;
        if (failure is not null)
        {
            _page.FailedKeys.Add(action);
        }

        // 右键「在主界面显示」（mac HotKeyRow contextMenu，issue #60）：主界面里列的动作才有；读写同 设置 › 通用 › 主界面 那张表（HomeHidden）。
        // 点在录制框上出录制框自己的菜单（恢复默认、清除）
        if (!HomeLayout.Unlisted.Contains(action))
        {
            var home = new ToggleMenuFlyoutItem { Text = T("在主界面显示") };
            home.Click += (_, _) =>
            {
                var settings = SettingsService.Current;
                var hidden = HomeLayout.Ids(settings.HomeHidden).ToHashSet(StringComparer.Ordinal);
                settings.HomeHidden = HomeLayout.HiddenText(HomeLayout.Hiding(hidden, action, !home.IsChecked));
                SettingsService.Save();
            };
            var menu = new MenuFlyout { Items = { home } };
            // 打开时现读（主界面那一页、主界面自己的右键都能改它）
            menu.Opening += (_, _) => home.IsChecked = !HomeLayout.Ids(SettingsService.Current.HomeHidden).Contains(action);
            card.ContextFlyout = menu;
        }

        return card;
    }

    /// <summary>快捷键页一行行尾的录制框和它右边的 ⓧ；menu 是右键里的几项。</summary>
    private Grid RecorderBox(string action, string help, params MenuFlyoutItem[] menu)
    {
        var box = new Button
        {
            MinWidth = 180,
            MinHeight = 32,
            Padding = new Thickness(10, 2, 30, 2),
            HorizontalContentAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
        };
        WireRecorder(box, action);
        var flyout = new MenuFlyout();
        foreach (var item in menu)
        {
            flyout.Items.Add(item);
        }

        box.ContextFlyout = flyout;
        AutomationProperties.SetHelpText(box, help);

        var clear = new Button
        {
            Content = new FontIcon { Glyph = Glyphs.Close, FontSize = 10 },
            Padding = new Thickness(6),
            Margin = new Thickness(0, 0, 3, 0),
            MinWidth = 0,
            MinHeight = 0,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Background = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(0),
        };
        AddClearButton(box, clear, action);
        return new Grid { VerticalAlignment = VerticalAlignment.Center, Children = { box, clear } };
    }

    /// <summary>录制框的点按（快捷键页、鼠标按键、启动器的命令表共用）：点一下开始录、录着再点一下不录了；焦点去了别处也不录了。</summary>
    private void WireRecorder(Button box, string action)
    {
        _hotKeyBoxes[action] = box;
        // 录着时再点一下 = 不录了（mac HotKeyRecorder.toggle）。空格 / Enter 也会触发 Click，那是在录的键：只认按下时就录着的那一下鼠标
        var stops = false;
        box.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, _) => stops = _recordingAction == action), handledEventsToo: true);
        box.Click += (_, _) =>
        {
            if (_recordingAction != action)
            {
                BeginRecording(action);
            }
            else if (stops)
            {
                StopRecording(action, null);
            }

            stops = false;
        };
        // 焦点去了别处 = 不录了（mac 录制框失去焦点时同样取消）；点在拿不到焦点的地方（行、空白）见 StopRecordingAt
        box.LostFocus += (_, _) =>
        {
            if (_recordingAction == action)
            {
                StopRecording(action, null);
            }
        };
    }

    /// <summary>
    /// 录着时左键点了别处就不录了、原来的键还在（mac HotKeyRecorder，2027-01-01）：点在说明文字、空白、别的行上焦点不一定离开录制框，
    /// 原来接着录，接下来打的字全被当成快捷键吞掉。录制框自己、它的 ⓧ 和「改给这个」由它们自己管。
    /// </summary>
    private void StopRecordingAt(DependencyObject? source)
    {
        if (_recordingAction is not { } action)
        {
            return;
        }

        var box = _hotKeyBoxes.GetValueOrDefault(action);
        var clear = _hotKeyClears.GetValueOrDefault(action);
        for (var node = source; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (ReferenceEquals(node, box) || ReferenceEquals(node, clear) || node is HyperlinkButton { Name: SettingsUi.ReassignName })
            {
                return;
            }
        }

        StopRecording(action, null);
    }

    /// <summary>录制框里显示的：录着时「按下快捷键」（强调色边），平时是键帽 / 未设置。</summary>
    private void ShowBinding(Button box, string action)
    {
        if (action == MouseAdd)
        {
            ShowMouseAdd();
            return;
        }

        // 鼠标键发送的快捷键（PLAN-v56）
        (string Name, string Shortcut)? mouse = IsMouse(action) ? MouseKeys(action) : null;
        var shot = IsShot(action) ? ShotKeys.Find(ShotId(action)) : null;
        var command = IsCommand(action) ? CommandId(action) : null;
        var name = mouse?.Name ?? (shot is null ? null : T(shot.Title)) ?? (command is null ? null : LauncherCommandKeys.TitleOf(command)) ?? SettingsDefaults.RowTitleShown(action);
        var shortcut = mouse?.Shortcut ?? (shot is not null
            ? ShotKeys.Current(shot.Id, SettingsService.Current.ScreenshotKeys)?.Display ?? "未设置"
            : command is not null
                ? CommandHotKey(command) ?? "未设置"
                : HotKeyManager.FormatFor(action));
        var recording = _recordingAction == action;
        // ⓧ：录着时 = 取消录制，有键时 = 清除，都不是时不出（PLAN-v23 H6，mac 录制框右边那颗）
        if (_hotKeyClears.TryGetValue(action, out var clear))
        {
            clear.Visibility = recording || shortcut != "未设置" ? Visibility.Visible : Visibility.Collapsed;
            var tip = recording ? T("取消录制（Esc）") : T("清除");
            ToolTipService.SetToolTip(clear, tip);
            AutomationProperties.SetName(clear, recording ? T("取消录制「{0}」的快捷键", name) : T("清除「{0}」的快捷键", name));
        }

        if (recording)
        {
            // 录着：强调色「按下快捷键…」，按住的修饰键实时变成键帽（OnRecordKeyDown 里换，PLAN-v23 H4 H5）
            box.Content = new TextBlock { Text = T("按下快捷键…"), Foreground = new SolidColorBrush(Theme.AccentColor) };
            box.BorderBrush = new SolidColorBrush(Theme.AccentColor);
            AutomationProperties.SetName(box, T("正在录「{0}」的快捷键：按下新组合，Esc 取消", name));
            return;
        }

        // 没设：灰的占位「按下快捷键」（mac 同），不是一枚「未设置」
        box.Content = shortcut == "未设置"
            ? new TextBlock { Text = T("按下快捷键"), Foreground = Theme.TertiaryText() }
            : SettingsUi.KeyCaps(shortcut);
        box.ClearValue(Control.BorderBrushProperty);
        AutomationProperties.SetName(box, T("{0}：{1}", name, shortcut == "未设置" ? T("未设置") : shortcut));
    }

    /// <summary>录制框右边的 ⓧ：不拿焦点（点它时录制框不先失焦、不先停录），录着时取消、平时清除。</summary>
    private void AddClearButton(Button box, Button clear, string action)
    {
        clear.IsTabStop = false;
        clear.AllowFocusOnInteraction = false;
        clear.Click += (_, _) =>
        {
            if (_recordingAction == action)
            {
                StopRecording(action, null);
            }
            else
            {
                ClearHotKey(action);
            }
        };
        _hotKeyClears[action] = clear;
        ShowBinding(box, action);
    }

    /// <summary>录制按住的修饰键（「Ctrl+Alt」；一个都没按是空串）。</summary>
    private static string HeldModifiers()
    {
        var names = new List<string>();
        if (IsDown(VirtualKey.Control)) names.Add("Ctrl");
        if (IsDown(VirtualKey.Menu)) names.Add("Alt");
        if (IsDown(VirtualKey.Shift)) names.Add("Shift");
        if (IsDown(VirtualKey.LeftWindows) || IsDown(VirtualKey.RightWindows)) names.Add("Win");
        return string.Join("+", names);
    }

    /// <summary>录着时框里跟着按住的修饰键：有就是键帽，松开了回到「按下快捷键…」。</summary>
    private void ShowHeld(string action)
    {
        if (_recordingAction != action || action == MouseAdd || !_hotKeyBoxes.TryGetValue(action, out var box))
        {
            return;
        }

        var held = HeldModifiers();
        box.Content = held.Length == 0
            ? new TextBlock { Text = T("按下快捷键…"), Foreground = new SolidColorBrush(Theme.AccentColor) }
            : SettingsUi.KeyCaps(held);
    }

    /// <summary>录完 / 清除 / 恢复默认后重建正看着的这一页（快捷键、启动器、窗口切换器）：焦点回到那一行的录制框（PLAN-v23 H9，mac 焦点留在录制框上）。</summary>
    private void RebuildKeepingRecorder(string action)
    {
        _reassign = null;
        var focused = _hotKeyBoxes.TryGetValue(action, out var old) && old.FocusState != FocusState.Unfocused;
        BuildPage(_currentPage);
        if (_hotKeyBoxes.TryGetValue(action, out var box))
        {
            box.Focus(focused ? FocusState.Keyboard : FocusState.Programmatic);
        }
    }

    private void BeginRecording(string action)
    {
        if (_recordingAction is { } previous && previous != action)
        {
            StopRecording(previous, null);
        }

        _recordingAction = action;
        _recordTaps.Interrupt(modifiersHeld: false);
        if (_hotKeyBoxes.TryGetValue(action, out var box))
        {
            ShowBinding(box, action);
        }

        SetHotKeyMessage(action, null);
    }

    private void StopRecording(string action, string? message)
    {
        if (_recordingAction == action)
        {
            _recordingAction = null;
        }

        if (_hotKeyBoxes.TryGetValue(action, out var box))
        {
            ShowBinding(box, action);
        }

        if (message is null && SettingsUi.IsMouseDown())
        {
            ClearMessageAfterClick(action);
            return;
        }

        SetHotKeyMessage(action, message);
    }

    /// <summary>等着收起橙字的那一行（ClearMessageAfterClick）。</summary>
    private string? _messageAction;

    private bool _messageReleased;

    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _messageTimer;

    /// <summary>
    /// 点别处停录时，橙字等这一下点完再收（mac HotKeyRecorder.afterClick，也是 80 毫秒一看）：按下那一刻就收的话，下面的行往上跳，
    /// 松手时指针已经不在按着的按钮上，这一下就白点了。看到松开后再等一拍，让那颗按钮先收到抬起。
    /// </summary>
    private void ClearMessageAfterClick(string action)
    {
        if (_messageAction is { } waiting && waiting != action)
        {
            SetHotKeyMessage(waiting, null);
        }

        _messageAction = action;
        _messageReleased = false;
        if (_messageTimer is null)
        {
            _messageTimer = DispatcherQueue.CreateTimer();
            _messageTimer.Interval = TimeSpan.FromMilliseconds(80);
            _messageTimer.Tick += (timer, _) =>
            {
                if (SettingsUi.IsMouseDown())
                {
                    return;
                }

                if (!_messageReleased)
                {
                    _messageReleased = true;
                    return;
                }

                timer.Stop();
                if (_messageAction is { } done)
                {
                    SetHotKeyMessage(done, null);
                }
            };
        }

        _messageTimer.Start();
    }

    /// <summary>
    /// 那一行下面的橙字：录制时的提示、这个组合不能用；null = 回到注册失败的原因（没有就收起）。
    /// reassign：撞了键时「改给这个」要做的事（PLAN-v73 R462，mac HotKeyNote.reassign）——橙字下面一颗，录着时按 Enter 也是它。
    /// </summary>
    private void SetHotKeyMessage(string action, string? message, Action? reassign = null)
    {
        if (_messageAction == action)
        {
            _messageAction = null;
            _messageTimer?.Stop();
        }

        if (reassign is not null)
        {
            _reassign = (action, reassign);
        }
        else if (_reassign?.Action == action)
        {
            _reassign = null;
        }

        // 命令和别名那张表里，橙字另写在行下面（PLAN-v18 L3，.LauncherCommands.cs）；快捷键页「自己加的」和别的行一样写在这一行里
        if (IsCommand(action) && _currentPage != "hotkeys")
        {
            SetCommandMessage(action, message);
            return;
        }

        if (!_hotKeyCards.TryGetValue(action, out var card))
        {
            return;
        }

        var text = message ?? (IsCommand(action) ? CustomHotKeyProblem(CommandId(action)) : IsShot(action) || SettingsDefaults.EffectiveBinding(SettingsService.Current, action).VirtualKey == 0
            ? null
            : ShellRuntime.Instance?.HotKeys.FailureFor(action));
        SettingsUi.SetDescription(card, text ?? string.Empty, problem: true);
        SettingsUi.SetReassign(card, reassign);
        Announce(action, message);
    }

    /// <summary>正写着「改给这个」的那一行和它要做的事。</summary>
    private (string Action, Action Take)? _reassign;

    /// <summary>撞了键：说和谁重复；能换的带上「改给这个」——清掉对方的，再照刚才那样做一遍（还和第三个撞着就接着说下一个）。</summary>
    private void SetHotKeyConflict(string action, HotKeyConflict conflict, Action again)
        => SetHotKeyMessage(action, conflict.Text, conflict.CanReassign ? () =>
        {
            if (conflict.Action is { } other)
            {
                SettingsDefaults.SetBinding(SettingsService.Current, other, new HotKeyBinding(0, HotKeyModifiers.None));
            }
            else if (conflict.Command is { } id)
            {
                DropCommandKey(id);
            }

            SettingsService.Save();
            RedrawBinding(conflict.Action ?? CommandPrefix + conflict.Command);
            Log.Info($"settings.hotkey-reassign from={(conflict.Command is null ? "global" : "command")}");
            // 没在录（右键「恢复默认」撞的）：热键现在就注册着，先放掉对方那个
            if (_recordingAction is null)
            {
                ShellRuntime.Instance?.HotKeys.RegisterAll(SettingsService.Current);
            }

            again();
        } : null);

    /// <summary>
    /// 「改给这个」清掉了对方的键：对方那一格就在这一页上的话当场重画（mac 每个录制框都听 center.generation）。接着又和第三个撞上时这一页不重建，
    /// 不画的话那一行一直写着已经没有了的键。
    /// </summary>
    private void RedrawBinding(string action)
    {
        if (_hotKeyBoxes.TryGetValue(action, out var box))
        {
            ShowBinding(box, action);
        }
    }

    /// <summary>录制被拒的橙字读屏看不到：主动播报一次（PLAN-v23 H10，mac AccessibilityNotification.Announcement）。</summary>
    private void Announce(string action, string? message)
    {
        if (message is { Length: > 0 } && _hotKeyBoxes.TryGetValue(action, out var box) &&
            Microsoft.UI.Xaml.Automation.Peers.FrameworkElementAutomationPeer.FromElement(box) is { } peer)
        {
            peer.RaiseNotificationEvent(
                Microsoft.UI.Xaml.Automation.Peers.AutomationNotificationKind.Other,
                Microsoft.UI.Xaml.Automation.Peers.AutomationNotificationProcessing.ImportantMostRecent,
                message,
                "kitty-hotkey-message");
        }
    }

    private void OnRecordKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (_recordingAction is not { } action)
        {
            return;
        }

        e.Handled = true;
        // 鼠标键发送的快捷键什么都收：带修饰键的 Esc 也算（Shift+Esc）
        if (e.Key == VirtualKey.Escape && !(IsMouse(action) && HeldModifiers().Length > 0))
        {
            StopRecording(action, null);
            return;
        }

        var key = (uint)e.Key;
        // 按住不放的自动连发不算新按的一下（mac guard !event.isARepeat）：会撞的组合按住时，橙字反复重写、读屏反复念。修饰键照收（只换框里的键帽）
        if (e.KeyStatus.WasKeyDown && !HotKeyRules.IsModifierKey(key))
        {
            return;
        }

        var modifiers = HotKeyModifiers.None;
        if (IsDown(VirtualKey.Control)) modifiers |= HotKeyModifiers.Control;
        if (IsDown(VirtualKey.Menu)) modifiers |= HotKeyModifiers.Alt;
        if (IsDown(VirtualKey.Shift)) modifiers |= HotKeyModifiers.Shift;
        if (IsDown(VirtualKey.LeftWindows) || IsDown(VirtualKey.RightWindows)) modifiers |= HotKeyModifiers.Win;
        // 写着「改给这个」时单按 Enter = 点它
        if (e.Key == VirtualKey.Enter && modifiers == HotKeyModifiers.None && _reassign is { } offer && offer.Action == action)
        {
            offer.Take();
            return;
        }

        RecordKey(action, key, modifiers);
    }

    /// <summary>录制中按下了 key（带着 modifiers）：清除、修饰键、截图时的键、命令的键、全局动作（SettingsProbe 也从这里走）。</summary>
    private void RecordKey(string action, uint key, HotKeyModifiers modifiers)
    {
        // 鼠标按键（PLAN-v56）：自己一套规矩（.MouseButtons.cs）
        if (IsMouse(action))
        {
            RecordMouseKey(action, key, modifiers);
            return;
        }

        // 单按 Backspace 或 Delete = 清除（同 mac 录制框里的 ⌫ / ⌦，PLAN-v23 H8）。
        if (key is HotKeyRules.VkBack or HotKeyRules.VkDelete && modifiers == HotKeyModifiers.None)
        {
            StopRecording(action, null);
            ClearHotKey(action);
            return;
        }

        if (HotKeyRules.IsModifierKey(key))
        {
            // 全局动作还能连按两下 Ctrl / Alt / Shift（PLAN-v18 L9，松开时在 OnRecordKeyUp 里认）
            if (!IsShot(action) && !IsCommand(action))
            {
                FeedRecordTaps(action);
            }

            // 按住的修饰键在框里实时显示成键帽（PLAN-v23 H4，mac held）；上一次的橙字和「改给这个」留着，到下一次真按键才换（mac flagsChanged 不动 message）
            ShowHeld(action);
            return;
        }

        _recordTaps.Interrupt(modifiers != HotKeyModifiers.None);

        // 截图时的键：单个键也行，规矩在 ShotKeys.Problem
        if (IsShot(action))
        {
            RecordShotKey(action, key, modifiers);
            return;
        }

        // 启动器命令的快捷键（PLAN-v18 L3）：规矩同全局，另外查和全局、别的命令重复
        if (IsCommand(action))
        {
            RecordCommandKey(action, key, modifiers);
            return;
        }

        var validation = HotKeyRules.Validate(key, modifiers);
        if (!validation.Ok)
        {
            SetHotKeyMessage(action, validation.Reason ?? T("这个组合不能用"));
            return;
        }

        SaveGlobalKey(action, key, modifiers);
    }

    /// <summary>录下一个全局动作的键（连按两下是（键，无修饰））：和别的动作（关着的功能也算）、和启动器命令重复就不收，接着录（PLAN-v23 H3，mac HotKeyRecorder.save）。</summary>
    private void SaveGlobalKey(string action, uint key, HotKeyModifiers modifiers)
    {
        if (HotKeyConflicts.ForGlobal(action, key, modifiers, GlobalOwners(), LauncherCommandKeys.Owners()) is { } conflict)
        {
            SetHotKeyConflict(action, conflict, () => SaveGlobalKey(action, key, modifiers));
            return;
        }

        SettingsDefaults.SetBinding(SettingsService.Current, action, new HotKeyBinding(key, modifiers));
        SettingsService.Save();
        // 停录 = 按新的设置把热键注册回来；重画后那一行自己写注册失败的原因（被别的程序占着之类）。
        _recordingAction = null;
        RebuildKeepingRecorder(action);
    }

    /// <summary>
    /// 全部全局动作此刻的键（关着的功能也在，带上功能名），给撞键检查用；没添加的插件还带着默认键的不算（HotKeyConflicts.Counts，PLAN-v55）。
    /// </summary>
    private static IEnumerable<HotKeyOwner> GlobalOwners()
    {
        foreach (var definition in SettingsDefaults.DefaultHotKeys)
        {
            var binding = SettingsDefaults.EffectiveBinding(SettingsService.Current, definition.Action);
            var on = Features.IsOnFor(definition.Action);
            var plugin = definition.Action != HotKeyActions.Home && Features.IsPlugin(Features.ForHotKey(definition.Action));
            if (HotKeyConflicts.Counts(plugin, on, binding == new HotKeyBinding(definition.VirtualKey, definition.Modifiers)))
            {
                yield return new HotKeyOwner(definition.Action, SettingsDefaults.RowTitleShown(definition.Action), binding.VirtualKey, binding.Modifiers,
                    on ? null : Features.Title(Features.ForHotKey(definition.Action)));
            }
        }
    }

    /// <summary>录制框里认连按两下（同一份 Core 状态机，按下 / 松开修饰键各喂一次）。</summary>
    private readonly ModifierTaps _recordTaps = new();

    private void OnRecordKeyUp(object sender, KeyRoutedEventArgs e)
    {
        if (_recordingAction is { } action && HotKeyRules.IsModifierKey((uint)e.Key))
        {
            e.Handled = true;
            if (!IsShot(action) && !IsCommand(action) && !IsMouse(action))
            {
                FeedRecordTaps(action);
            }

            ShowHeld(action);
        }
    }

    private void FeedRecordTaps(string action)
    {
        var held = new List<TapKey>();
        if (IsDown(VirtualKey.Control)) held.Add(TapKey.Control);
        if (IsDown(VirtualKey.Menu)) held.Add(TapKey.Alt);
        if (IsDown(VirtualKey.Shift)) held.Add(TapKey.Shift);
        var win = IsDown(VirtualKey.LeftWindows) || IsDown(VirtualKey.RightWindows);
        if (_recordTaps.Handle(held, win, Environment.TickCount64) is not { } tap)
        {
            return;
        }

        SaveGlobalKey(action, ModifierTaps.VirtualKey(tap.Key), HotKeyModifiers.None);
    }

    private void ClearHotKey(string action)
    {
        if (IsMouse(action))
        {
            StoreMouseKeys(action, MouseTarget.Unrecorded);
            return;
        }

        if (IsCommand(action))
        {
            ClearCommandKey(action);
            return;
        }

        if (IsShot(action))
        {
            SettingsService.Current.ScreenshotKeys = ShotKeys.Set(SettingsService.Current.ScreenshotKeys, ShotId(action), null);
            SettingsService.Save();
            RebuildKeepingRecorder(action);
            return;
        }

        SettingsDefaults.SetBinding(SettingsService.Current, action, new HotKeyBinding(0, HotKeyModifiers.None));
        SettingsService.Save();
        ShellRuntime.Instance?.HotKeys.RegisterAll(SettingsService.Current);
        RebuildKeepingRecorder(action);
    }

    /// <summary>右键「恢复默认」：这一个动作换回默认键（mac 录制框右键菜单）。</summary>
    private void RestoreHotKey(string action)
    {
        if (IsShot(action))
        {
            var id = ShotId(action);
            SettingsService.Current.ScreenshotKeys = ShotKeys.Set(SettingsService.Current.ScreenshotKeys, id, ShotKeys.Find(id)?.Default);
            SettingsService.Save();
            RebuildKeepingRecorder(action);
            return;
        }

        // 默认键正被别处用着：说和谁撞了，不换（同录进去时，mac 恢复默认也走 save 查重）
        if (SettingsDefaults.Find(action) is { } definition &&
            HotKeyConflicts.ForGlobal(action, definition.VirtualKey, definition.Modifiers, GlobalOwners(), LauncherCommandKeys.Owners()) is { } conflict)
        {
            SetHotKeyConflict(action, conflict, () => RestoreHotKey(action));
            return;
        }

        SettingsDefaults.ResetBinding(SettingsService.Current, action);
        SettingsService.Save();
        ShellRuntime.Instance?.HotKeys.RegisterAll(SettingsService.Current);
        RebuildKeepingRecorder(action);
    }

    private static bool IsDown(VirtualKey key)
        => InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);

    /// <summary>关于页那一行更新状态（原地换，不重画整页）。</summary>
    private Grid? _updateRow;

    /// <summary>那一行画的是哪种状态：换了一种才淡入（mac .animation(value: updater.state)），录制开始 / 结束这类原样重画的不闪。</summary>
    private (bool Updating, UpdateService.CheckState State, string? Available, string? Offered, string? Installed) _updateRowState;

    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _updateTicker;

    /// <summary>下载中那一行的进度条和文字：计时器原地改它们，不重建整行（重建会让进度条动画每半秒从头来）。</summary>
    private ProgressBar? _updateBar;

    private TextBlock? _updateProgressText;

    /// <summary>那一行的「取消」：下完了在装的那一两秒不能停，收起来。</summary>
    private HyperlinkButton? _updateCancel;

    /// <summary>
    /// 设置 › 关于（照 mac AboutTab 的品牌页，没有页头）：128 的 App 图标 + 字标 + 强调色版本胶囊 + 更新状态一行 +「自动检查更新」+
    /// 「打开发布页」，下面是更新日志时间线（当前版本强调色圆点）。在这里点的检查结果、更新进度写在页上（同 mac）。
    /// 没有 mac 的「未来计划」（PLAN-v9 G4 定了不做，MAC-DIFF.md）。
    /// </summary>
    private void BuildAbout()
    {
        var version = typeof(SettingsWindow).Assembly.GetName().Version?.ToString(3) ?? "0.1.0";
        var dark = Theme.EffectiveTheme == ElementTheme.Dark;
        var hero = new StackPanel { Spacing = 12, Padding = new Thickness(0, 36, 0, 24) };
        var icon = AppIconImage(128);
        hero.Children.Add(BrandIcon(icon, 128));
        hero.Children.Add(new TextBlock
        {
            Text = "Kitty Tools",
            FontSize = 26,
            FontWeight = Microsoft.UI.Text.FontWeights.Bold,
            HorizontalAlignment = HorizontalAlignment.Center,
        });
        hero.Children.Add(new Border
        {
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(10, 4, 10, 4),
            // 跟着强调色（mac Style.brand 12% 底 + brandInk 字）
            Background = new SolidColorBrush(Color.FromArgb(31, Theme.AccentColor.R, Theme.AccentColor.G, Theme.AccentColor.B)),
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = new TextBlock
            {
                // 测试版带着构建号（PLAN-v58；更新日志那条时间线照旧按三段的版本号认「这一版」）
                Text = T("版本 {0}", UpdateService.CurrentVersion()),
                FontSize = 12,
                FontWeight = Microsoft.UI.Text.FontWeights.Medium,
                Foreground = new SolidColorBrush(Theme.AccentTextColor),
                IsTextSelectionEnabled = true,
            },
        });
        _updateRow = new Grid { HorizontalAlignment = HorizontalAlignment.Center, MinHeight = 24, Children = { UpdateRow() } };  // mac AboutTab 定高 24
        // 更新那一行（连摘要、原因）和三个勾选框一组，中间隔 8（mac updateRow）
        var updates = new StackPanel { Spacing = 8, Children = { _updateRow } };
        hero.Children.Add(updates);
        var autoCheck = new CheckBox
        {
            Content = T("自动检查更新"),
            IsChecked = SettingsService.Current.AutoCheckUpdates,
            Foreground = Theme.SecondaryText(),
        };
        // PLAN-v11 F7（mac X11）：有新版本时在后台下好，点「退出」时装上；照 mac 不跟着「自动检查」变灰（手动查到的也照它下）
        var installOnQuit = new CheckBox
        {
            Content = T("在后台下载新版本，退出时安装"),
            IsChecked = SettingsService.Current.UpdateInstallOnQuit,
            Foreground = Theme.SecondaryText(),
        };
        installOnQuit.Click += (_, _) =>
        {
            SettingsService.Current.UpdateInstallOnQuit = installOnQuit.IsChecked == true;
            SettingsService.Save();
            if (installOnQuit.IsChecked == true)
            {
                _ = AutoUpdater.PrepareInBackgroundAsync();
            }
            else
            {
                AutoUpdater.StopPreparing();
                RefreshUpdateRow();
            }
        };
        autoCheck.Click += (_, _) =>
        {
            SettingsService.Current.AutoCheckUpdates = autoCheck.IsChecked == true;
            SettingsService.Save();
        };
        // 三个勾选框一列左对齐、整列居中（mac AboutTab）
        var checksColumn = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        updates.Children.Add(checksColumn);
        checksColumn.Children.Add(Anchor("about.autoCheck", autoCheck));
        checksColumn.Children.Add(Anchor("about.installOnQuit", installOnQuit));
        // 抢先体验 = 测试版频道（PLAN-v58，mac 4c62bfb9）：也收测试版。拨了之后的收起、重查在 UpdateService.EarlyAccessChanged
        // （ShellRuntime 存设置后看到它变了才调，同步、导入改的也走那里）。副标题同 mac：标题下面一行小一档、淡一档的字
        var earlyLabel = new StackPanel();
        earlyLabel.Children.Add(new TextBlock { Text = T("抢先体验") });
        earlyLabel.Children.Add(new TextBlock
        {
            Text = T("先收到测试版，一天可能有好几版"),
            FontSize = Theme.FontSize("Kitty.FontSize.Label"),
            Foreground = Theme.TertiaryText(),
        });
        var earlyAccess = new CheckBox
        {
            Content = earlyLabel,
            IsChecked = SettingsService.Current.UpdateEarlyAccess,
            Foreground = Theme.SecondaryText(),
        };
        AutomationProperties.SetName(earlyAccess, T("抢先体验"));
        AutomationProperties.SetHelpText(earlyAccess, T("先收到测试版，一天可能有好几版"));
        earlyAccess.Click += (_, _) =>
        {
            SettingsService.Current.UpdateEarlyAccess = earlyAccess.IsChecked == true;
            SettingsService.Save();
        };
        checksColumn.Children.Add(Anchor("about.earlyAccess", earlyAccess));
        var links = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16, HorizontalAlignment = HorizontalAlignment.Center };
        var releases = new HyperlinkButton { Content = T("打开发布页") };
        releases.Click += (_, _) => UpdateService.OpenReleasesPage();
        links.Children.Add(releases);
        // PLAN-v9 G4：重看欢迎引导（从第一屏开始，「登录时自动打开」跟着现在的状态）。
        var welcome = new HyperlinkButton { Content = T("重看欢迎引导") };
        welcome.Click += (_, _) => _ = ShowOnboardingAsync(firstRun: false);
        links.Children.Add(welcome);
        // PLAN-v11 F10（mac X14）：新建问题的页面，预填环境信息（PLAN-v29 G7：版本、系统、语言、开着的功能和插件），不带用户数据。
        // PLAN-v58：先把诊断包导到桌面，再开新建问题的页面（mac 4329292c 日志方案 D2）
        var feedback = new HyperlinkButton { Content = T("反馈问题") };
        ToolTipService.SetToolTip(feedback, T("把诊断包导出到桌面，再在 GitHub 上新建一个问题"));
        feedback.Click += (_, _) => _ = Diagnostics.ExportAsync(exported => LauncherOpeners.Start(FeedbackInfo.IssueUrl(exported)));
        links.Children.Add(feedback);
        // PLAN-v29 G7（mac e772f475 产品体检 P3）：打不开 GitHub、没有账号的，拷下来贴到哪里都行；同 mac 记进剪贴板历史
        var copyEnvironment = new HyperlinkButton { Content = T("拷贝环境信息") };
        ToolTipService.SetToolTip(copyEnvironment, T("版本、芯片、系统、语言和开着的功能"));
        copyEnvironment.Click += (_, _) =>
        {
            if (Paster.WriteText(FeedbackInfo.Environment()))
            {
                NoticeHost.Show(T("已拷贝环境信息"), string.Empty, NoticeTone.Success);
            }
            else
            {
                NoticeHost.Show(T("没能复制"), T("剪贴板被别的程序占着，稍后再试"), NoticeTone.Error);
            }
        };
        links.Children.Add(copyEnvironment);
        PressLinks(links);
        hero.Children.Add(links);
        hero.Children.Add(LogLinks());

        // 顶上一层奶油色淡下去的底（PLAN-v44 照 mac：Style.brandCream 渐到透明；原来是品牌粉淡下去）。
        var cream = dark ? Color.FromArgb(255, 42, 29, 34) : Color.FromArgb(255, 255, 245, 240);
        var wash = new LinearGradientBrush
        {
            StartPoint = new Windows.Foundation.Point(0, 0),
            EndPoint = new Windows.Foundation.Point(0, 1),
        };
        wash.GradientStops.Add(new GradientStop { Color = cream, Offset = 0 });
        wash.GradientStops.Add(new GradientStop { Color = Color.FromArgb(0, cream.R, cream.G, cream.B), Offset = 1 });
        _content.Children.Add(new Border { CornerRadius = new CornerRadius(8), Background = wash, Child = hero });
        _content.Children.Add(ChangelogBlock(version));
        _content.Children.Add(LicensesLink());
    }

    /// <summary>
    /// 关于页的品牌大图标（mac BrandIcon）：点一下绕底边摇一摇（−9° / 8° / −5° / 2° / 0，约 0.6 s），悬停时跟着指针 3D 倾斜（最多 6°，跟手 follow、
    /// 离开时 settle 回正，Motion.Tilt）；系统关了动画效果时都不做。摇在外面那层（合成器的旋转，中心在底边），倾斜在图标自己身上（PlaneProjection 自带透视），
    /// 两样不抢同一个视觉。读屏照旧是一张图片。
    /// </summary>
    private static Grid BrandIcon(Image icon, double size)
    {
        var holder = new Grid { Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Center, Background = new SolidColorBrush(Colors.Transparent) };
        var projection = new PlaneProjection();
        icon.Projection = projection;
        AutomationProperties.SetAccessibilityView(icon, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Content);
        AutomationProperties.SetName(icon, T("Kitty Tools 图标"));
        holder.Children.Add(icon);
        holder.Tapped += (_, _) =>
        {
            if (Motion.Reduced)
            {
                return;
            }

            var visual = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(holder);
            visual.CenterPoint = new System.Numerics.Vector3((float)(size / 2), (float)size, 0);
            var shake = visual.Compositor.CreateScalarKeyFrameAnimation();
            shake.InsertKeyFrame(0.17f, -9);
            shake.InsertKeyFrame(0.37f, 8);
            shake.InsertKeyFrame(0.57f, -5);
            shake.InsertKeyFrame(0.73f, 2);
            shake.InsertKeyFrame(1f, 0);
            shake.Duration = TimeSpan.FromMilliseconds(600);
            visual.StartAnimation("RotationAngleInDegrees", shake);
        };
        // 指针在图标上的位置 −1…1（中心为 0），转成两轴各最多 6°（同 mac 的正负）
        Motion.Tilt(holder, projection, point => (
            -Math.Clamp(point.Y / size * 2 - 1, -1, 1) * 6, Math.Clamp(point.X / size * 2 - 1, -1, 1) * 6));
        return holder;
    }

    /// <summary>
    /// 版本胶囊下面那一行（mac updateRow）：强调色只给现在该点的「更新并重新打开」，其余是文字链接。画的是全 App 那一份状态
    /// （UpdateService.State、AutoUpdater）：托盘点的、定时查的也算，变了 UpdateService.Changed 叫这里重画。
    /// </summary>
    private FrameworkElement UpdateRow()
    {
        _updateRowState = (AutoUpdater.IsBusy, UpdateService.State, UpdateService.AvailableVersion, UpdateService.OfferedVersion, AutoUpdater.IsReopening ? null : AutoUpdater.Installed);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        TextBlock Text(string text, Brush? brush = null) => new()
        {
            Text = text,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = brush ?? Theme.SecondaryText(),
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 420,
        };
        HyperlinkButton Link(string text, Action click)
        {
            var link = new HyperlinkButton { Content = text, VerticalAlignment = VerticalAlignment.Center };
            SettingsUi.PressText(link);
            link.Click += (_, _) => click();
            return link;
        }

        // 结果写在页上，不弹提示（同 mac 关于页）
        static void Check() => _ = UpdateService.CheckAsync(userInitiated: false, fromPage: true);

        _updateBar = null;
        _updateProgressText = null;
        _updateCancel = null;
        if (AutoUpdater.IsBusy)
        {
            _updateBar = new ProgressBar { Width = 140, Maximum = 100, VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(_updateBar, T("更新进度"));
            _updateProgressText = Text("");
            // 等宽数字：百分比一跳一跳时后面的字不跟着晃（mac monospacedDigit）
            Microsoft.UI.Xaml.Documents.Typography.SetNumeralAlignment(_updateProgressText, FontNumeralAlignment.Tabular);
            _updateCancel = Link(T("取消"), AutoUpdater.Cancel);
            UpdateProgressInPlace();
            row.Children.Add(_updateBar);
            row.Children.Add(_updateProgressText);
            row.Children.Add(_updateCancel);
            StartUpdateTicker();
        }
        else if (AutoUpdater.IsReopening)
        {
            // 点了「现在重新打开」：最多试 10 秒，这期间不能再点
            row.Children.Add(new ProgressRing { Width = 16, Height = 16, IsActive = true, VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(Text(T("正在重新打开…")));
        }
        else if (AutoUpdater.Installed is { } installed)
        {
            // 装好了、没能自己重开（mac .installed）
            row.Children.Add(new FontIcon
            {
                Glyph = Glyphs.CheckCircle, FontSize = 14, Foreground = Theme.SecondaryText(), VerticalAlignment = VerticalAlignment.Center,
            });
            row.Children.Add(Text(T("新版本 {0} 已装好，{1}", installed, T("退出后重新打开即生效"))));
            row.Children.Add(Link(T("现在重新打开"), AutoUpdater.Reopen));
        }
        else if (UpdateService.State == UpdateService.CheckState.Checking)
        {
            row.Children.Add(new ProgressRing { Width = 16, Height = 16, IsActive = true, VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(Text(T("正在检查更新…")));
        }
        else if (UpdateService.AvailableVersion is { } available &&
                 available == SettingsService.Current.UpdateSkippedVersion)
        {
            // 跳过了这一版（mac X11）：别处都不提了，这里写着、能取消跳过；没有更新按钮
            row.Children.Add(Text(T("已跳过新版本 {0}", available)));
            row.Children.Add(Link(T("取消跳过"), UpdateService.UnskipAvailable));
            row.Children.Add(Link(T("更新内容"), UpdateService.OpenAvailable));
        }
        else if (UpdateService.AvailableVersion is { } version)
        {
            // 后台已经下好（PLAN-v11 F7）写「新版本 x 已下载好」，按钮照 mac 都是「更新并重新打开」（下好的不再下，直接装上重开）。
            // 原地换不了（装在 Program Files 这种写不进的地方，mac obstacle）：只给「到发布页下载」，原因写在下面一行
            var ready = AutoUpdater.Ready?.Found.Name == version;
            var obstacle = AutoUpdater.Obstacle;
            var blocked = obstacle is null && AutoUpdater.Blocked;
            row.Children.Add(Text(ready ? T("新版本 {0} 已下载好", version) : T("有新版本 {0}", version), Theme.PrimaryText()));
            var install = new Button
            {
                Content = obstacle is null ? T("更新并重新打开") : T("到发布页下载"),
                Style = Theme.Style("AccentButtonStyle"),
                IsEnabled = !blocked,
            };
            Motion.PressScale(install);
            install.Click += (_, _) =>
            {
                if (obstacle is null)
                {
                    _ = AutoUpdater.StartAsync(fromPage: true);
                }
                else
                {
                    UpdateService.OpenAvailable();
                }
            };
            row.Children.Add(install);
            if (blocked)
            {
                row.Children.Add(Text(T("录制结束后再更新")));
            }
            else if (obstacle is null)
            {
                row.Children.Add(Link(T("更新内容"), UpdateService.OpenAvailable));
            }

            row.Children.Add(Link(T("跳过这个版本"), UpdateService.SkipAvailable));
            // 下面另起几行（mac AboutTab 的顺序）：先是这一版改了什么（PLAN-v45 R243：清单里有摘要时，最多两行，放不下时悬停看全句），
            // 再是原地换不了的原因（次要色）、或者上次没装上的原因（红字），多行写全
            var notes = UpdateService.AvailableNotes;
            var reason = obstacle ?? AutoUpdater.LastFailure;
            if (reason is not null || notes is not null)
            {
                var lines = new StackPanel { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center };
                lines.Children.Add(row);
                if (notes is not null)
                {
                    var summary = new TextBlock
                    {
                        Text = notes,
                        TextWrapping = TextWrapping.Wrap,
                        MaxLines = 2,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        TextAlignment = TextAlignment.Center,
                        MaxWidth = 520,
                        Foreground = Theme.SecondaryText(),
                        FontSize = Theme.FontSize("Kitty.FontSize.Label"),
                    };
                    ToolTipService.SetToolTip(summary, notes);
                    lines.Children.Add(summary);
                }

                if (reason is not null)
                {
                    lines.Children.Add(new TextBlock
                    {
                        Text = reason,
                        Foreground = obstacle is null ? Theme.Critical() : Theme.SecondaryText(),
                        TextWrapping = TextWrapping.Wrap,
                        TextAlignment = TextAlignment.Center,
                        MaxWidth = 420,
                    });
                }

                return lines;
            }
        }
        else if (UpdateService.State == UpdateService.CheckState.UpToDate)
        {
            row.Children.Add(new FontIcon
            {
                Glyph = Glyphs.CheckCircle, FontSize = 14, Foreground = Theme.SecondaryText(), VerticalAlignment = VerticalAlignment.Center,
            });
            row.Children.Add(Text(T("已是最新版本")));
            row.Children.Add(Link(T("再查一次"), Check));
        }
        else if (UpdateService.State == UpdateService.CheckState.Failed)
        {
            // 话长（限流那句）就折行写全，悬停也看得到；两边留出页边（只给这一种，别的状态那一行不挤）
            row.Margin = new Thickness(28, 0, 28, 0);
            var failure = Text(T("检查更新失败：{0}", UpdateService.LastCheckError), Theme.Critical());
            failure.TextWrapping = TextWrapping.Wrap;
            failure.TextTrimming = TextTrimming.None;
            failure.TextAlignment = TextAlignment.Center;
            ToolTipService.SetToolTip(failure, failure.Text);
            row.Children.Add(failure);
            row.Children.Add(Link(T("重试"), Check));
        }
        else
        {
            row.Children.Add(Link(T("检查更新"), Check));
        }

        return row;
    }

    private void RefreshUpdateRow()
    {
        if (IsClosed || _currentPage != "about" || _updateRow is null)
        {
            return;
        }

        var before = _updateRowState;
        var row = UpdateRow();
        // 换了状态：旧的那行淡出、新的淡入（mac .animation(settle, value: updater.state)）；百分比这类只换内容。摘要、原因那几行长的直接换
        var leaving = _updateRowState == before ? null : _updateRow.Children.LastOrDefault() as FrameworkElement;
        _updateRow.Children.Clear();
        if (leaving is { ActualHeight: < 40 })
        {
            var host = _updateRow;
            leaving.IsHitTestVisible = false;
            host.Children.Add(leaving);
            Motion.Crossfade(leaving, show: false, fromZero: false, animate: true, done: () => host.Children.Remove(leaving));
        }

        _updateRow.Children.Add(row);
        if (leaving is not null)
        {
            Motion.SettleIn(row);
        }
    }

    /// <summary>正在下载更新时每半秒换一次那一行的百分比；离开关于页、下载完就停。</summary>
    private void StartUpdateTicker()
    {
        if (_updateTicker is not null)
        {
            return;
        }

        _updateTicker = DispatcherQueue.CreateTimer();
        _updateTicker.Interval = TimeSpan.FromMilliseconds(500);
        _updateTicker.IsRepeating = true;
        _updateTicker.Tick += (_, _) =>
        {
            if (_currentPage != "about" || !AutoUpdater.IsBusy)
            {
                _updateTicker?.Stop();
                _updateTicker = null;
                RefreshUpdateRow();
                return;
            }

            if (_updateBar is null)
            {
                RefreshUpdateRow();
                return;
            }

            UpdateProgressInPlace();
        };
        _updateTicker.Start();
    }

    /// <summary>
    /// 知道总大小就按百分比走（确定进度条）；还不知道才用来回走的那种。
    /// 只在状态变了时改属性：IsIndeterminate 反复置同一个值也会让动画重来。
    /// </summary>
    private void UpdateProgressInPlace()
    {
        if (_updateBar is null || _updateProgressText is null)
        {
            return;
        }

        var percent = AutoUpdater.ProgressPercent;
        var indeterminate = percent < 0;
        if (_updateBar.IsIndeterminate != indeterminate)
        {
            _updateBar.IsIndeterminate = indeterminate;
        }

        if (!indeterminate && _updateBar.Value != percent)
        {
            _updateBar.Value = percent;
        }

        _updateProgressText.Text = AutoUpdater.ProgressText;
        if (_updateCancel is not null)
        {
            _updateCancel.Visibility = percent < 100 ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    /// <summary>
    /// 更新日志时间线（mac ReleaseView）：左边竖线 + 圆点（当前版本强调色），右边一行标题（版本号、「当前版本」、日期、展开三角，整行能点）。
    /// PLAN-v16 G1（mac 02e74ee1）：只展开当前版本（changelog 里没有当前版本号就展开最新那条），别的折叠成一行——摘要截成一行夹在版本号和
    /// 日期中间，条目不排，点开才排；再点收起。读屏念「已展开 / 已折叠」。
    /// </summary>
    private static UIElement ChangelogBlock(string currentVersion)
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Resources", "changelog.json");
            if (!File.Exists(path))
            {
                return new TextBlock { Text = T("更新日志不在发布目录里。"), Foreground = Theme.SecondaryText() };
            }

            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var panel = new StackPanel { Margin = new Thickness(16, 8, 16, 0) };
            panel.Children.Add(new TextBlock
            {
                Text = T("更新日志"),
                FontSize = 15,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 12),
            });
            if (!document.RootElement.TryGetProperty("entries", out var entries) || entries.ValueKind != JsonValueKind.Array)
            {
                return panel;
            }

            var releases = entries.EnumerateArray().Select(entry => entry.Clone()).ToList();
            string Field(JsonElement entry, string name)
                => entry.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : string.Empty;
            var expandedVersion = ChangelogRules.FirstExpanded(releases.Select(entry => Field(entry, "version")).ToList(), currentVersion);
            var hairline = Theme.Brush("Kitty.Hairline", Color.FromArgb(20, 0, 0, 0));
            for (var index = 0; index < releases.Count; index++)
            {
                var entry = releases[index];
                var version = Field(entry, "version");
                var date = Field(entry, "date");
                // 英文界面读 summaryEn / textEn（PLAN-v37 E，同 mac 第 9 批的写法）；没有英文的那几条照旧显示中文。旧版本不认这两个键，照读中文
                var summary = Core.L10n.IsEnglish && Field(entry, "summaryEn") is { Length: > 0 } english ? english : Field(entry, "summary");
                var current = version == currentVersion;
                var expanded = version == expandedVersion;

                var release = new Grid { ColumnSpacing = 14 };
                release.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
                release.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                var rail = new Grid();
                rail.RowDefinitions.Add(new RowDefinition { Height = new GridLength(5) });
                rail.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                rail.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                // 圆点上面这 5 接着上一版的竖线（第一版不画）：折叠成一行时线不断开
                if (index > 0)
                {
                    rail.Children.Add(new Border { Width = 1, Background = hairline, HorizontalAlignment = HorizontalAlignment.Center });
                }

                var dot = new Border
                {
                    Width = 10,
                    Height = 10,
                    CornerRadius = new CornerRadius(5),
                    Margin = new Thickness(0, 1, 0, 0),
                    Background = current ? new SolidColorBrush(Theme.AccentColor) : Theme.TertiaryText(),
                };
                Grid.SetRow(dot, 1);
                rail.Children.Add(dot);
                if (index < releases.Count - 1)
                {
                    var line = new Border { Width = 1, Background = hairline, HorizontalAlignment = HorizontalAlignment.Center };
                    Grid.SetRow(line, 2);
                    rail.Children.Add(line);
                }

                release.Children.Add(rail);

                var body = new StackPanel { Spacing = 8, Padding = new Thickness(0, 0, 0, 12) };
                var head = new Grid { ColumnSpacing = 8 };
                head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
                head.Children.Add(new TextBlock { Text = version, FontSize = 15, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
                if (current)
                {
                    var badge = new Border
                    {
                        CornerRadius = new CornerRadius(8),
                        Padding = new Thickness(6, 1, 6, 1),
                        VerticalAlignment = VerticalAlignment.Center,
                        Background = new SolidColorBrush(Color.FromArgb(31, Theme.AccentColor.R, Theme.AccentColor.G, Theme.AccentColor.B)),
                        Child = new TextBlock { Text = T("当前版本"), FontSize = 11, FontWeight = Microsoft.UI.Text.FontWeights.Medium, Foreground = new SolidColorBrush(Theme.AccentTextColor) },
                    };
                    Grid.SetColumn(badge, 1);
                    head.Children.Add(badge);
                }

                // 折叠时摘要截成一行夹在中间
                var oneLine = new TextBlock
                {
                    Text = summary,
                    Foreground = Theme.SecondaryText(),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    TextWrapping = TextWrapping.NoWrap,
                    VerticalAlignment = VerticalAlignment.Center,
                    Visibility = expanded ? Visibility.Collapsed : Visibility.Visible,
                };
                if (expanded)
                {
                    // 一开始展开着的那一版：先压成透明，第一次收起时它才是淡进来的
                    Motion.Crossfade(oneLine, show: false, fromZero: false, animate: false);
                }

                Grid.SetColumn(oneLine, 2);
                head.Children.Add(oneLine);
                var when = new TextBlock
                {
                    Text = date,
                    FontSize = 12,
                    Foreground = Theme.SecondaryText(),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                Grid.SetColumn(when, 3);
                head.Children.Add(when);
                var chevron = new FontIcon
                {
                    Glyph = Glyphs.ChevronRight,
                    FontSize = 11,
                    Foreground = Theme.SecondaryText(),
                    VerticalAlignment = VerticalAlignment.Center,
                };
                if (expanded)
                {
                    Motion.RotateTo(chevron, 90, MotionCurve.Instant);
                }

                Grid.SetColumn(chevron, 4);
                head.Children.Add(chevron);
                var toggle = new Button
                {
                    Content = head,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    // 能点的比标题四周大 6，正好是按下那层底
                    Margin = new Thickness(-6),
                    Padding = new Thickness(6),
                    BorderThickness = new Thickness(0),
                    CornerRadius = new CornerRadius(0),
                    Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                };
                SettingsUi.Plain(toggle);
                SettingsUi.PressRow(toggle, head);
                AutomationProperties.SetName(toggle, ChangelogRules.AccessibleName(version, date, current, expanded));
                body.Children.Add(toggle);

                // 展开的部分：摘要 + 逐条改动；折叠的那几版点开才排
                // 展开时和下一版离 22、折叠时 12：多的 10 在它身上，跟着一起收放
                var details = new StackPanel { Spacing = 8, Margin = new Thickness(0, 0, 0, 10), Visibility = expanded ? Visibility.Visible : Visibility.Collapsed };
                // 先排 10 条改动，「显示全部 N 条」再一批批补（mac ReleaseView，2027-01-01）：一版近两百条，一次全排关于页一打开就卡在这上面
                var changes = entry.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array
                    ? items.EnumerateArray().Where(item => Field(item, "type") is "feat" or "fix" or "perf" or "ui" && Field(item, "text").Length > 0).ToList()
                    : new List<JsonElement>();
                HyperlinkButton? all = null;
                Microsoft.UI.Dispatching.DispatcherQueueTimer? filling = null;
                var shown = 0;
                void AddChanges()
                {
                    foreach (var item in changes.Skip(shown).Take(ChangelogBatch))
                    {
                        // 「显示全部」一直在最后
                        details.Children.Insert(all is null ? details.Children.Count : details.Children.Count - 1, ChangeRow(item));
                    }

                    shown = Math.Min(changes.Count, shown + ChangelogBatch);
                    if (shown == changes.Count && all is not null)
                    {
                        details.Children.Remove(all);
                        all = null;
                    }
                }

                // 收起过的再打开也从前几条开始
                void Build()
                {
                    filling?.Stop();
                    details.Children.Clear();
                    all = null;
                    shown = 0;
                    if (summary.Length > 0)
                    {
                        details.Children.Add(new TextBlock
                        {
                            Text = summary,
                            TextWrapping = TextWrapping.Wrap,
                            Foreground = Theme.SecondaryText(),
                            IsTextSelectionEnabled = true,
                        });
                    }

                    AddChanges();
                    if (shown == changes.Count)
                    {
                        return;
                    }

                    all = new HyperlinkButton { Content = T("显示全部 {0} 条", changes.Count), HorizontalAlignment = HorizontalAlignment.Left };
                    SettingsUi.PressText(all);
                    all.Click += (_, _) =>
                    {
                        if (filling is null)
                        {
                            filling = details.DispatcherQueue.CreateTimer();
                            filling.Interval = TimeSpan.FromMilliseconds(PickDelayMs);
                            filling.Tick += (timer, _) =>
                            {
                                AddChanges();
                                // 补完了；换到别的页了也停（收起时在点的那一下就停）
                                if (shown == changes.Count || !details.IsLoaded)
                                {
                                    timer.Stop();
                                }
                            };
                        }

                        filling.Start();
                    };
                    details.Children.Add(all);
                }

                if (expanded)
                {
                    Build();
                }

                body.Children.Add(details);
                toggle.Click += (_, _) =>
                {
                    expanded = !expanded;
                    filling?.Stop();
                    if (expanded)
                    {
                        Build();
                    }

                    // 条目展开 / 收起、一行的摘要淡出 / 淡入、三角转过去，都是 settle（mac withAnimation(settle)）
                    Motion.Fold(details, expanded, animate: true);
                    oneLine.Visibility = Visibility.Visible;
                    Motion.Crossfade(oneLine, show: !expanded, fromZero: false, animate: true,
                        done: () => oneLine.Visibility = expanded ? Visibility.Collapsed : Visibility.Visible);
                    Motion.RotateTo(chevron, expanded ? 90 : 0, MotionCurve.Settle);
                    AutomationProperties.SetName(toggle, ChangelogRules.AccessibleName(version, date, current, expanded));
                };

                Grid.SetColumn(body, 1);
                release.Children.Add(body);
                panel.Children.Add(release);
            }

            return panel;
        }
        catch (Exception ex)
        {
            Log.Error("changelog.read-failed", ex);
            return new TextBlock { Text = T("更新日志读不出来。"), Foreground = Theme.SecondaryText() };
        }
    }

    /// <summary>更新日志一版先排几条、一批补几条（mac ReleaseView.firstChanges）。</summary>
    private const int ChangelogBatch = 10;

    /// <summary>更新日志的一条改动（mac ChangeRow）：种类的小标签，右边「范围　一句话」。英文界面用 textEn / scopeEn，没有就中文。</summary>
    private static Grid ChangeRow(JsonElement item)
    {
        string Field(string name)
            => item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : string.Empty;
        string Shown(string name) => Core.L10n.IsEnglish && Field(name + "En") is { Length: > 0 } english ? english : Field(name);
        var change = new Grid { ColumnSpacing = 8 };
        change.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        change.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var tag = SettingsUi.TypeTag(Field("type"));
        tag.Margin = new Thickness(0, 2, 0, 0);
        change.Children.Add(tag);
        var text = new TextBlock { TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
        // 0.6.0 及以前的条目没有范围
        if (Shown("scope") is { Length: > 0 } scope)
        {
            text.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run { Text = scope, FontWeight = Microsoft.UI.Text.FontWeights.Medium });
            text.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run { Text = "\u3000" });
        }

        text.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run { Text = Shown("text") });
        Grid.SetColumn(text, 1);
        change.Children.Add(text);
        return change;
    }

    public void AuditAccessibility(string page = "settings") => AccessibilityAudit.Run(_content, "settings-" + page);

#if DEBUG
    /// <summary>截图自检用（--uninstall-dialog）：只把卸载对话框弹出来；默认按钮是「取消」。</summary>
    public void ShowUninstallDialogForSnapshot() => _ = UninstallAsync();

    /// <summary>截图自检用（--settings-scroll=）：滚到页面里某一段（超出范围自动停在底部）。</summary>
    public void ScrollForSnapshot(double offset) => _scroll.ChangeView(null, offset, null, disableAnimation: true);
#endif

    private async Task UninstallAsync()
    {
        // R37 / PLAN-setup-inno I11：安装程序装的交给 Inno 的 unins000.exe：它自己确认（含「同时删除我的数据」），
        // 先用 --quit 叫我们退出，删快捷方式、开机启动、凭据、登记和程序文件。这里不再弹自己的对话框。
        if (SetupRecord.Uninstaller() is { } uninstaller)
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uninstaller)
                {
                    UseShellExecute = true,
                });
                Log.Info("uninstall.handoff");
                if (ShellRuntime.Instance is { } runtime)
                {
                    runtime.Exit();
                }
                else
                {
                    Microsoft.UI.Xaml.Application.Current.Exit();
                }

                return;
            }
            catch (Exception ex)
            {
                // 打不开（被拦、被删）就退回下面自己的那一套。
                Log.Warn($"uninstall.handoff-failed {ex.GetType().Name}");
            }
        }

        var dialog = new ContentDialog
        {
            RequestedTheme = Theme.ElementTheme,
            Title = T("从这台电脑移除 Kitty Tools？"),
            Content = T("会删掉开始菜单快捷方式、开机启动和凭据管理器里的密钥。程序文件要你自己删。"),
            PrimaryButtonText = T("只卸载"),
            SecondaryButtonText = T("卸载并删除数据"),
            CloseButtonText = T("取消"),
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = _content.XamlRoot,
        };
        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.None)
        {
            return;
        }

        StartMenuShortcut.Remove();
        Autostart.Set(false);
        // 资源管理器右键（PLAN-v33）：菜单一起删；公开网址的登记也删（PLAN-v45）
        ExplorerMenuHost.Remove();
        PublicLinks.Remove();
        var deleted = Credentials.DeleteAll();
        var removeData = result == ContentDialogResult.Secondary;
        Log.Info($"uninstall shortcut credentials={deleted} data={removeData}");
        if (removeData)
        {
            // R25：先停掉所有会写数据目录的后台服务、关掉 SQLite，再挪进回收站。
            ShellRuntime.Instance?.PrepareForUninstall();
            if (!UninstallCleanup.Recycle(Paths.DataDirectory))
            {
                var failed = new ContentDialog
                {
                    RequestedTheme = Theme.ElementTheme,
                    Title = T("数据目录没删干净"),
                    Content = T("可能还有程序占用着文件。请手动删除：{0}", Paths.DataDirectory),
                    PrimaryButtonText = T("打开文件夹"),
                    CloseButtonText = T("关闭"),
                    XamlRoot = _content.XamlRoot,
                };
                if (await failed.ShowAsync() == ContentDialogResult.Primary)
                {
                    OpenDataDirectory();
                }
            }
        }

        var exe = Environment.ProcessPath;
        var folder = exe is null ? null : Path.GetDirectoryName(exe);
        if (!string.IsNullOrEmpty(folder))
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = "\"" + folder + "\"",
                    UseShellExecute = true,
                });
            }
            catch
            {
                // 打不开就算了。
            }
        }

        Microsoft.UI.Xaml.Application.Current.Exit();
    }

    internal static void OpenDataDirectory()
    {
        try
        {
            Directory.CreateDirectory(Paths.DataDirectory);
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{Paths.DataDirectory}\"",
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            Log.Error("settings.open-data-failed", ex);
        }
    }

    /// <summary>通用 › 功能一行的家族色块（mac FeatureToggle）：和侧栏那一页同一个；录屏是「录制」页的截图粉 + 录制符号。</summary>
    private static Border FeatureTile(Feature feature, double size = 20)
    {
        if (feature == Feature.Recording)
        {
            return KindTile.Create("capture", FeatureIcons.Record, size);
        }

        var tag = Features.Key(feature);
        return KindTile.Create(FamilyForPage(tag), Pages.First(page => page.Tag == tag).Glyph, size);
    }

    /// <summary>快捷键页一行的家族色块（mac HotKeyAction.symbol / color）：归哪个功能就是哪个功能的颜色（Theme.Family.For）。</summary>
    private static Border HotKeyTile(string action) => KindTile.Create(HotKeyFamily(action), HotKeyGlyph(action), 20);

    /// <summary>
    /// 全局动作的家族键（主界面的格子、托盘菜单也用它）：归哪个功能就是哪个功能的键，颜色在 Theme.Family.For——新功能不用再来这里加；
    /// 打开主界面不归哪个功能，是通用的灰。
    /// </summary>
    internal static string HotKeyFamily(string action)
        => action == HotKeyActions.Home ? "general" : Features.Key(Features.ForHotKey(action));

    /// <summary>全局动作的符号（快捷键页、主界面的格子、速查表）：和 mac HotKeyAction.symbol 同一套功能图标。</summary>
    internal static string HotKeyGlyph(string action) => action switch
        {
            HotKeyActions.Clipboard => FeatureIcons.Clipboard,
            HotKeyActions.Launcher => FeatureIcons.Launcher,
            HotKeyActions.SelectionTranslate => FeatureIcons.TranslateSelection,
            HotKeyActions.InputTranslate => FeatureIcons.TranslateInput,
            HotKeyActions.ScreenshotTranslate => FeatureIcons.TranslateScreenshot,
            HotKeyActions.ScreenshotLast => FeatureIcons.ScreenshotLast,
            // 共用的那套功能图标里没有计时、暂停、侧栏（mac 同：timer、pause.circle、sidebar.right）
            HotKeyActions.DelayedScreenshot => Glyphs.Timer,
            // 长截图同截图工具栏那颗；取色是吸管；隐藏 / 关闭全部钉图是图钉和划掉的图钉
            HotKeyActions.ScrollScreenshot => Glyphs.LongScreenshot,
            HotKeyActions.PickColor => Glyphs.Eyedropper,
            HotKeyActions.PinsToggle => Glyphs.Pin,
            HotKeyActions.PinsClose => Glyphs.Unpin,
            HotKeyActions.Ocr => FeatureIcons.ScreenshotText,
            HotKeyActions.Record => FeatureIcons.Record,
            HotKeyActions.ShotHistory => FeatureIcons.ScreenshotHistory,
            HotKeyActions.Clothesline => FeatureIcons.Clothesline,
            HotKeyActions.TranslateReplace => FeatureIcons.TranslateReplace,
            HotKeyActions.Audio => FeatureIcons.RecordAudio,
            HotKeyActions.RecordPause => Glyphs.PauseCircle,
            HotKeyActions.PinClipboard => FeatureIcons.Pin,
            HotKeyActions.Home => FeatureIcons.Home,
            HotKeyActions.StatusScreen => FeatureIcons.StatusScreen,
            HotKeyActions.ReminderNew => FeatureIcons.Reminders,
            HotKeyActions.NoteCapture => FeatureIcons.NotesCapture,
            HotKeyActions.NoteNew => FeatureIcons.NotesNew,
            HotKeyActions.NoteAll => FeatureIcons.Notes,
            HotKeyActions.NoteDeck => Glyphs.DockRight,
            HotKeyActions.KeepAwake => FeatureIcons.KeepAwake,
            HotKeyActions.AppShortcuts => FeatureIcons.AppShortcuts,
            HotKeyActions.Snippets => FeatureIcons.Snippets,
            HotKeyActions.NoteFromSelection => Glyphs.NoteFromSelection,
            // 共用的那套功能图标里没有队列（mac 同：list.number）
            HotKeyActions.PasteNext => Glyphs.Queue,
            // 窗口切换器用程序坞预览那个图标（mac 的「切换窗口」就是它），只看当前程序的是一叠窗口、只看这块屏幕的是显示器；窗口布局每个动作自己画（PLAN-v55）
            HotKeyActions.WindowSwitcher => FeatureIcons.DockPreview,
            HotKeyActions.WindowSwitcherApp => Glyphs.WindowStack,
            HotKeyActions.WindowSwitcherScreen => Glyphs.Monitor,
            HotKeyActions.Island => FeatureIcons.Island,
            _ when WindowLayoutActions.Contains(action) => WindowLayoutGlyphs.For(action),
            _ => FeatureIcons.Screenshot,
        };

    /// <summary>侧栏那一页的图标（启动器的设置项那一行也用，PLAN-v41 R209）。</summary>
    internal static string PageGlyph(string tag) => Pages.FirstOrDefault(page => page.Tag == tag).Glyph ?? FeatureIcons.General;

    /// <summary>设置页的家族键：就是页的 tag（插件页 = Features.Key），颜色在 Theme.Family.For，认不出的是通用的灰。</summary>
    internal static string FamilyForPage(string tag) => tag == "shortcuts" ? "hotkeys" : tag;

    /// <summary>
    /// 侧栏那几页的页头（PLAN-v53，mac 0.12.0 PageHeader）：一句说明（subtitle ?? 这一页自己的一句 ?? 功能的说明）+ 功能页（不是插件的那几个）右边的总开关。
    /// 不画标题和色块（标题在工具栏里，色块侧栏那一行已经有）；两样都没有的页（通用、多数插件的页、快捷键、关于）返回 null，表单从第一组开始。
    /// </summary>
    private UIElement? PageHeader(string tag, string subtitle = "")
    {
        var master = Features.ForPage(tag) is { } feature && !Features.IsPlugin(feature) ? feature : (Feature?)null;
        if (subtitle.Length == 0)
        {
            subtitle = PageSummary(tag) ?? (master is { } on ? Features.Blurb(on) : string.Empty);
        }

        return subtitle.Length == 0 && master is null
            ? null
            : SettingsUi.PageLine(PageTitle(tag), subtitle, trailing: master is { } shown ? FeatureSwitch(shown) : null).View;
    }

    /// <summary>页头那一句（mac SettingsPage.summary）：只给光看名字猜不出是什么的那几页。</summary>
    private static string? PageSummary(string tag) => tag switch
    {
        "statusScreen" => T("拦住键盘鼠标的全屏告示"),
        "appShortcuts" => T("按住一个键，看当前程序的全部快捷键"),
        "island" => T("点刘海叫出什么，刘海两边挂什么"),
        _ => null,
    };

    /// <summary>
    /// 页名（显示用，PLAN-v37）：Pages 里存的中文显示时才翻；「片段」这一页用 mac 的显式键（Snippets，种类「片段」是单数 Snippet）。
    /// 不认得的 tag 原样返回。
    /// </summary>
    private static string PageTitle(string tag)
    {
        var title = Pages.FirstOrDefault(page => page.Tag == tag).Title ?? tag;
        return tag == "snippets" ? L10n.Id("settings.page.snippets", title) : T(title);
    }

    /// <summary>UI 截图自检：内容滚到底（设置 › 翻译的服务列表在一屏以下）。</summary>
    /// <summary>UI 截图自检：照现在的状态重建这一页（同步的状态行是建页时读的）。</summary>
    internal void RebuildForProbe() => BuildPage(_currentPage);

    internal void ScrollToEndForProbe()
    {
        _scroll.UpdateLayout();
        _scroll.ChangeView(null, _scroll.ScrollableHeight, null, disableAnimation: true);
    }

    /// <summary>
    /// UI 截图自检（PLAN-v16 E1 / E2）：弹状态或提醒的编辑框（不等它关；图标是一个系统表情，提醒的提示音是这台没有的文件、催促是自定义的 7 分钟），
    /// 滚到底用 ScrollDialogForProbe，关它用 CloseDialogsForProbe。
    /// </summary>
    internal void OpenEditorForProbe(bool reminder)
    {
        if (reminder)
        {
            var draft = Reminders.Examples()[0].Copy();
            draft.Symbol = "🍵";
            draft.Sound = Reminder.SoundChime;
            draft.Chime = Reminders.ChimeFilePrefix + "下课铃.mp3";
            draft.NagMinutes = 7;
            // 详情页（PLAN-v23 E1）：先放进这个测试档的列表，再推进它
            var settings = SettingsService.Current;
            var list = Reminders.Load(settings.Reminders);
            settings.Reminders = list.Any(item => item.Id == draft.Id) ? Reminders.Updating(list, draft) : Reminders.Adding(draft, list);
            SaveOwn();
            OpenDetail("reminders", draft.Id);
        }
        else
        {
            var draft = StatusPresets.BuiltIn()[2].Copy();
            draft.Symbol = "🍵";
            var settings = SettingsService.Current;
            var list = StatusScreenHost.Presets;
            settings.StatusScreenPresets = list.Any(item => item.Id == draft.Id) ? StatusPresets.Updating(list, draft) : StatusPresets.Adding(draft, list);
            SaveOwn();
            OpenDetail("statusScreen", draft.Id);
        }
    }

    /// <summary>UI 截图自检：开着的编辑框（详情页）里滚到底。</summary>
    internal void ScrollDialogForProbe()
    {
        _scroll.UpdateLayout();
        _scroll.ChangeView(null, _scroll.ScrollableHeight, null, disableAnimation: true);
        foreach (var popup in VisualTreeHelper.GetOpenPopupsForXamlRoot(_content.XamlRoot))
        {
            if (popup.Child is ContentDialog { Content: ScrollViewer scroll })
            {
                scroll.UpdateLayout();
                scroll.ChangeView(null, scroll.ScrollableHeight, null, disableAnimation: true);
            }
        }
    }

    internal void CloseDialogsForProbe()
    {
        if (_detail is not null)
        {
            CloseDetail();
        }

        foreach (var popup in VisualTreeHelper.GetOpenPopupsForXamlRoot(_content.XamlRoot))
        {
            if (popup.Child is ContentDialog dialog)
            {
                dialog.Hide();
            }
        }
    }

    /// <summary>启动器的「快捷键速查表」：设置窗排好版之后弹（ContentDialog 要 XamlRoot）。</summary>
    public void ShowShortcutsSheet()
    {
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            // 开着别的对话框时不弹（PLAN-v29 E5：同一时刻只能开一个 ContentDialog）
            if (_content.XamlRoot is { } root && !HasOpenPopups())
            {
                _ = ShortcutsSheet.ShowAsync(root, null);
            }
        });
    }

    /// <summary>
    /// 「X 里的按键」一行（mac 各页最后的 ShortcutsButton 那一行，N11）：一句话 + 右边「查看全部快捷键…」，
    /// 点开速查表停在这一页那一类（page = null 停在第一类）。按键说明不写进页里。
    /// </summary>
    private Border AddShortcutsRow(string? page, string title, string subtitle, string? info = null, UIElement? before = null)
    {
        // 链接的样子（mac ShortcutsButton：强调色的字、没底没框）；before：排在它左边的另一个入口
        var button = new HyperlinkButton { Content = T("查看全部快捷键…"), VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(button, T("{0}：查看全部快捷键", title));
        SettingsUi.PressText(button);
        button.Click += (_, _) => _ = ShortcutsSheet.ShowAsync(_content.XamlRoot, page);
        var card = SettingsUi.Card(title, subtitle, before is null ? button : SettingsUi.Beside(before, button), info: info);
        _content.Children.Add(card);
        return card;
    }

    /// <summary>
    /// 外观：三张 58 × 38 的缩略图（mac AppearancePicker：小桌面 + 从左上角露出来的小窗口——标题栏条 + 两条内容 + 一个强调色小点；
    /// 跟随系统一半浅一半深），选中的样子同别的缩略图行（2.5 强调色圈、名字半粗），没有说明小字。
    /// </summary>
    private Border AppearanceRow()
    {
        var keys = new[] { "system", "light", "dark" };
        var current = Math.Max(0, Array.IndexOf(keys, SettingsService.Current.Theme));
        return Thumbnails.Row(T("外观"), _ => string.Empty, null,
            // 外观的「跟随系统」英文是 Auto（mac 显式键 appearance.system；强调色、语言的各叫各的）
            new[] { L10n.Id("appearance.system", "跟随系统"), T("浅色"), T("深色") },
            index => index == 0 ? AppearanceSplit() : AppearanceDesk(index == 2),
            current,
            index =>
            {
                SettingsService.Current.Theme = keys[index];
                SettingsService.Save();
                Theme.ApplyTo(_shell);
                RepaintShell();
                BuildPage(_currentPage);
            },
            width: 58, height: 38);
    }

    /// <summary>
    /// 外观缩略图的一张（mac AppearanceThumbnail）：壁纸渐变 + 从左上角 (10, 8) 露出来的小窗口（标题栏条、一个强调色小点 + 一条字、再一条字）。
    /// half：只画斜线右边的那一半（跟随系统的深色那半，叠在浅色那张上；XAML 的 Clip 只认矩形，所以每一块都直接画成切好的多边形）。
    /// </summary>
    private static Canvas AppearanceDesk(bool dark, bool half = false)
    {
        const double width = 58;
        const double height = 38;
        var (top, bottom) = Thumbnails.Wallpaper(dark);
        var desk = new Canvas { Width = width, Height = height };

        // 斜线：顶边 62%、底边 38%
        double Cut(double y) => half ? width * (0.62 - 0.24 * y / height) : 0;
        void Block(double left, double from, double right, double to, Brush fill) => desk.Children.Add(new Microsoft.UI.Xaml.Shapes.Polygon
        {
            Fill = fill,
            Points = new PointCollection
            {
                new Windows.Foundation.Point(Math.Max(left, Cut(from)), from),
                new Windows.Foundation.Point(right, from),
                new Windows.Foundation.Point(right, to),
                new Windows.Foundation.Point(Math.Max(left, Cut(to)), to),
            },
        });

        Block(0, 0, width, height, new LinearGradientBrush
        {
            StartPoint = new Windows.Foundation.Point(0, 0),
            EndPoint = new Windows.Foundation.Point(0, 1),
            GradientStops = { new GradientStop { Color = top, Offset = 0 }, new GradientStop { Color = bottom, Offset = 1 } },
        });
        Block(10, 8, width, height, new SolidColorBrush(dark ? Theme.Argb(255, 41, 41, 41) : Theme.Argb(255, 255, 255, 255)));
        Block(10, 8, width, 15, new SolidColorBrush(dark ? Theme.Argb(255, 61, 61, 61) : Theme.Argb(255, 232, 232, 232)));
        var ink = new SolidColorBrush(dark ? Theme.Argb(56, 255, 255, 255) : Theme.Argb(33, 0, 0, 0));
        Block(23, 20, 43, 23, ink);
        Block(15, 28, 43, 31, ink);
        if (!half)
        {
            // 小点整个在斜线左边：深色那半没有它
            Thumbnails.Place(desk, new Microsoft.UI.Xaml.Shapes.Ellipse { Width = 5, Height = 5, Fill = new SolidColorBrush(Theme.AccentColor) }, 15, 19);
        }

        return desk;
    }

    /// <summary>跟随系统：沿斜线左半浅、右半深。</summary>
    private static Grid AppearanceSplit()
        => new() { Width = 58, Height = 38, Children = { AppearanceDesk(dark: false), AppearanceDesk(dark: true, half: true) } };

    /// <summary>
    /// PLAN-v7 U5：跟随系统 + 8 个色点，选中的中间有白点（mac AccentPicker）。跟随系统画成一圈彩虹（mac 系统「多色」那样的角向渐变；
    /// WinUI 没有角向渐变，七块扇形拼），选中的名字写在那颗色点正下方（不占一排的宽，mac overlay + offset），选中不另描边。
    /// </summary>
    private FrameworkElement AccentPicker()
    {
        // 色点 20、间距 10（按钮 28 宽、间距 2）
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        var current = SettingsService.Current.Accent == "brand" ? "pink" : SettingsService.Current.Accent;
        var dark = Theme.EffectiveTheme == ElementTheme.Dark;
        var options = new List<(string Key, string Name, Color? Color)>
        {
            // 强调色的「跟随系统」（mac 显式键 accent.system，英文同 mac 是 Multicolor：这一格画成 mac「多色」那样的彩虹）
            ("system", L10n.Id("accent.system", "跟随系统"), null),
        };
        foreach (var accent in AccentPalette.All)
        {
            // 色名在 Core 的 AccentPalette（中文），显示时翻
            options.Add((accent.Key, T(accent.Name), Theme.ToColor(AccentPalette.Value(accent, dark))));
        }

        foreach (var (key, name, color) in options)
        {
            var selected = string.Equals(current, key, StringComparison.OrdinalIgnoreCase);
            var dot = new Grid { Width = 20, Height = 20 };
            if (color is { } fill)
            {
                dot.Children.Add(new Microsoft.UI.Xaml.Shapes.Ellipse { Fill = new SolidColorBrush(fill) });
            }
            else
            {
                foreach (var wedge in RainbowWedges(10))
                {
                    dot.Children.Add(wedge);
                }
            }

            // 一圈发丝线（mac hairlineBorder 黑 14%）；选中的中间一个白点
            dot.Children.Add(new Microsoft.UI.Xaml.Shapes.Ellipse { Stroke = new SolidColorBrush(Theme.Argb(36, 0, 0, 0)), StrokeThickness = 1 });
            var was = _accentBefore is { } before && string.Equals(before, key, StringComparison.OrdinalIgnoreCase);
            if (selected || was)
            {
                var mark = new Microsoft.UI.Xaml.Shapes.Ellipse { Width = 6, Height = 6, Fill = new SolidColorBrush(Colors.White) };
                dot.Children.Add(mark);
                // 换了一个：新的白点从 0 弹出来，旧的缩没（mac AccentPicker .transition(.scale + opacity)，pop）
                if (selected && !was && _accentBefore is not null)
                {
                    Motion.Grow(mark, 0f);
                }
                else if (!selected)
                {
                    mark.Loaded += (_, _) => Motion.ShrinkOut(mark, 0f, () => mark.Visibility = Visibility.Collapsed, 0.5, MotionCurves.Of(MotionCurve.Pop));
                }
            }

            var button = new Button
            {
                Content = dot,
                Width = 28,
                Height = 28,
                Padding = new Thickness(0),
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                CornerRadius = new CornerRadius(14),
            };
            ToolTipService.SetToolTip(button, name);
            AutomationProperties.SetName(button, T("强调色：{0}", name));
            AutomationProperties.SetItemStatus(button, selected ? T("已选中") : string.Empty);
            button.Click += (_, _) => PickAccent(key);
            // 名字挂在色点正下方：负的左右边距让字比 28 宽也居中、不把这一格撑宽
            var cell = new StackPanel { Width = 28 };
            cell.Children.Add(button);
            var label = new TextBlock
            {
                Text = selected ? name : string.Empty,
                FontSize = 12,
                Height = 16,
                Foreground = Theme.SecondaryText(),
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.NoWrap,
                Margin = new Thickness(-40, 0, -40, 0),
                IsHitTestVisible = false,
            };
            if (selected && !was && _accentBefore is not null)
            {
                Motion.FadeIn(label, MotionCurves.FadeInSeconds);
            }

            cell.Children.Add(label);
            row.Children.Add(cell);
        }

        return row;
    }

    /// <summary>「跟随系统」那颗色点的彩虹：红橙黄绿蓝紫粉七块扇形（mac 角向渐变的颜色，取各色的浅色值），半径 radius。</summary>
    private static IEnumerable<Microsoft.UI.Xaml.Shapes.Path> RainbowWedges(double radius)
    {
        // 圆周上的点：从正上方起顺时针，degrees 度
        static Windows.Foundation.Point At(double r, double degrees)
        {
            var radians = (degrees - 90) * Math.PI / 180;
            return new Windows.Foundation.Point(r + r * Math.Cos(radians), r + r * Math.Sin(radians));
        }

        var keys = new[] { "red", "orange", "yellow", "green", "blue", "purple", "pink" };
        for (var index = 0; index < keys.Length; index++)
        {
            // 每块 360/7 度
            var from = 360.0 * index / keys.Length;
            var to = 360.0 * (index + 1) / keys.Length;
            var figure = new PathFigure { StartPoint = new Windows.Foundation.Point(radius, radius), IsClosed = true, IsFilled = true };
            figure.Segments.Add(new LineSegment { Point = At(radius, from) });
            figure.Segments.Add(new ArcSegment
            {
                Point = At(radius, to),
                Size = new Windows.Foundation.Size(radius, radius),
                SweepDirection = SweepDirection.Clockwise,
            });
            var geometry = new PathGeometry();
            geometry.Figures.Add(figure);
            var accent = AccentPalette.Find(keys[index]) ?? AccentPalette.Default;
            yield return new Microsoft.UI.Xaml.Shapes.Path { Data = geometry, Fill = new SolidColorBrush(Theme.ToColor(accent.Light)) };
        }
    }

    /// <summary>换强调色：记下、改资源，当前页重画。</summary>
    private void PickAccent(string key)
    {
        _accentBefore = SettingsService.Current.Accent;
        SettingsService.Current.Accent = key;
        SettingsService.Save();
        Theme.ApplyAccent();
        BuildPage(_currentPage);
        _accentBefore = null;
    }

    /// <summary>正在换强调色：换之前是哪一个（重画时那颗点里的白点缩掉、新的弹出来）。</summary>
    private string? _accentBefore;

    /// <summary>这扇窗里上一次画的授权标记（PermissionMark）。</summary>
    private readonly Dictionary<string, bool> _permissionsShown = new();

    /// <summary>UI 截图自检：同点那个色点（换强调色后页面里的开关要当场变色）。</summary>
    internal void PickAccentForProbe(string key) => PickAccent(key);

    /// <summary>加一张带开关的卡；返回这张卡，别的开关要原地改它的说明 / 能不能点时用（SettingsUi.SetDescription / SetEnabled）。</summary>
    private Border AddToggle(string title, string subtitle, bool value, Action<bool> changed, string? info = null)
        => AddCard(SettingsUi.Card(title, subtitle, SettingsUi.Toggle(value, changed, title), info: info));

    /// <summary>设置 › 启动器「文件搜索」两行的说明（PLAN-v25 第 2、3 批）：索引的状态、找没找到正在运行的 Everything。线程池里读，回来再填。</summary>
    private static async Task FillFileSearchStatusAsync(Border indexCard, Border everythingCard)
    {
        SearchIndexStatus.Forget();
        var (status, version) = await Task.Run(() => (SearchIndexStatus.Get(), EverythingSearch.RunningVersion()));
        var (text, problem) = FileSearchHints.Status(status);
        SettingsUi.SetDescription(indexCard, text, problem);
        SettingsUi.SetDescription(everythingCard, version is null ? T("没找到正在运行的 Everything：用 Windows 搜索") : T("找到了 Everything {0}", version));
    }

    /// <summary>
    /// 剪贴板、启动器的「面板位置」、翻译的「浮窗位置」（mac PanelPositionRow，设置焕新 A5：三张缩略图，屏幕上方 / 跟随鼠标 / 上次位置，
    /// 值 top / mouse / last，认不出的按屏幕上方）；下次打开面板时生效。
    /// </summary>
    private Border AddPanelPositionRow(string title, string current, Action<string> store, string? info = null)
    {
        var positions = new[] { "top", "mouse", "last" };
        return AddCard(Thumbnails.Row(title, Thumbnails.NoCaption,
            info ?? T("屏幕上方是鼠标所在屏幕的上方正中，跟随鼠标是光标旁边，上次位置是上次拖到的地方。"),
            new[] { T("屏幕上方"), T("跟随鼠标"), T("上次位置") },
            index => Thumbnails.PanelPosition(positions[index]),
            Math.Max(0, Array.IndexOf(positions, current)),
            index =>
            {
                store(positions[index]);
                SettingsService.Save();
            }));
    }

    /// <summary>
    /// 「面板大小」一行（PLAN-v14 V12，mac W3）：右边「恢复默认大小」——宽写回默认、行数和最高多高清成 null，没拖过时是灰的。
    /// 下次呼出生效（开着的那块不跟着动）。
    /// </summary>
    private Border AddPanelSizeCard(Func<bool> customized, Action reset, string? subtitle = null, string? info = null)
    {
        // 参数默认值只能是常量：没传时在这里取当前语言的字（PLAN-v37 §3）
        subtitle ??= T("拖面板的边改大小");
        info ??= T("拖左右两边改宽度，拖下边改最多显示几行。");
        var button = new Button { Content = T("恢复默认大小"), IsEnabled = customized() };
        AutomationProperties.SetName(button, T("恢复默认大小"));
        button.Click += (_, _) =>
        {
            reset();
            SettingsService.Save();
            button.IsEnabled = false;
        };
        return AddCard(SettingsUi.Card(T("面板大小"), subtitle, button, info: info));
    }

    private Border AddCombo(
        string title, string subtitle, string[] items, int selected, Action<int> changed, string? info = null)
        => AddCard(SettingsUi.Card(title, subtitle, SettingsUi.Combo(items, selected, changed, title), info: info));

    /// <summary>右边一组分段按钮（mac .segmented 的那几项，2–3 个短选项）。</summary>
    private Border AddSegmented(
        string title, string subtitle, string[] items, int selected, Action<int> changed, string? info = null)
        => AddCard(SettingsUi.Card(title, subtitle, SettingsUi.Segmented(items, selected, changed, title), info: info));

    /// <summary>右边一行横排单选（mac radios，3–5 个选项）。</summary>
    private Border AddRadios(
        string title, string subtitle, string[] items, int selected, Action<int> changed, string? info = null)
        => AddCard(SettingsUi.Card(title, subtitle, SettingsUi.Radios(items, selected, changed, title), info: info));

    private Border AddCard(Border card)
    {
        _content.Children.Add(card);
        return card;
    }

    /// <summary>把 PNG 字节变成一个 ImageSource（应用图标用）。</summary>
    private static ImageSource IconSource(byte[] bytes)
    {
        var image = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage();
        _ = SetImageAsync(image, bytes);
        return image;
    }

    private static async Task SetImageAsync(Microsoft.UI.Xaml.Media.Imaging.BitmapImage image, byte[] bytes)
    {
        try
        {
            using var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
            using (var writer = new Windows.Storage.Streams.DataWriter(stream))
            {
                writer.WriteBytes(bytes);
                await writer.StoreAsync();
                await writer.FlushAsync();
                writer.DetachStream();
            }

            stream.Seek(0);
            await image.SetSourceAsync(stream);
        }
        catch (Exception ex)
        {
            Log.Warn($"settings.icon-load-failed {ex.GetType().Name}");
        }
    }
}
