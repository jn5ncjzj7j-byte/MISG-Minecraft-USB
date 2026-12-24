using System.Drawing;

namespace MISG.Host;

public sealed class SoftwareManagerForm : Form
{
    private static readonly string[] JavaSoftwareOptions = { "Vanilla", "Paper", "Fabric", "Purpur", "Forge", "NeoForge", "Spigot" };

    private readonly ProfileStore _store;
    private readonly ServerProfile _profile;
    private readonly Label _current = new();
    private readonly ComboBox _softwareBox = new();
    private readonly Button _softwareInstall = new();
    private readonly ComboBox _javaVersion = new();
    private readonly Button _javaInstall = new();
    private readonly Button _crossplayInstall = new();
    private readonly Label _status = new();

    public SoftwareManagerForm(ProfileStore store, ServerProfile profile)
    {
        _store = store;
        _profile = profile;

        Text = "Software Manager";
        ClientSize = new Size(690, 620);
        MinimumSize = new Size(650, 560);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(14, 17, 24);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10);
        AutoScroll = true;

        Controls.Add(new Label { Text = "Software Manager", Font = new Font("Segoe UI", 23, FontStyle.Bold), AutoSize = true, Location = new Point(28, 22) });
        Controls.Add(new Label { Text = "Install and manage server software and tools on your selected MISG storage.", ForeColor = Color.Silver, AutoSize = true, Location = new Point(31, 64) });

        var y = 108;

        if (profile.Edition.Equals("Java", StringComparison.OrdinalIgnoreCase))
        {
            var softwareCard = CreateCard("Server software", "", y, 110);
            _current.ForeColor = Color.FromArgb(180, 190, 207);
            _current.AutoSize = true;
            _current.MaximumSize = new Size(400, 0);
            _current.Location = new Point(18, 40);
            UpdateCurrentLabel();
            softwareCard.Controls.Add(_current);

            _softwareBox.DropDownStyle = ComboBoxStyle.DropDownList;
            _softwareBox.Items.AddRange(JavaSoftwareOptions);
            _softwareBox.SelectedItem = JavaSoftwareOptions.Contains(profile.ServerSoftware) ? profile.ServerSoftware : JavaSoftwareOptions[0];
            _softwareBox.SetBounds(450, 16, 165, 34);
            softwareCard.Controls.Add(_softwareBox);

            _softwareInstall = CreateButton("Install / Switch", 450, 58);
            _softwareInstall.Click += async (_, _) => await InstallSelectedSoftwareAsync();
            softwareCard.Controls.Add(_softwareInstall);
            y += 124;
        }
        else
        {
            CreateCard("Server software", "Bedrock servers run the official Mojang executable. There is no alternate server software to install for this server.", y, 90);
            y += 104;
        }

        var playitCard = CreateCard("Playit", "Download the official signed Windows agent to the USB, then launch it for account sign-in and tunnel setup.", y, 110);
        var playitButton = CreateButton("Install / Open Playit", 450, 58);
        playitButton.Click += (_, _) => { using var form = new PlayitSetupForm(); form.ShowDialog(this); };
        playitCard.Controls.Add(playitButton);
        y += 124;

        var javaCard = CreateCard("Java Runtime", "Install a portable Eclipse Temurin Java runtime into MISG storage. New Java servers also install their required runtime automatically.", y, 110);
        _javaVersion.DropDownStyle = ComboBoxStyle.DropDownList;
        _javaVersion.Items.AddRange(new object[] { "8", "16", "17", "21", "25" });
        _javaVersion.SelectedItem = "21";
        _javaVersion.SetBounds(450, 16, 80, 34);
        javaCard.Controls.Add(_javaVersion);
        _javaInstall = CreateButton("Install Java", 450, 58);
        _javaInstall.Click += async (_, _) => await InstallJavaAsync();
        javaCard.Controls.Add(_javaInstall);
        y += 124;

        var crossplayEligible = profile.Edition.Equals("Java", StringComparison.OrdinalIgnoreCase) &&
            (profile.ServerSoftware.Equals("Paper", StringComparison.OrdinalIgnoreCase) || profile.ServerSoftware.Equals("Fabric", StringComparison.OrdinalIgnoreCase));
        var crossplayDescription = crossplayEligible
            ? $"Selected server: {profile.Name} · {profile.ServerSoftware} {profile.MinecraftVersion}. Geyser and Floodgate will be installed into this server's plugins or mods folder."
            : "Select a Java Paper or Fabric server to install Bedrock cross-play components (Geyser + Floodgate).";
        var crossplayCard = CreateCard("Geyser + Floodgate (Bedrock cross-play)", crossplayDescription, y, 110);
        _crossplayInstall = CreateButton("Install cross-play", 450, 58);
        _crossplayInstall.Enabled = crossplayEligible;
        _crossplayInstall.Click += async (_, _) => await InstallCrossplayAsync();
        crossplayCard.Controls.Add(_crossplayInstall);
        y += 124;

        _status.Text = "Ready.";
        _status.ForeColor = Color.FromArgb(165, 178, 198);
        _status.Location = new Point(31, y);
        _status.Size = new Size(625, 42);
        Controls.Add(_status);
        y += 48;

        var close = new Button { Text = "Close", Location = new Point(535, y), Size = new Size(125, 38), BackColor = Color.FromArgb(55, 62, 78), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
        close.FlatAppearance.BorderSize = 0;
        close.Click += (_, _) => Close();
        Controls.Add(close);
        CancelButton = close;
    }

