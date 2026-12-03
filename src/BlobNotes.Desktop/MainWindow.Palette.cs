using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using BlobNotes.Desktop.Markdown;
using BlobNotes.Desktop.Notes;

namespace BlobNotes.Desktop;

public sealed record PaletteItem(string Title, string Detail, Action Action, Brush? Dot = null);

/// <summary>One keyboard-driven palette for jumping, commands and all small inputs (status, follow-up, tickets).</summary>
public partial class MainWindow
{
    private Func<string, IEnumerable<PaletteItem>>? _paletteSource;
    private IInputElement? _paletteReturnFocus;

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var mods = Keyboard.Modifiers;
        const ModifierKeys Ctrl = ModifierKeys.Control;
        const ModifierKeys CtrlShift = ModifierKeys.Control | ModifierKeys.Shift;

        Action? action = (mods, key) switch
        {
            (Ctrl, Key.P) => ShowNotesPalette,
            (Ctrl, Key.K) => ShowCommandPalette,
            (Ctrl, Key.N) => ShowNewNotePalette,
            (Ctrl, Key.T) => ShowTicketPalette,
            (Ctrl, Key.D) => ShowFollowUpPalette,
            (CtrlShift, Key.S) => ShowStatusPalette,
            (CtrlShift, Key.E) => ToggleSidebar,
            (Ctrl, Key.S) => () => Save(force: false),
            (Ctrl, Key.O) => ShowOpenDialog,
            (ModifierKeys.None, Key.F12) => () => ShowSource(!_sourceVisible),
            _ => null,
        };
        if (action != null)
        {
            action();
            e.Handled = true;
        }
    }

    // ----- Demo mode (--demo): steps through the main views for screenshots and quick visual checks -----

    internal void DemoStep(int step)
    {
        switch (step)
        {
            case 1: ShowNotesPalette(); PaletteInput.Text = "ex"; break;
            case 2: ShowCommandPalette(); PaletteInput.Text = "status"; break;
            case 3: ShowFollowUpPalette(); PaletteInput.Text = "fr"; break;
            case 4: ShowTicketPalette(); PaletteInput.Text = "https://contoso.zendesk.com/agent/tickets/7555"; break;
            case 5:
                ClosePalette();
                if (_notes.FirstOrDefault(n => n.Path.Contains("login")) is { } login)
                    Open(login.Path);
                break;
            case 6:
                if (_notes.FirstOrDefault(n => n.Path.Contains("Willkommen")) is { } welcome)
                    Open(welcome.Path);
                break;
        }
    }

    // ----- Palettes -----

    private void ShowNotesPalette() => OpenPalette("Vorgang suchen – Titel, Ticketnummer oder Ticket-URL", "↑↓ auswählen  ·  Enter öffnen  ·  Esc schließen", text =>
    {
        string query = text;
        if (text.Contains("://") && TicketSettings.Parse(text) is { } pasted)
            query = pasted.Id;
        var hits = Rank(_notes, query, n => n.SearchText)
            .Take(50)
            .Select(n => new PaletteItem(n.Title, n.Group + (n.HasSubtitle ? "  ·  " + n.Subtitle : ""), () => { Save(force: false); Open(n.Path); }, n.DotBrush));
        if (text.Trim().Length > 0)
            hits = hits.Append(new PaletteItem($"Neuer Vorgang: „{text.Trim()}“", "anlegen", () => CreateNote(text)));
        return hits;
    });

    private void ShowNewNotePalette() => OpenPalette("Titel des neuen Vorgangs", "Enter legt die Datei an (Status offen, heutiges Datum)", text =>
        text.Trim().Length == 0 ? [] : [new PaletteItem($"Anlegen: „{text.Trim()}“", "Enter", () => CreateNote(text))]);

    private void ShowCommandPalette() => OpenPalette("Befehl suchen …", "Enter ausführen  ·  Esc schließen", text => Rank(Commands(), text, c => c.Title));

    private void ShowStatusPalette()
    {
        var current = Statuses.Find(Fields.GetValueOrDefault("status"));
        OpenPalette("Status setzen", "Enter übernehmen", text => Rank(
            Statuses.All.Select(s => new PaletteItem(s.Label, s == current ? "aktuell" : "", () => SetStatus(s), s.Brush))
                .Append(new PaletteItem("Kein Status (reine Notiz)", current == null ? "aktuell" : "", () => SetStatus(null))),
            text, i => i.Title));
    }

    private void ShowFollowUpPalette()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        bool hasDate = Fields.ContainsKey("follow_up");
        OpenPalette("Wiedervorlage – z. B. morgen, fr, +3, 2w, 15.11.", "Enter übernehmen", text =>
        {
            var items = new List<PaletteItem>();
            if (ParseDate(text, today) is { } parsed)
                items.Add(DateItem("Am", parsed));
            var presets = new List<PaletteItem>
            {
                DateItem("Heute", today),
                DateItem("Morgen", today.AddDays(1)),
                DateItem("Nächster Montag", NextWeekday(today, DayOfWeek.Monday)),
                DateItem("In einer Woche", today.AddDays(7)),
                DateItem("In zwei Wochen", today.AddDays(14)),
            };
            if (hasDate)
                presets.Add(new PaletteItem("Wiedervorlage entfernen", "", () => SetFollowUp(null)));
            items.AddRange(Rank(presets, items.Count > 0 ? "" : text, i => i.Title));
            return items;
        });

        PaletteItem DateItem(string label, DateOnly date) =>
            new(label == "Am" ? $"Am {date.ToString("dddd, dd.MM.yyyy", CultureInfo.GetCultureInfo("de-DE"))}" : label,
                date.ToString("ddd dd.MM.", CultureInfo.GetCultureInfo("de-DE")), () => SetFollowUp(date));
    }

    private void ShowTicketPalette()
    {
        var existing = TicketSettings.FromFields(Fields).ToList();
        string clip = "";
        try
        {
            if (Clipboard.ContainsText() && Clipboard.GetText().Trim() is { Length: < 500 } c && c.Contains("://") && TicketSettings.Parse(c) != null)
                clip = c;
        }
        catch (Exception)
        {
            // Clipboard can be locked by other processes; prefill is only a convenience.
        }

        OpenPalette("Ticket – Nummer, AB#123, z 456 oder URL", "DevOps: 123 / #123 / AB#123 / URL   ·   Zendesk: z 456 / zd 456 / URL", text =>
        {
            var items = new List<PaletteItem>();
            if (TicketSettings.Parse(text) is { } ticket)
            {
                bool linked = existing.Contains(ticket);
                items.Add(new PaletteItem(linked ? $"{ticket.Label} ist bereits verknüpft – öffnen" : $"{ticket.Label} verknüpfen",
                    _tickets.UrlFor(ticket) ?? "", linked ? () => OpenTicket(ticket) : () => AddTicket(ticket), Styles.LinkForeground));
            }
            foreach (var t in existing)
            {
                items.Add(new PaletteItem($"{t.Label} öffnen", "", () => OpenTicket(t), Styles.LinkForeground));
                items.Add(new PaletteItem($"{t.Label} entfernen", "", () => RemoveTicket(t)));
            }
            return items;
        }, clip);
    }

    private IEnumerable<PaletteItem> Commands()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        yield return new("Vorgang öffnen …", "Strg+P", ShowNotesPalette);
        yield return new("Neuer Vorgang …", "Strg+N", ShowNewNotePalette);
        yield return new("Ticket verknüpfen …", "Strg+T", ShowTicketPalette);
        yield return new("Status setzen …", "Strg+Umschalt+S", ShowStatusPalette);
        foreach (var s in Statuses.All)
            yield return new("Status: " + s.Label, "", () => SetStatus(s), s.Brush);
        yield return new("Wiedervorlage setzen …", "Strg+D", ShowFollowUpPalette);
        yield return new("Wiedervorlage: morgen", "", () => SetFollowUp(today.AddDays(1)));
        yield return new("Wiedervorlage: nächste Woche", "", () => SetFollowUp(NextWeekday(today, DayOfWeek.Monday)));
        yield return new("Aufgabe umschalten / abhaken", "Strg+Enter", _editor.ToggleTask);
        yield return new("Überschrift 1", "Strg+1", () => _editor.SetHeading(1));
        yield return new("Überschrift 2", "Strg+2", () => _editor.SetHeading(2));
        yield return new("Überschrift 3", "Strg+3", () => _editor.SetHeading(3));
        yield return new("Normaler Text", "Strg+0", () => _editor.SetHeading(0));
        yield return new("Abschnitt ein-/ausklappen", "Strg+.", () => _editor.ToggleFold());
        yield return new("Alles aufklappen", "", _editor.UnfoldAll);
        yield return new("Rückgängig", "Strg+Z", () => Editor.Undo());
        yield return new("Wiederholen", "Strg+Y", () => Editor.Redo());
        yield return new("Markdown-Quelle ein/aus", "F12", () => ShowSource(!_sourceVisible));
        yield return new("Seitenleiste ein/aus", "Strg+Umschalt+E", ToggleSidebar);
        yield return new("Leere Notiz ohne Status", "", NewNote);
        yield return new("Datei öffnen …", "Strg+O", ShowOpenDialog);
        yield return new("Speichern", "Strg+S", () => Save(force: false));
        yield return new("Notizordner neu einlesen", "", RescanIndex);
        if (_editor.FilePath != null)
            yield return new("Im Explorer anzeigen", "", () => Process.Start("explorer.exe", $"/select,\"{_editor.FilePath}\""));
    }

    // ----- Palette mechanics -----

    private void OpenPalette(string placeholder, string hint, Func<string, IEnumerable<PaletteItem>> source, string text = "")
    {
        if (PaletteLayer.Visibility != Visibility.Visible)
            _paletteReturnFocus = Keyboard.FocusedElement;
        _paletteSource = source;
        PalettePlaceholder.Text = placeholder;
        PaletteHint.Text = hint;
        PaletteLayer.Visibility = Visibility.Visible;
        PaletteInput.Text = text;
        PaletteInput.CaretIndex = text.Length;
        RefreshPalette();
        PaletteLayer.UpdateLayout();
        PaletteInput.Focus();
        Keyboard.Focus(PaletteInput);
    }

    private void ClosePalette()
    {
        PaletteLayer.Visibility = Visibility.Collapsed;
        _paletteSource = null;
        PaletteList.ItemsSource = null;
        if (_paletteReturnFocus is UIElement { IsVisible: true } target)
            target.Focus();
        else
            Editor.Focus();
    }

    private void RefreshPalette()
    {
        if (_paletteSource == null)
            return;
        var items = _paletteSource(PaletteInput.Text).Take(60).ToList();
        PaletteList.ItemsSource = items;
        PaletteList.SelectedIndex = items.Count > 0 ? 0 : -1;
        PalettePlaceholder.Visibility = PaletteInput.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Run(PaletteItem? item)
    {
        if (item == null)
            return;
        ClosePalette();
        item.Action();
    }

    private void OnPaletteTextChanged(object sender, TextChangedEventArgs e) => RefreshPalette();

    private void OnPaletteKeyDown(object sender, KeyEventArgs e)
    {
        int count = PaletteList.Items.Count;
        switch (e.Key)
        {
            case Key.Escape:
                ClosePalette();
                break;
            case Key.Enter:
                Run(PaletteList.SelectedItem as PaletteItem);
                break;
            case Key.Down when count > 0:
                PaletteList.SelectedIndex = (PaletteList.SelectedIndex + 1) % count;
                PaletteList.ScrollIntoView(PaletteList.SelectedItem);
                break;
            case Key.Up when count > 0:
                PaletteList.SelectedIndex = (PaletteList.SelectedIndex - 1 + count) % count;
                PaletteList.ScrollIntoView(PaletteList.SelectedItem);
                break;
            default:
                return;
        }
        e.Handled = true;
    }

    private void OnPaletteListClick(object sender, MouseButtonEventArgs e)
    {
        if (ItemsControl.ContainerFromElement(PaletteList, e.OriginalSource as DependencyObject) is ListBoxItem item)
            Run(item.DataContext as PaletteItem);
    }

    private void OnPaletteBackgroundClick(object sender, MouseButtonEventArgs e) => ClosePalette();
    private void OnPaletteBoxClick(object sender, MouseButtonEventArgs e) => e.Handled = true;

    // ----- Matching and parsing -----

    /// <summary>Case-insensitive ranking: every word must occur (prefix > word start > substring > subsequence).</summary>
    internal static IEnumerable<T> Rank<T>(IEnumerable<T> items, string query, Func<T, string> text)
    {
        var words = query.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
            return items;
        return items
            .Select((item, index) => (item, index, score: Score(text(item), words)))
            .Where(x => x.score > 0)
            .OrderByDescending(x => x.score)
            .ThenBy(x => x.index)
            .Select(x => x.item);
    }

    private static int Score(string text, string[] words)
    {
        int total = 0;
        foreach (var word in words)
        {
            int i = text.IndexOf(word, StringComparison.OrdinalIgnoreCase);
            int s = i == 0 ? 100 : i > 0 && !char.IsLetterOrDigit(text[i - 1]) ? 80 : i > 0 ? 50 : Subsequence(text, word) ? 10 : 0;
            if (s == 0)
                return 0;
            total += s;
        }
        return total;
    }

    private static bool Subsequence(string text, string word)
    {
        int j = 0;
        for (int i = 0; i < text.Length && j < word.Length; i++)
            if (char.ToLowerInvariant(text[i]) == char.ToLowerInvariant(word[j]))
                j++;
        return j == word.Length;
    }

    private static DateOnly NextWeekday(DateOnly from, DayOfWeek day)
    {
        int delta = ((int)day - (int)from.DayOfWeek + 7) % 7;
        return from.AddDays(delta == 0 ? 7 : delta);
    }

    internal static DateOnly? ParseDate(string input, DateOnly today)
    {
        string s = input.Trim().ToLowerInvariant();
        if (s.Length == 0)
            return null;
        switch (s)
        {
            case "heute": return today;
            case "morgen": return today.AddDays(1);
            case "übermorgen": return today.AddDays(2);
        }
        string[] days = ["so", "mo", "di", "mi", "do", "fr", "sa"];
        string[] names = ["sonntag", "montag", "dienstag", "mittwoch", "donnerstag", "freitag", "samstag"];
        for (int d = 0; d < 7; d++)
            if (s == days[d] || (s.Length >= 3 && names[d].StartsWith(s)))
                return NextWeekday(today, (DayOfWeek)d);

        var m = Regex.Match(s, @"^\+?(\d{1,3})\s*(t|d|tag|tage)?$");
        if (m.Success && (s.StartsWith('+') || m.Groups[2].Success))
            return today.AddDays(int.Parse(m.Groups[1].Value));
        m = Regex.Match(s, @"^\+?(\d{1,2})\s*(w|wo|woche|wochen)$");
        if (m.Success)
            return today.AddDays(7 * int.Parse(m.Groups[1].Value));

        m = Regex.Match(s, @"^(\d{1,2})\.(\d{1,2})\.?(\d{2,4})?$");
        if (m.Success)
        {
            int day = int.Parse(m.Groups[1].Value), month = int.Parse(m.Groups[2].Value);
            int year = m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : today.Year;
            if (year < 100)
                year += 2000;
            if (month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(year, month))
                return null;
            var date = new DateOnly(year, month, day);
            return !m.Groups[3].Success && date < today ? date.AddYears(1) : date;
        }
        return DateOnly.TryParseExact(s, "yyyy-MM-dd", out var iso) ? iso : null;
    }
}
