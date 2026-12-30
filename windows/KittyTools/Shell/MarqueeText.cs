// 一行字放不下时慢慢滚（mac IslandMarquee；只有播放卡片上的歌名、艺人用）：停 1.5 秒 → 匀速滚到尾（每秒 30）→ 停 1.5 秒 → 滚回开头，往返。
// 放得下、系统关了动画效果时就是普通的一行（截断加省略号）。整段是合成器里的一条循环动画，本进程不逐帧算；卡片收走（离开可视树）就停。
// 底下那行截断的一直在（占地方、给读屏念整句），滚的时候藏起来；上面那行不截断、放在 Canvas 里量得出整句多宽，读屏不念它。
using System.Numerics;
using KittyTools.Core;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal sealed partial class MarqueeText : Grid
{
    private readonly TextBlock _still;
    private readonly TextBlock _moving;
    private readonly RectangleGeometry _clip = new();

    /// <summary>正在滚的这一段多出来多少（0 = 没在滚）。</summary>
    private double _overflow;

    /// <summary>这一段是什么时候开始滚的（Freeze 算眼下滚到哪了）。</summary>
    private long _startedAt;
    private bool _frozen;

    public MarqueeText(double fontSize, Windows.UI.Text.FontWeight weight, Brush ink)
    {
        _still = new TextBlock
        {
            FontSize = fontSize, FontWeight = weight, Foreground = ink, MaxLines = 1, TextTrimming = TextTrimming.CharacterEllipsis,
        };
        _moving = new TextBlock { FontSize = fontSize, FontWeight = weight, Foreground = ink, MaxLines = 1, Opacity = 0 };
        AutomationProperties.SetAccessibilityView(_moving, AccessibilityView.Raw);
        var free = new Canvas();
        free.Children.Add(_moving);
        Children.Add(_still);
        Children.Add(free);
        Clip = _clip;
        ElementCompositionPreview.SetIsTranslationEnabled(_moving, true);
        SizeChanged += (_, args) =>
        {
            _clip.Rect = new Windows.Foundation.Rect(0, 0, args.NewSize.Width, args.NewSize.Height);
            Run(again: false);
        };
        _moving.SizeChanged += (_, _) => Run(again: false);
        Loaded += (_, _) => Run(again: false);
        Unloaded += (_, _) =>
        {
            if (!IsLoaded)
            {
                Stop();
            }
        };
    }

    public string Text
    {
        get => _still.Text;
        set
        {
            if (_still.Text == value)
            {
                return;
            }

            // 字换了从头来：不然新歌名有一帧画在上一首滚到尾的位置
            Stop();
            _still.Text = _moving.Text = value;
            Run(again: true);
        }
    }

    /// <summary>
    /// 要跟着卡片淡出去了：停在眼下滚到的地方。卡片收起时这一块被挪到淡出的那一层，合成器在挪的时候把动画重置，字会先跳回开头再淡掉。
    /// </summary>
    public void Freeze()
    {
        _frozen = true;
        if (_overflow <= 0)
        {
            return;
        }

        var at = IslandRules.MarqueeOffset(_overflow, (Environment.TickCount64 - _startedAt) / 1000.0);
        var visual = ElementCompositionPreview.GetElementVisual(_moving);
        visual.StopAnimation("Translation");
        visual.Properties.InsertVector3("Translation", new Vector3((float)-at, 0, 0));
    }

    /// <summary>又要露出来了：从头滚。</summary>
    public void Thaw()
    {
        _frozen = false;
        Run(again: true);
    }

    /// <summary>量好的宽变了 / 字换了：该滚就从头滚，放得下就停。again = false 时多出来的长度没变就不打断。</summary>
    private void Run(bool again)
    {
        if (_frozen)
        {
            return;
        }

        var overflow = IsLoaded && !Motion.Reduced ? IslandRules.MarqueeOverflow(_moving.ActualWidth, ActualWidth) : 0;
        if (!again && Math.Abs(overflow - _overflow) < 0.5)
        {
            return;
        }

        Stop();
        if (overflow <= 0)
        {
            return;
        }

        _overflow = overflow;
        _still.Opacity = 0;
        _moving.Opacity = 1;
        var (total, leave, tail, back) = IslandRules.MarqueeBeat(overflow);
        var visual = ElementCompositionPreview.GetElementVisual(_moving);
        var linear = visual.Compositor.CreateLinearEasingFunction();
        var end = new Vector3((float)-overflow, 0, 0);
        var roll = visual.Compositor.CreateVector3KeyFrameAnimation();
        roll.InsertKeyFrame(0f, Vector3.Zero, linear);
        roll.InsertKeyFrame((float)leave, Vector3.Zero, linear);
        roll.InsertKeyFrame((float)tail, end, linear);
        roll.InsertKeyFrame((float)back, end, linear);
        roll.InsertKeyFrame(1f, Vector3.Zero, linear);
        roll.Duration = TimeSpan.FromSeconds(total);
        roll.IterationBehavior = AnimationIterationBehavior.Forever;
        visual.StartAnimation("Translation", roll);
        _startedAt = Environment.TickCount64;
    }

    private void Stop()
    {
        if (_overflow <= 0)
        {
            return;
        }

        _overflow = 0;
        var visual = ElementCompositionPreview.GetElementVisual(_moving);
        visual.StopAnimation("Translation");
        visual.Properties.InsertVector3("Translation", Vector3.Zero);
        _still.Opacity = 1;
        _moving.Opacity = 0;
    }
}
