using System.IO;
using System.Windows;

namespace BlobNotes.Desktop;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var args = e.Args;
        bool demo = args.Length > 0 && args[0] == "--demo";
        string? arg = args.Length > 0 && !demo ? Path.GetFullPath(args[0]) : null;
        string? path = null;
        string root;
        if (arg != null && Directory.Exists(arg))
            root = arg;
        else if (arg != null)
            (path, root) = (arg, Path.GetDirectoryName(arg)!);
        else
            root = FindSampleFolder() ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Notes");

        var window = new MainWindow(root, path);
        MainWindow = window;
        window.Show();

        if (demo)
        {
            int step = 0;
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(args.Length > 1 && double.TryParse(args[1], System.Globalization.CultureInfo.InvariantCulture, out var s) ? s : 3) };
            timer.Tick += (_, _) =>
            {
                window.DemoStep(++step);
                if (step >= 6)
                    timer.Stop();
            };
            timer.Start();
        }
    }

    private static string? FindSampleFolder()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var candidate = Path.Combine(dir.FullName, "samples", "Notes");
            if (Directory.Exists(candidate))
                return candidate;
            dir = dir.Parent;
        }
        return null;
    }
}
