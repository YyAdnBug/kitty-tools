// 单独弹一个框问（mac 的 NSAlert）：没有别的窗口可挂的时候用——数据打不开、便签打不开、资源管理器右键那几个。窗口就是弹框：大小跟着内容、
// 放在鼠标那块屏正中，标题栏只留 ×。以前是一扇默认大小（1920 × 1023）的空窗口中间放一个 ContentDialog：一大片灰，三颗按钮平分宽度，
// 「用 12 月 31 日（今天）的备份」还放不下被截掉（2026-12-31，HANDTEST 5018）。
using KittyTools.Infrastructure;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.Graphics;
using Windows.System;

namespace KittyTools.Ui;

internal static class AskWindow
{
    /// <summary>内容最宽、最高多少（DIP）：再长就折行、滚动。</summary>
    private const double MaxContentWidth = 520;

    private const double MaxContentHeight = 460;

    /// <summary>四周的留白（DIP）。</summary>
    private const double Margin = 24;

    /// <summary>
    /// 弹出来等回答，给按的是第几颗按钮。第一颗是默认的（强调色，Enter 走它），最后一颗是取消（Esc、× 都算它）。
    /// focus：一开始焦点放哪（密码框）；不给就放在默认那颗上。
    /// </summary>
    public static async Task<int> AskAsync(string title, UIElement content, string[] buttons, Control? focus = null)
    {
        var answer = new TaskCompletionSource<int>();
        var cancel = buttons.Length - 1;
        var window = new Window { Title = title, ExtendsContentIntoTitleBar = true };
        var heading = new TextBlock
        {
            Text = title,
            FontSize = 20,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            // 右上角是 ×
            Margin = new Thickness(0, 0, 28, 0),
        };
        AutomationProperties.SetHeadingLevel(heading, AutomationHeadingLevel.Level1);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        for (var index = 0; index < buttons.Length; index++)
        {
            var chosen = index;
            var button = new Button { Content = buttons[index], MinWidth = 88 };
            if (index == 0)
            {
                button.Style = Theme.Style("AccentButtonStyle");
                focus ??= button;
            }

            button.Click += (_, _) => answer.TrySetResult(chosen);
            row.Children.Add(button);
        }

        var body = EdgeScroll.ToRightEdge(new ScrollViewer { Content = content, MaxHeight = MaxContentHeight });
        var root = new Grid
        {
            RequestedTheme = Theme.ElementTheme,
            Background = Theme.Brush("Kitty.CardSolid", Microsoft.UI.Colors.White),
            Padding = new Thickness(Margin),
            RowSpacing = 12,
            RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition(), new RowDefinition { Height = GridLength.Auto } },
        };
        Grid.SetRow(body, 1);
        Grid.SetRow(row, 2);
        row.Margin = new Thickness(0, 8, 0, 0);
        root.Children.Add(heading);
        root.Children.Add(body);
        root.Children.Add(row);
        // 只收没人处理过的：焦点在按钮上时 Enter 归那颗按钮，下拉框开着时 Esc 归下拉框
        root.KeyDown += (_, args) =>
        {
            if (args.Key is VirtualKey.Enter or VirtualKey.Escape)
            {
                args.Handled = true;
                answer.TrySetResult(args.Key == VirtualKey.Enter ? 0 : cancel);
            }
        };
        try
        {
            window.Content = root;
            if (window.AppWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.IsMinimizable = false;
                presenter.IsMaximizable = false;
                presenter.IsResizable = false;
            }

            window.SetTitleBar(heading);
            window.AppWindow.SetIcon(Paths.AppIconFile);
            Theme.ApplyTitleBar(window.AppWindow);
            WindowRelease.OnClosed(window, () => answer.TrySetResult(cancel));
            // 内容会变高（压缩那个框换格式时说明换行）：跟着改大小，只在头一次居中
            var placed = false;
            void Fit()
            {
                var width = Math.Min(MaxContentWidth, Math.Max(row.DesiredSize.Width, 360)) + 2 * Margin;
                root.Measure(new Size(width, double.PositiveInfinity));
                var display = Displays.AtCursor();
                var size = new SizeInt32((int)Math.Ceiling(width * display.Scale), (int)Math.Ceiling(root.DesiredSize.Height * display.Scale));
                if (placed && window.AppWindow.ClientSize.Height == size.Height)
                {
                    return;
                }

                // 不用 ResizeClient：标题栏并进内容里以后它还照样多加一条标题栏的高
                var frame = window.AppWindow.Size;
                var client = window.AppWindow.ClientSize;
                window.AppWindow.Resize(new SizeInt32(size.Width + frame.Width - client.Width, size.Height + frame.Height - client.Height));
                if (!placed)
                {
                    placed = true;
                    var outer = window.AppWindow.Size;
                    window.AppWindow.Move(new PointInt32(
                        display.Work.Left + Math.Max(0, (display.Work.Width - outer.Width) / 2),
                        display.Work.Top + Math.Max(0, (display.Work.Height - outer.Height) / 2)));
                }
            }

            root.Loaded += (_, _) =>
            {
                Fit();
                focus?.Focus(FocusState.Programmatic);
                if (content is FrameworkElement inner)
                {
                    inner.SizeChanged += (_, _) => window.DispatcherQueue.TryEnqueue(Fit);
                }
            };
            WindowReveal.WhenDrawn(window, window.Activate);
            return await answer.Task;
        }
        catch (Exception ex)
        {
            Log.Error("window.ask-failed", ex);
            return cancel;
        }
        finally
        {
            try
            {
                WindowReveal.HideNow(window);
                window.Close();
            }
            catch
            {
                // 点 × 已经关掉了
            }
        }
    }
}
