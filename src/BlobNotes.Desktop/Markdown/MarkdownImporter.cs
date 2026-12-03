using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using Markdig;
using Markdig.Extensions.Tables;
using Markdig.Extensions.TaskLists;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using MdBlock = Markdig.Syntax.Block;
using WBlock = System.Windows.Documents.Block;
using WInline = System.Windows.Documents.Inline;
using WList = System.Windows.Documents.List;
using WTable = System.Windows.Documents.Table;

namespace BlobNotes.Desktop.Markdown;

public sealed class MarkdownImporter
{
    public static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UsePreciseSourceLocation()
        .UsePipeTables()
        .UseTaskLists()
        .UseAutoLinks()
        .UseEmphasisExtras(Markdig.Extensions.EmphasisExtras.EmphasisExtraOptions.Strikethrough)
        .Build();

    private readonly string? _baseFolder;
    private readonly bool _loadImages;
    private string _source = "";

    public MarkdownImporter(string? baseFolder, bool loadImages = true)
    {
        _baseFolder = baseFolder;
        _loadImages = loadImages;
    }

    private readonly record struct Fmt(bool Bold, bool Italic, bool Strike, bool Code);

    /// <summary>
    /// Converts a Markdown body into top-level FlowDocument blocks. Every top-level block remembers
    /// its exact source text so that unchanged blocks can be written back byte for byte.
    /// </summary>
    public List<WBlock> Import(string body, out string prefix, int indexOffset = 0)
    {
        _source = body;
        var document = Markdig.Markdown.Parse(body, Pipeline);
        var result = new List<WBlock>();
        // Markdig moves link reference definitions into a group outside the normal block order.
        // Each definition becomes its own verbatim block at its source position.
        var topLevel = document
            .SelectMany(b => b is LinkReferenceDefinitionGroup group ? group.Cast<MdBlock>() : [b])
            .OrderBy(b => b.Span.Start)
            .ToList();

        var starts = topLevel.Select(b => LineStart(b.Span.Start)).ToList();
        prefix = topLevel.Count > 0 ? body[..starts[0]] : body;

        for (int i = 0; i < topLevel.Count; i++)
        {
            var block = ConvertBlock(topLevel[i]);
            int end = i + 1 < topLevel.Count ? Math.Max(starts[i + 1], starts[i]) : body.Length;
            Md.SetSourceChunk(block, body[starts[i]..end]);
            Md.SetOriginalIndex(block, indexOffset + i);
            Md.SetRegen(block, MarkdownExporter.ExportBlock(block));
            result.Add(block);
        }

        return result;
    }

    private int LineStart(int pos)
    {
        pos = Math.Clamp(pos, 0, _source.Length);
        int nl = pos == 0 ? -1 : _source.LastIndexOf('\n', pos - 1);
        return nl + 1;
    }

    private string SourceOf(MdBlock block)
    {
        int start = LineStart(block.Span.Start);
        int end = Math.Min(block.Span.End + 1, _source.Length);
        return end > start ? _source[start..end].TrimEnd('\n') : "";
    }

    private WBlock ConvertBlock(MdBlock block)
    {
        switch (block)
        {
            case HeadingBlock heading:
            {
                var p = new Paragraph();
                AddInlines(p.Inlines, heading.Inline, default);
                Styles.ApplyHeading(p, heading.Level);
                return p;
            }
            case ParagraphBlock paragraph:
            {
                var p = new Paragraph();
                AddInlines(p.Inlines, paragraph.Inline, default);
                return p;
            }
            case ListBlock list:
                return ConvertList(list);
            case QuoteBlock quote:
            {
                var section = new Section();
                Styles.ApplyQuote(section);
                foreach (var child in quote)
                    section.Blocks.Add(ConvertBlock(child));
                if (section.Blocks.Count == 0)
                    section.Blocks.Add(new Paragraph());
                return section;
            }
            case FencedCodeBlock fenced:
            {
                var p = CodeParagraph(fenced.Lines.ToString());
                string fence = new(fenced.FencedChar, Math.Max(3, fenced.OpeningFencedCharCount));
                string info = (fenced.Info ?? "") + (string.IsNullOrEmpty(fenced.Arguments) ? "" : " " + fenced.Arguments);
                Styles.ApplyCode(p, info, fence);
                return p;
            }
            case CodeBlock code:
            {
                var p = CodeParagraph(code.Lines.ToString());
                Styles.ApplyCode(p, "", "```");
                return p;
            }
            case ThematicBreakBlock:
                return CreateRule();
            case Markdig.Extensions.Tables.Table table:
                return ConvertTable(table);
            default:
            {
                var p = CodeParagraph(SourceOf(block));
                Styles.ApplyRaw(p);
                return p;
            }
        }
    }

