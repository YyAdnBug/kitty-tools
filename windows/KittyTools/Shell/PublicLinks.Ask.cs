// 别的程序带按钮问你一句、把你点了哪个交回去（PLAN-v67，mac issue #113 第二步：Shell/PublicLinks+Ask.swift）：问不问、排队、上岛、交回。
// 和 notify / activity 不同，不走公开网址：发网址的发完就走，没有地方交回。那个程序运行 kitty-ask.exe 等着，问题经命名管道交过来
// （PublicLinks.AskPipe.cs：两头核对 exe），结果只回给问的那条连接。
// **不管出什么事，都不能变成「点了第一个按钮」**：没点、到点、关掉、撤权、岛忙、锁屏、那头没了，回的都是「没有选择」。
// - 来源：起小工具的那个程序（AskPipe.SenderAbove），名单同 notify。带按钮另外允许一次（ExternalSource.Asks）：以前答应的是「显示提示」。
// - 全屏程序正占着、锁屏时不问，当场回没有选择（全屏的记进最近的提示）。
// - 一次一张，连正显示的最多 QuestionLimit 个；岛忙着（HoldsOutside）、有提醒挂着时排着，剩的时间不够看就不出了。
// - 挂着（NoticeHost.PinQuestion，同提醒）：别的提示来了先让，收起后换回来；提醒来了整个让出去，处理完再挂上。
// - 点下去的那一刻再核一遍：没过期、还允许着、那头还连着；交一次就作废（从 Questions 里拿掉）。
// - 总开关关了、来源关掉 / 移除 / 「不再接收」、来源的程序退出、小工具没了：当场收。
// 问的是什么只画在岛上、记进最近的提示（重开就没了），不写日志。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;

namespace KittyTools;

internal static partial class PublicLinks
{
    /// <summary>一问：从收到到交回去。Deadline 是 Unix 毫秒。</summary>
    private sealed record Question(NotifyAsk Ask, LinkSender Sender, long Deadline, AskPeer Peer);

    /// <summary>连正显示的，最多几问。</summary>
    private const int QuestionLimit = 3;

    /// <summary>剩不到这么久（毫秒）就不拿出来了（超时本来就短的按一半算）。</summary>
    private const long LeastTime = 5_000;

    /// <summary>正显示和排着的，最前面那个是正显示的。只在 UI 线程动。</summary>
    private static readonly List<Question> Questions = new();
    private static readonly NotifyLink.Throttle AskThrottle = new();
    private static DispatcherQueueTimer? _tending;

    /// <summary>它正带按钮问着你。</summary>
    private static bool IsAskingFor(string source) => NoticeHost.PinOwner == NoticePinOwner.Question && Questions is [var first, ..] && first.Sender.Key == source;

    /// <summary>收到一问（UI 线程）；当场回掉的（没允许、排满了……）不留。</summary>
    private static void Receive(NotifyAsk ask, LinkSender sender, AskPeer peer)
    {
        var source = SourceOf(sender.Key);
        var quiet = IsQuiet;
        NotifyAsk.Refusal? refusal =
            !SettingsService.Current.ExternalNotices ? NotifyAsk.Refusal.Unavailable
            : sender.Browser || source?.Allowed == false || source?.Asks == false ? NotifyAsk.Refusal.Blocked
            : quiet || !IsAwake || !NoticeHost.FitsQuestion(ask.Title, ask.Body) ? NotifyAsk.Refusal.Unavailable
            // 每次的字都给成不一样的：同一句话连着问两遍是正常的（连着批准两条一样的命令），不能当成重复的丢掉
            : Questions.Count >= QuestionLimit || AskThrottle.Admit(sender.Key, Guid.NewGuid().ToString(), Now) != NotifyLink.Throttle.Verdict.Show
                ? NotifyAsk.Refusal.Busy
                : null;
        Note(sender);
        Touch(sender);
        var question = new Question(ask, sender, Now + ask.Timeout * 1000L, peer);
        if (refusal is { } no)
        {
            peer.Reply(NotifyAsk.Line(no));
            if (quiet && no == NotifyAsk.Refusal.Unavailable)
            {
                Remember(question, null);
            }

            Log.Info($"links.ask-refused {sender.LogName} why={NotifyAsk.Line(no)}");
            return;
        }

        Questions.Add(question);
        Watch(sender);
        Log.Info($"links.question {sender.LogName} buttons={ask.Buttons.Count} waiting={Questions.Count}");
        Tend();
        if (_tending is null)
        {
            _tending = DispatcherQueue.GetForCurrentThread().CreateTimer();
            _tending.Interval = TimeSpan.FromMilliseconds(500);
            _tending.IsRepeating = true;
            _tending.Tick += (timer, _) =>
            {
                Tend();
                if (Questions.Count == 0)
                {
                    timer.Stop();
                }
            };
        }

        _tending.Start();
    }

