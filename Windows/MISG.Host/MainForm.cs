using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;

namespace MISG.Host;

public sealed class MainForm : Form
{
    private ProfileStore _store;
    private readonly Dictionary<string, ServerRunner> _runners = new();
    private readonly ListBox _profiles = new();
    private readonly RichTextBox _console = new();
    private readonly Label _status = new();
    private readonly Label _deviceUsage = new();
    private readonly Label _localIp = new();
    private readonly Label _javaPlayitIp = new();
    private readonly Label _bedrockPlayitIp = new();
    private Panel? _javaPlayitIpRow;
    private Panel? _bedrockPlayitIpRow;
    private readonly Label _selectedName = new();
    private readonly Button _serverPropertiesButton = new();
    private readonly Button _start = new();
    private readonly Button _restart = new();
    private bool _serverActionInProgress;
    private int _consoleInputStart;
    private static readonly object LogWriteLock = new();
    private readonly Dictionary<string, Queue<DateTime>> _crashRestartHistory = new();
    private DateTime _lastScheduledRestartDate = DateTime.MinValue;
    private bool _scheduledRestartInProgress;
    private bool _scheduledBackupInProgress;
    private DateTime _lastNetworkRefresh = DateTime.MinValue;
    private int _networkRefreshGeneration;
    private readonly object _serverConsoleLock = new();
    private readonly Dictionary<string, List<string>> _serverConsoleHistory = new();
    private string? _activeConsoleProfileId;
    private string? _scheduledBackupProfileId;
    private readonly Button _modsButton = new();
    private readonly Button _settingsButton = new();
    private readonly NotifyIcon _trayIcon = new();
    private readonly System.Windows.Forms.Timer _automationTimer = new();
    private bool _autoStartAttempted;
    private bool _autoStartCheckInProgress;
    private bool _backgroundLaunch;
    private readonly bool _webOnly;
    private readonly bool _silentWebOnly;
    private WebDashboardServer? _webServer;
    private readonly System.Windows.Forms.Timer _refreshTimer = new();
    private readonly CheckBox _eula = new();
    private readonly Color _background = Color.FromArgb(14, 17, 24);
    private readonly Color _panel = Color.FromArgb(23, 28, 39);
    private readonly Color _accent = Color.FromArgb(105, 92, 255);

