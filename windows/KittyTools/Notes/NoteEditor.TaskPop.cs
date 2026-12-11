// 便签正文里点任务方框时那一下（mac 0.11.0 手感 G3，Notes/NoteTaskPop.swift；长相在 mac-whisker/notes.md「任务」）：新状态的方框从 0.85 倍
// 弹回原大（pop），变成「完成」时对勾从左往右画出来（晚 0.05 s，用 0.2 s）。只动方框——删除线、变淡照旧当场换。
// Windows 的方框是存着的那个字本身（Segoe UI Symbol，NoteEditor.cs 文件头）。做法同 mac「在方框的位置盖一小块、只播一次」：正文框上面
// 一层不接鼠标的画布，盖一小块纸色挡住 RichEdit 里那个真方框（mac 是让布局管理器这期间不画它），上面摆同字体、同字号、同颜色的同一个字，
// 按 RichEdit 给的基线对齐；「完成」先摆一个空方框 ☐，再把 ☑ 叠在上面从左往右露出来（两个字的方框是同一个，露出来的只有那个勾）。
// 播完拆掉；正文一改动（打字：OnTextChanging；我们自己改字：ApplyChange；换了一条、撤销、同步或外面换了正文：Replace）当场拆掉。
// 只在鼠标点方框时有（Ctrl+T、右键「任务状态」不弹）；系统关了动画效果时不弹不画。点方框、Ctrl+T 之后读屏念这一行现在的状态（AnnounceTask）。
// ponytail: 播的那 0.36 s 里滚动正文，盖的那一块留在原处（拆掉就好了）；要跟着滚就挂正文 ScrollViewer 的 ViewChanged 当场拆。
using System.Numerics;
using KittyTools.Core;
using KittyTools.Core.Notes;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI;

namespace KittyTools;

internal sealed partial class NoteEditor
{
    private const string BoxFont = "Segoe UI Symbol";

    /// <summary>点方框时盖在正文上面的那一层（第一次用时建）、正在播的那一小块、播完拆掉它的计时。</summary>
    private Canvas? _popLayer;
    private FrameworkElement? _taskPop;
    private DispatcherQueueTimer? _taskPopTimer;

    /// <summary>方框那个字的颜色（StyleLine 和点方框时弹的那一下共用）：紧急是红，完成 / 取消是 TaskDone，别的是 TaskStroke。</summary>
    private Color BoxColor(NoteTaskState state)
        => state == NoteTaskState.Urgent
            ? Shade(NotePaper.TextColor(NoteColor.Red, _dark, faded: false, _contrast))
            : NoteTasks.IsClosed(state)
                ? Shade(_paper.TaskDone(_dark, _contrast))
                : Shade(_paper.TaskStroke(_dark, _contrast));

