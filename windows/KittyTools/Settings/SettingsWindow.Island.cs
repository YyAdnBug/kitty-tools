// 设置 › 刘海岛（插件，PLAN-v61；照 mac Settings/IslandTab.swift + IslandPages.swift 的快捷动作、正在播放两个子页）。
// 四组：外观（刘海 / 胶囊——Windows 独有的一行，刘海是画出来的；显示在、空闲时也显示）、点刘海（打开、自动展开、停多久、最近的提示、文件暂存、
// 快捷动作 ›）、活动（录制计时、提醒倒数、正在播放 ›：总开关、跳动条、颜色、歌词）、关于这个插件。2026-12-30 之前「活动」和自动展开、暂存在通用页的「顶部胶囊」。
// 改了 SettingsService.Changed 自己跟上（Shell/NoticeNotch.cs、ShelfCatcher.cs、NowPlayingHost.cs）。mac 的日程、音量、专注模式这一轮不做。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    private void BuildIsland()
    {
        if (_subpage == "actions")
        {
            BuildIslandActions();
            return;
        }

        if (_subpage == "media")
        {
            BuildIslandMedia();
            return;
        }

        SetPluginBack();
        AddHeader(PageHeader("island"));
        var settings = SettingsService.Current;

        void Flag(string id, string title, string subtitle, bool value, Action<bool> store, string? info = null, Action<bool>? then = null)
            => Anchor(id, AddToggle(title, subtitle, value, isOn =>
            {
                store(isOn);
                SettingsService.Save();
                then?.Invoke(isOn);
            }, info));

        _content.Children.Add(SettingsUi.Section(T("外观")));
        Anchor("island.shape", AddCard(Thumbnails.Row(T("外形"),
            Thumbnails.NoCaption, null,
            new[] { T("刘海"), T("胶囊") }, index => IslandThumbnail(capsule: index == 1), settings.IslandShape == IslandRules.Capsule ? 1 : 0,
            index =>
            {
                settings.IslandShape = IslandRules.Shapes[index];
                SettingsService.Save();
            })));
        AddIslandDisplay();
        Flag("island.idleNotch", T("空闲时也显示"), T("一直留在屏幕顶上正中"), settings.IslandAlwaysShown, isOn => settings.IslandAlwaysShown = isOn,
            T("关着时，有提示、挂着东西时才长出来。它会盖住最大化窗口标题栏正中的一小块；前台程序全屏时自动藏起。"));

        _content.Children.Add(SettingsUi.Section(T("点刘海")));
        Flag("island.notchClicks", T("点刘海打开"), string.Empty, settings.IslandNotchClicks, isOn => settings.IslandNotchClicks = isOn,
            T("在触控板上两指往下滑也行；刘海两边挂着东西时打开它的卡片，没有时是快捷动作。关掉以后，提示和挂在刘海两边的录制计时这些照常，快捷键照样能叫出快捷动作。"));
        // 停上去自动展开、停多久（后一行是删掉了的选项：改过才列，前一行关着时变灰）。同步、导入来的别的数显示成最近的那一档
        var delays = new[] { 0.3, 0.6, 1.0 };
        Border? delay = null;
        Flag("island.hoverExpands", T("停在刘海上自动展开"), string.Empty, settings.IslandHoverExpands, isOn => settings.IslandHoverExpands = isOn,
            T("关着时停上去只鼓起一点、点一下才展开；打开后刘海两边挂着东西时，指针停一下就展开成卡片。"), isOn =>
            {
                if (delay is not null)
                {
                    SetCardEnabled(delay, isOn);
                }
            });
        delay = (Border?)RetiredRow("island.hoverDelay", () => AddCombo(T("停多久展开"), string.Empty,
            new[] { T("0.3 秒"), T("0.6 秒"), T("1 秒") }, Array.IndexOf(delays, delays.MinBy(value => Math.Abs(value - settings.IslandHoverDelay))),
            index =>
            {
                settings.IslandHoverDelay = delays[index];
                SettingsService.Save();
            }));
        if (delay is not null)
        {
            SetCardEnabled(delay, settings.IslandHoverExpands);
        }

        Flag("island.showsHistory", T("列出最近的提示"), string.Empty, settings.IslandShowsHistory, isOn => settings.IslandShowsHistory = isOn,
            T("本次启动以来的，新的在前；不列也不影响提示照常弹出。"));
        // 关掉：不再认拖过来的文件；架子上的留着，再打开都还在
        Flag("island.shelf", T("文件暂存"), T("拖着文件靠近刘海，先放在这里"), settings.IslandShelf, isOn => settings.IslandShelf = isOn,
            T("拖着文件靠近刘海时长出一格，松手就放进去；点刘海那一张上能打开、拖走、共享。只记位置、不拷贝文件：原文件被删或挪走，就从这里消失。拖到别处后从这里拿掉，按住 Ctrl 或 Alt 拖的留着。以管理员身份运行的程序里的文件拖不进来。"));
        Anchor("island.actions", AddSubpageRow(T("快捷动作"), string.Empty, () => OpenSubpage("island", "actions"),
            new SettingsSummary.RowValue(IslandActionsStatus())));

        _content.Children.Add(SettingsUi.Section(T("活动")));
        Flag("island.recording", T("录屏、录音的计时"), T("点开能停止、暂停"), settings.CapsuleRecording, isOn => settings.CapsuleRecording = isOn,
            T("几样同时有时露最要紧的（录制、提醒、正在播放），点开后再点一下、滚一下轮到下一张。"));
        Flag("island.reminder", T("一小时内的提醒倒数"), T("点开能提前结束、推后 5 分钟"), settings.CapsuleReminder, isOn => settings.CapsuleReminder = isOn,
            T("只算一次性的提醒。十分钟以上只写分钟，最后十分钟按秒走。"));
        AddSubpageRow(T("正在播放"), string.Empty, () => OpenSubpage("island", "media"), IslandMediaStatus());

        _content.Children.Add(HotKeysLink(HotKeyActions.Island));
        AddPluginAbout(Feature.Island);
    }

    private static SettingsSummary.RowValue IslandMediaStatus()
        => new(SettingsService.Current.CapsuleNowPlaying ? T("开着") : T("关"));

    /// <summary>设置 › 刘海岛 › 正在播放（mac IslandMediaPage）：关着时下面几行变灰。</summary>
    private void BuildIslandMedia()
    {
        var settings = SettingsService.Current;
        AddSubpageHeader("island", "media", IslandMediaStatus);
        Border? color = null;
        Action<bool>? media = null;
        Anchor("island.nowPlaying", AddToggle(T("在刘海上显示正在播放"), string.Empty, settings.CapsuleNowPlaying, isOn =>
            {
                settings.CapsuleNowPlaying = isOn;
                SettingsService.Save();
                media?.Invoke(isOn);
                if (color is not null)
                {
                    SetCardEnabled(color, isOn);
                }
            }, T("音乐、播客、浏览器里的视频都认（系统音量浮层里能看到的那一个），点开能暂停、切歌、拖进度。暂停 30 秒后刘海两边收起；想接着放，点刘海再两指往下滑一次还找得到它。")));
        media = AddIslandMediaRows(() =>
        {
            // 删掉了的选项：改过才列
            color = (Border?)RetiredRow("island.mediaColor", () => AddCombo(T("跳动条和进度条的颜色"), T("封面的颜色：跟着每首歌的封面变"),
                new[] { T("封面的颜色"), T("强调色"), T("白色") }, Math.Max(Array.IndexOf(MediaRules.Colors, settings.CapsuleMediaColor), 0),
                index =>
                {
                    settings.CapsuleMediaColor = MediaRules.Colors[index];
                    SettingsService.Save();
                }));
            if (color is not null)
            {
                SetCardEnabled(color, settings.CapsuleNowPlaying);
            }
        });
    }

    /// <summary>功能关着的不算：那一排上本来就不出（mac IslandActionsPage.value）。</summary>
    private static string IslandActionsStatus()
    {
        var off = IslandRules.Off(SettingsService.Current.IslandActionsOff);
        return T("开着 {0} 个", IslandRules.Actions.Count(action => Features.IsOn(Features.ForHotKey(action)) && !off.Contains(action)));
    }

    /// <summary>设置 › 刘海岛 › 快捷动作（mac IslandActionsPage）：拖动、Alt + ↑↓ 或右键排先后，开关管露不露。</summary>
    private void BuildIslandActions()
    {
        var settings = SettingsService.Current;
        AddSubpageHeader("island", "actions", () => new SettingsSummary.RowValue(IslandActionsStatus()));
        _content.Children.Add(SettingsUi.Section(T("快捷动作"), null,
            T("点刘海、两指往下滑或者按「打开刘海岛」的快捷键（到 设置 › 快捷键 里设）叫出来的就是这一排。刘海两边挂着东西（在放歌、在录制）时，点刘海先展开它，再点一次才是这一排。拖动调整先后。")));
        var order = IslandRules.Order(settings.IslandActionOrder);

        void Moved(IReadOnlyList<int> moved)
        {
            settings.IslandActionOrder = string.Join('\n', moved.Select(position => order[position]));
            SettingsService.Save();
            DispatcherQueue.TryEnqueue(() => RebuildIfShowing("island", "actions"));
        }

        var rows = order.Select((action, position) => IslandActionRow(action, position, order.Count, Moved)).ToList();
        _content.Children.Add(ReorderableList(rows, T("快捷动作"), Moved));
    }

    private Border IslandActionRow(string action, int position, int count, Action<IReadOnlyList<int>> moved)
    {
        var settings = SettingsService.Current;
        var feature = Features.ForHotKey(action);
        var title = SettingsDefaults.RowTitleShown(action);
        var active = Features.IsOn(feature);
        var subtitle = active ? string.Empty
            : Features.IsPlugin(feature) ? T("「{0}」插件没添加，这一排上不出现", Features.Title(feature))
            : T("「{0}」功能关着，这一排上不出现", Features.Title(feature));
        var toggle = SettingsUi.Toggle(!IslandRules.Off(settings.IslandActionsOff).Contains(action), isOn =>
        {
            var off = IslandRules.Off(settings.IslandActionsOff);
            _ = isOn ? off.Remove(action) : off.Add(action);
            settings.IslandActionsOff = IslandRules.StoreOff(off);
            SettingsService.Save();
        }, T("显示「{0}」", title));
        toggle.IsEnabled = active;
        var tile = KindTile.Create(HotKeyFamily(action), HotKeyGlyph(action), 24);
        tile.Opacity = active ? 1 : SettingsUi.DisabledOpacity;
        var card = SettingsUi.Card(title, subtitle, toggle, leading: tile);
        AutomationProperties.SetHelpText(card, T("拖动或 Alt + 上下箭头排序；右键有上移、下移"));
        var menu = new MenuFlyout();
        foreach (var (text, offset) in new[] { (T("上移"), -1), (T("下移"), 1) })
        {
            var enabled = position + offset >= 0 && position + offset < count;
            void Run()
            {
                var order = Enumerable.Range(0, count).ToList();
                (order[position], order[position + offset]) = (order[position + offset], order[position]);
                moved(order);
            }

            var item = new MenuFlyoutItem { Text = text, IsEnabled = enabled };
            item.Click += (_, _) => Run();
            menu.Items.Add(item);
            SettingsUi.RememberAction(card, text, enabled, Run);
        }

        card.ContextFlyout = menu;
        return card;
    }

    /// <summary>形态那一行的缩略图：屏幕顶边正中贴着的一块 / 离开顶边的一颗。</summary>
    private static FrameworkElement IslandThumbnail(bool capsule)
    {
        const double width = 30, height = 9;
        var desk = Thumbnails.Desk(taskbar: 5);
        Thumbnails.Place(desk, new Border
        {
            Width = width,
            Height = height,
            CornerRadius = capsule ? new CornerRadius(height / 2) : new CornerRadius(0, 0, 4, 4),
            Background = new SolidColorBrush(Colors.Black),
        }, (Thumbnails.Width - width) / 2, capsule ? 4 : 0);
        return desk;
    }
}
