// 状态屏画面上的几块（PLAN-v12 N5，照 mac StatusScreen/StatusScreenView.swift 和 mac-whisker/status-screen.md）：
// 告示那一列（表情 → 标题 → 说明 → 小字，居中，左右各留屏宽 10%）、退出提示胶囊（进度环 + 按住 Esc 退出）、密码框（一排圆点）、
// 设置和选状态面板里的缩小预览。整屏的会话（StatusScreenHost）、每屏的窗口（StatusScreenPanel）都从这里取，尺寸按标题字号的比例：
// 标题 = 屏高 × 0.075（夹在 44–96 DIP），表情 1.3 倍、说明 0.36 倍、小字 max(13, 0.2 倍)；图标到标题 0.3、标题到说明 0.25、到小字 0.5。
// 永远深色（HUD 家族），只有退出提示的进度环用强调色（截图那一套不随深浅的品牌粉）。
// 出场（PlayEntrance，只有状态屏做；全屏提醒 mac 就没有出场）：表情落下弹一下、标题逐字浮现（StatusEntrance 的时间表，每个字各自从下面浮上来、
// 从放大一点收到原样、淡入，R107）、说明和小字随后淡入；小字是 TickerText（整行排一次再切开，变了的数字滚过去）。
// 每个字还从模糊 8 变清楚（mac GlyphEmerge，PLAN-v45 块 7 复查）：每个字那一块上面盖一个背景模糊的合成层精灵（BackdropBrush + 高斯模糊，
// 模糊量跟着这个字的时间表收到 0），播完拿掉；建不起来时退回放大 1.12 收回来（R107 的做法）。
// 标题放不下两行时先缩、最多缩到一半再截（mac minimumScaleFactor(0.5)，FitTitle），字号在切片之前定。
// 提醒到点进来的（PLAN-v76 R523）：标题下面多一行「提醒：交周报」，不遮屏的胶囊上写它代替状态的标题；熄屏什么都不写。
// 不遮屏（PLAN-v29 Z1，mac fe1bfc8f / f48e8317 的 clearCapsule）：顶上一枚胶囊（ClearContent）——表情 22 + 外面一圈 30 的进度环、标题、
// 「按住 Esc 退出」；收着只剩表情，展开 / 收起跟着 snap（PLAN-v72）。告示 / 透出那行小字按状态的「显示时间」显示不显示（Z2，mac efca5e46）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;

namespace KittyTools;

internal static class StatusScreenView
{
    /// <summary>HUD 的字色（mac Style.HUD.text / secondaryText）：主文字白 95%，说明和小字白 60%（给路过的人看的，不用第三档）。</summary>
    public static readonly Color HudText = ColorHelper.FromArgb(242, 255, 255, 255);

    public static readonly Color HudSecondary = ColorHelper.FromArgb(153, 255, 255, 255);

    /// <summary>HUD 底板 / 胶囊的底（同长截图面板、录制条的深灰）。</summary>
    public static readonly Color HudFill = ColorHelper.FromArgb(255, 32, 32, 32);

    /// <summary>透出样式的压暗（mac HUD.scrim：黑 0.68，高对比度 0.82）。</summary>
    public static byte ScrimAlpha(bool highContrast) => highContrast ? (byte)209 : (byte)174;

    /// <summary>告示那一列：几个要单独动的元素拿出来（晃标题、甩表情、每秒换小字）。</summary>
    internal sealed class Column
    {
        public required StackPanel Root { get; init; }

        public required TextBlock Title { get; init; }

        /// <summary>标题外面那一格：逐字浮现时每个字的那一份叠在这里（晃的时候晃它，一起晃）。</summary>
        public required Grid TitleBox { get; init; }

        /// <summary>被碰时甩的是它。</summary>
        public FrameworkElement? Emoji { get; init; }

        /// <summary>表情外面那一格：出场时落下来的是它——和甩分开，还没落完就被碰时两样各走各的（mac 两个修饰）。</summary>
        public Grid? EmojiBox { get; init; }

        /// <summary>「提醒：交周报」：提醒到点进来的才有，标题下面、说明上面（PLAN-v76 R523）。</summary>
        public TextBlock? Reminder { get; init; }

        public TextBlock? Detail { get; init; }

        /// <summary>每秒在变的那行小字；关了「显示时间」、全屏提醒（自己排一行）是 null。</summary>
        public TickerText? Footer { get; init; }

        /// <summary>标题的字号（按屏高算的那个，没因为放不下缩过）：间距、落下多高都是它的倍数。</summary>
        public required double Size { get; init; }
    }

    /// <summary>要做出场的那一列先整个藏着：窗口画第一帧、显形的那几十毫秒里不露出摆好的样子（PlayEntrance 时放出来）。</summary>
    public static void HoldEntrance(Column column) => ElementCompositionPreview.GetElementVisual(column.Root).Opacity = 0f;

