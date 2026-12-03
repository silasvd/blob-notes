using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows.Controls;
using BlobNotes.Desktop.Markdown;
using BlobNotes.Desktop.Editor;

namespace BlobNotes.Checks;

/// <summary>Read-only check: import + export every *.md below a folder and report whether the bytes stay identical.</summary>
public static class RoundtripCheck
{
    public static int Run(string folder, string reportPath)
    {
        var report = new StringBuilder();
        var editor = new EditorController(new RichTextBox());
        int same = 0, diff = 0;
        long totalMs = 0;
        var files = Directory.EnumerateFiles(folder, "*.md", SearchOption.AllDirectories)
            .Where(f => !f.Contains(Path.DirectorySeparatorChar + ".git" + Path.DirectorySeparatorChar)).ToList();
        foreach (var path in files)
        {
            try
            {
                var bytes = File.ReadAllBytes(path);
                var sw = Stopwatch.StartNew();
                var file = MarkdownFile.Parse(bytes);
                editor.Load(file, path, loadImages: false);
                var output = file.Encode(editor.ExportBody());
                sw.Stop();
                totalMs += sw.ElapsedMilliseconds;
                if (bytes.AsSpan().SequenceEqual(output))
                {
                    same++;
                    continue;
                }
                diff++;
                string a = Encoding.UTF8.GetString(bytes), b = Encoding.UTF8.GetString(output);
                int i = 0;
                while (i < a.Length && i < b.Length && a[i] == b[i]) i++;
                int line = a.Take(i).Count(c => c == '\n') + 1;
                report.AppendLine($"ABWEICHUNG {path} (Zeile {line})");
                report.AppendLine("  Original: " + Snip(a, i));
                report.AppendLine("  Export:   " + Snip(b, i));
            }
            catch (Exception ex)
            {
                diff++;
                report.AppendLine($"FEHLER {path}: {ex.Message}");
            }
        }
        report.Insert(0, $"{files.Count} Dateien, {same} identisch, {diff} abweichend, {totalMs} ms gesamt{Environment.NewLine}");
        File.WriteAllText(reportPath, report.ToString());
        return diff == 0 ? 0 : 1;
    }

    private static string Snip(string s, int at)
    {
        int start = Math.Max(0, at - 30);
        return s.Substring(start, Math.Min(80, s.Length - start)).Replace("\r", "\\r").Replace("\n", "\\n");
    }
}
