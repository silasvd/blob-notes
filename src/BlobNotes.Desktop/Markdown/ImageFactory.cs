using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BlobNotes.Desktop.Markdown;

public static class ImageFactory
{
    public const double MaxDisplayWidth = 860;

    public static string? Resolve(string url, string? baseFolder)
    {
        if (baseFolder == null || url.Contains("://"))
            return null;
        string decoded = Uri.UnescapeDataString(url).Replace('/', Path.DirectorySeparatorChar);
        return Path.GetFullPath(Path.Combine(baseFolder, decoded));
    }

    public static InlineUIContainer Create(string url, string alt, string? baseFolder, bool load = true, TextPointer? insertAt = null)
    {
        UIElement child = Embedded.Host(load ? CreateVisual(url, alt, baseFolder) : new TextBlock { Text = alt });
        var container = insertAt == null ? new InlineUIContainer(child) : new InlineUIContainer(child, insertAt);
        container.BaselineAlignment = BaselineAlignment.Bottom;
        Md.SetImageUrl(container, url);
        Md.SetImageAlt(container, alt);
        return container;
    }

    public static UIElement CreateVisual(string url, string alt, string? baseFolder)
    {
        string? path = Resolve(url, baseFolder);
        if (path != null && File.Exists(path))
        {
            try
            {
                var bitmap = Load(path);
                double width = Math.Min(bitmap.PixelWidth / DisplayScale, MaxDisplayWidth);
                return new Image
                {
                    Source = bitmap,
                    Width = width,
                    Stretch = Stretch.Uniform,
                    ToolTip = url,
                    Margin = new Thickness(0, 4, 0, 4),
                };
            }
            catch (Exception ex) when (ex is IOException or NotSupportedException or UnauthorizedAccessException)
            {
                return Placeholder($"Bild kann nicht geladen werden: {url}");
            }
        }
        return Placeholder($"Bild fehlt: {url}");
    }

    private static BitmapSource Load(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.StreamSource = stream;
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }

    private static UIElement Placeholder(string text) => new Border
    {
        BorderBrush = Brushes.IndianRed,
        BorderThickness = new Thickness(1),
        Padding = new Thickness(6, 2, 6, 2),
        Child = new TextBlock { Text = text, Foreground = Brushes.IndianRed },
    };

    /// <summary>Screenshots are physical pixels; showing them at device-independent size avoids oversized images on scaled displays.</summary>
    public static double DisplayScale { get; set; } = 1.0;
}
