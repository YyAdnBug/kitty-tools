// 录屏的修剪窗口（PLAN-v43 R225，mac 第七轮体检 N5 fcbd7975 Screenshot/VideoTrimWindow.swift）：视频卡、晾衣绳、截图历史里录屏的「修剪…」打开。
// 普通窗口（同截图历史窗口），标题「修剪「文件名」」（不带扩展名）；上面是画面（按比例缩进 800 × 500、不放大、不小于 520 × 260，多出来的是黑边，TrimRules.PreviewSize），
// 下面两条滑块「开头」「结尾」（拖哪条画面就跳到哪一帧）、留下多长，右下「取消」「修剪」；Enter 修剪、Esc 取消。
// 两头都没动、剩下的不到一帧时「修剪」是灰的（TrimRules.Kept，不导出一份一样的）。修剪交给 TrimService（原文件旁边另存「… 修剪版」）。
// 同一个文件再点只把开着的那扇拿到前面。开之前先读：文件不在了、打不开、没有画面、时长是 0 → 提示「这段录屏打不开」、不开窗口。
// 和 mac 不一样（PLAN-v43 §6）：mac 用系统播放器自带的修剪条（AVPlayerView.beginTrimming：胶片条、黄色的两头、边放边剪）；Windows 没有系统的修剪控件，
// 换成两条滑块 + 一帧画面，不能边放边看。
// ponytail: 画面一次只取一帧（拖的时候取最后要的那一帧，前一帧没取完就排着）；要边放边剪就换成 MediaPlayerElement + 自己画的两头。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Media.Editing;
using Windows.Storage;
using Windows.System;
using Windows.UI;

namespace KittyTools;

internal sealed class VideoTrimWindow : Window
{
    /// <summary>开着的修剪窗口，按文件认（同一个文件再点只拿到前面）。</summary>
    private static readonly Dictionary<string, VideoTrimWindow> Opened = new(StringComparer.OrdinalIgnoreCase);

    private readonly string _source;
    private readonly bool _showCard;
    private readonly MediaComposition _composition;
    private readonly double _duration;
    private readonly int _frameWidth;
    private readonly int _frameHeight;
    private readonly Image _preview;
    private readonly Slider _start;
    private readonly Slider _end;
    private readonly TextBlock _startTime;
    private readonly TextBlock _endTime;
    private readonly TextBlock _kept;
    private readonly Button _trim;
    private bool _previewing;
    private double? _wanted;

