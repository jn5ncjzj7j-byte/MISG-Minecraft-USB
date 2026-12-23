using MISG.Setup;

namespace MISG.Setup;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new SetupBootstrapForm());
    }
}
