// 截图时的键（PLAN-v18 S3 / D4、PLAN-v50，mac SelectionView + EditorToolbar 1818d4cb 29c2d080）：按键照 设置 › 快捷键「截图时」查
// （Core ShotKeys），工具栏悬停提示写现在的键；工具栏上右键一颗钮出「改「…」的快捷键…」，不是默认的再加「恢复默认」。点了改键以后那颗钮里
// 一块强调色的底呼吸着、工具栏旁边一枚小胶囊说怎么办，等下一个键（最多 60 秒）——Esc 只取消改键、不退出截图，固定的键、截图里重复的、和
// 全局快捷键一样的不收（小胶囊说原因、接着等），收下就存设置、说一声。等着时点一下鼠标就不改了。
using System.Diagnostics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.Graphics.Canvas;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;

namespace KittyTools;

internal sealed partial class SelectionOverlayWindow
{
    /// <summary>工具栏上有键的钮：id → (钮, 提示里的名字)，改了键重写悬停提示。</summary>
    private readonly Dictionary<string, (Button Button, string Tip)> _shotButtons = new();
    /// <summary>右键「改…的快捷键」之后在等新键的那一项、它的钮和钮里呼吸着的底；最多等 60 秒。</summary>
    private ShotKeyEntry? _rebinding;
    private Button? _rebindButton;
    private Storyboard? _rebindPulse;
    private const double RebindWait = 60;

    /// <summary>工具栏旁边的小胶囊（等新的键、改成了什么）：什么时候出来、什么时候收，都是 Stopwatch 的刻度。</summary>
    private (HintPill Pill, long ShownAt, long Until)? _rebindTip;

    private Button ShotButton(string glyph, string tip, string automationName, string shotId, double width = 32)
    {
        var button = ToolbarButton(glyph, ShotTip(tip, shotId), automationName, width);
        AttachRebind(button, shotId, tip);
        return button;
    }

    /// <summary>
    /// 悬停提示：「名字（键）」（mac EditorToolbar.tip）；拷贝固定写 Enter，存储写存到哪、它的 ▾ 不写键（键在菜单里）；长截图第二行是 mac 没有
    /// 的两样：往上拼、自动滚。
    /// </summary>
    internal static string ShotTip(string tip, string shotId)
    {
        var stored = SettingsService.Current.ScreenshotKeys;
        string? Key(string id) => ShotKeys.Current(id, stored)?.Display;
        return shotId switch
        {
            "scroll" => string.Join("\n", new[]
            {
                Key("scroll") is { } down ? T("长截图（{0}，不带标注）", down) : T("长截图（不带标注）"),
                string.Join(" · ", new[]
                {
                    Key("scroll") is { } up ? T("Shift+{0} 向上", up) : null,
                    Key("autoScroll") is { } auto ? T("{0} 自动滚", auto) : null,
                }.OfType<string>()),
            }.Where(line => line.Length > 0)),
            "copy" => T("拷贝（Enter）"),
            "save" => ShotKeys.Tip(ScreenshotOutput.SaveTitle, shotId, stored),
            "saveAs" => T("{0} / 另存为…", ScreenshotOutput.SaveTitle),
            _ => ShotKeys.Tip(tip, shotId, stored),
        };
    }

    /// <summary>
    /// 钮换了名字（识字、翻译跟着方式走，PLAN-v50）：读屏名和悬停提示一起换，之后改快捷键重写提示也用新名字；跨屏变淡着的先记下，不跨了再换上。
    /// </summary>
    private void RenameShotButton(Button button, string shotId, string name)
    {
        AutomationProperties.SetName(button, name);
        _shotButtons[shotId] = (button, name);
        SetShotTip(button, ShotTip(name, shotId));
    }

    /// <summary>换一颗钮的悬停提示；跨屏变淡着的先记下，不跨了再换上。</summary>
    private void SetShotTip(Button button, string tip)
    {
        if (_spanTips.ContainsKey(button))
        {
            _spanTips[button] = tip;
        }
        else
        {
            ToolTipService.SetToolTip(button, tip);
        }
    }

