namespace ClarityAgent;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        using var trayApp = new ClarityAgentTrayApp(
            new ReplayFileLocator(ReplayFileLocator.GetDefaultReplaysDirectory()),
            new ReplayLauncher());

        trayApp.Start();
        Application.Run();
    }
}
