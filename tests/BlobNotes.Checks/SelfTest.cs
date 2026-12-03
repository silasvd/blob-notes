using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using BlobNotes.Desktop;
using BlobNotes.Desktop.Editor;
using BlobNotes.Desktop.Markdown;

namespace BlobNotes.Checks;

/// <summary>Automated checks against a real RichTextBox: run with --selftest &lt;report-file&gt;.</summary>
public static class SelfTest
{
    public const string Sample = """
        ---
        status: waiting
        follow_up: 2026-11-02
        ---

        # Login nach Tokenwechsel

        Fehler tritt nach dem **zweiten** Request auf, siehe *Log* und `AuthClient`.
        Zweite Zeile mit ~~altem Plan~~ und [DevOps #18432](https://dev.azure.com/org/project/_workitems/edit/18432).

        ## Aufgaben

        - [ ] Mit abgelaufenem Token reproduzieren
        - [x] Fehlerfall dokumentieren
        - [ ] Rückfrage an Support
          - Unterpunkt mit Detail

        1. Erster Schritt
        2. Zweiter Schritt

        ## Untersuchung

        > Zitat aus dem Ticket
        > über zwei Zeilen

        ```powershell
        docker compose up -d
          Get-Content .\log.txt -Tail 20
        ```

        | Umgebung | Status |
        | --- | :---: |
        | Test | ok |
        | Prod | **offen** |

        ![Screenshot](assets/beispiel.png)

        <details><summary>HTML bleibt erhalten</summary>Inhalt</details>

        ---

        Link ohne Klammern: https://example.zendesk.com/agent/tickets/7318

        ## Ergebnis
        Noch offen.
        """;

    private static readonly List<string> Log = [];
    private static int _failures;

