// Ctrl+Y 放大预览（照 mac QuickLookView / PreviewView enlarged、mac-whisker-clipboard「⌘Y 放大卡」，PLAN-v9-clipboard D3）：
// 单独一扇置顶、不激活的窗口（WS_EX_NOACTIVATE + SW_SHOWNOACTIVATE），归剪贴板面板所有（点面板也压不到它），键盘一直归剪贴板面板：↑↓ 照样换条目、它跟着换；
// Ctrl+Y / Esc 收起。以剪贴板面板为中心、夹在可见区、最大屏幕 90%；从选中的那一条（透镜 / 卡）长出来、换条目时大小走 settle、
// 收起时缩回那一条并淡出（PLAN-v68，mac OverlayPanel.zoom / unzoom；以前只淡入 + 落 8）；那一条不在眼前时、点了别处时原地整扇淡掉
// （PanelStandIn，mac dismiss）；菜单、对话框出来和面板自己收起时当场没。
// 内容（PLAN-v48 照 mac PreviewView 重排）：窗口里内缩 6 的一张卡，卡里只有一条左右边线 = 12。来源程序彩色页眉 40（图标的主色，白字不够 4.5:1 时压暗或
// 改黑字；认不出来源的是系统蓝，**只在这里**，主界面保持中性）写程序名和「类型 · 大小 · 精确时间」；主体按类型出大预览（字号 ×1.2、文字能选中）：
// 颜色 = 大色块 + 四种写法点一下复制，代码 / JSON 着色、自动换行，链接 = 头图 300 的链接卡，图片 = 棋盘格上整张 + 右上角宽×高 + 识别文字，
// 单个文件是系统缩略图 + 名字和路径（Windows 没有「快速查看」控件），6 个以内是缩略图网格、更多是列表；页脚左边粘贴、复制、按类型的第 3 个，最右边操作 Ctrl+K。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Streams;
using Windows.UI;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace KittyTools;

/// <summary>页脚胶囊要做的事（面板实现）。</summary>
internal sealed record QuickLookActions(Action Paste, Action<ClipEntry> Copy, Action<ClipEntry>? Third, string? ThirdTitle, string? ThirdGlyph, Action Actions);

internal sealed partial class ClipQuickLook : Window
{
    /// <summary>卡里只有一条左右边线 = 12（mac PreviewView.edge）；卡四周往窗口里缩 6。Core QuickLookSize 的常数跟着它们。</summary>
    private const double Edge = 12;
    private const double Inset = 6;

    private readonly Grid _root;
    private readonly HWND _hwnd;
    private readonly IntPtr _handle;
    private TextBlock? _selectable;
    private bool _shown;
    private long _entryId = -1;
    private HWND _owner;

    /// <summary>长出来的弹簧（mac Style.Curve.islandGrow）；缩回去多久（mac Style.Beat.unzoom）。</summary>
    private static readonly SpringSpec Grow = new(0.42, 0.12);
    private const double UnzoomSeconds = 0.24;

    /// <summary>窗口此刻的左、上、宽、高（物理像素）：四根弹簧各走一样，最后一根走完这一步才挪窗口。</summary>
    private readonly double[] _frame = new double[4];
    private readonly FrameSpring[] _springs;

    /// <summary>当场换大小还要等几帧（MoveTo）；0 是没在等。</summary>
    private int _waiting;
    private RectInt32 _target;

    /// <summary>选中的那一条现在在屏幕上的哪儿（面板给的）：收起时缩回去。</summary>
    private Func<RectInt32?>? _source;

    /// <summary>正在缩回去：从哪一块、到哪一块、什么时候开始。</summary>
    private (double[] From, double[] To, long Start)? _leaving;

    /// <summary>正画着的页眉和它的来源：换到另一个来源时，它的底盖在新的上面淡出。</summary>
    private (Grid Header, string? Exe)? _header;

    /// <summary>正画着的正文：换条目时垫在新的下面淡出。</summary>
    private Border? _body;

    public ClipQuickLook()
    {
        Title = T("{0} 放大预览", Paths.ProductName);
        _springs = Enumerable.Range(0, 4).Select(side => new FrameSpring(value =>
        {
            _frame[side] = value;
            if (side == 3)
            {
                ApplyFrame();
            }
        })).ToArray();
        _root = new Grid { RequestedTheme = Theme.ElementTheme };
        Content = _root;
        SystemBackdrop = new AcrylicBackdrop();
        ExtendsContentIntoTitleBar = true;
        var presenter = OverlappedPresenter.Create();
        presenter.IsAlwaysOnTop = true;
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        presenter.SetBorderAndTitleBar(true, false);
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;
        AppWindow.Closing += (_, args) =>
        {
            args.Cancel = true;
            Hide();
        };
        _handle = WinRT.Interop.WindowNative.GetWindowHandle(this);
        _hwnd = (HWND)_handle;
        var style = GetWindowLong(_handle, -20);
        SetWindowLong(_handle, -20, style | 0x08000000); // WS_EX_NOACTIVATE：点它不抢剪贴板面板的键盘
    }

    public bool IsOpen => _shown;

    /// <summary>正看着哪一条（面板的列表换了，选中的不是它了才重画，不然会清掉选中的字）。</summary>
    public long EntryId => _entryId;

    /// <summary>画的时候这一条收藏着没有（页脚的「收藏」「取消收藏」按它写）：变了面板要重画。</summary>
    public bool Favorite { get; private set; }

