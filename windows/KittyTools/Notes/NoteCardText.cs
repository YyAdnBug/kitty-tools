// 便签墙卡片上那段字（mac NoteWallCard.make + CardText）：标题之后的开头几行，样式和正文编辑器同一份（Core 的 NoteWall.CardLines：
// 藏着的标记和围栏行已经删掉）——任务方框、做完的划线变淡、几级标题、粗体斜体删除线、行内代码、链接的下划线、引用、文字颜色；
// 代码块里的行用等宽字、垫代码的底。行距是「标准」那一档，段前段后、缩进同正文；引用左边的竖线、代码块的圆角底不画（同 mac，一眼看个大概）。
// 连着的普通行排在一个 TextBlock 里；标题、引用、有行内代码的行各一个（要自己的边距 / 底色），任务行是 RichTextBlock（方框嵌在字里）。
using KittyTools.Core.Notes;
using KittyTools.Infrastructure;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace KittyTools;

internal sealed class NoteCardText
{
    /// <summary>大写字母高是字号的几成（Segoe UI；同 NoteEditor.Decor）。</summary>
    private const double CapHeightRatio = 0.7;

    private readonly NotePaper _paper;
    private readonly bool _dark;
    private readonly bool _contrast;

    /// <summary>等宽字（同正文编辑器）。</summary>
    private readonly FontFamily _mono = new(Core.WindowsVersions.FontFor("Cascadia Mono"));

    private readonly SolidColorBrush _ink;

    private NoteCardText(NotePaper paper, bool dark, bool contrast)
    {
        (_paper, _dark, _contrast) = (paper, dark, contrast);
        _ink = new SolidColorBrush(Rgb(paper.Tone(dark).Ink));
    }

    /// <summary>排好的那一块（宽 = 卡片上字的宽）；没有字给 null。</summary>
    public static StackPanel? Body(Note note, NotePaper paper, bool dark, bool contrast, bool markdown)
    {
        var lines = NoteWall.CardLines(note, markdown);
        return lines.Count == 0 ? null : new NoteCardText(paper, dark, contrast).Build(lines);
    }

    /// <summary>最近删除里的卡片：原文（令牌换成「[图片]」），不加样式。没有字给 null。</summary>
    public static StackPanel? Deleted(Note note, NotePaper paper, bool dark)
    {
        if (NoteImages.Display(note.Body) is not { Length: > 0 } text)
        {
            return null;
        }

        var block = new NoteCardText(paper, dark, contrast: false).Block(NoteWall.BodySize);
        block.Text = text;
        return new StackPanel { Width = NoteWall.TextWidth, Children = { block } };
    }

    private StackPanel Build(List<NoteWall.CardLine> lines)
    {
        var panel = new StackPanel { Width = NoteWall.TextWidth };
        var bodyLine = NoteStyles.LineHeight(NoteWall.BodySize, NoteSpacing.Standard);
        TextBlock? plain = null;
        TextBlock? code = null;
        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            if (line.Shape.Kind == NoteStyles.ShapeKind.Code)
            {
                plain = null;
                if (code is null)
                {
                    code = Block(NoteStyles.CodeSize(NoteWall.BodySize));
                    code.FontFamily = _mono;
                    panel.Children.Add(new Border { Background = CodeFill(), Child = code });
                }
                else
                {
                    code.Inlines.Add(new LineBreak());
                }

                code.Inlines.Add(new Run { Text = line.Text });
                continue;
            }

            code = null;
            if (line.Shape.Kind == NoteStyles.ShapeKind.Plain && line.Runs.All(run => run.Look is { IsCode: false, BoxState: null }))
            {
                if (plain is null)
                {
                    plain = Block(NoteWall.BodySize);
                    panel.Children.Add(plain);
                }
                else
                {
                    plain.Inlines.Add(new LineBreak());
                }

                Fill(plain.Inlines, line, NoteWall.BodySize);
                continue;
            }

            plain = null;
            var size = line.Shape.Kind == NoteStyles.ShapeKind.Heading ? NoteStyles.HeadingSize(line.Shape.Level, NoteWall.BodySize) : NoteWall.BodySize;
            var (before, after) = NoteStyles.ParagraphSpacing(
                line.Shape, index == 0 || lines[index - 1].Shape.Kind != line.Shape.Kind,
                index + 1 == lines.Count || lines[index + 1].Shape.Kind != line.Shape.Kind, bodyLine);
            // 第一行的段前、最后一行的段后不算进高里（TextKit 量的也不算）
            var margin = new Thickness(
                line.Shape.Kind == NoteStyles.ShapeKind.Quote ? NoteStyles.QuoteIndent : 0, index == 0 ? 0 : before, 0, index + 1 == lines.Count ? 0 : after);
            // ponytail: 任务行里的行内代码没有底色（RichTextBlock 的 TextHighlighter 按整块里的位置数，嵌着的方框占几个没有文档写明）
            if (line.Runs.Any(run => run.Look.BoxState is not null))
            {
                var paragraph = new Paragraph();
                Fill(paragraph.Inlines, line, size);
                panel.Children.Add(new RichTextBlock
                {
                    FontSize = size,
                    LineHeight = NoteStyles.LineHeight(size, NoteSpacing.Standard),
                    TextWrapping = TextWrapping.Wrap,
                    IsTextSelectionEnabled = false,
                    Foreground = _ink,
                    Margin = margin,
                    Blocks = { paragraph },
                });
                continue;
            }

            var block = Block(size);
            block.Margin = margin;
            Fill(block.Inlines, line, size);
            foreach (var run in line.Runs.Where(run => run.Look.IsCode))
            {
                block.TextHighlighters.Add(new TextHighlighter
                {
                    Background = CodeFill(),
                    Foreground = new SolidColorBrush(InkOf(run.Look)),
                    Ranges = { new TextRange { StartIndex = run.Range.Location, Length = run.Range.Length } },
                });
            }

            panel.Children.Add(block);
        }

