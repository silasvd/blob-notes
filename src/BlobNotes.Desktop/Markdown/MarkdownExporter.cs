using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Documents;
using BlobNotes.Desktop.Editor;
using WBlock = System.Windows.Documents.Block;
using WInline = System.Windows.Documents.Inline;
using WList = System.Windows.Documents.List;
using WTable = System.Windows.Documents.Table;

namespace BlobNotes.Desktop.Markdown;

public static partial class MarkdownExporter
{
    /// <summary>
    /// Serializes top-level blocks. Blocks whose regenerated Markdown is unchanged since import are
    /// written as their original source chunk, so untouched parts of a file stay byte-identical.
    /// </summary>
    public static string ExportTopLevel(IEnumerable<WBlock> blocks, string prefix = "")
    {
        var sb = new StringBuilder(prefix);
        bool started = false;
        bool prevSameKind = false;
        int prevIndex = int.MinValue;

        foreach (var block in blocks)
        {
            string text;
            bool sameKind;
            int first, last;

            if (Md.IsFold(block))
            {
                text = Md.GetFoldMarkdown(block);
                sameKind = true;
                first = Md.GetFoldFirst(block);
                last = Md.GetFoldLast(block);
            }
            else
            {
                string md = ExportBlock(block);
                if (md.Trim().Length == 0)
                    continue;
                string? chunk = Md.GetSourceChunk(block);
                string? regen = Md.GetRegen(block);
                first = last = chunk == null ? -1 : Md.GetOriginalIndex(block);
                if (chunk != null && md == regen)
                {
                    text = chunk;
                    sameKind = true;
                }
                else
                {
                    // An edited block keeps the separator that originally followed it.
                    int trailing = chunk == null ? 1 : chunk.Length - chunk.TrimEnd('\n').Length;
                    text = md + new string('\n', trailing);
                    sameKind = regen != null && Category(md) == Category(regen);
                }
            }

            if (started)
            {
                // Original neighbours keep their original separator, as long as neither changed its block type
                // (e.g. "Text\n# Heading" is valid, but "Text\nHeading" would merge into one paragraph).
                bool contiguous = prevSameKind && sameKind && first >= 0 && first == prevIndex + 1;
                if (!contiguous)
                    EnsureBlankLine(sb);
            }

            sb.Append(text);
            started = true;
            prevSameKind = sameKind;
            prevIndex = last;
        }

        return sb.ToString();
    }

    private static char Category(string markdown)
    {
        if (markdown.Length == 0)
            return 'p';
        char c = markdown[0];
        return c is '#' or '>' or '-' or '*' or '+' or '|' or '`' or '~' or '<' ? c : char.IsDigit(c) ? '1' : 'p';
    }

    private static void EnsureBlankLine(StringBuilder sb)
    {
        if (sb.Length == 0)
            return;
        if (sb[^1] != '\n')
            sb.Append('\n');
        if (sb.Length < 2 || sb[^2] != '\n')
            sb.Append('\n');
    }

    /// <summary>Regenerates Markdown for a single block without using its source chunk.</summary>
    public static string ExportBlock(WBlock block) => block switch
    {
        Paragraph p => ExportParagraph(p),
        WList list => ExportList(list),
        Section s => Md.GetKind(s) == BlockKind.Quote ? Quote(ExportContainer(s.Blocks, "\n\n")) : ExportContainer(s.Blocks, "\n\n"),
        WTable t => ExportTable(t),
        BlockUIContainer c when Md.GetKind(c) == BlockKind.Fold => Md.GetFoldMarkdown(c).TrimEnd('\n'),
        BlockUIContainer c when Md.GetKind(c) == BlockKind.Rule => "---",
        _ => "",
    };

    private static string ExportContainer(BlockCollection blocks, string separator) =>
        string.Join(separator, blocks.Select(ExportBlock).Where(s => s.Trim().Length > 0));

