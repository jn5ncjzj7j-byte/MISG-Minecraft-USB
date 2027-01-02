namespace MISG.Host;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        var webOnly = args.Any(arg => arg.Equals("--web-only", StringComparison.OrdinalIgnoreCase));
        var backgroundLaunch = args.Any(arg => arg.Equals("--background", StringComparison.OrdinalIgnoreCase));
        UpdateChecker.Start();
        Application.Run(new MainForm(backgroundLaunch, webOnly));
    }
}