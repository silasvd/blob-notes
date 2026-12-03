using System.IO;
using System.Net.Http;
using System.Windows;
using Velopack;
using Velopack.Exceptions;
using Velopack.Sources;

namespace BlobNotes.Desktop;

public partial class App : Application
{
    private const string ReleaseRepositoryUrl = "https://github.com/silasvd/blob-notes";
    private static bool _velopackInitialized;

    [STAThread]
    private static void Main(string[] args)
    {
        VelopackApp.Build().Run();
        _velopackInitialized = true;

        var app = new App();
        app.InitializeComponent();
        app.Run();
    }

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
        if (_velopackInitialized)
            window.Loaded += async (_, _) => await CheckForUpdatesAsync(e.Args);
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

    private async Task CheckForUpdatesAsync(string[] startupArgs)
    {
        try
        {
            var manager = new UpdateManager(new GithubSource(ReleaseRepositoryUrl, accessToken: null, prerelease: true));
            if (!manager.IsInstalled)
                return;

            if (manager.CurrentVersion?.IsPrerelease != true)
                manager = new UpdateManager(new GithubSource(ReleaseRepositoryUrl, accessToken: null, prerelease: false));

            var update = await manager.CheckForUpdatesAsync();
            if (update is null)
                return;

            var version = update.TargetFullRelease.Version;
            if (MessageBox.Show(
                    MainWindow,
                    $"Version {version} ist verfuegbar. Jetzt herunterladen und neu starten?",
                    "BlobNotes-Update",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Information) != MessageBoxResult.Yes)
                return;

            await manager.DownloadUpdatesAsync(update);
            manager.ApplyUpdatesAndRestart(update.TargetFullRelease, startupArgs);
        }
        catch (HttpRequestException exception)
        {
            ShowUpdateError(exception);
        }
        catch (TaskCanceledException exception)
        {
            ShowUpdateError(exception);
        }
        catch (IOException exception)
        {
            ShowUpdateError(exception);
        }
        catch (ChecksumFailedException exception)
        {
            ShowUpdateError(exception);
        }
    }

    private void ShowUpdateError(Exception exception)
    {
        MessageBox.Show(
            MainWindow,
            $"Das Update konnte nicht geprueft oder geladen werden. BlobNotes bleibt unveraendert.{Environment.NewLine}{exception.Message}",
            "BlobNotes-Update",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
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