    public static int Run(string reportPath)
    {
        string folder = Directory.CreateTempSubdirectory("BlobNotesSelfTest-").FullName;
        try
        {
            return RunInFolder(reportPath, folder);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    private static int RunInFolder(string reportPath, string folder)
    {
        string notePath = Path.Combine(folder, "note.md");

        var box = new RichTextBox();
        var window = new Window
        {
            Content = box, Width = 900, Height = 700, Left = -20000, Top = -20000,
            ShowInTaskbar = false, WindowStyle = WindowStyle.None,
        };
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        window.Show();
        window.Activate();
        box.Focus();
        var editor = new EditorController(box) { EnsureFilePath = () => notePath };

        string crlfSample = Sample.Replace("\n", "\r\n").Replace("\r\r\n", "\r\n") + "\r\n";
        string lfSample = Sample.Replace("\r\n", "\n") + "\n";

        Step("Roundtrip LF unverändert", () =>
        {
            Load(editor, lfSample, notePath);
            Equal(lfSample, editor.File.Compose(editor.ExportBody()));
        });

        Step("Roundtrip CRLF + BOM unverändert", () =>
        {
            var bytes = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(Encoding.UTF8.GetBytes(crlfSample)).ToArray();
            var file = MarkdownFile.Parse(bytes);
            editor.Load(file, notePath);
            Equal(Convert.ToBase64String(bytes), Convert.ToBase64String(file.Encode(editor.ExportBody())));
        });

        Step("Aufgabe abhaken ändert nur eine Zeile, Undo stellt wieder her", () =>
        {
            Load(editor, lfSample, notePath);
            Caret(box, FindParagraph(box, "Mit abgelaufenem Token"));
            editor.ToggleTask();
            string changed = editor.ExportBody();
            Contains(changed, "- [x] Mit abgelaufenem Token reproduzieren");
            DiffLines(MarkdownFile.Parse(lfSample).Body, changed, maxChangedLines: 1);
            box.Undo();
            Equal(MarkdownFile.Parse(lfSample).Body, editor.ExportBody());
            box.Redo();
            Contains(editor.ExportBody(), "- [x] Mit abgelaufenem Token");
        });

        Step("Text bearbeiten: nur betroffener Block wird neu erzeugt", () =>
        {
            Load(editor, lfSample, notePath);
            var p = FindParagraph(box, "Noch offen.");
            box.CaretPosition = p.ContentEnd;
            box.BeginChange();
            new TextRange(p.ContentEnd, p.ContentEnd).Text = " Jetzt mit *Stern*.";
            box.EndChange();
            string changed = editor.ExportBody();
            Contains(changed, @"Noch offen. Jetzt mit \*Stern\*.");
            DiffLines(MarkdownFile.Parse(lfSample).Body, changed, maxChangedLines: 1);
        });

        Step("Überschrift per Befehl, Undo", () =>
        {
            Load(editor, lfSample, notePath);
            Caret(box, FindParagraph(box, "Noch offen."));
            editor.SetHeading(3);
            Contains(editor.ExportBody(), "### Noch offen.");
            box.Undo();
            Equal(MarkdownFile.Parse(lfSample).Body, editor.ExportBody());
        });

        Step("Einklappen/Aufklappen mit Undo/Redo verlustfrei", () =>
        {
            Load(editor, lfSample, notePath);
            string original = MarkdownFile.Parse(lfSample).Body;
            Caret(box, FindParagraph(box, "Untersuchung"));
            True(editor.ToggleFold(), "Fold ausgeführt");
            True(FoldCount(box) == 1, "Platzhalter vorhanden");
            True(!DocumentText(box).Contains("Zitat aus dem Ticket"), "Inhalt ausgeblendet");
            Equal(original, editor.ExportBody());
            box.Undo();
            True(FoldCount(box) == 0, "Undo entfernt Platzhalter");
            Equal(original, editor.ExportBody());
            box.Redo();
            True(FoldVisualsIntact(box), "Platzhalter nach Redo sichtbar");
            True(FoldCount(box) == 1, "Redo faltet erneut");
            Equal(original, editor.ExportBody());
            Caret(box, FindParagraph(box, "Untersuchung"));
            True(editor.ToggleFold(), "Unfold ausgeführt");
            True(FoldCount(box) == 0, "Aufgeklappt");
            Equal(original, editor.ExportBody());
            box.Undo();
            True(FoldCount(box) == 1, "Undo Aufklappen");
            Equal(original, editor.ExportBody());
        });

        Step("Verschachtelt falten (H1 über gefaltetem H2) und alles aufklappen", () =>
        {
            Load(editor, lfSample, notePath);
            string original = MarkdownFile.Parse(lfSample).Body;
            Caret(box, FindParagraph(box, "Aufgaben"));
            editor.ToggleFold();
            Caret(box, FindParagraph(box, "Login nach Tokenwechsel"));
            editor.ToggleFold();
            True(box.Document.Blocks.Count == 2, "Nur Überschrift + Platzhalter sichtbar");
            Equal(original, editor.ExportBody());
            editor.UnfoldAll();
            True(FoldCount(box) == 0, "Alles aufgeklappt");
            Equal(original, editor.ExportBody());
        });

        Step("Bearbeiten nach Einklappen bleibt korrekt", () =>
        {
            Load(editor, lfSample, notePath);
            Caret(box, FindParagraph(box, "Aufgaben"));
            editor.ToggleFold();
            var p = FindParagraph(box, "Noch offen.");
            box.BeginChange();
            new TextRange(p.ContentEnd, p.ContentEnd).Text = " Erledigt.";
            box.EndChange();
            string changed = editor.ExportBody();
            Contains(changed, "Noch offen. Erledigt.");
            Contains(changed, "- [ ] Mit abgelaufenem Token reproduzieren");
            DiffLines(MarkdownFile.Parse(lfSample).Body, changed, maxChangedLines: 1);
        });

        Step("Screenshot einfügen: Datei + relativer Link, Undo/Redo", () =>
        {
            Load(editor, lfSample, notePath);
            var p = FindParagraph(box, "Noch offen.");
            box.CaretPosition = p.ContentEnd;
            string file = editor.InsertImage(TestBitmap());
            True(File.Exists(file), "PNG geschrieben");
            string url = "assets/" + Path.GetFileName(file);
            string changed = editor.ExportBody();
            Contains(changed, $"Noch offen.\n\n![]({url})\n");
            box.Undo();
            Equal(MarkdownFile.Parse(lfSample).Body, editor.ExportBody());
            box.Redo();
            True(FindImage(box, url)?.Child is Grid { Children.Count: 1 } host && host.Children[0] is Image, "Bild nach Redo sichtbar");
            Contains(editor.ExportBody(), $"![]({url})");

            File.WriteAllText(notePath, editor.File.Compose(editor.ExportBody()));
            Load(editor, File.ReadAllText(notePath), notePath);
            var image = FindImage(box, url);
            True(image?.Child is Grid { Children.Count: 1 } g && g.Children[0] is Image { Source: BitmapSource }, "Bild nach erneutem Öffnen sichtbar");
        });

        Step("Enter in Aufgabe erzeugt neue Aufgabe; leere Aufgabe beendet Liste", () =>
        {
            Load(editor, lfSample, notePath);
            var p = FindParagraph(box, "Fehlerfall dokumentieren");
            box.CaretPosition = p.ContentEnd;
            True(editor.HandleEnter(), "Enter behandelt");
            new TextRange(box.CaretPosition, box.CaretPosition).Text = "Neue Aufgabe";
            Contains(editor.ExportBody(), "- [x] Fehlerfall dokumentieren\n- [ ] Neue Aufgabe\n");
            box.CaretPosition = box.CaretPosition.Paragraph!.ContentEnd;
            True(editor.HandleEnter(), "Enter 2");
            True(editor.HandleEnter(), "Enter auf leerer Aufgabe");
            True(box.CaretPosition.Paragraph?.Parent is FlowDocument, "Liste verlassen");
        });

        Step("Markdown-Kürzel beim Tippen: '## ' und '[] '", () =>
        {
            Load(editor, "Text\n", notePath);
            var p = FindParagraph(box, "Text");
            box.CaretPosition = p.ContentEnd;
            Enter(editor);
            new TextRange(box.CaretPosition, box.CaretPosition).Text = "##";
            box.CaretPosition = box.CaretPosition.Paragraph!.ContentEnd;
            True(editor.HandleMarkdownShortcut(), "## erkannt");
            new TextRange(box.CaretPosition, box.CaretPosition).Text = "Kapitel";
            box.CaretPosition = box.CaretPosition.Paragraph!.ContentEnd;
            True(editor.HandleEnter(), "Enter nach Überschrift");
            new TextRange(box.CaretPosition, box.CaretPosition).Text = "[]";
            box.CaretPosition = box.CaretPosition.Paragraph!.ContentEnd;
            True(editor.HandleMarkdownShortcut(), "[] erkannt");
            new TextRange(box.CaretPosition, box.CaretPosition).Text = "Aufgabe";
            Equal("Text\n\n## Kapitel\n\n- [ ] Aufgabe\n", editor.ExportBody());
        });

        Step("Codeblock per ``` und Enter", () =>
        {
            Load(editor, "Start\n", notePath);
            box.CaretPosition = FindParagraph(box, "Start").ContentEnd;
            Enter(editor);
            new TextRange(box.CaretPosition, box.CaretPosition).Text = "```sql";
            box.CaretPosition = box.CaretPosition.Paragraph!.ContentEnd;
            True(editor.HandleEnter(), "Code erkannt");
            new TextRange(box.CaretPosition, box.CaretPosition).Text = "select 1";
            box.CaretPosition = box.CaretPosition.Paragraph!.ContentEnd;
            Enter(editor);
            new TextRange(box.CaretPosition, box.CaretPosition).Text = "from x";
            Equal("Start\n\n```sql\nselect 1\nfrom x\n```\n", editor.ExportBody());
        });

        Step("Neu erzeugtes Markdown hat dieselbe Bedeutung (HTML-Vergleich, schwieriger Korpus)", () =>
        {
            var errors = new List<string>();
            foreach (var (name, md) in Corpus)
            {
                try { Load(editor, md, notePath); }
                catch (Exception ex) { errors.Add($"[{name}] {ex}"); continue; }
                if (editor.ExportBody() != MarkdownFile.Parse(md).Body)
                    errors.Add($"[{name}] Unveränderter Roundtrip nicht byte-genau:\n{Visible(editor.ExportBody())}");
                foreach (var block in box.Document.Blocks)
                    block.ClearValue(Md.SourceChunkProperty);
                string regenerated = editor.ExportBody();
                string a = Markdig.Markdown.ToHtml(MarkdownFile.Parse(md).Body, MarkdownImporter.Pipeline);
                string b = Markdig.Markdown.ToHtml(regenerated, MarkdownImporter.Pipeline);
                if (a != b)
                    errors.Add($"[{name}]\nNeu erzeugt:\n{Visible(regenerated)}\nHTML original:\n{a}\nHTML neu:\n{b}");
            }
            if (errors.Count > 0)
                throw new Exception($"{errors.Count}/{Corpus.Length} Beispiele weichen ab:\n" + string.Join("\n", errors));
        });

        Step("Mehrstufiges Undo/Redo über gemischte Aktionen", () =>
        {
            Load(editor, lfSample, notePath);
            string s0 = editor.ExportBody();
            Caret(box, FindParagraph(box, "Untersuchung"));
            editor.ToggleFold();
            Caret(box, FindParagraph(box, "Noch offen."));
            editor.SetHeading(2);
            string s2 = editor.ExportBody();
            Caret(box, FindParagraph(box, "Mit abgelaufenem Token"));
            editor.ToggleTask();
            string s3 = editor.ExportBody();
            box.Undo(); box.Undo(); box.Undo();
            Equal(s0, editor.ExportBody());
            True(FoldCount(box) == 0, "kein Fold nach 3x Undo");
            box.Redo(); box.Redo();
            Equal(s2, editor.ExportBody());
            True(FoldCount(box) == 1 && FoldVisualsIntact(box), "Fold nach Redo sichtbar");
            box.Redo();
            Equal(s3, editor.ExportBody());
        });

        Step("Performance: großes Dokument (2.000 Blöcke) laden und exportieren", () =>
        {
            var sb = new StringBuilder();
            for (int i = 0; i < 400; i++)
                sb.Append($"## Abschnitt {i}\n\nText **{i}** mit [Link](https://example.com/{i}).\n\n- [ ] Aufgabe {i}\n- [x] Erledigt {i}\n\n```\ncode {i}\n```\n\n");
            string big = sb.ToString();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Load(editor, lfSample, notePath);
            long small = sw.ElapsedMilliseconds;
            sw.Restart();
            Load(editor, big, notePath);
            long load = sw.ElapsedMilliseconds;
            sw.Restart();
            string exported = editor.ExportBody();
            long export = sw.ElapsedMilliseconds;
            Equal(big, exported);
            Log.Add($"    Typische Notiz ({lfSample.Length / 1024.0:0.0} KB, inkl. Layout): {small} ms | Groß ({big.Length / 1024} KB, 2.000 Blöcke): Laden+Layout {load} ms, Export {export} ms");
        });

        Step("Seitenleiste lässt sich ohne Layout-Schleife verkleinern und vergrößern", () =>
        {
            string layoutPath = Path.Combine(folder, "layout.md");
            File.WriteAllText(layoutPath, lfSample.Replace("follow_up: 2026-11-02", "follow_up: 2026-11-02\ndevops: 18432\nzendesk: 7318"));
            var layoutWindow = new MainWindow(folder, layoutPath)
            {
                Width = 1280, Height = 840, Left = -20000, Top = -20000,
                ShowInTaskbar = false, ShowActivated = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
            };
            try
            {
                layoutWindow.Show();
                PumpLayout();
                double initialWidth = layoutWindow.SidebarColumn.ActualWidth;
                int sizeChanges = 0;
                layoutWindow.Editor.SizeChanged += (_, _) =>
                {
                    if (++sizeChanges > 100)
                        throw new InvalidOperationException("Editor-Layout stabilisiert sich nicht.");
                };
                var splitter = layoutWindow.SidebarSplitter;
                splitter.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
                for (int direction = 0; direction < 2; direction++)
                {
                    if (direction == 1)
                        True(layoutWindow.SidebarColumn.ActualWidth > initialWidth + 300, "Seitenleiste lässt sich verbreitern");
                    for (int i = 0; i < 40; i++)
                    {
                        sizeChanges = 0;
                        splitter.RaiseEvent(new DragDeltaEventArgs(direction == 0 ? 15 : -15, 0) { RoutedEvent = Thumb.DragDeltaEvent });
                        layoutWindow.UpdateLayout();
                        PumpLayout();
                    }
                }
                splitter.RaiseEvent(new DragCompletedEventArgs(0, 0, false) { RoutedEvent = Thumb.DragCompletedEvent });
                True(Math.Abs(layoutWindow.SidebarColumn.ActualWidth - initialWidth) < 10, "Seitenleiste lässt sich zurückziehen");
            }
            finally
            {
                layoutWindow.Close();
            }
        });

        window.Close();
        Log.Insert(0, _failures == 0 ? "ALLE TESTS BESTANDEN" : $"{_failures} TEST(S) FEHLGESCHLAGEN");
        File.WriteAllText(reportPath, string.Join(Environment.NewLine, Log));
        return _failures == 0 ? 0 : 1;
    }

    private static readonly (string Name, string Markdown)[] Corpus =
    [
        ("Beispiel", Sample + "\n"),
        ("Escapes", "Preis 5 * 3 = 15, a_b_c und snake_case, \\*kein Fett\\*, 1\\. kein Punkt.\n\n\\# keine Überschrift\n\nPfad C:\\Temp\\x und `code mit * und _`.\n"),
        ("Listen", "- a\n- b\n  - b1\n  - b2\n    1. tief\n- c\n\n3. drei\n4. vier\n\n* Stern\n* Liste\n\n1) Klammer\n2) Liste\n"),
        ("Lose Liste", "- erster Punkt\n\n  mit zweitem Absatz\n\n- zweiter Punkt\n"),
        ("Aufgaben", "- [ ] offen\n- [x] erledigt mit **fett**\n  - [ ] Unteraufgabe\n- normaler Punkt\n"),
        ("Inline", "**fett** *kursiv* ***beides*** ~~weg~~ `x` [Link](https://a.b/c?d=1&e=2 \"Titel\") <https://auto.link> und https://bare.example.com/x.\n"),
        ("Überschriften", "# H1 #\n\nSetext\n======\n\n### H3 mit `code` und *kursiv*\n\n###### H6\n"),
        ("Code", "```\nohne Sprache\n```\n\n~~~js\nconst a = 1;\n~~~\n\n    eingerückter Code\n    zweite Zeile\n\n````md\n```\nverschachtelt\n```\n````\n"),
        ("Tabelle", "| a | b \\| c | rechts |\n|:--|:-:|--:|\n| 1 | **2** | `3` |\n| x | | z |\n"),
        ("Zitat", "> Zitat\n> - mit Liste\n>\n> und Absatz\n\n> > verschachtelt\n"),
        ("HTML/Referenzen", "<div>\nroh\n</div>\n\nText mit <b>inline html</b>.\n\n[ref]: https://example.com\n\nSiehe [ref].\n"),
        ("Umbrüche", "Zeile eins  \nZeile zwei\\\nZeile drei\nZeile vier\n"),
        ("Sonderzeichen", "Ampersand & &amp; &copy; < 3 > 2, Umlaute äöüß, Emoji 😀, Tab\tEnde.\n"),
        ("Bilder", "![Alt Text](assets/a%20b.png \"Titel\") und ![](https://x.y/z.png)\n"),
    ];

    private static void Step(string name, Action action)
    {
        try
        {
            action();
            Log.Add("OK    " + name);
        }
        catch (Exception ex)
        {
            _failures++;
            Log.Add("FAIL  " + name + Environment.NewLine + "      " + (ex.GetType() == typeof(Exception) ? ex.Message : ex.ToString()).Replace("\n", "\n      "));
        }
    }

    private static void PumpLayout()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => frame.Continue = false);
        Dispatcher.PushFrame(frame);
    }

