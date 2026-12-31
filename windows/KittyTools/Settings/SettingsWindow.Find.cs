// 设置搜索落到那一行（PLAN-v28 X3，D3 = A，照 mac SettingsIndex / SettingsNavigation.open）：侧栏搜索框有字时最上面多一组「设置项（N）」，
// 列登记表（Core SettingsIndex）里对上的行（最多 12 条，第二行灰字写位置「截图 › 截图历史」「剪贴板 · 高级」）；选了才打开那一页 / 子页 / 高级、
// 滚到那一行、描两秒强调色。打字时只筛页、不自动落行（PLAN-v26 G1 停手 0.4 秒自动落到当前页第一张卡的那套换掉了：行挪进子页和高级以后搜不到）。
// 剪贴板面板、翻译浮窗这些地方的「设置…」也经 ShowItem 直达那一行（X9）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    /// <summary>描边两秒后撤掉的计时（拿着它：局部的计时器还没到点就可能被回收）。</summary>
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _ringTimer;

    /// <summary>描边的那一行还原成原来的样子（到点、描下一处时调）。</summary>
    private Action? _ringRestore;

    /// <summary>侧栏「设置项」那一组此刻列的（搜索词对上的行）。</summary>
    private List<SettingsItem> SearchResults(string query) => SettingsIndex.Matching(query, SearchablePages(), Shown);

    /// <summary>侧栏此刻有的页（按侧栏顺序，没添加的插件不算）：侧栏搜索和启动器的设置项那几行（PLAN-v41 R209）共用。</summary>
    internal static List<string> SearchablePages()
    {
        var hidden = AbsentPlugins();
        return Pages.Select(page => page.Tag).Where(tag => !hidden.Contains(tag)).ToList();
    }

    /// <summary>
    /// 这台电脑上、这会儿页面上有没有这一行（只在多块屏时才有的那种、删掉了又没改过的）：没有的不列进结果，点了只会换到一页、找不到那一行。
    /// 侧栏搜索和启动器搜设置看的是同一条。
    /// </summary>
    internal static bool Shown(SettingsItem item) => SettingsIndex.IsListed(item, IsChanged) && item.Id switch
    {
        "notes.deckDisplay" => Displays.All().Count > 1,
        "hotkeys.pinsClose" or "hotkeys.shotTools" or "hotkeys.shotOutput" => Features.IsOn(Feature.Screenshot),
        "hotkeys.custom" or "finderMenu.scripts" => Features.IsOn(Feature.Launcher),
        // 以前单独选过录屏文件夹的才有这一行（录制页「保存到」下面）
        "record.separateFolder" => !string.IsNullOrWhiteSpace(SettingsService.Current.RecordDirectory),
        _ => true,
    };

    /// <summary>选了这一项落到哪一行：跟着一个开关才露出来、这会儿藏着的，落到那个开关上（开了它才看得到）。</summary>
    private static string Landing(string id)
    {
        var settings = SettingsService.Current;
        return id switch
        {
            "general.mirror" when !settings.DailyBackup => "general.backup",
            "general.syncPeers" or "general.syncSettings" when !settings.SyncEnabled || string.IsNullOrEmpty(settings.SyncFolder) => "general.sync",
            "screenshot.historyDays" or "screenshot.historySize" when !settings.ShotHistory => "screenshot.history",
            // 「叫出晾衣绳」只在截完图挂到晾衣绳上时才有（PLAN-v50）
            "screenshot.clotheslineReveal" when settings.ShotPlacement != "clothesline" => "screenshot.placement",
            // 「合成一格」只在图标样式时有（同 mac）
            "windowSwitcher.merges" when settings.SwitcherChoices().Look != SwitcherLook.Icons => "windowSwitcher.look",
            _ => id,
        };
    }

    /// <summary>侧栏最上面「设置项（N）」的组标题和每一行（mac SearchResultRow：20 的页色块 + 标题，下面一行小字写位置）；点了落到那一行。</summary>
    private IEnumerable<UIElement> ResultItems(IReadOnlyList<SettingsItem> results)
    {
        if (results.Count == 0)
        {
            yield break;
        }

        yield return new TextBlock
        {
            Text = T("设置项（{0}）", results.Count),
            FontSize = 12,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = Theme.TertiaryText(),
            Margin = new Thickness(18, 4, 18, 2),
        };
        foreach (var item in results)
        {
            var location = SettingsIndex.Location(item);
            // 登记表里存的是中文标题（搜索三种说法都认），显示时跟界面语言（PLAN-v37 收尾）；「语言」这种用显式键的按键取（不然英文成了翻译页那组的 Languages）
            var title = SettingsIndex.DisplayTitle(item);
            var row = new Grid { ColumnSpacing = 8, Padding = new Thickness(8, 3, 8, 3) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var glyph = Pages.FirstOrDefault(page => page.Tag == item.Page).Glyph ?? FeatureIcons.General;
            var tile = KindTile.Create(FamilyForPage(item.Page), glyph, 20);
            tile.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(tile);
            var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            texts.Children.Add(new TextBlock { Text = title, FontSize = 14, TextTrimming = TextTrimming.CharacterEllipsis, MaxLines = 1 });
            texts.Children.Add(new TextBlock
            {
                Text = location,
                FontSize = 12,
                Foreground = Theme.SecondaryText(),
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxLines = 1,
            });
            Grid.SetColumn(texts, 1);
            row.Children.Add(texts);
            var entry = new Button
            {
                Content = row,
                Padding = new Thickness(0),
                Margin = new Thickness(10, 0, 10, 0),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                BorderThickness = new Thickness(0),
                CornerRadius = new CornerRadius(5),
            };
            // 指上去不铺底（mac SearchResultRow，PLAN-v44 复查外壳 2）
            SettingsUi.Plain(entry);
            var id = item.Id;
            entry.Click += (_, _) => OpenItem(id);
            AutomationProperties.SetName(entry, T("{0}，{1}", title, location));
            ToolTipService.SetToolTip(entry, T("{0}（{1}）", title, location));
            yield return entry;
        }
    }

    /// <summary>别处打开设置直达一行（X9：剪贴板面板齿轮、翻译浮窗「设置…」这些）：先把窗口显示出来，再落到那一行。</summary>
    public void ShowItem(string id)
    {
        ShowPage(welcome: false, SettingsIndex.Find(Landing(id))?.Page);
        OpenItem(id);
    }

    /// <summary>别处打开设置直达一个子页（不描边）：便签那叠右键「设置」→ 便签 › 屏幕边缘这种。</summary>
    public void ShowSubpage(string page, string sub)
    {
        ShowPage(welcome: false, page);
        if (!HasOpenPopups())
        {
            OpenSubpage(page, sub);
        }
    }

    /// <summary>
    /// 点了说明下面的那颗小按钮（SettingsUi.PathButtons，PLAN-v73 R457，mac SettingsPaths.open）：系统设置的交给系统打开；自己的换到那一页、那一行；
    /// 没添加的插件没有自己的页，去插件页、描出它那一行。
    /// </summary>
    internal void OpenPath(SettingsPathLink link)
    {
        if (link.Uri is { } uri)
        {
            LauncherOpeners.Start(uri);
            return;
        }

        if ((link.Page ?? SettingsIndex.Find(link.SettingId ?? string.Empty)?.Page) is not { } page)
        {
            return;
        }

        if (AbsentPlugins().Contains(page))
        {
            OpenRow("plugins", null, "plugin:" + page);
        }
        else if (link.SettingId is { } id)
        {
            OpenItem(id);
        }
        else
        {
            OpenSubpage(page, null);
        }
    }

    /// <summary>换到那一页 / 子页，描出标着 tag 的那一行两秒（没登记进搜索的行：插件页的一行、通用 › 功能 的一行）。</summary>
    private void OpenRow(string page, string? sub, string tag)
    {
        if (_recordingAction is not null || HasOpenPopups())
        {
            return;
        }

        _detail = null;
        OpenSubpage(page, sub);
        RingTag(tag);
    }

    private bool HasOpenPopups() => _content.XamlRoot is { } root && VisualTreeHelper.GetOpenPopupsForXamlRoot(root).Count > 0;

    /// <summary>
    /// 打开一项所在的页 / 子页 / 高级、滚到那一行、描两秒（mac navigation.open）。开着对话框、正在录快捷键时不动（同 ShowPage）。
    /// 那一行还没挪到登记的地方（或者跟着开关藏着）：退回页本身再找一遍。
    /// </summary>
    private void OpenItem(string id)
    {
        if (SettingsIndex.Find(Landing(id)) is not { } item || _recordingAction is not null || HasOpenPopups())
        {
            return;
        }

        _serviceDetail = null;
        FlushDetail();
        _detail = null;
        SetSubpage(item.Page, item.Sub);
        _commandFilter = string.Empty;
        if (item.Page == "hotkeys")
        {
            // 快捷键页先换到那一行在的那一类
            ShowHotKeyKind(HotKeyKinds.OfItem(item.Id));
        }

        // 马上要滚到那一行：一次建全
        BuildPage(item.Page, whole: true);
        if (!_anchors.ContainsKey(item.Id) && item.Sub is not null && _currentPage == item.Page)
        {
            SetSubpage(item.Page, null);
            BuildPage(item.Page, whole: true);
        }

        Log.Info($"settings.open-item {item.Id} found={_anchors.ContainsKey(item.Id)}");
        if (_anchors.TryGetValue(item.Id, out var target))
        {
            // 晚一拍再滚（同 mac 晚 150 ms）：页面刚建好时还没排好，当场滚不准
            DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
            {
                if (target.XamlRoot is not null)
                {
                    Ring(target);
                }
            });
        }
    }

    /// <summary>
    /// 滚到正中（mac scrollTo(anchor: .center)，不带动画）、描两秒强调色（mac settingsHighlight：2 粗、往外 6、圆角 card、淡进淡出）。推进行是外面包着一张卡的按钮：描里面那张卡；
    /// 组标题（整张列表登记在它上面）描标题那一块。
    /// </summary>
    private void Ring(FrameworkElement element)
    {
        // 上一处还描着：先还原（计时换掉以后就没人还原它了）
        _ringTimer?.Stop();
        _ringRestore?.Invoke();
        _ringRestore = null;
        element.StartBringIntoView(new BringIntoViewOptions { VerticalAlignmentRatio = 0.5, AnimationDesired = false });
        var accent = new SolidColorBrush(Theme.AccentColor);
        var corner = Theme.Corner("Kitty.Corner.Card");
        Action restore;
        if (element is StackPanel title)
        {
            // 描边 2 + 里面空 4，外边距让出同样多：字的位置不变
            var margin = title.Margin;
            title.BorderBrush = accent;
            title.BorderThickness = new Thickness(2);
            title.CornerRadius = corner;
            title.Padding = new Thickness(4);
            title.Margin = new Thickness(margin.Left - 6, margin.Top - 6, margin.Right - 6, margin.Bottom - 6);
            restore = () =>
            {
                title.BorderThickness = new Thickness(0);
                title.Padding = new Thickness(0);
                title.Margin = margin;
            };
        }
        else if ((element as Border ?? (element as ContentControl)?.Content as Border) is { } card)
        {
            if (card.Child is Grid row)
            {
                // 盖在行里、往外 6（行的内边距比它大，落在框里面）：行里的东西一动不动
                var ring = new Border { BorderBrush = accent, BorderThickness = new Thickness(2), CornerRadius = corner, Margin = new Thickness(-6), IsHitTestVisible = false };
                Grid.SetColumnSpan(ring, Math.Max(1, row.ColumnDefinitions.Count));
                Grid.SetRowSpan(ring, Math.Max(1, row.RowDefinitions.Count));
                row.Children.Add(ring);
                restore = () => row.Children.Remove(ring);
            }
            else
            {
                var brush = card.BorderBrush;
                var thickness = card.BorderThickness;
                card.BorderBrush = accent;
                card.BorderThickness = new Thickness(2);
                restore = () =>
                {
                    card.BorderBrush = brush;
                    card.BorderThickness = thickness;
                };
            }
        }
        else
        {
            return;
        }

        _ringRestore = restore;
        FadeRing(accent, 0, 1);
        var timer = _ringTimer = DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(2.2);
        timer.IsRepeating = false;
        timer.Tick += (_, _) => FadeRing(accent, 1, 0, () =>
        {
            // 淡着的时候又描了别处：这一处已经还原过了
            if (ReferenceEquals(_ringRestore, restore))
            {
                restore();
                _ringRestore = null;
            }
        });
        timer.Start();
    }

    /// <summary>描的那一圈淡进淡出（mac highlightOut：easeOut 0.3 s）；减弱动态效果时当场变。</summary>
    private static void FadeRing(SolidColorBrush ring, double from, double to, Action? done = null)
    {
        if (Motion.Reduced)
        {
            ring.Opacity = to;
            done?.Invoke();
            return;
        }

        var fade = new DoubleAnimationUsingKeyFrames { EnableDependentAnimation = true };
        fade.KeyFrames.Add(new DiscreteDoubleKeyFrame { KeyTime = TimeSpan.Zero, Value = from });
        fade.KeyFrames.Add(new SplineDoubleKeyFrame { KeyTime = TimeSpan.FromSeconds(0.3), Value = to, KeySpline = Motion.OutSpline() });
        Storyboard.SetTarget(fade, ring);
        Storyboard.SetTargetProperty(fade, "Opacity");
        var storyboard = new Storyboard();
        storyboard.Children.Add(fade);
        storyboard.Completed += (_, _) => done?.Invoke();
        storyboard.Begin();
    }
}
