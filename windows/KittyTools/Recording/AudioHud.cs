// 录音控制条（REVIEW R28 / PLAN-v6 第 3 批；PLAN-v9 R9；PLAN-v43 R230 照 mac RecordingHUD 的录音形态整体对齐）：鼠标所在屏底部居中的
// 深色条，高 40、按钮 32 × 32、分隔线，同录屏的控制条（Recording/HudParts.cs）。
// 待录：[系统声音][麦克风] ｜ [✕][●]：两个来源开关（开 = 强调色，关 = 白色带斜杠；至少留一个）、✕ 关闭（Esc 也行，AudioHost 挂的临时 Esc）、
//   ● 开始 = 28 的强调色实心圆。
// 录着：[● 0:42][没听到声音][电平] ｜ [⏸] ｜ [✕][■]：红点 8 呼吸、计时 13 号半粗逐位滚（TickerText），计时下面一行 11 号次要色写这一次用的
//   麦克风（mac 第七轮体检 N8，最宽 160、只录系统声音时没有）；电平是最近 3 s 的 24 根竖条（每根 2 宽、间隔 2，96 × 20，−50 dB 2 高、0 dB 20 高，
//   最新一根白、往左渐淡，过了 −1 dB 的橙色）；开头 5 s 一直没声音（录了麦克风时）出橙字「没听到声音」、有声音就收起；断了一路时那里写哪一路断了。
//   ⏸ / ▶ 暂停继续（暂停时红点换暂停记号、计时变灰、电平冻住变淡）；✕ 放弃点两下（第一下变危险色，双击不算两下；移到回收站，提示上能放回）；■ 停止。
//   从待录开始的头一小段（系统的双击间隔）不认 ■：免得双击 ● 刚开始录就停了（mac ignoresStop）。
// 位置：离底 24（同 mac）。
// 按了开始、设备还没开起来时（SetStarting，mac setStarting）：两个开关和 ● 变淡点不动，✕ 还能点 = 不录了；开起来了才换成录着的样子。
// 显示时不抢焦点，位置按鼠标所在屏的 DPI 计算。宽度跟着内容走、右边线不动（HudWidth，同 mac）；按钮以外的地方能拖（2026-12-08）。
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;

namespace KittyTools;

internal sealed partial class AudioHud
{
    [DllImport("user32.dll")]
    private static extern uint GetDoubleClickTime();

    private static AudioHud? _instance;

    /// <summary>拖过的位置（mac：按屏记在内存里、这次运行有效，和录屏条分开记）：按那块屏的工作区认，记右边线和底边（物理像素）。</summary>
    private static readonly Dictionary<string, PointInt32> Dragged = new();

    /// <summary>R33 截图自检（WindowShot）用：当前这扇窗口的 HWND，没开就是 0。</summary>
    internal static IntPtr HandleForProbe =>
        _instance is null ? IntPtr.Zero : WinRT.Interop.WindowNative.GetWindowHandle(_instance._window);

    private readonly Window _window;
    private readonly Border _root;

    // 待录
    private readonly StackPanel _ready;
    private readonly Button _systemSource;
    private readonly Button _close;
    private readonly Button _start;

    /// <summary>栏里的内容：贴右边（宽度缓动时 ✕ ■ 留在原地、不被窗口边裁掉）。</summary>
    private readonly Grid _content = new() { HorizontalAlignment = HorizontalAlignment.Right };
    private readonly Button _microphoneSource;

    // 录着
    private readonly StackPanel _recording;
    private readonly HudParts.Dot _dot = new();
    private readonly TickerText _timer;
    private readonly TextBlock _microphoneName;
    private readonly TextBlock _hint;
    private readonly Border[] _bars = new Border[MeterBars];
    private readonly HudParts.PauseButton _pause;
    private readonly Button _discard;
    private readonly HudWidth _width;

    /// <summary>计时上一次画成的是不是暂停着（变淡只在换的那一下做）。</summary>
    private bool _dimmed;

    private readonly DispatcherQueueTimer _tick;
    private bool _pending;
    /// <summary>这一次会用的麦克风叫什么、是不是蓝牙的（待录时麦克风开关的提示，mac N8；打开控制条、指到那颗上时现查）。</summary>
    private (string Name, bool Bluetooth)? _input;
    /// <summary>计时旁边此刻写着的橙字；空 = 没写。</summary>
    private string _shownHint = string.Empty;

