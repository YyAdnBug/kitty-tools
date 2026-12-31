// 岛上「别的程序在问你」的那张卡（PLAN-v67，mac Shell/IslandQuestion.swift + IslandView.questionCard）：第一行是 Kitty 写的「「X」在问你」和 ×，
// 那个程序的字从第二行起、整段露着不截断；按钮单独一行，全是灰的（Kitty 不替你推荐哪个），第一个在最右，一行放不下就一个一行；最下面写清点了会怎样 +
// 「不再接收」。和 Kitty 自己的问法（图标是 Kitty 的、标题后面跟着白底的「允许」）一眼分得开。
// - 一出来就是整张（大面），指针移上去不变；头 1 秒按钮是淡的、点了和按键都不算（那一下多半是冲着原来在那儿的东西去的）；点岛本身不算选。
// - 挂着直到处理（同提醒）：别的提示来了先让，收起后换回来（换回来也重新等那 1 秒）；键盘接过来时一个都不预选。
// 问不问、排队、交回去在 PublicLinks.Ask.cs。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

/// <summary>挂在岛上的一问。Heading、Footer 是 Kitty 写的；Title、Body、Buttons 是那个程序的字（已经查过 NotifyAsk.Problem）。</summary>
internal sealed record NoticeQuestion(
    string Heading, string Title, string? Body, string Footer, IReadOnlyList<string> Buttons, NoticeSource Source,
    Action<int> Choose, Action Close, Action Mute);

/// <summary>现在挂着的是谁的（一次只挂一条，提醒来了把提问顶掉）。</summary>
internal enum NoticePinOwner
{
    None,
    Reminder,
    Question,
}

internal sealed unsafe partial class NoticeHost
{
    /// <summary>刚出来（或者被别的提示盖过又回来）多久之内按钮点了不算。</summary>
    private const long QuestionGuardMs = 1000;

    /// <summary>那张卡最窄、最高多少（DIP，连左右各 18）；舞台给它留够（StageHeight）。</summary>
    private const double QuestionMinWidth = 336;
    private const double QuestionRoom = 500;

    /// <summary>标题和说明一共最高多少：再高会把按钮挤出舞台（mac fitsCard）。</summary>
    private const double QuestionTextRoom = 330;

    /// <summary>挂着的那一问；正露着的那一问（被别的提示盖着时是 null）。</summary>
    private NoticeQuestion? _pinnedQuestion;
    private NoticeQuestion? _question;
    private readonly List<Button> _questionButtons = new();

    public static NoticePinOwner PinOwner => _current is not { } host ? NoticePinOwner.None
        : host._pin is not null ? NoticePinOwner.Reminder
        : host._pinnedQuestion is not null ? NoticePinOwner.Question
        : NoticePinOwner.None;

    /// <summary>挂上一问（PublicLinks 在岛空着、没有别的挂着时调）。只在 UI 线程调。</summary>
    public static void PinQuestion(NoticeQuestion question)
    {
        _current ??= new NoticeHost();
        _current._pinnedQuestion = question;
        _current.ShowPin();
    }

    /// <summary>不再挂着：正露着就收。只动提问的那一条，提醒的不管。</summary>
    public static void UnpinQuestion()
    {
        if (_current is not { _pinnedQuestion: not null } host)
        {
            return;
        }

        host._pinnedQuestion = null;
        if (host._question is not null && host._visible)
        {
            // 它自己的按钮叫收的：Run 看编号变了就不再收第二次，不然退场动画会被截断
            host._generation++;
            host.Hide();
        }
    }

    /// <summary>标题和说明在卡片里放不放得下：字数有上限，可有的字符一个就占几十个字的地方、满篇表情也更高，会把按钮挤出舞台。</summary>
    public static bool FitsQuestion(string title, string? body)
        => QuestionText(title, semibold: true) + (body is null ? 0 : QuestionText(body, semibold: false) + 3) <= QuestionTextRoom;

    private static double QuestionText(string text, bool semibold)
    {
        var block = QuestionBlock(text, semibold);
        block.Measure(new Windows.Foundation.Size(MaxCardWidth - 36 - 32, double.PositiveInfinity));
        return block.DesiredSize.Height;
    }

    private static TextBlock QuestionBlock(string text, bool semibold) => new()
    {
        Text = text,
        FontSize = Theme.FontSize("Kitty.FontSize.Body"),
        FontWeight = semibold ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal,
        TextWrapping = TextWrapping.Wrap,
        Foreground = new SolidColorBrush(semibold ? IslandTitle : Windows.UI.Color.FromArgb(178, 255, 255, 255)),
    };

    /// <summary>把挂着的那一问换上来（要不要先等等由 ShowPinned 看）。</summary>
    private void ShowQuestion()
    {
        if (_pinnedQuestion is not { } question)
        {
            return;
        }

        UnhideFromFullScreen();
        EndGlance();
        ReleaseKeyboard();
        ArmTuck(false);
        FollowHome();
        // 露在主显示器的刘海上、鼠标在别的屏：出在鼠标那块，从头出场
        var shown = Resume() || ((_visible || _wings) && !(_wings && _onScreen && Displays.AtCursor() != Displays.AtWindow(_hwnd)));
        if (!shown)
        {
            _onScreen = false;
        }

        _wings = _peeking = _progress = _buttonsOut = _outside = _hovered = false;
        _cardId = null;
        _generation++;
        Left();
        _askToken = null;
        Breathe(false);
        _source = _origin = null;
        _filledCard = null;
        _shown = null;
        _mute = question.Mute;
        _question = question;
        _showingPin = _visible = _expanded = true;
        _hideTimer.Stop();
        _tick.Stop();
        WatchOutside(false);
        _actions = question.Buttons.Select((text, index) => new NoticeAction(text, () => question.Choose(index))).ToArray();
        _contentChangedAt = Environment.TickCount64;
        SetContent(BuildQuestion(question), _noticePadding);
        AutomationProperties.SetName(_root, question.Heading);
        Place(expanded: true, atCursor: !shown);
        RefreshCapture();
        if (!shown)
        {
            Reveal();
        }

        _follow.Start();
        Announce(question.Heading, question.Body is { } body ? question.Title + "\n" + body : question.Title);
        Log.Info($"notice.question buttons={question.Buttons.Count}");
    }

