// 设置 › 刘海岛 PLAN-v67 加的几行（mac 0.12.1 Settings/IslandTab.swift、IslandPages.swift、ExternalNoticesPage.swift）。
// 摆在 .Island.cs、.ExternalNotices.cs 里，锚点登记在 Core SettingsIndex。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    /// <summary>刘海岛 › 外观 ›「显示在」。</summary>
    private void AddIslandDisplay()
    {
        var settings = SettingsService.Current;
        Anchor("island.display", AddCard(Thumbnails.Row(T("显示在"),
            index => index == 1 ? T("指针到哪块屏，就在哪块屏展开") : T("在主显示器顶上正中"),
            T("选所有显示器时，每块屏顶上都有一块，挂着的东西一起露着；提示照旧只出在指针所在的屏上。哪块屏上的程序全屏了，那一块先藏起来。"),
            new[] { T("主显示器"), T("所有显示器") }, index => IslandDisplayThumbnail(all: index == 1),
            settings.IslandDisplay == IslandRules.AllDisplays ? 1 : 0,
            index =>
            {
                settings.IslandDisplay = IslandRules.DisplayPlaces[index];
                SettingsService.Save();
            })));
    }

    /// <summary>
    /// 刘海岛 › 正在播放 总开关下面的两行；返回的那个在总开关拨了以后调：关着时两行变灰、橙字收起。跳动条听了又一直没声音时多一行橙字
    /// （mac IslandMediaPage，正在播放、跳动条都开着才有）。between：两行中间插什么（删掉了的「颜色」那一行，mac 排在歌词前面）。
    /// </summary>
    private Action<bool> AddIslandMediaRows(Action between)
    {
        var settings = SettingsService.Current;
        Action<bool>? hearing = null;
        var rows = new List<Border>
        {
            Anchor("island.liveBars", AddToggle(T("跳动条跟着声音跳"), string.Empty, settings.IslandLiveBars, isOn =>
            {
                settings.IslandLiveBars = isOn;
                SettingsService.Save();
                hearing?.Invoke(true);
            }, T("只听正在放歌的那个程序，算出高低就扔，不保存、不发送。"))),
        };
        var deaf = new TextBlock { Foreground = Theme.Caution(), TextWrapping = TextWrapping.Wrap };
        var silent = AddCard(SettingsUi.Row(deaf));
        void Hearing(bool animate)
        {
            deaf.Text = NoticeAudio.Unsupported ? T("这台电脑的 Windows 版本听不了单个程序的声音，条摆着不动") : T("没听到声音。换首歌再看");
            var shown = settings.CapsuleNowPlaying && settings.IslandLiveBars && (NoticeAudio.Unsupported || NoticeAudio.HearsNothing);
            if (animate)
            {
                ShowRows(animate: true, (silent, shown));
            }
            else
            {
                silent.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        Hearing(animate: false);
        hearing = Hearing;
        void Heard() => Hearing(animate: true);
        silent.Loaded += (_, _) =>
        {
            NoticeAudio.HearingChanged -= Heard;
            NoticeAudio.HearingChanged += Heard;
        };
        silent.Unloaded += (_, _) => NoticeAudio.HearingChanged -= Heard;
        between();

        rows.Add(Anchor("island.lyrics", AddCard(Thumbnails.Row(T("歌词"), _ => T("歌名、艺人、专辑和时长会发给 lrclib.net 查词"),
            T("只查音乐 App 里放的歌，浏览器里放的不查。没有逐句时间的、查不到的歌不显示。选「在刘海下面」时一直垂着，指针碰到就收起让开；外形是「胶囊」时只在卡片里显示。"),
            new[] { T("不显示"), T("在卡片里"), T("在刘海下面") }, index => LyricsThumbnail(IslandLyrics.Places[index]),
            Math.Max(Array.IndexOf(IslandLyrics.Places, settings.IslandLyrics), 0),
            index =>
            {
                settings.IslandLyrics = IslandLyrics.Places[index];
                SettingsService.Save();
            }))));
        foreach (var row in rows)
        {
            SetCardEnabled(row, settings.CapsuleNowPlaying);
        }

        return isOn =>
        {
            foreach (var row in rows)
            {
                SetCardEnabled(row, isOn);
            }

            Hearing(animate: true);
        };
    }

    /// <summary>通用 › 其他 App 发来的提示 › 来源，跟在一个来源后面的子行：问过能不能带按钮、整个来源也开着的才有。</summary>
    private void AddExternalAsks(ExternalSource source)
    {
        if (source.Allowed && source.Asks is { } asks)
        {
            SettingsUi.MarkChild(AddToggle(T("能带按钮问你"), string.Empty, asks, isOn => PublicLinks.SetAsks(source.Key, isOn)));
        }
    }

    /// <summary>「显示在」：两块显示器，刘海只在左边那块上 / 两块都有（mac IslandDisplayThumbnail，笔记本换成显示器）。</summary>
    private static FrameworkElement IslandDisplayThumbnail(bool all)
    {
        var desk = Thumbnails.Desk(taskbar: 0);
        Screen(5, 10, 32, 21, 14, notch: true);
        Screen(42, 14, 25, 17, 11, notch: all);
        return desk;

        void Screen(double x, double y, double width, double height, double wide, bool notch)
        {
            var metal = Color.FromArgb(140, 255, 255, 255);
            Block(x, y, width, height, Color.FromArgb(153, 0, 0, 0), new CornerRadius(1.5));
            Block(x + width / 2 - 1.25, y + height, 2.5, 4, metal, default);
            Block(x + width / 2 - 5, y + height + 4, 10, 1.5, metal, default);
            if (notch)
            {
                Block(x + (width - wide) / 2, y, wide, 3, Colors.Black, new CornerRadius(0, 0, 1.2, 1.2));
            }
        }

        void Block(double x, double y, double width, double height, Color fill, CornerRadius corner)
            => Thumbnails.Place(desk, new Border { Width = width, Height = height, CornerRadius = corner, Background = new SolidColorBrush(fill) }, x, y);
    }

    /// <summary>「歌词」：收着的刘海（一小张封面、几根条）/ 播放卡片里两行 / 刘海下面垂着一行（mac LyricsThumbnail）。</summary>
    private static FrameworkElement LyricsThumbnail(string place)
    {
        var card = place == IslandLyrics.Card;
        var (width, height) = (card ? 58.0 : 44.0, card ? 35.0 : place == IslandLyrics.Always ? 18.0 : 9.0);
        var desk = Thumbnails.Desk();
        var left = (Thumbnails.Width - width) / 2;
        var corner = place == IslandLyrics.Off ? 3 : 6;
        Block(left, 0, width, height, new SolidColorBrush(Colors.Black), new CornerRadius(0, 0, corner, corner));
        var cover = card ? 10.0 : 5.0;
        Block(left + 4, card ? 4 : 2, cover, cover, new LinearGradientBrush
        {
            StartPoint = new Windows.Foundation.Point(0, 0),
            EndPoint = new Windows.Foundation.Point(1, 1),
            GradientStops = { new GradientStop { Color = Colors.HotPink, Offset = 0 }, new GradientStop { Color = Colors.Orange, Offset = 1 } },
        }, new CornerRadius(card ? 2 : 1));
        var bars = new[] { 2.0, 4, 5, 3, 2 };
        for (var bar = 0; bar < bars.Length; bar++)
        {
            Block(left + width - 4 - (bars.Length - bar) * 2 + 1, (card ? 9 : 4.5) - bars[bar] / 2, 1, bars[bar], White(1), default);
        }

        if (card)
        {
            Block(left + 18, 6, 16, 2, White(0.9), new CornerRadius(1));
            Block(left + 18, 10, 11, 2, White(0.45), new CornerRadius(1));
            Block(left + 4, 20, 34, 2.5, White(0.95), new CornerRadius(1.25));
            Block(left + 4, 25, 26, 2, White(0.4), new CornerRadius(1));
        }
        else if (place == IslandLyrics.Always)
        {
            Block(left + (width - 26) / 2, 11.5, 26, 2.5, White(0.95), new CornerRadius(1.25));
        }

        return desk;

        static Brush White(double opacity) => new SolidColorBrush(Color.FromArgb((byte)Math.Round(opacity * 255), 255, 255, 255));

        void Block(double x, double y, double wide, double tall, Brush fill, CornerRadius round)
            => Thumbnails.Place(desk, new Border { Width = wide, Height = tall, CornerRadius = round, Background = fill }, x, y);
    }
}
