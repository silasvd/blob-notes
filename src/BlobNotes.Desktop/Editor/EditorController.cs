using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BlobNotes.Desktop.Markdown;
using WBlock = System.Windows.Documents.Block;
using WList = System.Windows.Documents.List;

namespace BlobNotes.Desktop.Editor;

/// <summary>
/// Adds Markdown behavior to a WPF RichTextBox. Every document mutation runs inside
/// BeginChange/EndChange so that it forms exactly one undo step.
/// </summary>
public sealed class EditorController
{
    private static readonly string[] ImageExtensions = [".png", ".jpg", ".jpeg", ".gif", ".bmp"];

    private string _prefix = "";

    public RichTextBox Box { get; }
    public MarkdownFile File { get; private set; } = MarkdownFile.Parse("");
    public string? FilePath { get; set; }
    public string? BaseFolder => FilePath == null ? null : Path.GetDirectoryName(FilePath);

    /// <summary>Called when an operation needs a file location, e.g. before storing a pasted screenshot.</summary>
    public Func<string>? EnsureFilePath { get; set; }

    public event Action<string>? Status;

    public EditorController(RichTextBox box)
    {
        Box = box;
        Box.AcceptsTab = true;
        Box.IsDocumentEnabled = false;
        Box.PreviewKeyDown += OnPreviewKeyDown;
        Box.PreviewMouseLeftButtonDown += OnPreviewMouseLeftButtonDown;
        DataObject.AddPastingHandler(Box, OnPasting);
        Box.TextChanged += (_, e) =>
        {
            if (e.UndoAction is UndoAction.Undo or UndoAction.Redo)
                Embedded.Repair(Box.Document, BaseFolder);
        };
    }

    // ----- Load / export -----

    public void Load(MarkdownFile file, string? path, bool loadImages = true)
    {
        File = file;
        FilePath = path;
        var importer = new MarkdownImporter(BaseFolder, loadImages);
        var blocks = importer.Import(file.Body, out _prefix);

        var document = CreateDocument();
        foreach (var block in blocks)
            document.Blocks.Add(block);
        if (document.Blocks.Count == 0)
            document.Blocks.Add(new Paragraph());
        Box.Document = document;
        Box.CaretPosition = document.ContentStart;
    }

    public static FlowDocument CreateDocument() => new()
    {
        FontFamily = Styles.TextFont,
        FontSize = 15,
        PagePadding = new Thickness(40, 8, 40, 80),
        LineHeight = double.NaN,
    };

    public string ExportBody() => MarkdownExporter.ExportTopLevel(Box.Document.Blocks, _prefix);

    // ----- Keyboard -----

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        var modifiers = Keyboard.Modifiers;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;

        if (modifiers == ModifierKeys.Control)
        {
            switch (key)
            {
                case Key.Return:
                    ToggleTask();
                    e.Handled = true;
                    return;
                case Key.OemPeriod:
                    ToggleFold();
                    e.Handled = true;
                    return;
                case >= Key.D0 and <= Key.D6:
                    SetHeading(key - Key.D0);
                    e.Handled = true;
                    return;
                // Formatting without a Markdown equivalent is disabled to keep files clean.
                case Key.U or Key.E or Key.R or Key.J or Key.L or Key.OemOpenBrackets or Key.OemCloseBrackets:
                    e.Handled = true;
                    return;
            }
        }