    /// <summary>页脚第 3 个胶囊的图标（文字类是那颗星）。</summary>
    private FrameworkElement? _third;

    /// <summary>卡里正文被选中的那段（Ctrl+C 只拷选中的纯文本，mac 体检 B11）；没选中时 null。</summary>
    public string? SelectedText => _selectable is { SelectedText.Length: > 0 } block ? block.SelectedText : null;

    /// <summary>正看着的链接卡（面板取到预览后交给它，和透镜共用一次请求）；看的不是链接、没开着时 null。</summary>
    public ClipLinkLens? Link { get; private set; }

    /// <summary>
    /// 打开或换成另一条：按内容算大小，以剪贴板面板为中心摆好。abovePanel：卡片样式（PLAN-v39，mac bb05dc9b「⌘Y 大卡的上限和位置是面板上面那块」）——
    /// 面板横跨在屏幕底部，大卡摆在它上面那块里、以那块为中心，不盖住卡。source：选中的那一条现在在屏幕上的哪儿（长出来、缩回去都问它，
    /// 没有就从面板长出来、原地淡出）。animated：开着时换成另一条，内容淡入、大小走 settle（按住 ↑↓ 连发时不）；resizes：内容不淡，大小照样走。
    /// </summary>
    public void Show(
        ClipEntry entry, string query, string displayText, QuickLookActions actions, HWND panel, Func<RectInt32?> source,
        bool abovePanel = false, bool animated = true, bool resizes = false)
    {
        StopLeaving();
        _source = source;
        _root.RequestedTheme = Theme.ElementTheme;
        var display = Displays.AtWindow(panel);
        var scale = display.Scale <= 0 ? 1 : display.Scale;
        var work = display.Work;
        if (abovePanel)
        {
            PInvoke.GetWindowRect(panel, out var shelf);
            work = work with { Bottom = Math.Max(work.Top + 1, shelf.Y) };
        }

        // 最大：列表样式是可见区的 90%；卡片样式的高是面板上面那块上下各留 12、至少 160（mac OverlayPanel.cardLimit）
        var limitWidth = (work.Right - work.Left) / scale * 0.9;
        var room = (work.Bottom - work.Top) / scale;
        var limitHeight = abovePanel ? Math.Max(room - 24, 160) : room * 0.9;
        var (width, height) = ClipPreviewRules.QuickLookSize(
            entry.Kind, entry.Form, entry.Text, entry.Width, entry.Height, !string.IsNullOrWhiteSpace(entry.OcrText),
            entry.Files.Length, limitWidth, limitHeight, scale);

        var other = _shown && _entryId != entry.Id;
        var starred = _shown && !other && Favorite != entry.Favorite;
        _entryId = entry.Id;
        Favorite = entry.Favorite;
        var oldBody = _body;
        _root.Children.Clear();
        var (card, content) = Build(entry, query, displayText, actions, scale, fadesHeader: other && animated);
        _root.Children.Add(card);
        _body = content;
        if (other && animated && !Motion.Reduced && oldBody?.Parent is Grid oldCard)
        {
            // 旧的正文垫在新的下面，一起 0.12 淡掉（mac 两块正文按编号换，进出是同一条过渡）
            oldCard.Children.Remove(oldBody);
            oldBody.IsHitTestVisible = false;
            card.Children.Insert(0, oldBody);
            Motion.FadeAway(oldBody, MotionCurves.FadeInSeconds, () => card.Children.Remove(oldBody));
        }

        if (other && animated)
        {
            // 开着时换条目：内容淡入、上浮 4，easeOut 0.12（mac .transition(.opacity + offset y 4)）；连发、关了动画效果时直接换
            Motion.RiseIn(content, 4, MotionCurves.FadeInSeconds);
        }

        if (starred && _third is { } star)
        {
            // 收藏 / 取消收藏了：页脚那颗星弹一下（mac symbolEffect(.bounce, value: item.favorite)）
            Motion.Cheer(star, 0);
        }

        // 以剪贴板面板为中心，夹在可见区里。
        PInvoke.GetWindowRect(panel, out var anchor);
        var widthPx = (int)Math.Round(width * scale);
        var heightPx = (int)Math.Round(height * scale);
        var centerX = anchor.X + anchor.Width / 2;
        var centerY = abovePanel ? (work.Top + work.Bottom) / 2 : anchor.Y + anchor.Height / 2;
        var left = Math.Clamp(centerX - widthPx / 2, work.Left, Math.Max(work.Left, work.Right - widthPx));
        var top = Math.Clamp(centerY - heightPx / 2, work.Top, Math.Max(work.Top, work.Bottom - heightPx));
        var target = new RectInt32(left, top, widthPx, heightPx);
        _target = target;
        if (_shown)
        {
            MoveTo(target, animated || resizes ? MotionCurves.Effective(MotionCurve.Settle, Motion.Reduced) : null);
        }

        if (_owner != panel)
        {
            // 归剪贴板面板所有（owner）：两扇都是置顶窗口，以前谁被点谁在上，点一下后面的面板，放大卡就一直压在它下面
            // （2026-10-29 用户反馈）；有了 owner，系统保证它总在面板上面。面板那扇窗口不销毁（OverlayWindow），不会连带把它销毁。
            _owner = panel;
            unsafe
            {
                SetWindowLongPtr(_handle, -8 /* GWLP_HWNDPARENT */, (IntPtr)panel.Value);
            }
        }

        if (!_shown)
        {
            // 从选中的那一条长到目标大小、内容同时淡入 0.12 秒（mac zoom）；关了动画效果时在目标位置只淡入
            var grows = !Motion.Reduced;
            var from = source() ?? new RectInt32(anchor.X, anchor.Y, anchor.Width, anchor.Height);
            _shown = true;
            HotKeyBlocker.ForegroundChanged += OnForegroundChanged;
            MoveTo(grows ? from : target, null);
            WindowReveal.WhenDrawn(
                this,
                () =>
                {
                    ElementCompositionPreview.GetElementVisual(_root).Opacity = 0f;
                    PInvoke.ShowWindow(_hwnd, (SHOW_WINDOW_CMD)4); // SW_SHOWNOACTIVATE
                },
                () =>
                {
                    Motion.Appear(_root);
                    // 还没露面就收起了就不长；这期间又换了条目的长到新的那个大小
                    if (_shown && grows)
                    {
                        MoveTo(_target, Grow);
                    }
                });
        }

        Log.Info($"clipboard.quicklook kind={entry.Kind}");
    }

