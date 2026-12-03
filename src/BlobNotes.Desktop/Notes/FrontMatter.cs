namespace BlobNotes.Desktop.Notes;

/// <summary>
/// Minimal YAML front matter access for flat "key: value" lines. Changes touch only the affected line,
/// so comments, ordering and unknown keys stay exactly as written.
/// </summary>
public static class FrontMatter
{
    public static Dictionary<string, string> Parse(string frontMatter)
    {
        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in frontMatter.Split('\n'))
        {
            if (line.Length == 0 || char.IsWhiteSpace(line[0]) || line[0] == '#' || line.StartsWith("---") || line.StartsWith("..."))
                continue;
            int colon = line.IndexOf(':');
            if (colon <= 0)
                continue;
            fields[line[..colon].Trim()] = Unquote(line[(colon + 1)..].Trim());
        }
        return fields;
    }

    /// <summary>Sets (or removes, if <paramref name="value"/> is null) a top-level key.</summary>
    public static string Set(string frontMatter, string key, string? value)
    {
        if (frontMatter.Length == 0)
            return value == null ? "" : $"---\n{key}: {value}\n---\n\n";

        var lines = frontMatter.Split('\n').ToList();
        int index = lines.FindIndex(1, l => l.StartsWith(key + ":", StringComparison.OrdinalIgnoreCase));
        if (index > 0)
        {
            // A value continued on indented lines (YAML list/block) is replaced as a whole.
            while (index + 1 < lines.Count && lines[index + 1].Length > 0 && (char.IsWhiteSpace(lines[index + 1][0]) || lines[index + 1].StartsWith("- ")))
                lines.RemoveAt(index + 1);
            if (value == null)
                lines.RemoveAt(index);
            else
                lines[index] = $"{key}: {value}";
        }
        else if (value != null)
        {
            int close = lines.FindIndex(1, l => l.TrimEnd() is "---" or "...");
            lines.Insert(close < 0 ? lines.Count : close, $"{key}: {value}");
        }
        return string.Join('\n', lines);
    }

    private static string Unquote(string value) =>
        value.Length >= 2 && ((value[0] == '"' && value[^1] == '"') || (value[0] == '\'' && value[^1] == '\'')) ? value[1..^1] : value;
}
