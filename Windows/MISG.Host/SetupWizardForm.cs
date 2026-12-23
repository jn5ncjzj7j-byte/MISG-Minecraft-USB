using System.Drawing;

namespace MISG.Host;

public sealed class SetupWizardForm : Form
{
    private readonly ProfileStore _store;
    private readonly ComboBox _edition = new();
    private readonly ComboBox _javaSoftware = new();
    private readonly ComboBox _version = new();
    private readonly TextBox _versionSearch = new();
    private readonly Button _findVersions = new();
    private readonly Label _versionSearchLabel = new();
    private readonly TextBox _name = new();
    private readonly TextBox _bedrockFile = new();
    private readonly CheckBox _eula = new();
    private readonly Label _destination = new();
    private readonly Label _status = new();
    private readonly ProgressBar _progress = new();
    private readonly Button _install = new();
    private Button _browseBedrock = new();
    private readonly Label _softwareLabel = new();
    private readonly Label _versionLabel = new();
    private readonly Label _bedrockLabel = new();
    private readonly Color _background = Color.FromArgb(14, 17, 24);
    private readonly Color _panel = Color.FromArgb(23, 28, 39);
    private readonly Color _accent = Color.FromArgb(105, 92, 255);
    private IReadOnlyList<MinecraftRelease> _releases = Array.Empty<MinecraftRelease>();
    private bool _nameEdited;
    private bool _updatingName;