    /// <summary>开着时选中的没了（搜索没结果、删光了）：正中一句「没有可预览的条目」，窗口大小不动（mac）。</summary>
    public void ShowEmpty()
    {
        _entryId = -1;
        _selectable = null;
        Link = null;
        _header = null;
        _body = null;
        _root.Children.Clear();
        _root.Children.Add(new TextBlock
        {
            Text = T("没有可预览的条目"),
            FontSize = 14,
            Foreground = Theme.SecondaryText(),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
    }

    /// <summary>
    /// 点了别的窗口：大卡就收，面板固定着也一样（mac 大卡 autoHide: .clickOutside，不看固定）。整扇淡掉。只认鼠标点的：
    /// Alt+Tab 换走、别的程序自己跳到前面都不算（mac 听的是鼠标按下）。
    /// </summary>
    private void OnForegroundChanged(IntPtr window)
    {
        if (!_shown || window == IntPtr.Zero || window == _handle || new HWND(window) == _owner
            || !LaunchSteal.MouseButtonDown() || OverlayHost.KeepOpenForProbe)
        {
            return;
        }

        PanelStandIn.Cover(this);
        Hide(animated: false);
    }

    /// <summary>收起。animated：缩回选中的那一条（Ctrl+Y、Esc）；开菜单、对话框和面板自己收起时当场收，不留它一个在屏幕上缩。</summary>
    public void Hide(bool animated = true)
    {
        if (!_shown)
        {
            if (!animated && _leaving is not null)
            {
                Collapse();
            }

            return;
        }

        _shown = false;
        HotKeyBlocker.ForegroundChanged -= OnForegroundChanged;
        _selectable = null;
        Link = null;
        _header = null;
        _body = null;
        foreach (var spring in _springs)
        {
            spring.Stop();
        }

        StopWaiting();

        if (!animated)
        {
            Collapse();
            return;
        }

        // 缩回选中的那一条、整扇淡出，0.24 秒先慢后快再慢（mac unzoom）；关了动画效果时原地淡出。这一会儿点不到它
        var from = (double[])_frame.Clone();
        var to = from;
        if (!Motion.Reduced)
        {
            if (_source?.Invoke() is not { } source)
            {
                // 那一条不在眼前（滚出可见区了）：没地方缩，整扇原地淡掉（mac unzoom(to: nil) → dismiss）
                PanelStandIn.Cover(this);
                Collapse();
                return;
            }

            to = new double[] { source.X, source.Y, source.Width, source.Height };
        }

        _leaving = (from, to, System.Diagnostics.Stopwatch.GetTimestamp());
        SetWindowLong(_handle, -20, GetWindowLong(_handle, -20) | 0x00080000 | 0x00000020); // WS_EX_LAYERED | WS_EX_TRANSPARENT
        SetLayeredWindowAttributes(_handle, 0, 255, 0x2 /* LWA_ALPHA */);
        CompositionTarget.Rendering += OnLeaving;
    }

    /// <summary>缩回去的每一帧：大小和整扇的不透明度一起走（窗口的底是系统画的亚克力，只淡内容的话会剩一块空板）。</summary>
    private void OnLeaving(object? sender, object e)
    {
        if (_leaving is not { } leaving)
        {
            return;
        }

        var part = Math.Min(1, System.Diagnostics.Stopwatch.GetElapsedTime(leaving.Start).TotalSeconds
            / (Motion.Reduced ? MotionCurves.ReducedFadeSeconds : UnzoomSeconds));
        if (part >= 1)
        {
            Collapse();
            return;
        }

        var eased = part < 0.5 ? 2 * part * part : 1 - 2 * (1 - part) * (1 - part);
        for (var side = 0; side < 4; side++)
        {
            _frame[side] = leaving.From[side] + (leaving.To[side] - leaving.From[side]) * eased;
        }

        ApplyFrame();
        SetLayeredWindowAttributes(_handle, 0, (byte)Math.Round(255 * (1 - eased)), 0x2 /* LWA_ALPHA */);
    }

    /// <summary>藏起来、拆掉内容。</summary>
    private void Collapse()
    {
        // 先藏、再摘掉整扇透明那一档：反过来会闪一帧实的
        WindowReveal.HideNow(this);
        StopLeaving();
        _root.Children.Clear();
    }

    /// <summary>不缩了（缩完了，或者缩到一半又打开）。</summary>
    private void StopLeaving()
    {
        if (_leaving is null)
        {
            return;
        }

        _leaving = null;
        CompositionTarget.Rendering -= OnLeaving;
        WindowReveal.HideNow(this);
        SetWindowLong(_handle, -20, GetWindowLong(_handle, -20) & ~(0x00080000 | 0x00000020));
    }

    /// <summary>窗口挪到、改到 target：spring 是 null 时当场到，不然从眼下的样子走过去（正走着的带着速度换目标）。</summary>
    private void MoveTo(RectInt32 target, SpringSpec? spring)
    {
        var to = new double[] { target.X, target.Y, target.Width, target.Height };
        var lead = spring is null ? 0 : WindowStage.Hold(this, target.Width * 1.05, target.Height * 1.05);

        for (var side = 0; side < 4; side++)
        {
            if (spring is { } spec)
            {
                _springs[side].Start(_frame[side], to[side], spec, lead);
            }
            else
            {
                _springs[side].Stop();
                _frame[side] = to[side];
            }
        }

        StopWaiting();
        if (spring is null)
        {
            // 开着时当场换大小（按住方向键连着走）：变大的那截里面还没画上，先换窗口会白一块，等它画上再换（WindowStage）
            _waiting = AppWindow.IsVisible ? WindowStage.Hold(this, target.Width, target.Height) : 0;
            if (_waiting > 0)
            {
                CompositionTarget.Rendering += OnWaiting;
            }
            else
            {
                ApplyFrame();
            }
        }
    }

    private void OnWaiting(object? sender, object e)
    {
        if (--_waiting <= 0)
        {
            StopWaiting();
            ApplyFrame();
        }
    }

    private void StopWaiting()
    {
        _waiting = 0;
        CompositionTarget.Rendering -= OnWaiting;
    }

    /// <summary>四条边各取整（宽高单独取整的话，走动时右边、下边会一抖一抖）。</summary>
    private void ApplyFrame()
    {
        var (left, top) = ((int)Math.Round(_frame[0]), (int)Math.Round(_frame[1]));
        AppWindow.MoveAndResize(new RectInt32(
            left, top, Math.Max(1, (int)Math.Round(_frame[0] + _frame[2]) - left), Math.Max(1, (int)Math.Round(_frame[1] + _frame[3]) - top)));
    }

    /// <summary>整张卡，和里面换条目时要淡入的那块内容。</summary>
    private (Grid Card, Border Content) Build(
        ClipEntry entry, string query, string displayText, QuickLookActions actions, double scale, bool fadesHeader)
    {
        var corner = Theme.Corner("Kitty.Corner.Card");
        var grid = new Grid
        {
            Margin = new Thickness(Inset),
            CornerRadius = corner,
            Background = Theme.Brush("Kitty.Card", Color.FromArgb(140, 255, 255, 255)),
            BorderBrush = Theme.Brush("Kitty.Hairline", Color.FromArgb(20, 0, 0, 0)),
            BorderThickness = new Thickness(1),
        };
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(40) });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var header = Header(entry, scale, corner);
        if (fadesHeader && _header is { } before && !string.Equals(before.Exe, entry.SourceExe, StringComparison.OrdinalIgnoreCase))
        {
            // 换了来源（mac .animation(iconSwap, value: sourceBundleID)）：旧的底盖在新的上面、0.25 秒淡出。透明了留着不碍事，下次整张卡重画
            var old = new Border { Background = before.Header.Background, Margin = new Thickness(-Edge, 0, -Edge, 0), IsHitTestVisible = false };
            Grid.SetColumnSpan(old, 3);
            header.Children.Insert(0, old);
            Motion.Fade(old, 0f, 0.25);
        }

        _header = (header, entry.SourceExe);
        grid.Children.Add(header);

        var body = Body(entry, query, displayText, scale);
        var bodyHost = new Border { Padding = new Thickness(Edge, Edge, Edge, body is ScrollViewer ? 0 : Edge), Child = body };
        if (body is ScrollViewer bodyScroll)
        {
            EdgeScroll.ToRightEdge(bodyScroll, Edge);
        }

        Grid.SetRow(bodyHost, 1);
        grid.Children.Add(bodyHost);

        var footer = Footer(entry, actions);
        Grid.SetRow(footer, 2);
        grid.Children.Add(footer);
        AutomationProperties.SetName(grid, T("放大预览：{0}", ClipRowView.TitleText(entry)));
        return (grid, bodyHost);
    }