        return panel;
    }

    /// <summary>一行的字一段段加进去（没有样子的那些段照这一行的底子）。</summary>
    private void Fill(InlineCollection inlines, NoteWall.CardLine line, double size)
    {
        var at = 0;
        foreach (var run in line.Runs)
        {
            Add(at, run.Range.Location, default);
            Add(run.Range.Location, run.Range.End, run.Look);
            at = run.Range.End;
        }

        Add(at, line.Text.Length, default);

        void Add(int from, int to, NoteStyles.Look look)
        {
            if (to <= from)
            {
                return;
            }

            if (look.BoxState is { } state)
            {
                inlines.Add(Box(state));
                return;
            }

            var part = new Run { Text = line.Text[from..to] };
            // 字色只在和底子不一样时写
            if (look != default)
            {
                part.Foreground = new SolidColorBrush(InkOf(look));
            }

            if (look.Heading > 0 || look.IsBold)
            {
                part.FontWeight = FontWeights.Bold;
            }

            if (look.IsItalic)
            {
                part.FontStyle = Windows.UI.Text.FontStyle.Italic;
            }

            if (look.IsCode)
            {
                part.FontFamily = _mono;
                part.FontSize = NoteStyles.CodeSize(size);
            }

            part.TextDecorations = (look.IsDone || look.IsStruck ? Windows.UI.Text.TextDecorations.Strikethrough : Windows.UI.Text.TextDecorations.None)
                                   | (look.Link is not null ? Windows.UI.Text.TextDecorations.Underline : Windows.UI.Text.TextDecorations.None);
            inlines.Add(part);
        }
    }

    /// <summary>嵌在字里的任务方框：占的宽同方框那个字（字号 × BoxScale），底边从基线往下挪到 NoteStyles.TaskBoxGeometry 给的位置。</summary>
    private InlineUIContainer Box(NoteTaskState state)
    {
        const double size = NoteWall.BodySize;
        var box = NoteStyles.TaskBoxGeometry(size, 0, size * NoteStyles.BoxScale, 0, size * CapHeightRatio, 1);
        var (view, _) = NoteTaskBox.Create(state, box, _paper, _dark, _contrast);
        view.HorizontalAlignment = HorizontalAlignment.Center;
        view.RenderTransform = new TranslateTransform { Y = box.Rect.Bottom };
        return new InlineUIContainer { Child = new Grid { Width = size * NoteStyles.BoxScale, Height = box.Rect.Height, Children = { view } } };
    }

    /// <summary>一段字的颜色（mac NoteStyles.attributes 的几档）：行内代码是墨（做完的任务里变淡），做完的、列表符号变淡，引用是次要的墨，
    /// 上了色的用那个颜色（跟着变淡）。</summary>
    private Color InkOf(NoteStyles.Look look)
    {
        if (look.IsCode)
        {
            return Shade(look.IsDone ? _paper.FadedInk(_dark, _contrast) : new NoteShade(_paper.Tone(_dark).Ink, 1));
        }

        var faded = look.IsDone || look.IsBullet;
        return look.Color is { } color
            ? Shade(NotePaper.TextColor(color, _dark, faded, _contrast))
            : Shade(faded ? _paper.FadedInk(_dark, _contrast) : look.IsQuote ? _paper.SecondaryInk(_dark, _contrast) : new NoteShade(_paper.Tone(_dark).Ink, 1));
    }

    private SolidColorBrush CodeFill() => new(Shade(_paper.CodeFill(_dark)));

    /// <summary>一段字：行距是正文编辑器「标准」那一档（同 mac）。</summary>
    private TextBlock Block(double size) => new()
    {
        FontSize = size,
        LineHeight = NoteStyles.LineHeight(size, NoteSpacing.Standard),
        TextWrapping = TextWrapping.Wrap,
        Foreground = _ink,
    };

    private Color Shade(NoteShade shade) => Rgb(NotePaper.Mix(shade.Rgb, _paper.Tone(_dark).Paper, shade.Opacity));

    private static Color Rgb(int rgb) => Color.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
}
