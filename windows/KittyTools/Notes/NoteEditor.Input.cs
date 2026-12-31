// 便签正文编辑器的按键、粘贴、点击、右键菜单、查找条、图片载入（PLAN-v13 第 4 批，照 mac NoteTextView 的 doCommand / performKeyEquivalent /
// mouseDown / paste / menu(for:)；按键表在 PLAN-v13 §3.3）：
// - 回车：列表行、任务行续上同样的标记（任务一律 ☐），空项退出；Tab / Shift+Tab：列表行缩进 / 退回一级，别的行 Tab 是制表符；
//   在行首打「- [ ]」再按空格：换成方框。代码块里这些都不做（照原文）。
// - Ctrl+T 任务切换；Ctrl+B / I / Shift+X / E 粗体、斜体、删除线、行内代码（NoteMarkdown.Toggle）；Ctrl+Z / Ctrl+Y / Ctrl+Shift+Z 撤销重做；
//   Ctrl+F 查找；Esc（查找条开着先关它）、Ctrl+W 交给外面收起。
// - 粘贴一律当纯文本（存的就是纯文本）；选中一段字粘贴一个网址 = 粘成链接（NoteMarkdown.LinkPaste）。粘贴图片在第 7 批。
// - 点方框切换状态（方框弹一下，NoteEditor.TaskPop.cs）；按住 Ctrl 点链接打开（只认 http / https / mailto）。
// - 右键菜单（mac menu(for:)，不带图标，键位只有「格式 ›」里那四个写着）看点在哪：点在方框上只有五种状态，点在图上是宽度五档、裁切…、拷贝
//   （NoteEditor.Images），别处是打开链接、任务、任务状态 ›、格式 ›、文字颜色 ›、插入图片… ｜ 剪切、拷贝、粘贴。
using KittyTools.Core.Notes;
using KittyTools.Infrastructure;
using Microsoft.UI.Input;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using Windows.UI.Core;

namespace KittyTools;

internal sealed partial class NoteEditor
{
    private TextBox? _find;