    /// <summary>来源程序彩色页眉 40：图标 18（取不到就没有）+ 程序名（认不出来源写「未知来源」）+ 右边「类型 · 大小 · 精确时间」。</summary>
    private static Grid Header(ClipEntry entry, double scale, CornerRadius corner)
    {
        var header = new Grid
        {
            Padding = new Thickness(Edge, 0, Edge, 0),
            CornerRadius = new CornerRadius(corner.TopLeft, corner.TopRight, 0, 0),
        };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var title = new TextBlock
        {
            Text = string.IsNullOrEmpty(entry.SourceTitle) ? T("未知来源") : entry.SourceTitle,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
        };
        var meta = new TextBlock
        {
            Text = MetaText(entry),
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0),
        };
        Paint(header, title, meta, SystemBlue);
        if (ClipIcons.HasAppIcon(entry.SourceExe))
        {
            // 间距挂在图标自己身上：取不到图标时名字贴着左边线
            var icon = new Image
            {
                Width = 18,
                Height = 18,
                Stretch = Stretch.Uniform,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0),
                Visibility = Visibility.Collapsed,
            };
            void ShowIcon(ImageSource image)
            {
                icon.Source = image;
                icon.Visibility = Visibility.Visible;
            }

            if (ClipIcons.AppIcon(entry.SourceExe, scale, ShowIcon) is { } cached)
            {
                ShowIcon(cached);
            }