    private static void Load(EditorController editor, string text, string path)
    {
        editor.Load(MarkdownFile.Parse(text), path);
        editor.Box.UpdateLayout();
        editor.Box.Focus();
    }

    private static void Equal(string expected, string actual)
    {
        if (expected != actual)
            throw new Exception("Erwartet:\n" + Visible(expected) + "\nTatsächlich:\n" + Visible(actual));
    }

    private static void Contains(string text, string part)
    {
        if (!text.Contains(part))
            throw new Exception($"'{Visible(part)}' fehlt in:\n{Visible(text)}");
    }

    private static void True(bool condition, string message)
    {
        if (!condition)
            throw new Exception("Bedingung verletzt: " + message);
    }

    private static void DiffLines(string original, string changed, int maxChangedLines)
    {
        var a = original.Split('\n');
        var b = changed.Split('\n');
        int diff = a.Length != b.Length ? int.MaxValue : a.Zip(b).Count(x => x.First != x.Second);
        if (diff > maxChangedLines)
            throw new Exception($"Zu viele geänderte Zeilen ({(diff == int.MaxValue ? "Zeilenanzahl" : diff)}):\n{Visible(changed)}");
    }

    private static string Visible(string s) => s.Replace("\r", "\\r").Replace("\n", "\\n\n");