    public SetupWizardForm(ProfileStore store)
    {
        _store = store;
        Text = "MISG Minecraft Server Setup";
        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "logo.ico");
        if (File.Exists(iconPath))
            Icon = new Icon(iconPath);
        Size = new Size(760, 650);
        MinimumSize = new Size(640, 590);
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = _background;
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10);
        BuildLayout();
        UpdateEditionFields();
        Shown += async (_, _) => await LoadVersionsAsync();
    }

    private void BuildLayout()
    {
        var logoPath = Path.Combine(AppContext.BaseDirectory, "Assets", "logo.png");
        if (File.Exists(logoPath))
        {
            using var source = Image.FromFile(logoPath);
            Controls.Add(new PictureBox
            {
                Image = new Bitmap(source),
                SizeMode = PictureBoxSizeMode.Zoom,
                Location = new Point(28, 20),
                Size = new Size(58, 58),
                BackColor = Color.Transparent
            });
        }
        Controls.Add(new Label
        {
            Text = "Create your Minecraft server",
            Font = new Font("Segoe UI", 23, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(100, 22)
        });
        Controls.Add(new Label
        {
            Text = "MISG downloads supported server software and stores everything in your selected USB location.",
            ForeColor = Color.FromArgb(165, 175, 195),
            AutoSize = true,
            Location = new Point(103, 65)
        });

        var content = new Panel
        {
            Location = new Point(28, 108),
            Size = new Size(688, 400),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            BackColor = _panel
        };
        Controls.Add(content);
        content.Resize += (_, _) => ResizeContentLayout(content);

        AddLabel(content, "Minecraft edition", 22, 20);
        ConfigureCombo(_edition, 22, 50, 300);
        _edition.Anchor = AnchorStyles.Top | AnchorStyles.Left;
        _edition.Items.AddRange(new object[] { "Java Edition", "Bedrock Edition", "Both editions" });
        _edition.SelectedIndex = 0;
        _edition.SelectedIndexChanged += (_, _) => { UpdateEditionFields(); UpdateSuggestedName(); };
        content.Controls.Add(_edition);

        _softwareLabel.Text = "Server software";
        _softwareLabel.AutoSize = true;
        _softwareLabel.Location = new Point(355, 20);
        _softwareLabel.ForeColor = Color.FromArgb(205, 215, 230);
        _softwareLabel.Font = new Font("Segoe UI", 9, FontStyle.Bold);
        content.Controls.Add(_softwareLabel);
        ConfigureCombo(_javaSoftware, 357, 50, 290);
        _javaSoftware.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _javaSoftware.Items.AddRange(new object[] { "Vanilla", "Paper", "Fabric" });
        _javaSoftware.SelectedIndex = 0;
        _javaSoftware.SelectedIndexChanged += (_, _) => UpdateSuggestedName();
        content.Controls.Add(_javaSoftware);

        AddLabel(content, "Server name", 22, 105);
        ConfigureTextBox(_name, "My Minecraft Server", 22, 135, 300);
        _name.Anchor = AnchorStyles.Top | AnchorStyles.Left;
        _name.Text = "Minecraft Server";
        _name.TextChanged += (_, _) => { if (!_updatingName) _nameEdited = true; };
        content.Controls.Add(_name);

        _versionLabel.Text = "Minecraft version";
        _versionLabel.AutoSize = true;
        _versionLabel.Location = new Point(355, 105);
        _versionLabel.ForeColor = Color.FromArgb(205, 215, 230);
        _versionLabel.Font = new Font("Segoe UI", 9, FontStyle.Bold);
        content.Controls.Add(_versionLabel);
        ConfigureCombo(_version, 357, 135, 290);
        _version.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _version.Enabled = false;
        _version.SelectedIndexChanged += (_, _) => UpdateSuggestedName();
        _version.Items.Add("Loading official Minecraft versions...");
        _version.SelectedIndex = 0;
        content.Controls.Add(_version);
        _versionSearchLabel.Text = "Find a version online or on this USB";
        _versionSearchLabel.AutoSize = true;
        _versionSearchLabel.Location = new Point(355, 178);
        _versionSearchLabel.ForeColor = Color.FromArgb(205, 215, 230);
        _versionSearchLabel.Font = new Font("Segoe UI", 9, FontStyle.Bold);
        content.Controls.Add(_versionSearchLabel);
        ConfigureTextBox(_versionSearch, "Search version, e.g. 1.21.1 or 26.4", 357, 205, 205);
        _versionSearch.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        content.Controls.Add(_versionSearch);
        _findVersions.Text = "Find";
        _findVersions.Location = new Point(570, 204);
        _findVersions.Size = new Size(77, 36);
        _findVersions.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _findVersions.BackColor = Color.FromArgb(55, 62, 78);
        _findVersions.ForeColor = Color.White;
        _findVersions.FlatStyle = FlatStyle.Flat;
        _findVersions.FlatAppearance.BorderSize = 0;
        _findVersions.Click += (_, _) => SearchVersionResults();
        content.Controls.Add(_findVersions);

        _bedrockLabel.Text = "Bedrock server executable";
        _bedrockLabel.AutoSize = true;
        _bedrockLabel.Location = new Point(22, 195);
        _bedrockLabel.ForeColor = Color.FromArgb(205, 215, 230);
        _bedrockLabel.Font = new Font("Segoe UI", 9, FontStyle.Bold);
        content.Controls.Add(_bedrockLabel);
        ConfigureTextBox(_bedrockFile, "Select bedrock_server.exe", 22, 225, 500);
        _bedrockFile.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        _bedrockFile.ReadOnly = true;
        content.Controls.Add(_bedrockFile);
        _browseBedrock = MakeButton("Browse", 535, 223, 110, 36, Color.FromArgb(55, 62, 78));
        _browseBedrock.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _browseBedrock.Click += (_, _) => BrowseBedrock();
        content.Controls.Add(_browseBedrock);

        _eula.Text = "I have read and agree to the Minecraft End User License Agreement.";
        _eula.ForeColor = Color.FromArgb(210, 220, 235);
        _eula.AutoSize = true;
        _eula.Location = new Point(22, 290);
        _eula.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        _eula.Checked = false;
        content.Controls.Add(_eula);

        _destination.Text = "Storage: " + PortablePaths.Root;
        _destination.ForeColor = Color.FromArgb(155, 175, 200);
        _destination.Location = new Point(22, 340);
        _destination.Size = new Size(630, 36);
        _destination.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        content.Controls.Add(_destination);

        _status.Text = "Loading the official Minecraft version list...";
        _status.ForeColor = Color.FromArgb(175, 185, 205);
        _status.AutoSize = true;
        _status.Location = new Point(28, 526);
        _status.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        Controls.Add(_status);

        _progress.Location = new Point(28, 555);
        _progress.Size = new Size(688, 12);
        _progress.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        _progress.Style = ProgressBarStyle.Continuous;
        Controls.Add(_progress);

        _install.Text = "Download and install";
        _install.Location = new Point(506, 580);
        _install.Size = new Size(210, 46);
        _install.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
        _install.BackColor = _accent;
        _install.ForeColor = Color.White;
        _install.FlatStyle = FlatStyle.Flat;
        _install.FlatAppearance.BorderSize = 0;
        _install.Font = new Font("Segoe UI", 10, FontStyle.Bold);
        _install.Click += async (_, _) => await InstallAsync();
        Controls.Add(_install);

        var cancel = MakeButton("Cancel", 28, 580, 120, 46, Color.FromArgb(55, 62, 78));
        cancel.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
        cancel.DialogResult = DialogResult.Cancel;
        Controls.Add(cancel);
        CancelButton = cancel;
    }

    private void ResizeContentLayout(Panel content)
    {
        var width = content.ClientSize.Width;
        var leftWidth = Math.Max(180, (width - 66) / 2);
        var rightX = 44 + leftWidth;
        _edition.Width = leftWidth;
        _name.Width = leftWidth;
        _softwareLabel.Location = new Point(rightX, 20);
        _javaSoftware.Location = new Point(rightX, 50);
        _javaSoftware.Width = Math.Max(180, width - rightX - 22);
        _versionLabel.Location = new Point(rightX, 105);
        _version.Location = new Point(rightX, 135);
        _version.Width = Math.Max(180, width - rightX - 22);
        _versionSearch.Location = new Point(rightX, 205);
        _versionSearch.Width = Math.Max(120, width - rightX - 110);
        _findVersions.Location = new Point(width - _findVersions.Width - 22, 204);
        _bedrockFile.Width = Math.Max(180, width - 22 - _browseBedrock.Width - 35);
        _browseBedrock.Location = new Point(width - _browseBedrock.Width - 22, 223);
        _destination.Width = Math.Max(180, width - 44);
    }

    private void AddLabel(Control parent, string text, int x, int y)
    {
        parent.Controls.Add(new Label
        {
            Text = text,
            AutoSize = true,
            Location = new Point(x, y),
            ForeColor = Color.FromArgb(205, 215, 230),
            Font = new Font("Segoe UI", 9, FontStyle.Bold)
        });
    }

    private void ConfigureCombo(ComboBox combo, int x, int y, int width)
    {
        combo.DropDownStyle = ComboBoxStyle.DropDownList;
        combo.Location = new Point(x, y);
        combo.Size = new Size(width, 34);
        combo.BackColor = Color.FromArgb(34, 41, 56);
        combo.ForeColor = Color.White;
    }

    private void ConfigureTextBox(TextBox box, string placeholder, int x, int y, int width)
    {
        box.PlaceholderText = placeholder;
        box.Location = new Point(x, y);
        box.Size = new Size(width, 34);
        box.BackColor = Color.FromArgb(34, 41, 56);
        box.ForeColor = Color.White;
        box.BorderStyle = BorderStyle.FixedSingle;
    }

    private Button MakeButton(string text, int x, int y, int width, int height, Color color)
    {
        return new Button
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(width, height),
            BackColor = color,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            FlatAppearance = { BorderSize = 0 },
            Cursor = Cursors.Hand
        };
    }

    private void UpdateEditionFields()
    {
        var choice = _edition.SelectedIndex;
        var showJava = choice is 0 or 2;
        var showBedrock = choice == 1;
        var crossplay = choice == 2;

        _javaSoftware.Visible = showJava;
        _version.Visible = showJava;
        _versionSearch.Visible = showJava;
        _versionSearchLabel.Visible = showJava;
        _findVersions.Visible = showJava;
        _eula.Visible = showJava;
        _bedrockFile.Visible = showBedrock;
        _browseBedrock.Visible = showBedrock;
        _bedrockLabel.Visible = showBedrock;
        _softwareLabel.Text = crossplay ? "Crossplay software (Geyser-ready)" : "Java server software";
        _softwareLabel.Visible = showJava;
        _versionLabel.Visible = showJava;

        var choices = crossplay ? new[] { "Paper", "Fabric" } : new[] { "Vanilla", "Paper", "Purpur", "Spigot", "Forge", "NeoForge", "Fabric" };
        var current = _javaSoftware.SelectedItem?.ToString();
        if (!_javaSoftware.Items.Cast<string>().SequenceEqual(choices))
        {
            _javaSoftware.Items.Clear();
            _javaSoftware.Items.AddRange(choices);
            _javaSoftware.SelectedItem = choices.Contains(current) ? current : choices[0];
        }
    }

    private void UpdateSuggestedName()
    {
        if (_nameEdited)
            return;
        var edition = _edition.SelectedIndex == 1 ? "Bedrock" : "Minecraft";
        var version = _edition.SelectedIndex == 1 ? "" : " " + (GetSelectedVersion() ?? "");
        var software = _edition.SelectedIndex == 1 ? "" : " " + (_javaSoftware.SelectedItem?.ToString() ?? "Vanilla");
        var suggested = (edition + version + software).Trim();
        _updatingName = true;
        _name.Text = suggested;
        _updatingName = false;
    }

    private async Task LoadVersionsAsync()
    {
        try
        {
            _status.Text = "Getting Minecraft releases from Mojang...";
            _releases = await MinecraftServerDownloader.GetReleasesAsync();
            SearchVersionResults();
            if (_version.Items.Count > 0)
            {
                _version.Enabled = true;
                _status.Text = $"Loaded {_releases.Count} official releases and checked USB installations.";
                UpdateSuggestedName();
            }
            else
            {
                _status.Text = "No Minecraft releases were returned. Check your internet connection.";
            }
        }
        catch (Exception ex)
        {
            _status.Text = "Could not load versions: " + ex.Message;
            _version.Items.Clear();
            _version.Items.Add("Version list unavailable");
            _version.SelectedIndex = 0;
        }
    }

    private void SearchVersionResults()
    {
        var query = _versionSearch.Text.Trim();
        var installed = _store.Load()
            .Where(profile => profile.Edition == "Java")
            .Select(profile => profile.MinecraftVersion)
            .Where(version => !string.IsNullOrWhiteSpace(version))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var matches = _releases
            .Where(release => string.IsNullOrWhiteSpace(query) || release.Id.Contains(query, StringComparison.OrdinalIgnoreCase))
            .Select(release => release.Id)
            .ToList();
        var localMatches = installed
            .Where(version => string.IsNullOrWhiteSpace(query) || version.Contains(query, StringComparison.OrdinalIgnoreCase))
            .ToList();
        var previous = GetSelectedVersion();
        _version.BeginUpdate();
        _version.Items.Clear();
        foreach (var version in localMatches)
            _version.Items.Add("USB · " + version);
        foreach (var version in matches.Where(version => !localMatches.Contains(version, StringComparer.OrdinalIgnoreCase)))
            _version.Items.Add("Online · " + version);
        _version.EndUpdate();
        var previousItem = _version.Items.Cast<string>().FirstOrDefault(item => item.EndsWith(previous ?? "\0", StringComparison.OrdinalIgnoreCase));
        if (previousItem is not null)
            _version.SelectedItem = previousItem;
        else if (_version.Items.Count > 0)
            _version.SelectedIndex = 0;
        _version.Enabled = _version.Items.Count > 0;
        _status.Text = _version.Items.Count == 0
            ? "No matching versions found online or on this USB."
            : $"Found {localMatches.Count} on USB and {matches.Count} online.";
        UpdateSuggestedName();
    }

    private string? GetSelectedVersion()
    {
        var item = _version.SelectedItem?.ToString();
        if (string.IsNullOrWhiteSpace(item))
            return null;
        var separator = item.IndexOf(" · ", StringComparison.Ordinal);
        return separator >= 0 ? item[(separator + 3)..] : item;
    }

    private void BrowseBedrock()
    {
        using var picker = new OpenFileDialog
        {
            Title = "Choose bedrock_server.exe from the extracted official Bedrock server folder",
            Filter = "Bedrock server (bedrock_server.exe)|bedrock_server.exe",
            CheckFileExists = true
        };
        if (picker.ShowDialog(this) == DialogResult.OK)
            _bedrockFile.Text = picker.FileName;
    }

    private async Task InstallAsync()
    {
        if (string.IsNullOrWhiteSpace(_name.Text))
        {
            MessageBox.Show(this, "Enter a server name.", "Missing information", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var choice = _edition.SelectedIndex;
        var wantsBedrock = choice == 1;
        if (!wantsBedrock && !_eula.Checked)
        {
            MessageBox.Show(this, "Please read and accept the Minecraft EULA before creating this Java server. MISG will then create eula.txt with eula=true for this server.", "EULA acceptance required", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (!wantsBedrock && GetSelectedVersion() is null)
        {
            MessageBox.Show(this, "Select a Minecraft release from the official version list.", "Version required", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        _install.Enabled = false;
        _progress.Value = 0;
        string? downloadedFile = null;
        string? downloadedBedrockDirectory = null;
        string? downloadedBedrockVersion = null;
        try
        {
            var safeName = _name.Text.Trim();
            if (wantsBedrock)
            {
                if (!File.Exists(_bedrockFile.Text))
                {
                    var bedrockDownloads = Path.Combine(PortablePaths.Root, "data", "downloads");
                    var result = await BedrockServerDownloader.DownloadLatestAsync(bedrockDownloads, SetStatus);
                    _bedrockFile.Text = result.ExecutablePath;
                    downloadedBedrockDirectory = result.ExtractedDirectory;
                    downloadedBedrockVersion = result.Version;
                }
                SetStatus("Copying Bedrock server files to the selected USB location...");
                var bedrockProfile = new ServerProfile
                {
                    Name = safeName,
                    Edition = "Bedrock",
                    ServerSoftware = "Official Bedrock Dedicated Server",
                    MinecraftVersion = downloadedBedrockVersion ?? "Imported Bedrock"
                };
                _store.Create(bedrockProfile, _bedrockFile.Text);
                _progress.Value = 100;
            }
            else
            {
                var version = GetSelectedVersion()!;
                var software = _javaSoftware.SelectedItem?.ToString() ?? "Vanilla";
                var installerSoftware = software.Equals("Forge", StringComparison.OrdinalIgnoreCase) ||
                                        software.Equals("NeoForge", StringComparison.OrdinalIgnoreCase) ||
                                        software.Equals("Spigot", StringComparison.OrdinalIgnoreCase);
                var localProfile = installerSoftware ? null : _store.Load().FirstOrDefault(item =>
                    item.Edition == "Java" &&
                    item.MinecraftVersion.Equals(version, StringComparison.OrdinalIgnoreCase) &&
                    item.ServerSoftware.Equals(software, StringComparison.OrdinalIgnoreCase));
                var javaMajor = localProfile is not null
                    ? localProfile.JavaMajorVersion
                    : await MinecraftServerDownloader.GetRequiredJavaMajorAsync(version);
                SetStatus("Minecraft " + version + " requires Java " + javaMajor + ". Preparing the server files...");
                _progress.Value = 10;

                var profile = new ServerProfile
                {
                    Name = safeName,
                    Edition = "Java",
                    ServerSoftware = software,
                    MinecraftVersion = version,
                    JavaMajorVersion = javaMajor,
                    EulaAccepted = true,
                    BedrockCrossplayEnabled = choice == 2
                };

                var downloadDirectory = Path.Combine(PortablePaths.Root, "data", "downloads");
                Directory.CreateDirectory(downloadDirectory);
                if (installerSoftware)
                {
                    var stagingDirectory = Path.Combine(downloadDirectory, "server-install-" + Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(stagingDirectory);
                    try
                    {
                        var javaExecutable = await JavaRuntimeManager.EnsureRuntimeAsync(javaMajor, SetStatus);
                        var result = await JavaServerSoftwareInstaller.InstallAsync(software, version, javaExecutable, stagingDirectory, SetStatus);
                        if (!string.IsNullOrWhiteSpace(result.ArgumentsFileRelativePath))
                            _store.CreateFromDirectory(profile, stagingDirectory, result.ArgumentsFileRelativePath);
                        else if (!string.IsNullOrWhiteSpace(result.JarPath) && File.Exists(result.JarPath))
                            _store.Create(profile, result.JarPath);
                        else
                            throw new InvalidDataException(software + " installer did not produce a server launch file.");
                    }
                    finally
                    {
                        if (Directory.Exists(stagingDirectory))
                            Directory.Delete(stagingDirectory, true);
                    }
                    _progress.Value = 92;
                }
                else
                {
                    downloadedFile = Path.Combine(downloadDirectory, "server-" + Guid.NewGuid().ToString("N") + ".jar");
                    if (localProfile is not null)
                    {
                        var localDirectory = _store.GetDirectory(localProfile);
                        var localServerFile = Path.Combine(localDirectory, localProfile.Executable);
                        if (!File.Exists(localServerFile))
                            throw new FileNotFoundException("The selected USB server files could not be found.", localServerFile);
                        File.Copy(localServerFile, downloadedFile, true);
                        SetStatus("Reusing Minecraft " + version + " files already stored on this USB.");
                    }
                    else
                    {
                        await MinecraftServerDownloader.DownloadAsync(version, software, downloadedFile, SetStatus);
                    }
                    _progress.Value = 55;
                    SetStatus("Copying server files to your selected USB location...");
                    _store.Create(profile, downloadedFile);
                    _progress.Value = 70;

                    if (choice == 2)
                    {
                        var serverDirectory = _store.GetDirectory(profile);
                        await CrossplayInstaller.InstallAsync(serverDirectory, software, version, SetStatus);
                        _progress.Value = 88;
                    }

                    await JavaRuntimeManager.EnsureRuntimeAsync(javaMajor, SetStatus);
                }
                _progress.Value = 100;
            }

            SetStatus("Installation complete. The server has not been started.");
            DialogResult = DialogResult.OK;
            var completion = choice == 2
                ? $"Minecraft {GetSelectedVersion()} with {_javaSoftware.SelectedItem}, Geyser, Floodgate, and the matching Java runtime were installed. Bedrock connections use UDP port 19132; configure your network or tunnel to forward UDP traffic to this port."
                : wantsBedrock
                    ? "The Bedrock server files were copied to your selected USB location."
                    : $"Minecraft {GetSelectedVersion()} with {_javaSoftware.SelectedItem} and the matching Java runtime are installed on your USB.";
            MessageBox.Show(this, completion, "Installation complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
            Close();
        }
        catch (Exception ex)
        {
            SetStatus("Installation failed: " + ex.Message);
            MessageBox.Show(this, ex.Message, "Installation failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            if (downloadedFile is not null && File.Exists(downloadedFile))
                File.Delete(downloadedFile);
            if (downloadedBedrockDirectory is not null && Directory.Exists(downloadedBedrockDirectory))
                Directory.Delete(downloadedBedrockDirectory, true);
            _install.Enabled = true;
        }
    }

    private void SetStatus(string message)
    {
        if (IsDisposed)
            return;
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => SetStatus(message)));
            return;
        }
        _status.Text = message;
    }
}
