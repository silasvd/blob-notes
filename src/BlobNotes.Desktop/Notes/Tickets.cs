using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BlobNotes.Desktop.Notes;

public enum TicketKind { DevOps, Zendesk }

public sealed record TicketRef(TicketKind Kind, string Id)
{
    public string Key => Kind == TicketKind.DevOps ? "devops" : "zendesk";
    public string Label => Kind == TicketKind.DevOps ? $"DevOps {Id}" : $"Zendesk {Id}";
}

/// <summary>Ticket URLs come from ".notes.json" in the notes folder, e.g. {"devopsUrl": "https://dev.azure.com/org/proj/_workitems/edit/{id}"}.</summary>
public sealed partial class TicketSettings
{
    public string? DevOpsUrl { get; init; }
    public string? ZendeskUrl { get; init; }

    public static TicketSettings Load(string root)
    {
        try
        {
            string path = Path.Combine(root, ".notes.json");
            if (File.Exists(path))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(path));
                string? Get(string name) => doc.RootElement.TryGetProperty(name, out var v) ? v.GetString() : null;
                return new TicketSettings { DevOpsUrl = Get("devopsUrl"), ZendeskUrl = Get("zendeskUrl") };
            }
        }
        catch (Exception)
        {
            // A broken config must never block the editor.
        }
        return new TicketSettings();
    }

    public string? UrlFor(TicketRef ticket)
    {
        string? template = ticket.Kind == TicketKind.DevOps ? DevOpsUrl : ZendeskUrl;
        return template?.Replace("{id}", ticket.Id);
    }

    /// <summary>
    /// Accepts what people actually paste or type: work item / ticket URLs, "AB#123", "#123", "123" (DevOps),
    /// "z 123", "zd123", "zendesk 123".
    /// </summary>
    public static TicketRef? Parse(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return null;
        input = input.Trim();
        var m = DevOpsUrlRegex().Match(input);
        if (m.Success)
            return new TicketRef(TicketKind.DevOps, m.Groups[1].Value);
        m = ZendeskUrlRegex().Match(input);
        if (m.Success)
            return new TicketRef(TicketKind.Zendesk, m.Groups[1].Value);
        m = ZendeskShortRegex().Match(input);
        if (m.Success)
            return new TicketRef(TicketKind.Zendesk, m.Groups[1].Value);
        m = DevOpsShortRegex().Match(input);
        if (m.Success)
            return new TicketRef(TicketKind.DevOps, m.Groups[1].Value);
        return null;
    }

    public static IEnumerable<TicketRef> FromFields(IReadOnlyDictionary<string, string> fields)
    {
        foreach (var (key, kind) in new[] { ("devops", TicketKind.DevOps), ("zendesk", TicketKind.Zendesk) })
            if (fields.TryGetValue(key, out var value))
                foreach (var id in value.Trim('[', ']').Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    yield return new TicketRef(kind, id);
    }

    [GeneratedRegex(@"(?:_workitems/edit/|workitems/|/_boards/.*?[?&]workitem=)(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex DevOpsUrlRegex();

    [GeneratedRegex(@"zendesk\.com/(?:agent/tickets|hc/[\w-]+/requests|tickets)/(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex ZendeskUrlRegex();

    [GeneratedRegex(@"^(?:z|zd|zendesk)\s*#?\s*(\d+)$", RegexOptions.IgnoreCase)]
    private static partial Regex ZendeskShortRegex();

    [GeneratedRegex(@"^(?:devops|ado|ab|wi)?\s*#?\s*(\d+)$", RegexOptions.IgnoreCase)]
    private static partial Regex DevOpsShortRegex();
}
