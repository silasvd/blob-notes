using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace BlobNotes.Desktop.Editor;

/// <summary>Visual placeholder for a folded section. The folded Markdown is stored on the container (Md.FoldMarkdown).</summary>
public sealed class FoldMarker : Border
{
    public FoldMarker(int blockCount)
    {
        Cursor = Cursors.Hand;
        Background = Markdown.Styles.FoldBackground;
        BorderBrush = Markdown.Styles.FoldBorder;
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(4);
        Padding = new Thickness(8, 1, 8, 1);
        Margin = new Thickness(0, 0, 0, 4);
        HorizontalAlignment = HorizontalAlignment.Left;
        ToolTip = "Klicken oder Strg+. zum Aufklappen";
        Child = new TextBlock
        {
            Text = $"▸ {blockCount} {(blockCount == 1 ? "Block" : "Blöcke")} eingeklappt",
            Foreground = Markdown.Styles.FoldForeground,
            FontSize = 12,
        };
    }
}
