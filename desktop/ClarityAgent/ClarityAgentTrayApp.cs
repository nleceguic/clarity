using Microsoft.AspNetCore.Builder;

namespace ClarityAgent;

/// <summary>
/// The agent's visible presence: a system tray icon (so it's never a silent background process)
/// with a "Quit" option, plus the local HTTP endpoint from <see cref="ClarityAgentWebApp"/>. Not
/// unit tested directly -- NotifyIcon requires a real Windows desktop session and an STA message
/// loop, which is exactly what desktop/README.md's manual test steps cover; the HTTP logic it
/// wraps is fully covered by <see cref="ClarityAgentWebApp"/>'s own tests.
/// </summary>
public sealed class ClarityAgentTrayApp : IDisposable
{
    public const int DefaultPort = 53214;

    private readonly WebApplication _webApp;
    private readonly NotifyIcon _trayIcon;

    public ClarityAgentTrayApp(IReplayFileLocator locator, IReplayLauncher launcher, int port = DefaultPort)
    {
        _webApp = ClarityAgentWebApp.Build(locator, launcher, $"http://127.0.0.1:{port}");

        var quitMenuItem = new ToolStripMenuItem("Quit");
        quitMenuItem.Click += (_, _) => Application.Exit();

        var contextMenu = new ContextMenuStrip();
        contextMenu.Items.Add(quitMenuItem);

        _trayIcon = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = "Clarity Desktop Agent",
            ContextMenuStrip = contextMenu,
            Visible = true,
        };
    }

    public void Start() => _ = _webApp.RunAsync();

    public void Dispose()
    {
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _webApp.StopAsync().GetAwaiter().GetResult();
        _webApp.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }
}