        if (modifiers == ModifierKeys.None && key == Key.Return)
            e.Handled = HandleEnter();
        else if (modifiers == ModifierKeys.None && key == Key.Space)
            e.Handled = HandleMarkdownShortcut();
    }

    internal bool HandleEnter()
    {
        var caret = Box.CaretPosition;
        var p = caret.Paragraph;
        if (p == null || !Box.Selection.IsEmpty)
            return false;

        string text = TextOf(p);
        bool atEnd = new TextRange(caret, p.ContentEnd).Text.Length == 0;

        if (Md.GetKind(p) == BlockKind.Code)
        {
            Change(() =>
            {
                if (atEnd && (text.Length == 0 || text.EndsWith('\n')) && p.Inlines.LastInline is LineBreak lastBreak)
                {
                    p.Inlines.Remove(lastBreak);
                    var next = new Paragraph();
                    InsertBlockAfter(p, next);
                    Box.CaretPosition = next.ContentStart;
                }
                else
                {
                    EditingCommands.EnterLineBreak.Execute(null, Box);
                }
            });
            return true;
        }

        if (Md.GetKind(p) == BlockKind.Normal && Md.GetHeadingLevel(p) == 0 && atEnd && text.StartsWith("```") && p.Parent is FlowDocument)
        {
            Change(() =>
            {
                new TextRange(p.ContentStart, p.ContentEnd).Text = "";
                Restyle(p, x => Styles.ApplyCode(x, text[3..].Trim(), "```"));
            });
            return true;
        }

        if (p.Parent is ListItem item && item.Blocks.FirstBlock == p)
        {
            bool isTask = text.Length > 0 && Md.IsTaskGlyph(text[0]);
            string content = isTask ? text[1..] : text;
            if (content.Trim().Length == 0)
            {
                Change(() =>
                {
                    if (isTask)
                        new TextRange(p.ContentStart, p.ContentEnd).Text = "";
                    LeaveList(item);
                });
                return true;
            }
            if (isTask)
            {
                Change(() =>
                {
                    EditingCommands.EnterParagraphBreak.Execute(null, Box);
                    var newParagraph = Box.CaretPosition.Paragraph;
                    if (newParagraph != null && newParagraph != p)
                    {
                        new TextRange(newParagraph.ContentStart, newParagraph.ContentStart).Text = Md.TaskOpen + " ";
                        Box.CaretPosition = newParagraph.ContentEnd;
                    }
                });
                return true;
            }
            return false;
        }

        if (Md.GetHeadingLevel(p) > 0 && atEnd)
        {
            Change(() =>
            {
                var next = new Paragraph();
                InsertBlockAfter(p, next);
                Box.CaretPosition = next.ContentStart;
            });
            return true;
        }

        return false;
    }

    private void LeaveList(ListItem item)
    {
        var list = (WList)item.Parent;
        if (list.Parent is ListItem)
            EditingCommands.DecreaseIndentation.Execute(null, Box);
        else if (list.MarkerStyle == TextMarkerStyle.Decimal)
            EditingCommands.ToggleNumbering.Execute(null, Box);
        else if (list.MarkerStyle == TextMarkerStyle.None)
        {
            // ToggleBullets on a marker-less task list first turns it into bullets; the second call leaves the list.
            EditingCommands.ToggleBullets.Execute(null, Box);
            EditingCommands.ToggleBullets.Execute(null, Box);
        }
        else
            EditingCommands.ToggleBullets.Execute(null, Box);
    }

    /// <summary>Markdown typed at the start of a paragraph is converted when Space is pressed.</summary>
    internal bool HandleMarkdownShortcut()
    {
        var caret = Box.CaretPosition;
        var p = caret.Paragraph;
        if (p == null || !Box.Selection.IsEmpty || Md.GetKind(p) != BlockKind.Normal || Md.GetHeadingLevel(p) > 0)
            return false;

        string before = new TextRange(p.ContentStart, caret).Text;
        bool inList = p.Parent is ListItem;

        if (before.Length is >= 1 and <= 6 && before.All(c => c == '#'))
        {
            Change(() =>
            {
                new TextRange(p.ContentStart, caret).Text = "";
                Restyle(p, x => Styles.ApplyHeading(x, before.Length));
            });
            return true;
        }
        if (!inList && before is "-" or "*" or "+" or "1.")
        {
            Change(() =>
            {
                new TextRange(p.ContentStart, caret).Text = "";
                (before == "1." ? EditingCommands.ToggleNumbering : EditingCommands.ToggleBullets).Execute(null, Box);
            });
            return true;
        }
        if (before is "[]" or "[ ]" or "- [ ]" or "- []")
        {
            Change(() =>
            {
                new TextRange(p.ContentStart, caret).Text = "";
                if (!inList)
                    EditingCommands.ToggleBullets.Execute(null, Box);
                var target = Box.CaretPosition.Paragraph ?? p;
                new TextRange(target.ContentStart, target.ContentStart).Text = Md.TaskOpen + " ";
                Box.CaretPosition = target.ContentEnd;
            });
            return true;
        }
        return false;
    }

    // ----- Commands -----

    public void SetHeading(int level)
    {
        var p = Box.CaretPosition.Paragraph;
        if (p == null || Md.GetKind(p) != BlockKind.Normal)
            return;
        Change(() => Restyle(p, x => Styles.ApplyHeading(x, level)));
    }

    public void ToggleTask()
    {
        var p = Box.CaretPosition.Paragraph;
        if (p == null || Md.GetKind(p) != BlockKind.Normal || Md.GetHeadingLevel(p) > 0)
            return;

        Change(() =>
        {
            if (p.Parent is ListItem item && item.Blocks.FirstBlock == p)
            {
                if (!ToggleGlyph(p))
                    new TextRange(p.ContentStart, p.ContentStart).Text = Md.TaskOpen + " ";
            }
            else if (p.Parent is FlowDocument)
            {
                EditingCommands.ToggleBullets.Execute(null, Box);
                var target = Box.CaretPosition.Paragraph ?? p;
                new TextRange(target.ContentStart, target.ContentStart).Text = Md.TaskOpen + " ";
            }
        });
    }

    private static bool ToggleGlyph(Paragraph p)
    {
        var glyph = GlyphPosition(p);
        if (glyph == null)
            return false;
        char current = glyph.GetTextInRun(LogicalDirection.Forward)[0];
        glyph.DeleteTextInRun(1);
        glyph.InsertTextInRun((current == Md.TaskOpen ? Md.TaskDone : Md.TaskOpen).ToString());
        return true;
    }

    private static TextPointer? GlyphPosition(Paragraph p)
    {
        if (p.Parent is not ListItem item || item.Blocks.FirstBlock != p)
            return null;
        for (var pos = p.ContentStart; pos != null && pos.CompareTo(p.ContentEnd) < 0; pos = pos.GetNextContextPosition(LogicalDirection.Forward))
        {
            var context = pos.GetPointerContext(LogicalDirection.Forward);
            if (context == TextPointerContext.Text)
            {
                string run = pos.GetTextInRun(LogicalDirection.Forward);
                return run.Length > 0 && Md.IsTaskGlyph(run[0]) ? pos : null;
            }
            if (context is TextPointerContext.EmbeddedElement or TextPointerContext.None)
                return null;
        }
        return null;
    }

    public bool ToggleFold()
    {
        var top = TopLevelBlock(Box.CaretPosition);
        if (top == null)
            return false;

        if (top is Paragraph heading && Md.GetHeadingLevel(heading) > 0)
        {
            if (heading.NextBlock is BlockUIContainer folded && Md.IsFold(folded))
            {
                Unfold(folded);
                return true;
            }
            return Fold(heading);
        }

        for (var b = top.PreviousBlock; b != null; b = b.PreviousBlock)
        {
            if (b is Paragraph h && Md.GetHeadingLevel(h) > 0)
                return Fold(h);
        }
        return false;
    }

    public bool Fold(Paragraph heading)
    {
        int level = Md.GetHeadingLevel(heading);
        var blocks = new List<WBlock>();
        for (var b = heading.NextBlock; b != null; b = b.NextBlock)
        {
            if (b is Paragraph h && Md.GetHeadingLevel(h) is > 0 and var l && l <= level)
                break;
            blocks.Add(b);
        }
        if (blocks.Count == 0)
            return false;

        string markdown = MarkdownExporter.ExportTopLevel(blocks);
        var container = new BlockUIContainer(new Grid());
        Md.SetKind(container, BlockKind.Fold);
        Md.SetFoldMarkdown(container, markdown);
        Md.SetFoldFirst(container, FirstIndex(blocks[0]));
        Md.SetFoldLast(container, LastIndex(blocks[^1]));
        Md.SetFoldBlocks(container, blocks.Count);
        ((Grid)container.Child).Children.Add(Embedded.FoldVisual(container));

        Change(() =>
        {
            foreach (var b in blocks)
                Box.Document.Blocks.Remove(b);
            Box.Document.Blocks.InsertAfter(heading, container);
            Box.CaretPosition = heading.ContentEnd;
        });
        return true;
    }

    public void Unfold(BlockUIContainer container)
    {
        if (!Md.IsFold(container))
            return;
        // Negative offsets never count as contiguous, so separators stay as stored in the fold.
        int first = Md.GetFoldFirst(container);
        int offset = first >= 0 ? first : -1_000_000;
        var blocks = new MarkdownImporter(BaseFolder).Import(Md.GetFoldMarkdown(container), out _, offset);

        Change(() =>
        {
            WBlock anchor = container;
            foreach (var b in blocks)
            {
                Box.Document.Blocks.InsertAfter(anchor, b);
                anchor = b;
            }
            Box.Document.Blocks.Remove(container);
            if (blocks.Count > 0)
                Box.CaretPosition = blocks[0].ContentStart;
        });
    }

    public void UnfoldAll()
    {
        BlockUIContainer? next;
        while ((next = Box.Document.Blocks.OfType<BlockUIContainer>().FirstOrDefault(Md.IsFold)) != null)
            Unfold(next);
    }

    private static int FirstIndex(WBlock b) => Md.IsFold(b) ? Md.GetFoldFirst(b) : Md.GetSourceChunk(b) == null ? -1 : Md.GetOriginalIndex(b);
    private static int LastIndex(WBlock b) => Md.IsFold(b) ? Md.GetFoldLast(b) : Md.GetSourceChunk(b) == null ? -1 : Md.GetOriginalIndex(b);

    // ----- Paste and images -----

    private void OnPasting(object sender, DataObjectPastingEventArgs e)
    {
        var data = e.DataObject;
        bool hasText = data.GetDataPresent(DataFormats.UnicodeText) || data.GetDataPresent(DataFormats.Text);

        if (!hasText)
        {
            var image = TryGetImage(data);
            if (image != null)
            {
                e.CancelCommand();
                InsertImage(image);
                return;
            }
            if (data.GetDataPresent(DataFormats.FileDrop) && data.GetData(DataFormats.FileDrop) is string[] files)
            {
                var images = files.Where(f => ImageExtensions.Contains(Path.GetExtension(f).ToLowerInvariant())).ToList();
                if (images.Count > 0)
                {
                    e.CancelCommand();
                    foreach (var file in images)
                        InsertImageFile(file);
                    return;
                }
            }
            return;
        }

        string text = (data.GetData(DataFormats.UnicodeText) ?? data.GetData(DataFormats.Text)) as string ?? "";
        var p = Box.CaretPosition.Paragraph;
        if (p != null && Md.GetKind(p) is BlockKind.Code or BlockKind.Raw)
        {
            e.CancelCommand();
            InsertCodeText(text);
            return;
        }
        // Rich formatting from other applications has no reliable Markdown equivalent.
        e.FormatToApply = DataFormats.UnicodeText;
    }

    private static BitmapSource? TryGetImage(IDataObject data)
    {
        try
        {
            if (data.GetDataPresent("PNG") && data.GetData("PNG") is Stream png)
            {
                var decoder = new PngBitmapDecoder(png, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                return decoder.Frames[0];
            }
            if (data.GetDataPresent(DataFormats.Bitmap) && data.GetData(DataFormats.Bitmap) is BitmapSource bitmap)
            {
                // Clipboard DIBs often carry an undefined alpha channel; screenshots are opaque.
                var opaque = new FormatConvertedBitmap(bitmap, PixelFormats.Bgr32, null, 0);
                opaque.Freeze();
                return opaque;
            }
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or System.Runtime.InteropServices.COMException or FileFormatException)
        {
        }
        return null;
    }

    public string InsertImage(BitmapSource image)
    {
        string assets = AssetsFolder();
        string name = UniqueName(assets, DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"), ".png");
        string target = Path.Combine(assets, name);
        string temp = target + ".tmp";
        using (var stream = new FileStream(temp, FileMode.CreateNew))
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            encoder.Save(stream);
        }
        System.IO.File.Move(temp, target);
        InsertImageInline("assets/" + name);
        Status?.Invoke($"Bild gespeichert: assets/{name}");
        return target;
    }

    private void InsertImageFile(string source)
    {
        string assets = AssetsFolder();
        string name = UniqueName(assets, Path.GetFileNameWithoutExtension(source).Replace(' ', '-'), Path.GetExtension(source).ToLowerInvariant());
        System.IO.File.Copy(source, Path.Combine(assets, name));
        InsertImageInline("assets/" + name);
    }

    private string AssetsFolder()
    {
        string folder = BaseFolder ?? Path.GetDirectoryName(EnsureFilePath?.Invoke() ?? throw new InvalidOperationException("Kein Speicherort"))!;
        string assets = Path.Combine(folder, "assets");
        Directory.CreateDirectory(assets);
        return assets;
    }

    private static string UniqueName(string folder, string stem, string extension)
    {
        string name = stem + extension;
        for (int i = 2; System.IO.File.Exists(Path.Combine(folder, name)); i++)
            name = $"{stem}-{i}{extension}";
        return name;
    }

    private void InsertImageInline(string url)
    {
        Change(() =>
        {
            if (!Box.Selection.IsEmpty)
                Box.Selection.Text = "";

            var pos = Box.CaretPosition;
            var p = pos.Paragraph;
            if (p == null || Md.GetKind(p) != BlockKind.Normal || Md.GetHeadingLevel(p) > 0)
            {
                var top = TopLevelBlock(pos);
                var fresh = new Paragraph();
                if (top != null)
                    InsertBlockAfter(top, fresh);
                else
                    Box.Document.Blocks.Add(fresh);
                pos = fresh.ContentStart;
            }
            else if (new TextRange(p.ContentStart, pos).Text.Length > 0)
            {
                pos = pos.InsertParagraphBreak();
            }

            var container = ImageFactory.Create(url, "", BaseFolder, true, pos);
            var after = container.ElementEnd.InsertParagraphBreak();
            Box.CaretPosition = after;
        });
    }

    private void InsertCodeText(string text)
    {
        Change(() =>
        {
            if (!Box.Selection.IsEmpty)
                Box.Selection.Text = "";
            var pos = Box.CaretPosition;
            var lines = text.Replace("\r\n", "\n").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                if (i > 0)
                    pos = pos.InsertLineBreak();
                if (lines[i].Length > 0)
                {
                    var range = new TextRange(pos, pos) { Text = lines[i] };
                    pos = range.End;
                }
            }
            Box.CaretPosition = pos;
        });
    }

    // ----- Mouse -----

    private void OnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        var point = e.GetPosition(Box);

        if (VisualTreeHelper.HitTest(Box, point)?.VisualHit is DependencyObject hit)
        {
            for (var v = hit; v != null; v = VisualTreeHelper.GetParent(v) ?? LogicalTreeHelper.GetParent(v))
            {
                if (v is BlockUIContainer container && Md.IsFold(container))
                {
                    Unfold(container);
                    e.Handled = true;
                    return;
                }
                if (v == Box)
                    break;
            }
        }

        var pos = Box.GetPositionFromPoint(point, false);
        if (pos == null)
            return;

        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            for (var element = pos.Parent as TextElement; element != null; element = element.Parent as TextElement)
            {
                if (element is Hyperlink link)
                {
                    OpenLink(Md.GetLinkUrl(link) ?? link.NavigateUri?.OriginalString);
                    e.Handled = true;
                    return;
                }
            }
        }

        var p = pos.Paragraph;
        if (p != null && GlyphPosition(p) is { } glyph)
        {
            var glyphEnd = glyph.GetPositionAtOffset(1)!;
            if (pos.CompareTo(glyph) >= 0 && pos.CompareTo(glyphEnd) <= 0)
            {
                Change(() => ToggleGlyph(p));
                e.Handled = true;
            }
        }
    }

    private void OpenLink(string? url)
    {
        if (url == null || !Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https" or "mailto"))
        {
            Status?.Invoke("Link wird nicht geöffnet: nur http, https und mailto sind erlaubt.");
            return;
        }
        Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
    }

    // ----- Helpers -----

    private void Change(Action action)
    {
        Box.BeginChange();
        try
        {
            action();
        }
        finally
        {
            Box.EndChange();
        }
    }

    private void InsertBlockAfter(WBlock existing, WBlock block)
    {
        if (existing.SiblingBlocks is { } siblings)
            siblings.InsertAfter(existing, block);
        else
            Box.Document.Blocks.Add(block);
    }

    /// <summary>
    /// WPF's undo stack does not record property changes on existing elements. A style change therefore
    /// replaces the paragraph with a restyled copy; insert, content move and removal are all undoable.
    /// </summary>
    private Paragraph Restyle(Paragraph old, Action<Paragraph> style)
    {
        int caretOffset = Box.CaretPosition.Paragraph == old ? old.ContentStart.GetOffsetToPosition(Box.CaretPosition) : -1;
        var fresh = new Paragraph();
        var values = old.GetLocalValueEnumerator();
        while (values.MoveNext())
        {
            if (!values.Current.Property.ReadOnly)
                fresh.SetValue(values.Current.Property, values.Current.Value);
        }
        style(fresh);
        InsertBlockAfter(old, fresh);
        while (old.Inlines.FirstInline is { } inline)
        {
            old.Inlines.Remove(inline);
            fresh.Inlines.Add(inline);
        }
        old.SiblingBlocks!.Remove(old);
        if (caretOffset >= 0)
            Box.CaretPosition = fresh.ContentStart.GetPositionAtOffset(caretOffset) ?? fresh.ContentEnd;
        return fresh;
    }

    public static WBlock? TopLevelBlock(TextPointer pos)
    {
        DependencyObject? current = pos.Parent;
        while (current is TextElement element && element.Parent is not FlowDocument)
            current = element.Parent;
        return current as WBlock;
    }

    private static string TextOf(Paragraph p) => MarkdownExporter.PlainText(p.Inlines);
}