    /// <summary>这颗钮的键能改：记下来，悬停提示写上键。</summary>
    private void AttachRebind(Button button, string shotId, string tip)
    {
        if (ShotKeys.Find(shotId) is null)
        {
            return;
        }

        _shotButtons[shotId] = (button, tip);
        ToolTipService.SetToolTip(button, ShotTip(tip, shotId));
    }

    /// <summary>
    /// 工具栏上的右键（mac rightMouseDown）：有键的钮出改键的菜单，灰着的也出（指针事件到不了灰着的钮，按位置找）；别处——空白、✕、录制条——
    /// 和在图上按右键一样，回到待选。
    /// </summary>
    private void RebindOnRightTap(Border toolbar)
    {
        toolbar.RightTapped += (_, e) =>
        {
            if (_session.Mode != ScreenshotMode.Capture)
            {
                return;
            }

            var point = e.GetPosition(_root);
            foreach (var (id, (button, _)) in _shotButtons)
            {
                if (ShotKeys.Find(id) is { } entry && FrameOf(button).Contains(new PointD(point.X, point.Y)))
                {
                    e.Handled = true;
                    OfferRebind(entry, button);
                    return;
                }
            }
        };
        RightTapsThrough(toolbar);
    }

    /// <summary>栏上没人接的右键和在图上按一样（mac 顺着响应链落到遮罩）：按下时刚收了菜单的就到此为止。输着尺寸时不管：接着输。</summary>
    private void RightTapsThrough(UIElement bar) => bar.RightTapped += (_, e) =>
    {
        if (e.Handled || _sizeEditing)
        {
            return;
        }

        e.Handled = true;
        if (_rightClosedMenu)
        {
            return;
        }

        ReadCursor();
        OnRightClick();
    };

    /// <summary>「改「钉到屏幕」的快捷键…」（右边写现在的键），不是默认的再加「恢复默认」；开着时再右键一下（哪颗钮都行）收起。</summary>
    private void OfferRebind(ShotKeyEntry entry, Button button)
    {
        if (ClosesMenu(T("快捷键")))
        {
            return;
        }

        var current = ShotKeys.Current(entry.Id, SettingsService.Current.ScreenshotKeys);
        var entries = new List<HudMenu.Entry>
        {
            new(T("改「{0}」的快捷键…", T(entry.Title)), () => BeginRebind(entry, button), current?.Display ?? string.Empty),
        };
        if (current != entry.Default)
        {
            entries.Add(new(T("恢复默认"), () => SetShotKey(entry, button, entry.Default), entry.Default.Display));
        }

        PresentMenu(T("快捷键"), entries, FrameOf(button), FrameOf(_toolbar), byRightClick: true);
    }

    /// <summary>开始等新的键：打着的字、输着的尺寸先收下（不然按键归它们），画布拿键盘。</summary>
    private void BeginRebind(ShotKeyEntry entry, Button button)
    {
        EndSizeEditing(commit: true);
        CommitText();
        StopRebind();
        _rebinding = entry;
        _rebindButton = button;
        PulseKey(button);
        _canvas.Focus(FocusState.Programmatic);
        var asking = T("按下新的键给「{0}」", T(entry.Title));
        ShowRebindTip(button, RebindWait, asking, T("Esc 取消"));
        Announce(asking);
    }

    /// <summary>
    /// 等着的那颗钮里一块强调色的底，在 0.55 和 0.22 之间呼吸（一程 0.7 秒；减弱动态效果时停在 0.4；mac setWaiting）。钮的模板悬停、灰着时
    /// 换成别的画刷，所以三把一起动；动的只是动画里的值，一停就都回到原样。
    /// </summary>
    private void PulseKey(Button button)
    {
        var fills = new List<SolidColorBrush>();
        if (button.Background is SolidColorBrush rest)
        {
            fills.Add(rest);
        }

        foreach (var key in new[] { "ButtonBackgroundPointerOver", "ButtonBackgroundDisabled" })
        {
            if (button.Resources.TryGetValue(key, out var value) && value is SolidColorBrush fill)
            {
                fills.Add(fill);
            }
        }

        var (bright, dim) = Motion.Reduced ? (0.4, 0.4) : (0.55, 0.22);
        _rebindPulse = new Storyboard();
        foreach (var fill in fills)
        {
            var breath = new ColorAnimation
            {
                From = Faded(Accent, bright),
                To = Faded(Accent, dim),
                Duration = new Duration(TimeSpan.FromSeconds(0.7)),
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
                EnableDependentAnimation = true,
            };
            Storyboard.SetTarget(breath, fill);
            Storyboard.SetTargetProperty(breath, "Color");
            _rebindPulse.Children.Add(breath);
        }

        _rebindPulse.Begin();
    }

