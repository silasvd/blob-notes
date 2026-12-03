using Microsoft.Win32;

namespace BlobNotes.Desktop;

public static class Theme
{
    /// <summary>Windows app theme at startup (the document colours are chosen once; the Fluent chrome follows live).</summary>
    public static bool IsDark { get; } = ReadIsDark();

    private static bool ReadIsDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int light && light == 0;
        }
        catch
        {
            return false;
        }
    }
}
