using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Cyph3rfall;
using Cyph3rfall.Localization;

namespace Cyph3rfall.Services;

/// <summary>
/// Manages the system tray icon and context menu.
/// </summary>
public sealed class TrayService : IDisposable
{
    private readonly StartupService _startup;
    private readonly NotifyIcon _notify;
    private UiStrings _strings;
    private ToolStripMenuItem? _startNowItem;
    private ToolStripMenuItem? _launchAtLoginItem;
    private ToolStripMenuItem? _settingsItem;
    private ToolStripMenuItem? _quitItem;

    public event EventHandler? StartNowRequested;
    public event EventHandler? SettingsRequested;
    public event EventHandler? ExitRequested;

    public TrayService(StartupService startup, UiStrings? strings = null)
    {
        _startup = startup;
        _strings = strings ?? UiStrings.SimplifiedChinese;

        _notify = new NotifyIcon
        {
            Icon = CreateTrayIcon(),
            Text = "Cyph3rfall",
            Visible = true,
            ContextMenuStrip = BuildContextMenu()
        };

        _notify.MouseClick += OnMouseClick;
    }

    // ── Left-click: start rain ───────────────────────────────────────────────

    private void OnMouseClick(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
            StartNowRequested?.Invoke(this, EventArgs.Empty);
    }

    // ── Context menu ─────────────────────────────────────────────────────────

    private ContextMenuStrip BuildContextMenu()
    {
        var menu = new ContextMenuStrip();
        menu.Opening += OnMenuOpening;

        _startNowItem = new ToolStripMenuItem(_strings.TrayStartNow, null,
            (_, _) => StartNowRequested?.Invoke(this, EventArgs.Empty))
        { Font = new Font(SystemFonts.MenuFont!, FontStyle.Bold) };
        menu.Items.Add(_startNowItem);

        menu.Items.Add(new ToolStripSeparator());

        _launchAtLoginItem = new ToolStripMenuItem(_strings.TrayLaunchAtLogin, null,
            (_, _) => ToggleLaunchAtLogin());
        menu.Items.Add(_launchAtLoginItem);

        _settingsItem = new ToolStripMenuItem(_strings.TraySettings, null,
            (_, _) => SettingsRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add(_settingsItem);

        menu.Items.Add(new ToolStripSeparator());

        _quitItem = new ToolStripMenuItem(string.Format(_strings.TrayQuitFormat, "Cyph3rfall"), null,
            (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add(_quitItem);

        return menu;
    }

    public void SetLanguage(UiStrings strings)
    {
        _strings = strings;
        if (_startNowItem is not null) _startNowItem.Text = strings.TrayStartNow;
        if (_launchAtLoginItem is not null) _launchAtLoginItem.Text = strings.TrayLaunchAtLogin;
        if (_settingsItem is not null) _settingsItem.Text = strings.TraySettings;
        if (_quitItem is not null) _quitItem.Text = string.Format(strings.TrayQuitFormat, "Cyph3rfall");
    }

    private void OnMenuOpening(object? sender, CancelEventArgs e)
    {
        if (_launchAtLoginItem is not null)
            _launchAtLoginItem.Checked = _startup.IsEnabled();
    }

    private void ToggleLaunchAtLogin()
    {
        _startup.SetEnabled(!_startup.IsEnabled());
    }

    // ── Icon ─────────────────────────────────────────────────────────────────

    private static Icon CreateTrayIcon()
    {
        // Renders a small green "3" on a black rounded background, matching the
        // Cyph3rfall brand color (#00e014). Replace with a proper .ico resource
        // before shipping.
        using var bmp = new Bitmap(16, 16);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            using var bgBrush = new SolidBrush(Color.Black);
            g.FillEllipse(bgBrush, 0, 0, 15, 15);

            using var font = new Font("Consolas", 9f, FontStyle.Bold, GraphicsUnit.Point);
            using var textBrush = new SolidBrush(Color.FromArgb(0x00, 0xE0, 0x14));
            var sf = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            };
            g.DrawString("Ξ", font, textBrush, new RectangleF(0, 0, 16, 16), sf);
        }

        nint hIcon = bmp.GetHicon();
        try
        {
            // Clone the icon so we own the handle rather than the Bitmap.
            return (Icon)Icon.FromHandle(hIcon).Clone();
        }
        finally
        {
            NativeMethods.DestroyIcon(hIcon);
        }
    }

    // ── IDisposable ──────────────────────────────────────────────────────────

    public void Dispose()
    {
        _notify.Visible = false;
        _notify.Dispose();
    }
}
