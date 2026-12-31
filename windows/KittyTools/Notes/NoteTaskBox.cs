// 自己画的任务方框（mac Notes/NoteTaskBox.swift）：圆角方框，待办只描边、进行中左半边填实、紧急红底感叹号、完成色条色底对勾、取消变淡的墨描边
// 加一道横线。摆在哪、多大在 Core 的 NoteStyles.TaskBoxGeometry。正文（NoteEditor.Decor）、点方框弹的那一下（NoteEditor.TaskPop）、
// 便签墙的卡片（NoteCardText）画的都是它。
using KittyTools.Core.Notes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;

namespace KittyTools;

internal static class NoteTaskBox
{
    /// <summary>画一个方框；box 是外沿、圆角、描边、记号的线宽。返回整块和那个记号（点方框变完成时对勾从左往右画出来用）。</summary>
    public static (FrameworkElement View, FrameworkElement? Mark) Create(
        NoteTaskState state, NoteStyles.TaskBox box, NotePaper paper, bool dark, bool contrast)
    {
        Color Shade(NoteShade shade) => Rgb(NotePaper.Mix(shade.Rgb, paper.Tone(dark).Paper, shade.Opacity));

        var side = box.Rect.Width;
        var color = new SolidColorBrush(state switch
        {
            NoteTaskState.Urgent => Shade(NotePaper.TextColor(NoteColor.Red, dark, faded: false, contrast)),
            NoteTaskState.Done => Shade(paper.TaskDone(dark, contrast)),
            NoteTaskState.Cancelled => Shade(paper.FadedInk(dark, contrast)),
            _ => Shade(paper.TaskStroke(dark, contrast)),
        });
        var filled = state is NoteTaskState.Urgent or NoteTaskState.Done;
        var grid = new Grid { Width = side, Height = side, IsHitTestVisible = false };
        grid.Children.Add(new Border
        {
            CornerRadius = new CornerRadius(box.Corner),
            Background = filled ? color : null,
            BorderBrush = filled ? null : color,
            BorderThickness = new Thickness(filled ? 0 : box.Stroke),
        });
        if (state == NoteTaskState.Doing)
        {
            // 左半边填实（连描边那一圈）
            grid.Children.Add(new Border
            {
                Width = side / 2,
                HorizontalAlignment = HorizontalAlignment.Left,
                CornerRadius = new CornerRadius(box.Corner, 0, 0, box.Corner),
                Background = color,
            });
        }

        Point At(double x, double y) => new(side * x, side * y);
        Polyline Stroke(Brush ink, params Point[] points)
        {
            var line = new Polyline
            {
                Stroke = ink,
                StrokeThickness = box.Mark,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Points = new PointCollection(),
            };
            foreach (var point in points)
            {
                line.Points.Add(point);
            }

            return line;
        }

        FrameworkElement? mark = null;
        switch (state)
        {
            case NoteTaskState.Done:
                mark = Stroke(new SolidColorBrush(Rgb(paper.TaskDoneMark(dark, contrast))), At(0.27, 0.52), At(0.43, 0.68), At(0.74, 0.35));
                grid.Children.Add(mark);
                break;
            case NoteTaskState.Urgent:
                var ink = new SolidColorBrush(Rgb(paper.TaskUrgentMark(dark)));
                grid.Children.Add(Stroke(ink, At(0.5, 0.25), At(0.5, 0.55)));
                var dot = box.Mark * 1.1;
                var center = At(0.5, 0.75);
                grid.Children.Add(new Ellipse
                {
                    Width = dot,
                    Height = dot,
                    Fill = ink,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(center.X - dot / 2, center.Y - dot / 2, 0, 0),
                });
                break;
            case NoteTaskState.Cancelled:
                grid.Children.Add(Stroke(color, At(0.3, 0.5), At(0.7, 0.5)));
                break;
        }

        return (grid, mark);
    }

    private static Color Rgb(int rgb) => Color.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
}
