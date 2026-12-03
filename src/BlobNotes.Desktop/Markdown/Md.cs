using System.Windows;
using System.Windows.Documents;

namespace BlobNotes.Desktop.Markdown;

public enum BlockKind
{
    Normal,
    Code,
    Raw,
    Quote,
    Rule,
    Fold,
}

/// <summary>
/// Markdown semantics stored as attached properties on FlowDocument elements.
/// </summary>
public static class Md
{
    public static readonly DependencyProperty HeadingLevelProperty =
        DependencyProperty.RegisterAttached("HeadingLevel", typeof(int), typeof(Md), new PropertyMetadata(0));

    public static readonly DependencyProperty KindProperty =
        DependencyProperty.RegisterAttached("Kind", typeof(BlockKind), typeof(Md), new PropertyMetadata(BlockKind.Normal));

    public static readonly DependencyProperty CodeInfoProperty =
        DependencyProperty.RegisterAttached("CodeInfo", typeof(string), typeof(Md), new PropertyMetadata(""));

    public static readonly DependencyProperty CodeFenceProperty =
        DependencyProperty.RegisterAttached("CodeFence", typeof(string), typeof(Md), new PropertyMetadata("```"));

    /// <summary>Exact original source of a top-level block, including trailing blank lines.</summary>
    public static readonly DependencyProperty SourceChunkProperty =
        DependencyProperty.RegisterAttached("SourceChunk", typeof(string), typeof(Md), new PropertyMetadata(null));

    /// <summary>Markdown regenerated directly after import; used to detect whether a block was edited.</summary>
    public static readonly DependencyProperty RegenProperty =
        DependencyProperty.RegisterAttached("Regen", typeof(string), typeof(Md), new PropertyMetadata(null));

    public static readonly DependencyProperty OriginalIndexProperty =
        DependencyProperty.RegisterAttached("OriginalIndex", typeof(int), typeof(Md), new PropertyMetadata(-1));

    public static readonly DependencyProperty ListBulletProperty =
        DependencyProperty.RegisterAttached("ListBullet", typeof(string), typeof(Md), new PropertyMetadata("-"));

    public static readonly DependencyProperty OrderedDelimiterProperty =
        DependencyProperty.RegisterAttached("OrderedDelimiter", typeof(string), typeof(Md), new PropertyMetadata("."));

    public static readonly DependencyProperty IsLooseProperty =
        DependencyProperty.RegisterAttached("IsLoose", typeof(bool), typeof(Md), new PropertyMetadata(false));

    public static readonly DependencyProperty ColumnAlignProperty =
        DependencyProperty.RegisterAttached("ColumnAlign", typeof(string), typeof(Md), new PropertyMetadata(""));

    public static readonly DependencyProperty LinkUrlProperty =
        DependencyProperty.RegisterAttached("LinkUrl", typeof(string), typeof(Md), new PropertyMetadata(null));

    public static readonly DependencyProperty LinkTitleProperty =
        DependencyProperty.RegisterAttached("LinkTitle", typeof(string), typeof(Md), new PropertyMetadata(null));

    /// <summary>"inline", "angle" (&lt;url&gt;) or "bare" (plain URL autolink).</summary>
    public static readonly DependencyProperty LinkKindProperty =
        DependencyProperty.RegisterAttached("LinkKind", typeof(string), typeof(Md), new PropertyMetadata("inline"));

    public static readonly DependencyProperty ImageUrlProperty =
        DependencyProperty.RegisterAttached("ImageUrl", typeof(string), typeof(Md), new PropertyMetadata(null));

    public static readonly DependencyProperty ImageAltProperty =
        DependencyProperty.RegisterAttached("ImageAlt", typeof(string), typeof(Md), new PropertyMetadata(""));

    public static readonly DependencyProperty RawInlineProperty =
        DependencyProperty.RegisterAttached("RawInline", typeof(bool), typeof(Md), new PropertyMetadata(false));

