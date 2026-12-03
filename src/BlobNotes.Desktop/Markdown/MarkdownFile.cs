using System.Text;

namespace BlobNotes.Desktop.Markdown;

/// <summary>
/// Raw file envelope: everything that is preserved verbatim around the editable Markdown body.
/// </summary>
public sealed class MarkdownFile
{
    public string FrontMatter { get; set; } = "";
    public string Body { get; init; } = "";
    public string NewLine { get; init; } = "\n";
    public bool HasBom { get; init; }

    public static MarkdownFile Parse(byte[] bytes)
    {
        bool bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
        string text = new UTF8Encoding(false).GetString(bytes, bom ? 3 : 0, bytes.Length - (bom ? 3 : 0));
        return Parse(text, bom);
    }

    public static MarkdownFile Parse(string text, bool bom = false)
    {
        // Mixed line endings: the majority wins (an unchanged file is never rewritten anyway).
        int crlf = CountOf(text, "\r\n");
        int lf = CountOf(text, "\n") - crlf;
        string newLine = crlf > lf ? "\r\n" : "\n";
        text = text.Replace("\r\n", "\n");

        string frontMatter = "";
        if (text.StartsWith("---\n"))
        {
            int end = FindFrontMatterEnd(text);
            if (end > 0)
            {
                frontMatter = text[..end];
                text = text[end..];
            }
        }

        return new MarkdownFile { FrontMatter = frontMatter, Body = text, NewLine = newLine, HasBom = bom };
    }

    private static int CountOf(string text, string value)
    {
        int count = 0;
        for (int i = text.IndexOf(value, StringComparison.Ordinal); i >= 0; i = text.IndexOf(value, i + value.Length, StringComparison.Ordinal))
            count++;
        return count;
    }

    private static int FindFrontMatterEnd(string text)
    {
        int pos = 4;
        while (pos < text.Length)
        {
            int lineEnd = text.IndexOf('\n', pos);
            string line = lineEnd < 0 ? text[pos..] : text[pos..lineEnd];
            if (line.TrimEnd() is "---" or "...")
                return lineEnd < 0 ? text.Length : lineEnd + 1;
            if (lineEnd < 0)
                break;
            pos = lineEnd + 1;
        }
        return -1;
    }

    public string Compose(string body)
    {
        string text = FrontMatter + body;
        return NewLine == "\n" ? text : text.Replace("\n", NewLine);
    }

    public byte[] Encode(string body)
    {
        var bytes = new UTF8Encoding(false).GetBytes(Compose(body));
        return HasBom ? [0xEF, 0xBB, 0xBF, .. bytes] : bytes;
    }

    /// <summary>Simple display of known YAML keys; the YAML itself is never rewritten.</summary>
    public string FrontMatterSummary()
    {
        if (FrontMatter.Length == 0)
            return "";
        var parts = FrontMatter.Split('\n')
            .Select(l => l.Trim())
            .Where(l => l.Length > 0 && l != "---" && l != "..." && l.Contains(':'))
            .Take(6);
        return string.Join("  ·  ", parts);
    }
}
