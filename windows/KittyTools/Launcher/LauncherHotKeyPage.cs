// 启动器里就地设快捷键的那一小页（PLAN-v69，照 mac LauncherPanelView 的 LauncherHotKeyPage）：列表原地换成它，高 104（四周内缩 6）。
// 上面是那一行原样（不能点），下面一行左边 12 号小字「在哪个 App 里按下它都管用」——有问题时换成橙字（要带修饰键、和谁重复、被别的程序占着），
// 右边是录制框，一出来就在录。底栏（「改给这个 ↩」「返回 Esc」）和按键在 LauncherPanel。
using KittyTools.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace KittyTools;

internal sealed partial class LauncherHotKeyPage : Grid
{
    private TextBlock? _note;

    public LauncherHotKeyPage()
    {
        Height = LauncherListLayout.HotKeyHeight;
        Padding = new Thickness(LauncherListLayout.Inset);
        VerticalAlignment = VerticalAlignment.Top;
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
    }

    public CommandKeyRecorder? Recorder { get; private set; }

    /// <summary>录制框的样子变了（在录没在录、撞了键）：面板重画底栏。</summary>
    public event Action? Changed;

    /// <summary>录着时按了 Esc。</summary>
    public event Action? Escaped;

    /// <summary>摆上这一条，录制框等 Begin 再开始（这时可能还没进可视树）。</summary>
    public void Show(LauncherHotKeyEdit edit, LauncherRowView row)
    {
        Hide();
        row.IsHitTestVisible = false;
        Children.Add(row);

        _note = new TextBlock
        {
            FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
            TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 3,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var recorder = Recorder = new CommandKeyRecorder(edit.Action, edit.CommandId, edit.Title);
        var line = new Grid { ColumnSpacing = 12, Padding = new Thickness(10, 0, 10, 0) };
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        line.Children.Add(_note);
        SetColumn(recorder, 1);
        line.Children.Add(recorder);
        SetRow(line, 1);
        Children.Add(line);
        recorder.Changed += OnChanged;
        recorder.Escaped += () => Escaped?.Invoke();
        ShowNote();
    }

    public void Begin() => Recorder?.Start();

    /// <summary>停录、恢复热键、拿掉这一条。</summary>
    public void Hide()
    {
        if (Recorder is { } recorder)
        {
            recorder.Changed -= OnChanged;
            recorder.Stop();
        }

        Recorder = null;
        _note = null;
        Children.Clear();
    }

    private void OnChanged()
    {
        ShowNote();
        Changed?.Invoke();
    }

    private void ShowNote()
    {
        if (_note is null || Recorder is not { } recorder)
        {
            return;
        }

        // 录制时的提示，再是录上了却没注册上的原因；录着时热键都停着，不看后一样
        var problem = recorder.Message ?? (recorder.IsRecording ? null : recorder.Failure);
        _note.Text = problem ?? T("在哪个 App 里按下它都管用");
        _note.Foreground = problem is null ? Theme.SecondaryText() : Theme.Caution();
    }
}