    public static int GetHeadingLevel(DependencyObject o) => (int)o.GetValue(HeadingLevelProperty);
    public static void SetHeadingLevel(DependencyObject o, int v) => o.SetValue(HeadingLevelProperty, v);
    public static BlockKind GetKind(DependencyObject o) => (BlockKind)o.GetValue(KindProperty);
    public static void SetKind(DependencyObject o, BlockKind v) => o.SetValue(KindProperty, v);
    public static string GetCodeInfo(DependencyObject o) => (string)o.GetValue(CodeInfoProperty);
    public static void SetCodeInfo(DependencyObject o, string v) => o.SetValue(CodeInfoProperty, v);
    public static string GetCodeFence(DependencyObject o) => (string)o.GetValue(CodeFenceProperty);
    public static void SetCodeFence(DependencyObject o, string v) => o.SetValue(CodeFenceProperty, v);
    public static string? GetSourceChunk(DependencyObject o) => (string?)o.GetValue(SourceChunkProperty);
    public static void SetSourceChunk(DependencyObject o, string? v) => o.SetValue(SourceChunkProperty, v);
    public static string? GetRegen(DependencyObject o) => (string?)o.GetValue(RegenProperty);
    public static void SetRegen(DependencyObject o, string? v) => o.SetValue(RegenProperty, v);
    public static int GetOriginalIndex(DependencyObject o) => (int)o.GetValue(OriginalIndexProperty);
    public static void SetOriginalIndex(DependencyObject o, int v) => o.SetValue(OriginalIndexProperty, v);
    public static string GetListBullet(DependencyObject o) => (string)o.GetValue(ListBulletProperty);
    public static void SetListBullet(DependencyObject o, string v) => o.SetValue(ListBulletProperty, v);
    public static string GetOrderedDelimiter(DependencyObject o) => (string)o.GetValue(OrderedDelimiterProperty);
    public static void SetOrderedDelimiter(DependencyObject o, string v) => o.SetValue(OrderedDelimiterProperty, v);
    public static bool GetIsLoose(DependencyObject o) => (bool)o.GetValue(IsLooseProperty);
    public static void SetIsLoose(DependencyObject o, bool v) => o.SetValue(IsLooseProperty, v);
    public static string GetColumnAlign(DependencyObject o) => (string)o.GetValue(ColumnAlignProperty);
    public static void SetColumnAlign(DependencyObject o, string v) => o.SetValue(ColumnAlignProperty, v);
    public static string? GetLinkUrl(DependencyObject o) => (string?)o.GetValue(LinkUrlProperty);
    public static void SetLinkUrl(DependencyObject o, string? v) => o.SetValue(LinkUrlProperty, v);
    public static string? GetLinkTitle(DependencyObject o) => (string?)o.GetValue(LinkTitleProperty);
    public static void SetLinkTitle(DependencyObject o, string? v) => o.SetValue(LinkTitleProperty, v);
    public static string GetLinkKind(DependencyObject o) => (string)o.GetValue(LinkKindProperty);
    public static void SetLinkKind(DependencyObject o, string v) => o.SetValue(LinkKindProperty, v);
    public static string? GetImageUrl(DependencyObject o) => (string?)o.GetValue(ImageUrlProperty);
    public static void SetImageUrl(DependencyObject o, string? v) => o.SetValue(ImageUrlProperty, v);
    public static string GetImageAlt(DependencyObject o) => (string)o.GetValue(ImageAltProperty);
    public static void SetImageAlt(DependencyObject o, string v) => o.SetValue(ImageAltProperty, v);
    public static bool GetRawInline(DependencyObject o) => (bool)o.GetValue(RawInlineProperty);
    public static void SetRawInline(DependencyObject o, bool v) => o.SetValue(RawInlineProperty, v);

    // Fold data lives on the BlockUIContainer (not in its child), because WPF undo/redo
    // recreates embedded UIElements as empty Grids but keeps the container's local values.
    public static readonly DependencyProperty FoldMarkdownProperty =
        DependencyProperty.RegisterAttached("FoldMarkdown", typeof(string), typeof(Md), new PropertyMetadata(""));
    public static readonly DependencyProperty FoldFirstProperty =
        DependencyProperty.RegisterAttached("FoldFirst", typeof(int), typeof(Md), new PropertyMetadata(-1));
    public static readonly DependencyProperty FoldLastProperty =
        DependencyProperty.RegisterAttached("FoldLast", typeof(int), typeof(Md), new PropertyMetadata(-1));
    public static readonly DependencyProperty FoldBlocksProperty =
        DependencyProperty.RegisterAttached("FoldBlocks", typeof(int), typeof(Md), new PropertyMetadata(0));

    public static string GetFoldMarkdown(DependencyObject o) => (string)o.GetValue(FoldMarkdownProperty);
    public static void SetFoldMarkdown(DependencyObject o, string v) => o.SetValue(FoldMarkdownProperty, v);
    public static int GetFoldFirst(DependencyObject o) => (int)o.GetValue(FoldFirstProperty);
    public static void SetFoldFirst(DependencyObject o, int v) => o.SetValue(FoldFirstProperty, v);
    public static int GetFoldLast(DependencyObject o) => (int)o.GetValue(FoldLastProperty);
    public static void SetFoldLast(DependencyObject o, int v) => o.SetValue(FoldLastProperty, v);
    public static int GetFoldBlocks(DependencyObject o) => (int)o.GetValue(FoldBlocksProperty);
    public static void SetFoldBlocks(DependencyObject o, int v) => o.SetValue(FoldBlocksProperty, v);

    public static bool IsFold(DependencyObject o) => o is BlockUIContainer && GetKind(o) == BlockKind.Fold;

    /// <summary>Marker of an imported hard line break ("\\" or two spaces); null means soft break.</summary>
    public static readonly DependencyProperty HardBreakProperty =
        DependencyProperty.RegisterAttached("HardBreak", typeof(string), typeof(Md), new PropertyMetadata(null));
    public static string? GetHardBreak(DependencyObject o) => (string?)o.GetValue(HardBreakProperty);
    public static void SetHardBreak(DependencyObject o, string? v) => o.SetValue(HardBreakProperty, v);

    public const char TaskOpen = '☐';
    public const char TaskDone = '☑';

    public static bool IsTaskGlyph(char c) => c == TaskOpen || c == TaskDone;
}