    private static string Quote(string inner) =>
        string.Join("\n", inner.Split('\n').Select(l => l.Length == 0 ? ">" : "> " + l));

    private static string ExportParagraph(Paragraph p)
    {
        switch (Md.GetKind(p))
        {
            case BlockKind.Code:
            {
                string text = PlainText(p.Inlines);
                string fence = Md.GetCodeFence(p);
                while (text.Contains(fence))
                    fence += fence[0];
                return fence + Md.GetCodeInfo(p) + "\n" + text + "\n" + fence;
            }
            case BlockKind.Raw:
                return PlainText(p.Inlines);
        }

        int level = Md.GetHeadingLevel(p);
        if (level > 0)
        {
            string text = RenderInlines(p, singleLine: true, tableCell: false).Trim();
            if (text.EndsWith('#'))
                text = text[..^1] + "\\#";
            return new string('#', level) + (text.Length > 0 ? " " + text : "");
        }

        return EscapeLineStarts(RenderInlines(p, singleLine: false, tableCell: false));
    }

    public static string PlainText(InlineCollection inlines)
    {
        var sb = new StringBuilder();
        AppendPlain(inlines, sb);
        return sb.ToString();
    }

    private static void AppendPlain(InlineCollection inlines, StringBuilder sb)
    {
        foreach (var inline in inlines)
        {
            switch (inline)
            {
                case Run run:
                    sb.Append(run.Text);
                    break;
                case LineBreak:
                    sb.Append('\n');
                    break;
                case Span span:
                    AppendPlain(span.Inlines, sb);
                    break;
            }
        }
    }

    private static string ExportList(WList list)
    {
        bool ordered = list.MarkerStyle is TextMarkerStyle.Decimal or TextMarkerStyle.LowerLatin or TextMarkerStyle.UpperLatin
            or TextMarkerStyle.LowerRoman or TextMarkerStyle.UpperRoman;
        string bullet = Md.GetListBullet(list);
        string delimiter = Md.GetOrderedDelimiter(list);
        bool loose = Md.GetIsLoose(list);
        int number = list.StartIndex;

        var items = new List<string>();
        foreach (var item in list.ListItems)
        {
            string marker = ordered ? $"{number++}{delimiter}" : bullet;
            string content = ExportListItem(item, loose);
            var lines = content.Split('\n');
            string indent = new(' ', marker.Length + 1);
            var sb = new StringBuilder(lines[0].Length > 0 ? marker + " " + lines[0] : marker);
            for (int i = 1; i < lines.Length; i++)
                sb.Append('\n').Append(lines[i].Length == 0 ? "" : indent + lines[i]);
            items.Add(sb.ToString());
        }
        return string.Join(loose ? "\n\n" : "\n", items);
    }

    private static string ExportListItem(ListItem item, bool loose)
    {
        var sb = new StringBuilder();
        WBlock? previous = null;
        foreach (var block in item.Blocks)
        {
            string md = ExportBlock(block);
            if (previous == null && block is Paragraph)
                md = TaskSyntax(md);
            if (md.Trim().Length == 0 && previous != null)
                continue;
            if (previous != null)
                sb.Append(loose || (previous is Paragraph && block is Paragraph) ? "\n\n" : "\n");
            sb.Append(md);
            previous = block;
        }
        return sb.ToString();
    }

    private static string TaskSyntax(string md)
    {
        if (md.Length == 0 || !Md.IsTaskGlyph(md[0]))
            return md;
        string box = md[0] == Md.TaskDone ? "[x]" : "[ ]";
        string rest = md[1..];
        return rest.Length == 0 ? box : box + (rest[0] == ' ' ? rest : " " + rest);
    }