    /// <summary>开录以来听到过声音没有（「没听到声音」）。</summary>
    private bool _heard;
    /// <summary>✕ 什么时候点的第一下（还红着）；过了 2 秒恢复成 null。</summary>
    private long? _armedAt;
    /// <summary>从待录切成录着的那一刻（不认 ■ 的那一小段从这里算；直接开始的是 0，不挡）。</summary>
    private long _startedFromReady;

    /// <summary>低于这个电平算没声音（mac：数字静音约 −120，安静房间的底噪约 −41 到 −51）。</summary>
    private const float SilenceDb = -70;

    /// <summary>SilenceDb 换成振幅（10^(−70/20)），和麦克风那一路的峰值比。</summary>
    private static readonly float SilenceAmplitude = MathF.Pow(10, SilenceDb / 20);

    /// <summary>开录这么久还没听到声音就提示。</summary>
    private const long SilenceWindowMs = 5000;

    /// <summary>电平：24 根、每根 125 ms（最近 3 s），同 mac。</summary>
    private const int MeterBars = 24;

    private AudioHud(bool pending)
    {
        MemoryProbe.Watch(this);
        _pending = pending;
        _window = new Window { Title = L10n.Id("record.noun.audio", "录音") };
        HudFrame.Apply(_window);

        // ---- 待录：[系统声音][麦克风] ｜ [✕][●]
        _systemSource = SourceButton();
        _systemSource.Click += (_, _) => ToggleSource(system: true);
        _microphoneSource = SourceButton();
        _microphoneSource.Click += (_, _) => ToggleSource(system: false);
        // 控制条能一直开着，这期间会戴上蓝牙耳机、换掉输入：指上来再查一遍，提示别写旧设备（mac 每次现查）
        _microphoneSource.PointerEntered += (_, _) => _ = FillInputNameAsync();
        // 待录的 ✕：提示「关闭（Esc）」（Esc 挂着时）/「关闭」，点了念「已取消」（同 mac，没有东西可放弃、不上膛）
        var close = _close = HudParts.Icon(Glyphs.Close, T("关闭"), T("关闭"));
        close.Click += (_, _) =>
        {
            HudParts.Announce(_root!, T("已取消"));
            AudioHost.Stop();
        };
        var startKey = HotKeyManager.FormatFor(HotKeyActions.Audio);
        var start = _start = HudParts.Start(
            startKey == "未设置" ? T("开始录音") : T("开始录音（{0}）", startKey), T("开始录音"));
        // ✕ 和 ● 隔 4（同录屏条）
        start.Margin = new Thickness(2, 0, 0, 0);
        start.Click += (_, _) =>
        {
            if (!_pending)
            {
                return;
            }

            AudioHost.BeginFromHud();
        };
        _ready = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _systemSource, _microphoneSource, HudParts.Separator(), close, start },
        };
        // 待录 → 录着：两排交叉淡变（mac crossfade(stack)）；旧的收起时系统替它淡出，新的在 EnterRecording 里淡入
        Motion.FadeOnCollapse(_ready, MotionCurves.CrossfadeSeconds);

        // ---- 录着：[● 0:42][没听到声音][电平] ｜ [⏸] ｜ [✕][■]
        _timer = new TickerText(13, new SolidColorBrush(HudParts.Text), animated: !Motion.Reduced, direction: 1, fontWeight: Microsoft.UI.Text.FontWeights.SemiBold)
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Text = "0:00",
        };
        _microphoneName = new TextBlock
        {
            FontSize = 11,
            LineHeight = 13,
            LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
            Foreground = new SolidColorBrush(HudParts.Secondary),
            // 和计时的字左边对齐（红点那一格 10 + 间距 5）
            Margin = new Thickness(15, 0, 0, 0),
            MaxWidth = 160,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Visibility = Visibility.Collapsed,
        };
        _hint = new TextBlock
        {
            Foreground = new SolidColorBrush(HudParts.Caution),
            FontSize = 11,
            FontWeight = Microsoft.UI.Text.FontWeights.Medium,
            // 和计时隔 6（同 mac）
            Margin = new Thickness(1, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
        };
        Motion.FadeOnCollapse(_hint, MotionCurves.CrossfadeSeconds);
        // 上面一行 [红点][计时][橙字]、下面一行麦克风的名字（mac makeClock）：红点对着计时那一行，不是两行的中间；边距同录屏的控制条
        var clock = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(7, 0, 6, 0),
            Children =
            {
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, Children = { _dot.View, _timer, _hint } },
                _microphoneName,
            },
        };
        var meter = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            Height = 20,
            VerticalAlignment = VerticalAlignment.Center,
            // mac 的电平视图 96 宽、第一根从 2 开始、最后一根贴着右边
            Margin = new Thickness(2, 0, 0, 0),
        };
        for (var index = 0; index < MeterBars; index++)
        {
            _bars[index] = new Border
            {
                Width = 2,
                Height = 2,
                CornerRadius = new CornerRadius(1),
                VerticalAlignment = VerticalAlignment.Center,
            };
            meter.Children.Add(_bars[index]);
        }

        AutomationProperties.SetName(meter, T("电平"));
        _pause = new HudParts.PauseButton(() =>
        {
            if (AudioHost.IsPaused)
            {
                AudioHost.Resume();
            }
            else
            {
                AudioHost.Pause();
            }

            UpdatePause();
            HudParts.Announce(_root!, AudioHost.IsPaused ? T("已暂停") : T("已继续"));
        });
        _discard = HudParts.Icon(Glyphs.Close, RecordingHost.DiscardTip(audio: true, armed: false), T("放弃录音"));
        _discard.Click += (_, _) => Discard();
        var stopKey = HotKeyManager.FormatFor(HotKeyActions.Audio);
        var stop = HudParts.Stop(stopKey == "未设置" ? T("停止并保存") : T("停止并保存（{0}）", stopKey), T("停止并保存"));
        stop.Margin = new Thickness(2, 0, 0, 0);
        stop.Click += (_, _) =>
        {
            // 从待录开始的头一小段不认 ■（双击 ● 的第二下落在这里）；快捷键、托盘照常停
            if (_startedFromReady != 0 && Environment.TickCount64 - _startedFromReady < Math.Min(1000, GetDoubleClickTime()))
            {
                return;
            }

            AudioHost.Stop();
        };
        _recording = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                clock, meter, HudParts.Separator(), _pause.View, HudParts.Separator(), _discard, stop,
            },
        };

        _content.Children.Add(_ready);
        _content.Children.Add(_recording);

        // 铺满整扇窗口：圆角、阴影、发丝线由 DWM 画（HudFrame）。HUD 永远深色（同 mac）
        _root = new Border
        {
            RequestedTheme = ElementTheme.Dark,
            Background = new SolidColorBrush(Theme.Shot.HudBackground),
            // 左 4、右 6（mac 栏的 edgeInsets：右端是圆钮，多留一点）
            Padding = new Thickness(4, 4, 6, 4),
            Child = _content,
        };
        // 读屏：整条是「录音控制」，读数「还没开始录」「已录 42 秒」（mac）
        AutomationProperties.SetName(_root, T("录音控制"));
        HudFrame.EnableDrag(_window, _root, at => Dragged[HudFrame.DisplayOf(_window).Work.ToString()] = at);
        _window.Content = _root;
        _width = new HudWidth(_window, _root);

        // 按钮、来源开关先摆成开场那一态再量宽：底部居中，之后宽度变了右边线不动（HudWidth）
        UpdateButtons();
        var display = Displays.AtCursor();
        var width = (int)Math.Ceiling(HudFrame.ContentWidth(_root) * display.Scale);
        var height = (int)Math.Round(40 * display.Scale);
        // 离可见区底 24（同 mac）
        var gap = 24;
        var x = display.Work.Left + (display.Work.Width - width) / 2;
        var y = display.Work.Bottom - height - (int)Math.Round(gap * display.Scale);
        if (Dragged.TryGetValue(display.Work.ToString(), out var at))
        {
            // 这块屏上拖过：放回拖到的地方，夹在工作区里
            x = HudPlacement.RightAnchoredX(at.X, width, display.Work.Left, display.Work.Right);
            y = Math.Clamp(at.Y - height, display.Work.Top, Math.Max(display.Work.Top, display.Work.Bottom - height));
        }
        _window.AppWindow.MoveAndResize(HudFrame.WithFrame(_window, new RectInt32(x, y, width, height)));
        // 从底边长出来（mac grow(from: .bottom)）。画上第一帧再露面、再开始长（WindowReveal：第一次打开时先黑一块、之后一跳）
        _width.Prepare();
        WindowReveal.WhenDrawn(_window, () => _window.AppWindow.Show(false), () => HudParts.AppearFromBottom(_window, _content), fades: true);

        _tick = WindowRelease.CreateTimer(_window, Refresh);
        // 20 Hz（mac meterRate）：每 50 ms 取一次这段时间最响的那一块，2.5 个样本一根（AudioLevels）
        _tick.Interval = TimeSpan.FromMilliseconds(1000 / AudioLevels.MeterRate);
        _tick.IsRepeating = true;
        _tick.Start();
        if (pending)
        {
            _ = FillInputNameAsync();
            var key = startKey == "未设置" ? null : startKey;
            HudParts.Announce(_root, key is null
                ? T("录音控制条已打开，点「开始录音」开始")
                : T("录音控制条已打开，再按一次 {0} 或点「开始录音」开始", key));
        }
        else
        {
            EnterRecording();
        }

        Refresh();
    }

    public static void Show() => ShowInternal(pending: false);

    public static void ShowPending() => ShowInternal(pending: true);

    private static void ShowInternal(bool pending)
    {
        if (_instance is not null)
        {
            return;
        }

        try
        {
            _instance = new AudioHud(pending);
            Log.Info($"audio.hud-shown pending={pending}");
        }
        catch (Exception ex)
        {
            Log.Warn($"audio.hud-failed {ex.GetType().Name}");
        }
    }

    /// <summary>快捷键暂停 / 继续了（PLAN-v26 V2）：控制条上的按钮跟上。</summary>
    public static void RefreshPause()
    {
        if (_instance is { } hud)
        {
            hud.UpdatePause();
            HudParts.Announce(hud._root, AudioHost.IsPaused ? T("已暂停") : T("已继续"));
        }
    }

    /// <summary>从待录切成录着（点了 ●、再按一次快捷键）：同一条原地换内容，右边线不动、往左长出计时和电平。</summary>
    public static void MarkStarted()
    {
        if (_instance is not { } hud || !hud._pending)
        {
            return;
        }

        hud._pending = false;
        hud._startedFromReady = Environment.TickCount64;
        hud.EnterRecording();
        hud.Refresh();
    }

    /// <summary>
    /// 点了 ●、按了快捷键，设备还在开（mac setStarting）：两个开关和 ● 变淡（0.35）、点不动，✕ 还能点 = 不录了。
    /// 不用 IsEnabled：系统按钮禁用的样子会把 ● 的圆底一起拿掉。
    /// </summary>
    public static void SetStarting()
    {
        if (_instance is { _pending: true } hud)
        {
            foreach (var button in new[] { hud._systemSource, hud._microphoneSource, hud._start })
            {
                button.Opacity = 0.35;
                button.IsHitTestVisible = false;
            }
        }
    }

    /// <summary>计时下面写这一次用的麦克风（null = 不写，只录系统声音、查不到名字时）。</summary>
    public static void SetMicrophone(string? name)
    {
        if (_instance is not { } hud)
        {
            return;
        }

        hud._microphoneName.Text = name ?? string.Empty;
        hud._microphoneName.Visibility = string.IsNullOrEmpty(name) ? Visibility.Collapsed : Visibility.Visible;
        if (name is not null)
        {
            ToolTipService.SetToolTip(hud._microphoneName, name);
        }

        hud.UpdatePause();
    }

    public static void Hide()
    {
        if (_instance is not { } hud)
        {
            return;
        }

        _instance = null;
        hud._tick.Stop();
        hud._width.Stop();
        try
        {
            HudFrame.Close(hud._window);
        }
        catch
        {
            // 已经关了。
        }

        Log.Info("audio.hud-hidden");
    }

    private void EnterRecording()
    {
        _dot.Show(paused: false);
        // 从待录换过来的整排淡入，待录那一排同时淡出（mac 换形态淡变）
        if (_startedFromReady != 0)
        {
            Motion.FadeIn(_recording, MotionCurves.CrossfadeSeconds);
        }

        HudParts.Announce(_root, L10n.Id("record.audioStarted", "开始录音"));
        UpdatePause();
    }

    private void Refresh()
    {
        if (_pending)
        {
            return;
        }

        var paused = AudioHost.IsPaused;
        _timer.Text = AudioHost.Elapsed;
        if (!paused)
        {
            AudioHost.SampleMeter();
        }

        PaintMeter(paused);
        // 「没听到声音」只看麦克风那一路（PLAN-v11 C6，同 mac）：以前看的是两路混在一起的电平，
        // 「两者」时系统声音一响就不提示了，麦克风其实没进声音（拔了、静音了、选错了设备）。
        if (AudioHost.MicrophonePeak > SilenceAmplitude)
        {
            _heard = true;
        }

        // 断了的那一路（实时）> 没听到声音。一开始就没打开的不写在这里：开录时另有提示（AudioHost.Start），说两遍就重了
        var live = AudioHost.StatusNote;
        var silent = !_heard && AudioHost.RecordsMicrophone && AudioHost.ElapsedMs >= SilenceWindowMs;
        // 暂停着不改（mac tick 暂停时不看）：写着的留着
        var hint = !string.IsNullOrEmpty(live) ? live : paused ? _shownHint : silent ? T("没听到声音") : string.Empty;
        if (hint != _shownHint)
        {
            _shownHint = hint;
            // 没字时收起：不然空着的那一格两边各多一个间距。收起的那一下字留着，好让它淡出去（mac 整行交叉淡变）
            _hint.Visibility = hint.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            if (hint.Length > 0)
            {
                _hint.Text = hint;
                var full = AudioCaptureSet.Full(hint);
                ToolTipService.SetToolTip(_hint, full == hint ? null : full);
                Motion.FadeIn(_hint, MotionCurves.CrossfadeSeconds);
                HudParts.Announce(_root, full);
            }
        }

        if (_armedAt is { } armed && Environment.TickCount64 - armed > RecorderRules.DiscardWindowMs)
        {
            _armedAt = null;
        }

        UpdatePause();
    }

    /// <summary>电平竖条：高按 dB（RecorderRules.MeterHeight），最新一根白、往左渐淡到「不在用」的灰，过了 −1 dB 橙色；暂停时冻住、全是淡的。</summary>
    private void PaintMeter(bool paused)
    {
        // 最新的在右边；还不够 24 根时左边空着（最矮）
        var recent = AudioHost.Levels.Recent;
        for (var index = 0; index < MeterBars; index++)
        {
            var at = recent.Count - MeterBars + index;
            var level = at >= 0 ? recent[at] : -120f;
            _bars[index].Height = RecorderRules.MeterHeight(level);
            var color = paused ? HudParts.Faint
                : level > -1 ? HudParts.Caution
                : Fade(index / (double)(MeterBars - 1));
            _bars[index].Background = new SolidColorBrush(color);
        }
    }

    /// <summary>从左（最旧，HUD 的第三级字色）到右（最新，主字色）。</summary>
    private static Windows.UI.Color Fade(double fraction)
    {
        var faint = HudParts.Faint;
        var alpha = (byte)Math.Round(faint.A + (HudParts.Text.A - faint.A) * Math.Clamp(fraction, 0, 1));
        return Windows.UI.Color.FromArgb(alpha, 255, 255, 255);
    }

    /// <summary>按钮跟上，再按新内容定宽（「没听到声音」出来 / 收起、「再点一次放弃」、待录 → 录着；右边线不动）。</summary>
    private void UpdatePause()
    {
        UpdateButtons();
        _width.Fit();
    }

    private void UpdateButtons()
    {
        if (!_pending && _ready.Visibility == Visibility.Visible && _startedFromReady != 0)
        {
            HudParts.LeaveInPlace(_ready, _content);
        }

        _ready.Visibility = _pending ? Visibility.Visible : Visibility.Collapsed;
        _recording.Visibility = _pending ? Visibility.Collapsed : Visibility.Visible;
        var (system, microphone) = RecorderRules.AudioSource(SettingsService.Current.AudioSource);
        ShowSource(_systemSource, system, Glyphs.Volume, Glyphs.VolumeOff, T("系统声音"));
        ShowSource(_microphoneSource, microphone, Glyphs.Microphone, Glyphs.MicrophoneOff, T("麦克风"), _input);
        var paused = AudioHost.IsPaused;
        var title = paused ? T("继续录音") : T("暂停录音");
        _pause.Show(paused, title);
        if (!_pending)
        {
            _dot.Show(paused);
        }

        if (paused != _dimmed)
        {
            _dimmed = paused;
            Motion.Fade(_timer, paused ? (float)HudParts.PausedOpacity : 1f, MotionCurves.CrossfadeSeconds);
        }

        HudParts.SetIcon(_discard, Glyphs.Close, _armedAt is not null ? HudParts.Danger : HudParts.Text);
        HudParts.Describe(_discard, RecordingHost.DiscardTip(audio: true, armed: _armedAt is not null),
            _armedAt is not null ? T("再点一次放弃") : T("放弃录音"));
        HudParts.Describe(_close, AudioHost.HoldsEscape ? T("关闭（Esc）") : T("关闭"), T("关闭"));
        var spoken = ShelfCardRules.Spoken((int)(AudioHost.ElapsedMs / 1000));
        AutomationProperties.SetHelpText(_root, _pending ? T("还没开始录") : paused ? T("已暂停，已录 {0}", spoken) : T("已录 {0}", spoken));
    }

    /// <summary>待录时麦克风开关的提示里写这一次会用的麦克风（设置 › 录制 选的，没选、不在了是系统默认的输入）。</summary>
    private async Task FillInputNameAsync()
    {
        _input = await AudioDevices.InUseAsync(SettingsService.Current.RecordMicrophoneDevice);
        if (_instance == this)
        {
            UpdateButtons();
        }
    }

    /// <summary>来源开关：32 × 32 的图标钮，同录制条（开 = 强调色，关 = 白色带斜杠；不只靠颜色）。</summary>
    private static Button SourceButton() => HudParts.Icon(Glyphs.Volume, string.Empty, string.Empty);

    private static void ShowSource(Button button, bool on, string glyph, string offGlyph, string name, (string Name, bool Bluetooth)? input = null)
    {
        HudParts.SetIcon(button, on ? glyph : offGlyph, on ? Theme.Shot.Accent : HudParts.Text);
        var state = !on ? T("{0}：关", name) : input is { } device ? T("麦克风：开（{0}）", device.Name) : T("{0}：开", name);
        if (input?.Bluetooth == true)
        {
            // 开着关着都写：免得打开了才发现音质变差（mac microphoneTip）
            state += "\n" + T("蓝牙耳机麦克风会变成通话音质");
        }

        HudParts.Describe(button, state, state);
    }

    /// <summary>点一个来源：开 ↔ 关；关掉唯一开着的那个时另一个自动打开（至少留一个，同 mac Source.toggling）。改的就是 设置 › 录制「来源」。</summary>
    private void ToggleSource(bool system)
    {
        var (systemOn, microphoneOn) = RecorderRules.AudioSource(SettingsService.Current.AudioSource);
        if (system)
        {
            systemOn = !systemOn;
        }
        else
        {
            microphoneOn = !microphoneOn;
        }

        if (!systemOn && !microphoneOn)
        {
            if (system)
            {
                microphoneOn = true;
            }
            else
            {
                systemOn = true;
            }
        }

        SettingsService.Current.AudioSource = systemOn && microphoneOn ? "both" : systemOn ? "system" : "microphone";
        SettingsService.Save();
        UpdatePause();
        HudParts.Announce(_root, T("系统声音：{0}，麦克风：{1}", systemOn ? T("开") : T("关"), microphoneOn ? T("开") : T("关")));
    }

    /// <summary>✕ 放弃：录着时点两下（2 s 内，双击不算两下）才放弃，第一下变危险色「再点一次放弃，会移到回收站」（同录屏的控制条）。</summary>
    private void Discard()
    {
        var now = Environment.TickCount64;
        switch (RecorderRules.PressDiscard(_armedAt, now, GetDoubleClickTime()))
        {
            case DiscardPress.Discard:
                AudioHost.Abandon();
                return;
            case DiscardPress.Ignore:
                return;
        }

        _armedAt = now;
        HudParts.Announce(_root, RecordingHost.DiscardTip(audio: true, armed: true));
        UpdatePause();
    }
}