    private Panel CreateCard(string title, string description, int top, int height)
    {
        var panel = new Panel { Location = new Point(28, top), Size = new Size(630, height), BackColor = Color.FromArgb(23, 28, 39) };
        panel.Controls.Add(new Label { Text = title, Font = new Font("Segoe UI", 13, FontStyle.Bold), AutoSize = true, Location = new Point(16, 12) });
        if (!string.IsNullOrWhiteSpace(description))
            panel.Controls.Add(new Label { Text = description, ForeColor = Color.FromArgb(180, 190, 207), Location = new Point(18, 40), Size = new Size(405, height - 50) });
        Controls.Add(panel);
        return panel;
    }

    private Button CreateButton(string text, int x, int y)
    {
        var button = new Button
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(165, 38),
            BackColor = Color.FromArgb(105, 92, 255),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        button.FlatAppearance.BorderSize = 0;
        return button;
    }

    private void UpdateCurrentLabel()
    {
        _current.Text = "Currently installed: " + _profile.ServerSoftware + " for Minecraft " + _profile.MinecraftVersion +
            (string.IsNullOrWhiteSpace(_profile.LoaderVersion) ? "" : " (" + _profile.LoaderVersion + ")");
    }

    private void SetStatus(string message)
    {
        if (IsDisposed || !IsHandleCreated)
            return;
        if (InvokeRequired)
        {
            try
            {
                BeginInvoke(new Action(() => { if (!IsDisposed) _status.Text = message; }));
            }
            catch (InvalidOperationException)
            {
            }
            return;
        }
        _status.Text = message;
    }

    private async Task InstallSelectedSoftwareAsync()
    {
        if (_softwareBox.SelectedItem is not string software)
            return;

        var confirm = MessageBox.Show(this,
            "Install " + software + " for Minecraft " + _profile.MinecraftVersion + "? This replaces the current server executable. Back up your server first. World and configuration files are not intentionally removed.",
            "Confirm software change", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (confirm != DialogResult.Yes)
            return;

        _softwareInstall.Enabled = false;
        _softwareBox.Enabled = false;
        try
        {
            var directory = _store.GetDirectory(_profile);
            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
                throw new DirectoryNotFoundException("The server profile folder could not be found.");

            var requiredMajor = JavaRuntimeManager.GetRequiredMajor(_profile.MinecraftVersion);
            SetStatus("Preparing Java runtime...");
            var javaExecutable = await JavaRuntimeManager.EnsureRuntimeAsync(requiredMajor, SetStatus);

            string executableRelative;
            string loaderVersion = "";

            if (software.Equals("Vanilla", StringComparison.OrdinalIgnoreCase) ||
                software.Equals("Paper", StringComparison.OrdinalIgnoreCase) ||
                software.Equals("Fabric", StringComparison.OrdinalIgnoreCase) ||
                software.Equals("Purpur", StringComparison.OrdinalIgnoreCase))
            {
                var jarPath = Path.Combine(directory, "server.jar");
                await MinecraftServerDownloader.DownloadAsync(_profile.MinecraftVersion, software, jarPath, SetStatus);
                executableRelative = Path.GetFileName(jarPath);
                if (software.Equals("Fabric", StringComparison.OrdinalIgnoreCase))
                    loaderVersion = "Fabric";
            }
            else
            {
                SetStatus("Installing " + software + ". This can take several minutes...");
                var result = await JavaServerSoftwareInstaller.InstallAsync(software, _profile.MinecraftVersion, javaExecutable, directory, SetStatus);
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
            _profile.JavaMajorVersion = requiredMajor;
            _store.Save(_profile);
            UpdateCurrentLabel();
            SetStatus(software + " is now installed for this server.");
            MessageBox.Show(this, software + " was installed. Start the server to use it.", "Software installed", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            SetStatus("Installation failed.");
            MessageBox.Show(this, ex.Message, "Could not install server software", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            if (!IsDisposed)
            {
                _softwareInstall.Enabled = true;
                _softwareBox.Enabled = true;
            }
        }
    }

    private async Task InstallJavaAsync()
    {
        if (!int.TryParse(_javaVersion.SelectedItem?.ToString(), out var major))
            return;
        _javaInstall.Enabled = false;
        try
        {
            await JavaRuntimeManager.EnsureRuntimeAsync(major, SetStatus);
            SetStatus($"Java {major} installed and ready on this MISG storage.");
            MessageBox.Show(this, $"Portable Java {major} is ready.", "Installation complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            SetStatus("Java installation failed: " + ex.Message);
            MessageBox.Show(this, ex.Message, "Java installation failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _javaInstall.Enabled = true;
        }
    }

    private async Task InstallCrossplayAsync()
    {
        var directory = _store.GetDirectory(_profile);
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
        {
            MessageBox.Show(this, "The selected server folder could not be found on this storage.", "Server not found", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        _crossplayInstall.Enabled = false;
        try
        {
            await CrossplayInstaller.InstallAsync(directory, _profile.ServerSoftware, _profile.MinecraftVersion, SetStatus);
            _profile.BedrockCrossplayEnabled = true;
            _store.Save(_profile);
            SetStatus("Geyser and Floodgate are installed. Restart the server to load them.");
            MessageBox.Show(this, "Geyser and Floodgate were installed. Restart the server to load cross-play. Make sure UDP port 19132 is reachable through your network or tunnel.", "Installation complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            SetStatus("Cross-play installation failed: " + ex.Message);
            MessageBox.Show(this, ex.Message, "Cross-play installation failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _crossplayInstall.Enabled = true;
        }
    }
}