    /// <summary>点了方框（position：方框那个字的下标；box：换上去的字）之后在它上面弹一下。拿不到方框的位置就什么都不做。</summary>
    private void PopTaskBox(int position, char box)
    {
        EndTaskPop();
        if (Motion.Reduced || _readOnly || NoteTasks.StateOf(box) is not { } state || position >= _text.Length)
        {
            return;
        }

        try
        {
            // RichEdit 给的方框那一格（宽 = 这个字占的宽，高 = 那一行）和它的基线，正文 ScrollViewer 的内容坐标（同 TextPoint）
            var range = _box.Document.GetRange(position, position + 1);
            range.GetRect(PointOptions.ClientCoordinates, out var cell, out _);
            range.GetPoint(HorizontalCharacterAlignment.Left, VerticalCharacterAlignment.Baseline, PointOptions.ClientCoordinates, out var baseline);
            if (cell.Width <= 0 || cell.Height <= 0)
            {
                return;
            }

            var layer = PopLayer();
            var corner = FromText(layer, new Point(cell.X, cell.Y));
            var foot = FromText(layer, baseline);
            var ink = new SolidColorBrush(BoxColor(state));
            var done = state == NoteTaskState.Done;
            var under = Glyph(done ? NoteTasks.Character(NoteTaskState.Todo) : box, ink);
            under.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var glyphs = new Grid { Children = { under } };
            var check = done ? Glyph(box, ink) : null;
            if (check is not null)
            {
                glyphs.Children.Add(check);
            }

            // 一小块画布摆在那一格的左上角（画布不裁里面的东西，冲过原大那一下不会被那一格切掉）：底下垫纸色挡住 RichEdit 里那个
            // 已经换了状态的真方框，上面是字，按基线对齐（TextBlock 的基线离它自己的顶 BaselineOffset）
            var backing = new Border
            {
                Width = cell.Width,
                Height = cell.Height,
                Background = new SolidColorBrush(Rgb(_paper.Tone(_dark).Paper)),
            };
            Canvas.SetTop(glyphs, foot.Y - corner.Y - under.BaselineOffset);
            var pop = new Canvas { Children = { backing, glyphs } };
            Canvas.SetLeft(pop, corner.X);
            Canvas.SetTop(pop, corner.Y);
            layer.Children.Add(pop);
            _taskPop = pop;

            var size = under.DesiredSize;
            NoteMotion.PopFrom(glyphs, 0.85f, new Vector2((float)size.Width / 2, (float)size.Height / 2), MotionCurve.Pop);
            if (check is not null)
            {
                NoteMotion.RevealFromLeft(check, (float)size.Width, TimeSpan.FromMilliseconds(50), 0.2);
            }

            if (_taskPopTimer is null)
            {
                _taskPopTimer = _box.DispatcherQueue.CreateTimer();
                // pop 那根弹簧 0.32 s 走完（对勾 0.05 + 0.2 s 早画完了），再留一点
                _taskPopTimer.Interval = (MotionCurves.Of(MotionCurve.Pop)?.Period ?? TimeSpan.FromMilliseconds(320)) + TimeSpan.FromMilliseconds(40);
                _taskPopTimer.IsRepeating = false;
                _taskPopTimer.Tick += (_, _) => EndTaskPop();
            }

            _taskPopTimer.Start();
        }
        catch (Exception ex)
        {
            Log.Warn($"notes.task-pop-failed {ex.GetType().Name}");
            EndTaskPop();
        }
    }

    /// <summary>
    /// 读屏说一句这一行现在是什么（mac NoteTextView.announceTask）：点方框、Ctrl+T 之后，读屏开着时念「完成」「待办」……，
    /// 不是任务了念「不是任务了」（连按只念停下来的那一下，ScreenReader.AnnounceSettled）。
    /// </summary>
    private void AnnounceTask(int position)
    {
        var at = Math.Clamp(position, 0, _text.Length);
        var (start, _, contentsEnd) = NoteText.Line(_text, at);
        var state = InCodeBlock(start) ? null : NoteTasks.StateOfLine(_text[start..contentsEnd]);
        ScreenReader.AnnounceSettled(_box, () => state is { } current ? NoteTasks.Title(current) : T("不是任务了"));
    }

    /// <summary>拆掉正在弹的那一下（播完、正文改动时），底下的真方框露出来。</summary>
    private void EndTaskPop()
    {
        _taskPopTimer?.Stop();
        if (_taskPop is { } pop)
        {
            _taskPop = null;
            _popLayer?.Children.Remove(pop);
        }
    }

    private TextBlock Glyph(char box, Brush ink) => new()
    {
        Text = box.ToString(),
        FontFamily = new FontFamily(BoxFont),
        FontSize = _fontSize * NoteStyles.BoxScale,
        Foreground = ink,
    };

    /// <summary>正文框上面那一层（和正文框同一格、在它上面、不接鼠标、读屏不进）。</summary>
    private Canvas PopLayer()
    {
        if (_popLayer is null)
        {
            _popLayer = new Canvas { IsHitTestVisible = false };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAccessibilityView(
                _popLayer, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
            Grid.SetRow(_popLayer, 1);
            _root.Children.Add(_popLayer);
        }

        return _popLayer;
    }

    /// <summary>GetRect / GetPoint(ClientCoordinates) 给的点（正文 ScrollViewer 的内容坐标，TextPoint 反过来）→ target 里的坐标。</summary>
    private Point FromText(UIElement target, Point point)
    {
        _scroller ??= FindScroller(_box);
        if (_scroller is { Content: UIElement content })
        {
            return content.TransformToVisual(target).TransformPoint(point);
        }

        var inBox = new Point(point.X + _box.Padding.Left + _box.BorderThickness.Left, point.Y + _box.Padding.Top + _box.BorderThickness.Top);
        return _box.TransformToVisual(target).TransformPoint(inBox);
    }
}