    private static string ExportTable(WTable table)
    {
        var rows = table.RowGroups.SelectMany(g => g.Rows).ToList();
        if (rows.Count == 0)
            return "";
        int columns = Math.Max(rows.Max(r => r.Cells.Count), table.Columns.Count);
        var aligns = Md.GetColumnAlign(table).Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
        while (aligns.Count < columns)
            aligns.Add("n");

        string Row(TableRow row)
        {
            var cells = new List<string>();
            for (int i = 0; i < columns; i++)
            {
                string text = i < row.Cells.Count
                    ? string.Join(" ", row.Cells[i].Blocks.OfType<Paragraph>().Select(p => RenderInlines(p, true, true).Trim()))
                    : "";
                cells.Add(text);
            }
            return "| " + string.Join(" | ", cells) + " |";
        }

        var sb = new StringBuilder(Row(rows[0]));
        sb.Append("\n|").Append(string.Join("|", aligns.Take(columns).Select(a => a switch
        {
            "l" => " :--- ",
            "c" => " :---: ",
            "r" => " ---: ",
            _ => " --- ",
        }))).Append('|');
        foreach (var row in rows.Skip(1))
            sb.Append('\n').Append(Row(row));
        return sb.ToString();
    }

    // ----- Inline rendering -----

    private enum SegKind { Text, Break, Image, Raw }

    private sealed record Seg(SegKind Kind, string Text, bool Bold, bool Italic, bool Strike, bool Code, Hyperlink? Link, InlineUIContainer? Image);

    public static string RenderInlines(Paragraph p, bool singleLine, bool tableCell)
    {
        var segments = new List<Seg>();
        Collect(p.Inlines, p, null, segments);
        segments = Merge(segments);

        var sb = new StringBuilder();
        int i = 0;
        while (i < segments.Count)
        {
            var link = segments[i].Link;
            int j = i;
            while (j < segments.Count && segments[j].Link == link)
                j++;
            var group = segments.GetRange(i, j - i);
            if (link == null)
            {
                // Whitespace before a following link must survive; at the very end it is dropped.
                string trailing = RenderRun(group, sb, singleLine, tableCell);
                if (j < segments.Count)
                    sb.Append(trailing);
            }
            else
                RenderLink(link, group, sb, tableCell);
            i = j;
        }
        return sb.ToString();
    }

    private static void Collect(InlineCollection inlines, Paragraph p, Hyperlink? link, List<Seg> output)
    {
        foreach (var inline in inlines)
        {
            switch (inline)
            {
                case Run run when Md.GetRawInline(run):
                    output.Add(new Seg(SegKind.Raw, run.Text, false, false, false, false, link, null));
                    break;
                case Run run:
                    if (run.Text.Length == 0)
                        break;
                    output.Add(new Seg(SegKind.Text, run.Text,
                        Bold: run.FontWeight.ToOpenTypeWeight() >= 600 && p.FontWeight.ToOpenTypeWeight() < 600,
                        Italic: run.FontStyle == FontStyles.Italic && p.FontStyle != FontStyles.Italic,
                        Strike: HasStrike(run, p),
                        Code: Styles.IsMono(run.FontFamily) && !Styles.IsMono(p.FontFamily),
                        link, null));
                    break;
                case LineBreak lineBreak:
                    output.Add(new Seg(SegKind.Break, (Md.GetHardBreak(lineBreak) ?? "") + "\n", false, false, false, false, link, null));
                    break;
                case InlineUIContainer container when Md.GetImageUrl(container) != null:
                    output.Add(new Seg(SegKind.Image, "", false, false, false, false, link, container));
                    break;
                case Hyperlink hyperlink:
                    Collect(hyperlink.Inlines, p, hyperlink, output);
                    break;
                case Span span:
                    Collect(span.Inlines, p, link, output);
                    break;
            }
        }
    }

    private static bool HasStrike(WInline inline, Paragraph p)
    {
        for (DependencyObject? current = inline; current != null && current != p; current = (current as TextElement)?.Parent)
        {
            if (current is WInline i && i.TextDecorations != null && i.TextDecorations.Any(d => d.Location == TextDecorationLocation.Strikethrough))
                return true;
        }
        return false;
    }

