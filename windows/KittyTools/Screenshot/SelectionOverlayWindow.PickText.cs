// 截图框选里的「在图上选字」和识字、翻译旁边的两颗 ▾（PLAN-v50 §1，mac 0.12.0 ceee2ff9，SelectionView+PickText.swift）。
// - 两颗 ▾：两项的菜单，点一项就照它做这一次、记成以后的方式——识字写 ScreenshotPicksText，翻译写 TranslateScreenshotOverlay
//   （同 设置 › 翻译「截图翻译」）；按钮的图标、名字跟着现在的方式换（RefreshModes）。
// - 在图上选字：不收遮罩，认选区里的字（出图时那一张：叠上标注，打过码的认不出来），认的时候选区上同就地翻译那条光带扫过；
//   认出来就把有字的地方标出来（别处压暗），字上拖着选、双击选词。Ctrl+C / Enter / ✓ 拷走选中的（没选就全部）并结束截图，
//   Ctrl+A 全选，Esc 先清选中的、再按退出；右键出「拷贝 / 全选 / 退出选字」。认不出字、出错时照旧整段识字并拷贝（那条路上先认码、
//   也负责说「没有识别到文字」「没装识字组件」）。
// - 选字时选区、标注都不动（手柄藏起，方向键、Delete、Tab、Ctrl+D 不做事）；选区一变、标注一变（撤销、打码）、选了工具、就地翻译、
//   切到录屏、裁剪、回到待选、点到选区外、再按一次识字，都退出选字。
// 选的是哪一段在 Core 的 TextPicker（和钉图共用）。Windows 没有系统的选字层，标字和高亮都在这里自己画。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal sealed partial class SelectionOverlayWindow
{
    private readonly TextPicker _picker = new();

    /// <summary>按了识字、还在认字或者已经认好都算；_textReady = 认好了，能选。</summary>
    private bool _pickingText;
    private bool _textReady;

    /// <summary>第几次认字：退出又进来时，上一次认完回来的不作数。</summary>
    private int _pickGeneration;

    /// <summary>认的是哪个选区（字框从它的左上角算）、认的时候的标注：哪样一变就退出选字。</summary>
    private RectD _pickedSelection;
    private IReadOnlyList<Annotation> _pickedItems = Array.Empty<Annotation>();

    /// <summary>选区里没字的地方那一层暗（认好了建一次，退出时放掉）。</summary>
    private CanvasGeometry? _textMask;

    /// <summary>工具栏上的识字、翻译和按钮现在写着的方式。</summary>
    private Button? _recognizeButton;
    private Button? _translateButton;
    private (bool PicksText, bool Overlays)? _modes;

    /// <summary>装着能用的识字组件（没装就没有「在图上选字」，识字旁边不带 ▾，同 mac 认不了实况文本的机器）。每次框选问一次。</summary>
    private bool CanPickText => _canPickText ??= OcrService.Installed;
    private bool? _canPickText;

    /// <summary>识字现在是「在图上选字」。</summary>
    private bool PicksText => SettingsService.Current.ScreenshotPicksText && CanPickText;

    // MARK: 识字、翻译和它们的 ▾

    /// <summary>识字钮 / 识字的键：按设置进出选字，或者认完整段拷走。</summary>
    private void RecognizeSelection()
    {
        if (PicksText)
        {
            TogglePickingText();
            return;
        }

        _ = _session.RecognizedSelectionAsync();
    }

    /// <summary>拷贝（✓、Enter、拷贝的键）：选字时拷的是字。</summary>
    private void CopySelection()
    {
        if (_pickingText)
        {
            CopyPickedText();
            return;
        }

        _ = _session.CopySelectionAsync();
    }

    /// <summary>
    /// 一颗钮和它右边的 ▾，两颗贴着（存储、识字、翻译；mac EditorToolbar：本体 30、▾ 14，箭头 9 号半粗次要色）。▾ 的菜单开在这一对下面、
    /// 左边对齐，再按一下 ▾ 收起；label 是菜单的名字，entries 开的那一刻现取。
    /// </summary>
    private StackPanel CaretPair(Button body, Button caret, string label, Func<IReadOnlyList<HudMenu.Entry>> entries)
        => CaretPair(body, caret, pair =>
        {
            EndSizeEditing(commit: true);
            if (!ClosesMenu(label))
            {
                PresentMenu(label, entries(), FrameOf(pair), FrameOf(caret));
            }
        });

    /// <summary>上面那一对的样子（长图标注窗口的存储也用）；open：点了 ▾，参数是这一对。</summary>
    internal static StackPanel CaretPair(Button body, Button caret, Action<StackPanel> open)
    {
        body.Width = 30;
        caret.Width = 14;
        if (caret.Content is FontIcon chevron)
        {
            chevron.FontSize = 9;
            chevron.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
            chevron.Foreground = new SolidColorBrush(Theme.Shot.HudSecondaryLabel);
        }

        var pair = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 0 };
        pair.Children.Add(body);
        pair.Children.Add(caret);
        caret.Click += (_, _) => open(pair);
        return pair;
    }

    /// <summary>截图时的一个键现在的写法，清除了是空的。</summary>
    internal static string KeyOf(string shotId)
        => ShotKeys.Current(shotId, SettingsService.Current.ScreenshotKeys)?.Display ?? string.Empty;

    /// <summary>存储 ▾：存到设置里那个文件夹 / 另存为…（mac toggleSaveMenu）。</summary>
    private IReadOnlyList<HudMenu.Entry> SaveEntries() => new HudMenu.Entry[]
    {
        new(ScreenshotOutput.SaveTitle, () => _ = _session.SaveSelectionAsync(saveAs: false), KeyOf("save")),
        new(T("另存为…"), () => _ = _session.SaveSelectionAsync(saveAs: true), KeyOf("saveAs")),
    };

    /// <summary>识字 ▾：「拷贝全部文字 / 在图上选字」，勾着现在的那种、它后面写识字的键。</summary>
    private IReadOnlyList<HudMenu.Entry> RecognizeEntries()
    {
        var picks = PicksText;
        var key = KeyOf("recognize");
        return new HudMenu.Entry[]
        {
            new(T("拷贝全部文字"), () => ChooseRecognize(picksText: false), picks ? string.Empty : key, !picks),
            new(T("在图上选字"), () => ChooseRecognize(picksText: true), picks ? key : string.Empty, picks),
        };
    }

    private void ChooseRecognize(bool picksText)
    {
        SettingsService.Current.ScreenshotPicksText = picksText;
        SettingsService.Save();
        RefreshModes();
        // 已经在选字时再选「在图上选字」：接着选；选「拷贝全部文字」：退出选字、整段拷走
        if (picksText && _pickingText)
        {
            return;
        }

        StopPickingText();
        RecognizeSelection();
    }

    /// <summary>翻译 ▾：「在浮窗里看 / 盖回原图」。跨屏的选区不能盖回，只有第一项。</summary>
    private IReadOnlyList<HudMenu.Entry> TranslateEntries()
    {
        var overlays = SettingsService.Current.TranslateScreenshotOverlay && !_session.Spans;
        var entries = new List<HudMenu.Entry> { new(T("在浮窗里看"), () => ChooseTranslate(overlays: false), Checked: !overlays) };
        if (!_session.Spans)
        {
            entries.Add(new(T("盖回原图"), () => ChooseTranslate(overlays: true), Checked: overlays));
        }

        return entries;
    }

    private void ChooseTranslate(bool overlays)
    {
        SettingsService.Current.TranslateScreenshotOverlay = overlays;
        SettingsService.Save();
        RefreshModes();
        _ = _session.TranslateSelectionAsync();
    }

    /// <summary>
    /// 识字、翻译两颗钮跟着现在的方式换图标、名字和提示（mac setModes）：▾ 里换了、别的屏上换了、换完再露出来时都对。
    /// 盖回原图的翻译跨屏时不能用，浮窗的能：跟着换进换出那一组变淡的钮。
    /// </summary>
    private void RefreshModes()
    {
        var modes = (PicksText, SettingsService.Current.TranslateScreenshotOverlay);
        if (_modes == modes)
        {
            return;
        }

        _modes = modes;
        if (_recognizeButton is { } recognize)
        {
            RenameShotButton(recognize, "recognize", modes.Item1 ? T("在图上选字") : T("识字并拷贝"));
            if (recognize.Content is FontIcon icon)
            {
                icon.Glyph = modes.Item1 ? Glyphs.PickText : Glyphs.Ocr;
            }
        }

        if (_translateButton is { } translate)
        {
            RenameShotButton(translate, "translate", modes.Item2 ? T("翻译：盖回原图") : T("翻译：在浮窗里看"));
            if (modes.Item2 && !_singleScreenButtons.Contains(translate))
            {
                _singleScreenButtons.Add(translate);
                if (_spanChrome)
                {
                    DimForSpan(translate, dim: true);
                }
            }
            else if (!modes.Item2 && _singleScreenButtons.Remove(translate) && _spanChrome)
            {
                DimForSpan(translate, dim: false);
            }
        }
    }

    // MARK: 在图上选字

    /// <summary>识字钮 / 识字的键（选了在图上选字时）：进 / 出选字。</summary>
    private void TogglePickingText()
    {
        if (!_pickingText)
        {
            _ = PickTextAsync();
            return;
        }

        StopPickingText();
        Announce(T("已退出选字"));
    }

    private async Task PickTextAsync()
    {
        if (_session.Mode != ScreenshotMode.Capture || !_session.HasSelection || IsDraggingAnnotation || _drag != DragKind.None)
        {
            return;
        }

        // 跨屏的选区认的是几块屏拼起来的图，字标不到一块遮罩上：照旧整段拷走（跨屏时能识字）
        if (_session.Spans || _session.SelectionScreen != _screen)
        {
            _ = _session.RecognizedSelectionAsync();
            return;
        }

        // 正在就地翻译、一键打码：图还要变，等它落下再认（不默不作声）
        if (_translating || _redaction is { IsCompleted: false })
        {
            Beep();
            return;
        }

        CommitText();
        EndSizeEditing(commit: true);
        CancelPicking();
        if (_cropping)
        {
            SetCropping(false);
        }

        if (_tool is not null)
        {
            SelectTool(null);
        }

        _document.SelectedId = null;
        var selection = _session.Selection;
        var generation = ++_pickGeneration;
        _pickingText = true;
        _textReady = false;
        _pickedSelection = selection;
        _pickedItems = _document.Items;
        _translateStarted = Environment.TickCount64;
        if (!Motion.Reduced)
        {
            CompositionTarget.Rendering += OnTranslateFrame;
        }

        UpdateToolbarChrome();
        _canvas.Invalidate();
        Announce(T("正在认字"));
        IReadOnlyList<OcrLine> lines = Array.Empty<OcrLine>();
        try
        {
            if (RenderSelection(selection, corner: 0) is { } target)
            {
                byte[] pixels;
                int width, height;
                using (target)
                {
                    pixels = target.GetPixelBytes();
                    (width, height) = ((int)target.SizeInPixels.Width, (int)target.SizeInPixels.Height);
                }

                (_, lines) = await OcrService.RecognizeAsync(pixels, width, height, joined: false);
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"screenshot.pick-text-failed {ex.GetType().Name}");
        }

        if (!_pickingText || generation != _pickGeneration)
        {
            return;
        }

        CompositionTarget.Rendering -= OnTranslateFrame;
        _picker.Load(lines);
        Log.Info($"screenshot.pick-text words={_picker.WordCount}");
        if (!_picker.HasWords)
        {
            // 没有可选的字：照旧识字并拷贝（那条路上先认码，没字、没装组件也由它说）
            StopPickingText();
            _ = _session.RecognizedSelectionAsync();
            return;
        }

        _textReady = true;
        var parts = new[] { T("拖动选字"), T("Ctrl+C 拷贝"), T("没选就拷全部"), T("Esc 退出选字") };
        Flash(string.Join(HintDot, parts), 1500);
        Announce(string.Join(T("，"), parts));
        UpdateCursor();
    }

    /// <summary>退出选字：停掉认字（回来的不作数）、放掉标字那一层，手柄回来。</summary>
    private void StopPickingText()
    {
        if (!_pickingText)
        {
            return;
        }

        _pickingText = false;
        _textReady = false;
        _pickGeneration++;
        CompositionTarget.Rendering -= OnTranslateFrame;
        _picker.Load(Array.Empty<OcrLine>());
        _textMask?.Dispose();
        _textMask = null;
        if (_drag == DragKind.PickText)
        {
            _drag = DragKind.None;
        }

        UpdateToolbarChrome();
        UpdateCursor();
        _canvas.Invalidate();
    }

    /// <summary>标注变了（撤销、重做、一键打码）：认的那张图对不上了，退出选字。</summary>
    private void StopPickingIfAnnotationsChanged()
    {
        if (_pickingText && !ReferenceEquals(_pickedItems, _document.Items))
        {
            StopPickingText();
        }
    }

    /// <summary>拷走选中的字（没选就全部）并结束截图；还在认字时只提示。</summary>
    private void CopyPickedText()
    {
        var text = (_picker.HasSelection ? _picker.SelectedText : _picker.AllText).Trim();
        if (!_textReady || text.Length == 0)
        {
            Beep();
            Flash(T("正在认字，稍等"), 1500);
            return;
        }

        _session.FinishWithText(text);
    }

    private void SelectAllText()
    {
        if (!_textReady)
        {
            Beep();
            return;
        }

        _picker.SelectAll();
        _canvas.Invalidate();
    }

    /// <summary>Esc：有选中的字先清掉，再按退出选字。没在选字交回 false。</summary>
    private bool EscapePickingText()
    {
        if (!_pickingText)
        {
            return false;
        }

        if (_picker.Clear())
        {
            _canvas.Invalidate();
        }
        else
        {
            TogglePickingText();
        }

        return true;
    }

    /// <summary>
    /// 选字时按下：选区里（和边上 8 那一圈）——字上开始选，空白处只清掉选中的，都不挪选区、不拖边；按在外面交回 false
    /// （调用方退出选字，这一下照常）。
    /// </summary>
    private bool PressPickedText(PointD point, bool doubleClick)
    {
        var area = _pickedSelection;
        var reach = 8 * _scale;
        if (!new RectD(area.X - reach, area.Y - reach, area.Width + 2 * reach, area.Height + 2 * reach).Contains(point))
        {
            return false;
        }

        if (_textReady && _picker.Press(point.X - area.X, point.Y - area.Y, 3 * _scale, doubleClick, OcrService.WordAt))
        {
            _drag = DragKind.PickText;
        }
        else
        {
            _picker.Clear();
        }

        _canvas.Invalidate();
        return true;
    }

    private void DragPickedText()
    {
        if (_picker.Drag(_cursor.X - _pickedSelection.X, _cursor.Y - _pickedSelection.Y, 3 * _scale))
        {
            _canvas.Invalidate();
        }
    }

    /// <summary>选字时右键：「拷贝选中的文字（或全部）/ 全选 / 退出选字」，开在按下的地方；按在选区外交回 false（照旧回到待选）。</summary>
    private bool ShowPickedTextMenu(PointD point)
    {
        if (!_pickingText || !_pickedSelection.Contains(point))
        {
            return false;
        }

        if (!_textReady)
        {
            return true;
        }

        PresentMenu(
            T("选字"),
            new HudMenu.Entry[]
            {
                new(_picker.HasSelection ? T("拷贝选中的文字") : T("拷贝全部文字"), CopyPickedText, "Ctrl+C"),
                new(T("全选"), SelectAllText, "Ctrl+A"),
                new(T("退出选字"), TogglePickingText, "Esc"),
            },
            new RectD(point.X / _scale, point.Y / _scale, 0, 0));
        return true;
    }

    /// <summary>
    /// 选字时先过一遍的键：Ctrl+C / Ctrl+A 归字（改过拷贝的键也一样，同系统）；方向键（带不带修饰键）、Delete、Backspace、Tab、Ctrl+D 吃掉、
    /// 不做事（选区、标注不动）。别的交回 false，照常走。
    /// </summary>
    private bool PickTextKey(Windows.System.VirtualKey key, bool control, bool alt, bool shift)
    {
        if (!_pickingText)
        {
            return false;
        }

        switch (key)
        {
            case Windows.System.VirtualKey.C when control && !alt && !shift:
                CopyPickedText();
                return true;
            case Windows.System.VirtualKey.A when control && !alt && !shift:
                SelectAllText();
                return true;
            case Windows.System.VirtualKey.D when control:
            case Windows.System.VirtualKey.Left or Windows.System.VirtualKey.Right or Windows.System.VirtualKey.Up or Windows.System.VirtualKey.Down:
            case Windows.System.VirtualKey.Delete or Windows.System.VirtualKey.Back or Windows.System.VirtualKey.Tab when !control && !alt:
                return true;
            default:
                return false;
        }
    }

    /// <summary>选字时的光标：字上（或正拖着选）是 I 形，别处箭头。</summary>
    private bool OverPickedText
        => _drag == DragKind.PickText ||
           (_textReady && _picker.OnText(_cursor.X - _pickedSelection.X, _cursor.Y - _pickedSelection.Y, 3 * _scale));

    /// <summary>
    /// 认出来的字标出来（mac 的实况文本：别处压暗，有字的一行一块圆角的亮块），选中的垫强调色。
    /// </summary>
    private void DrawPickedText(CanvasDrawingSession ds)
    {
        if (!_textReady)
        {
            return;
        }

        _textMask ??= TextMask(ds);
        ds.FillGeometry(_textMask, Theme.Argb(89, 0, 0, 0));
        var mark = Theme.Argb(89, Theme.AccentColor.R, Theme.AccentColor.G, Theme.AccentColor.B);
        foreach (var box in _picker.SelectedBoxes)
        {
            ds.FillRoundedRectangle(TextBlockRect(box, 1), 2, 2, mark);
        }
    }

    private CanvasGeometry TextMask(ICanvasResourceCreator creator)
    {
        var mask = CanvasGeometry.CreateRectangle(creator, ToDip(_pickedSelection));
        foreach (var box in _picker.LineBoxes)
        {
            using var hole = CanvasGeometry.CreateRoundedRectangle(creator, TextBlockRect(box, 3), 4, 4);
            var next = mask.CombineWith(hole, System.Numerics.Matrix3x2.Identity, CanvasGeometryCombine.Exclude);
            mask.Dispose();
            mask = next;
        }

        return mask;
    }

    /// <summary>认字那张图里的框 → 画布上的框（DIP），四边外扩 pad DIP。</summary>
    private Windows.Foundation.Rect TextBlockRect(RectD box, double pad)
    {
        var dip = ToDip(box.Offset(_pickedSelection.X, _pickedSelection.Y));
        return new Windows.Foundation.Rect(dip.X - pad, dip.Y - pad, dip.Width + 2 * pad, dip.Height + 2 * pad);
    }

    /// <summary>--ui-snapshots：不跑识字，照认出了 lines（选区里的像素）摆出选字的样子，选中第 selected 行（null = 没选）。</summary>
    internal void ShowProbePickedText(IReadOnlyList<OcrLine> lines, int? selected)
    {
        StopPickingText();
        _pickingText = true;
        _textReady = true;
        _pickedSelection = _session.Selection;
        _pickedItems = _document.Items;
        _picker.Load(lines);
        if (selected is { } line)
        {
            _picker.SelectLine(line);
        }

        UpdateToolbarChrome();
        _canvas.Invalidate();
    }

    internal void CloseProbePickedText() => StopPickingText();

    /// <summary>--ui-snapshots：开识字（translate：翻译）旁边那颗 ▾ 的菜单；null 收起。没有 ▾（没装识字组件）的不开。</summary>
    internal void ShowProbeMenu(bool? translate)
    {
        DismissMenu();
        if (translate is { } wanted && (wanted ? _translateButton : _recognizeButton)?.Parent is StackPanel { Children.Count: 2 } pair)
        {
            PresentMenu(
                wanted ? T("翻译的方式") : T("识字的方式"), wanted ? TranslateEntries() : RecognizeEntries(),
                FrameOf(pair), FrameOf((FrameworkElement)pair.Children[1]));
        }
    }
}