    private void EndRebind()
    {
        _rebindPulse?.Stop();
        _rebindPulse = null;
        _rebinding = null;
        _rebindButton = null;
    }

    /// <summary>不改了，或者那句话说完了：呼吸的底、小胶囊都收掉（点了一下鼠标、到点、换成录制条）。</summary>
    private void StopRebind()
    {
        if (_rebinding is null && _rebindTip is null)
        {
            return;
        }

        EndRebind();
        _rebindTip = null;
        _canvas.Invalidate();
    }

    /// <summary>
    /// 那枚小胶囊：几段之间「 · 」，挂在工具栏离选区远的那一边（SelectionChrome.KeyTip）。seconds 秒后收；null = 还按上一句的时候收
    /// （等着新键时换一句话）。
    /// </summary>
    private void ShowRebindTip(Button button, double? seconds, params string[] parts)
    {
        var (width, height) = (_screen.Width / _scale, _screen.Height / _scale);
        var selection = ToDip(VisiblePart(_session.Selection));
        var pill = LayOutPill(parts, KeyTipFont, 12, width - 16);
        var (x, y) = SelectionChrome.KeyTip(
            FrameOf(button), FrameOf(_toolbar), _styleTray.Visibility == Visibility.Visible ? _trayFrame : null,
            selection.Y + selection.Height / 2, pill.Frame.Width, pill.Frame.Height, width, height);
        var now = Stopwatch.GetTimestamp();
        var until = seconds is { } last ? now + (long)(last * Stopwatch.Frequency) : _rebindTip?.Until ?? now;
        if (_rebindTip is null)
        {
            Animate(MotionCurves.FadeInSeconds);
        }

        _rebindTip = (pill with { Frame = pill.Frame.Offset(x, y) }, _rebindTip?.ShownAt ?? now, until);
        _canvas.Invalidate();
    }

    /// <summary>刚出现时 0.12 秒淡入（换一句话不再淡），收起直接没（mac showRebindTip）。</summary>
    private void DrawRebindTip(CanvasDrawingSession ds)
    {
        if (_rebindTip is { } tip)
        {
            DrawPill(ds, tip.Pill, tip.Pill.Frame, Motion.Reduced ? 1 : Math.Min(1, Since(tip.ShownAt) / MotionCurves.FadeInSeconds));
        }
    }

    /// <summary>等新键时按下的一个键：Esc 取消；修饰键自己不算；别的拿去换。</summary>
    private void RebindKey(Windows.System.VirtualKey key, bool control, bool alt, bool shift)
    {
        if (_rebinding is not { } entry || _rebindButton is not { } button || HotKeyRules.IsModifierKey((uint)key))
        {
            return;
        }

        if (key == Windows.System.VirtualKey.Escape && !control && !alt && !shift)
        {
            EndRebind();
            var kept = ShotKeys.Current(entry.Id, SettingsService.Current.ScreenshotKeys)?.Display ?? T("未设置");
            ShowRebindTip(button, 1.5, T("没改，还是 {0}", kept));
            return;
        }

        var modifiers = (control ? HotKeyModifiers.Control : 0) | (alt ? HotKeyModifiers.Alt : 0) | (shift ? HotKeyModifiers.Shift : 0);
        SetShotKey(entry, button, new ShotKeyBinding((uint)key, modifiers));
    }

