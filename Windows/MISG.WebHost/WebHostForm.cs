using System.Diagnostics;
using System.Drawing;
using System.Net;
using System.Net.Sockets;
using MISG.Host;

namespace MISG.WebHost;

internal sealed class WebHostForm : Form
{
    private readonly EventWaitHandle _activation;
    private readonly CancellationTokenSource _activationCancellation = new();
    private readonly WebHostService _service;
    private WebDashboardServer? _dashboard;
    private readonly Label _url = new();
    private readonly Label _port = new();
    private readonly Label _pin = new();
    private readonly Label _status = new();
    private readonly Button _open = new();
    private readonly NotifyIcon _trayIcon = new();
    private readonly ContextMenuStrip _trayMenu = new();
    private bool _allowExit;
    private readonly Color _background = Color.FromArgb(14, 17, 24);
    private readonly Color _panel = Color.FromArgb(23, 28, 39);

    public WebHostForm(EventWaitHandle activation)
    {
        _activation = activation;
        _service = new WebHostService();
        _service.ShutdownRequested += () => BeginInvoke(new Action(ExitApplication));
        Text = "MISG Web Host";
        ClientSize = new Size(520, 330);
        MinimumSize = new Size(520, 330);
        MaximumSize = new Size(520, 330);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = _background;
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10);
        var icon = Path.Combine(AppContext.BaseDirectory, "Assets", "logo.ico");
        if (File.Exists(icon))
            Icon = new Icon(icon);
        InitializeTray(icon);

        Controls.Add(new Label { Text = "MISG Web Host", Font = new Font("Segoe UI", 22, FontStyle.Bold), AutoSize = true, Location = new Point(24, 20) });
        Controls.Add(new Label { Text = "Open this address on a device connected to the same trusted LAN.", ForeColor = Color.Silver, AutoSize = false, Size = new Size(465, 42), Location = new Point(26, 66) });
        AddValueRow("Dashboard URL", _url, 120, () => Copy(_url.Text));
        AddValueRow("Port", _port, 174, () => Copy(_port.Text));
        AddValueRow("Access PIN", _pin, 228, () => Copy(_pin.Text));
        _status.Text = "Starting web listener...";
        _status.ForeColor = Color.Silver;
        _status.AutoSize = true;
        _status.Location = new Point(26, 280);
        Controls.Add(_status);
        _open.Text = "Open Browser";
        _open.SetBounds(350, 274, 145, 34);
        _open.BackColor = Color.FromArgb(105, 92, 255);
        _open.ForeColor = Color.White;
        _open.FlatStyle = FlatStyle.Flat;
        _open.FlatAppearance.BorderSize = 0;
        _open.Enabled = false;
        _open.Click += (_, _) => OpenDashboard();
        Controls.Add(_open);
        Shown += async (_, _) =>
        {
            _ = Task.Run(WatchActivation);
            try
            {
                _dashboard = new WebDashboardServer(_service);
                await _dashboard.StartAsync();
                var address = GetLocalAddress();
                var url = $"http://{address}";
                _url.Text = url;
                _port.Text = _dashboard.Port.ToString();
                _pin.Text = _dashboard.GetPin();
                _status.Text = "Running · Local network only";
                _status.ForeColor = Color.FromArgb(103, 214, 161);
                _open.Enabled = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "MISG Web Host could not start", MessageBoxButtons.OK, MessageBoxIcon.Error);
                ExitApplication();
            }
        };
        FormClosing += (_, e) =>
        {
            if (!_allowExit && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                HideToTray();
            }
        };
        FormClosed += async (_, _) =>
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _trayMenu.Dispose();
            _activationCancellation.Cancel();
            if (_dashboard is not null)
                await _dashboard.DisposeAsync();
            _activationCancellation.Dispose();
        };
    }

    private void InitializeTray(string iconPath)
    {
        _trayMenu.Items.Add("Open Dashboard", null, (_, _) => OpenDashboard());
        _trayMenu.Items.Add("Show MISG Web Host", null, (_, _) => ShowWindow());
        _trayMenu.Items.Add(new ToolStripSeparator());
        _trayMenu.Items.Add("Exit MISG Web Host", null, (_, _) => ExitApplication());
        _trayIcon.Icon = File.Exists(iconPath) ? new Icon(iconPath) : SystemIcons.Application;
        _trayIcon.Text = "MISG Web Host · Running";
        _trayIcon.ContextMenuStrip = _trayMenu;
        _trayIcon.Visible = true;
        _trayIcon.DoubleClick += (_, _) => ShowWindow();
    }

    private void HideToTray()
    {
        Hide();
        ShowInTaskbar = false;
        _trayIcon.BalloonTipTitle = "MISG Web Host is still running";
        _trayIcon.BalloonTipText = "The dashboard remains available on your local network.";
        _trayIcon.ShowBalloonTip(1800);
    }

    private void ShowWindow()
    {
        ShowInTaskbar = true;
        if (WindowState == FormWindowState.Minimized)
            WindowState = FormWindowState.Normal;
        Show();
        Activate();
        BringToFront();
    }

    private void ExitApplication()
    {
        if (_allowExit)
            return;
        _allowExit = true;
        _trayIcon.Visible = false;
        Close();
    }

    private void AddValueRow(string caption, Label value, int top, Action copy)
    {
        var panel = new Panel { BackColor = _panel, Location = new Point(24, top), Size = new Size(470, 44) };
        panel.Controls.Add(new Label { Text = caption, ForeColor = Color.Silver, AutoSize = true, Location = new Point(12, 12) });
        value.ForeColor = Color.White;
        value.AutoSize = true;
        value.Font = new Font("Segoe UI", 10, FontStyle.Bold);
        value.Location = new Point(130, 12);
        panel.Controls.Add(value);
        var button = new Button { Text = "Copy", Location = new Point(395, 7), Size = new Size(64, 30), BackColor = Color.FromArgb(55, 62, 78), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
        button.FlatAppearance.BorderSize = 0;
        button.Click += (_, _) => copy();
        panel.Controls.Add(button);
        Controls.Add(panel);
    }

    private void Copy(string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
            Clipboard.SetText(value);
    }

    private void OpenDashboard()
    {
        if (Uri.TryCreate(_url.Text, UriKind.Absolute, out var uri))
            Process.Start(new ProcessStartInfo(uri.ToString()) { UseShellExecute = true });
    }

    private void WatchActivation()
    {
        while (!_activationCancellation.IsCancellationRequested)
        {
            try
            {
                if (_activation.WaitOne(250))
                    BeginInvoke(new Action(() =>
                    {
                        ShowWindow();
                    }));
            }
            catch (ObjectDisposedException)
            {
                return;
            }
        }
    }

    private static string GetLocalAddress()
    {
        return Dns.GetHostAddresses(Dns.GetHostName())
            .FirstOrDefault(address => address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(address))?.ToString()
            ?? "127.0.0.1";
    }
}
