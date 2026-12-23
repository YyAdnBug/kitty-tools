// 填连接信息的表单共用的骨架（PLAN-v51 复查第 4、6 条，照 mac SettingsTransfer.swift 的 TransferForm 和两张连接表单）：
// 截图上传的「设置…」（SettingsWindow.Upload.cs）、同步的「连接服务器…」（SettingsWindow.SyncServer.cs）；「更新密码…」只用页头。
// - 页头：40 的灰色块 + 半粗标题 + 一句说明 + 发丝线，整个当对话框的 Title 传（同快捷键速查），表单滚的时候它不动。
// - 名字在左（靠右对齐）、框在右的几行；下面「测试连接」，右边转圈；再下面一行说明，测完换成结果，改了任何一个框又换回来。
// - 正在测试 / 连接时框和按钮灰着，对话框的「取消」、Esc 照常；完了焦点回到原来那个框。
using KittyTools.Ui;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal sealed class ConnectForm
{
    /// <summary>表单多宽（对话框两边的边距另算）。</summary>
    public const double Width = 440;

    private readonly string _explanation;
    private readonly Grid _rows = new() { ColumnSpacing = 10, RowSpacing = 10 };
    private readonly List<Control> _inputs = new();
    private readonly StackPanel _remarks = new() { Spacing = 4 };
    private readonly TextBlock _note;
    private readonly FontIcon _mark = new()
    {
        Glyph = Glyphs.CheckCircle,
        FontSize = Theme.Size.Body,
        Foreground = Theme.SecondaryText(),
        Margin = new Thickness(0, 0, 8, 0),
        VerticalAlignment = VerticalAlignment.Top,
        Visibility = Visibility.Collapsed,
    };
    private readonly ProgressRing _spinner = new()
    {
        IsActive = false,
        Width = 16,
        Height = 16,
        VerticalAlignment = VerticalAlignment.Center,
        Visibility = Visibility.Collapsed,
    };
    private Control? _focused;
    private bool _working;

    /// <summary>explanation：没有结果时下面那一行说什么（密钥存在哪、文件夹怎么填）。</summary>
    public ConnectForm(string explanation)
    {
        _explanation = explanation;
        _rows.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _rows.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _note = Small(explanation, Theme.SecondaryText());
        Grid.SetColumn(_note, 1);
        var line = new Grid { Children = { _mark, _note } };
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _remarks.Children.Add(line);
        Body.Children.Add(_rows);
        Body.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { Test, _spinner } });
        Body.Children.Add(_remarks);
        // 刚打开，和同步问完「合在一起？」没连成、换回表单的时候：先停在第一个框
        Body.Loaded += (_, _) => FocusBack();
    }

    /// <summary>改了任何一个框（说明那一行已经换回来了）：调用方重算按钮亮不亮、橙字说不说。</summary>
    public event Action? Changed;

    /// <summary>对话框的 Content。</summary>
    public StackPanel Body { get; } = new() { Spacing = 12, Width = Width };

    /// <summary>点它时光标留在原来的框里（mac 的按钮点了也不拿键盘）。</summary>
    public Button Test { get; } = new() { Content = T("测试连接"), AllowFocusOnInteraction = false };

    /// <summary>
    /// 正在测试 / 连接。一开始收掉上一次的结果；完了把焦点放回原来那个框（用键盘按的按钮，放到第一个框）：框和按钮一起灰掉时焦点会被挤走，
    /// 落在「取消」上的话，接着按 Enter 就是取消，刚填的全丢。
    /// </summary>
    public bool Working
    {
        get => _working;
        set
        {
            if (value)
            {
                Explain();
                _focused = Body.XamlRoot is { } root ? FocusManager.GetFocusedElement(root) as Control : null;
            }

            _working = value;
            foreach (var input in _inputs)
            {
                input.IsEnabled = !value;
            }

            _spinner.IsActive = value;
            _spinner.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            if (!value)
            {
                FocusBack();
            }
        }
    }

    /// <summary>
    /// 页头。glyph：灰色块里的符号；detail：标题下面那一句。读屏念的名字由调用方给对话框（AutomationProperties.SetName）：Title 不是文字时它自己没有名字。
    /// </summary>
    public static FrameworkElement Head(string glyph, string title, string detail)
    {
        var tile = KindTile.Create("general", glyph, 40);
        tile.VerticalAlignment = VerticalAlignment.Center;
        var texts = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        texts.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = Theme.Size.Title,
            FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
        });
        // 对话框的 Title 那一块整个是半粗的：说明要写明常规
        texts.Children.Add(new TextBlock
        {
            Text = detail,
            FontSize = Theme.Size.Body,
            FontWeight = FontWeights.Normal,
            Foreground = Theme.SecondaryText(),
            TextWrapping = TextWrapping.Wrap,
        });
        Grid.SetColumn(texts, 1);
        var row = new Grid { ColumnSpacing = 12, Children = { tile, texts } };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        return new StackPanel
        {
            Width = Width,
            Spacing = 14,
            Margin = new Thickness(0, 0, 0, 4),
            Children = { row, new Border { Height = 1, Background = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0)) } },
        };
    }

    /// <summary>一行小字（说明、结果、橙字）。</summary>
    public static TextBlock Small(string text, Brush color)
        => new() { Text = text, FontSize = Theme.Size.Caption, TextWrapping = TextWrapping.Wrap, Foreground = color };

    /// <summary>加一行填字的。都是地址、名字、编号：不查拼写（不画红波浪线）。</summary>
    public TextBox Field(string label, string value = "", string placeholder = "")
    {
        var input = new TextBox { Text = value, PlaceholderText = placeholder, IsSpellCheckEnabled = false };
        AddRow(label, input);
        return input;
    }

    public void AddRow(string label, Control field)
    {
        var row = _rows.RowDefinitions.Count;
        _rows.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var name = new TextBlock { Text = label, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(field, label);
        Grid.SetRow(name, row);
        Grid.SetRow(field, row);
        Grid.SetColumn(field, 1);
        _rows.Children.Add(name);
        _rows.Children.Add(field);
        Watch(field);
    }

    /// <summary>几行下面、「测试连接」上面的勾选框。</summary>
    public void AddCheck(CheckBox check)
    {
        Body.Children.Insert(1, check);
        Watch(check);
    }

    /// <summary>说明下面的一行橙字，先藏着。</summary>
    public TextBlock AddWarning(string text = "")
    {
        var warning = Small(text, Theme.Caution());
        warning.Visibility = Visibility.Collapsed;
        _remarks.Children.Add(warning);
        return warning;
    }

    /// <summary>说明那一行换成结果：成了前面一个勾，没成是橙字；读屏也念。</summary>
    public void Say(string text, bool problem)
    {
        Show(text, problem ? Theme.Caution() : Theme.SecondaryText(), mark: !problem);
        ScreenReader.AnnounceSettled(_note, () => _note.Text);
    }

    private void Explain() => Show(_explanation, Theme.SecondaryText(), mark: false);

    private void Show(string text, Brush color, bool mark)
    {
        _note.Text = text;
        _note.Foreground = color;
        _mark.Visibility = mark ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Watch(Control input)
    {
        _inputs.Add(input);
        switch (input)
        {
            case TextBox box:
                box.TextChanged += (_, _) => Edited();
                break;
            case PasswordBox password:
                password.PasswordChanged += (_, _) => Edited();
                break;
            case CheckBox check:
                check.Click += (_, _) => Edited();
                break;
        }
    }

    private void Edited()
    {
        Explain();
        Changed?.Invoke();
    }

    private void FocusBack() => (_focused is TextBox or PasswordBox ? _focused : _inputs[0]).Focus(FocusState.Programmatic);
}