    /// <summary>换成 binding（等到的新键、右键菜单里的「恢复默认」）：不行的说原因——还在等就接着等——行就存下、重写悬停提示、说一声。</summary>
    private void SetShotKey(ShotKeyEntry entry, Button button, ShotKeyBinding binding)
    {
        if (ShotKeys.Problem(binding, entry.Id, SettingsService.Current.ScreenshotKeys, SettingsWindow.GlobalBindings()) is { } problem)
        {
            Beep();
            Announce(problem);
            if (_rebinding is not null)
            {
                ShowRebindTip(button, null, problem, T("换一个键"), T("Esc 取消"));
            }
            else
            {
                ShowRebindTip(button, 2.5, problem);
            }

            return;
        }

        SettingsService.Current.ScreenshotKeys = ShotKeys.Set(SettingsService.Current.ScreenshotKeys, entry.Id, binding);
        SettingsService.Save();
        EndRebind();
        foreach (var (id, (each, tip)) in _shotButtons)
        {
            SetShotTip(each, ShotTip(tip, id));
        }

        var said = T("「{0}」的快捷键改成了 {1}", T(entry.Title), binding.Display);
        ShowRebindTip(button, 1.8, said);
        Announce(said);
        Log.Info($"screenshot.shot-key-rebound {entry.Id}");
    }

    /// <summary>截图自检：照右键菜单那条路开始等某个钮的新键（null = 停）。</summary>
    internal void ShowProbeRebind(string? shotId)
    {
        if (shotId is null)
        {
            StopRebind();
        }
        else if (ShotKeys.Find(shotId) is { } entry && _shotButtons.TryGetValue(shotId, out var target))
        {
            BeginRebind(entry, target.Button);
        }
    }

    /// <summary>
    /// 截图时的一个键对应的动作；这时用不上返回 false，键不算处理过。录屏、识字、截图翻译只认上次区域和取色：出图、工具、撤销、切到录屏都是
    /// 截图的；截图还没选区时这些键吃掉、不做事（mac perform）。
    /// </summary>
    private bool RunShotKey(string id, bool up)
    {
        if (id is not ("lastRegion" or "pickColor"))
        {
            if (_session.Mode != ScreenshotMode.Capture || (id == "record" && !Features.IsOn(Feature.Recording)))
            {
                return false;
            }

            if (!_session.HasSelection)
            {
                return true;
            }
        }

        if (AnnotationKinds.Parse(id) is { } tool)
        {
            SelectTool(tool);
            return true;
        }

        switch (id)
        {
            case "copy":
                CopySelection();
                return true;
            case "save" or "saveAs":
                _ = _session.SaveSelectionAsync(saveAs: id == "saveAs");
                return true;
            case "pin":
                _ = PinSelectionAsync();
                return true;
            case "paste":
                PasteToApp();
                return true;
            case "recognize":
                RecognizeSelection();
                return true;
            case "translate":
                TranslateSelection();
                return true;
            case "scroll" or "autoScroll":
                // 长截图（第三版 §7）：向下，加 Shift 向上；自动滚同样
                StartScrolling(up: up, autoScroll: id == "autoScroll");
                return true;
            case "record":
                // S5：截图调整时切到录屏（工具栏原地换成录制条）
                SwitchToRecording();
                return true;
            case "crop":
                ToggleCrop();
                return true;
            case "undo":
                Undo();
                return true;
            case "redo":
                Redo();
                return true;
            case "lastRegion":
                // S5：跳到上次截的区域（录屏、识字、翻译也认）
                SelectLastRegion();
                return true;
            case "pickColor":
                // 吸管取色时 C 也是取色（放大镜的信息卡上亮着 C），不能结束截图把选区和标注丢掉（mac perform）
                if (_picking)
                {
                    PickColor(_cursor);
                    return true;
                }

                // 放大镜露着、显示色值时才取（mac；PLAN-v26 S1）：看不见要拷的是什么——框好了以后就没有放大镜——误按一下这次截图和标注就没了
                if (SettingsService.Current.ScreenshotLoupe == "full" && ShowsMagnifier(_cursor) &&
                    _session.Mode is ScreenshotMode.Capture or ScreenshotMode.Record)
                {
                    _session.CopyColor(_screen.HexAt((int)_cursor.X, (int)_cursor.Y));
                }

                return true;
            case "hideBars":
                // PLAN-v29 S2：藏起 / 叫回工具栏（录屏、识字、截图翻译的框选不管）
                ToggleBars();
                return true;
            default:
                return false;
        }
    }
}