    private VideoTrimWindow(string source, bool showCard, MediaComposition composition, double duration, int width, int height)
    {
        _source = source;
        _showCard = showCard;
        _composition = composition;
        _duration = duration;
        // 标题写不带扩展名的文件名（同 mac deletingPathExtension）
        Title = T("修剪「{0}」", Path.GetFileNameWithoutExtension(source));
        SystemBackdrop = null;

        var (previewWidth, previewHeight) = TrimRules.PreviewSize(width, height);
        var scale = Displays.SystemScale;
        _frameWidth = Math.Max(1, (int)Math.Round(previewWidth * scale));
        _frameHeight = Math.Max(1, (int)Math.Round(previewHeight * scale));
        _preview = new Image { Stretch = Stretch.Uniform };
        AutomationProperties.SetName(_preview, T("画面"));
        var stage = new Border
        {
            Width = previewWidth,
            Height = previewHeight,
            Background = new SolidColorBrush(Colors.Black),
            Child = _preview,
        };

        _start = TimeSlider(duration, 0, T("开头"));
        _end = TimeSlider(duration, duration, T("结尾"));
        _startTime = TimeLabel();
        _endTime = TimeLabel();
        var sliders = new Grid { ColumnSpacing = 12, RowSpacing = 4, Margin = new Thickness(16, 12, 16, 0) };
        sliders.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        sliders.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        sliders.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });
        sliders.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        sliders.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        AddRow(sliders, 0, T("开头"), _start, _startTime);
        AddRow(sliders, 1, T("结尾"), _end, _endTime);

        _kept = new TextBlock
        {
            Foreground = Theme.SecondaryText(),
            FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        var cancel = new Button { Content = T("取消"), MinWidth = 88 };
        cancel.Click += (_, _) => Close();
        _trim = new Button { Content = T("修剪"), MinWidth = 88, Style = Theme.Style("AccentButtonStyle") };
        _trim.Click += (_, _) => Trim();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { cancel, _trim } };
        var bottom = new Grid { ColumnSpacing = 12, Margin = new Thickness(16, 8, 16, 16) };
        bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bottom.Children.Add(_kept);
        Grid.SetColumn(buttons, 1);
        bottom.Children.Add(buttons);

        var root = new StackPanel
        {
            RequestedTheme = Theme.ElementTheme,
            Background = Theme.Brush("Kitty.PageBackground", Color.FromArgb(255, 243, 243, 243)),
            Children = { stage, sliders, bottom },
        };
        root.KeyDown += (_, e) =>
        {
            if (e.Key == VirtualKey.Escape)
            {
                e.Handled = true;
                Close();
            }
            else if (e.Key == VirtualKey.Enter)
            {
                e.Handled = true;
                Trim();
            }
        };
        Content = root;

        // 窗口 = 画面那么宽，高 = 画面 + 两条滑块 + 底下一行（约 140）
        AppWindow.Resize(new Windows.Graphics.SizeInt32(
            (int)Math.Round(previewWidth * scale), (int)Math.Round((previewHeight + 140) * scale)));
        AppWindow.SetIcon(Paths.AppIconFile);
        Theme.ApplyTitleBar(AppWindow);
        Closed += (_, _) =>
        {
            Opened.Remove(_source);
            _preview.Source = null;
            IdleReclaimer.Schedule();
        };

        _start.ValueChanged += (_, _) => Moved(_start);
        _end.ValueChanged += (_, _) => Moved(_end);
        Update();
        Preview(0);
    }

    /// <summary>
    /// 打开一段录屏的修剪窗口（已经开着就拿到前面）；读不出来的不开、说一声；正在压缩 / 转 GIF 的那一段说「这一段还没做完」、不开（同 mac）。
    /// showCard：从角落的视频卡打开的（修剪好了在角落叠一张修剪版的卡）。
    /// </summary>
    public static async Task ShowAsync(string source, bool showCard = false)
    {
        if (Opened.TryGetValue(source, out var open))
        {
            open.Activate();
            return;
        }

        if (string.Equals(CompressionService.Source, source, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(GifService.Source, source, StringComparison.OrdinalIgnoreCase))
        {
            NoticeHost.Show(T("这一段还没做完"), Path.GetFileName(source), NoticeTone.Normal);
            return;
        }

        if (!File.Exists(source))
        {
            NoticeHost.Show(T("文件已经不在了"), Path.GetFileName(source), NoticeTone.Warning);
            return;
        }

        try
        {
            var file = await StorageFile.GetFileFromPathAsync(source);
            var clip = await MediaClip.CreateFromFileAsync(file);
            var properties = clip.GetVideoEncodingProperties();
            var seconds = clip.OriginalDuration.TotalSeconds;
            if (!(seconds > 0) || properties.Width == 0 || properties.Height == 0)
            {
                throw new InvalidDataException();
            }

            var composition = new MediaComposition();
            composition.Clips.Add(clip);
            var window = new VideoTrimWindow(source, showCard, composition, seconds, (int)properties.Width, (int)properties.Height);
            Opened[source] = window;
            window.Activate();
            Log.Info("video.trim-window");
        }
        catch (Exception ex)
        {
            Log.Warn($"video.trim-open-failed {ex.GetType().Name}");
            NoticeHost.Show(T("这段录屏打不开"), Path.GetFileName(source), NoticeTone.Warning);
        }
    }

    /// <summary>一条时间滑块（秒）：先设上限再设值（反过来值会被默认的上限 100 夹掉）。</summary>
    private static Slider TimeSlider(double maximum, double value, string name)
    {
        var slider = new Slider
        {
            Minimum = 0,
            Maximum = maximum,
            Value = value,
            StepFrequency = 0.1,
            IsThumbToolTipEnabled = false,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(slider, name);
        return slider;
    }

    private static TextBlock TimeLabel() => new()
    {
        FontSize = Theme.FontSize("Kitty.FontSize.Body"),
        VerticalAlignment = VerticalAlignment.Center,
        HorizontalAlignment = HorizontalAlignment.Right,
    };

    private static void AddRow(Grid grid, int row, string title, Slider slider, TextBlock time)
    {
        var label = new TextBlock { Text = title, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetRow(label, row);
        Grid.SetRow(slider, row);
        Grid.SetColumn(slider, 1);
        Grid.SetRow(time, row);
        Grid.SetColumn(time, 2);
        grid.Children.Add(label);
        grid.Children.Add(slider);
        grid.Children.Add(time);
    }

    /// <summary>拖了一条：开头不越过结尾（反过来也一样），画面跳到拖的那一条的位置。</summary>
    private void Moved(Slider which)
    {
        if (_start.Value > _end.Value)
        {
            if (ReferenceEquals(which, _start))
            {
                _end.Value = _start.Value;
            }
            else
            {
                _start.Value = _end.Value;
            }
        }

        Update();
        Preview(which.Value);
    }

    /// <summary>两边的时间、留下多长、「修剪」能不能点。</summary>
    private void Update()
    {
        _startTime.Text = CapsuleActivities.Clock((long)Math.Floor(_start.Value));
        _endTime.Text = CapsuleActivities.Clock((long)Math.Ceiling(_end.Value));
        var kept = TrimRules.Kept(_start.Value, _end.Value, _duration);
        _trim.IsEnabled = kept is not null;
        _kept.Text = kept is { } range
            ? T("留下 {0}，存成「{1}」", CapsuleActivities.Clock((long)Math.Round(range.End - range.Start)), Path.GetFileName(TrimRules.OutputPath(_source)))
            : T("拖「开头」「结尾」选要留下的一段");
    }

    /// <summary>画面跳到 seconds 那一帧：上一帧还没取完就记下最后要的，取完再取它。</summary>
    private async void Preview(double seconds)
    {
        if (_previewing)
        {
            _wanted = seconds;
            return;
        }

        _previewing = true;
        try
        {
            var at = TimeSpan.FromSeconds(Math.Clamp(seconds, 0, Math.Max(0, _duration - 0.05)));
            using var stream = await _composition.GetThumbnailAsync(
                at, _frameWidth, _frameHeight, VideoFramePrecision.NearestFrame);
            var image = new BitmapImage();
            await image.SetSourceAsync(stream);
            _preview.Source = image;
        }
        catch (Exception ex)
        {
            Log.Warn($"video.trim-preview {ex.GetType().Name}");
        }
        finally
        {
            _previewing = false;
        }

        if (_wanted is { } next)
        {
            _wanted = null;
            Preview(next);
        }
    }

    private void Trim()
    {
        if (TrimRules.Kept(_start.Value, _end.Value, _duration) is not { } range)
        {
            return;
        }

        Close();
        _ = TrimService.TrimAsync(_source, range.Start, range.End, _showCard);
    }
}