    private StackPanel BuildQuestion(NoticeQuestion question)
    {
        var label = Theme.FontSize("Kitty.FontSize.Label");
        // 第一行：来源的图标 + Kitty 写的那句 + ×
        var icon = new Border { Width = 22, Height = 22, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
        PaintSource(icon, question.Source);
        var heading = new TextBlock
        {
            Text = FitMiddle(question.Heading, MaxCardWidth - 36 - 32 - 40, label, semibold: true),
            FontSize = label,
            FontWeight = Microsoft.UI.Text.FontWeights.Medium,
            Foreground = new SolidColorBrush(IslandDetail),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 0),
        };
        AutomationProperties.SetName(heading, question.Heading);
        var close = MakeCloseButton();
        close.Visibility = Visibility.Visible;
        close.Click += (_, _) => CloseClicked();
        var first = new Grid { Height = RowHeight };
        first.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        first.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        first.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(heading, 1);
        Grid.SetColumn(close, 2);
        first.Children.Add(icon);
        first.Children.Add(heading);
        first.Children.Add(close);

        // 那个程序的字：整段露着，和标题左对齐（图标 22 + 10）
        var words = new StackPanel { Spacing = 3, Margin = new Thickness(32, 0, 0, 12) };
        words.Children.Add(QuestionBlock(question.Title, semibold: true));
        if (question.Body is { } body)
        {
            words.Children.Add(QuestionBlock(body, semibold: false));
        }

        // 按钮：一行时第一个在最右、一列时第一个在最上；键盘的 ← → 按一行的样子走
        _questionButtons.Clear();
        foreach (var action in _actions)
        {
            var button = MakeButton(action, primary: false);
            button.HorizontalAlignment = HorizontalAlignment.Right;
            _questionButtons.Add(button);
        }

        var oneRow = question.Buttons.Sum(text => TextWidth(text, label, semibold: true) + 20) + (question.Buttons.Count - 1) * 8 <= MaxCardWidth - 36;
        var buttons = new StackPanel
        {
            Orientation = oneRow ? Orientation.Horizontal : Orientation.Vertical,
            Spacing = oneRow ? 8 : 6,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 0, 0, 12),
        };
        foreach (var button in oneRow ? Enumerable.Reverse(_questionButtons) : _questionButtons)
        {
            buttons.Children.Add(button);
        }

        // 头 1 秒是淡的，之后 0.12 秒亮起来
        Motion.IslandDim(buttons, 0.4f, 0.001);
        var generation = _generation;
        var ready = _window.DispatcherQueue.CreateTimer();
        ready.IsRepeating = false;
        ready.Interval = TimeSpan.FromMilliseconds(QuestionGuardMs);
        ready.Tick += (_, _) =>
        {
            if (generation == _generation)
            {
                Motion.Fade(buttons, 1f, MotionCurves.FadeInSeconds);
            }
        };
        ready.Start();

        var rule = new Border { Height = 1, Background = new SolidColorBrush(Windows.UI.Color.FromArgb(36, 255, 255, 255)) };
        var footer = new Grid();
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        footer.Children.Add(new TextBlock
        {
            Text = FitMiddle(question.Footer, MaxCardWidth - 36 - 12 - TextWidth(T("不再接收"), OriginFontSize, semibold: true), OriginFontSize, semibold: false),
            FontSize = OriginFontSize,
            Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(115, 255, 255, 255)),
            VerticalAlignment = VerticalAlignment.Center,
        });
        var mute = NoticeFace.MakeMuteButton(() => Run(new NoticeAction(T("不再接收"), question.Mute)));
        Grid.SetColumn(mute, 1);
        footer.Children.Add(mute);

        var panel = new StackPanel();
        panel.Children.Add(first);
        panel.Children.Add(words);
        panel.Children.Add(buttons);
        panel.Children.Add(new StackPanel { Spacing = 10, Margin = new Thickness(0, 0, 0, 12), Children = { rule, footer } });
        return panel;
    }

    /// <summary>量那张卡：宽取最长的一行（336–460），在这个宽里折行。</summary>
    private (double Width, double Height) MeasureQuestion()
    {
        _content.UpdateLayout();
        _content.Measure(new Windows.Foundation.Size(MaxCardWidth, double.PositiveInfinity));
        var width = Math.Clamp(Math.Ceiling(_content.DesiredSize.Width), QuestionMinWidth, MaxCardWidth);
        _content.Measure(new Windows.Foundation.Size(width, double.PositiveInfinity));
        return (width, Math.Clamp(_content.DesiredSize.Height, RowHeight + Inset, QuestionRoom + Inset));
    }
}
