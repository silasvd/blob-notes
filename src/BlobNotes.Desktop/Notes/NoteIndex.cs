using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Media;
using BlobNotes.Desktop.Markdown;

namespace BlobNotes.Desktop.Notes;

public sealed record StatusInfo(string Key, string Label, Brush Brush, Brush Background);

public static class Statuses
{
    public static readonly StatusInfo Open = Make("open", "Offen", 0x0F6CBD, 0x4CA3F0);
    public static readonly StatusInfo Active = Make("active", "In Arbeit", 0x8A5BD6, 0xB794F6);
    public static readonly StatusInfo Waiting = Make("waiting", "Wartet", 0xB86E00, 0xF0B04C);
    public static readonly StatusInfo Done = Make("done", "Erledigt", 0x2E8B57, 0x5CC08A);
    public static readonly StatusInfo[] All = [Open, Active, Waiting, Done];

    public static StatusInfo? Find(string? key) => All.FirstOrDefault(s => string.Equals(s.Key, key?.Trim(), StringComparison.OrdinalIgnoreCase));

    private static StatusInfo Make(string key, string label, int light, int dark)
    {
        int rgb = Theme.IsDark ? dark : light;
        var color = Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        return new StatusInfo(key, label, Styles.Frozen(color), Styles.Frozen(Color.FromArgb(0x26, color.R, color.G, color.B)));
    }
}

/// <summary>Everything the sidebar needs about one note; derived from the file, never stored separately.</summary>
public sealed partial class NoteInfo
{
    public required string Path { get; init; }
    public required string Title { get; init; }
    public StatusInfo? Status { get; init; }
    public DateOnly? FollowUp { get; init; }
    public IReadOnlyList<TicketRef> Tickets { get; init; } = [];
    public int OpenTasks { get; init; }
    public int DoneTasks { get; init; }
    public DateTime Modified { get; init; }

    public bool IsDue => FollowUp is { } d && d <= DateOnly.FromDateTime(DateTime.Today) && Status != Statuses.Done;

    public int GroupOrder => IsDue ? 0 : Status == Statuses.Active ? 1 : Status == Statuses.Open ? 2 : Status == Statuses.Waiting ? 3 : Status == null ? 4 : 5;
    public string Group => GroupOrder switch { 0 => "Fällig", 1 => "In Arbeit", 2 => "Offen", 3 => "Wartet", 4 => "Notizen", _ => "Erledigt" };

    public Brush DotBrush => Status?.Brush ?? Styles.RawForeground;
    public Brush TitleBrush => Status == Statuses.Done ? Styles.RawForeground : Styles.HeadingForeground;
    public Brush SubtitleBrush => IsDue ? Styles.DueForeground : Styles.RawForeground;

    public string Subtitle
    {
        get
        {
            var parts = new List<string>();
            if (FollowUp is { } d)
                parts.Add("⏱ " + FormatDate(d));
            parts.AddRange(Tickets.Select(t => t.Kind == TicketKind.DevOps ? "#" + t.Id : "ZD " + t.Id));
            if (OpenTasks + DoneTasks > 0)
                parts.Add($"☑ {DoneTasks}/{OpenTasks + DoneTasks}");
            return string.Join("   ", parts);
        }
    }

    public bool HasSubtitle => Subtitle.Length > 0;

    public string SearchText => Title + " " + string.Join(" ", Tickets.Select(t => t.Id)) + " " + System.IO.Path.GetFileNameWithoutExtension(Path);

    public static string FormatDate(DateOnly date)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        int days = date.DayNumber - today.DayNumber;
        return days switch
        {
            0 => "heute",
            1 => "morgen",
            -1 => "gestern",
            > 1 and < 7 => date.ToString("dddd", CultureInfo.GetCultureInfo("de-DE")),
            _ => date.ToString("dd.MM.", CultureInfo.InvariantCulture),
        };
    }

    public static NoteInfo FromText(string path, string text, DateTime modified)
    {
        var file = MarkdownFile.Parse(text);
        var fields = FrontMatter.Parse(file.FrontMatter);
        var title = TitleRegex().Match(file.Body) is { Success: true } m ? m.Groups[1].Value.Trim() : System.IO.Path.GetFileNameWithoutExtension(path);
        DateOnly? followUp = fields.TryGetValue("follow_up", out var f) && DateOnly.TryParseExact(f, "yyyy-MM-dd", out var d) ? d : null;
        int open = 0, done = 0;
        foreach (Match task in TaskRegex().Matches(file.Body))
        {
            if (task.Groups[1].Value == " ")
                open++;
            else
                done++;
        }
        return new NoteInfo
        {
            Path = path,
            Title = title,
            Status = Statuses.Find(fields.GetValueOrDefault("status")),
            FollowUp = followUp,
            Tickets = TicketSettings.FromFields(fields).ToList(),
            OpenTasks = open,
            DoneTasks = done,
            Modified = modified,
        };
    }

    [GeneratedRegex(@"^#[ \t]+(.+)$", RegexOptions.Multiline)]
    private static partial Regex TitleRegex();

    [GeneratedRegex(@"^[ \t]*(?:[-*+]|\d+[.)])[ \t]+\[([ xX])\]", RegexOptions.Multiline)]
    private static partial Regex TaskRegex();
}

public static class NoteIndex
{
    public static List<NoteInfo> Scan(string root, out long elapsedMs)
    {
        var sw = Stopwatch.StartNew();
        var result = new List<NoteInfo>();
        foreach (var path in Directory.EnumerateFiles(root, "*.md", SearchOption.AllDirectories))
        {
            if (path.Contains(@"\.git\") || path.Contains(@"\assets\") || path.Contains(@"\.notes\"))
                continue;
            try
            {
                result.Add(NoteInfo.FromText(path, File.ReadAllText(path), File.GetLastWriteTime(path)));
            }
            catch (IOException)
            {
                // Locked or vanished between enumeration and read; the next scan picks it up.
            }
        }
        elapsedMs = sw.ElapsedMilliseconds;
        return Sort(result);
    }

    public static List<NoteInfo> Sort(IEnumerable<NoteInfo> notes) => notes
        .OrderBy(n => n.GroupOrder)
        .ThenBy(n => n.GroupOrder is 0 or 3 ? n.FollowUp?.DayNumber ?? int.MaxValue : 0)
        .ThenByDescending(n => n.Modified)
        .ToList();
}
