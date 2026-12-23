// 品牌色与深浅色。默认品牌粉 #FF4D7E；浅色背景上的强调文字用深一档 #D12A5F。
// 设置里可以换成「跟随系统」；跟随时监听 UISettings.ColorValuesChanged，系统一改强调色就重算。
// Light1–3 / Dark1–3 在 HSL 里调亮度（纯函数在 Core 的 AccentRamp），不是每个通道加减同一个常数。
//
// 第二版 §3.1：除截图 HUD（Theme.Shot）和功能家族色（Theme.Family）之外，界面里的颜色一律走
// 主题资源（Theme.Brush 按 key 取 CardBackgroundFillColorDefaultBrush 这类内置主题资源，深色 /
// 高对比度自动跟着变）。写死的颜色只剩这个文件里的两组常量。
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using Windows.UI.ViewManagement;
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static class Theme
{
    public static readonly Color BrandPink = Color.FromArgb(255, 0xFF, 0x4D, 0x7E);
    public static readonly Color BrandPinkDeep = Color.FromArgb(255, 0xD1, 0x2A, 0x5F);

    /// <summary>
    /// 截图家族的深色 HUD 皮肤（PLAN-v2 §3.1：这一套不跟深浅色变）。
    /// 只给截图遮罩的工具栏、尺寸胶囊、放大镜、标注颜色、轻提示的深色胶囊用。
    /// </summary>
    public static class Shot
    {
        /// <summary>
        /// 截图家族的强调色（PLAN-v42 样式对齐，mac Shot.accent）：跟着设置里的强调色走、取深色外观那一档（HUD 一律深色）；
        /// 原来写死品牌粉，和当前工具底块用的 Theme.AccentColor 两种粉混着用。
        /// </summary>
        public static Color Accent => AccentInDark;

        /// <summary>
        /// 截图强调色填充上的符号 / 文字（mac Shot.onAccent = onFill.dark）：白字够 3:1 就白，不够（橙、绿、黄、浅石墨）用 black 0.85。
        /// 当前工具底块上的图标、拷贝圆钮的 ✓ 用它（块 4 复查 A16：原来按全 App 的 OnAccent 挑黑白，品牌粉上会挑成黑）。
        /// </summary>
        public static Color OnAccent
        {
            get
            {
                var accent = Accent;
                var argb = AccentPalette.OnFill(((uint)accent.R << 16) | ((uint)accent.G << 8) | accent.B);
                return Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);
            }
        }
        public static readonly Color Dim = Color.FromArgb(115, 0, 0, 0);
        public static readonly Color HandleFill = Color.FromArgb(255, 255, 255, 255);
        public static readonly Color HudBackground = Color.FromArgb(255, 32, 32, 32);
        public static readonly Color HudBackgroundStrong = Color.FromArgb(235, 24, 24, 24);
        public static readonly Color HudText = Color.FromArgb(255, 255, 255, 255);
        public static readonly Color HudTextMuted = Color.FromArgb(230, 255, 255, 255);
        public static readonly Color HudTextFaint = Color.FromArgb(90, 255, 255, 255);
        public static readonly Color LabelBackground = Color.FromArgb(225, 20, 20, 20);
        public static readonly Color Outline = Color.FromArgb(255, 255, 255, 255);
        public static readonly Color Danger = Color.FromArgb(255, 235, 60, 60);
        public static readonly Color ToolbarSeparator = Color.FromArgb(60, 255, 255, 255);

        /// <summary>角落缩略图悬停时盖在图上的蒙层（mac Shot.cardScrim，black 0.35）。</summary>
        public static readonly Color CardScrim = Color.FromArgb(89, 0, 0, 0);

        /// <summary>HUD 小控件的内描边（white 0.14；增强对比度 = 高对比度开着时 white 0.35、1 宽，mac HUD.innerStroke / strokeWidth）。</summary>
        public static Color HudStroke => IncreaseContrast ? Color.FromArgb(89, 255, 255, 255) : Color.FromArgb(36, 255, 255, 255);

        public static double HudStrokeWidth => IncreaseContrast ? 1 : 0.5;

        /// <summary>灵动岛样式的轻提示（PLAN-v27 I1）：纯黑底（同 mac 的岛，深浅色都黑），详情字 white 0.7。</summary>
        public static readonly Color IslandBackground = Color.FromArgb(255, 0, 0, 0);
        public static readonly Color HudTextSecondary = Color.FromArgb(178, 255, 255, 255);
        public static readonly Color HudHover = Color.FromArgb(245, 52, 52, 52);
        public static readonly Color HudPressed = Color.FromArgb(245, 40, 40, 40);

        /// <summary>样式托盘选项分段的轨道（mac HUD.chipFill，white 0.08）和选中的那段（HUD.selectedFill，white 0.18）。</summary>
        public static readonly Color ChipFill = Color.FromArgb(20, 255, 255, 255);
        public static readonly Color SelectedFill = Color.FromArgb(46, 255, 255, 255);

        /// <summary>
        /// mac 的 HUD 刻度（PLAN-v42 样式对齐，mac Style.swift HUD）：小件的底 #D11C1C1C（胶囊、圆钮、角标、尺寸胶囊、提示、放大镜信息卡），
        /// 外圈 0.5 宽 black 0.5 的描边；字三档 white 0.95 / 0.60 / 0.40；分隔线 white 0.14；分段选中 white 0.16。
        /// 旧常量还有别处在用，先并排放着，各窗口对齐时换过来。
        /// 无障碍两档（块 4 复查 A26，mac Style.swift HUD）：系统「透明效果」关着（= 降低透明度）时底 0.97 不透明，
        /// 高对比度开着（= 增强对比度）时内描边、分隔线、选中段加深；两个开关一秒最多问一次系统（遮罩每帧读十几次）。
        /// </summary>
        public static Color HudFill => ReduceTransparency ? Color.FromArgb(247, 28, 28, 28) : Color.FromArgb(209, 28, 28, 28);
        public static readonly Color HudOutline = Color.FromArgb(128, 0, 0, 0);
        public static readonly Color HudLabel = Color.FromArgb(242, 255, 255, 255);
        public static readonly Color HudSecondaryLabel = Color.FromArgb(153, 255, 255, 255);
        public static readonly Color HudTertiaryLabel = Color.FromArgb(102, 255, 255, 255);
        public static Color HudSeparator => IncreaseContrast ? Color.FromArgb(89, 255, 255, 255) : Color.FromArgb(36, 255, 255, 255);
        public static Color HudSelectedFill => IncreaseContrast ? Color.FromArgb(82, 255, 255, 255) : Color.FromArgb(41, 255, 255, 255);

        /// <summary>晾衣绳上固定着的那几张的夹子（mac ClotheslineLayout.keptPeg）。</summary>
        public static readonly Color KeptPeg = Color.FromArgb(255, ClotheslineLayout.KeptPeg.R, ClotheslineLayout.KeptPeg.G, ClotheslineLayout.KeptPeg.B);

        // 标注的 8 色是内容色，在 Core 的 AnnotationPalette（照 mac，PLAN-v9-annotate D4）。
    }

    /// <summary>
    /// 轻提示胶囊的颜色：深色胶囊和截图的 HUD 一样不跟深浅色变，提示的语气靠底色区分。
    /// </summary>
    public static class Capsule
    {
        public static readonly Color Normal = Color.FromArgb(235, 32, 32, 32);
        public static readonly Color Warning = Color.FromArgb(240, 194, 65, 12);
        public static readonly Color Error = Color.FromArgb(240, 185, 28, 28);
        public static readonly Color Text = Color.FromArgb(255, 255, 255, 255);
        public static readonly Color TextMuted = Color.FromArgb(210, 255, 255, 255);
    }

    /// <summary>
    /// 功能的颜色（PLAN-v47，照 mac 界面做减法 A1 A2，2026-12-22）：一个分组一种、组内靠图形区分，原来一个功能一种、多到认不出谁是谁。
    /// 分组就是设置侧栏的两组和插件页的四组。**新功能进哪组就用哪组的，不再调新色**；红只留给危险操作和「正在录」，粉是强调色，这里都不用。
    /// 只用在图标块上；颜色取苹果系统色，浅 / 深各一档。
    /// </summary>
    public static class Family
    {
        /// <summary>文字与搜索：剪贴板、启动器（命令、网址、搜索、计算）、翻译（systemBlue）。</summary>
        public static Color Text => Value(0x007AFF, 0x0A84FF);

        /// <summary>截图与录制（systemOrange）；色块上的符号用黑（<see cref="OnTile"/>）。</summary>
        public static Color Capture => Value(0xFF9500, 0xFF9F0A);

        /// <summary>记录与提醒：片段、便签、提醒（systemYellow）；色块上的符号用黑。</summary>
        public static Color Notes => Value(0xFFCC00, 0xFFD60A);

        /// <summary>桌面：资源管理器右键、窗口布局、窗口切换器、顶部胶囊。偏绿的青（mac Style.Family.desktop：系统的 teal 偏蓝，和文字那组分不开）。</summary>
        public static Color Desktop => Value(0x17A39C, 0x219E95);

        /// <summary>键盘与鼠标：快捷键、App 快捷键、鼠标按键、平滑滚动。石板蓝（mac Style.Family.input），比通用的灰看得出偏蓝。</summary>
        public static Color Input => Value(0x617899, 0x758CB0);

        /// <summary>睡眠与屏幕：状态屏、保持唤醒、睡眠关蓝牙（systemIndigo）。</summary>
        public static Color Display => Value(0x5856D6, 0x5E5CE6);

        /// <summary>不归哪一组的：通用、插件页、授权、应用、文件（systemGray）。</summary>
        public static Color General => Value(0x8E8E93, 0x98989D);

        /// <summary>种类 / 功能 / 插件的键（启动器的种类、设置页的 tag、Features.Key）→ 那一组的颜色。新键在这里归组，别另写颜色。</summary>
        public static Color For(string key) => key switch
        {
            "text" or "clipboard" or "launcher" or "command" or "translate" or "calculator" or "url" or "search" or "web" => Text,
            "capture" or "screenshot" or "recording" or "record" => Capture,
            "notes" or "reminders" or "snippets" => Notes,
            "desktop" or "finderMenu" or "windowLayout" or "windowSwitcher" or "island" => Desktop,
            "input" or "shortcut" or "hotkey" or "hotkeys" or "appShortcuts" or "smoothScroll" or "mouseButtons" => Input,
            "display" or "statusScreen" or "keepAwake" or "bluetoothSnooze" => Display,
            // 要当心、有问题的那几行（下载来的脚本）：系统橙（mac 直接写 systemOrange），正好就是截图那组的橙
            "warning" => Capture,
            _ => General,
        };

        /// <summary>种类色块上的符号色（mac Style.Family.onTile）：白；黄、橙上白色只有约 1.5:1 / 2.2:1，换成黑 85%。</summary>
        public static Color OnTile(string key)
        {
            var color = For(key);
            return color.Equals(Notes) || color.Equals(Capture) ? Color.FromArgb(217, 0, 0, 0) : Color.FromArgb(255, 255, 255, 255);
        }

        /// <summary>图标块的衬底色：家族色压到 12% 左右（旧的淡底画法，过渡期保留）。</summary>
        public static Brush Tint(Color color, byte alpha = 28)
            => new SolidColorBrush(Color.FromArgb(alpha, color.R, color.G, color.B));

        public static Brush Tint(string key, byte alpha = 28) => Tint(For(key), alpha);

        /// <summary>U3 的 24 图标块：家族色从上往下 0.95 → 0.75 的渐变（家族名见 KindTile.FamilyOf）。</summary>
        public static Brush Tile(string family)
        {
            var color = For(family);
            var gradient = new LinearGradientBrush
            {
                StartPoint = new Windows.Foundation.Point(0, 0),
                EndPoint = new Windows.Foundation.Point(0, 1),
            };
            gradient.GradientStops.Add(new GradientStop
            {
                Offset = 0,
                Color = Color.FromArgb(242, color.R, color.G, color.B),
            });
            gradient.GradientStops.Add(new GradientStop
            {
                Offset = 1,
                Color = Color.FromArgb(191, color.R, color.G, color.B),
            });
            return gradient;
        }
    }

    /// <summary>浅 / 深两档取一档。</summary>
    public static Color Value(uint light, uint dark)
        => ToColor(EffectiveTheme == ElementTheme.Dark ? dark : light);

    public static Color ToColor(uint rgb)
        => Color.FromArgb(255, (byte)((rgb >> 16) & 0xFF), (byte)((rgb >> 8) & 0xFF), (byte)(rgb & 0xFF));

    /// <summary>代码里要拼颜色时走这里（Alpha 明确给）；界面文件不再直接写 Color.FromArgb。</summary>
    public static Color Argb(byte alpha, byte red, byte green, byte blue)
        => Windows.UI.Color.FromArgb(alpha, red, green, blue);

    /// <summary>当前强调色（跟随系统时读系统色）。</summary>
    public static Color AccentColor
    {
        get
        {
            if (SettingsService.Current.Accent == "system")
            {
                try
                {
                    return new UISettings().GetColorValue(UIColorType.Accent);
                }
                catch
                {
                    return BrandPink;
                }
            }

            var palette = AccentPalette.FromSetting(SettingsService.Current.Accent, EffectiveTheme == ElementTheme.Dark);
            return ToColor(AccentPalette.Value(palette, EffectiveTheme == ElementTheme.Dark));
        }
    }

    /// <summary>
    /// 当前强调色在深色外观下的那一档（截图的 HUD 一律深色，mac Shot.accent）。跟随系统时取系统强调色的深色档
    /// （WinUI 深色主题的强调填充用 AccentLight2，块 4 复查 A24）。按设置值缓存，跟随系统时一秒最多问一次系统
    /// （遮罩每帧读十几次，原来每读一次 new UISettings()，块 4 复查 B7）。
    /// </summary>
    public static Color AccentInDark
    {
        get
        {
            var setting = SettingsService.Current.Accent;
            var now = Environment.TickCount64;
            if (setting == _darkAccentKey && (setting != "system" || now - _darkAccentAt < 1000))
            {
                return _darkAccent;
            }

            if (setting == "system")
            {
                try
                {
                    _darkAccent = new UISettings().GetColorValue(UIColorType.AccentLight2);
                }
                catch
                {
                    _darkAccent = BrandPink;
                }
            }
            else
            {
                _darkAccent = ToColor(AccentPalette.Value(AccentPalette.FromSetting(setting, true), true));
            }

            _darkAccentKey = setting;
            _darkAccentAt = now;
            return _darkAccent;
        }
    }

    private static string? _darkAccentKey;
    private static long _darkAccentAt;
    private static Color _darkAccent;

    /// <summary>系统「透明效果」关着（mac 的「降低透明度」）。一秒最多问一次。</summary>
    public static bool ReduceTransparency
    {
        get
        {
            RefreshAccess();
            return _reduceTransparency;
        }
    }

    /// <summary>高对比度开着（mac 的「增强对比度」）。一秒最多问一次。</summary>
    public static bool IncreaseContrast
    {
        get
        {
            RefreshAccess();
            return _increaseContrast;
        }
    }

    private static long _accessAt = long.MinValue / 2;
    private static bool _reduceTransparency;
    private static bool _increaseContrast;

    private static void RefreshAccess()
    {
        var now = Environment.TickCount64;
        if (now - _accessAt < 1000)
        {
            return;
        }

        _accessAt = now;
        try
        {
            _reduceTransparency = !new UISettings().AdvancedEffectsEnabled;
        }
        catch
        {
            _reduceTransparency = false;
        }

        _increaseContrast = IsHighContrast;
    }

    /// <summary>填充上的符号色（键帽主动作、图标）。</summary>
    public static Color OnAccentColor
    {
        get
        {
            var accent = AccentColor;
            var rgb = ((uint)accent.R << 16) | ((uint)accent.G << 8) | accent.B;
            return ToColor(AccentPalette.OnAccent(rgb));
        }
    }

    /// <summary>浅色背景上的强调文字（对比度 ≥ 4.5:1）。</summary>
    public static Color AccentTextColor
    {
        get
        {
            var accent = AccentColor;
            var rgb = ((uint)accent.R << 16) | ((uint)accent.G << 8) | accent.B;
            return ToColor(AccentPalette.AccentText(rgb, EffectiveTheme == ElementTheme.Dark));
        }
    }

    /// <summary>
    /// 按 key 取主题资源里的画刷，**按设置里选的那套深浅色**（REVIEW R4）：先找
    /// `ThemeDictionaries[Dark / Light / HighContrast]`，取不到再退回应用资源，最后用兜底色。
    /// 浅 / 深色时只取 Styles.xaml 的 `Kitty.*`（字面色）；WinUI 自己的（TextFillColor*、SystemFillColor*）直接给兜底色，
    /// 调用方按 EffectiveTheme 算好：那些画刷全 App 共用一份、颜色是 {ThemeResource} 绑着的，从代码里取按的是 App 的主题
    /// （跟系统，R15 实测 Default 也解出浅色），还会把那一份改掉——设置里选深色、系统是浅色时，模板里引用同一份的
    /// 开关圆点、输入框的字跟着变成浅色那套的黑（2026-11-01 用户截图）。高对比度时整个 App 都是 HC，对得上，照旧取系统的。
    /// 不跟深浅色变的常量（截图 HUD、胶囊、家族色）本来就不走这里。
    /// </summary>
    public static Brush Brush(string key, Color fallback)
    {
        var themeKey = ThemeKey;
        if (themeKey != "HighContrast" && !key.StartsWith("Kitty.", StringComparison.Ordinal))
        {
            return new SolidColorBrush(fallback);
        }

        try
        {
            if (Application.Current?.Resources is { } resources)
            {
                // 深色先找 Dark（Styles.xaml），再退回 Default。
                var keys = themeKey == "Default" ? new[] { "Dark", "Default" } : new[] { themeKey };
                foreach (var dictionaryKey in keys)
                {
                    if (FindTheme(resources, dictionaryKey, key, depth: 0) is { } themed &&
                        themed.TryGetValue(key, out var themedValue) &&
                        themedValue is Brush themedBrush)
                    {
                        return themedBrush;
                    }
                }
            }

            if (Application.Current?.Resources is { } fallbackResources &&
                fallbackResources.TryGetValue(key, out var value) &&
                value is Brush brush)
            {
                return brush;
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"theme.resource-missing {key} {ex.GetType().Name}");
        }

        return new SolidColorBrush(fallback);
    }

    /// <summary>
    /// 字号只有六档（PLAN-v47，照 mac Style.FontSize，界面做减法 A6，2026-12-22：原来写死的有二十多种，差 1 点分不出主次）。
    /// **界面里的字不写数字，从这里取**。换算照 PLAN-v7 §2.1：Segoe UI 同号的字比 SF 小一圈，20 以下各加 1（11 / 13 / 15 → 12 / 14 / 16），
    /// 20、28 和等宽 12 不动——正好也是 Windows 自己的 Caption / Body / Subtitle / Title。选中不换字重；主次先靠颜色和字重分，不再加一档字号。
    /// 不归它管的：符号（按各自的格子定）、键帽（10.5）、角标、缩略图和预览里画的小件、顶部胶囊、截图工具栏和 HUD、长截图面板、
    /// 状态屏的告示大字、用户自己能选字号的便签正文。
    /// </summary>
    public static class Size
    {
        /// <summary>说明、元信息、底栏、计数、分组标题、小标签（mac caption 11）。</summary>
        public const double Caption = 12;

        /// <summary>正文、按钮、控件、剪贴板行标题（mac body 13）。</summary>
        public const double Body = 14;

        /// <summary>启动器行标题、空状态标题、搜索框，和要读的长文字（译文）（mac title 15）。</summary>
        public const double Title = 16;

        /// <summary>小标题、搜索线、词头、颜色 HEX、便签标题框（mac heading 20）。</summary>
        public const double Heading = 20;

        /// <summary>大数字（计算结果）、整页的标题（关于页、引导）（mac figure 28）。</summary>
        public const double Figure = 28;

        /// <summary>代码、路径（等宽，同一个字号看着比正文大，所以小一点）（mac code 12）。</summary>
        public const double Code = 12;
    }

    /// <summary>PLAN-v7 §2.1：从 Styles.xaml 取字号；取不到给 14。</summary>
    public static double FontSize(string key)
        => Application.Current?.Resources.TryGetValue(key, out var value) == true && value is double size
            ? size
            : 14;

    /// <summary>PLAN-v7 §2.1：从 Styles.xaml 取圆角。</summary>
    public static CornerRadius Corner(string key)
        => Application.Current?.Resources.TryGetValue(key, out var value) == true && value is CornerRadius radius
            ? radius
            : new CornerRadius(4);

    /// <summary>
    /// PLAN-v7 §2.1：从 Styles.xaml 取样式（WinUI 自带的 AccentButtonStyle 也从这里取）。
    /// Release AOT 下资源字典里的对象按运行时类名建托管包装：程序里 Style 只出现在 as / is 里时 ILC 不留它的构造，
    /// CsWinRT 只能给一个通用的 IInspectable 包装，`as Style` 得 null——设置卡整套样式（底色、描边、内边距、圆角）
    /// 和键帽在 Release 里都没了，Debug 正常（2026-11-15）。认不出时按指针包成 Style；这一处 FromAbi 也让 Style 的构造
    /// 留了下来，实测之后取到的直接就是 Style。别处取样式一律走这里，别写 `Resources[...] as Style`。
    /// </summary>
    public static Style? Style(string key)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var value) != true)
        {
            return null;
        }

        return value switch
        {
            Style style => style,
            WinRT.IWinRTObject native => Microsoft.UI.Xaml.Style.FromAbi(native.NativeObject.ThisPtr),
            _ => null,
        };
    }

    /// <summary>Debug 自检：三套主题各取一次卡片底色，颜色要不一样（R15）。</summary>
    public static void VerifyThemeResources()
    {
        try
        {
            Log.Info($"theme.check effective={EffectiveTheme} card={((SolidColorBrush)CardBackground()).Color} " +
                     $"secondary={((SolidColorBrush)SecondaryText()).Color} accent={AccentColor}");
        }
        catch (Exception ex)
        {
            Log.Warn($"theme.check-failed {ex.GetType().Name}");
        }
    }

    /// <summary>设置里选的外观（「跟随系统」时看系统的）。</summary>
    public static ElementTheme EffectiveTheme => ElementTheme switch
    {
        ElementTheme.Light => ElementTheme.Light,
        ElementTheme.Dark => ElementTheme.Dark,
        _ => Application.Current?.RequestedTheme == ApplicationTheme.Dark
            ? ElementTheme.Dark
            : ElementTheme.Light,
    };

    /// <summary>系统开着高对比度（便签纸上的次要字、标记按「增强对比度」那一档取，PLAN-v13）。</summary>
    public static bool IsHighContrast
    {
        get
        {
            try
            {
                return new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast;
            }
            catch
            {
                return false;
            }
        }
    }

    private static string ThemeKey
    {
        get
        {
            try
            {
                var settings = new Windows.UI.ViewManagement.AccessibilitySettings();
                if (settings.HighContrast)
                {
                    return "HighContrast";
                }
            }
            catch
            {
                // 读不到辅助功能设置就按普通深浅色。
            }

            return EffectiveTheme == ElementTheme.Dark ? "Default" : "Light";
        }
    }

    /// <summary>找某一套主题、并且里面真有这个 key 的字典（R15：不能碰到一个空字典就返回）。</summary>
    private static ResourceDictionary? FindTheme(
        ResourceDictionary dictionary, string themeKey, string resourceKey, int depth)
    {
        if (depth > 4)
        {
            return null;
        }

        try
        {
            if (dictionary.ThemeDictionaries.TryGetValue(themeKey, out var themed) &&
                themed is ResourceDictionary themedDictionary &&
                themedDictionary.ContainsKey(resourceKey))
            {
                return themedDictionary;
            }
        }
        catch
        {
            // 有的字典没有 ThemeDictionaries，忽略。
        }

        foreach (var merged in dictionary.MergedDictionaries)
        {
            if (FindTheme(merged, themeKey, resourceKey, depth + 1) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>设置卡的底色（PLAN-v7：从 Styles.xaml 的 Kitty.Card 取，跟着当前深浅色）。</summary>
    public static Brush CardBackground()
        => Brush("Kitty.Card", EffectiveTheme == ElementTheme.Dark
            ? Color.FromArgb(0x0F, 255, 255, 255)
            : Color.FromArgb(0x8C, 255, 255, 255));

    /// <summary>主要文字（代码里要显式给前景时）：按设置里选的那套直接给颜色，高对比度取系统的（见 Brush）。</summary>
    public static Brush PrimaryText() => Brush("TextFillColorPrimaryBrush", Value(0x1A1A1A, 0xFFFFFF));

    /// <summary>次要文字。同 PrimaryText（R15）。</summary>
    public static Brush SecondaryText() => Brush("TextFillColorSecondaryBrush", Value(0x606060, 0xBEBEBE));

    /// <summary>三级文字（启动器的种类、分组标题）。同 PrimaryText（R15）。</summary>
    public static Brush TertiaryText() => Brush("TextFillColorTertiaryBrush", Value(0x808080, 0x969696));

    /// <summary>设置卡的实色近似（渐隐遮罩的终点）。</summary>
    public static Color CardColor()
        => ((SolidColorBrush)Brush("Kitty.CardSolid", EffectiveTheme == ElementTheme.Dark
            ? Color.FromArgb(255, 0x2B, 0x2B, 0x2B)
            : Color.FromArgb(255, 0xFB, 0xFB, 0xFB))).Color;

    /// <summary>翻译卡左上角服务徽标的底色（按厂商挑，AI 服务再按协议）。</summary>
    public static Brush ServiceBadge(string vendor)
    {
        var color = vendor switch
        {
            "zhipu" => Color.FromArgb(255, 16, 122, 87),
            "baidu" => Color.FromArgb(255, 41, 98, 255),
            "youdao" => Color.FromArgb(255, 216, 52, 45),
            "google" => Color.FromArgb(255, 66, 133, 244),
            "deepl" => Color.FromArgb(255, 15, 43, 124),
            "microsoft" => Color.FromArgb(255, 0, 120, 212),
            "volcengine" => Color.FromArgb(255, 22, 93, 255),
            "tencent" => Color.FromArgb(255, 0, 91, 234),
            "youdaoDict" => Color.FromArgb(255, 0xE1, 0x25, 0x1B),
            "bilibili" => Color.FromArgb(255, 0x00, 0xA1, 0xD6),
            "apple" => Color.FromArgb(255, 0x5E, 0x5C, 0xE6),
            "ai:azure" => Color.FromArgb(255, 0, 120, 212),
            "ai:anthropic" => Color.FromArgb(255, 209, 128, 69),
            "ai:openai" => Color.FromArgb(255, 16, 163, 127),
            _ => Family.Text,
        };
        return new SolidColorBrush(color);
    }

    /// <summary>危险 / 错误色（快捷键被占用、错误卡）：和危险按钮、危险菜单项同一个（mac 只有一个 Style.danger）。</summary>
    public static Brush Critical() => Brush("Kitty.Danger", Value(0xC42B1C, 0xFF6B5B));

    /// <summary>警告 / 设置问题色。</summary>
    public static Brush Caution() => Brush("SystemFillColorCautionBrush", Value(0x9D5D00, 0xFCE100));

    /// <summary>成功色（连接正常、已同步）。</summary>
    public static Brush Success() => Brush("SystemFillColorSuccessBrush", Value(0x0F7B0F, 0x6CCB5F));

    /// <summary>窗口标题栏跟着设置里的深浅色走（REVIEW R4）。</summary>
    public static void ApplyTitleBar(Microsoft.UI.Windowing.AppWindow window)
    {
        try
        {
            window.TitleBar.PreferredTheme = EffectiveTheme == ElementTheme.Dark
                ? Microsoft.UI.Windowing.TitleBarTheme.Dark
                : Microsoft.UI.Windowing.TitleBarTheme.Light;
        }
        catch (Exception ex)
        {
            Log.Warn($"theme.titlebar-failed {ex.GetType().Name}");
        }
    }

    private static UISettings? _systemSettings;

    public static ElementTheme ElementTheme => SettingsService.Current.Theme switch
    {
        "light" => ElementTheme.Light,
        "dark" => ElementTheme.Dark,
        _ => ElementTheme.Default,
    };

    /// <summary>启动时调一次：系统强调色改了（设置里选「跟随系统」时）重算资源。</summary>
    public static void WatchSystemAccent()
    {
        if (_systemSettings is not null)
        {
            return;
        }

        try
        {
            var dispatcher = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
            _systemSettings = new UISettings();
            _systemSettings.ColorValuesChanged += (_, _) =>
            {
                // 事件在后台线程上：回 UI 线程再改资源字典。
                dispatcher?.TryEnqueue(() =>
                {
                    if (SettingsService.Current.Accent == "system")
                    {
                        ApplyAccent();
                    }
                });
            };
        }
        catch (Exception ex)
        {
            Log.Warn($"theme.accent-watch-failed {ex.GetType().Name}");
        }
    }

    public static void ApplyAccent()
    {
        var resources = Application.Current.Resources;
        var accent = AccentColor;
        var accentText = AccentTextColor;
        var onAccent = OnAccentColor;
        resources["Kitty.Accent"] = new SolidColorBrush(accent);
        resources["Kitty.AccentText"] = new SolidColorBrush(accentText);
        resources["Kitty.OnAccent"] = new SolidColorBrush(onAccent);
        // 老控件还在用 SystemAccentColor*：照旧写，让系统控件也跟着变。
        resources["SystemAccentColor"] = accent;
        var ramp = new AccentRamp.Rgb(accent.R, accent.G, accent.B);
        var steps = AccentRamp.Steps;
        resources["SystemAccentColorLight1"] = Ramp(ramp, steps[0]);
        resources["SystemAccentColorLight2"] = Ramp(ramp, steps[1]);
        resources["SystemAccentColorLight3"] = Ramp(ramp, steps[2]);
        resources["SystemAccentColorDark1"] = Ramp(ramp, steps[3]);
        resources["SystemAccentColorDark2"] = Ramp(ramp, steps[4]);
        resources["SystemAccentColorDark3"] = Ramp(ramp, steps[5]);
        RefreshAccentBrushes(resources, accent, Ramp(ramp, steps[1]), Ramp(ramp, steps[2]), Ramp(ramp, steps[3]), Ramp(ramp, steps[4]), Ramp(ramp, steps[5]));
    }

    /// <summary>
    /// 主题字典里由强调色派生的画刷（开关的填充、侧栏选中条、链接字……）在第一次用时就按当时的颜色建好了，之后改
    /// SystemAccentColor* 它们不跟着变，要等新开的窗口（2026-11-12 用户反馈：换强调色后开关还是旧颜色）。这里把浅 / 深两套里
    /// 这些画刷的颜色就地改掉（透明度留着），开着的窗口当场变。对应关系照 WinUI 的 Common_themeresources（浅色用 Dark1–3、深色用 Light2–3）。
    /// </summary>
    private static void RefreshAccentBrushes(ResourceDictionary root, Color accent, Color light2, Color light3, Color dark1, Color dark2, Color dark3)
    {
        var light = new Dictionary<string, Color>
        {
            ["AccentFillColorDefaultBrush"] = dark1,
            ["AccentFillColorSecondaryBrush"] = dark1,
            ["AccentFillColorTertiaryBrush"] = dark1,
            ["AccentTextFillColorPrimaryBrush"] = dark2,
            ["AccentTextFillColorSecondaryBrush"] = dark3,
            ["AccentTextFillColorTertiaryBrush"] = dark1,
            ["AccentFillColorSelectedTextBackgroundBrush"] = accent,
        };
        var dark = new Dictionary<string, Color>
        {
            ["AccentFillColorDefaultBrush"] = light2,
            ["AccentFillColorSecondaryBrush"] = light2,
            ["AccentFillColorTertiaryBrush"] = light2,
            ["AccentTextFillColorPrimaryBrush"] = light3,
            ["AccentTextFillColorSecondaryBrush"] = light3,
            ["AccentTextFillColorTertiaryBrush"] = light2,
            ["AccentFillColorSelectedTextBackgroundBrush"] = accent,
        };
        var changed = 0;
        void Walk(ResourceDictionary dictionary)
        {
            foreach (var (themeKey, themed) in dictionary.ThemeDictionaries)
            {
                var table = themeKey as string == "Light" ? light : themeKey as string is "Dark" or "Default" ? dark : null;
                if (table is null || themed is not ResourceDictionary theme)
                {
                    continue;
                }

                foreach (var (key, color) in table)
                {
                    if (theme.TryGetValue(key, out var value) && value is SolidColorBrush brush)
                    {
                        brush.Color = color;
                        changed++;
                    }
                }
            }

            foreach (var merged in dictionary.MergedDictionaries)
            {
                Walk(merged);
            }
        }

        try
        {
            Walk(root);
        }
        catch (Exception ex)
        {
            Log.Warn($"theme.accent-brushes-failed {ex.GetType().Name}");
        }

        Log.Info($"theme.accent-brushes changed={changed}");
    }

    public static void ApplyTo(FrameworkElement element)
    {
        element.RequestedTheme = ElementTheme;
    }

    private static Color Ramp(AccentRamp.Rgb color, double amount)
    {
        var scaled = AccentRamp.Scale(color, amount);
        return Color.FromArgb(255, scaled.R, scaled.G, scaled.B);
    }
}
