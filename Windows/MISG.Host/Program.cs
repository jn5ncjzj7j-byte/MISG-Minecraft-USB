namespace MISG.Host;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        var backgroundLaunch = args.Any(arg => arg.Equals("--background", StringComparison.OrdinalIgnoreCase));
        Application.Run(new MainForm(backgroundLaunch));
    }
}