    public static BlockUIContainer CreateRule()
    {
        var rule = new BlockUIContainer(Embedded.Host(Embedded.RuleVisual()));
        Md.SetKind(rule, BlockKind.Rule);
        return rule;
    }

    private static Paragraph CodeParagraph(string text)
    {
        var p = new Paragraph();
        var lines = text.Replace("\r\n", "\n").Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            if (i > 0)
                p.Inlines.Add(new LineBreak());
            if (lines[i].Length > 0)
                p.Inlines.Add(new Run(lines[i]));
        }
        return p;
    }

    private WList ConvertList(ListBlock list)
    {
        var result = new WList { Margin = new Thickness(0, 2, 0, 2), Padding = new Thickness(24, 0, 0, 0) };
        if (list.IsOrdered)
        {
            result.MarkerStyle = TextMarkerStyle.Decimal;
            if (int.TryParse(list.OrderedStart, out int start))
                result.StartIndex = Math.Max(1, start);
            Md.SetOrderedDelimiter(result, list.OrderedDelimiter.ToString());
        }
        else
        {
            result.MarkerStyle = TextMarkerStyle.Disc;
            Md.SetListBullet(result, list.BulletType.ToString());
        }
        Md.SetIsLoose(result, list.IsLoose);

        foreach (var child in list)
        {
            var item = new ListItem();
            if (child is ListItemBlock itemBlock)
            {
                foreach (var inner in itemBlock)
                    item.Blocks.Add(ConvertBlock(inner));
            }
            if (item.Blocks.Count == 0)
                item.Blocks.Add(new Paragraph());
            result.ListItems.Add(item);
        }

        // Pure task lists show only their checkboxes (like Obsidian/Notion); the Markdown bullet is kept via Md.ListBullet.
        if (!list.IsOrdered && result.ListItems.All(i => i.Blocks.FirstBlock is Paragraph { Inlines.FirstInline: Run { Text: { Length: > 0 } t } } && Md.IsTaskGlyph(t[0])))
        {
            result.MarkerStyle = TextMarkerStyle.None;
            result.Padding = new Thickness(4, 0, 0, 0);
        }
        return result;
    }

    private WTable ConvertTable(Markdig.Extensions.Tables.Table table)
    {
        var result = new WTable { CellSpacing = 0, BorderBrush = Styles.TableBorder, BorderThickness = new Thickness(1, 1, 0, 0), Margin = new Thickness(0, 6, 0, 10) };
        int columns = table.ColumnDefinitions.Count;
        Md.SetColumnAlign(result, string.Join(",", table.ColumnDefinitions.Select(c => c.Alignment switch
        {
            TableColumnAlign.Left => "l",
            TableColumnAlign.Center => "c",
            TableColumnAlign.Right => "r",
            _ => "n",
        })));
        for (int i = 0; i < columns; i++)
            result.Columns.Add(new TableColumn());

        var group = new TableRowGroup();
        foreach (var rowBlock in table.OfType<Markdig.Extensions.Tables.TableRow>())
        {
            var row = new System.Windows.Documents.TableRow();
            if (rowBlock.IsHeader)
            {
                row.FontWeight = FontWeights.Bold;
                row.Background = Styles.CodeBackground;
            }
            foreach (var cellBlock in rowBlock.OfType<Markdig.Extensions.Tables.TableCell>())
            {
                var cell = new System.Windows.Documents.TableCell { BorderBrush = Styles.TableBorder, BorderThickness = new Thickness(0, 0, 1, 1), Padding = new Thickness(10, 4, 10, 4) };
                var p = new Paragraph();
                foreach (var inner in cellBlock.OfType<ParagraphBlock>())
                    AddInlines(p.Inlines, inner.Inline, default);
                cell.Blocks.Add(p);
                row.Cells.Add(cell);
            }
            while (row.Cells.Count < columns)
                row.Cells.Add(new System.Windows.Documents.TableCell(new Paragraph()) { BorderBrush = Styles.TableBorder, BorderThickness = new Thickness(0, 0, 1, 1), Padding = new Thickness(10, 4, 10, 4) });
            group.Rows.Add(row);
        }
        result.RowGroups.Add(group);
        return result;
    }

    private void AddInlines(InlineCollection target, ContainerInline? container, Fmt fmt)
    {
        if (container == null)
            return;
        foreach (var inline in container)
            AddInline(target, inline, fmt);
    }

    private void AddInline(InlineCollection target, Markdig.Syntax.Inlines.Inline inline, Fmt fmt)
    {
        switch (inline)
        {
            case LiteralInline literal:
                target.Add(Formatted(literal.Content.ToString(), fmt));
                break;
            case HtmlEntityInline entity:
                target.Add(Formatted(entity.Transcoded.ToString(), fmt));
                break;
            case TaskList task:
                target.Add(new Run((task.Checked ? Md.TaskDone : Md.TaskOpen).ToString()));
                break;
            case CodeInline code:
                target.Add(Formatted(code.Content, fmt with { Code = true }));
                break;
            case EmphasisInline emphasis:
            {
                var inner = fmt;
                if (emphasis.DelimiterChar == '~')
                    inner = inner with { Strike = true };
                else if (emphasis.DelimiterCount >= 2)
                    inner = inner with { Bold = true };
                else
                    inner = inner with { Italic = true };
                AddInlines(target, emphasis, inner);
                break;
            }
            case LineBreakInline lineBreak:
            {
                var br = new LineBreak();
                if (lineBreak.IsHard)
                    Md.SetHardBreak(br, lineBreak.IsBackslash ? "\\" : "  ");
                target.Add(br);
                break;
            }
            case LinkInline { IsImage: true } image:
            {
                var container = ImageFactory.Create(image.Url ?? "", PlainText(image), _baseFolder, _loadImages);
                Md.SetLinkTitle(container, string.IsNullOrEmpty(image.Title) ? null : image.Title);
                target.Add(container);
                break;
            }
            case LinkInline link:
            {
                var hyperlink = CreateHyperlink(link.Url ?? "", link.IsAutoLink ? "bare" : "inline");
                Md.SetLinkTitle(hyperlink, string.IsNullOrEmpty(link.Title) ? null : link.Title);
                AddInlines(hyperlink.Inlines, link, fmt);
                target.Add(hyperlink);
                break;
            }
            case AutolinkInline autolink:
            {
                var hyperlink = CreateHyperlink(autolink.Url, "angle");
                hyperlink.Inlines.Add(new Run(autolink.Url));
                target.Add(hyperlink);
                break;
            }
            case ContainerInline nested:
                AddInlines(target, nested, fmt);
                break;
            default:
            {
                var raw = new Run(InlineSource(inline));
                Md.SetRawInline(raw, true);
                raw.Foreground = Styles.RawForeground;
                target.Add(raw);
                break;
            }
        }
    }

    public static Hyperlink CreateHyperlink(string url, string kind)
    {
        var hyperlink = new Hyperlink();
        Md.SetLinkUrl(hyperlink, url);
        Md.SetLinkKind(hyperlink, kind);
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
            hyperlink.NavigateUri = uri;
        hyperlink.Foreground = Styles.LinkForeground; hyperlink.ToolTip = url + "  (Strg+Klick zum Öffnen)";
        return hyperlink;
    }

    private string InlineSource(Markdig.Syntax.Inlines.Inline inline)
    {
        if (inline is HtmlInline html)
            return html.Tag;
        int start = inline.Span.Start, end = inline.Span.End;
        return start >= 0 && end >= start && end < _source.Length ? _source[start..(end + 1)] : inline.ToString() ?? "";
    }

    private static string PlainText(ContainerInline container)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var inline in container.Descendants<LiteralInline>())
            sb.Append(inline.Content.ToString());
        return sb.ToString();
    }

    private static WInline Formatted(string text, Fmt fmt)
    {
        var run = new Run(text);
        if (fmt.Bold)
            run.FontWeight = FontWeights.Bold;
        if (fmt.Italic)
            run.FontStyle = FontStyles.Italic;
        if (fmt.Strike)
            run.TextDecorations = TextDecorations.Strikethrough;
        if (fmt.Code)
            Styles.ApplyInlineCode(run);
        return run;
    }
}
