using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using BlobNotes.Desktop.Editor;

namespace BlobNotes.Desktop.Markdown;

/// <summary>
/// Embedded visuals (images, rules, fold markers) are always wrapped in a Grid host.
/// WPF undo/redo restores embedded elements as empty Grids; <see cref="Repair"/> refills them
/// from the container's attached properties without creating a new undo unit.
/// </summary>
public static class Embedded
{
    public static Grid Host(UIElement content)
    {
        var grid = new Grid();
        grid.Children.Add(content);
        return grid;
    }

    public static UIElement RuleVisual() => new Border
    {
        Height = 1,
        Background = Styles.RuleBrush,
        Margin = new Thickness(0, 8, 0, 8),
    };

    public static UIElement FoldVisual(BlockUIContainer c) => new FoldMarker(Md.GetFoldBlocks(c));

    public static void Repair(FlowDocument document, string? baseFolder)
    {
        foreach (var block in document.Blocks)
            Repair(block, baseFolder);
    }

    private static void Repair(Block block, string? baseFolder)
    {
        switch (block)
        {
            case BlockUIContainer c when c.Child is Grid { Children.Count: 0 } grid:
                if (Md.GetKind(c) == BlockKind.Fold)
                    grid.Children.Add(FoldVisual(c));
                else if (Md.GetKind(c) == BlockKind.Rule)
                    grid.Children.Add(RuleVisual());
                break;
            case Paragraph p:
                foreach (var inline in p.Inlines)
                    Repair(inline, baseFolder);
                break;
            case Section s:
                foreach (var b in s.Blocks) Repair(b, baseFolder);
                break;
            case List l:
                foreach (var item in l.ListItems)
                    foreach (var b in item.Blocks) Repair(b, baseFolder);
                break;
            case Table t:
                foreach (var group in t.RowGroups)
                    foreach (var row in group.Rows)
                        foreach (var cell in row.Cells)
                            foreach (var b in cell.Blocks) Repair(b, baseFolder);
                break;
        }
    }

    private static void Repair(Inline inline, string? baseFolder)
    {
        switch (inline)
        {
            case InlineUIContainer c when c.Child is Grid { Children.Count: 0 } grid && Md.GetImageUrl(c) is { } url:
                grid.Children.Add(ImageFactory.CreateVisual(url, Md.GetImageAlt(c), baseFolder));
                break;
            case Span span:
                foreach (var child in span.Inlines)
                    Repair(child, baseFolder);
                break;
        }
    }
}