    private static Paragraph FindParagraph(RichTextBox box, string startsWith) =>
        AllParagraphs(box.Document.Blocks).FirstOrDefault(p => MarkdownExporter.PlainText(p.Inlines).TrimStart('☐', '☑', ' ').StartsWith(startsWith))
        ?? throw new Exception("Absatz nicht gefunden: " + startsWith);

    private static IEnumerable<Paragraph> AllParagraphs(BlockCollection blocks)
    {
        foreach (var block in blocks)
        {
            switch (block)
            {
                case Paragraph p:
                    yield return p;
                    break;
                case Section s:
                    foreach (var x in AllParagraphs(s.Blocks)) yield return x;
                    break;
                case List l:
                    foreach (var item in l.ListItems)
                        foreach (var x in AllParagraphs(item.Blocks)) yield return x;
                    break;
            }
        }
    }

    private static InlineUIContainer? FindImage(RichTextBox box, string url) =>
        AllParagraphs(box.Document.Blocks).SelectMany(p => p.Inlines.OfType<InlineUIContainer>()).FirstOrDefault(c => Md.GetImageUrl(c) == url);

    private static void Caret(RichTextBox box, Paragraph p) => box.CaretPosition = p.ContentStart.GetPositionAtOffset(1) ?? p.ContentStart;

    private static int FoldCount(RichTextBox box) => box.Document.Blocks.OfType<BlockUIContainer>().Count(Md.IsFold);

    private static bool FoldVisualsIntact(RichTextBox box) =>
        box.Document.Blocks.OfType<BlockUIContainer>().Where(Md.IsFold).All(c => c.Child is Grid g && g.Children.OfType<FoldMarker>().Any());

    /// <summary>Like a real Enter key press: controller first, otherwise the RichTextBox default.</summary>
    private static void Enter(EditorController editor)
    {
        if (!editor.HandleEnter())
            EditingCommands.EnterParagraphBreak.Execute(null, editor.Box);
    }

    private static string DocumentText(RichTextBox box) => new TextRange(box.Document.ContentStart, box.Document.ContentEnd).Text;

    private static BitmapSource TestBitmap()
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.SteelBlue, null, new Rect(0, 0, 320, 120));
            dc.DrawText(new FormattedText("Screenshot", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface("Segoe UI"), 28, Brushes.White, 1.0), new Point(20, 40));
        }
        var bitmap = new RenderTargetBitmap(320, 120, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }
}
