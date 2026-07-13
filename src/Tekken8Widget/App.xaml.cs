using System.Windows;
using System.Windows.Forms;
using Application = System.Windows.Application;

namespace Tekken8Widget;

public partial class App : Application
{
    private NotifyIcon? _trayIcon;
    private MainWindow? _mainWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Not shown here - MainWindow shows/hides itself once Tekken 8's process is detected.
        _mainWindow = new MainWindow();

        // Pulled from the running exe itself (its ApplicationIcon, set in the csproj) rather than a
        // loose file path - PublishSingleFile embeds "Resource" items inside the exe, so a file at
        // Assets/Icons/TRB12.ico wouldn't actually exist on disk next to a published build.
        string exePath = System.Diagnostics.Process.GetCurrentProcess().MainModule!.FileName!;
        _trayIcon = new NotifyIcon
        {
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(exePath),
            Visible = true,
            Text = "TRB12 (Tekken Rank Bar 12)",
        };

        // "Always show" needs an entry point outside the bar itself - it's the only way to turn
        // that setting on again once the bar is hidden with "Only over Tekken 8" active.
        var alwaysShowItem = new ToolStripMenuItem("Always show") { CheckOnClick = false };
        alwaysShowItem.Click += (_, _) => _mainWindow.ViewModel.AlwaysShow = !_mainWindow.ViewModel.AlwaysShow;

        var menu = new ContextMenuStrip();
        menu.Opening += (_, _) => alwaysShowItem.Checked = _mainWindow.ViewModel.AlwaysShow;
        menu.Items.Add(alwaysShowItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => Shutdown());
        _trayIcon.ContextMenuStrip = menu;

        // NotifyIcon only opens its ContextMenuStrip automatically on a right-click - a left-click
        // has to show it manually, there's no built-in option for that.
        _trayIcon.MouseClick += (_, args) =>
        {
            if (args.Button == MouseButtons.Left)
                menu.Show(System.Windows.Forms.Cursor.Position);
        };
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _trayIcon?.Dispose();
        base.OnExit(e);
    }
}