    private static List<Seg> Merge(List<Seg> segments)
    {
        var result = new List<Seg>();
        foreach (var seg in segments)
        {
            if (result.Count > 0 && seg.Kind is SegKind.Text or SegKind.Raw && result[^1] is var last
                && last.Kind == seg.Kind && last.Link == seg.Link && last.Bold == seg.Bold && last.Italic == seg.Italic
                && last.Strike == seg.Strike && last.Code == seg.Code)
            {
                result[^1] = last with { Text = last.Text + seg.Text };
            }
            else
            {
                result.Add(seg);
            }
        }
        return result;
    }

    private static string RenderRun(List<Seg> segments, StringBuilder sb, bool singleLine, bool tableCell)
    {
        var open = new List<string>();
        string pendingWhitespace = "";

        void CloseFrom(int index)
        {
            for (int k = open.Count - 1; k >= index; k--)
                sb.Append(open[k]);
            open.RemoveRange(index, open.Count - index);
        }

        foreach (var seg in segments)
        {
            switch (seg.Kind)
            {
                case SegKind.Break:
                    CloseFrom(0);
                    pendingWhitespace = "";
                    sb.Append(singleLine ? " " : seg.Text);
                    continue;
                case SegKind.Image:
                    CloseFrom(0);
                    sb.Append(pendingWhitespace).Append(ImageMarkdown(seg.Image!));
                    pendingWhitespace = "";
                    continue;
                case SegKind.Raw:
                    CloseFrom(0);
                    sb.Append(pendingWhitespace).Append(seg.Text);
                    pendingWhitespace = "";
                    continue;
            }

            string text = seg.Text;
            if (seg.Code)
            {
                SyncMarkers(open, Desired(seg), sb, pendingWhitespace, "");
                pendingWhitespace = "";
                sb.Append(CodeSpan(text));
                continue;
            }

            string core = text.Trim();
            if (core.Length == 0)
            {
                pendingWhitespace += text;
                continue;
            }
            string lead = text[..text.IndexOf(core, StringComparison.Ordinal)];
            string trail = text[(lead.Length + core.Length)..];

            SyncMarkers(open, Desired(seg), sb, pendingWhitespace, lead);
            sb.Append(Escape(core, tableCell));
            pendingWhitespace = trail;
        }
        CloseFrom(0);
        return pendingWhitespace;
    }

    private static List<string> Desired(Seg seg)
    {
        var markers = new List<string>();
        if (seg.Strike) markers.Add("~~");
        if (seg.Bold) markers.Add("**");
        if (seg.Italic) markers.Add("*");
        return markers;
    }

    private static void SyncMarkers(List<string> open, List<string> desired, StringBuilder sb, string pendingWhitespace, string lead)
    {
        int common = 0;
        while (common < open.Count && common < desired.Count && open[common] == desired[common])
            common++;
        for (int k = open.Count - 1; k >= common; k--)
            sb.Append(open[k]);
        open.RemoveRange(common, open.Count - common);
        sb.Append(pendingWhitespace).Append(lead);
        for (int k = common; k < desired.Count; k++)
        {
            sb.Append(desired[k]);
            open.Add(desired[k]);
        }
    }

    private static string CodeSpan(string text)
    {
        int longest = 0, current = 0;
        foreach (char c in text)
        {
            current = c == '`' ? current + 1 : 0;
            longest = Math.Max(longest, current);
        }
        string ticks = new('`', longest + 1);
        bool pad = text.StartsWith('`') || text.EndsWith('`');
        return ticks + (pad ? " " : "") + text + (pad ? " " : "") + ticks;
    }