    /// <summary>
    /// 出场（mac Z16a，动画开着、没减弱动态效果时才做）：表情从上方 标题 × 0.9 处、0.3 倍大落到原位弹一下（pop）；标题逐字浮现；
    /// 说明和小字等最后一个字浮到一半，一起 0.28 秒淡入。
    /// </summary>
    public static void PlayEntrance(Column column)
    {
        ElementCompositionPreview.GetElementVisual(column.Root).Opacity = 1f;
        if (column.EmojiBox is { } emoji)
        {
            Motion.DropIn(emoji, column.Size * StatusScreenRules.EmojiDrop, StatusScreenRules.EmojiFrom);
        }

        var entrance = new StatusEntrance(new System.Globalization.StringInfo(column.Title.Text).LengthInTextElements);
        EmergeTitle(column.TitleBox, column.Title, entrance);
        var rest = (int)Math.Round(entrance.RestStart * 1000);
        foreach (var line in new[] { column.Reminder, column.Detail }.OfType<TextBlock>())
        {
            Motion.FadeIn(line, StatusEntrance.RestSpan, rest);
        }

        if (column.Footer is { } footer)
        {
            Motion.FadeIn(footer, StatusEntrance.RestSpan, rest);
        }
    }

    /// <summary>
    /// 标题逐字浮现（R107，mac GlyphEmerge）：标题照常排一次（原来那个 TextBlock，播的时候藏着），每个字一份一模一样的标题、只露这个字
    /// 那一块（UIElement.Clip：横向从这个字的左边到下一个字的左边，一行的头尾放宽到整行；纵向是它那一行）——各份和原来的排法一模一样
    /// （同样的字、同样的约束），播完拿掉、换回原来那个，逐像素对得上；同 mac Ticker「整行排一次再切开」的思路。每一份在合成器里走一遍
    /// （Motion.Emerge），UI 线程不逐帧动。量不出字的位置（TextPointer 不给、给的不像话）就退回整行淡入浮上来。
    /// </summary>
    private static void EmergeTitle(Grid box, TextBlock title, StatusEntrance entrance)
    {
        title.Opacity = 0;
        var started = false;

        void Start()
        {
            if (started || title.ActualWidth <= 0 || title.ActualHeight <= 0)
            {
                return;
            }

            started = true;
            title.LayoutUpdated -= OnLayout;
            IReadOnlyList<Windows.Foundation.Rect>? slices = null;
            try
            {
                slices = GlyphSlices(title);
            }
            catch (Exception ex)
            {
                Log.Warn($"status.title-slices-failed {ex.GetType().Name}");
            }

            if (slices is null)
            {
                title.Opacity = 1;
                Motion.Entrance(title, MotionCurve.Glide, rise: (float)(title.FontSize * StatusEntrance.RiseFactor));
                return;
            }

            // 每个字从模糊 8 变清楚；建不起来就退回放大一点再收回来
            var blur = BlurGlyphs(box, title, slices, entrance);
            var scale = blur is null ? (float)StatusEntrance.EmergeScale : 1f;
            var copies = new List<TextBlock>(slices.Count);
            for (var index = 0; index < slices.Count; index++)
            {
                var slice = slices[index];
                var copy = new TextBlock
                {
                    Text = title.Text,
                    FontSize = title.FontSize,
                    FontWeight = title.FontWeight,
                    FontFamily = title.FontFamily,
                    Foreground = title.Foreground,
                    TextWrapping = title.TextWrapping,
                    TextTrimming = title.TextTrimming,
                    MaxLines = title.MaxLines,
                    TextAlignment = title.TextAlignment,
                    HorizontalAlignment = title.HorizontalAlignment,
                    VerticalAlignment = title.VerticalAlignment,
                    Clip = new RectangleGeometry { Rect = slice },
                    IsHitTestVisible = false,
                };
                AutomationProperties.SetAccessibilityView(copy, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
                // 建好就透明：Motion.Emerge 等它挂上（Loaded）才设起点，中间那一帧会把整行画出来（R107 审查）
                ElementCompositionPreview.GetElementVisual(copy).Opacity = 0f;
                box.Children.Add(copy);
                copies.Add(copy);
                Motion.Emerge(
                    copy, entrance.GlyphStart(index), StatusEntrance.GlyphSpan, (float)(title.FontSize * StatusEntrance.RiseFactor),
                    scale,
                    new System.Numerics.Vector2((float)(slice.X + slice.Width / 2), (float)(slice.Y + slice.Height / 2)));
            }

            _ = HandBackAsync(box, title, copies, entrance.End, blur is not null);
        }

        void OnLayout(object? sender, object args) => Start();

        title.LayoutUpdated += OnLayout;
        Start();
    }

    /// <summary>播完（End 之后再等一帧多）拿掉各份和模糊那一层、露出原来那个标题。窗口关了也只是从一棵不在屏上的树里拿掉几个元素。</summary>
    private static async Task HandBackAsync(Grid box, TextBlock title, List<TextBlock> copies, double end, bool blurred)
    {
        await Task.Delay(TimeSpan.FromSeconds(end + 0.05));
        try
        {
            title.Opacity = 1;
            foreach (var copy in copies)
            {
                box.Children.Remove(copy);
            }

            if (blurred)
            {
                ElementCompositionPreview.SetElementChildVisual(box, null);
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"status.title-handback-failed {ex.GetType().Name}");
        }
    }

    /// <summary>
    /// 每个字从模糊 8 变清楚（mac GlyphEmerge 的 blur）：每个字那一块（GlyphSlices，标题坐标）上面盖一个合成层精灵，画的是它身后的东西
    /// （BackdropBrush：那个字浮上来的那一份和身后纯色的底）过一道高斯模糊，模糊量跟这个字的时间表一样从 8 收到 0（三次方缓出）。
    /// 精灵挂在那一格上（ElementCompositionPreview，压在各份上面），块和块正好接上、不叠（叠的地方会模糊两遍）；边上按「硬边」取
    /// （BorderMode.Hard），身后是纯色的底，块的边上不露缝。播完 HandBackAsync 拿掉。建不起来（效果、背景画刷不支持）给 null。
    /// </summary>
    private static Microsoft.UI.Composition.ContainerVisual? BlurGlyphs(
        Grid box, TextBlock title, IReadOnlyList<Windows.Foundation.Rect> slices, StatusEntrance entrance)
    {
        try
        {
            var compositor = ElementCompositionPreview.GetElementVisual(box).Compositor;
            var origin = title.TransformToVisual(box).TransformPoint(new Windows.Foundation.Point(0, 0));
            // 效果描述只在建工厂时读一次（不在显卡上实现，不用放）
            var effect = new Microsoft.Graphics.Canvas.Effects.GaussianBlurEffect
            {
                Name = "Blur",
                BlurAmount = (float)StatusEntrance.BlurRadius,
                BorderMode = Microsoft.Graphics.Canvas.Effects.EffectBorderMode.Hard,
                Source = new Microsoft.UI.Composition.CompositionEffectSourceParameter("backdrop"),
            };
            var factory = compositor.CreateEffectFactory(effect, new[] { "Blur.BlurAmount" });
            var ease = compositor.CreateCubicBezierEasingFunction(new System.Numerics.Vector2(0.33f, 1f), new System.Numerics.Vector2(0.68f, 1f));
            var container = compositor.CreateContainerVisual();
            for (var index = 0; index < slices.Count; index++)
            {
                var slice = slices[index];
                var brush = factory.CreateBrush();
                brush.SetSourceParameter("backdrop", compositor.CreateBackdropBrush());
                var sprite = compositor.CreateSpriteVisual();
                sprite.Brush = brush;
                sprite.Offset = new System.Numerics.Vector3((float)(origin.X + slice.X), (float)(origin.Y + slice.Y), 0);
                sprite.Size = new System.Numerics.Vector2((float)slice.Width, (float)slice.Height);
                var clear = compositor.CreateScalarKeyFrameAnimation();
                clear.InsertKeyFrame(0f, (float)StatusEntrance.BlurRadius);
                clear.InsertKeyFrame(1f, 0f, ease);
                clear.Duration = TimeSpan.FromSeconds(StatusEntrance.GlyphSpan);
                clear.DelayTime = TimeSpan.FromSeconds(Math.Max(0, entrance.GlyphStart(index)));
                clear.DelayBehavior = Microsoft.UI.Composition.AnimationDelayBehavior.SetInitialValueBeforeDelay;
                brush.StartAnimation("Blur.BlurAmount", clear);
                container.Children.InsertAtTop(sprite);
            }

            ElementCompositionPreview.SetElementChildVisual(box, container);
            return container;
        }
        catch (Exception ex)
        {
            Log.Warn($"status.title-blur-failed {ex.GetType().Name} 0x{ex.HResult:X8}");
            return null;
        }
    }

    /// <summary>
    /// 标题里每个字（字形簇）露哪一块（在标题自己的坐标里）：各字的左边由 TextPointer.GetCharacterRect 给，同一行的按左边排；
    /// 一行的第一个字左边放到 0、最后一个字右边放到整个宽，纵向是这一行的顶到下一行的顶（最后一行到底）。量出来不像话的（不是有限数、
    /// 出了框、同一行里往回走）给 null，调用方退回整行入场。
    /// </summary>
    private static IReadOnlyList<Windows.Foundation.Rect>? GlyphSlices(TextBlock title)
    {
        var text = title.Text;
        var starts = new List<int>();
        var elements = System.Globalization.StringInfo.GetTextElementEnumerator(text);
        while (elements.MoveNext())
        {
            starts.Add(elements.ElementIndex);
        }

        if (starts.Count == 0)
        {
            return null;
        }

        // TextBlock 的内容外面可能还算着一个 Run 的头尾（各占一个位置）：多出来的对半当前导
        var content = title.ContentStart;
        var lead = Math.Max(0, (title.ContentEnd.Offset - content.Offset - text.Length) / 2);
        var (width, height) = (title.ActualWidth, title.ActualHeight);
        var points = new List<(double X, double Y)>(starts.Count);
        foreach (var index in starts)
        {
            if (content.GetPositionAtOffset(lead + index, Microsoft.UI.Xaml.Documents.LogicalDirection.Forward) is not { } position)
            {
                return null;
            }

            var rect = position.GetCharacterRect(Microsoft.UI.Xaml.Documents.LogicalDirection.Forward);
            if (!double.IsFinite(rect.X) || !double.IsFinite(rect.Y) || rect.X < -1 || rect.X > width + 1 || rect.Y < -1 || rect.Y > height)
            {
                return null;
            }

            points.Add((rect.X, rect.Y));
        }

        // 分行：顶边差不到 1 DIP 的算同一行
        var lineTops = new List<double>();
        var lines = new int[points.Count];
        for (var index = 0; index < points.Count; index++)
        {
            var line = lineTops.FindIndex(top => Math.Abs(top - points[index].Y) < 1);
            if (line < 0)
            {
                lineTops.Add(points[index].Y);
                line = lineTops.Count - 1;
            }

            lines[index] = line;
        }

        var slices = new List<Windows.Foundation.Rect>(points.Count);
        for (var index = 0; index < points.Count; index++)
        {
            var line = lines[index];
            var first = index == 0 || lines[index - 1] != line;
            var last = index == points.Count - 1 || lines[index + 1] != line;
            var left = first ? 0 : points[index].X;
            var right = last ? width : points[index + 1].X;
            var top = lineTops[line];
            var bottom = line + 1 < lineTops.Count ? lineTops[line + 1] : height;
            if (right < left || bottom <= top)
            {
                return null;
            }

            slices.Add(new Windows.Foundation.Rect(left, top, right - left, bottom - top));
        }

        return slices;
    }

    /// <summary>
    /// 告示那一列（标题字号 title、最宽 maxWidth DIP）。animated：表情播帧、小字的数字滚（进入后的整屏告示）；footer：那行小字
    /// （max(13, 标题 × 0.2)、离上面 标题 × 0.5；null = 不要：关了「显示时间」、全屏提醒自己排一行）；reminder：提醒到点进来的那一行
    /// 「提醒：交周报」（字号同说明、半粗、主文字色，比说明醒目一档）。
    /// </summary>
    public static Column BuildColumn(StatusPreset preset, double title, double maxWidth, bool animated, string? footer, string? reminder = null)
    {
        var root = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MaxWidth = maxWidth,
        };
        FrameworkElement? emoji = null;
        Grid? emojiBox = null;
        if (preset.Symbol.Length > 0)
        {
            var side = StatusScreenRules.EmojiSide(title);
            emoji = StatusEmoji.Create(preset.Symbol, side, animated);
            if (StatusEmojiCatalog.Dim.Contains(StatusEmoji.Canonical(preset.Symbol)))
            {
                // 颜色很深的剪影：垫一团柔和的亮光，不然黑底上看不见（mac StatusEmoji.dim）。光往四周探出去、不占地方：
                // 表情还是原来那么大，落下、甩的支点都不变
                var glow = new Ellipse
                {
                    Margin = new Thickness(-side * (StatusScreenRules.GlowDiameter - 1) / 2),
                    IsHitTestVisible = false,
                    Fill = new RadialGradientBrush
                    {
                        GradientStops =
                        {
                            new GradientStop { Color = ColorHelper.FromArgb((byte)Math.Round(255 * StatusScreenRules.GlowAlpha), 255, 255, 255), Offset = 0 },
                            new GradientStop
                            {
                                Color = ColorHelper.FromArgb(0, 255, 255, 255),
                                Offset = StatusScreenRules.GlowRadius / (StatusScreenRules.GlowDiameter / 2),
                            },
                        },
                    },
                };
                var stack = new Grid { Width = side, Height = side };
                stack.Children.Add(glow);
                stack.Children.Add(emoji);
                emoji = stack;
            }

            emojiBox = new Grid { Margin = new Thickness(0, 0, 0, title * 0.3), HorizontalAlignment = HorizontalAlignment.Center };
            emojiBox.Children.Add(emoji);
            root.Children.Add(emojiBox);
        }

        var titleText = new TextBlock
        {
            Text = preset.Title,
            FontSize = title,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(HudText),
            TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 2,
            TextAlignment = TextAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        // 放不下两行先缩（最多缩到一半）再截：逐字浮现按排好的字切片，字号要在这里定下来
        titleText.FontSize = FitTitle(titleText, maxWidth);
        // 标题放在一格里：逐字浮现时每个字的那一份叠在同一格（同样的可用宽，排法一模一样）
        var titleBox = new Grid { HorizontalAlignment = HorizontalAlignment.Stretch };
        titleBox.Children.Add(titleText);
        root.Children.Add(titleBox);

        TextBlock? reminderText = null;
        if (reminder is not null)
        {
            reminderText = new TextBlock
            {
                Text = reminder,
                FontSize = title * 0.36,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(HudText),
                TextWrapping = TextWrapping.Wrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxLines = 2,
                TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, title * 0.25, 0, 0),
            };
            root.Children.Add(reminderText);
        }

        TextBlock? detail = null;
        if (!string.IsNullOrEmpty(preset.Detail))
        {
            detail = new TextBlock
            {
                Text = preset.Detail,
                FontSize = title * 0.36,
                Foreground = new SolidColorBrush(StatusScreenPanel.HighContrast() ? HudText : HudSecondary),
                TextWrapping = TextWrapping.Wrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxLines = 3,
                TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, title * 0.25, 0, 0),
            };
            root.Children.Add(detail);
        }