    /// <summary>有人看得见屏幕：没锁、没切到别的用户、显示器没熄。不然不问，挂着的那一问当场算没有选择（mac ScreenWake）。</summary>
    private static bool IsAwake => ScreenWake.IsAwake;

    /// <summary>等着的那一头断开了：没有人要结果了。</summary>
    private static void Abandon(AskPeer peer)
    {
        var index = Questions.FindIndex(question => ReferenceEquals(question.Peer, peer));
        if (index < 0)
        {
            return;
        }

        var question = Questions[index];
        Questions.RemoveAt(index);
        if (index == 0)
        {
            NoticeHost.UnpinQuestion();
        }

        Log.Info($"links.question-abandoned {question.Sender.LogName}");
    }

    /// <summary>看一遍：该作废的回掉，岛空着就把最前面那一问拿出来。收到、设置变了时当场看，有问着的时候每半秒看一次。</summary>
    private static void Tend()
    {
        foreach (var question in Questions.ToList())
        {
            if (RefusalOf(question) is { } refusal)
            {
                Finish(question, refusal, null);
            }
        }

        if (Questions is not [var first, ..] || NoticeHost.PinOwner == NoticePinOwner.Question)
        {
            return;
        }

        if (SourceOf(first.Sender.Key)?.Asks == true)
        {
            if (!NoticeHost.HoldsOutside && NoticeHost.PinOwner == NoticePinOwner.None)
            {
                ShowQuestion(first);
            }
        }
        else
        {
            AskForButtons(first);
        }
    }

    /// <summary>设置变了（Apply 里叫）：开关跟上管道，撤掉的当场收。</summary>
    private static void AsksChanged()
    {
        AskPipe.Apply(SettingsService.Current.ExternalNotices);
        if (Questions.Count > 0)
        {
            Tend();
        }
    }

    /// <summary>这一问现在还算不算数；null = 算。clicked：正要交出去的那一刻（岛上已经收了）。</summary>
    private static NotifyAsk.Refusal? RefusalOf(Question question, bool clicked = false)
    {
        var source = SourceOf(question.Sender.Key);
        var shown = clicked || (ReferenceEquals(Questions.FirstOrDefault(), question) && NoticeHost.PinOwner == NoticePinOwner.Question);
        // 已经拿出来的必须还明明白白允许着：设置里移除了也算撤掉
        if (!SettingsService.Current.ExternalNotices || source?.Allowed == false || source?.Asks == false || (shown && source?.Asks != true))
        {
            return NotifyAsk.Refusal.Blocked;
        }

        var left = question.Deadline - Now;
        if (left <= 0)
        {
            return NotifyAsk.Refusal.Timeout;
        }

        if (!IsAwake)
        {
            return NotifyAsk.Refusal.Unavailable;
        }

        if (shown)
        {
            return null;
        }

        return IsQuiet ? NotifyAsk.Refusal.Unavailable
            : left < Math.Min(LeastTime, question.Ask.Timeout * 500L) ? NotifyAsk.Refusal.Timeout
            : null;
    }