    private static void RenderLink(Hyperlink link, List<Seg> segments, StringBuilder sb, bool tableCell)
    {
        string url = Md.GetLinkUrl(link) ?? link.NavigateUri?.OriginalString ?? "";
        string kind = Md.GetLinkKind(link);
        string text = string.Concat(segments.Select(s => s.Text));
        bool plain = segments.All(s => s.Kind == SegKind.Text && !s.Bold && !s.Italic && !s.Strike && !s.Code);

        if (plain && text == url && kind == "bare")
        {
            sb.Append(url);
            return;
        }
        if (plain && text == url && kind == "angle")
        {
            sb.Append('<').Append(url).Append('>');
            return;
        }

        var inner = new StringBuilder();
        RenderRun(segments.Select(s => s with { Link = null }).ToList(), inner, singleLine: true, tableCell);
        sb.Append('[').Append(inner).Append("](").Append(UrlOut(url));
        string? title = Md.GetLinkTitle(link);
        if (!string.IsNullOrEmpty(title))
            sb.Append(" \"").Append(title.Replace("\"", "\\\"")).Append('"');
        sb.Append(')');
    }

    private static string ImageMarkdown(InlineUIContainer image)
    {
        string alt = Md.GetImageAlt(image).Replace("[", "\\[").Replace("]", "\\]");
        string? title = Md.GetLinkTitle(image);
        string titlePart = string.IsNullOrEmpty(title) ? "" : " \"" + title.Replace("\"", "\\\"") + "\"";
        return "![" + alt + "](" + UrlOut(Md.GetImageUrl(image) ?? "") + titlePart + ")";
    }

    private static string UrlOut(string url)
    {
        int depth = 0;
        bool balanced = true;
        foreach (char c in url)
        {
            if (c == '(') depth++;
            else if (c == ')' && --depth < 0) balanced = false;
        }
        bool needsBrackets = url.Length == 0 || url.Any(char.IsWhiteSpace) || !balanced || depth != 0;
        return needsBrackets ? "<" + url.Replace(">", "%3E") + ">" : url;
    }

    private static string Escape(string s, bool tableCell)
    {
        var sb = new StringBuilder(s.Length + 8);
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            char prev = i > 0 ? s[i - 1] : ' ';
            char next = i + 1 < s.Length ? s[i + 1] : ' ';
            bool escape = c switch
            {
                '*' or '`' => true,
                '\\' => i + 1 >= s.Length || char.IsPunctuation(next) || char.IsSymbol(next),
                '_' => !(char.IsLetterOrDigit(prev) && char.IsLetterOrDigit(next)),
                '~' => prev == '~' || next == '~',
                '<' => char.IsLetter(next) || next is '/' or '!' or '?',
                '[' => LooksLikeLink(s, i),
                '&' => EntityPattern().IsMatch(s[i..]),
                '|' => tableCell,
                _ => false,
            };
            if (escape)
                sb.Append('\\');
            sb.Append(c);
        }
        return sb.ToString();
    }

    private static bool LooksLikeLink(string s, int open)
    {
        int close = s.IndexOf(']', open + 1);
        return close >= 0 && close + 1 < s.Length && s[close + 1] is '(' or '[' or ':';
    }

    private static string EscapeLineStarts(string text)
    {
        var lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].TrimStart(' ', '\t');
            var match = BlockStartPattern().Match(line);
            if (match.Success)
            {
                var g = match.Groups["c"];
                line = line[..g.Index] + "\\" + line[g.Index..];
            }
            lines[i] = line;
        }
        return string.Join("\n", lines);
    }

    [GeneratedRegex(@"^&(#[0-9]{1,7}|#[xX][0-9a-fA-F]{1,6}|[A-Za-z][A-Za-z0-9]{1,31});")]
    private static partial Regex EntityPattern();

    [GeneratedRegex(@"^(?:(?<c>#){1}#{0,5}(?:\s|$)|(?<c>>)|(?<c>[-+])(?:\s|$)|\d{1,9}(?<c>[.)])(?:\s|$)|(?<c>[=-])[=-]*\s*$|(?<c>[`~]){1}[`~]{2})")]
    private static partial Regex BlockStartPattern();
}
