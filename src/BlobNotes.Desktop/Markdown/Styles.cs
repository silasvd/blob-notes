using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace BlobNotes.Desktop.Markdown;

public static class Styles
{
    private static readonly bool Dark = Theme.IsDark;

    // Segoe UI Symbol before the system fallback keeps ☐/☑ monochrome and equally sized (otherwise ☑ comes from the emoji font).
    public static readonly FontFamily TextFont = new("Segoe UI Variable Text, Segoe UI, Segoe UI Symbol");
    public static readonly FontFamily MonoFont = new("Cascadia Mono, Consolas, Courier New");
    public static readonly Brush CodeBackground = Pick(0xF3F4F6, 0x2A2C30);
    public static readonly Brush RawForeground = Pick(0x8A8F98, 0x8A8F98);
    public static readonly Brush QuoteBorder = Pick(0xD0D5DC, 0x4A505A);
    public static readonly Brush QuoteForeground = Pick(0x5A616C, 0xA9B0BB);
    public static readonly Brush DoneForeground = Pick(0x2E8B57, 0x5CC08A);
    public static readonly Brush LinkForeground = Pick(0x0F6CBD, 0x6CB8F6);
    public static readonly Brush DueForeground = Pick(0xC42B1C, 0xFF99A4);
    public static readonly Brush HeadingForeground = Pick(0x1B1F24, 0xF2F3F5);
    public static readonly Brush TableBorder = Pick(0xDEE2E7, 0x3A3E45);
    public static readonly Brush RuleBrush = Pick(0xDEE2E7, 0x3A3E45);
    public static readonly Brush FoldBackground = Pick(0xEEF2F8, 0x26303D);
    public static readonly Brush FoldBorder = Pick(0xC5D0E0, 0x3B4A5E);
    public static readonly Brush FoldForeground = Pick(0x4A5A70, 0xB4C3D8);

    private static readonly double[] HeadingSizes = [0, 28, 21, 17.5, 15.5, 15, 14.5];

    public static Brush Frozen(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    public static Brush Rgb(int rgb) => Frozen(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));

    private static Brush Pick(int light, int dark) => Rgb(Dark ? dark : light);

    public static bool IsMono(FontFamily? family) => family != null && family.Source == MonoFont.Source;

    public static void ApplyHeading(Paragraph p, int level)
    {
        Md.SetHeadingLevel(p, level);
        if (level > 0)
        {
            p.FontSize = HeadingSizes[Math.Clamp(level, 1, 6)];
            p.FontWeight = FontWeights.Bold;
            p.Foreground = HeadingForeground;
            p.Margin = level switch
            {
                1 => new Thickness(0, 8, 0, 12),
                2 => new Thickness(0, 26, 0, 6),
                _ => new Thickness(0, 18, 0, 4),
            };
        }
        else
        {
            p.ClearValue(TextElement.FontSizeProperty);
            p.ClearValue(TextElement.FontWeightProperty);
            p.ClearValue(TextElement.ForegroundProperty);
            p.ClearValue(Block.MarginProperty);
        }
    }

    public static void ApplyCode(Paragraph p, string info, string fence)
    {
        Md.SetKind(p, BlockKind.Code);
        Md.SetCodeInfo(p, info);
        Md.SetCodeFence(p, fence);
        p.FontFamily = MonoFont;
        p.FontSize = 13;
        p.Background = CodeBackground;
        p.Padding = new Thickness(12, 8, 12, 8);
    }

    public static void ClearCode(Paragraph p)
    {
        Md.SetKind(p, BlockKind.Normal);
        p.ClearValue(Md.CodeInfoProperty);
        p.ClearValue(Md.CodeFenceProperty);
        p.ClearValue(TextElement.FontFamilyProperty);
        p.ClearValue(TextElement.FontSizeProperty);
        p.ClearValue(TextElement.BackgroundProperty);
        p.ClearValue(Block.PaddingProperty);
    }

    public static void ApplyRaw(Paragraph p)
    {
        Md.SetKind(p, BlockKind.Raw);
        p.FontFamily = MonoFont;
        p.FontSize = 12.5;
        p.Foreground = RawForeground;
        p.ToolTip = "Nicht unterstütztes Markdown – wird unverändert gespeichert";
    }

    public static void ApplyQuote(Section s)
    {
        Md.SetKind(s, BlockKind.Quote);
        s.BorderBrush = QuoteBorder;
        s.BorderThickness = new Thickness(3, 0, 0, 0);
        s.Padding = new Thickness(14, 0, 0, 0);
        s.Foreground = QuoteForeground;
    }

    public static void ApplyInlineCode(TextElement run)
    {
        run.FontFamily = MonoFont;
        run.Background = CodeBackground;
    }
}
