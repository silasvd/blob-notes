using System.IO;
using System.Windows;
using BlobNotes.Desktop;

namespace BlobNotes.Checks;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        bool selfTest = args.Length == 2 && args[0] == "--selftest";
        bool roundtrip = args.Length == 3 && args[0] == "--roundtrip";
        if (!selfTest && !roundtrip)
        {
            Console.Error.WriteLine("Usage: BlobNotes.Checks --selftest <report-file> | --roundtrip <notes-folder> <report-file>");
            return 2;
        }

        string reportPath = Path.GetFullPath(args[^1]);
        Directory.CreateDirectory(Path.GetDirectoryName(reportPath)!);
        var app = new App();
        app.InitializeComponent();
        app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        try
        {
            return selfTest ? SelfTest.Run(reportPath) : RoundtripCheck.Run(Path.GetFullPath(args[1]), reportPath);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            File.WriteAllText(reportPath, "ABBRUCH: " + ex);
            return 2;
        }
        finally
        {
            app.Shutdown();
        }
    }
}