    /// <summary>交回去、收掉。先从名单里拿掉：再点一次、再到一次点都找不到它了。</summary>
    private static void Finish(Question question, NotifyAsk.Refusal? refusal, int? button)
    {
        var index = Questions.IndexOf(question);
        if (index < 0)
        {
            return;
        }

        Questions.RemoveAt(index);
        // 说不清是哪个按钮的一律当没有选择
        var chosen = refusal is null && button is { } at && at >= 0 && at < question.Ask.Buttons.Count ? button : null;
        var sent = question.Peer.Reply(chosen is { } picked ? NotifyAsk.Line(picked) : NotifyAsk.Line(refusal ?? NotifyAsk.Refusal.Unavailable));
        if (index == 0)
        {
            NoticeHost.UnpinQuestion();
        }

        // 没交到那一头：对它来说就是没有选择
        Remember(question, sent ? chosen : null);
        Log.Info($"links.question-done {question.Sender.LogName} result={(!sent ? "unsent" : chosen is null ? NotifyAsk.Line(refusal ?? NotifyAsk.Refusal.Unavailable) : "clicked")}");
    }

    /// <summary>这些来源问着的都没有选择。</summary>
    private static void Withdraw(Func<LinkSender, bool> matches, NotifyAsk.Refusal refusal = NotifyAsk.Refusal.Blocked)
    {
        foreach (var question in Questions.Where(question => matches(question.Sender)).ToList())
        {
            Finish(question, refusal, null);
        }
    }

    private static void Choose(Question question, int button)
    {
        if (!Questions.Contains(question))
        {
            return;
        }

        if (!question.Peer.IsAlive)
        {
            Abandon(question.Peer);
            return;
        }

        var refusal = RefusalOf(question, clicked: true);
        Finish(question, refusal, refusal is null ? button : null);
    }

    // MARK: 岛上

    private static void ShowQuestion(Question question)
    {
        var name = question.Sender.Name;
        NoticeHost.PinQuestion(new NoticeQuestion(
            name is null ? T("命令行程序在问你") : T("「{0}」在问你", name),
            question.Ask.Title, question.Ask.Body,
            name is null ? T("Kitty 只把你点的告诉这个命令行程序") : T("Kitty 只把你点的告诉「{0}」", name),
            question.Ask.Buttons, new NoticeSource(name, question.Sender.Path),
            button => Choose(question, button),
            () => Finish(question, NotifyAsk.Refusal.Closed, null),
            () => SetAllowed(question.Sender.Key, allowed: false)));
    }

    /// <summary>第一次带按钮：单独问一次。没点、关掉了 = 这个来源排着的都没有选择，下次再问。</summary>
    private static void AskForButtons(Question question)
    {
        var sender = question.Sender;
        if (_prompt is { } open)
        {
            // 正问着（也可能是别的来源、或者问的是「想显示提示」），或者还排着没出来
            if (open.Shown ? NoticeHost.IsAsking(open) : Now - open.At < PublicLinkRules.HoldMilliseconds)
            {
                return;
            }

            // 问过了、没答就没了。被别的提示换走的（岛上是别的东西）再问一次
            if (open.ForButtons && open.Sender.Key == sender.Key && !NoticeHost.IsBusy)
            {
                var expired = Now - open.At >= (open.Seconds - 1) * 1000;
                _prompt = null;
                Withdraw(one => one.Key == sender.Key, expired ? NotifyAsk.Refusal.Timeout : NotifyAsk.Refusal.Closed);
                return;
            }
        }

        if (NoticeHost.HoldsOutside || NoticeHost.PinOwner != NoticePinOwner.None)
        {
            return;
        }

        var seconds = Math.Min((question.Deadline - Now) / 1000.0, PublicLinkRules.AskSeconds);
        var prompt = _prompt = new Prompt { Sender = sender, At = Now, Seconds = seconds, Shown = true, ForButtons = true };
        ShowPrompt(prompt, sender.Name is { } name ? T("「{0}」想用按钮问你", name) : T("命令行程序想用按钮问你"), allowed => Answer(sender, allowed, buttons: true));
        Log.Info($"links.ask-buttons {sender.LogName}");
    }

    /// <summary>记进最近的提示：它问的那句，和你点了哪个（null = 没有选择）。</summary>
    private static void Remember(Question question, int? button)
        => NoticeHost.Remember(question.Ask.Title, button is { } index ? T("点了「{0}」", question.Ask.Buttons[index]) : T("没有选择"),
            NoticeTone.Normal, Array.Empty<NoticeAction>(), new NoticeSource(question.Sender.Name, question.Sender.Path));
}