            header.Children.Add(icon);
            _ = TintAsync(header, title, meta, entry.SourceExe, scale);
        }

        Grid.SetColumn(title, 1);
        header.Children.Add(title);
        Grid.SetColumn(meta, 2);
        header.Children.Add(meta);
        return header;
    }

    /// <summary>「JSON · 57 字 · 14:02」「图片 · 120 KB · 14:02」「2 个文件 · 14:02」（mac PreviewView.meta：图片的宽×高写在图右上角）。</summary>
    private static string MetaText(ClipEntry entry)
    {
        var detail = entry.Kind switch
        {
            ClipKind.Image => entry.ImageBytes > 0 ? T("图片") + " · " + ClipLensView.Size(entry.ImageBytes) : T("图片"),
            ClipKind.Files => T("{0} 个文件", entry.Files.Length),
            _ => (entry.Form is { } form ? ContentForms.Title(form) : T("文本")) + " · " + ClipLensView.CharacterCount(entry.Text),
        };
        return detail + " · " + ClipLensView.ExactTime(entry.CopiedAt);
    }

    /// <summary>系统蓝（mac systemBlue）：认不出来源、图标取不出颜色时页眉和卡片色带的底子。</summary>
    internal static Color SystemBlue => Theme.Value(0x007AFF, 0x0A84FF);

    /// <summary>页眉取来源程序图标的主色；只在这里和卡片样式的色带（PLAN-v39），主界面保持中性。</summary>
    private static async Task TintAsync(Grid header, TextBlock title, TextBlock meta, string exe, double scale)
    {
        if (await IconAccentAsync(exe, scale) is { } accent)
        {
            Paint(header, title, meta, Color.FromArgb(255, accent.R, accent.G, accent.B));
        }
    }

    /// <summary>按 Core 的 HeaderStyle 定底色和字色；底往下深 8%。</summary>
    private static void Paint(Grid header, TextBlock title, TextBlock meta, Color accent)
    {
        var style = ClipPreviewRules.HeaderStyle(accent.R, accent.G, accent.B);
        header.Background = new LinearGradientBrush
        {
            StartPoint = new Windows.Foundation.Point(0, 0),
            EndPoint = new Windows.Foundation.Point(0, 1),
            GradientStops =
            {
                new GradientStop { Color = Color.FromArgb(255, style.R, style.G, style.B), Offset = 0 },
                new GradientStop { Color = Color.FromArgb(255, (byte)(style.R * 0.92), (byte)(style.G * 0.92), (byte)(style.B * 0.92)), Offset = 1 },
            },
        };
        var ink = new SolidColorBrush(style.DarkText ? Color.FromArgb(217, 0, 0, 0) : Colors.White);
        title.Foreground = ink;
        meta.Foreground = ink;
    }

    /// <summary>程序算过的主色（卡片样式一排里同一个程序的卡很多，只算一次；取不到的记成 null）。</summary>
    private static readonly Dictionary<string, (byte R, byte G, byte B)?> IconAccents = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>来源程序图标的主色（Core IconAccent）；图标取不到、挑不出颜色时 null（页眉、色带用系统蓝）。</summary>
    internal static async Task<(byte R, byte G, byte B)?> IconAccentAsync(string exe, double scale)
    {
        if (IconAccents.TryGetValue(exe, out var known))
        {
            return known;
        }

        (byte R, byte G, byte B)? result = null;
        try
        {
            if (await Task.Run(() => ShellIcons.LoadPng(exe, scale, 24)) is { } png)
            {
                result = await AccentAsync(png);
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"clipboard.icon-color-failed {ex.GetType().Name}");
        }

        // ponytail: 只增不减，几十个程序几百字节；真多了再换 LRU
        IconAccents[exe] = result;
        return result;
    }

    /// <summary>一张图标（PNG / ICO…的字节）的主色：缩到 12 × 12 采样，规则在 Core IconAccent；解不开返回 null。</summary>
    internal static async Task<(byte R, byte G, byte B)?> AccentAsync(byte[] image)
    {
        try
        {
            using var stream = new InMemoryRandomAccessStream();
            using (var writer = new DataWriter(stream.GetOutputStreamAt(0)))
            {
                writer.WriteBytes(image);
                await writer.StoreAsync();
            }

            var decoder = await BitmapDecoder.CreateAsync(stream);
            var data = await decoder.GetPixelDataAsync(
                BitmapPixelFormat.Bgra8, BitmapAlphaMode.Straight,
                new BitmapTransform { ScaledWidth = 12, ScaledHeight = 12, InterpolationMode = BitmapInterpolationMode.Fant },
                ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
            return ClipPreviewRules.IconAccent(data.DetachPixelData());
        }
        catch (Exception ex)
        {
            Log.Warn($"clipboard.icon-color-failed {ex.GetType().Name}");
            return null;
        }
    }

    private FrameworkElement Body(ClipEntry entry, string query, string displayText, double scale)
    {
        _selectable = null;
        Link = null;
        switch (entry.Kind)
        {
            case ClipKind.Image:
                return ImageBody(entry, query, scale);
            case ClipKind.Files:
                return FilesBody(entry, scale);
        }

        var text = entry.Text ?? string.Empty;
        if (entry.Form == ContentForm.Color && ContentForms.Color(text) is { } color)
        {
            return ColorBody(color);
        }

        if (entry.Form == ContentForm.Link && LinkPreviewRules.SingleUrl(text) is { } uri)
        {
            Link = new ClipLinkLens(uri, LinkCardStyle.Large);
            if (LinkPreviewService.Enabled && LinkPreviewService.Peek(uri) is { } cached)
            {
                Link.Update(cached, animate: false);
            }

            _selectable = Link.Address;
            return Link;
        }

        // 字号 ×1.2：正文 14 → 17，代码 12 → 14
        var shown = displayText.Length > 200_000 ? displayText[..200_000] : displayText;
        var block = entry.Form is ContentForm.Code or ContentForm.Json
            ? Selectable(shown, query, 14, mono: true)
            : Selectable(shown, query, 17, mono: false);
        if (entry.Form is ContentForm.Code or ContentForm.Json)
        {
            ClipLensView.Colorize(block, shown, entry.Form == ContentForm.Json);
        }

        return new ScrollViewer { Content = block, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 0, 0, Edge) };
    }

    /// <summary>
    /// 颜色（mac ColorCard）：满宽的大色块（正中写 HEX，按亮度选黑白字）+ 四种写法一行一个，点一下复制、右边的图标换对勾。
    /// 这几行没有底：字和复制图标直接贴着色块的左右边线。复制的色值不记进历史（记新条目会把选中跳走）。
    /// </summary>
    private static Grid ColorBody(Rgba color)
    {
        var values = ClipPreviewRules.ColorValues(color);
        var grid = new Grid { RowSpacing = 8 };
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star), MinHeight = 72 });
        var swatch = new Grid { CornerRadius = Theme.Corner("Kitty.Corner.Card") };
        if (color.Alpha < 1)
        {
            swatch.Children.Add(ClipRowView.Checker(4000, 1000, 8));
        }

        swatch.Children.Add(new Border
        {
            CornerRadius = Theme.Corner("Kitty.Corner.Card"),
            Background = new SolidColorBrush(ClipLensView.ToColor(color)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(51, 255, 255, 255)),
            BorderThickness = new Thickness(1),
            Child = new TextBlock
            {
                Text = values[0],
                FontSize = 22,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(ClipPreviewRules.IsLight(color) ? Color.FromArgb(204, 0, 0, 0) : Colors.White),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        });
        grid.Children.Add(swatch);
        for (var index = 0; index < values.Length; index++)
        {
            var value = values[index];
            var icon = new FontIcon { Glyph = Glyphs.Copy, FontSize = 12, Foreground = Theme.SecondaryText(), VerticalAlignment = VerticalAlignment.Center };
            var line = new Grid();
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            line.Children.Add(new TextBlock
            {
                Text = value,
                FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                FontSize = 12,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
            });
            Grid.SetColumn(icon, 1);
            line.Children.Add(icon);
            var row = new Button
            {
                Content = line,
                Height = 26,
                Padding = new Thickness(0),
                BorderThickness = new Thickness(0),
                Background = new SolidColorBrush(Colors.Transparent),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                IsTabStop = false,
            };
            SettingsUi.Plain(row);
            Motion.PressScale(row);
            AutomationProperties.SetName(row, T("复制 {0}", value));
            row.Click += (_, _) => ClipLensView.CopyColor(row, icon, value);
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(row, index + 1);
            grid.Children.Add(row);
        }

        return grid;
    }

    private TextBlock Selectable(string text, string query, double size, bool mono)
    {
        var block = new TextBlock
        {
            Text = text,
            FontSize = size,
            LineHeight = Math.Round(size * 1.45),
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true,
            SelectionHighlightColor = new SolidColorBrush(Theme.AccentColor),
        };
        if (mono)
        {
            block.FontFamily = new FontFamily("Cascadia Mono, Consolas");
        }

        if (query.Length > 0)
        {
            var highlighter = new Microsoft.UI.Xaml.Documents.TextHighlighter { Background = new SolidColorBrush(Color.FromArgb(89, 255, 204, 0)) };
            foreach (var (start, length) in Search.HitRanges(text, query))
            {
                highlighter.Ranges.Add(new Microsoft.UI.Xaml.Documents.TextRange { StartIndex = start, Length = length });
            }

            block.TextHighlighters.Add(highlighter);
        }

        _selectable ??= block;
        return block;
    }

    /// <summary>图片：在棋盘格里居中、等比显示整张，右上角「宽×高」胶囊（大小在页眉里）；下面是识别到的文字（能选中，搜索词黄底）。</summary>
    private FrameworkElement ImageBody(ClipEntry entry, string query, double scale)
    {
        var grid = new Grid { RowSpacing = 8 };
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var area = new Grid { CornerRadius = Theme.Corner("Kitty.Corner.Card") };
        area.Children.Add(ClipRowView.Checker(4000, 3000, 8));
        var image = new Image { Stretch = Stretch.Uniform };
        area.Children.Add(new Border
        {
            // 图按自己的形状裁成小圆角再居中（mac .clipShape(control)）：外框居中，就和图显示出来的一样大
            CornerRadius = Theme.Corner("Kitty.Corner.Control"),
            Margin = new Thickness(8),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = image,
        });
        if (entry.Width > 0)
        {
            area.Children.Add(new Border
            {
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 8, 8, 0),
                Padding = new Thickness(8, 2, 8, 2),
                CornerRadius = new CornerRadius(10),
                // mac .ultraThinMaterial：透出后面的图
                Background = ClipPalette.Surface(),
                Child = new TextBlock { Text = $"{entry.Width}×{entry.Height}", FontSize = 11, FontWeight = FontWeights.Medium },
            });
        }

        grid.Children.Add(area);
        var path = Paths.ImagesFile(entry.Id);
        if (File.Exists(path))
        {
            // 老条目没存宽高（Width 是 0）：照最大的解
            _ = LoadImageAsync(image, path, entry.Width > 0 ? Math.Min(entry.Width, 2400) : 2400);
        }

        if (!string.IsNullOrWhiteSpace(entry.OcrText))
        {
            var heading = new TextBlock { Text = T("识别到的文字"), FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Theme.TertiaryText() };
            Grid.SetRow(heading, 1);
            grid.Children.Add(heading);
            var words = new ScrollViewer { Content = Selectable(entry.OcrText!, query, 14, mono: false), MaxHeight = ClipPreviewRules.OcrHeight };
            EdgeScroll.ToRightEdge(words, Edge);
            Grid.SetRow(words, 2);
            grid.Children.Add(words);
        }

        return grid;
    }

    private static async Task LoadImageAsync(Image image, string path, int width)
    {
        try
        {
            using var stream = await FileRandomAccessStream.OpenAsync(path, FileAccessMode.Read);
            var bitmap = new BitmapImage { DecodePixelWidth = Math.Max(64, width) };
            await bitmap.SetSourceAsync(stream);
            image.Source = bitmap;
        }
        catch (Exception ex)
        {
            Log.Warn($"clipboard.quicklook-image-failed {ex.GetType().Name}");
        }
    }

    /// <summary>文件：一个文件是 256 的系统缩略图 + 名字 + 路径（能选中）；6 个以内是缩略图网格，更多是列表。</summary>
    private FrameworkElement FilesBody(ClipEntry entry, double scale)
    {
        var files = entry.Files;
        if (files.Length == 1)
        {
            var stack = new StackPanel { Spacing = 10, Padding = new Thickness(0, 0, 0, Edge) };
            stack.Children.Add(Thumbnail(files[0], 256, scale, HorizontalAlignment.Left));
            stack.Children.Add(MiddleTrim.Attach(new TextBlock
            {
                Text = ClipRowView.FileName(files[0]),
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis,
            }));
            stack.Children.Add(Selectable(files[0], string.Empty, 13, mono: true));
            return new ScrollViewer { Content = stack };
        }

        // 6 个以内：64 的缩略图网格 + 居中的文件名（mac FileGrid：一格至少 84、间距 10 / 12）
        if (files.Length <= 6)
        {
            var wrap = new VariableSizedWrapGrid { Orientation = Orientation.Horizontal, ItemWidth = 108, ItemHeight = 114 };
            foreach (var file in files)
            {
                var cell = new StackPanel { Spacing = 6, Width = 98 };
                cell.Children.Add(Thumbnail(file, 64, scale, HorizontalAlignment.Center));
                cell.Children.Add(MiddleTrim.Attach(new TextBlock
                {
                    Text = ClipRowView.FileName(file),
                    FontSize = 12,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxLines = 2,
                    TextWrapping = TextWrapping.Wrap,
                    TextAlignment = TextAlignment.Center,
                }));
                ToolTipService.SetToolTip(cell, file);
                wrap.Children.Add(cell);
            }

            return new ScrollViewer { Content = wrap };
        }

        // 更多是列表：18 的图标 + 名字 + 路径；最多列 120 个（每行都要在后台取一次图标），多的在末尾说一声（同 mac）
        var list = new StackPanel { Spacing = 8, Padding = new Thickness(0, 0, 0, Edge) };
        foreach (var file in files.Take(FileListLimit))
        {
            var line = new Grid { ColumnSpacing = 8 };
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            line.Children.Add(Thumbnail(file, 18, scale, HorizontalAlignment.Left));
            var texts = new StackPanel();
            texts.Children.Add(MiddleTrim.Attach(new TextBlock
            {
                Text = ClipRowView.FileName(file),
                FontSize = 14,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxLines = 1,
            }));
            texts.Children.Add(MiddleTrim.Attach(new TextBlock
            {
                Text = file,
                FontSize = 12,
                Foreground = Theme.SecondaryText(),
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxLines = 1,
            }));
            Grid.SetColumn(texts, 1);
            line.Children.Add(texts);
            list.Children.Add(line);
        }

        if (files.Length > FileListLimit)
        {
            list.Children.Add(new TextBlock
            {
                Text = T("还有 {0} 个", files.Length - FileListLimit),
                FontSize = 12,
                Foreground = Theme.SecondaryText(),
            });
        }

        return new ScrollViewer { Content = list };
    }

    /// <summary>文件列表最多列这么多个（mac FileGrid.listLimit）。</summary>
    private const int FileListLimit = 120;

    /// <summary>一个文件的系统缩略图：先按名字给个符号（PLAN-v40 R203，mac E8：界面线程上不碰路径），真的在后台取。</summary>
    private static Grid Thumbnail(string file, double side, double scale, HorizontalAlignment alignment)
    {
        var thumb = new Grid { Width = side, Height = side, HorizontalAlignment = alignment, VerticalAlignment = VerticalAlignment.Center };
        thumb.Children.Add(new FontIcon
        {
            Glyph = ClipPreviewRules.LooksLikeFolder(file) ? Glyphs.Folder : Glyphs.File,
            FontSize = Math.Max(14, side * 0.6),
            Foreground = Theme.SecondaryText(),
        });
        _ = LoadThumbnailAsync(thumb, file, (uint)Math.Round(side * scale));
        return thumb;
    }

    private static async Task LoadThumbnailAsync(Grid host, string path, uint size)
    {
        try
        {
            // 在不在、是不是文件夹放到线程池上查（PLAN-v40 R203，同透镜 R51）：网络盘断了时每个都能卡好几秒
            var (exists, folder) = await Task.Run(() =>
            {
                var isFolder = Directory.Exists(path);
                return (isFolder || File.Exists(path), isFolder);
            });
            if (!exists)
            {
                return;
            }

            Windows.Storage.FileProperties.StorageItemThumbnail thumbnail = folder
                ? await (await StorageFolder.GetFolderFromPathAsync(path)).GetThumbnailAsync(
                    Windows.Storage.FileProperties.ThumbnailMode.SingleItem, size, Windows.Storage.FileProperties.ThumbnailOptions.ResizeThumbnail)
                : await (await StorageFile.GetFileFromPathAsync(path)).GetThumbnailAsync(
                    Windows.Storage.FileProperties.ThumbnailMode.SingleItem, size, Windows.Storage.FileProperties.ThumbnailOptions.ResizeThumbnail);
            using (thumbnail)
            {
                if (thumbnail is null || thumbnail.Size == 0)
                {
                    return;
                }

                var bitmap = new BitmapImage();
                await bitmap.SetSourceAsync(thumbnail);
                host.Children.Clear();
                host.Children.Add(new Image { Source = bitmap, Stretch = Stretch.Uniform });
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"clipboard.quicklook-thumbnail-failed {ex.GetType().Name}");
        }
    }

    /// <summary>页脚（顶上一条发丝线）：左边粘贴、复制（这一条，不管勾选）、按类型的第 3 个，最右边操作 Ctrl+K；胶囊之间 6、上下 8、左右 12。</summary>
    private Border Footer(ClipEntry entry, QuickLookActions actions)
    {
        var row = new Grid { ColumnSpacing = 6 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var left = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        _third = null;
        left.Children.Add(Pill(T("粘贴"), Glyphs.Return, null, actions.Paste));
        left.Children.Add(Pill(T("复制"), Glyphs.Copy, null, () => actions.Copy(entry)));
        if (actions.Third is { } third && actions.ThirdTitle is { } title)
        {
            var pill = Pill(title, actions.ThirdGlyph ?? Glyphs.More, null, () => third(entry));
            _third = (FrameworkElement)((StackPanel)pill.Content).Children[0];
            left.Children.Add(pill);
        }

        row.Children.Add(left);
        var more = Pill(T("操作"), Glyphs.More, "Ctrl+K", actions.Actions);
        Grid.SetColumn(more, 1);
        row.Children.Add(more);
        return new Border
        {
            Child = row,
            Padding = new Thickness(Edge, 8, Edge, 8),
            BorderBrush = Theme.Brush("Kitty.Hairline", Color.FromArgb(20, 0, 0, 0)),
            BorderThickness = new Thickness(0, 1, 0, 0),
        };
    }

    /// <summary>胶囊按钮（mac Pill）：高 26、浅底、图标到字 6、12 号 medium，左右 10（带键帽的右边 6），按下缩到 0.97。</summary>
    private static Button Pill(string text, string glyph, string? key, Action action)
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        content.Children.Add(new FontIcon { Glyph = glyph, FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
        content.Children.Add(new TextBlock { Text = text, FontSize = 12, FontWeight = FontWeights.Medium, VerticalAlignment = VerticalAlignment.Center });
        if (key is not null)
        {
            content.Children.Add(KeyCap.Create(key));
        }

        var fill = Theme.Brush("Kitty.Fill.Control", Color.FromArgb(20, 128, 128, 128));
        var button = new Button
        {
            Content = content,
            Height = 26,
            Padding = new Thickness(10, 0, key is null ? 10 : 6, 0),
            CornerRadius = new CornerRadius(13),
            BorderThickness = new Thickness(0),
            Background = fill,
            IsTabStop = false,
        };
        // 悬停、按下底不变（mac 只有按下缩一点）
        button.Resources["ButtonBackgroundPointerOver"] = fill;
        button.Resources["ButtonBackgroundPressed"] = fill;
        Motion.PressScale(button);
        button.Click += (_, _) => action();
        AutomationProperties.SetName(button, text);
        return button;
    }

    [System.Runtime.InteropServices.LibraryImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)]
    private static partial int GetWindowLong(IntPtr hwnd, int index);

    [System.Runtime.InteropServices.LibraryImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)]
    private static partial int SetWindowLong(IntPtr hwnd, int index, int value);

    [System.Runtime.InteropServices.LibraryImport("user32.dll", SetLastError = true)]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static partial bool SetLayeredWindowAttributes(IntPtr hwnd, uint key, byte alpha, uint flags);

    [System.Runtime.InteropServices.LibraryImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    private static partial IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);
}
