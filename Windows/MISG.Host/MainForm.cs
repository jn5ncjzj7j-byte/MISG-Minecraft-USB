using System.Drawing;

namespace MISG.Host;

public sealed class MainForm : Form
{
    private ProfileStore _store;
    private readonly Dictionary<string, ServerRunner> _runners = new();
    private readonly ListBox _profiles = new();
    private readonly RichTextBox _console = new();
    private readonly Label _status = new();
    private readonly Label _selectedName = new();
    private readonly Button _start = new();
    private readonly Button _stop = new();
    private int _consoleInputStart;
    private static readonly object LogWriteLock = new();
    private readonly Dictionary<string, Queue<DateTime>> _crashRestartHistory = new();
    private DateTime _lastScheduledRestartDate = DateTime.MinValue;
    private bool _scheduledRestartInProgress;
    private readonly Button _modsButton = new();
    private readonly Button _settingsButton = new();
    private readonly NotifyIcon _trayIcon = new();
    private readonly System.Windows.Forms.Timer _automationTimer = new();
    private bool _autoStartAttempted;
    private bool _backgroundLaunch;
    private readonly System.Windows.Forms.Timer _refreshTimer = new();
    private readonly CheckBox _eula = new();
    private readonly Color _background = Color.FromArgb(14, 17, 24);
    private readonly Color _panel = Color.FromArgb(23, 28, 39);
    private readonly Color _accent = Color.FromArgb(105, 92, 255);