        // 小字：做着动画的整屏里变了的数字滚过去（TickerText；已经多久往上滚，倒数往下滚），预览里直接换。
        // 说明和小字高对比度时提到主文字色（mac：增强对比度时 secondaryText → text）
        TickerText? footerText = null;
        if (footer is not null)
        {
            footerText = new TickerText(
                Math.Max(13, title * 0.2), new SolidColorBrush(StatusScreenPanel.HighContrast() ? HudText : HudSecondary), animated,
                preset.AutoEndMinutes > 0 ? -1 : 1)
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, title * 0.5, 0, 0),
                Text = footer,
            };
            root.Children.Add(footerText);
        }

        return new Column
        {
            Root = root, Title = titleText, TitleBox = titleBox, Emoji = emoji, EmojiBox = emojiBox, Reminder = reminderText, Detail = detail,
            Footer = footerText, Size = title,
        };
    }

    /// <summary>
    /// 标题的字号（mac lineLimit(2) + minimumScaleFactor(0.5)）：照原样两行放得下就不动；放不下往小里缩，最多到一半（Core FitFontSize），
    /// 还放不下照旧截成「…」。量法：同样的字、同样的字重，一行不折时多高、在 width 里折行时多高，折出来不超过两行就算放得下。
    /// 还没挂上窗口也量得出（TextBlock 自己排版）；量不出来（宽是 0、出错）不缩。
    /// </summary>
    private static double FitTitle(TextBlock title, double width)
    {
        var size = title.FontSize;
        if (width <= 0 || !double.IsFinite(width) || string.IsNullOrEmpty(title.Text))
        {
            return size;
        }

        try
        {
            var probe = new TextBlock { Text = title.Text, FontWeight = title.FontWeight, TextAlignment = title.TextAlignment };
            bool Fits(double candidate)
            {
                probe.FontSize = candidate;
                probe.TextWrapping = TextWrapping.NoWrap;
                probe.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
                var line = probe.DesiredSize.Height;
                probe.TextWrapping = TextWrapping.Wrap;
                probe.Measure(new Windows.Foundation.Size(width, double.PositiveInfinity));
                return line <= 0 || probe.DesiredSize.Height <= line * 2 + 1;
            }

            return StatusScreenRules.FitFontSize(size, StatusScreenRules.TitleMinimumScale, Fits);
        }
        catch (Exception ex)
        {
            Log.Warn($"status.title-fit-failed {ex.GetType().Name}");
            return size;
        }
    }

    /// <summary>不遮屏的胶囊里要单独动的几块（PLAN-v29 Z1）。</summary>
    internal sealed class ClearParts
    {
        /// <summary>窗口的内容：HUD 底色铺满整扇窗（设了退出密码、按住满了时里面换成密码框）。</summary>
        public required Grid Root { get; init; }

        /// <summary>表情 ｜ 标题 ｜ 那句，靠左排、按展开的样子排好：收着时窗口只有表情那么宽，后面的被窗边裁掉。</summary>
        public required StackPanel Body { get; init; }

        /// <summary>表情外面一圈 30 的进度环（品牌粉，没有底圈）：按住时 2 秒走满。</summary>
        public required HoldRing Ring { get; init; }

        /// <summary>标题和那句：展开时淡进来、收起时淡掉。</summary>
        public required StackPanel Words { get; init; }

        public required TextBlock Title { get; init; }

        public required StackPanel Hint { get; init; }
    }

    /// <summary>举手的符号（mac hand.raised.fill 14 号，不遮屏的胶囊没选表情时画它；主文字色）。</summary>
    private static FrameworkElement RaisedHandIcon() => new FontIcon
    {
        Glyph = Glyphs.RaisedHand,
        FontSize = 18,
        Foreground = new SolidColorBrush(HudText),
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        IsHitTestVisible = false,
    };

    /// <summary>
    /// 不遮屏的胶囊（mac clearCapsule）：表情 22（会动；没选表情的画白色举手，mac hand.raised.fill）+ 外面一圈 30 的进度环 ｜ 标题 13 半粗（占剩下的、放不下截掉）｜
    /// 「按住 [Esc] 退出」（次要色，高对比度时主文字色）。高 40，展开时左右各 12、收着各 5（只剩表情，40 × 40）。新建的是展开的。
    /// reminder：提醒到点进来的，标题那里写「提醒：交周报」。
    /// </summary>
    public static ClearParts ClearContent(StatusPreset preset, bool animated, string? reminder = null)
    {
        FrameworkElement emoji = preset.Symbol.Length > 0
            ? StatusEmoji.Create(preset.Symbol, 22, animated)
            : RaisedHandIcon();
        emoji.HorizontalAlignment = HorizontalAlignment.Center;
        emoji.VerticalAlignment = VerticalAlignment.Center;
        var ring = new HoldRing(30, track: null);
        var badge = new Grid { Width = 30, Height = 30, VerticalAlignment = VerticalAlignment.Center };
        badge.Children.Add(emoji);
        badge.Children.Add(ring);
        var title = new TextBlock
        {
            Text = reminder ?? preset.Title,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(HudText),
            TextWrapping = TextWrapping.NoWrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var minor = StatusScreenPanel.HighContrast() ? HudText : HudSecondary;
        var hint = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
        };
        hint.Children.Add(Label(T("按住"), minor));
        hint.Children.Add(KeyCap.Create("Esc"));
        hint.Children.Add(Label(L10n.Id("statusScreen.hintExit", "退出"), minor));
        var words = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        words.Children.Add(title);
        words.Children.Add(hint);
        var body = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Height = StatusScreenRules.HintHeight,
            Padding = new Thickness(StatusScreenRules.ClearInset, 0, StatusScreenRules.ClearInset, 0),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        body.Children.Add(badge);
        body.Children.Add(words);
        var root = new Grid { Background = new SolidColorBrush(HudFill), RequestedTheme = ElementTheme.Dark };
        root.Children.Add(body);
        return new ClearParts { Root = root, Body = body, Ring = ring, Words = words, Title = title, Hint = hint };
    }

    /// <summary>
    /// 展开的胶囊要多宽（DIP）：内容量出来的宽，最宽 420——标题放不下的那一截截成「…」（横着排的 StackPanel 不给里面限宽，先算出标题最多多宽）。
    /// </summary>
    public static double ClearWidth(ClearParts parts)
    {
        var anything = new Windows.Foundation.Size(double.PositiveInfinity, StatusScreenRules.HintHeight);
        parts.Hint.Measure(anything);
        parts.Title.MaxWidth = Math.Max(
            0, StatusScreenRules.ClearWidth - StatusScreenRules.ClearInset * 2 - 30 - 8 * 2 - Math.Ceiling(parts.Hint.DesiredSize.Width));
        parts.Body.Measure(anything);
        // +1 防四舍五入截字
        return StatusScreenRules.ClearWidthDip(true, parts.Body.DesiredSize.Width + 1);
    }

    /// <summary>
    /// 展开（表情 + 标题 + 那句）/ 收着（只剩表情）时里面怎么动（mac .animation(snap, value: expanded)）：字淡进来 / 淡掉，左边的内边距 12 ↔ 5
    /// （整条往左挪 7）。宽度是窗口自己的，由面板跟着同一根弹簧改（StatusScreenPanel.ExpandClear）。
    /// </summary>
    public static void ExpandClear(ClearParts parts, bool expanded, bool animated)
    {
        var curve = animated ? MotionCurve.Snap : MotionCurve.Instant;
        Motion.FadeAlong(parts.Words, expanded ? 1f : 0f, curve);
        Motion.SlideTo(parts.Body, expanded ? 0 : StatusScreenRules.ClearTuckedInset - StatusScreenRules.ClearInset, 0, curve);
    }

    /// <summary>透出样式垫在那一列下面的 HUD 底板内边距：横 标题 × 0.7、纵 × 0.55（不垫的话说明和后面窗口里的字叠在一起）。</summary>
    public static Thickness PlatePadding(double title) => new(title * 0.7, title * 0.55, title * 0.7, title * 0.55);

    /// <summary>退出提示胶囊里的东西：进度环（20、线宽 2.5、强调色）+「按住」+ Esc 键帽 +「退出」，13 medium。</summary>
    public static (StackPanel Content, HoldRing Ring) HintContent()
    {
        // 轨道 = HUD 的分隔线色（mac HUD.separator：white 0.14，高对比度 0.35）；环和「按住」之间多空 2（mac padding.trailing 2）
        var ring = new HoldRing(20, ColorHelper.FromArgb(StatusScreenPanel.HighContrast() ? (byte)89 : (byte)36, 255, 255, 255))
        {
            Margin = new Thickness(0, 0, 2, 0),
        };
        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        content.Children.Add(ring);
        content.Children.Add(Label(T("按住")));
        content.Children.Add(KeyCap.Create("Esc"));
        content.Children.Add(Label(L10n.Id("statusScreen.hintExit", "退出")));
        AutomationProperties.SetName(content, T("按住 Esc 两秒退出"));
        return (content, ring);
    }

    /// <summary>密码框里的东西：「输入密码」+ 一排圆点（9、间隔 6、描边 1.5，打了的实心白、没打的空心灰）。</summary>
    public static (StackPanel Content, TextBlock Label, StackPanel Dots) PasscodeContent(int length)
    {
        var dots = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        for (var index = 0; index < length; index++)
        {
            dots.Children.Add(new Ellipse { Width = 9, Height = 9, StrokeThickness = 1.5 });
        }

        var label = Label(T("输入密码"));
        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        content.Children.Add(label);
        content.Children.Add(dots);
        return (content, label, dots);
    }

    /// <summary>密码框按现在输到哪画圆点和那句提示（打字当场显示、不做动画）。</summary>
    public static void ShowTyped(StackPanel dots, TextBlock label, Passcode passcode)
    {
        for (var index = 0; index < dots.Children.Count; index++)
        {
            var dot = (Ellipse)dots.Children[index];
            var filled = index < passcode.Typed;
            dot.Fill = filled ? new SolidColorBrush(HudText) : null;
            dot.Stroke = new SolidColorBrush(filled ? HudText : HudSecondary);
        }

        label.Text = passcode.Missed ? T("密码不对") : T("输入密码");
    }

    /// <summary>
    /// 退出提示胶囊的宽（DIP）：148 是按中文「按住 Esc 退出」（四个字）定的，别的语言的两段字比中文宽多少就宽多少（mac StatusScreen.hintSize；
    /// 英文 Hold Esc to exit 放不下）。
    /// </summary>
    public static double HintWidth()
        => StatusScreenRules.HintWidth + Math.Max(0, Math.Ceiling(
            TextWidth(T("按住")) + TextWidth(L10n.Id("statusScreen.hintExit", "退出")) - 4 * 13));

    /// <summary>密码框的宽（DIP）：字（两句里宽的那句；中文都是四个字，留 56）、圆点、左右各 16。</summary>
    public static double PasscodeWidth(int length)
        => 16 + Math.Max(56, Math.Ceiling(Math.Max(TextWidth(T("输入密码")), TextWidth(T("密码不对")))))
            + 10 + length * 9 + Math.Max(0, length - 1) * 6 + 16;

    private static double TextWidth(string text)
    {
        var label = Label(text);
        label.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        return label.DesiredSize.Width;
    }

    /// <summary>胶囊的外壳（熄屏 / 告示整屏窗口里用；透出样式里胶囊是一扇单独的小窗，外壳由 DWM 画）。</summary>
    public static Border Capsule(UIElement content, double width) => new()
    {
        Width = width,
        Height = StatusScreenRules.HintHeight,
        CornerRadius = new CornerRadius(StatusScreenRules.HintHeight / 2),
        Background = new SolidColorBrush(HudFill),
        BorderBrush = new SolidColorBrush(ColorHelper.FromArgb(38, 255, 255, 255)),
        BorderThickness = new Thickness(1),
        Child = content,
    };

    /// <summary>
    /// 缩小的预览（设置里改一个状态、选状态的面板的卡片；照 mac StatusPreview，PLAN-v38 块 7 样式对齐）：一块 1200 × 750 的假屏幕按真画面排、
    /// 整体缩到 width × height。熄屏是纯黑（靠标题认）；透出、不遮屏底下垫一张示意的浅色桌面（上浅蓝下浅紫的渐变 + 两扇有几行「字」的白窗口，
    /// 画的、不截真屏幕），透出再整屏压暗、中间垫底板；不遮屏是顶边往下 8 一枚展开的胶囊（Windows 顶上没有菜单栏：不画 mac 那条示意的菜单栏）。
    /// 小字摆成 14:02 开始、过了 1 分 23 秒（同 mac）；关了「显示时间」的没有小字。外面 8 圆角 + 一圈发丝线。
    /// animated：表情播动画（设置里的详情页，REVIEW G9）；选状态的面板里静止。
    /// </summary>
    public static FrameworkElement Preview(StatusPreset preset, double width, double height, bool animated = false)
    {
        // 自带的状态没改过的按界面语言显示（选状态的面板、设置里的预览）
        preset = StatusPresets.Displayed(preset);
        const double screenWidth = 1200;
        const double screenHeight = 750;
        var screen = new Grid { Width = screenWidth, Height = screenHeight, Background = new SolidColorBrush(Colors.Black) };
        if (preset.Style is StatusPresets.Dim or StatusPresets.Clear)
        {
            screen.Background = new LinearGradientBrush
            {
                StartPoint = new Windows.Foundation.Point(0.5, 0),
                EndPoint = new Windows.Foundation.Point(0.5, 1),
                GradientStops =
                {
                    new GradientStop { Color = ColorHelper.FromArgb(255, 158, 189, 235), Offset = 0 },
                    new GradientStop { Color = ColorHelper.FromArgb(255, 214, 204, 240), Offset = 1 },
                },
            };
            screen.Children.Add(DesktopWindow(80, 85, 640, 440, 9));
            screen.Children.Add(DesktopWindow(600, 345, 520, 340, 6));
            if (preset.Style == StatusPresets.Dim)
            {
                screen.Children.Add(new Border { Background = new SolidColorBrush(ColorHelper.FromArgb(ScrimAlpha(false), 0, 0, 0)) });
            }
        }

        if (preset.Style == StatusPresets.Clear)
        {
            // 不遮屏：顶边正中往下 8 一枚展开的胶囊（看得出上面写什么，同 mac 预览）
            var capsule = ClearContent(preset, animated);
            capsule.Root.Width = ClearWidth(capsule);
            capsule.Root.HorizontalAlignment = HorizontalAlignment.Center;
            capsule.Root.VerticalAlignment = VerticalAlignment.Top;
            capsule.Root.CornerRadius = new CornerRadius(8);
            capsule.Root.Margin = new Thickness(0, StatusScreenRules.ClearGap, 0, 0);
            screen.Children.Add(capsule.Root);
        }
        else if (preset.Style != StatusPresets.Blackout)
        {
            var title = StatusScreenRules.TitleSize(screenHeight);
            var dim = preset.Style == StatusPresets.Dim;
            // 告示那一列左右各留屏宽 10%；透出的底板（连内边距）不超过屏宽 80%（mac sign 的 padding 套在底板外面）
            var column = BuildColumn(
                preset, title, screenWidth * 0.8 - (dim ? title * 1.4 : 0), animated: animated,
                StatusPresets.ShowsClock(preset)
                    ? StatusScreenRules.Footer(StatusScreenRules.StartedText(DateTime.Today.AddHours(14).AddMinutes(2)), 83, preset.AutoEndMinutes)
                    : null);
            if (dim)
            {
                screen.Children.Add(new Border
                {
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    // mac Radius.panel 16（真的底板是一扇窗，圆角由 DWM 画、8）
                    CornerRadius = new CornerRadius(16),
                    Padding = PlatePadding(title),
                    Background = new SolidColorBrush(HudFill),
                    Child = column.Root,
                });
            }
            else
            {
                screen.Children.Add(column.Root);
            }
        }

        var view = new Viewbox { Width = width, Height = height, Stretch = Stretch.Uniform, Child = screen };
        AutomationProperties.SetName(view, T("预览：{0}，{1}", StatusPresets.StyleTitle(preset.Style), preset.Title));
        var frame = new Grid { Width = width, Height = height };
        frame.Children.Add(new Border { CornerRadius = new CornerRadius(StatusScreenRules.CardRadius), Child = view });
        // 发丝线压在画面上面（mac hairlineBorder）：熄屏的纯黑卡片在深色面板上也有边
        frame.Children.Add(new Border
        {
            CornerRadius = new CornerRadius(StatusScreenRules.CardRadius),
            BorderThickness = new Thickness(1),
            BorderBrush = Theme.Brush("Kitty.Hairline", ColorHelper.FromArgb(20, 0, 0, 0)),
            IsHitTestVisible = false,
        });
        return frame;
    }

    /// <summary>示意桌面上的一扇窗（mac StatusPreview.window）：白底 14 圆角，内边距 32，几行 12 高的胶囊当「字」（第一行深、短）。</summary>
    private static Border DesktopWindow(double x, double y, double width, double height, int lines)
    {
        var stack = new StackPanel { Spacing = 16, Margin = new Thickness(32) };
        for (var line = 0; line < lines; line++)
        {
            stack.Children.Add(new Border
            {
                Width = line == 0 ? 180 : line % 3 == 0 ? 260 : 400,
                Height = 12,
                CornerRadius = new CornerRadius(6),
                HorizontalAlignment = HorizontalAlignment.Left,
                Background = new SolidColorBrush(ColorHelper.FromArgb(line == 0 ? (byte)153 : (byte)77, 0, 0, 0)),
            });
        }

        return new Border
        {
            Width = width,
            Height = height,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(x, y, 0, 0),
            CornerRadius = new CornerRadius(14),
            Background = new SolidColorBrush(Colors.White),
            Child = stack,
        };
    }

    private static TextBlock Label(string text, Color? color = null) => new()
    {
        Text = text,
        FontSize = 13,
        FontWeight = FontWeights.Medium,
        Foreground = new SolidColorBrush(color ?? HudText),
        VerticalAlignment = VerticalAlignment.Center,
    };
}
