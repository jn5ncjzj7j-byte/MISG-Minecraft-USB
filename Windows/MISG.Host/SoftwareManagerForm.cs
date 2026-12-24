using System.Drawing;

namespace MISG.Host;

public sealed class SoftwareManagerForm : Form
{
    private static readonly string[] JavaSoftwareOptions = { "Vanilla", "Paper", "Fabric", "Purpur", "Forge", "NeoForge", "Spigot" };

    private readonly ProfileStore _store;
    private readonly ServerProfile _profile;
    private readonly Label _current = new();
    private readonly ComboBox _softwareBox = new();
    private readonly Label _status = new();
    private readonly Button _install = new();
    private readonly Button _close = new();
    private readonly Color _background = Color.FromArgb(14, 17, 24);
    private readonly Color _accent = Color.FromArgb(105, 92, 255);

    public SoftwareManagerForm(ProfileStore store, ServerProfile profile)
    {
        _store = store;
        _profile = profile;

        Text = "Software Manager";
        Size = new Size(560, 400);
        MinimumSize = new Size(520, 380);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = _background;
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        Controls.Add(new Label { Text = "Server software", Font = new Font("Segoe UI", 17, FontStyle.Bold), AutoSize = true, Location = new Point(24, 20) });

        _current.ForeColor = Color.Silver;
        _current.AutoSize = true;
        _current.MaximumSize = new Size(480, 0);
        _current.Location = new Point(26, 58);
        Controls.Add(_current);

        if (!profile.Edition.Equals("Java", StringComparison.OrdinalIgnoreCase))
        {
            _current.Text = "Bedrock servers use the official Mojang server executable. Alternate Java server software is not available for this server.";
            var closeOnly = MakeCloseButton();
            closeOnly.Location = new Point(26, 120);
            Controls.Add(closeOnly);
            CancelButton = closeOnly;
            return;
        }

        UpdateCurrentLabel();

        Controls.Add(new Label { Text = "Install or switch to", Location = new Point(26, 102), AutoSize = true, ForeColor = Color.Silver });
        _softwareBox.Location = new Point(26, 128);
        _softwareBox.Size = new Size(260, 32);
        _softwareBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _softwareBox.Items.AddRange(JavaSoftwareOptions);
        _softwareBox.SelectedItem = JavaSoftwareOptions.Contains(profile.ServerSoftware) ? profile.ServerSoftware : JavaSoftwareOptions[0];
        Controls.Add(_softwareBox);

        Controls.Add(new Label
        {
            Text = "Changing server software can replace executable files in this server folder. Back up your server before switching. World and configuration files are not intentionally removed.",
            Location = new Point(26, 172),
            Size = new Size(480, 54),
            ForeColor = Color.FromArgb(160, 170, 190)
        });

        _status.Location = new Point(26, 232);
        _status.Size = new Size(480, 55);
        _status.ForeColor = Color.Silver;
        Controls.Add(_status);

        _install.Text = "Install";
        _install.Location = new Point(26, 300);
        _install.Size = new Size(140, 42);
        _install.BackColor = _accent;
        _install.ForeColor = Color.White;
        _install.FlatStyle = FlatStyle.Flat;
        _install.FlatAppearance.BorderSize = 0;
        _install.Click += async (_, _) => await InstallSelectedSoftwareAsync();
        Controls.Add(_install);

        _close.Text = "Close";
        _close.Location = new Point(180, 300);
        _close.Size = new Size(100, 42);
        _close.BackColor = Color.FromArgb(55, 62, 78);
        _close.ForeColor = Color.White;
        _close.FlatStyle = FlatStyle.Flat;
        _close.FlatAppearance.BorderSize = 0;
        _close.Click += (_, _) => Close();
        Controls.Add(_close);
        CancelButton = _close;
    }

    private Button MakeCloseButton()
    {
        var button = new Button { Text = "Close", Size = new Size(100, 36), DialogResult = DialogResult.Cancel, BackColor = Color.FromArgb(55, 62, 78), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
        button.FlatAppearance.BorderSize = 0;
        return button;
    }

    private void UpdateCurrentLabel()
    {
        _current.Text = "Currently installed: " + _profile.ServerSoftware + " for Minecraft " + _profile.MinecraftVersion +
            (string.IsNullOrWhiteSpace(_profile.LoaderVersion) ? "" : " (" + _profile.LoaderVersion + ")");
    }

    private async Task InstallSelectedSoftwareAsync()
    {
        if (_softwareBox.SelectedItem is not string software)
            return;

        var confirm = MessageBox.Show(this,
            "Install " + software + " for Minecraft " + _profile.MinecraftVersion + "? Back up your server before switching software.",
            "Confirm software change", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (confirm != DialogResult.Yes)
            return;

        _install.Enabled = false;
        _close.Enabled = false;
        _softwareBox.Enabled = false;
        try
        {
            var directory = _store.GetDirectory(_profile);
            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
                throw new DirectoryNotFoundException("The server profile folder could not be found.");

            void Report(string message)
            {
                if (IsDisposed || !IsHandleCreated)
                    return;
                try
                {
                    BeginInvoke(new Action(() => { if (!IsDisposed) _status.Text = message; }));
                }
                catch (InvalidOperationException)
                {
                }
            }

            Report("Preparing Java runtime...");
            var javaExecutable = await JavaRuntimeManager.EnsureRuntimeAsync(_profile.JavaMajorVersion, Report);

            string executableRelative;
            string loaderVersion = "";

            if (software.Equals("Vanilla", StringComparison.OrdinalIgnoreCase) ||
                software.Equals("Paper", StringComparison.OrdinalIgnoreCase) ||
                software.Equals("Fabric", StringComparison.OrdinalIgnoreCase) ||
                software.Equals("Purpur", StringComparison.OrdinalIgnoreCase))
            {
                var jarPath = Path.Combine(directory, "server.jar");
                await MinecraftServerDownloader.DownloadAsync(_profile.MinecraftVersion, software, jarPath, Report);
                executableRelative = Path.GetFileName(jarPath);
                if (software.Equals("Fabric", StringComparison.OrdinalIgnoreCase))
                    loaderVersion = "Fabric";
            }
            else
            {
                Report("Installing " + software + ". This can take several minutes...");
                var result = await JavaServerSoftwareInstaller.InstallAsync(software, _profile.MinecraftVersion, javaExecutable, directory, Report);
                if (result.ArgumentsFileRelativePath is not null)
                {
                    executableRelative = result.ArgumentsFileRelativePath;
                    loaderVersion = software;
                }
                else if (result.JarPath is not null)
                {
                    executableRelative = Path.GetRelativePath(directory, result.JarPath);
                    loaderVersion = software;
                }
                else
                {
                    throw new InvalidOperationException("The installer did not report a usable server file.");
                }
            }

            _profile.ServerSoftware = software;
            _profile.Executable = executableRelative.Replace('\\', '/');
            _profile.LoaderVersion = loaderVersion;
            _store.Save(_profile);
            Report(software + " is now installed for this server.");
            UpdateCurrentLabel();
            MessageBox.Show(this, software + " was installed. Start the server to use it.", "Software installed", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            _status.Text = "Installation failed.";
            MessageBox.Show(this, ex.Message, "Could not install server software", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            if (!IsDisposed)
            {
                _install.Enabled = true;
                _close.Enabled = true;
                _softwareBox.Enabled = true;
            }
        }
    }
}
