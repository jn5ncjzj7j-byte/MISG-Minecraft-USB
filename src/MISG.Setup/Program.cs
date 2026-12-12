using MISG.Host;

namespace MISG.Setup;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new PortableSetupForm());
    }
}