    public MainForm(bool backgroundLaunch = false, bool webOnly = false)
    {
        ResponsiveLayout.Enable(this);
        MISG.Host.ResponsiveLayout.Enable(this);
        _backgroundLaunch = backgroundLaunch || webOnly;
        _webOnly = webOnly;
        _silentWebOnly = backgroundLaunch && webOnly;
        PortablePaths.Initialize();
        _store = PortablePaths.HasSavedDestination ? new ProfileStore(PortablePaths.Root) : null!;
        Text = "MISG Minecraft Server Manager";
        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "logo.ico");
        if (File.Exists(iconPath))
            Icon = new Icon(iconPath);
        MinimumSize = new Size(980, 650);
        Size = new Size(1180, 760);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = _background;
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10);
        BuildLayout();
        if (PortablePaths.HasSavedDestination)
            RefreshProfiles();
        _refreshTimer.Interval = 2000;
        _refreshTimer.Tick += (_, _) => RefreshProfiles();
        _refreshTimer.Start();
        FormClosed += (_, _) => { _refreshTimer.Dispose(); _automationTimer.Dispose(); _trayIcon.Dispose(); if (_webServer is not null) _ = _webServer.DisposeAsync(); };
        _automationTimer.Interval = 2500;
        _automationTimer.Tick += (_, _) => { CheckAutomaticServer(); CheckScheduledRestart(); CheckScheduledBackups(); UpdateServerMetrics(); };
        _automationTimer.Start();
        if (!_webOnly)
            ConfigureTray();
        AppendConsole("MISG Server Host ready.");
        AppendConsole("Portable data location: " + PortablePaths.Root);
        Shown += async (_, _) =>
        {
            if (!PortablePaths.HasSavedDestination && !EnsureDestinationSelected())
                return;
            RefreshProfiles();
            AppendConsole("Storage health: " + UsbHealthService.Check(PortablePaths.Root, _store));
            if (AutomationSettings.Load(PortablePaths.Root).AutoConnectPlayit)
            {
                var connected = PlayitAgentService.ConnectIfInstalled();
                AppendConsole(connected ? "Playit connection launched." : "Playit auto-connect is enabled, but Playit is not installed yet.");
            }
            if (_profiles.Items.Count == 0 && !_backgroundLaunch)
                AddServer();
            if (_webOnly)
            {
                try
                {
                    _webServer = new WebDashboardServer(this);
                    await _webServer.StartAsync();
                    var addresses = NetworkStatusService.GetLocalAddress();
                    AppendConsole("Web Only dashboard: http://" + (addresses ?? "127.0.0.1") + ":" + _webServer.Port);
                    AppendConsole("Web dashboard access PIN: " + _webServer.GetPin());
                    var dashboardUrl = "http://" + (addresses ?? "127.0.0.1") + ":" + _webServer.Port;
                    if (!_silentWebOnly)
                    {
                        MessageBox.Show(this, "Web Only is running.\n\nDashboard URL: " + dashboardUrl + "\nAccess PIN: " + _webServer.GetPin() + "\n\nOther devices on the same Wi-Fi can open this URL and enter the PIN.", "MISG Web Dashboard", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        Process.Start(new ProcessStartInfo("http://127.0.0.1:" + _webServer.Port) { UseShellExecute = true });
                    }
                    Hide();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Web Only could not start: " + ex.Message, "MISG Web Host", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    Close();
                }
            }
            else if (_backgroundLaunch)
            {
                HideToTray();
            }
        };
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = _background };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 260));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        Controls.Add(root);

        var sidebar = new Panel { Dock = DockStyle.Fill, BackColor = _panel, Padding = new Padding(18) };
        root.Controls.Add(sidebar, 0, 0);
        var logoPath = Path.Combine(AppContext.BaseDirectory, "Assets", "logo.png");
        if (File.Exists(logoPath))
        {
            using var source = Image.FromFile(logoPath);
            var logo = new PictureBox
            {
                Image = new Bitmap(source),
                SizeMode = PictureBoxSizeMode.Zoom,
                Location = new Point(18, 18),
                Size = new Size(58, 58),
                BackColor = Color.Transparent
            };
            sidebar.Controls.Add(logo);
        }
        sidebar.Controls.Add(new Label { Text = "MISG", Font = new Font("Segoe UI", 23, FontStyle.Bold), ForeColor = Color.White, AutoSize = true, Location = new Point(85, 19) });

        var add = MakeButton("+  Add server", _accent, Color.White);
        add.Location = new Point(18, 112);
        add.Size = new Size(205, 44);
        add.Click += (_, _) => AddServer();
        sidebar.Controls.Add(add);

        var storage = MakeButton("Choose storage folder", Color.FromArgb(55, 62, 78), Color.White);
        var importFolder = MakeButton("Import server folder", Color.FromArgb(55, 62, 78), Color.White);
        importFolder.Location = new Point(18, 162);
        importFolder.Size = new Size(205, 38);
        importFolder.Click += (_, _) => ImportServerFolder();
        sidebar.Controls.Add(importFolder);
        storage.Location = new Point(18, 208);
        storage.Size = new Size(205, 38);
        storage.Click += (_, _) => ChangeStorageLocation();
        sidebar.Controls.Add(storage);
        _settingsButton.Text = "⚙  Settings";
        _settingsButton.Location = new Point(18, 250);
        _settingsButton.Size = new Size(205, 38);
        _settingsButton.BackColor = Color.FromArgb(55, 62, 78);
        _settingsButton.ForeColor = Color.White;
        _settingsButton.FlatStyle = FlatStyle.Flat;
        _settingsButton.FlatAppearance.BorderSize = 0;
        _settingsButton.Click += (_, _) => OpenAutomationSettings();
        sidebar.Controls.Add(_settingsButton);
        sidebar.Controls.Add(new Label { Text = "YOUR SERVERS", ForeColor = Color.FromArgb(150, 160, 180), Font = new Font("Segoe UI", 8, FontStyle.Bold), AutoSize = true, Location = new Point(20, 302) });

        _profiles.Location = new Point(15, 328);
        _profiles.Size = new Size(215, 176);
        _profiles.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        _profiles.BackColor = _panel;
        _profiles.ForeColor = Color.White;
        _profiles.BorderStyle = BorderStyle.None;
        _profiles.Font = new Font("Segoe UI", 10);
        _profiles.DisplayMember = "Name";
        _profiles.SelectedIndexChanged += (_, _) => UpdateSelection();
        sidebar.Controls.Add(_profiles);

        var main = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(28, 24, 28, 20), RowCount = 5, ColumnCount = 1, BackColor = _background };
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 100));
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 150));
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 96));
        main.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        root.Controls.Add(main, 1, 0);

        var header = new Panel { Dock = DockStyle.Fill };
        main.Controls.Add(header, 0, 0);
        header.Controls.Add(new Label { Text = "Server dashboard", Font = new Font("Segoe UI", 23, FontStyle.Bold), AutoSize = true, Location = new Point(0, 0) });
        _status.Text = "●  OFFLINE";
        _status.ForeColor = Color.FromArgb(155, 165, 185);
        _status.AutoSize = true;
        _deviceUsage.ForeColor = Color.FromArgb(155, 165, 185);
        _deviceUsage.AutoSize = false;
        _deviceUsage.Dock = DockStyle.Fill;
        _deviceUsage.TextAlign = ContentAlignment.MiddleLeft;
        _deviceUsage.AutoEllipsis = true;
        _status.AutoSize = true;
        _status.TextAlign = ContentAlignment.MiddleRight;
        var statusRow = new TableLayoutPanel
        {
            Location = new Point(0, 54),
            Size = new Size(100, 30),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            ColumnCount = 2,
            RowCount = 1,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            BackColor = Color.Transparent
        };
        statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        statusRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        statusRow.Controls.Add(_deviceUsage, 0, 0);
        statusRow.Controls.Add(_status, 1, 0);
        header.Controls.Add(statusRow);

        var summary = new Panel { Dock = DockStyle.Fill, BackColor = _panel, Padding = new Padding(18) };
        main.Controls.Add(summary, 0, 1);
        var titleRow = new TableLayoutPanel
        {
            Location = new Point(18, 10),
            Size = new Size(Math.Max(180, summary.ClientSize.Width - 36), 38),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        titleRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        titleRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 156));
        _selectedName.Text = "Select a server";
        _selectedName.Font = new Font("Segoe UI", 17, FontStyle.Bold);
        _selectedName.AutoSize = false;
        _selectedName.Dock = DockStyle.Fill;
        _selectedName.TextAlign = ContentAlignment.MiddleLeft;
        _selectedName.AutoEllipsis = true;
        titleRow.Controls.Add(_selectedName, 0, 0);
        _serverPropertiesButton.Text = "Server properties";
        _serverPropertiesButton.Dock = DockStyle.Fill;
        _serverPropertiesButton.Margin = new Padding(4, 2, 0, 2);
        _serverPropertiesButton.BackColor = Color.FromArgb(55, 62, 78);
        _serverPropertiesButton.ForeColor = Color.White;
        _serverPropertiesButton.FlatStyle = FlatStyle.Flat;
        _serverPropertiesButton.FlatAppearance.BorderSize = 0;
        _serverPropertiesButton.Enabled = false;
        _serverPropertiesButton.Click += (_, _) => OpenServerProperties();
        titleRow.Controls.Add(_serverPropertiesButton, 1, 0);
        summary.Controls.Add(titleRow);

        var networkToolTip = new ToolTip();
        var networkRowWidth = Math.Max(180, summary.ClientSize.Width - 36);
        var localIpRow = new Panel
        {
            Location = new Point(18, 50),
            Size = new Size(networkRowWidth, 27),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        var localIpContent = new FlowLayoutPanel { Dock = DockStyle.Left, AutoSize = true, WrapContents = false, FlowDirection = FlowDirection.LeftToRight, Margin = Padding.Empty, Padding = Padding.Empty };
        _localIp.ForeColor = Color.FromArgb(190, 200, 215);
        _localIp.AutoSize = true;
        _localIp.Margin = new Padding(0, 0, 5, 0);
        _localIp.TextAlign = ContentAlignment.MiddleLeft;
        localIpContent.Controls.Add(_localIp);
        var copyLocalIp = MakeButton("", Color.FromArgb(55, 62, 78), Color.White);
        ConfigureCopyButton(copyLocalIp);
        copyLocalIp.Click += (_, _) => CopyNetworkValue(_localIp.Text, "Local IP: ", "Local IP");
        networkToolTip.SetToolTip(copyLocalIp, "Copy local IP address");
        localIpContent.Controls.Add(copyLocalIp);
        localIpRow.Controls.Add(localIpContent);
        summary.Controls.Add(localIpRow);

        _javaPlayitIpRow = CreateNetworkAddressRow(summary, networkToolTip, networkRowWidth, 78, _javaPlayitIp, "Java Playit IP: ", "Java Playit IP");
        _bedrockPlayitIpRow = CreateNetworkAddressRow(summary, networkToolTip, networkRowWidth, 106, _bedrockPlayitIp, "Bedrock Playit IP: ", "Bedrock Playit IP");
        summary.Controls.Add(_javaPlayitIpRow);
        summary.Controls.Add(_bedrockPlayitIpRow);
        _eula.Text = "Minecraft EULA accepted during setup";
        _eula.ForeColor = Color.FromArgb(190, 200, 215);
        _eula.AutoSize = true;
        _eula.Enabled = false;
        _eula.Visible = false;

        var actions = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 2, Padding = new Padding(0, 5, 0, 0), BackColor = Color.Transparent };
        actions.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        actions.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        for (var column = 0; column < 4; column++)
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        main.Controls.Add(actions, 0, 2);
        _start.Text = "▶  Start server";
        _start.Size = new Size(145, 42);
        _start.BackColor = _accent;
        _start.ForeColor = Color.White;
        _start.FlatStyle = FlatStyle.Flat;
        _start.FlatAppearance.BorderSize = 0;
        _start.Click += async (_, _) => await ToggleServerAsync();
        _start.Dock = DockStyle.Fill;
        _start.Margin = new Padding(3, 0, 3, 0);
        _start.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        actions.Controls.Add(_start, 0, 0);
        _restart.Text = "↻  Restart server";
        _restart.Size = new Size(145, 42);
        _restart.BackColor = Color.FromArgb(55, 62, 78);
        _restart.ForeColor = Color.White;
        _restart.FlatStyle = FlatStyle.Flat;
        _restart.FlatAppearance.BorderSize = 0;
        _restart.Click += async (_, _) => await RestartServerAsync();
        _restart.Dock = DockStyle.Fill;
        _restart.Margin = new Padding(3, 0, 3, 0);
        _restart.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        actions.Controls.Add(_restart, 1, 0);
        _modsButton.Text = "Mods / Plugins";
        _modsButton.Size = new Size(145, 42);
        _modsButton.BackColor = Color.FromArgb(55, 62, 78);
        _modsButton.ForeColor = Color.White;
        _modsButton.FlatStyle = FlatStyle.Flat;
        _modsButton.FlatAppearance.BorderSize = 0;
        _modsButton.Click += (_, _) => OpenModrinthDownloader();
        _modsButton.Dock = DockStyle.Fill;
        _modsButton.Margin = new Padding(3, 0, 3, 0);
        _modsButton.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        actions.Controls.Add(_modsButton, 2, 0);

        _console.Dock = DockStyle.Fill;
        _console.BackColor = Color.FromArgb(9, 12, 18);
        _console.ForeColor = Color.FromArgb(205, 215, 230);
        _console.BorderStyle = BorderStyle.None;
        _console.Font = new Font("Consolas", 9.5f);
        _console.ReadOnly = true;
        _console.WordWrap = false;
        _console.DetectUrls = false;
        _console.KeyDown += ConsoleKeyDown;
        _console.MouseUp += (_, _) =>
        {
            if (!_console.ReadOnly && _console.SelectionStart < _consoleInputStart)
            {
                _console.SelectionStart = _consoleInputStart;
                _console.SelectionLength = 0;
            }
        };
        main.Controls.Add(_console, 0, 3);

        var softwareButton = MakeButton("Software Manager", Color.FromArgb(55, 62, 78), Color.White);
        softwareButton.Size = new Size(160, 42);
        softwareButton.Click += (_, _) => OpenSoftwareManager();
        softwareButton.Dock = DockStyle.Fill;
        softwareButton.Margin = new Padding(3, 0, 3, 0);
        softwareButton.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        actions.Controls.Add(softwareButton, 3, 0);

        var playitButton = MakeButton("Connect Playit", Color.FromArgb(55, 62, 78), Color.White);
        playitButton.Size = new Size(145, 42);
        playitButton.Click += async (_, _) => await ConnectPlayitAsync();
        playitButton.Dock = DockStyle.Fill;
        playitButton.Margin = new Padding(3, 0, 3, 0);
        playitButton.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        actions.Controls.Add(playitButton, 0, 1);

        var usbSetupButton = MakeButton("Install / Copy MISG", Color.FromArgb(55, 62, 78), Color.White);
        usbSetupButton.Size = new Size(155, 42);
        usbSetupButton.Click += (_, _) => { using var setup = new PortableSetupForm(); setup.ShowDialog(this); };
        usbSetupButton.Dock = DockStyle.Fill;
        usbSetupButton.Margin = new Padding(3, 0, 3, 0);
        usbSetupButton.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        actions.Controls.Add(usbSetupButton, 1, 1);

        var monitorButton = MakeButton("Multi-server console", Color.FromArgb(55, 62, 78), Color.White);
        monitorButton.Size = new Size(165, 42);
        monitorButton.Click += (_, _) => OpenMultiServerMonitor();
        monitorButton.Dock = DockStyle.Fill;
        monitorButton.Margin = new Padding(3, 0, 3, 0);
        monitorButton.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        actions.Controls.Add(monitorButton, 2, 1);

        var serverMenu = new ContextMenuStrip();
        serverMenu.Items.Add("Set as automatic server", null, (_, _) => SetAutomaticServer());
        serverMenu.Items.Add("Rename", null, (_, _) => RenameSelectedServer());
        serverMenu.Items.Add("Duplicate", null, (_, _) => DuplicateSelectedServer());
        serverMenu.Items.Add("Open server folder", null, (_, _) => OpenSelectedServerFolder());
        serverMenu.Items.Add("Configuration presets", null, (_, _) => OpenConfigPresets());
        serverMenu.Items.Add("World manager", null, (_, _) => OpenWorldManager());
        serverMenu.Items.Add("Back up world", null, (_, _) => OpenBackupManager(false));
        serverMenu.Items.Add("Toggle scheduled backups", null, (_, _) => ToggleScheduledBackups());
        serverMenu.Items.Add("Restore world backup", null, (_, _) => OpenBackupManager(true));
        serverMenu.Items.Add("Server properties", null, (_, _) => OpenServerProperties());
        var performanceSettingsItem = serverMenu.Items.Add("Performance settings", null, (_, _) => OpenServerPerformanceSettings());
        var playerManagerItem = serverMenu.Items.Add("Player manager", null, (_, _) => OpenPlayerManager());
        var playerHistoryItem = serverMenu.Items.Add("Player history", null, (_, _) => OpenPlayerHistory());
        var datapackManagerItem = serverMenu.Items.Add("Datapack manager", null, (_, _) => OpenDatapackManager());
        var resourcePackSettingsItem = serverMenu.Items.Add("Resource pack settings", null, (_, _) => OpenResourcePackManager());
        var softwareMenuItem = serverMenu.Items.Add("Server software", null, (_, _) => OpenSoftwareManager());
        serverMenu.Opening += (_, _) =>
        {
            var isJava = _profiles.SelectedItem is ServerProfile selectedProfile && selectedProfile.Edition == "Java";
            performanceSettingsItem.Visible = isJava;
            datapackManagerItem.Visible = isJava;
            softwareMenuItem.Visible = isJava;
            playerManagerItem.Visible = true;
            playerHistoryItem.Visible = true;
            datapackManagerItem.Visible = isJava;
            resourcePackSettingsItem.Visible = isJava;
        };
        serverMenu.Items.Add("Copy server name", null, (_, _) =>
        {
            if (_profiles.SelectedItem is ServerProfile selected)
                Clipboard.SetText(selected.Name);
        });
        serverMenu.Items.Add(new ToolStripSeparator());
        serverMenu.Items.Add("Delete", null, (_, _) => DeleteSelectedServer());
        _profiles.ContextMenuStrip = serverMenu;
        _profiles.MouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Right)
            {
                var index = _profiles.IndexFromPoint(e.Location);
                if (index >= 0)
                    _profiles.SelectedIndex = index;
            }
        };
    }


    public IReadOnlyList<WebServerState> GetWebServerState()
    {
        if (InvokeRequired)
            return (IReadOnlyList<WebServerState>)Invoke(new Func<IReadOnlyList<WebServerState>>(GetWebServerState));
        RefreshProfiles();
        return _store.Load().Select(profile => new WebServerState(
            profile.Id,
            profile.Name,
            profile.Edition,
            profile.MinecraftVersion,
            IsRunning(profile),
            _runners.TryGetValue(profile.Id, out var runner) && runner.IsRunning ? runner.GetMetricsSummary() : "Offline")).ToList();
    }

    public async Task StartWebServerAsync(string id)
    {
        if (InvokeRequired)
        {
            await (Task)Invoke(new Func<Task>(() => StartWebServerAsync(id)));
            return;
        }
        var profile = _store.Load().FirstOrDefault(item => item.Id == id) ?? throw new InvalidOperationException("Server profile not found.");
        await StartServerAsync(profile);
        if (!IsRunning(profile))
            throw new InvalidOperationException("MISG could not start this server. Check the local MISG console for details.");
    }

    public async Task StopWebServerAsync(string id)
    {
        if (InvokeRequired)
        {
            await (Task)Invoke(new Func<Task>(() => StopWebServerAsync(id)));
            return;
        }
        var profile = _store.Load().FirstOrDefault(item => item.Id == id) ?? throw new InvalidOperationException("Server profile not found.");
        if (!IsRunning(profile))
            return;
        await Task.Run(() => GetRunner(profile).Stop());
        UpdateSelection();
    }

    public void ShutdownWebOnly()
    {
        if (InvokeRequired)
        {
            BeginInvoke(new Action(ShutdownWebOnly));
            return;
        }
        Application.Exit();
    }

    public Task SendWebServerCommandAsync(string id, string command)
    {
        if (InvokeRequired)
            return (Task)Invoke(new Func<Task>(() => SendWebServerCommandAsync(id, command)));
        var profile = _store.Load().FirstOrDefault(item => item.Id == id) ?? throw new InvalidOperationException("Server profile not found.");
        if (!IsRunning(profile))
            throw new InvalidOperationException("The selected server is not running.");
        GetRunner(profile).SendCommand(command);
        return Task.CompletedTask;
    }

    private void ConfigureTray()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Open MISG", null, (_, _) => ShowFromTray());
        menu.Items.Add("Exit MISG", null, (_, _) => { _trayIcon.Visible = false; Application.Exit(); });
        _trayIcon.Text = "MISG Minecraft Server Manager";
        _trayIcon.Icon = Icon ?? SystemIcons.Application;
        _trayIcon.ContextMenuStrip = menu;
        _trayIcon.DoubleClick += (_, _) => ShowFromTray();
        _trayIcon.Visible = true;
    }

    private void HideToTray()
    {
        _trayIcon.Visible = true;
        Hide();
    }

    private void ShowFromTray()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
        _trayIcon.Visible = true;
    }

    private void OpenSoftwareManager()
    {
        if (_profiles.SelectedItem is not ServerProfile profile)
        {
            MessageBox.Show(this, "Select a server first.", "No server selected", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (_runners.TryGetValue(profile.Id, out var runner) && runner.IsRunning)
        {
            MessageBox.Show(this, "Stop this server before installing server components.", "Server is running", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var manager = new SoftwareManagerForm(_store, profile);
        manager.ShowDialog(this);
        RefreshProfiles();
    }

    private void OpenAutomationSettings()
    {
        using var dialog = new AutomationSettingsForm(() => _runners.Values.Any(runner => runner.IsRunning));
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _autoStartAttempted = false;
            AppendConsole("Automation settings saved.");
            CheckAutomaticServer();
        }
    }

    private async void SetAutomaticServer()
    {
        if (_profiles.SelectedItem is not ServerProfile profile)
            return;
        var settings = AutomationSettings.Load(PortablePaths.Root);
        settings.AutomaticServerId = profile.Id;
        AutomationSettings.Save(PortablePaths.Root, settings);
        _autoStartAttempted = false;
        AppendConsole("Automatic server set to " + profile.Name + ". Starting it now.");
        if (IsRunning(profile))
        {
            AppendConsole(profile.Name + " is already running.");
            return;
        }
        await StartServerAsync(profile);
    }

    private async void CheckAutomaticServer()
    {
        if (_autoStartCheckInProgress || _autoStartAttempted || !PortablePaths.HasSavedDestination)
            return;

        _autoStartCheckInProgress = true;
        try
        {
            if (!Directory.Exists(PortablePaths.Root))
                return;

            var settings = AutomationSettings.Load(PortablePaths.Root);
            if (!settings.Enabled || string.IsNullOrWhiteSpace(settings.AutomaticServerId))
                return;

            var profile = _store.Load().FirstOrDefault(item => item.Id == settings.AutomaticServerId);
            if (profile is null)
            {
                AppendConsole("Automatic server was not found in the selected storage folder.");
                _autoStartAttempted = true;
                return;
            }

            if (IsRunning(profile))
            {
                _autoStartAttempted = true;
                return;
            }

            var selected = _profiles.Items.Cast<ServerProfile>().FirstOrDefault(item => item.Id == profile.Id);
            if (selected is null)
                RefreshProfiles();
            _profiles.SelectedItem = _profiles.Items.Cast<ServerProfile>().FirstOrDefault(item => item.Id == profile.Id);
            _autoStartAttempted = true;
            AppendConsole("Automatically starting server: " + profile.Name + ".");
            await StartServerAsync(profile);
        }
        catch (Exception ex)
        {
            _autoStartAttempted = true;
            AppendConsole("Automatic startup check: " + ex.Message);
        }
        finally
        {
            _autoStartCheckInProgress = false;
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        var settings = PortablePaths.HasSavedDestination ? AutomationSettings.Load(PortablePaths.Root) : new AutomationSettings();
        if (e.CloseReason == CloseReason.UserClosing && (settings.Enabled || settings.RunAtWindowsStartup))
        {
            e.Cancel = true;
            HideToTray();
            return;
        }
        base.OnFormClosing(e);
    }

    private Button MakeButton(string text, Color back, Color fore) => new()
    {
        Text = text,
        BackColor = back,
        ForeColor = fore,
        FlatStyle = FlatStyle.Flat,
        FlatAppearance = { BorderSize = 0, MouseOverBackColor = Color.FromArgb(75, 83, 105), MouseDownBackColor = Color.FromArgb(90, 98, 125) },
        TextAlign = ContentAlignment.MiddleCenter,
        Padding = Padding.Empty,
        Margin = Padding.Empty,
        Font = new Font("Segoe UI", 10, FontStyle.Bold),
        Cursor = Cursors.Hand
    };

    private void AddServer()
    {
        if (!EnsureDestinationSelected())
            return;
        using var wizard = new SetupWizardForm(_store);
        if (wizard.ShowDialog(this) == DialogResult.OK)
        {
            RefreshProfiles();
            AppendConsole("Installation wizard completed. The server has not been started.");
        }
    }

    private bool EnsureDestinationSelected()
    {
        if (PortablePaths.HasSavedDestination)
            return true;

        using var picker = new FolderBrowserDialog
        {
            Description = "Choose a USB drive or any folder on this PC where MISG should store Minecraft servers, worlds, backups, and Java runtimes.",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = true
        };
        if (picker.ShowDialog(this) != DialogResult.OK)
            return false;

        var selected = picker.SelectedPath;
        var root = Path.GetPathRoot(selected);
        if (root is not null && string.Equals(
            Path.TrimEndingDirectorySeparator(selected),
            Path.TrimEndingDirectorySeparator(root),
            StringComparison.OrdinalIgnoreCase))
            selected = Path.Combine(selected, "MISG-Minecraft-USB");

        try
        {
            PortablePaths.SetRoot(selected);
            _store = new ProfileStore(PortablePaths.Root);
            RefreshProfiles();
            AppendConsole("Storage destination: " + PortablePaths.Root);
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Could not use this storage location", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }

    private void ChangeStorageLocation()
    {
        using var picker = new FolderBrowserDialog
        {
            Description = "Select a USB drive or any folder on this PC where MISG should keep all server profiles, worlds, backups, downloads, and Java runtimes.",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = true,
            SelectedPath = Directory.Exists(PortablePaths.Root) ? PortablePaths.Root : Environment.GetFolderPath(Environment.SpecialFolder.MyComputer)
        };
        if (picker.ShowDialog(this) != DialogResult.OK)
            return;

        var selected = picker.SelectedPath;
        var driveRoot = Path.GetPathRoot(selected);
        if (driveRoot is not null && string.Equals(
            Path.TrimEndingDirectorySeparator(selected),
            Path.TrimEndingDirectorySeparator(driveRoot),
            StringComparison.OrdinalIgnoreCase))
            selected = Path.Combine(selected, "MISG-Minecraft-USB");

        try
        {
            PortablePaths.SetRoot(selected);
            _store = new ProfileStore(PortablePaths.Root);
            RefreshProfiles();
            AppendConsole("Storage location changed to: " + PortablePaths.Root);
            MessageBox.Show(this, "MISG will now use this location for server data, worlds, downloads, backups, and Java runtimes. Existing data in the previous location is not moved automatically.", "Storage location updated", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Could not change storage location", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ImportEdition(string edition)
    {
        using var picker = new OpenFileDialog
        {
            Title = edition == "Java" ? "Select a Minecraft Java server JAR" : "Select the Bedrock Dedicated Server executable",
            Filter = edition == "Java" ? "Java server (*.jar)|*.jar|All files (*.*)|*.*" : "Bedrock server (bedrock_server.exe)|bedrock_server.exe|Executable (*.exe)|*.exe",
            CheckFileExists = true
        };
        if (picker.ShowDialog(this) != DialogResult.OK)
            return;
        var name = Prompt("Server name", edition + " Server");
        if (string.IsNullOrWhiteSpace(name))
            return;
        var minecraftVersion = edition == "Java" ? Prompt("Minecraft version", "1.21.1") : "Bedrock";
        if (string.IsNullOrWhiteSpace(minecraftVersion))
            return;
        try
        {
            var profile = new ServerProfile { Name = name.Trim(), Edition = edition, MinecraftVersion = minecraftVersion.Trim() };
            if (edition == "Java")
                profile.JavaMajorVersion = JavaRuntimeManager.GetRequiredMajor(profile.MinecraftVersion);
            _store.Create(profile, picker.FileName);
            RefreshProfiles();
            AppendConsole("Imported " + edition + " server: " + name);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Import failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ImportServerFolder()
    {
        using var picker = new FolderBrowserDialog
        {
            Description = "Select an existing Java or Bedrock server folder to copy into MISG storage.",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = false
        };
        if (picker.ShowDialog(this) != DialogResult.OK)
            return;
        var source = Path.GetFullPath(picker.SelectedPath);
        var javaJar = Path.Combine(source, "server.jar");
        var bedrockExe = Path.Combine(source, "bedrock_server.exe");
        var javaArgs = Directory.EnumerateFiles(source, "*.args", SearchOption.TopDirectoryOnly).FirstOrDefault();
        var edition = File.Exists(bedrockExe) ? "Bedrock" : File.Exists(javaJar) || javaArgs is not null ? "Java" : "";
        if (edition.Length == 0)
        {
            MessageBox.Show(this, "The selected folder does not contain server.jar, a Java launch argument file, or bedrock_server.exe.", "Server not detected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var name = Prompt("Imported server name", Path.GetFileName(source));
        if (string.IsNullOrWhiteSpace(name))
            return;
        var version = edition == "Java" ? Prompt("Minecraft version", "1.21.1") : "Bedrock";
        if (string.IsNullOrWhiteSpace(version))
            return;
        try
        {
            var profile = new ServerProfile
            {
                Name = name.Trim(),
                Edition = edition,
                MinecraftVersion = version.Trim(),
                EulaAccepted = edition == "Java" && File.Exists(Path.Combine(source, "eula.txt")) &&
                    File.ReadLines(Path.Combine(source, "eula.txt")).Any(line => line.Trim().Equals("eula=true", StringComparison.OrdinalIgnoreCase))
            };
            if (edition == "Java")
                profile.JavaMajorVersion = JavaRuntimeManager.GetRequiredMajor(profile.MinecraftVersion);
            var executable = edition == "Bedrock" ? "bedrock_server.exe" : File.Exists(javaJar) ? "server.jar" : Path.GetFileName(javaArgs!);
            _store.CreateFromDirectory(profile, source, executable);
            RefreshProfiles();
            AppendConsole("Imported existing " + edition + " server folder: " + name.Trim());
            MessageBox.Show(this, "The server folder was copied into MISG storage. Check its software, Java runtime and EULA status before starting it.", "Import complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Server folder import failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OpenWorldManager()
    {
        if (_profiles.SelectedItem is not ServerProfile profile)
            return;
        if (_scheduledBackupProfileId == profile.Id)
        {
            MessageBox.Show(this, "Wait for the scheduled world backup to finish before managing this world.", "Backup in progress", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (IsRunning(profile))
        {
            MessageBox.Show(this, "Stop the server before changing its active world.", "Server is running", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var directory = _store.GetDirectory(profile);
        if (string.IsNullOrWhiteSpace(directory))
            return;
        using var dialog = new WorldManagerForm(profile, directory);
        dialog.ShowDialog(this);
    }

    private void OpenConfigPresets()
    {
        if (_profiles.SelectedItem is not ServerProfile profile)
            return;
        if (IsRunning(profile))
        {
            MessageBox.Show(this, "Stop the server before applying a configuration preset.", "Server is running", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var directory = _store.GetDirectory(profile);
        if (string.IsNullOrWhiteSpace(directory))
            return;
        using var dialog = new ConfigPresetForm(profile, directory, PortablePaths.Root);
        dialog.ShowDialog(this);
    }

    private void ToggleScheduledBackups()
    {
        var settings = AutomationSettings.Load(PortablePaths.Root);
        if (!settings.ScheduledBackupsEnabled)
        {
            var input = Prompt("Backup interval in hours", settings.ScheduledBackupIntervalHours.ToString());
            if (!int.TryParse(input, out var hours) || hours < 1 || hours > 720)
            {
                if (input is not null)
                    MessageBox.Show(this, "Enter a whole number from 1 to 720.", "Invalid interval", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            settings.ScheduledBackupIntervalHours = hours;
            settings.ScheduledBackupsEnabled = true;
        }
        else
        {
            settings.ScheduledBackupsEnabled = false;
        }
        AutomationSettings.Save(PortablePaths.Root, settings);
        AppendConsole(settings.ScheduledBackupsEnabled
            ? "Scheduled backups enabled every " + settings.ScheduledBackupIntervalHours + " hour(s)."
            : "Scheduled backups disabled.");
    }

    private async void CheckScheduledBackups()
    {
        if (_scheduledBackupInProgress || !PortablePaths.HasSavedDestination)
            return;
        var settings = AutomationSettings.Load(PortablePaths.Root);
        if (!settings.ScheduledBackupsEnabled)
            return;
        foreach (var profile in _store.Load())
        {
            if (IsRunning(profile))
                continue;
            if (settings.ScheduledBackupLastRunByProfile.TryGetValue(profile.Id, out var previous) &&
                !ScheduledBackupPolicy.IsDue(previous, settings.ScheduledBackupIntervalHours, DateTimeOffset.UtcNow))
                continue;
            var directory = _store.GetDirectory(profile);
            if (string.IsNullOrWhiteSpace(directory))
                continue;
            try
            {
                var worldPath = BackupService.GetWorldPath(profile, directory);
                if (!Directory.Exists(worldPath))
                    continue;
                _scheduledBackupInProgress = true;
                _scheduledBackupProfileId = profile.Id;
                var root = PortablePaths.Root;
                var backup = await Task.Run(() => BackupService.CreateBackup(profile, directory, root));
                var updatedSettings = AutomationSettings.Load(root);
                updatedSettings.ScheduledBackupLastRunByProfile[profile.Id] = DateTimeOffset.UtcNow.ToString("O");
                AutomationSettings.Save(root, updatedSettings);
                try
                {
                    await Task.Run(() => BackupService.ApplyRetention(profile, root, 10));
                }
                catch (Exception retentionError)
                {
                    AppendConsole("Backup created, but old-backup cleanup failed for " + profile.Name + ": " + retentionError.Message);
                }
                AppendConsole("Scheduled world backup created for " + profile.Name + ": " + Path.GetFileName(backup));
            }
            catch (Exception ex)
            {
                AppendConsole("Scheduled backup failed for " + profile.Name + ": " + ex.Message);
            }
            finally
            {
                _scheduledBackupProfileId = null;
                _scheduledBackupInProgress = false;
            }
            return;
        }
    }

    private string? Prompt(string title, string initial)
    {
        using var dialog = new Form { Text = title, Size = new Size(390, 165), StartPosition = FormStartPosition.CenterParent, BackColor = _background, ForeColor = Color.White, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false };
        var input = new TextBox { Text = initial, Location = new Point(18, 20), Width = 335, BackColor = _panel, ForeColor = Color.White };
        var ok = MakeButton("Create", _accent, Color.White);
        ok.Location = new Point(250, 65);
        ok.Size = new Size(100, 38);
        ok.DialogResult = DialogResult.OK;
        dialog.Controls.Add(input);
        dialog.Controls.Add(ok);
        dialog.AcceptButton = ok;
        return dialog.ShowDialog(this) == DialogResult.OK ? input.Text : null;
    }

    private void RefreshProfiles()
    {
        if (!PortablePaths.HasSavedDestination || _store is null)
            return;
        var selected = _profiles.SelectedItem as ServerProfile;
        var items = _store.Load();
        var current = _profiles.Items.Cast<ServerProfile>().ToList();
        var unchanged = current.Count == items.Count &&
            current.Zip(items).All(pair => pair.First.Id == pair.Second.Id && pair.First.Name == pair.Second.Name);
        if (unchanged)
        {
            UpdateSelection();
            return;
        }
        _profiles.BeginUpdate();
        _profiles.Items.Clear();
        foreach (var item in items)
            _profiles.Items.Add(item);
        _profiles.EndUpdate();
        if (selected is not null)
            _profiles.SelectedItem = items.FirstOrDefault(p => p.Id == selected.Id);
        if (_profiles.SelectedIndex < 0 && _profiles.Items.Count > 0)
            _profiles.SelectedIndex = 0;
        UpdateSelection();
    }

    private void UpdateSelection()
    {
        var profile = _profiles.SelectedItem as ServerProfile;
        var automaticId = PortablePaths.HasSavedDestination ? AutomationSettings.Load(PortablePaths.Root).AutomaticServerId : "";
        var automaticLabel = profile is not null && profile.Id == automaticId ? "  ·  AUTO" : "";
        _selectedName.Text = profile is null ? "No server selected" : profile.Name + "  ·  " + profile.Edition + automaticLabel;
        _serverPropertiesButton.Enabled = profile is not null;
        _modsButton.Text = profile?.Edition == "Bedrock" ? "Add-ons / Resource Packs" : "Mods / Plugins";
        _javaPlayitIpRow!.Visible = profile?.Edition.Equals("Java", StringComparison.OrdinalIgnoreCase) == true;
        _bedrockPlayitIpRow!.Visible = profile?.Edition.Equals("Bedrock", StringComparison.OrdinalIgnoreCase) == true;
        var running = profile is not null && IsRunning(profile);
        _start.Text = running ? "■  Stop server" : "▶  Start server";
        _start.BackColor = running ? Color.FromArgb(190, 65, 75) : _accent;
        _start.Enabled = profile is not null && !_serverActionInProgress;
        _restart.Enabled = running && !_serverActionInProgress;
        _status.Text = running ? "●  RUNNING" : "●  OFFLINE";
        _deviceUsage.Text = running && _runners.TryGetValue(profile!.Id, out var activeRunner) ? activeRunner.GetMetricsSummary() : "RAM Usage —";
        _status.ForeColor = running ? Color.FromArgb(80, 210, 145) : Color.FromArgb(155, 165, 185);
        _eula.Visible = false;
        _eula.Checked = profile?.EulaAccepted == true;
        if (_activeConsoleProfileId != profile?.Id)
        {
            _activeConsoleProfileId = profile?.Id;
            _ = UpdateNetworkInformationAsync(profile);
            _lastNetworkRefresh = DateTime.UtcNow;
            _console.ReadOnly = true;
            _console.Clear();
            _consoleInputStart = 0;
            if (profile is not null)
            {
                List<string> history;
                lock (_serverConsoleLock)
                    history = _serverConsoleHistory.TryGetValue(profile.Id, out var entries) ? entries.ToList() : new List<string>();
                if (history.Count > 0)
                    _console.AppendText(string.Join(Environment.NewLine, history) + Environment.NewLine);
            }
        }
        _console.ReadOnly = !running;
        if (running && _consoleInputStart == 0)
            AppendConsolePrompt();
    }

    private async void StartServer()
    {
        var profile = _profiles.SelectedItem as ServerProfile;
        if (profile is null)
            return;
        await StartServerAsync(profile);
    }

    private async Task StartServerAsync(ServerProfile profile)
    {
        if (_scheduledBackupProfileId == profile.Id)
        {
            MessageBox.Show(this, "Wait for the scheduled world backup to finish before starting this server.", "Backup in progress", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var ownsAction = !_serverActionInProgress;
        if (ownsAction)
        {
            _serverActionInProgress = true;
            UpdateSelection();
        }

        try
        {
            var directory = _store.GetDirectory(profile);
            if (string.IsNullOrEmpty(directory))
                throw new DirectoryNotFoundException("The server profile folder could not be found.");
            _start.Enabled = false;
            string? javaExecutable = null;
            if (profile.Edition == "Java")
            {
                var fallbackMajor = JavaRuntimeManager.GetRequiredMajor(profile.MinecraftVersion);
                if (profile.JavaMajorVersion != fallbackMajor)
                {
                    var detectedMajor = await MinecraftServerDownloader.GetRequiredJavaMajorAsync(profile.MinecraftVersion);
                    profile.JavaMajorVersion = detectedMajor;
                    _store.Save(profile);
                    AppendConsole($"Updated {profile.MinecraftVersion} Java requirement to Java {detectedMajor}.");
                }
                javaExecutable = await JavaRuntimeManager.EnsureRuntimeAsync(profile.JavaMajorVersion, AppendConsole);
            }
            if (_scheduledBackupProfileId == profile.Id)
                throw new InvalidOperationException("Wait for the scheduled world backup to finish before starting this server.");
            PortAvailabilityChecker.EnsureAvailable(profile, directory);
            GetRunner(profile).Start(profile, directory, profile.Edition != "Java" || profile.EulaAccepted, javaExecutable);
            UpdateSelection();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Could not start server", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            if (ownsAction)
                _serverActionInProgress = false;
            UpdateSelection();
        }
    }

    private async Task ToggleServerAsync()
    {
        var profile = _profiles.SelectedItem as ServerProfile;
        if (profile is null || _serverActionInProgress)
            return;
        if (!IsRunning(profile))
        {
            await StartServerAsync(profile);
            return;
        }

        if (MessageBox.Show(this, "Send the stop command to the server?", "Stop server", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        _serverActionInProgress = true;
        UpdateSelection();
        try
        {
            await Task.Run(() => GetRunner(profile).Stop());
        }
        finally
        {
            _serverActionInProgress = false;
            UpdateSelection();
        }
    }

    private async Task RestartServerAsync()
    {
        var profile = _profiles.SelectedItem as ServerProfile;
        if (profile is null || !IsRunning(profile) || _serverActionInProgress)
            return;
        if (MessageBox.Show(this, $"Restart '{profile.Name}'? The server will shut down cleanly before starting again.", "Restart server", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        var runner = GetRunner(profile);
        _serverActionInProgress = true;
        UpdateSelection();
        AppendConsole("Restart requested for " + profile.Name + ".");
        try
        {
            await Task.Run(runner.Stop);
            var timeout = DateTime.UtcNow.AddSeconds(10);
            while (runner.IsRunning && DateTime.UtcNow < timeout)
                await Task.Delay(250);
            if (runner.IsRunning)
            {
                MessageBox.Show(this, "The server did not shut down. Restart was cancelled to avoid starting a second instance.", "Restart timed out", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                AppendConsole("Restart cancelled because the server is still running.");
                return;
            }

            AppendConsole("Server stopped. Starting it again.");
            await StartServerAsync(profile);
        }
        finally
        {
            _serverActionInProgress = false;
            UpdateSelection();
        }
    }

    private bool IsRunning(ServerProfile profile) => _runners.TryGetValue(profile.Id, out var runner) && runner.IsRunning;

    private ServerRunner GetRunner(ServerProfile profile)
    {
        if (_runners.TryGetValue(profile.Id, out var existing))
            return existing;
        var runner = new ServerRunner();
        runner.Output += line =>
        {
            PlayerHistoryService.RecordOutput(profile, line, PortablePaths.Root);
            AppendServerConsole(profile, line);
        };
        runner.StateChanged += running => BeginInvoke(new Action(() =>
        {
            if (!running && !runner.StopRequested && runner.ExitCode is not 0)
                HandleUnexpectedExit(profile, runner);
            if ((_profiles.SelectedItem as ServerProfile)?.Id == profile.Id)
                UpdateSelection();
        }));
        _runners[profile.Id] = runner;
        return runner;
    }

    private void OpenModrinthDownloader()
    {
        if (_profiles.SelectedItem is not ServerProfile profile)
        {
            MessageBox.Show(this, "Select a server first.", "No server selected", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var directory = _store.GetDirectory(profile);
        if (string.IsNullOrEmpty(directory))
            return;

        if (profile.Edition == "Bedrock")
        {
            if (IsRunning(profile))
            {
                MessageBox.Show(this, "Stop the Bedrock server before installing add-ons or resource packs. Restart it after installation to load the selected packs.", "Server is running", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using var bedrockDialog = new BedrockAddonBrowserForm(profile, directory);
            bedrockDialog.ShowDialog(this);
            return;
        }
        if (!profile.ServerSoftware.Equals("Fabric", StringComparison.OrdinalIgnoreCase) &&
            !profile.ServerSoftware.Equals("Paper", StringComparison.OrdinalIgnoreCase) &&
            !profile.ServerSoftware.Equals("Purpur", StringComparison.OrdinalIgnoreCase) &&
            !profile.ServerSoftware.Equals("Forge", StringComparison.OrdinalIgnoreCase) &&
            !profile.ServerSoftware.Equals("NeoForge", StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show(this, "Choose a Fabric server for mods or a Paper server for plugins. Vanilla does not load these add-ons.", "Unsupported server software", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        using var dialog = new ModrinthDownloaderForm(profile, directory);
        dialog.ShowDialog(this);
    }

    private void ConsoleKeyDown(object? sender, KeyEventArgs e)
    {
        if (_console.ReadOnly)
            return;
        if (e.KeyCode == Keys.Enter)
        {
            e.SuppressKeyPress = true;
            var start = Math.Clamp(_consoleInputStart, 0, _console.TextLength);
            var command = _console.Text[start..].Trim();
            _console.SelectionStart = start;
            _console.SelectionLength = _console.TextLength - start;
            _console.SelectedText = Environment.NewLine;
            _consoleInputStart = _console.TextLength;
            if (command.Length > 0)
                SendServerCommand(command);
            else
                AppendConsolePrompt();
            return;
        }
        var selectionEnd = _console.SelectionStart + _console.SelectionLength;
        if (_console.SelectionStart < _consoleInputStart || selectionEnd < _consoleInputStart)
        {
            _console.SelectionStart = _console.TextLength;
            _console.SelectionLength = 0;
        }
        if (e.KeyCode == Keys.Home)
        {
            e.SuppressKeyPress = true;
            _console.SelectionStart = _consoleInputStart;
            return;
        }
        if (e.KeyCode == Keys.Left && _console.SelectionStart <= _consoleInputStart && _console.SelectionLength == 0)
        {
            e.SuppressKeyPress = true;
            return;
        }
        if (e.KeyCode is Keys.Back or Keys.Delete && _console.SelectionStart <= _consoleInputStart && _console.SelectionLength == 0)
            e.SuppressKeyPress = true;
    }

    private void SendServerCommand(string command)
    {
        var profile = _profiles.SelectedItem as ServerProfile;
        if (profile is null || command.Length == 0)
            return;
        try
        {
            GetRunner(profile).SendCommand(command);
            AppendConsole(">" + command);
        }
        catch (Exception ex)
        {
            AppendConsole("Command failed: " + ex.Message);
        }
    }

    private void AppendConsolePrompt()
    {
        if (_console.ReadOnly || IsDisposed)
            return;
        _console.AppendText("> ");
        _consoleInputStart = _console.TextLength;
        _console.SelectionStart = _console.TextLength;
        _console.ScrollToCaret();
    }

    private void RenameSelectedServer()
    {
        if (_profiles.SelectedItem is not ServerProfile profile)
            return;
        var name = Prompt("Rename server", profile.Name);
        if (string.IsNullOrWhiteSpace(name) || name.Trim() == profile.Name)
            return;
        try
        {
            profile.Name = name.Trim();
            _store.Save(profile);
            RefreshProfiles();
            AppendConsole("Renamed server to " + profile.Name + ".");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Rename failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void DuplicateSelectedServer()
    {
        if (_profiles.SelectedItem is not ServerProfile profile)
            return;
        if (IsRunning(profile))
        {
            MessageBox.Show(this, "Stop the server before duplicating it.", "Server is running", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var name = Prompt("Duplicate server", profile.Name + " Copy");
        if (string.IsNullOrWhiteSpace(name))
            return;
        try
        {
            _store.Duplicate(profile, name.Trim());
            RefreshProfiles();
            AppendConsole("Duplicated server as " + name.Trim() + ".");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Duplicate failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OpenSelectedServerFolder()
    {
        if (_profiles.SelectedItem is not ServerProfile profile)
            return;
        var directory = _store.GetDirectory(profile);
        if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
            return;
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = directory, UseShellExecute = true });
    }

    private void DeleteSelectedServer()
    {
        if (_profiles.SelectedItem is not ServerProfile profile)
            return;
        if (IsRunning(profile))
        {
            MessageBox.Show(this, "Stop the server before deleting it.", "Server is running", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var answer = MessageBox.Show(this, $"Delete '{profile.Name}' and all files in its server folder? This cannot be undone.", "Delete server", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (answer != DialogResult.Yes)
            return;
        try
        {
            _store.Delete(profile);
            _runners.Remove(profile.Id);
            RefreshProfiles();
            AppendConsole("Deleted server " + profile.Name + ".");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Delete failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OpenPlayerHistory()
    {
        if (_profiles.SelectedItem is not ServerProfile profile)
            return;
        using var dialog = new PlayerHistoryForm(profile, PortablePaths.Root);
        dialog.ShowDialog(this);
    }

    private void OpenMultiServerMonitor()
    {
        var active = _profiles.Items.Cast<ServerProfile>()
            .Where(profile => _runners.TryGetValue(profile.Id, out var runner) && runner.IsRunning)
            .Select(profile => (profile, _runners[profile.Id]))
            .ToList();
        using var dialog = new MultiServerMonitorForm(active);
        dialog.ShowDialog(this);
    }

    private void OpenPlayerManager()
    {
        if (_profiles.SelectedItem is not ServerProfile profile)
            return;
        if (!IsRunning(profile))
        {
            MessageBox.Show(this, "Start the server before managing players.", "Server is offline", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        using var dialog = new PlayerManagementForm(profile.Edition, command =>
        {
            GetRunner(profile).SendCommand(command);
            AppendConsole(">" + command);
        });
        dialog.ShowDialog(this);
    }

    private void OpenResourcePackManager()
    {
        if (_profiles.SelectedItem is not ServerProfile profile || profile.Edition != "Java")
            return;
        if (IsRunning(profile))
        {
            MessageBox.Show(this, "Stop the server before changing resource-pack settings.", "Server is running", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var directory = _store.GetDirectory(profile);
        if (string.IsNullOrWhiteSpace(directory))
            return;
        using var dialog = new ModrinthPackBrowserForm(profile, directory, false);
        if (dialog.ShowDialog(this) == DialogResult.OK)
            AppendConsole("Applied a Modrinth resource pack for " + profile.Name + ".");
    }

    private void OpenDatapackManager()
    {
        if (_profiles.SelectedItem is not ServerProfile profile || profile.Edition != "Java")
            return;
        if (IsRunning(profile))
        {
            MessageBox.Show(this, "Stop the server before installing or removing datapacks.", "Server is running", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var directory = _store.GetDirectory(profile);
        if (string.IsNullOrWhiteSpace(directory))
            return;
        using var dialog = new ModrinthPackBrowserForm(profile, directory, true);
        dialog.ShowDialog(this);
    }

    private Panel CreateNetworkAddressRow(Panel summary, ToolTip toolTip, int width, int top, Label label, string prefix, string displayName)
    {
        var row = new Panel
        {
            Location = new Point(18, top),
            Size = new Size(width, 27),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        var content = new FlowLayoutPanel { Dock = DockStyle.Left, AutoSize = true, WrapContents = false, FlowDirection = FlowDirection.LeftToRight, Margin = Padding.Empty, Padding = Padding.Empty };
        label.ForeColor = Color.FromArgb(190, 200, 215);
        label.AutoSize = true;
        label.Margin = new Padding(0, 0, 5, 0);
        label.TextAlign = ContentAlignment.MiddleLeft;
        content.Controls.Add(label);
        var copy = MakeButton("", Color.FromArgb(55, 62, 78), Color.White);
        ConfigureCopyButton(copy);
        copy.Click += (_, _) => CopyNetworkValue(label.Text, prefix, displayName);
        toolTip.SetToolTip(copy, "Copy " + displayName + " address");
        content.Controls.Add(copy);
        row.Controls.Add(content);
        return row;
    }

    private static void ConfigureCopyButton(Button button)
    {
        button.Size = new Size(27, 24);
        button.Margin = Padding.Empty;
        button.Padding = Padding.Empty;
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 0;
        button.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var pen = new Pen(Color.White, 1.5f);
            var centerX = button.ClientSize.Width / 2f;
            var centerY = button.ClientSize.Height / 2f;
            e.Graphics.DrawRectangle(pen, centerX - 3.5f, centerY - 5.5f, 8, 9);
            e.Graphics.DrawRectangle(pen, centerX - 6.5f, centerY - 2.5f, 8, 9);
        };
    }
    private void UpdateServerMetrics()
    {
        if (DateTime.UtcNow - _lastNetworkRefresh >= TimeSpan.FromSeconds(5))
        {
            _ = UpdateNetworkInformationAsync(_profiles.SelectedItem as ServerProfile);
            _lastNetworkRefresh = DateTime.UtcNow;
        }

        if (_profiles.SelectedItem is not ServerProfile profile || !_runners.TryGetValue(profile.Id, out var runner) || !runner.IsRunning)
        {
            _deviceUsage.Text = "RAM Usage —";
            return;
        }

        _deviceUsage.Text = runner.GetMetricsSummary();
    }

    private int? GetSelectedPlayitPort()
    {
        if (_profiles.SelectedItem is not ServerProfile profile)
            return null;
        var directory = _store.GetDirectory(profile);
        return NetworkStatusService.GetServerPort(directory, profile.Edition);
    }

    private async Task ConnectPlayitAsync()
    {
        var port = GetSelectedPlayitPort();
        var connected = await Task.Run(() => PlayitAgentService.ConnectIfInstalled(port));
        if (!connected)
        {
            using var setup = new PlayitSetupForm();
            setup.ShowDialog(this);
            await UpdateNetworkInformationAsync(_profiles.SelectedItem as ServerProfile);
            return;
        }

        AppendConsole("Playit is starting. Waiting for the selected server tunnel address...");
        for (var attempt = 0; attempt < 30; attempt++)
        {
            await UpdateNetworkInformationAsync(_profiles.SelectedItem as ServerProfile);
            var address = _javaPlayitIp.Text + " · " + _bedrockPlayitIp.Text;
            if (new[] { _javaPlayitIp.Text, _bedrockPlayitIp.Text }.Any(value =>
                !value.EndsWith("Not connected", StringComparison.OrdinalIgnoreCase) &&
                !value.EndsWith("Waiting for tunnel", StringComparison.OrdinalIgnoreCase) &&
                !value.EndsWith("Status unavailable", StringComparison.OrdinalIgnoreCase) &&
                !value.EndsWith("Checking...", StringComparison.OrdinalIgnoreCase) &&
                !value.EndsWith("Not configured", StringComparison.OrdinalIgnoreCase)))
            {
                AppendConsole(address);
                return;
            }
            await Task.Delay(TimeSpan.FromSeconds(2));
        }

        AppendConsole("Playit is running, but the tunnel address has not appeared yet. MISG will keep refreshing it.");
    }

    private async Task UpdateNetworkInformationAsync(ServerProfile? profile)
    {
        var requestId = ++_networkRefreshGeneration;
        var profileId = profile?.Id;
        _localIp.Text = profile is null ? "Local IP: —" : "Local IP: Checking...";
        _javaPlayitIp.Text = profile is null ? "Java Playit IP: —" : "Java Playit IP: Checking...";
        _bedrockPlayitIp.Text = profile is null ? "Bedrock Playit IP: —" : "Bedrock Playit IP: Checking...";
        try
        {
            var directory = profile is null ? "" : _store.GetDirectory(profile);
            var network = await Task.Run(() =>
            {
                var port = profile is null ? null : NetworkStatusService.GetServerPort(directory, profile.Edition);
                var crossplay = profile is not null && profile.Edition.Equals("Java", StringComparison.OrdinalIgnoreCase) && HasBedrockCrossplayInstalled(directory);
                var bedrockPort = crossplay ? GetBedrockCrossplayPort(directory) : (int?)null;
                var localAddress = NetworkStatusService.GetLocalAddress();
                var serviceRunning = PlayitAgentService.IsServiceRunning();
                var tunnelStatus = serviceRunning
                    ? NetworkStatusService.GetPlayitTunnelStatus(port)
                    : new NetworkStatusService.PlayitTunnelStatus(false, null);
                var bedrockTunnelStatus = crossplay && serviceRunning
                    ? NetworkStatusService.GetPlayitTunnelStatus(bedrockPort)
                    : new NetworkStatusService.PlayitTunnelStatus(false, null);
                return (Port: port, BedrockPort: bedrockPort, Crossplay: crossplay, LocalAddress: localAddress, ServiceRunning: serviceRunning, TunnelStatus: tunnelStatus, BedrockTunnelStatus: bedrockTunnelStatus);
            });

            if (IsDisposed || requestId != _networkRefreshGeneration || (_profiles.SelectedItem as ServerProfile)?.Id != profileId)
                return;

            _localIp.Text = network.LocalAddress is null
                ? "Local IP: unavailable"
                : "Local IP: " + network.LocalAddress + (network.Port is null ? "" : ":" + network.Port);
            var playitStatus = network.TunnelStatus.Address ??
                (!network.ServiceRunning ? "Not connected" : network.TunnelStatus.IsAvailable ? "Waiting for tunnel" : "Status unavailable");
            var bedrockStatus = network.BedrockTunnelStatus.Address ??
                (!network.ServiceRunning ? "Not connected" : network.BedrockTunnelStatus.IsAvailable ? "Waiting for tunnel" : "Status unavailable");
            if (profile?.Edition.Equals("Java", StringComparison.OrdinalIgnoreCase) == true)
            {
                _javaPlayitIpRow!.Visible = true;
                _bedrockPlayitIpRow!.Visible = network.Crossplay;
                _javaPlayitIp.Text = "Java Playit IP: " + playitStatus;
                _bedrockPlayitIp.Text = "Bedrock Playit IP: " + bedrockStatus;
            }
            else if (profile?.Edition.Equals("Bedrock", StringComparison.OrdinalIgnoreCase) == true)
            {
                _javaPlayitIpRow!.Visible = false;
                _bedrockPlayitIpRow!.Visible = true;
                _bedrockPlayitIp.Text = "Bedrock Playit IP: " + playitStatus;
            }
            else
            {
                _javaPlayitIpRow!.Visible = false;
                _bedrockPlayitIpRow!.Visible = false;
                _javaPlayitIp.Text = "Java Playit IP: —";
                _bedrockPlayitIp.Text = "Bedrock Playit IP: —";
            }
        }
        catch
        {
            if (!IsDisposed && requestId == _networkRefreshGeneration && (_profiles.SelectedItem as ServerProfile)?.Id == profileId)
            {
                _localIp.Text = "Local IP: unavailable";
                _javaPlayitIpRow!.Visible = profile?.Edition.Equals("Java", StringComparison.OrdinalIgnoreCase) == true;
                _bedrockPlayitIpRow!.Visible = profile?.Edition.Equals("Bedrock", StringComparison.OrdinalIgnoreCase) == true;
                _javaPlayitIp.Text = "Java Playit IP: Status unavailable";
                _bedrockPlayitIp.Text = "Bedrock Playit IP: Status unavailable";
            }
        }
    }

    private static bool HasBedrockCrossplayInstalled(string directory)
    {
        var geyserInstallations = new[]
        {
            (Jar: Path.Combine(directory, "plugins", "Geyser-Spigot.jar"), Config: Path.Combine(directory, "plugins", "Geyser-Spigot", "config.yml")),
            (Jar: Path.Combine(directory, "mods", "Geyser-Fabric.jar"), Config: Path.Combine(directory, "config", "Geyser-Fabric", "config.yml"))
        };
        return geyserInstallations.Any(item => File.Exists(item.Jar) && File.Exists(item.Config));
    }

    private static int GetBedrockCrossplayPort(string directory)
    {
        var path = Path.Combine(directory, "plugins", "Geyser-Spigot", "config.yml");
        if (!File.Exists(path))
            path = Path.Combine(directory, "config", "Geyser-Fabric", "config.yml");
        if (File.Exists(path))
        {
            try
            {
                var inBedrockSection = false;
                foreach (var line in File.ReadLines(path))
                {
                    if (line.Trim().Equals("bedrock:", StringComparison.Ordinal))
                    {
                        inBedrockSection = true;
                        continue;
                    }
                    if (inBedrockSection && line.Length > 0 && !char.IsWhiteSpace(line[0]))
                        break;
                    if (inBedrockSection && line.TrimStart().StartsWith("port:", StringComparison.Ordinal) &&
                        int.TryParse(line[(line.IndexOf(':') + 1)..].Trim(), out var port) && port is > 0 and <= 65535)
                        return port;
                }
            }
            catch
            {
            }
        }
        return 19132;
    }

    private void CopyNetworkValue(string label, string prefix, string displayName)
    {
        var value = label.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? label[prefix.Length..].Trim()
            : "";
        if (string.IsNullOrWhiteSpace(value) ||
            value.Equals("unavailable", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("Waiting for tunnel", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("Not connected", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("Not configured", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("Status unavailable", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("Checking...", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("—", StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show(this, displayName + " is not available yet.", "Nothing to copy", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        try
        {
            Clipboard.SetText(value);
            AppendConsole(displayName + " copied to clipboard.");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Could not copy the address: " + ex.Message, "Clipboard unavailable", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void HandleUnexpectedExit(ServerProfile profile, ServerRunner runner)
    {
        var settings = AutomationSettings.Load(PortablePaths.Root);
        AppendConsole(profile.Name + " exited unexpectedly. Exit code: " + (runner.ExitCode?.ToString() ?? "unknown") + ".");
        if (!settings.AutoRestartOnCrash)
            return;
        if (!_crashRestartHistory.TryGetValue(profile.Id, out var history))
            _crashRestartHistory[profile.Id] = history = new Queue<DateTime>();
        while (history.Count > 0 && DateTime.Now - history.Peek() > TimeSpan.FromHours(1))
            history.Dequeue();
        if (history.Count >= 3)
        {
            AppendConsole("Automatic restart stopped after three crashes in one hour.");
            return;
        }
        history.Enqueue(DateTime.Now);
        _ = RestartAfterCrashAsync(profile);
    }

    private async Task RestartAfterCrashAsync(ServerProfile profile)
    {
        await Task.Delay(5000);
        if (IsDisposed || IsRunning(profile) || !PortablePaths.HasSavedDestination)
            return;
        BeginInvoke(new Action(() =>
        {
            _profiles.SelectedItem = _profiles.Items.Cast<ServerProfile>().FirstOrDefault(item => item.Id == profile.Id);
            AppendConsole("Attempting automatic recovery for " + profile.Name + ".");
            StartServer();
        }));
    }

    private void CheckScheduledRestart()
    {
        if (_scheduledRestartInProgress || !PortablePaths.HasSavedDestination)
            return;
        var settings = AutomationSettings.Load(PortablePaths.Root);
        if (!settings.ScheduledRestartEnabled || !TimeOnly.TryParse(settings.ScheduledRestartTime, out var restartTime))
            return;
        var now = DateTime.Now;
        if (now.TimeOfDay < restartTime.ToTimeSpan() || _lastScheduledRestartDate.Date == now.Date)
            return;
        _lastScheduledRestartDate = now.Date;
        var profile = _profiles.Items.Cast<ServerProfile>().FirstOrDefault(IsRunning);
        if (profile is null)
            return;
        _ = ScheduledRestartAsync(profile);
    }

    private async Task ScheduledRestartAsync(ServerProfile profile)
    {
        if (!_runners.TryGetValue(profile.Id, out var runner) || !runner.IsRunning)
            return;
        _scheduledRestartInProgress = true;
        try
        {
            runner.SendCommand("say MISG scheduled restart in 30 seconds.");
            await Task.Delay(TimeSpan.FromSeconds(30));
            if (!runner.IsRunning)
                return;
            await Task.Run(runner.Stop);
            await Task.Delay(TimeSpan.FromSeconds(5));
            if (!runner.IsRunning && !IsDisposed)
            {
                BeginInvoke(new Action(() =>
                {
                    _profiles.SelectedItem = _profiles.Items.Cast<ServerProfile>().FirstOrDefault(item => item.Id == profile.Id);
                    StartServer();
                }));
            }
        }
        catch (Exception ex)
        {
            AppendConsole("Scheduled restart failed: " + ex.Message);
        }
        finally
        {
            _scheduledRestartInProgress = false;
        }
    }

    private void OpenBackupManager(bool restoreOnly)
    {
        if (_profiles.SelectedItem is not ServerProfile profile)
            return;
        if (_scheduledBackupProfileId == profile.Id)
        {
            MessageBox.Show(this, "Wait for the scheduled world backup to finish before managing backups.", "Backup in progress", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (IsRunning(profile))
        {
            MessageBox.Show(this, "Stop this server before creating or restoring a world backup.", "Server is running", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var directory = _store.GetDirectory(profile);
        if (string.IsNullOrWhiteSpace(directory))
            return;
        using var dialog = new BackupManagerForm(profile, directory, PortablePaths.Root, restoreOnly);
        dialog.ShowDialog(this);
    }

    private void OpenServerProperties()
    {
        if (_profiles.SelectedItem is not ServerProfile profile)
            return;
        if (IsRunning(profile))
        {
            MessageBox.Show(this, "Stop the server before editing server.properties.", "Server is running", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var directory = _store.GetDirectory(profile);
        if (string.IsNullOrWhiteSpace(directory))
            return;
        using var dialog = new ServerPropertiesForm(directory, profile.Edition);
        if (dialog.ShowDialog(this) == DialogResult.OK)
            AppendConsole("Saved server.properties for " + profile.Name + ".");
    }

    private void OpenServerPerformanceSettings()
    {
        if (_profiles.SelectedItem is not ServerProfile profile || profile.Edition != "Java")
            return;
        using var dialog = new ServerProfileSettingsForm(profile);
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _store.Save(profile);
            AppendConsole("Saved Java memory settings for " + profile.Name + ": " + profile.MinRamMb + "–" + profile.MaxRamMb + " MB.");
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ConsoleScrollInfo
    {
        public uint Size;
        public uint Mask;
        public int Minimum;
        public int Maximum;
        public uint Page;
        public int Position;
        public int TrackPosition;
    }

    [DllImport("user32.dll", EntryPoint = "GetScrollInfo")]
    private static extern bool GetConsoleScrollInfo(IntPtr handle, int bar, ref ConsoleScrollInfo info);

    [DllImport("user32.dll", EntryPoint = "SendMessage")]
    private static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr wParam, IntPtr lParam);

    private bool IsConsoleAtBottom()
    {
        if (!_console.IsHandleCreated)
            return true;
        var info = new ConsoleScrollInfo { Size = (uint)Marshal.SizeOf<ConsoleScrollInfo>(), Mask = 0x17 };
        if (!GetConsoleScrollInfo(_console.Handle, 1, ref info))
            return _console.SelectionStart >= Math.Max(0, _console.TextLength - 2);
        return info.Position + (int)info.Page >= info.Maximum - 1;
    }

    private void AppendServerConsole(ServerProfile profile, string line)
    {
        if (IsDisposed)
            return;
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => AppendServerConsole(profile, line)));
            return;
        }

        var entry = "[" + DateTime.Now.ToString("HH:mm:ss") + "] " + profile.Name + ": " + line;
        lock (_serverConsoleLock)
        {
            if (!_serverConsoleHistory.TryGetValue(profile.Id, out var history))
            {
                history = new List<string>();
                _serverConsoleHistory[profile.Id] = history;
            }
            history.Add(entry);
            if (history.Count > 3000)
                history.RemoveRange(0, history.Count - 3000);
        }

        if (_activeConsoleProfileId == profile.Id)
            AppendConsole(profile.Name + ": " + line);
    }

    private void AppendConsole(string line)
    {
        if (IsDisposed)
            return;
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => AppendConsole(line)));
            return;
        }
        try
        {
            var logDirectory = Path.Combine(PortablePaths.Root, "data", "logs");
            Directory.CreateDirectory(logDirectory);
            lock (LogWriteLock)
                File.AppendAllText(Path.Combine(logDirectory, "misg-" + DateTime.Now.ToString("yyyy-MM-dd") + ".log"), "[" + DateTime.Now.ToString("O") + "] " + line + Environment.NewLine);
        }
        catch
        {
        }
        var followOutput = IsConsoleAtBottom();
        var firstVisibleLine = SendMessage(_console.Handle, 0x00CE, IntPtr.Zero, IntPtr.Zero).ToInt32();
        var pending = "";
        if (!_console.ReadOnly && _consoleInputStart > 0 && _consoleInputStart <= _console.TextLength)
        {
            pending = _console.Text[_consoleInputStart..];
            _console.SelectionStart = _consoleInputStart;
            _console.SelectionLength = _console.TextLength - _consoleInputStart;
            _console.SelectedText = "";
        }
        _console.AppendText("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + line + Environment.NewLine);
        if (!_console.ReadOnly)
        {
            _console.AppendText("> " + pending);
            _consoleInputStart = _console.TextLength - pending.Length;
        }
        if (followOutput)
        {
            _console.SelectionStart = _console.TextLength;
            _console.SelectionLength = 0;
            _console.ScrollToCaret();
        }
        else
        {
            var currentFirstVisibleLine = SendMessage(_console.Handle, 0x00CE, IntPtr.Zero, IntPtr.Zero).ToInt32();
            SendMessage(_console.Handle, 0x00B6, IntPtr.Zero, new IntPtr(firstVisibleLine - currentFirstVisibleLine));
        }
    }
}

public sealed record WebServerState(string Id, string Name, string Edition, string Version, bool Running, string Metrics);
