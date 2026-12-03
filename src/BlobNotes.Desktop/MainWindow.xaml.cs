using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using BlobNotes.Desktop.Editor;
using BlobNotes.Desktop.Markdown;
using BlobNotes.Desktop.Notes;

namespace BlobNotes.Desktop;

public partial class MainWindow : Window
{
    /// <summary>Maximum width of the text column including the document's own page padding.</summary>
    private const double TextColumnWidth = 820;
    private const double DocumentInset = 40;

    private readonly EditorController _editor;
    private readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromMilliseconds(700) };
    private readonly DispatcherTimer _sourceTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly string _root;
    private readonly TicketSettings _tickets;
    private List<NoteInfo> _notes = [];
    private string? _lastSavedText;
    private DateTime _lastWriteUtc;
    private bool _loading;
    private bool _conflict;
    private bool _syncingSelection;
    private bool _wasDeactivated;
    private bool _sourceVisible;
    private double _sidebarWidth = 300;
    private string _startInfo = "", _loadInfo = "", _saveInfo = "", _message = "";

    public MainWindow(string root, string? path)
    {
        InitializeComponent();
        _root = root;
        _tickets = TicketSettings.Load(root);
        _editor = new EditorController(Editor) { EnsureFilePath = EnsureFilePath };
        _editor.Status += s => { _message = s; UpdateStatusLine(); };

        Editor.TextChanged += (_, _) =>
        {
            if (_loading) return;
            SaveText.Text = "Geändert";
            _saveTimer.Stop();
            _saveTimer.Start();
            if (_sourceVisible) { _sourceTimer.Stop(); _sourceTimer.Start(); }
        };
        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); Save(force: false); };
        _sourceTimer.Tick += (_, _) => { _sourceTimer.Stop(); UpdateSource(); };
        Deactivated += (_, _) => { _wasDeactivated = true; Save(force: false); };
        Activated += (_, _) =>
        {
            if (!_wasDeactivated) return;
            CheckExternalChange();
            RescanIndex();
        };
        Closing += (_, _) => Save(force: false);
        ContentRendered += (_, _) =>
        {
            var start = Process.GetCurrentProcess().StartTime;
            _startInfo = $"Start {(DateTime.Now - start).TotalMilliseconds:0} ms";
            UpdateStatusLine();
        };
        Loaded += (_, _) => ImageFactory.DisplayScale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        Editor.SizeChanged += (_, e) =>
        {
            // Height changes can result from aligning the header and must not restart that layout.
            if (e.WidthChanged)
                CenterTextColumn();
        };
        PreviewKeyDown += OnWindowKeyDown;
        ShowSource(false);

        RescanIndex();
        path ??= _notes.FirstOrDefault()?.Path;
        if (path != null && File.Exists(path))
            Open(path);
        else
            NewNote();
    }

    // ----- Notes list -----

    private void RescanIndex()
    {
        if (!Directory.Exists(_root))
            return;
        _notes = NoteIndex.Scan(_root, out long ms);
        BindList();
        IndexInfo.Text = $"{_notes.Count} Notizen  ·  Index {ms} ms  ·  {Path.GetFileName(_root.TrimEnd('\\'))}";
    }

    private void BindList()
    {
        var view = new ListCollectionView(_notes);
        view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(NoteInfo.Group)));
        _syncingSelection = true;
        NoteList.ItemsSource = view;
        _syncingSelection = false;
        SelectInList(_editor?.FilePath);
    }

    private void SelectInList(string? path)
    {
        _syncingSelection = true;
        var note = path == null ? null : _notes.FirstOrDefault(n => n.Path.Equals(path, StringComparison.OrdinalIgnoreCase));
        NoteList.SelectedItem = note;
        if (note != null)
            NoteList.ScrollIntoView(note);
        _syncingSelection = false;
    }

    /// <summary>Keeps the sidebar in sync after saving; the list is only rebuilt if something visible changed.</summary>
    private void UpdateIndexEntry(string path, string text)
    {
        var info = NoteInfo.FromText(path, text, DateTime.Now);
        int index = _notes.FindIndex(n => n.Path.Equals(path, StringComparison.OrdinalIgnoreCase));
        if (index >= 0)
        {
            var old = _notes[index];
            if (old.Title == info.Title && old.Subtitle == info.Subtitle && old.Group == info.Group && old.Status == info.Status)
                return;
            _notes[index] = info;
        }
        else if (path.StartsWith(_root, StringComparison.OrdinalIgnoreCase))
        {
            _notes.Add(info);
        }
        _notes = NoteIndex.Sort(_notes);
        BindList();
    }

    private void OnNoteSelected(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingSelection || NoteList.SelectedItem is not NoteInfo note || note.Path == _editor.FilePath)
            return;
        Save(force: false);
        Open(note.Path, focusEditor: false);
    }

    private void OnNoteListKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            Editor.Focus();
            e.Handled = true;
        }
    }

    // ----- Open / save -----

    private void Open(string path, bool focusEditor = true)
    {
        var sw = Stopwatch.StartNew();
        var bytes = File.ReadAllBytes(path);
        var file = MarkdownFile.Parse(bytes);
        _loading = true;
        _editor.Load(file, path);
        _loading = false;
        sw.Stop();
        _lastSavedText = file.Compose(file.Body);
        _lastWriteUtc = File.GetLastWriteTimeUtc(path);
        _conflict = false;
        ConflictBar.Visibility = Visibility.Collapsed;
        _loadInfo = $"Laden {sw.ElapsedMilliseconds} ms ({bytes.Length / 1024.0:0.0} KB)";
        _saveInfo = _message = "";
        SaveText.Text = "Gespeichert";
        UpdateHeader();
        UpdateStatusLine();
        UpdateSource();
        SelectInList(path);
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, AlignHeaderWithText);
        if (focusEditor)
            Editor.Focus();
    }

    private void NewNote()
    {
        Save(force: false);
        _loading = true;
        _editor.Load(MarkdownFile.Parse(""), null);
        _loading = false;
        _lastSavedText = null;
        _loadInfo = _saveInfo = "";
        SaveText.Text = "Neu";
        ConflictBar.Visibility = Visibility.Collapsed;
        _conflict = false;
        UpdateHeader();
        UpdateStatusLine();
        UpdateSource();
        SelectInList(null);
        Editor.Focus();
    }

    private void CreateNote(string title)
    {
        title = title.Trim();
        if (title.Length == 0)
            return;
        Save(force: false);
        string date = DateTime.Today.ToString("yyyy-MM-dd");
        string baseName = $"{date}-{Slug(title)}";
        string path = Path.Combine(_root, baseName + ".md");
        for (int i = 2; File.Exists(path); i++)
            path = Path.Combine(_root, $"{baseName}-{i}.md");
        string text = $"---\nstatus: open\ncreated: {date}\n---\n\n# {title}\n";
        File.WriteAllText(path, text, new UTF8Encoding(false));
        _notes.Add(NoteInfo.FromText(path, text, DateTime.Now));
        _notes = NoteIndex.Sort(_notes);
        BindList();
        Open(path);
        Editor.CaretPosition = Editor.Document.ContentEnd;
        _message = "Vorgang angelegt – Enter für die erste Zeile";
        UpdateStatusLine();
    }

    private static string Slug(string title)
    {
        var sb = new StringBuilder();
        foreach (char c in title.ToLowerInvariant())
        {
            sb.Append(c switch
            {
                'ä' => "ae",
                'ö' => "oe",
                'ü' => "ue",
                'ß' => "ss",
                _ when c < 128 && char.IsLetterOrDigit(c) => c.ToString(),
                _ => "-",
            });
        }
        string slug = Regex.Replace(sb.ToString(), "-{2,}", "-").Trim('-');
        return slug.Length > 60 ? slug[..60].TrimEnd('-') : slug.Length == 0 ? "notiz" : slug;
    }

    private string EnsureFilePath()
    {
        if (_editor.FilePath != null)
            return _editor.FilePath;
        Directory.CreateDirectory(_root);
        string path = Path.Combine(_root, DateTime.Now.ToString("yyyy-MM-dd-HHmmss") + ".md");
        _editor.FilePath = path;
        UpdateStatusLine();
        return path;
    }

    private void Save(bool force)
    {
        _saveTimer.Stop();
        if (_conflict && !force)
            return;
        var sw = Stopwatch.StartNew();
        string body = _editor.ExportBody();
        string text = _editor.File.Compose(body);
        if (text == _lastSavedText)
        {
            SaveText.Text = "Gespeichert";
            return;
        }
        if (_editor.FilePath == null && string.IsNullOrWhiteSpace(body) && _editor.File.FrontMatter.Length == 0)
            return;
        if (!force && _editor.FilePath != null && File.Exists(_editor.FilePath) && File.GetLastWriteTimeUtc(_editor.FilePath) != _lastWriteUtc)
        {
            ShowConflict();
            return;
        }
        string path = EnsureFilePath();
        string temp = path + ".tmp";
        File.WriteAllBytes(temp, _editor.File.Encode(body));
        File.Move(temp, path, overwrite: true);
        _lastSavedText = text;
        _lastWriteUtc = File.GetLastWriteTimeUtc(path);
        sw.Stop();
        SaveText.Text = "Gespeichert";
        _saveInfo = $"Gespeichert {DateTime.Now:HH:mm:ss} ({sw.ElapsedMilliseconds} ms)";
        UpdateStatusLine();
        UpdateIndexEntry(path, text);
    }

    private void CheckExternalChange()
    {
        var path = _editor.FilePath;
        if (path == null || !File.Exists(path) || _conflict || File.GetLastWriteTimeUtc(path) == _lastWriteUtc)
            return;
        if (_editor.File.Compose(_editor.ExportBody()) == _lastSavedText)
            Open(path); // no local edits: just take the new version
        else
            ShowConflict();
    }

    private void ShowConflict()
    {
        _conflict = true;
        ConflictBar.Visibility = Visibility.Visible;
        SaveText.Text = "Konflikt";
    }

    private void OnReload(object sender, RoutedEventArgs e) => Open(_editor.FilePath!);

    private void OnForceSave(object sender, RoutedEventArgs e)
    {
        _conflict = false;
        ConflictBar.Visibility = Visibility.Collapsed;
        Save(force: true);
    }

    private void ShowOpenDialog()
    {
        var dialog = new OpenFileDialog { Filter = "Markdown (*.md)|*.md|Alle Dateien|*.*", InitialDirectory = _root };
        if (dialog.ShowDialog(this) == true)
        {
            Save(force: false);
            Open(dialog.FileName);
        }
    }

    // ----- Front matter: status, follow-up, tickets -----

    private Dictionary<string, string> Fields => FrontMatter.Parse(_editor.File.FrontMatter);

    private void SetField(string key, string? value)
    {
        EnsureFilePath();
        _editor.File.FrontMatter = FrontMatter.Set(_editor.File.FrontMatter, key, value);
        Save(force: false);
        UpdateHeader();
        UpdateSource();
    }

    private void SetStatus(StatusInfo? status)
    {
        SetField("status", status?.Key);
        _message = status == null ? "Status entfernt" : "Status: " + status.Label;
        UpdateStatusLine();
    }

    private void SetFollowUp(DateOnly? date)
    {
        SetField("follow_up", date?.ToString("yyyy-MM-dd"));
        _message = date == null ? "Wiedervorlage entfernt" : $"Wiedervorlage {date:dd.MM.yyyy}";
        UpdateStatusLine();
    }

    private void AddTicket(TicketRef ticket)
    {
        var ids = TicketSettings.FromFields(Fields).Where(t => t.Kind == ticket.Kind).Select(t => t.Id).ToList();
        if (!ids.Contains(ticket.Id))
            ids.Add(ticket.Id);
        SetField(ticket.Key, string.Join(", ", ids));
        _message = ticket.Label + " verknüpft";
        UpdateStatusLine();
    }

    private void RemoveTicket(TicketRef ticket)
    {
        var ids = TicketSettings.FromFields(Fields).Where(t => t.Kind == ticket.Kind && t.Id != ticket.Id).Select(t => t.Id).ToList();
        SetField(ticket.Key, ids.Count == 0 ? null : string.Join(", ", ids));
        _message = ticket.Label + " entfernt";
        UpdateStatusLine();
    }

    private void OpenTicket(TicketRef ticket)
    {
        string? url = _tickets.UrlFor(ticket);
        if (url == null)
        {
            _message = $"Keine URL für {ticket.Kind} hinterlegt (.notes.json im Notizordner)";
            UpdateStatusLine();
            return;
        }
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }

    private void UpdateHeader()
    {
        MetaPanel.Children.Clear();
        var fields = Fields;

        var status = Statuses.Find(fields.GetValueOrDefault("status"));
        MetaPanel.Children.Add(status != null
            ? Chip("●  " + status.Label, status.Brush, status.Background, "Status ändern (Strg+Umschalt+S)", ShowStatusPalette)
            : Chip("+ Status", null, null, "Status setzen (Strg+Umschalt+S)", ShowStatusPalette));

        if (fields.TryGetValue("follow_up", out var f) && DateOnly.TryParseExact(f, "yyyy-MM-dd", out var date))
        {
            bool due = date <= DateOnly.FromDateTime(DateTime.Today) && status != Statuses.Done;
            var brush = due ? Styles.DueForeground : Styles.QuoteForeground;
            MetaPanel.Children.Add(Chip($"⏱  {NoteInfo.FormatDate(date)}  ·  {date:dd.MM.yyyy}", brush, Tint(brush), "Wiedervorlage ändern (Strg+D)", ShowFollowUpPalette));
        }
        else
        {
            MetaPanel.Children.Add(Chip("+ Wiedervorlage", null, null, "Wiedervorlage setzen (Strg+D)", ShowFollowUpPalette));
        }

        foreach (var ticket in TicketSettings.FromFields(fields))
        {
            var t = ticket;
            MetaPanel.Children.Add(Chip(t.Label + "  ↗", Styles.LinkForeground, Tint(Styles.LinkForeground),
                (_tickets.UrlFor(t) ?? "Keine URL konfiguriert") + "\nKlick: öffnen  ·  Strg+T: verwalten", () => OpenTicket(t)));
        }
        MetaPanel.Children.Add(Chip("+ Ticket", null, null, "DevOps-Workitem oder Zendesk-Ticket verknüpfen (Strg+T)", ShowTicketPalette));

        string title = _editor.FilePath == null ? "Neue Notiz" : NoteInfo.FromText(_editor.FilePath, _editor.File.Compose(_editor.File.Body), DateTime.Now).Title;
        Title = title + " – BlobNotes";
    }

    private static Brush Tint(Brush brush)
    {
        var c = ((SolidColorBrush)brush).Color;
        return Styles.Frozen(Color.FromArgb(0x22, c.R, c.G, c.B));
    }

    private static Border Chip(string text, Brush? foreground, Brush? background, string toolTip, Action click)
    {
        var label = new TextBlock { Text = text, FontSize = 12.5 };
        var chip = new Border
        {
            Child = label,
            CornerRadius = new CornerRadius(11),
            Padding = new Thickness(10, 3, 10, 4),
            Margin = new Thickness(0, 0, 6, 6),
            Cursor = Cursors.Hand,
            ToolTip = toolTip,
            Background = background ?? Brushes.Transparent,
        };
        if (foreground != null)
        {
            label.Foreground = foreground;
        }
        else
        {
            label.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorTertiaryBrush");
            chip.BorderThickness = new Thickness(1);
            chip.SetResourceReference(Border.BorderBrushProperty, "ControlStrokeColorDefaultBrush");
        }
        chip.MouseLeftButtonUp += (_, e) => { click(); e.Handled = true; };
        return chip;
    }

    // ----- Layout -----

    private void CenterTextColumn()
    {
        double side = Math.Max(0, (Editor.ActualWidth - TextColumnWidth) / 2);
        Editor.Padding = new Thickness(side, 0, side, 0);
        HeaderPanel.Margin = new Thickness(side + DocumentInset, 18, side + DocumentInset, 2);
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, AlignHeaderWithText);
    }

    /// <summary>Lines the header chips up with the first character of the document (theme templates add their own insets).</summary>
    private void AlignHeaderWithText()
    {
        var first = Editor.Document.Blocks.OfType<System.Windows.Documents.Paragraph>().FirstOrDefault();
        if (first == null)
            return;
        var rect = first.ContentStart.GetCharacterRect(System.Windows.Documents.LogicalDirection.Forward);
        if (rect.IsEmpty)
            return;
        double left = Editor.TranslatePoint(new Point(rect.Left, 0), (UIElement)HeaderPanel.Parent).X;
        double right = Math.Max(0, (Editor.ActualWidth - TextColumnWidth) / 2) + DocumentInset;
        HeaderPanel.Margin = new Thickness(Math.Max(0, left), 18, right, 2);
    }

    private void ShowSource(bool show)
    {
        _sourceVisible = show;
        SplitterColumn.Width = new GridLength(show ? 1 : 0);
        SourceColumn.Width = show ? new GridLength(0.8, GridUnitType.Star) : new GridLength(0);
        UpdateSource();
    }

    private void ToggleSidebar()
    {
        bool visible = SidebarColumn.ActualWidth > 0;
        if (visible)
            _sidebarWidth = SidebarColumn.ActualWidth;
        SidebarColumn.Width = new GridLength(visible ? 0 : _sidebarWidth);
        SidebarSplitter.Visibility = visible ? Visibility.Collapsed : Visibility.Visible;
    }

    private void UpdateSource()
    {
        if (_sourceVisible)
            SourceBox.Text = _editor.File.Compose(_editor.ExportBody());
    }

    private void UpdateStatusLine()
    {
        string location = _editor.FilePath == null ? "Neue Notiz (wird beim ersten Speichern benannt)"
            : _editor.FilePath.StartsWith(_root, StringComparison.OrdinalIgnoreCase) ? Path.GetRelativePath(_root, _editor.FilePath) : _editor.FilePath;
        StatusLine.Text = string.Join("   ·   ", new[] { location, _startInfo, _loadInfo, _saveInfo, _message }.Where(s => s.Length > 0));
    }

    private void OnNewNoteClick(object sender, RoutedEventArgs e) => ShowNewNotePalette();
    private void OnJumpClick(object sender, MouseButtonEventArgs e) => ShowNotesPalette();
    private void OnCommandsClick(object sender, MouseButtonEventArgs e) => ShowCommandPalette();
}
