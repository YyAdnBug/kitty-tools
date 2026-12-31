// 设置 › 平滑滚动（插件，PLAN-v31，照 mac Settings/SmoothScrollTab.swift）。从 设置 › 插件 推进来；顶上没有「启用」，页底「关于这个插件」（AddPluginAbout）。
// 五组（PLAN-v56 照 mac 0.12.0 补齐，滚动模式、按住 Ctrl 时是 PLAN-v74）：「滚动」——滚动模式（经典 / 柔和，平滑程度拉到最左时灰着）、平滑程度
//   （轻 ↔ 重，小字写拨一格约滑几秒，跟着模式、程度、距离变）、滚动距离（近 ↔ 远，旁边写百分比）、快速拨时滚得更远、左右滚动也平滑、
//   滚动模式和两条滑块的「恢复默认」；
// 「修饰键」——按住 Alt / Win 时各选原样、滚快、滚慢（mac 的 ⌥ / ⌃），按住 Ctrl 时交给程序还是平滑缩放（mac 的 ⌘）；ⓘ 说 Shift 固定；
// 「方向」——鼠标上下 / 左右反向（只反鼠标，触控板不变）；
// 「鼠标按键 ›」——一行指到 快捷键 › 鼠标按键（.MouseButtons.cs；中键、侧键设动作不归这个插件）；
// 「屏幕边上的滚轮」——画一块屏幕，四条边各挨着一个下拉（关 / 亮度 / 音量；这台电脑一块能调亮度的屏都没有时没有「亮度」）；
// 「在这些程序里停用」——同剪贴板「不记录这些应用里的复制」那张名单（exe 名）；停用 = 不平滑、反向照旧（PLAN-v45 R245，mac issue #89），
//   按指针下面那扇窗口的程序算，两处 ⓘ 都这么写。
// mac 的「权限」一组（辅助功能）Windows 没有：低级鼠标钩子不要授权；钩子装不上、别的改滚轮的工具开着时页底一行橙字（mac 在「权限」组的页脚）。
// 行为在 SmoothScroll/。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    private bool _smoothScrollHooked;

    private void BuildSmoothScroll()
    {
        SetPluginBack();
        AddHeader(PageHeader("smoothScroll"));
        var settings = SettingsService.Current;
        if (!_smoothScrollHooked)
        {
            // 钩子起停、查完能不能调亮度：正看着这一页就重画（橙字、「亮度」那一档跟上）
            _smoothScrollHooked = true;
            void Changed() => DispatcherQueue.TryEnqueue(RebuildSmoothScrollIfShowing);
            SmoothScrollHost.Changed += Changed;
            Brightness.Probed += RebuildSmoothScrollIfShowing;
            _releases.Add(() =>
            {
                SmoothScrollHost.Changed -= Changed;
                Brightness.Probed -= RebuildSmoothScrollIfShowing;
            });
        }

        // 滚动
        _content.Children.Add(SettingsUi.Section(T("滚动"), null,
            T("平滑只管鼠标的滚轮，一格一格的和高分辨率的都算；精确式触控板本来就滑着滚，照系统的。按住修饰键时做什么在「修饰键」里。滑着的时候点一下鼠标就停下。")));
        // 两条滑块拖过就拖不回原来那一格（mac 2f28573d）：「滚动」组下面右边「恢复默认」管滚动模式和这两条（mac ResetDefaultsButton、
        // SmoothScrollTab.resetKeys）：一个都没改过时灰着、改了当场亮；点了不先问，顶部提示「已恢复默认」带「撤销」
        var defaults = new ScrollSettings();
        var reset = new Button { Content = L10n.Id("settings.restoreDefaults", "恢复默认"), HorizontalAlignment = HorizontalAlignment.Right };
        AutomationProperties.SetName(reset, T("恢复默认（滚动模式、平滑程度、滚动距离）"));
        void Recheck() => reset.IsEnabled = ScrollSmoothing.ParseMode(settings.SmoothScrollMode) != defaults.Mode ||
            settings.SmoothScrollStrength != defaults.Strength || settings.SmoothScrollSpeed != defaults.Speed;
        Border? strengthCard = null;
        // 滑几秒跟着模式、程度、距离三样变
        void Rehint()
        {
            if (strengthCard is not null)
            {
                SettingsUi.SetDescription(strengthCard, SmoothGlideHint(settings));
            }
        }

        var modeCard = AddScrollModeRow(() =>
        {
            Recheck();
            Rehint();
        });
        var strengthRow = SmoothSlider(T("平滑程度"), 0, 100, 1, Math.Clamp(settings.SmoothScrollStrength, 0, 100), T("轻"), T("重"), null, value =>
        {
            settings.SmoothScrollStrength = value;
            SettingsService.Save();
            Recheck();
            Rehint();
            SettingsUi.SetEnabled(modeCard, value > 0);
        });
        strengthCard = SettingsUi.Card(T("平滑程度"), SmoothGlideHint(settings), strengthRow);
        _content.Children.Add(Anchor("smoothScroll.strength", strengthCard));
        var speedRow = SmoothSlider(T("滚动距离"), ScrollSettings.MinSpeed, ScrollSettings.MaxSpeed, 10,
            Math.Clamp(settings.SmoothScrollSpeed, ScrollSettings.MinSpeed, ScrollSettings.MaxSpeed), T("近"), T("远"), value => value + "%", value =>
            {
                settings.SmoothScrollSpeed = value;
                SettingsService.Save();
                Recheck();
                Rehint();
            });
        var speedCard = SettingsUi.Card(T("滚动距离"), T("拨一格滚多远；跟着 设置 › 蓝牙和其他设备 › 鼠标 里「一次滚动多少行」一起变"), speedRow);
        _content.Children.Add(Anchor("smoothScroll.distance", speedCard));
        Anchor("smoothScroll.acceleration", AddToggle(T("快速拨时滚得更远"), ScrollAccelerationHint(),
            settings.SmoothScrollAccelerates, isOn =>
            {
                settings.SmoothScrollAccelerates = isOn;
                SettingsService.Save();
            }));
        Anchor("smoothScroll.horizontal", AddToggle(T("左右滚动也平滑"), T("横着的滚轮、按住 Shift 拨的；关掉后左右照系统原样，反向照旧"),
            settings.SmoothScrollHorizontal, isOn =>
            {
                settings.SmoothScrollHorizontal = isOn;
                SettingsService.Save();
            }));
        var strengthSlider = strengthRow.Children.OfType<Slider>().First();
        var speedSlider = speedRow.Children.OfType<Slider>().First();

        // 写进设置；这一页还开着时滑块跟上（滑块自己的 ValueChanged 照常存、改说明，不整页重建；模式换了的下拉框跟着重画）
        void Put(GlideMode mode, int strength, int speed)
        {
            var same = ScrollSmoothing.ParseMode(settings.SmoothScrollMode) == mode;
            settings.SmoothScrollMode = ScrollSmoothing.ModeValue(mode);
            settings.SmoothScrollStrength = strength;
            settings.SmoothScrollSpeed = speed;
            SettingsService.Save();
            if (same && strengthSlider.IsLoaded)
            {
                strengthSlider.Value = strength;
                speedSlider.Value = speed;
                Recheck();
            }
            else
            {
                // 撤销时这一页已经重建过（钩子起停）：新的那页照设置重画
                RebuildSmoothScrollIfShowing();
            }
        }

        reset.Click += (_, _) =>
        {
            var (mode, strength, speed) = (ScrollSmoothing.ParseMode(settings.SmoothScrollMode), settings.SmoothScrollStrength, settings.SmoothScrollSpeed);
            var count = (mode != defaults.Mode ? 1 : 0) + (strength != defaults.Strength ? 1 : 0) + (speed != defaults.Speed ? 1 : 0);
            if (count == 0)
            {
                return;
            }

            Put(defaults.Mode, defaults.Strength, defaults.Speed);
            Log.Info($"settings.reset smoothScroll keys={count}");
            NoticeHost.ShowWith(T("已恢复默认"), T("{0}改回了 {1} 项", $"{SettingsIndex.PageTitle("smoothScroll")} › {T("滚动")}", count), NoticeTone.Success, Glyphs.Reset, null,
                new NoticeAction(T("撤销"), () =>
                {
                    // 只放回现在还是默认的那几项（恢复之后又改过的、同步落下的不盖，同 mac SettingsReset.restore）
                    var now = ScrollSmoothing.ParseMode(settings.SmoothScrollMode);
                    Put(now == defaults.Mode ? mode : now,
                        settings.SmoothScrollStrength == defaults.Strength ? strength : settings.SmoothScrollStrength,
                        settings.SmoothScrollSpeed == defaults.Speed ? speed : settings.SmoothScrollSpeed);
                    Log.Info($"settings.reset-undo smoothScroll keys={count}");
                }));
        };
        Recheck();
        _content.Children.Add(reset);

        // 修饰键：mac 的 ⌥ / ⌃ / ⌘ 换成 Alt / Win / Ctrl（设置的键名照 mac）；Ctrl + 滚轮在 Windows 上是缩放，和 mac 的 ⌘ 一样
        _content.Children.Add(SettingsUi.Section(T("修饰键"), null, ScrollModifiersInfo()));
        Anchor("smoothScroll.optionKey", AddWheelModifier(T("按住 Alt 时"), settings.SmoothScrollOptionAction, value => settings.SmoothScrollOptionAction = value));
        Anchor("smoothScroll.controlKey", AddWheelModifier(T("按住 Win 时"), settings.SmoothScrollControlAction, value => settings.SmoothScrollControlAction = value));
        AddScrollZoomRow();

        // 方向
        _content.Children.Add(SettingsUi.Section(T("方向"), null, T("反向只管这台电脑接的鼠标，不跟着同步；下面停用的程序里照样反向。新一点的 Windows 11 在 设置 › 蓝牙和其他设备 › 鼠标 里也能改滚动方向：两边都反过来，就等于没反。")));
        Anchor("smoothScroll.reverseVertical", AddToggle(T("鼠标上下反向"), T("打开后滚轮的方向反过来：往下拨，页面往上走；触控板不变"),
            settings.SmoothScrollReverseVertical, isOn =>
            {
                settings.SmoothScrollReverseVertical = isOn;
                SettingsService.Save();
            }));
        Anchor("smoothScroll.reverseHorizontal", AddToggle(T("鼠标左右反向"), T("横向的滚轮（左右拨）；按住 Shift 拨的还是上下那个滚轮，跟着上面那一项"),
            settings.SmoothScrollReverseHorizontal, isOn =>
            {
                settings.SmoothScrollReverseHorizontal = isOn;
                SettingsService.Save();
            }));

        // 中键、侧键设动作在快捷键页（可发现性，mac 2026-12-18）
        AddMouseButtonsRow();

        // 屏幕边上的滚轮
        _content.Children.Add(Anchor("smoothScroll.edges", (FrameworkElement)SettingsUi.Section(T("屏幕边上的滚轮"), null,
            T("鼠标指针顶在屏幕的某条边上时拨滚轮，一格调一档亮度或音量，往前拨是调高。几块屏时只认外沿，两块屏相接的那一段照常滚。只管一格一格的鼠标滚轮：按着 Ctrl、Alt、Shift、Win 时、在下面停用的程序里照常滚。音量出系统的音量浮窗；亮度调指针下那块屏（笔记本自己的屏，或在显示器菜单里打开了 DDC/CI 的外接屏），调完出一条提示写百分比。"))));
        var effects = new List<EdgeEffect> { EdgeEffect.Off };
        if (Brightness.Supported != false)
        {
            effects.Add(EdgeEffect.Brightness);
        }

        effects.Add(EdgeEffect.Volume);
        var names = effects.Select(effect => effect switch
        {
            EdgeEffect.Brightness => T("亮度"),
            EdgeEffect.Volume => T("音量"),
            _ => T("关"),
        }).ToArray();
        // 画一块屏幕，在那条边上选（PLAN-v73，mac EdgeMap：原来是四行下拉）
        _content.Children.Add(SettingsUi.Row(Thumbnails.EdgeMap(effects, names,
            edge => edge switch
            {
                ScreenEdge.Left => T("左边"),
                ScreenEdge.Right => T("右边"),
                ScreenEdge.Top => T("上边"),
                _ => T("下边"),
            },
            // 读屏提示：这条边怎么用（mac 1c5fb453 edgeHint）
            edge => edge switch
            {
                ScreenEdge.Left => T("把鼠标指针推到屏幕左边上，往前拨滚轮调高、往后拨调低"),
                ScreenEdge.Right => T("把鼠标指针推到屏幕右边上，往前拨滚轮调高、往后拨调低"),
                ScreenEdge.Top => T("把鼠标指针推到屏幕上边上，往前拨滚轮调高、往后拨调低"),
                _ => T("把鼠标指针推到屏幕下边上，往前拨滚轮调高、往后拨调低"),
            },
            SmoothScrollHost.Effect,
            (edge, effect) =>
            {
                SmoothScrollHost.SetEdge(settings, edge, effect);
                SettingsService.Save();
            })));

        _content.Children.Add(SettingsUi.Footnote(Brightness.Supported == false
            ? T("右边常贴着窗口的滚动条；下边（任务栏）最不容易碰到。这台电脑的屏调不了亮度，所以没有「亮度」。")
            : T("右边常贴着窗口的滚动条；下边（任务栏）最不容易碰到。")));

        // 在这些程序里停用
        AddAppList("smoothScroll.excluded", T("在这些程序里停用"),
            T("指针在列表里的程序上时不平滑，上面的反向照旧。常见的虚拟机、远程桌面、远程控制和全屏的游戏、放映自动不平滑，不用放进来；别的游戏、自己管滚轮的程序放进来。以管理员身份运行的程序在前台时照系统原样（也不反向）：系统不让普通程序碰它们的输入。"),
            () => settings.SmoothScrollExcludedApps, "smoothScroll", T("没有停用平滑滚动的程序"), T("停用平滑滚动"));
        // 接不住滚轮、别的改滚轮的工具开着：橙字放在页底（mac 是「权限」组的页脚，Windows 没有那一组：低级鼠标钩子不要授权）
        if (ScrollSmoothing.Warning(SmoothScrollHost.Status == SmoothScrollHost.HookStatus.Failed, SmoothScrollHost.RunningOtherTools(ScrollSmoothing.OtherTools)) is { } warning)
        {
            var note = (TextBlock)SettingsUi.Footnote(warning);
            note.Foreground = Theme.Caution();
            note.Margin = new Thickness(12, 8, 12, 4);
            _content.Children.Add(note);
        }

        AddPluginAbout(Feature.SmoothScroll);
    }

    private void RebuildSmoothScrollIfShowing()
    {
        if (_currentPage == "smoothScroll" && _subpage is null)
        {
            BuildPage("smoothScroll");
        }
    }

    /// <summary>按住一个修饰键拨滚轮时做什么（设置里存 mac 的 raw / fast / slow，认不出的当原样）。</summary>
    private Border AddWheelModifier(string title, string stored, Action<string> store)
    {
        var actions = new[] { WheelModifierAction.Raw, WheelModifierAction.Fast, WheelModifierAction.Slow };
        return AddCombo(title, string.Empty, new[] { T("临时不平滑"), T("滚快 4 倍"), T("滚慢 4 倍") },
            Array.IndexOf(actions, ScrollSmoothing.ParseModifier(stored)), index =>
            {
                store(ScrollSmoothing.ModifierValue(actions[Math.Clamp(index, 0, actions.Length - 1)]));
                SettingsService.Save();
            });
    }

    /// <summary>
    /// 卡片右边的滑块：两头的小字（轻 / 重、近 / 远），format 不为 null 时右边再写当前值。拖的时候按 step 取整、写设置
    /// （不用 Slider 的刻度：那样会画一排刻度，同 mac）。
    /// </summary>
    private static StackPanel SmoothSlider(string name, int minimum, int maximum, int step, int value, string low, string high,
        Func<int, string>? format, Action<int> changed)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(new TextBlock { Text = low, Foreground = Theme.SecondaryText(), VerticalAlignment = VerticalAlignment.Center });
        var slider = new Slider
        {
            Minimum = minimum,
            Maximum = maximum,
            StepFrequency = step,
            SmallChange = step,
            Value = value,
            Width = 200,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(slider, name);
        row.Children.Add(slider);
        row.Children.Add(new TextBlock { Text = high, Foreground = Theme.SecondaryText(), VerticalAlignment = VerticalAlignment.Center });
        TextBlock? readout = null;
        if (format is not null)
        {
            readout = new TextBlock { Text = format(value), Width = 44, TextAlignment = TextAlignment.Right, Foreground = Theme.SecondaryText(), VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(readout);
        }

        var last = value;
        slider.ValueChanged += (_, args) =>
        {
            var next = (int)Math.Round(args.NewValue / step) * step;
            if (next == last)
            {
                return;
            }

            last = next;
            if (readout is not null && format is not null)
            {
                readout.Text = format(next);
            }

            changed(next);
        };
        return row;
    }
}