    public MainForm(bool backgroundLaunch = false)
    {
        _backgroundLaunch = backgroundLaunch;
        PortablePaths.Initialize();
        _store = PortablePaths.HasSavedDestination ? new ProfileStore(PortablePaths.Root) : null!;
        Text = "MISG Server Host";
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
        _stop.Enabled = false;
        if (PortablePaths.HasSavedDestination)
            RefreshProfiles();
        _refreshTimer.Interval = 2000;
        _refreshTimer.Tick += (_, _) => RefreshProfiles();
        _refreshTimer.Start();
        FormClosed += (_, _) => { _refreshTimer.Dispose(); _automationTimer.Dispose(); _trayIcon.Dispose(); };
        _automationTimer.Interval = 2500;
        _automationTimer.Tick += (_, _) => { CheckAutomaticServer(); CheckScheduledRestart(); UpdateServerMetrics(); };
        _automationTimer.Start();
        ConfigureTray();
        AppendConsole("MISG Server Host ready.");
        AppendConsole("Portable data location: " + PortablePaths.Root);
        Shown += (_, _) =>
        {
            if (!PortablePaths.HasSavedDestination && !EnsureDestinationSelected())
                return;
            RefreshProfiles();
            AppendConsole("USB health: " + UsbHealthService.Check(PortablePaths.Root, _store));
            if (AutomationSettings.Load(PortablePaths.Root).AutoConnectPlayit)
            {
                var connected = PlayitAgentService.ConnectIfInstalled();
                AppendConsole(connected ? "Playit connection launched." : "Playit auto-connect is enabled, but Playit is not installed yet.");
            }
            if (_profiles.Items.Count == 0 && !_backgroundLaunch)
                AddServer();
            if (_backgroundLaunch)
                HideToTray();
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
        sidebar.Controls.Add(new Label { Text = "MINECRAFT SERVER HOST", ForeColor = Color.FromArgb(150, 160, 180), Font = new Font("Segoe UI", 8, FontStyle.Bold), AutoSize = true, Location = new Point(88, 55) });

        var add = MakeButton("+  Add server", _accent, Color.White);
        add.Location = new Point(18, 112);
        add.Size = new Size(205, 44);
        add.Click += (_, _) => AddServer();
        sidebar.Controls.Add(add);

        var storage = MakeButton("Choose storage location", Color.FromArgb(55, 62, 78), Color.White);
        storage.Location = new Point(18, 162);
        storage.Size = new Size(205, 38);
        storage.Click += (_, _) => ChangeStorageLocation();
        sidebar.Controls.Add(storage);
        _settingsButton.Text = "⚙  Settings";
        _settingsButton.Location = new Point(18, 204);
        _settingsButton.Size = new Size(205, 38);
        _settingsButton.BackColor = Color.FromArgb(55, 62, 78);
        _settingsButton.ForeColor = Color.White;
        _settingsButton.FlatStyle = FlatStyle.Flat;
        _settingsButton.FlatAppearance.BorderSize = 0;
        _settingsButton.Click += (_, _) => OpenAutomationSettings();
        sidebar.Controls.Add(_settingsButton);
        sidebar.Controls.Add(new Label { Text = "YOUR SERVERS", ForeColor = Color.FromArgb(150, 160, 180), Font = new Font("Segoe UI", 8, FontStyle.Bold), AutoSize = true, Location = new Point(20, 252) });

        _profiles.Location = new Point(15, 278);
        _profiles.Size = new Size(215, 262);
        _profiles.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        _profiles.BackColor = _panel;
        _profiles.ForeColor = Color.White;
        _profiles.BorderStyle = BorderStyle.None;
        _profiles.Font = new Font("Segoe UI", 10);
        _profiles.DisplayMember = "Name";
        _profiles.SelectedIndexChanged += (_, _) => UpdateSelection();
        sidebar.Controls.Add(_profiles);
        sidebar.Controls.Add(new Label { Text = "PORTABLE MODE\nServer files stay in your selected USB folder", ForeColor = Color.FromArgb(155, 165, 185), AutoSize = true, Location = new Point(18, 570), Anchor = AnchorStyles.Bottom | AnchorStyles.Left });

        var main = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(28, 24, 28, 20), RowCount = 5, ColumnCount = 1, BackColor = _background };
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 86));
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 120));
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 66));
        main.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        root.Controls.Add(main, 1, 0);

        var header = new Panel { Dock = DockStyle.Fill };
        main.Controls.Add(header, 0, 0);
        header.Controls.Add(new Label { Text = "Server dashboard", Font = new Font("Segoe UI", 23, FontStyle.Bold), AutoSize = true, Location = new Point(0, 0) });
        _status.Text = "●  OFFLINE";
        _status.ForeColor = Color.FromArgb(155, 165, 185);
        _status.AutoSize = true;
        _status.Location = new Point(3, 48);
        header.Controls.Add(_status);

        var summary = new Panel { Dock = DockStyle.Fill, BackColor = _panel, Padding = new Padding(18) };
        main.Controls.Add(summary, 0, 1);
        _selectedName.Text = "Select a server";
        _selectedName.Font = new Font("Segoe UI", 17, FontStyle.Bold);
        _selectedName.AutoSize = true;
        _selectedName.Location = new Point(18, 15);
        summary.Controls.Add(_selectedName);
        summary.Controls.Add(new Label { Text = "Create a server with the automatic downloader or import a Bedrock server.", ForeColor = Color.FromArgb(160, 170, 190), AutoSize = true, Location = new Point(20, 55) });
        _eula.Text = "Minecraft EULA accepted during setup";
        _eula.ForeColor = Color.FromArgb(190, 200, 215);
        _eula.AutoSize = true;
        _eula.Enabled = false;
        _eula.Location = new Point(20, 82);
        summary.Controls.Add(_eula);

        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(0, 8, 0, 0) };
        main.Controls.Add(actions, 0, 2);
        _start.Text = "▶  Start server";
        _start.Size = new Size(145, 42);
        _start.BackColor = _accent;
        _start.ForeColor = Color.White;
        _start.FlatStyle = FlatStyle.Flat;
        _start.FlatAppearance.BorderSize = 0;
        _start.Click += (_, _) => StartServer();
        actions.Controls.Add(_start);
        _stop.Text = "■  Stop";
        _stop.Size = new Size(110, 42);
        _stop.BackColor = Color.FromArgb(55, 62, 78);
        _stop.ForeColor = Color.White;
        _stop.FlatStyle = FlatStyle.Flat;
        _stop.FlatAppearance.BorderSize = 0;
        _stop.Click += (_, _) => StopServer();
        actions.Controls.Add(_stop);
        _modsButton.Text = "Mods / Plugins";
        _modsButton.Size = new Size(145, 42);
        _modsButton.BackColor = Color.FromArgb(55, 62, 78);
        _modsButton.ForeColor = Color.White;
        _modsButton.FlatStyle = FlatStyle.Flat;
        _modsButton.FlatAppearance.BorderSize = 0;
        _modsButton.Click += (_, _) => OpenModrinthDownloader();
        actions.Controls.Add(_modsButton);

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
                _console.SelectionStart = _console.TextLength;
        };
        main.Controls.Add(_console, 0, 3);

        var softwareButton = MakeButton("Software Manager", Color.FromArgb(55, 62, 78), Color.White);
        softwareButton.Size = new Size(160, 42);
        softwareButton.Click += (_, _) => OpenSoftwareManager();
        actions.Controls.Add(softwareButton);

        var playitButton = MakeButton("Connect Playit", Color.FromArgb(55, 62, 78), Color.White);
        playitButton.Size = new Size(145, 42);
        playitButton.Click += (_, _) => { if (PlayitAgentService.ConnectIfInstalled()) AppendConsole("Playit agent launched or is already running."); else { using var setup = new PlayitSetupForm(); setup.ShowDialog(this); } };
        actions.Controls.Add(playitButton);

        var usbSetupButton = MakeButton("USB Setup / Copy", Color.FromArgb(55, 62, 78), Color.White);
        usbSetupButton.Size = new Size(155, 42);
        usbSetupButton.Click += (_, _) => { using var setup = new PortableSetupForm(); setup.ShowDialog(this); };
        actions.Controls.Add(usbSetupButton);

        var serverMenu = new ContextMenuStrip();
        serverMenu.Items.Add("Set as automatic server", null, (_, _) => SetAutomaticServer());
        serverMenu.Items.Add("Rename", null, (_, _) => RenameSelectedServer());
        serverMenu.Items.Add("Duplicate", null, (_, _) => DuplicateSelectedServer());
        serverMenu.Items.Add("Open server folder", null, (_, _) => OpenSelectedServerFolder());
        serverMenu.Items.Add("Back up world", null, (_, _) => OpenBackupManager(false));
        serverMenu.Items.Add("Restore world backup", null, (_, _) => OpenBackupManager(true));
        serverMenu.Items.Add("Server properties", null, (_, _) => OpenServerProperties());
        serverMenu.Items.Add("Performance settings", null, (_, _) => OpenServerPerformanceSettings());
        serverMenu.Items.Add("Player manager", null, (_, _) => OpenPlayerManager());
        serverMenu.Items.Add("Datapack manager", null, (_, _) => OpenDatapackManager());
        serverMenu.Items.Add("Resource pack settings", null, (_, _) => OpenResourcePackManager());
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


    private void ConfigureTray()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Open MISG", null, (_, _) => ShowFromTray());
        menu.Items.Add("Exit MISG", null, (_, _) => { _trayIcon.Visible = false; Application.Exit(); });
        _trayIcon.Text = "MISG Minecraft Server USB";
        _trayIcon.Icon = Icon ?? SystemIcons.Application;
        _trayIcon.ContextMenuStrip = menu;
        _trayIcon.DoubleClick += (_, _) => ShowFromTray();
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

    private void SetAutomaticServer()
    {
        if (_profiles.SelectedItem is not ServerProfile profile)
            return;
        var settings = AutomationSettings.Load(PortablePaths.Root);
        settings.AutomaticServerId = profile.Id;
        AutomationSettings.Save(PortablePaths.Root, settings);
        _autoStartAttempted = false;
        UpdateSelection();
        AppendConsole("Automatic server set to " + profile.Name + ".");
        MessageBox.Show(this, profile.Name + " is now the only automatic server. Selecting another version will replace this one.", "Automatic server selected", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void CheckAutomaticServer()
    {
        try
        {
            var connectedRoot = FindConnectedMisgRoot();
            if (connectedRoot is null)
            {
                _autoStartAttempted = false;
                return;
            }

            if (!string.Equals(Path.GetFullPath(PortablePaths.Root), Path.GetFullPath(connectedRoot), StringComparison.OrdinalIgnoreCase))
            {
                PortablePaths.SetRoot(connectedRoot);
                _store = new ProfileStore(PortablePaths.Root);
                RefreshProfiles();
                _autoStartAttempted = false;
            }

            var settings = AutomationSettings.Load(PortablePaths.Root);
            if (!settings.Enabled || string.IsNullOrWhiteSpace(settings.AutomaticServerId) || _autoStartAttempted)
                return;

            var profile = _store.Load().FirstOrDefault(item => item.Id == settings.AutomaticServerId);
            if (profile is null)
                return;
            if (IsRunning(profile))
            {
                _autoStartAttempted = true;
                return;
            }

            _autoStartAttempted = true;
            _profiles.SelectedItem = _profiles.Items.Cast<ServerProfile>().FirstOrDefault(item => item.Id == profile.Id);
            StartServer();
        }
        catch (Exception ex)
        {
            AppendConsole("Automatic startup check: " + ex.Message);
        }
    }

    private static string? FindConnectedMisgRoot()
    {
        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                if (!drive.IsReady)
                    continue;
                var candidate = Path.Combine(drive.RootDirectory.FullName, "MISG");
                if (File.Exists(Path.Combine(candidate, "MISG-PORTABLE.ID")) &&
                    File.Exists(Path.Combine(candidate, "MISG.Host.exe")))
                    return candidate;
            }
            catch
            {
            }
        }
        return null;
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
            Description = "Choose your USB drive or a folder where MISG should store Minecraft servers, worlds, backups, and Java runtimes.",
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
            Description = "Select the USB drive or folder where MISG should keep all server profiles, worlds, backups, downloads, and Java runtimes.",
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
            MessageBox.Show(this, "MISG will now use this location for server data, worlds, downloads, backups, and Java runtimes. Existing data on another USB drive is not moved automatically.", "Storage location updated", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
        var running = profile is not null && IsRunning(profile);
        _start.Enabled = profile is not null && !running;
        _stop.Enabled = running;
        _status.Text = running ? "●  RUNNING" : "●  OFFLINE";
        _status.ForeColor = running ? Color.FromArgb(80, 210, 145) : Color.FromArgb(155, 165, 185);
        _eula.Visible = profile?.Edition == "Java";
        _eula.Checked = profile?.EulaAccepted == true;
        _console.ReadOnly = !running;
        if (running && _consoleInputStart == 0)
            AppendConsolePrompt();
    }

    private async void StartServer()
    {
        var profile = _profiles.SelectedItem as ServerProfile;
        if (profile is null)
            return;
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
            UpdateSelection();
        }
    }

    private void StopServer()
    {
        var profile = _profiles.SelectedItem as ServerProfile;
        if (profile is null || !IsRunning(profile))
            return;
        if (MessageBox.Show(this, "Send the stop command to the server?", "Stop server", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            GetRunner(profile).Stop();
    }

    private bool IsRunning(ServerProfile profile) => _runners.TryGetValue(profile.Id, out var runner) && runner.IsRunning;

    private ServerRunner GetRunner(ServerProfile profile)
    {
        if (_runners.TryGetValue(profile.Id, out var existing))
            return existing;
        var runner = new ServerRunner();
        runner.Output += line => AppendConsole(profile.Name + ": " + line);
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
        if (profile.Edition != "Java")
        {
            MessageBox.Show(this, "Modrinth downloads are available for Java servers. Bedrock add-on support is not available yet.", "Unsupported server edition", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
        var directory = _store.GetDirectory(profile);
        if (string.IsNullOrEmpty(directory))
            return;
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
        using var dialog = new ResourcePackManagerForm(directory);
        if (dialog.ShowDialog(this) == DialogResult.OK)
            AppendConsole("Saved resource-pack settings for " + profile.Name + ".");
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
        using var dialog = new DatapackManagerForm(profile, directory);
        dialog.ShowDialog(this);
    }

    private void UpdateServerMetrics()
    {
        if (_profiles.SelectedItem is not ServerProfile profile || !_runners.TryGetValue(profile.Id, out var runner) || !runner.IsRunning)
            return;
        runner.RequestMetrics();
        _status.Text = "●  RUNNING  ·  " + runner.GetMetricsSummary();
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
        _console.SelectionStart = _console.TextLength;
        _console.ScrollToCaret();
    }
}