    private static bool Down(VirtualKey key)
        => InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);

    /// <summary>选区碰到的那几行（不含最后一行的换行）：开头、那一段字、选区相对它的位置。</summary>
    private (int Start, string Block, NoteRange Selection) BlockOfSelection()
    {
        var selection = Selection;
        var first = NoteText.Line(_text, selection.Location);
        var last = NoteText.Line(_text, selection.Length > 0 ? Math.Max(selection.End - 1, selection.Location) : selection.Location);
        var end = Math.Max(last.ContentsEnd, first.ContentsEnd);
        return (first.Start, _text[first.Start..end], new NoteRange(selection.Location - first.Start, selection.Length));
    }

    private bool InCodeBlock(int lineStart) => NoteMarkdown.RoleAt(lineStart, _blocks) is not null;

    private void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        // 接下来的右键菜单是键盘叫的：看光标，不看上一次右键点在哪
        _menuAt = null;
        if (_imageDrag is not null && e.Key == VirtualKey.Escape)
        {
            // 正拖着把手：回到原来的大小
            CancelImageDrag();
            e.Handled = true;
            return;
        }

        if (_composing)
        {
            return;
        }

        var control = Down(VirtualKey.Control);
        var shift = Down(VirtualKey.Shift);
        var alt = Down(VirtualKey.Menu);
        // Ctrl+Alt+Shift+V：粘贴为纯文本（PLAN-v26 N1，mac ⌥⇧⌘V）：网页、文稿也不转 Markdown
        if (alt && control && shift && e.Key == VirtualKey.V && !_readOnly)
        {
            e.Handled = true;
            _ = PasteAsync(plain: true);
            return;
        }

        if (alt)
        {
            return;
        }

        // 只读（最近删除）：只认拷贝、查找、关
        if (_readOnly && !(control && e.Key is VirtualKey.C or VirtualKey.Insert or VirtualKey.F or VirtualKey.W) && e.Key != VirtualKey.Escape)
        {
            return;
        }

        // 记下删除键：OnTextChanging 拿它认删的是哪一个字（几张图的 U+FFFC 一样）
        _deleteKey = e.Key is VirtualKey.Back or VirtualKey.Delete && !control ? e.Key : null;
        e.Handled = (e.Key, control, shift) switch
        {
            (VirtualKey.Enter, false, false) => Newline(),
            // Shift+Enter：普通换行（不续列表）；不交给 RichEdit——它插的是软换行 U+000B，存进正文就不是换行了
            (VirtualKey.Enter, false, true) => Do(() => InsertText("\n")),
            (VirtualKey.Tab, false, _) => Indent(shift),
            (VirtualKey.Space, false, false) => Shorthand(),
            (VirtualKey.T, true, false) => ToggleTask(),
            (VirtualKey.B, true, false) => Wrap(NoteMarkdown.Wrap.Bold),
            (VirtualKey.I, true, false) => Wrap(NoteMarkdown.Wrap.Italic),
            (VirtualKey.X, true, true) => Wrap(NoteMarkdown.Wrap.Strike),
            (VirtualKey.E, true, false) => Wrap(NoteMarkdown.Wrap.Code),
            (VirtualKey.Z, true, false) => Do(Undo),
            (VirtualKey.Y, true, false) or (VirtualKey.Z, true, true) => Do(Redo),
            (VirtualKey.F, true, false) => Do(ShowFind),
            (VirtualKey.W, true, false) => Do(() => CloseRequested?.Invoke()),
            (VirtualKey.C, true, false) or (VirtualKey.Insert, true, false) => CopySelection(cut: false),
            (VirtualKey.X, true, false) => CopySelection(cut: true),
            (VirtualKey.Delete, false, true) => CopySelection(cut: true),
            // Esc：查找条开着先关它（同 mac），再按才关便签
            (VirtualKey.Escape, false, false) => Do(() =>
            {
                if (IsFinding)
                {
                    HideFind();
                }
                else
                {
                    CloseRequested?.Invoke();
                }
            }),
            _ => false,
        };
    }

    private static bool Do(Action action)
    {
        action();
        return true;
    }

    private bool Newline()
    {
        var selection = Selection;
        if (selection.Length > 0)
        {
            return false;
        }

        var (start, _, contentsEnd) = NoteText.Line(_text, selection.Location);
        if (InCodeBlock(start) || NoteTasks.Newline(_text[start..contentsEnd], selection.Location - start) is not { } change)
        {
            return false;
        }

        ApplyChange(change, start);
        return true;
    }

    private bool Indent(bool outdent)
    {
        var selection = Selection;
        var (start, _, contentsEnd) = NoteText.Line(_text, selection.Location);
        if (selection.Length == 0 && !InCodeBlock(start) &&
            NoteTasks.Indent(_text[start..contentsEnd], selection.Location - start, outdent) is { } change)
        {
            if (change.Replacements.Count > 0)
            {
                ApplyChange(change, start);
            }

            return true;
        }

        if (outdent)
        {
            // 不是列表行：Shift+Tab 照常（焦点挪到上一个控件）
            return false;
        }

        InsertText("\t");
        return true;
    }

    private bool Shorthand()
    {
        var selection = Selection;
        if (selection.Length > 0)
        {
            return false;
        }

        var (start, _, contentsEnd) = NoteText.Line(_text, selection.Location);
        if (InCodeBlock(start) || NoteTasks.Shorthand(_text[start..contentsEnd], selection.Location - start) is not { } change)
        {
            return false;
        }

        ApplyChange(change, start);
        return true;
    }

    public bool ToggleTask()
    {
        var (start, block, selection) = BlockOfSelection();
        if (InCodeBlock(start) || NoteTasks.Toggle(block, selection) is not { } change)
        {
            SystemSound.Beep();
            return true;
        }

        ApplyChange(change, start);
        AnnounceTask(Selection.Location);
        return true;
    }

    public void SetTaskState(NoteTaskState state)
    {
        var (start, block, selection) = BlockOfSelection();
        if (InCodeBlock(start) || NoteTasks.SetState(state, block, selection) is not { } change)
        {
            SystemSound.Beep();
            return;
        }

        ApplyChange(change, start);
    }

    private bool Wrap(NoteMarkdown.Wrap wrap)
    {
        var (start, block, selection) = BlockOfSelection();
        if (InCodeBlock(start) || NoteMarkdown.Toggle(wrap, block, selection) is not { } change)
        {
            SystemSound.Beep();
            return true;
        }

        ApplyChange(change, start);
        return true;
    }

    /// <summary>格式菜单里的块格式（标题 1–3、引用、无序 / 有序列表，mac NoteTextView 的格式菜单，REVIEW R98）。</summary>
    private void ApplyBlock(NoteMarkdown.BlockFormat format)
    {
        var (start, block, selection) = BlockOfSelection();
        if (InCodeBlock(start) || NoteMarkdown.Block(format, block, selection) is not { } change)
        {
            SystemSound.Beep();
            return;
        }

        ApplyChange(change, start);
    }

    /// <summary>格式菜单「链接」：选中的字包成 [字](地址)（Core NoteMarkdown.Link）。</summary>
    private void ApplyLink()
    {
        var (start, block, selection) = BlockOfSelection();
        if (InCodeBlock(start) || NoteMarkdown.Link(block, selection) is not { } change)
        {
            SystemSound.Beep();
            return;
        }

        ApplyChange(change, start);
    }

    /// <summary>格式菜单「清除格式」：去掉选中那几行的 Markdown 标记（Core NoteMarkdown.Clear）。</summary>
    private void ClearFormat()
    {
        var (start, block, selection) = BlockOfSelection();
        if (InCodeBlock(start) || NoteMarkdown.Clear(block, selection) is not { } change)
        {
            SystemSound.Beep();
            return;
        }

        ApplyChange(change, start);
    }

    /// <summary>格式菜单「代码块」：在块里 = 去掉围栏，空行 = 插三行，别的 = 上下加围栏（Core NoteMarkdown.CodeBlockChange，整篇算）。</summary>
    private void ToggleCodeBlock()
    {
        if (NoteMarkdown.CodeBlockChange(_text, Selection) is not { } change)
        {
            SystemSound.Beep();
            return;
        }

        ApplyChange(change, 0);
    }

    /// <summary>
    /// position 落在的那个链接的地址；不在链接上是 null（按住 Ctrl 点、右键「打开链接」——键盘和读屏也打得开，REVIEW R98）。
    /// 鼠标点的给 at（内容坐标）：要点在字上，行尾、正文下面的空白不算（mac link(at:)）。
    /// </summary>
    private Uri? LinkAt(int position, Windows.Foundation.Point? at = null)
    {
        var (start, _, contentsEnd) = NoteText.Line(_text, position);
        if (InCodeBlock(start))
        {
            return null;
        }

        foreach (var span in NoteStyles.Spans(_text[start..contentsEnd], _markdown))
        {
            if (span.Kind.Tag == NoteStyles.KindTag.Link && span.Kind.Address is { } address &&
                span.Range.Location <= position - start && position - start <= span.Range.End &&
                NoteMarkdown.Url(address) is { } url)
            {
                return at is not { } point || IsOver(new NoteRange(start + span.Range.Location, span.Range.Length), point) ? url : null;
            }
        }

        return null;
    }

    /// <summary>position 挨着的那个任务方框在正文里的位置；没挨着是 null。落点在方框这个字的左右两边都算（RichEdit 给的是最近的字的边界）。</summary>
    private int? BoxAt(int position)
    {
        var (start, _, contentsEnd) = NoteText.Line(_text, position);
        return !InCodeBlock(start) && NoteTasks.Box(_text[start..contentsEnd]) is { } box && position - start - box is 0 or 1
            ? start + box
            : null;
    }

    /// <summary>鼠标点在 at（内容坐标）：四周放宽 4 × 3 落在方框上才算（mac box(at:) 的 boxSlop）；点在方框左边的空白、后面那个字的左半边是放光标。</summary>
    private int? BoxAt(int position, Windows.Foundation.Point at)
        => BoxAt(position) is { } box && IsOver(new NoteRange(box, 1), at, 4, 3) ? box : null;

    /// <summary>自检：第 position 个字的框；点在 at（内容坐标，走鼠标那条路）点中哪个方框、哪个链接。</summary>
    internal Windows.Foundation.Rect? CellForProbe(int position) => CharRect(position);

    internal (int? Box, Uri? Link) HitForProbe(Windows.Foundation.Point at)
    {
        var position = Position(at);
        return (BoxAt(position, at), LinkAt(position, at));
    }

    /// <summary>
    /// at（内容坐标）在不在这一段字上：从第一个字的左边到最后一个字的右边，折了行的中间几行整行都算；四周放宽 dx × dy。
    /// 量不出来的（标记藏着、还没排好）当成在，不因为量不到就点不动。
    /// </summary>
    private bool IsOver(NoteRange range, Windows.Foundation.Point at, double dx = 0, double dy = 0)
    {
        if (CharRect(range.Location) is not { } first || CharRect(range.End - 1) is not { } last)
        {
            return true;
        }

        return at.Y >= first.Y - dy && at.Y <= last.Y + last.Height + dy &&
               (at.Y > first.Y + first.Height + dy || at.X >= first.X - dx) &&
               (at.Y < last.Y - dy || at.X <= last.X + last.Width + dx);
    }

    /// <summary>at 那个方框换成 box（一步撤销，光标和选区不动）；那里已经不是方框、或者本来就是它就不动。</summary>
    private void SetBox(int at, char box)
    {
        if (at < _text.Length && NoteTasks.StateOf(_text[at]) is not null && _text[at] != box)
        {
            ApplyChange(new NoteTasks.Change(new[] { new NoteTasks.Replacement(new NoteRange(at, 1), box.ToString()) }, Selection), 0);
        }
    }

    /// <summary>右键「插入图片…」：选几张图存进图片目录、插在光标那儿（同粘贴图片那条路）。</summary>
    private async Task PickImagesAsync()
    {
        if (Images is not { } store || _box.XamlRoot?.ContentIslandEnvironment is not { } island)
        {
            SystemSound.Beep();
            return;
        }

        // 选图的窗口开着时照样能点别的便签；存大图也要一会儿：插之前核对还是不是这一条（同粘贴图片）
        var noteId = NoteId;
        var start = (_text, Selection);
        var window = island.AppWindowId;
        var picker = new Microsoft.Windows.Storage.Pickers.FileOpenPicker(HiddenWindow.PickerOwner(window));
        foreach (var type in new[] { ".png", ".jpg", ".jpeg", ".gif", ".heic", ".heif", ".bmp", ".tif", ".tiff", ".webp" })
        {
            picker.FileTypeFilter.Add(type);
        }

        var files = await picker.PickMultipleFilesAsync();
        HiddenWindow.AfterPicker(window);
        if (files is null || files.Count == 0)
        {
            return;
        }

        var results = new List<NoteImageStore.StoreResult>();
        foreach (var file in files)
        {
            results.Add(await NoteImageStore.StoreFileAsync(file.Path, store.Directory));
        }

        if (results.FirstOrDefault(result => result.Rejection is not null) is { Rejection: { } rejection })
        {
            NoticeHost.Show(NoteImageRules.NoticeTitle(rejection), NoteImageRules.NoticeDetail(rejection), NoticeTone.Warning);
        }

        var stored = results.Select(result => result.Stored).OfType<NoteImageStore.Stored>().ToList();
        if (stored.Count > 0 && NoteId == noteId)
        {
            InsertImages(stored, start);
        }
    }

    public void SetTextColor(NoteColor? color)
    {
        var (start, block, selection) = BlockOfSelection();
        if (InCodeBlock(start) || NoteMarkdown.ApplyColor(color, block, selection) is not { } change)
        {
            SystemSound.Beep();
            return;
        }

        ApplyChange(change, start);
    }

    // ---- 粘贴 ----

    /// <summary>拷贝 / 剪切（mac writeNoteSelection）：贴回便签图和颜色原样回来；给别的程序的是去掉颜色标记的字，夹着图时另有一份带图的 RTF，
    /// 正好选着一张图时只有那张图（NoteClipboard）。剪切一步撤销。</summary>
    private bool CopySelection(bool cut)
    {
        var selection = Selection;
        if (selection.Length == 0)
        {
            return true;
        }

        if (selection.Length == 1 && SelectedImages() is [var picked])
        {
            _ = CopyImageAsync(_images[picked.Index], cut);
            return true;
        }

        // 剪贴板被别的程序占着时不抛出去（不然在按键处理里就是一个没接住的异常），也不剪
        var stored = SelectedText;
        if (!NoteClipboard.WriteText(stored, NoteRichCopy.Rtf(stored, LoadedPicture)))
        {
            SystemSound.Beep();
            return true;
        }

        if (cut)
        {
            CutSelection(selection);
        }

        return true;
    }

    private void CutSelection(NoteRange selection)
        => ApplyChange(new NoteTasks.Change(
            new[] { new NoteTasks.Replacement(new NoteRange(0, selection.Length), string.Empty) },
            new NoteRange(0, 0)), selection.Location);

    private void OnPaste(object sender, TextControlPasteEventArgs e)
    {
        e.Handled = true;
        _ = PasteAsync();
    }

    /// <summary>剪贴板里同时有图和字、而那段字只是这张图的网址（Core NoteRichPaste.IsImageAddress，mac Paster.isImageWithAddress）。</summary>
    internal static async Task<bool> IsImageWithAddressAsync(DataPackageView content)
    {
        if (!content.Contains(StandardDataFormats.Bitmap) || !content.Contains(StandardDataFormats.Text) ||
            !(content.Contains(StandardDataFormats.WebLink) || content.Contains(StandardDataFormats.Html)))
        {
            return false;
        }

        try
        {
            var link = content.Contains(StandardDataFormats.WebLink) ? (await content.GetWebLinkAsync())?.OriginalString : null;
            var html = content.Contains(StandardDataFormats.Html) ? await content.GetHtmlFormatAsync() : null;
            return NoteRichPaste.IsImageAddress(await content.GetTextAsync(), link, html);
        }
        catch (Exception ex)
        {
            // 读不出来当成普通的字
            Log.Warn($"notes.paste-address-failed {ex.GetType().Name}");
            return false;
        }
    }

    private async Task PasteAsync(bool plain = false)
    {
        try
        {
            if (_readOnly)
            {
                return;
            }

            // 剪贴板给得慢时这一会儿可能换了一条：等完都核对一下，别贴进另一条
            var noteId = NoteId;
            // 先后同 mac：便签里拷的（存的形式）→ 图片文件 → 有字就粘字 → 位图（表格软件复制的单元格同时带字和位图，要的是字；
            // 「复制图片」顺带的网址不算字）。「粘贴为纯文本」有字时只要字
            var content = Clipboard.GetContent();
            if (NoteClipboard.Stored is { } stored && (!plain || !content.Contains(StandardDataFormats.Text)))
            {
                InsertText(stored);
                return;
            }

            var hasText = content.Contains(StandardDataFormats.Text) && !await IsImageWithAddressAsync(content);
            if ((content.Contains(StandardDataFormats.StorageItems) || (!hasText && content.Contains(StandardDataFormats.Bitmap)))
                && await PasteImagesAsync(content))
            {
                return;
            }

            if (!hasText || NoteId != noteId)
            {
                return;
            }

            // 网页、文稿（剪贴板里带 HTML）：Markdown 开着、不在代码块里时转成 Markdown 粘进来（PLAN-v26 N1，Core/Notes/NoteRichPaste）；
            // 一个标记都没转出来照常粘纯文本
            if (!plain && _markdown && content.Contains(StandardDataFormats.Html) && !InCodeBlock(NoteText.Line(_text, Selection.Location).Start))
            {
                var html = await content.GetHtmlFormatAsync();
                if (NoteId != noteId)
                {
                    return;
                }

                if (!string.IsNullOrEmpty(html) && NoteRichPaste.Markdown(NoteRichPaste.Fragment(html)) is { } markdown)
                {
                    var at = Selection;
                    char? previous = at.Location > 0 ? _text[at.Location - 1] : null;
                    char? next = at.End < _text.Length ? _text[at.End] : null;
                    InsertText(NoteRichPaste.Fitting(markdown, previous, next));
                    return;
                }
            }

            var text = await content.GetTextAsync();
            if (NoteId != noteId)
            {
                return;
            }

            if (string.IsNullOrEmpty(text))
            {
                if (content.Contains(StandardDataFormats.Bitmap))
                {
                    await PasteImagesAsync(content);
                }

                return;
            }

            var selection = Selection;
            if (selection.Length > 0 && _markdown && !_text.AsSpan(selection.Location, selection.Length).Contains(ObjectChar))
            {
                var (start, _, contentsEnd) = NoteText.Line(_text, selection.Location);
                if (!InCodeBlock(start) && selection.End <= contentsEnd &&
                    NoteMarkdown.LinkPaste(text, _text[start..contentsEnd], new NoteRange(selection.Location - start, selection.Length)) is { } link)
                {
                    ApplyChange(link, start);
                    return;
                }
            }

            InsertText(text);
        }
        catch (Exception ex)
        {
            Log.Warn($"notes.paste-failed {ex.GetType().Name}");
        }
    }

    // ---- 点击 ----

    private ScrollViewer? _scroller;

    /// <summary>相对 RichEditBox 的点 → GetRangeFromPoint(ClientCoordinates) 要的点。Windows 核验（第 4 批第 7 条）：ClientCoordinates 的原点
    /// 是正文第一个字（在内边距里面），而且是整篇的坐标（滚了 500 之后第一个字的 y 还是 0）——就是 RichEditBox 里那个 ScrollViewer 的内容的坐标。</summary>
    internal Windows.Foundation.Point TextPoint(Windows.Foundation.Point inBox)
    {
        _scroller ??= FindScroller(_box);
        if (_scroller is { Content: UIElement content })
        {
            return _box.TransformToVisual(content).TransformPoint(inBox);
        }

        return new Windows.Foundation.Point(inBox.X - _box.Padding.Left - _box.BorderThickness.Left, inBox.Y - _box.Padding.Top - _box.BorderThickness.Top);
    }

    private static ScrollViewer? FindScroller(DependencyObject parent)
    {
        for (var index = 0; index < Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(parent, index);
            if (child is ScrollViewer scroller)
            {
                return scroller;
            }

            if (FindScroller(child) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>右键按下时点着的方框、图、链接（都不是就全空）。菜单打开之前 RichEdit 会挪选区、字会跟着动，按下的那一刻就认；null = 不是鼠标叫的菜单。</summary>
    private (int? Box, int? Image, Uri? Link)? _menuAt;

    private void OnPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        // 上一次右键没出成菜单的话，那个位置不算数了（手指长按叫的菜单也走到这里）
        _menuAt = null;
        var press = e.GetCurrentPoint(_box);
        if (!press.Properties.IsLeftButtonPressed && !press.Properties.IsRightButtonPressed)
        {
            return;
        }

        int position;
        Windows.Foundation.Point point;
        try
        {
            point = TextPoint(press.Position);
            position = Position(point);
            if (press.Properties.IsRightButtonPressed)
            {
                _menuAt = (BoxAt(position, point), ImageAt(point), LinkAt(position, point));
                return;
            }
        }
        catch
        {
            return;
        }

        // 组字没确认时不翻（mac hasMarkedText）：这一下当成点在字上，由正文框收掉组字
        if (!_composing && BoxAt(position, point) is { } box)
        {
            FlipBox(box);
            e.Handled = true;
            return;
        }

        if (Down(VirtualKey.Control) && LinkAt(position, point) is { } url)
        {
            _ = Windows.System.Launcher.LaunchUriAsync(url);
            e.Handled = true;
        }
    }

    /// <summary>点了方框：待办 ↔ 完成，方框弹一下、完成的对勾画出来（mac 0.11.0 手感 G3，NoteEditor.TaskPop.cs）；读屏念新的状态。</summary>
    private void FlipBox(int box)
    {
        var flipped = NoteTasks.Flipped(_text[box]);
        SetBox(box, flipped);
        PopTaskBox(box, flipped);
        AnnounceTask(box);
    }

    // ---- 右键菜单 ----

    private MenuFlyout BuildContextMenu()
    {
        var menu = new MenuFlyout();
        menu.Opening += (_, _) =>
        {
            menu.Items.Clear();
            var (at, selection) = (_menuAt, Selection);
            _menuAt = null;
            if (_readOnly)
            {
                Add(menu.Items, T("拷贝"), () => CopySelection(cut: false), selection.Length > 0);
                return;
            }

            // 点在方框上：只有五种状态，选了就改这一行
            if (!_composing && at?.Box is { } box && box < _text.Length && NoteTasks.StateOf(_text[box]) is not null)
            {
                AddStates(menu.Items, NoteTasks.StateOf(_text[box]), state => SetBox(box, NoteTasks.Character(state)));
                return;
            }

            // 点在图上（键盘叫的：正好选着一张图）：只有图片自己的小菜单
            var image = at is { } pressed ? pressed.Image
                : selection.Length == 1 && _text[selection.Location] == ObjectChar ? selection.Location : (int?)null;
            if (!_composing && image is { } picture && AddImageItems(menu.Items, picture))
            {
                return;
            }

            if ((at is { } mouse ? mouse.Link : LinkAt(selection.Location)) is { } link)
            {
                Add(menu.Items, T("打开链接"), () => _ = Windows.System.Launcher.LaunchUriAsync(link));
            }

            var (_, block, local) = BlockOfSelection();
            var spot = NoteMarkdown.CodeSpotOf(_text, selection);
            var inCode = spot != NoteMarkdown.CodeSpot.Outside;
            Add(menu.Items, NotesWindowRules.TaskTitle, () => ToggleTask());
            var tasks = new MenuFlyoutSubItem { Text = T("任务状态"), IsEnabled = !inCode };
            AddStates(tasks.Items, NoteTasks.StateIn(block, local), SetTaskState);
            menu.Items.Add(tasks);

            // 格式（mac formatItem）：粗体、斜体、删除线、代码、链接 ｜ 标题 1–3、引用、无序列表、有序列表、代码块 ｜ 清除格式。已经是的打勾
            // （代码、链接不打）；在代码块里只留「代码块」（拿掉围栏）
            var format = new MenuFlyoutSubItem { Text = T("格式") };
            foreach (var (wrap, key) in new[]
                     {
                         (NoteMarkdown.Wrap.Bold, "Ctrl+B"),
                         (NoteMarkdown.Wrap.Italic, "Ctrl+I"),
                         (NoteMarkdown.Wrap.Strike, "Ctrl+Shift+X"),
                         (NoteMarkdown.Wrap.Code, "Ctrl+E"),
                     })
            {
                Add(format.Items, NoteMarkdown.Title(wrap), () => Wrap(wrap), !inCode,
                    wrap != NoteMarkdown.Wrap.Code && NoteMarkdown.IsFormatted(wrap, block, local) == true, key);
            }

            Add(format.Items, T("链接"), ApplyLink, !inCode && !NoteMarkdown.CrossesLines(block, local));
            format.Items.Add(new MenuFlyoutSeparator());
            foreach (var style in new[]
                     {
                         NoteMarkdown.BlockFormat.Heading(1),
                         NoteMarkdown.BlockFormat.Heading(2),
                         NoteMarkdown.BlockFormat.Heading(3),
                         NoteMarkdown.BlockFormat.Quote,
                         NoteMarkdown.BlockFormat.Bullet,
                         NoteMarkdown.BlockFormat.Ordered,
                     })
            {
                Add(format.Items, NoteMarkdown.Title(style), () => ApplyBlock(style), !inCode, NoteMarkdown.BlockIsOn(style, block, local) == true);
            }

            Add(format.Items, T("代码块"), ToggleCodeBlock, spot != NoteMarkdown.CodeSpot.Straddles, spot == NoteMarkdown.CodeSpot.Inside);
            format.Items.Add(new MenuFlyoutSeparator());
            Add(format.Items, T("清除格式"), ClearFormat, !inCode && selection.Length > 0);
            menu.Items.Add(format);

            var colors = new MenuFlyoutSubItem { Text = T("文字颜色"), IsEnabled = !inCode && selection.Length > 0 };
            var (mixed, current) = NoteMarkdown.ColorIn(block, local);
            foreach (var color in NoteColors.All)
            {
                Add(colors.Items, NoteColors.Title(color), () => SetTextColor(color), isChecked: !mixed && current == color).Icon = new PathIcon
                {
                    Data = new Microsoft.UI.Xaml.Media.EllipseGeometry
                    {
                        Center = new Windows.Foundation.Point(8, 8), RadiusX = 6, RadiusY = 6,
                    },
                    Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Rgb(_dark ? NoteColors.Dark(color) : NoteColors.Light(color))),
                };
            }

            colors.Items.Add(new MenuFlyoutSeparator());
            Add(colors.Items, T("默认颜色"), () => SetTextColor(null), isChecked: !mixed && current is null && selection.Length > 0);
            menu.Items.Add(colors);

            Add(menu.Items, T("插入图片…"), () => _ = PickImagesAsync(), Images is not null);
            menu.Items.Add(new MenuFlyoutSeparator());
            Add(menu.Items, T("剪切"), () => CopySelection(cut: true), selection.Length > 0);
            Add(menu.Items, T("拷贝"), () => CopySelection(cut: false), selection.Length > 0);
            // 剪贴板里有字、有图（位图、文件）才点得动（mac validateUserInterfaceItem）
            bool hasText = Windows.Win32.PInvoke.IsClipboardFormatAvailable(13 /* CF_UNICODETEXT */);
            Add(menu.Items, T("粘贴"), () => _ = PasteAsync(), hasText ||
                Windows.Win32.PInvoke.IsClipboardFormatAvailable(8 /* CF_DIB */) || Windows.Win32.PInvoke.IsClipboardFormatAvailable(15 /* CF_HDROP */));
            Add(menu.Items, T("粘贴为纯文本"), () => _ = PasteAsync(plain: true), hasText);
        };
        return menu;
    }

    /// <summary>五种任务状态，现在那种打勾。</summary>
    private static void AddStates(IList<MenuFlyoutItemBase> items, NoteTaskState? current, Action<NoteTaskState> pick)
    {
        foreach (var state in NoteTasks.AllStates)
        {
            Add(items, NoteTasks.Title(state), () => pick(state), isChecked: state == current);
        }
    }

    private static MenuFlyoutItem Add(
        IList<MenuFlyoutItemBase> items, string text, Action action, bool enabled = true, bool isChecked = false, string? key = null)
    {
        var item = isChecked ? new ToggleMenuFlyoutItem { IsChecked = true } : new MenuFlyoutItem();
        item.Text = text;
        item.IsEnabled = enabled;
        item.KeyboardAcceleratorTextOverride = key ?? string.Empty;
        item.Click += (_, _) => action();
        items.Add(item);
        return item;
    }

    // ---- 查找 ----

    public void ShowFind()
    {
        if (_find is null)
        {
            _find = new TextBox
            {
                PlaceholderText = T("在这条便签里查找"),
                Margin = new Thickness(12, 8, 12, 0),
            };
            _find.KeyDown += (_, e) =>
            {
                if (e.Key == VirtualKey.Enter)
                {
                    FindNext(backwards: Down(VirtualKey.Shift));
                    e.Handled = true;
                }
                else if (e.Key == VirtualKey.Escape)
                {
                    HideFind();
                    e.Handled = true;
                }
            };
            _find.TextChanged += (_, _) => FindNext(backwards: false, fromSelectionStart: true);
            _root.Children.Add(_find);
        }

        _find.Visibility = Visibility.Visible;
        var selected = Selection;
        if (selected.Length is > 0 and < 200)
        {
            _find.Text = _text.Substring(selected.Location, selected.Length);
        }

        _find.Focus(FocusState.Programmatic);
        _find.SelectAll();
    }

    public void HideFind()
    {
        if (_find is not null)
        {
            _find.Visibility = Visibility.Collapsed;
        }

        Focus();
    }

    /// <summary>查找条开着吗（Esc 先关它，外面据此决定 Esc 收不收这条便签）。</summary>
    public bool IsFinding => _find is { Visibility: Visibility.Visible };

    private void FindNext(bool backwards, bool fromSelectionStart = false)
    {
        var query = _find?.Text ?? string.Empty;
        if (query.Length == 0)
        {
            return;
        }

        var selection = Selection;
        int found;
        if (backwards)
        {
            var before = Math.Max(selection.Location - 1, 0);
            found = before > 0 ? _text.LastIndexOf(query, before, StringComparison.CurrentCultureIgnoreCase) : -1;
            if (found < 0)
            {
                found = _text.LastIndexOf(query, StringComparison.CurrentCultureIgnoreCase);
            }
        }
        else
        {
            var from = fromSelectionStart ? selection.Location : selection.End;
            found = from < _text.Length ? _text.IndexOf(query, from, StringComparison.CurrentCultureIgnoreCase) : -1;
            if (found < 0)
            {
                found = _text.IndexOf(query, StringComparison.CurrentCultureIgnoreCase);
            }
        }

        if (found < 0)
        {
            SystemSound.Beep();
            return;
        }

        SetSelection(new NoteRange(found, query.Length));
        _box.Document.Selection.ScrollIntoView(PointOptions.None);
    }

    /// <summary>标着的搜索命中和标之前的选区：正文没拿着焦点时标的才记。</summary>
    private (NoteRange Hit, NoteRange Before)? _revealed;

    /// <summary>
    /// 从搜索结果打开这条（mac revealMatch）：正文里第一处命中滚进来、标出来，不拿焦点；在编辑器现在的字上现找。
    /// mac 闪系统的查找高亮、正文没拿着焦点就不动选区；RichEdit 没有不动选区的高亮，这里标的就是选区（没焦点时照样画着），
    /// 原来的选区记下来，正文拿到焦点时放回去——不然 Tab 进正文一打字就把命中的那几个字换掉了。
    /// </summary>
    public void RevealMatch(string query)
    {
        if (NoteBook.FirstMatch(query, _text) is not { } hit)
        {
            return;
        }

        var before = Selection;
        SetSelection(hit);
        _box.Document.Selection.ScrollIntoView(PointOptions.None);
        _revealed = HasFocus ? null : (hit, before);
    }

    /// <summary>正文拿到焦点：标着的命中还原样选着就换回标之前的选区（点进来的光标已经放在点的地方，不动它）。</summary>
    private void PutBackSelection()
    {
        if (_revealed is { } shown && Selection == shown.Hit)
        {
            SetSelection(shown.Before);
        }

        _revealed = null;
    }

    // ---- 图片 ----

    /// <summary>粘贴里有图（第 7 批：存进图片目录再插进正文）；这一批还没有，返回 false 照文字粘。</summary>
    private partial Task<bool> PasteImagesAsync(DataPackageView content);

    /// <summary>把正文里占位的 U+FFFC 一张张换成图（从图片目录读；读不到的留着空位）。</summary>
    private partial Task LoadImagesAsync();
}
