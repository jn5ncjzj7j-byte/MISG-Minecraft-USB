using System.Drawing;

namespace MISG.Host;

public sealed class SetupWizardForm : Form
{
    private readonly ProfileStore _store;
    private readonly ComboBox _edition = new();
    private readonly ComboBox _javaSoftware = new();
    private readonly ComboBox _bedrockSoftware = new();
    private readonly TextBox _name = new();
    private readonly TextBox _version = new();
    private readonly TextBox _javaFile = new();
    private readonly TextBox _bedrockFile = new();
    private readonly Label _driveInfo = new();
    private readonly Label _estimate = new();
    private readonly Label _status = new();
    private readonly ProgressBar _progress = new();
    private readonly Button _install = new();
    private readonly Color _background = Color.FromArgb(14, 17, 24);
    private readonly Color _panel = Color.FromArgb(23, 28, 39);
    private readonly Color _accent = Color.FromArgb(105, 92, 255);

    public SetupWizardForm(ProfileStore store)
    {
        _store = store;
        Text = "MISG Installation Wizard";
        Size = new Size(760, 730);
        MinimumSize = new Size(700, 690);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = _background;
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10);
        BuildLayout();
        UpdateEditionFields();
        UpdateSpaceEstimate();
    }

    private void BuildLayout()
    {
        var heading = new Label
        {
            Text = "Set up your Minecraft server",
            Font = new Font("Segoe UI", 23, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(28, 22)
        };
        Controls.Add(heading);
        Controls.Add(new Label
        {
            Text = "Choose what to install. MISG keeps server files and Java on this USB drive.",
            ForeColor = Color.FromArgb(165, 175, 195),
            AutoSize = true,
            Location = new Point(31, 65)
        });

        var content = new Panel
        {
            Location = new Point(28, 108),
            Size = new Size(688, 470),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            BackColor = _panel,
            Padding = new Padding(20)
        };
        Controls.Add(content);

        AddLabel(content, "1. Minecraft edition", 20, 18);
        _edition.DropDownStyle = ComboBoxStyle.DropDownList;
        _edition.Items.AddRange(new object[] { "Java Edition", "Bedrock Edition", "Both editions" });
        _edition.SelectedIndex = 0;
        _edition.Location = new Point(22, 48);
        _edition.Size = new Size(300, 34);
        _edition.BackColor = Color.FromArgb(34, 41, 56);
        _edition.ForeColor = Color.White;
        _edition.SelectedIndexChanged += (_, _) => { UpdateEditionFields(); UpdateSpaceEstimate(); };
        content.Controls.Add(_edition);

        AddLabel(content, "Java server software", 355, 18);
        _javaSoftware.DropDownStyle = ComboBoxStyle.DropDownList;
        _javaSoftware.Items.AddRange(new object[] { "Vanilla", "Paper", "Purpur", "Spigot", "Fabric", "Forge", "NeoForge", "Quilt" });
        _javaSoftware.SelectedIndex = 0;
        _javaSoftware.Location = new Point(357, 48);
        _javaSoftware.Size = new Size(290, 34);
        _javaSoftware.BackColor = Color.FromArgb(34, 41, 56);
        _javaSoftware.ForeColor = Color.White;
        content.Controls.Add(_javaSoftware);

        AddLabel(content, "2. Server profile name", 20, 98);
        StyleTextBox(_name, "My Minecraft Server", 22, 128, 300);
        _name.Text = "My Minecraft Server";
        content.Controls.Add(_name);

        AddLabel(content, "3. Minecraft version (Java)", 355, 98);
        StyleTextBox(_version, "1.21.1", 357, 128, 290);
        _version.Text = "1.21.1";
        _version.TextChanged += (_, _) => UpdateSpaceEstimate();
        content.Controls.Add(_version);

        AddLabel(content, "4. Java server file (.jar)", 20, 180);
        StyleTextBox(_javaFile, "Choose a server JAR file", 22, 210, 500);
        _javaFile.ReadOnly = true;
        content.Controls.Add(_javaFile);
        var browseJava = MakeButton("Browse", 535, 208, 110, 38);
        browseJava.Click += (_, _) => BrowseJava();
        content.Controls.Add(browseJava);

        AddLabel(content, "5. Bedrock server executable", 20, 262);
        StyleTextBox(_bedrockFile, "Choose bedrock_server.exe", 22, 292, 500);
        _bedrockFile.ReadOnly = true;
        content.Controls.Add(_bedrockFile);

        AddLabel(content, "Bedrock server type", 20, 345);
        _bedrockSoftware.DropDownStyle = ComboBoxStyle.DropDownList;
        _bedrockSoftware.Items.AddRange(new object[] { "Official Bedrock Dedicated Server", "PocketMine-MP (plugins)", "PowerNukkitX (plugins)" });
        _bedrockSoftware.SelectedIndex = 0;
        _bedrockSoftware.Location = new Point(22, 373);
        _bedrockSoftware.Size = new Size(500, 32);
        _bedrockSoftware.BackColor = Color.FromArgb(34, 41, 56);
        _bedrockSoftware.ForeColor = Color.White;
        content.Controls.Add(_bedrockSoftware);
        var browseBedrock = MakeButton("Browse", 535, 290, 110, 38);
        browseBedrock.Click += (_, _) => BrowseBedrock();
        content.Controls.Add(browseBedrock);

        AddLabel(content, "Installation destination", 20, 410);
        _driveInfo.Text = "Files will be stored beside MISG.Host.exe.";
        _driveInfo.ForeColor = Color.FromArgb(165, 175, 195);
        _driveInfo.AutoSize = true;
        _driveInfo.Location = new Point(22, 438);
        content.Controls.Add(_driveInfo);

        var bottom = new Panel { Location = new Point(28, 595), Size = new Size(688, 115), Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
        Controls.Add(bottom);
        _estimate.Text = "Estimated space: calculating...";
        _estimate.AutoSize = true;
        _estimate.Location = new Point(0, 0);
        _estimate.ForeColor = Color.FromArgb(190, 200, 220);
        bottom.Controls.Add(_estimate);

        _progress.Location = new Point(0, 31);
        _progress.Size = new Size(688, 12);
        _progress.Style = ProgressBarStyle.Continuous;
        bottom.Controls.Add(_progress);

        _status.Text = "Ready to install.";
        _status.AutoSize = true;
        _status.Location = new Point(0, 54);
        _status.ForeColor = Color.FromArgb(165, 175, 195);
        bottom.Controls.Add(_status);

        _install.Text = "Install to USB";
        _install.Size = new Size(170, 44);
        _install.Location = new Point(518, 65);
        _install.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
        _install.BackColor = _accent;
        _install.ForeColor = Color.White;
        _install.FlatStyle = FlatStyle.Flat;
        _install.FlatAppearance.BorderSize = 0;
        _install.Font = new Font("Segoe UI", 10, FontStyle.Bold);
        _install.Click += async (_, _) => await InstallAsync();
        bottom.Controls.Add(_install);

        try
        {
            var root = Path.GetPathRoot(PortablePaths.Root);
            var drive = root is null ? null : new DriveInfo(root);
            if (drive is { IsReady: true })
                _driveInfo.Text = $"Destination: {root}   ·   {drive.AvailableFreeSpace / 1024d / 1024 / 1024:0.0} GB free";
        }
        catch
        {
        }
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

    private void StyleTextBox(TextBox box, string placeholder, int x, int y, int width)
    {
        box.PlaceholderText = placeholder;
        box.Location = new Point(x, y);
        box.Size = new Size(width, 34);
        box.BackColor = Color.FromArgb(34, 41, 56);
        box.ForeColor = Color.White;
        box.BorderStyle = BorderStyle.FixedSingle;
    }

    private Button MakeButton(string text, int x, int y, int width, int height)
    {
        return new Button
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(width, height),
            BackColor = Color.FromArgb(55, 62, 78),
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
        _version.Visible = showJava;
        _javaFile.Visible = showJava;
        _javaSoftware.Visible = showJava;
        _bedrockFile.Visible = showBedrock;
        _bedrockSoftware.Visible = showBedrock;
        foreach (Control control in _bedrockFile.Parent.Controls)
        {
            if (control is Label label && (label.Text == "5. Bedrock server executable" || label.Text == "Bedrock server type"))
                label.Visible = showBedrock;
            if (control is Label javaLabel && javaLabel.Text == "3. Minecraft version (Java)")
                javaLabel.Visible = showJava;
            if (control is Label softwareLabel && softwareLabel.Text.StartsWith("Java "))
            {
                softwareLabel.Text = crossplay ? "Java software for Geyser crossplay" : "Java server software";
                softwareLabel.Visible = showJava;
            }
            if (control is Label fileLabel && fileLabel.Text == "4. Java server file (.jar)")
                fileLabel.Visible = showJava;
        }
        var bedrockBrowse = _bedrockFile.Parent.Controls.OfType<Button>().FirstOrDefault(button => button.Text == "Browse" && button.Location.Y > 260);
        if (bedrockBrowse is not null)
            bedrockBrowse.Visible = showBedrock;
        _bedrockFile.Enabled = showBedrock;
        _bedrockSoftware.Enabled = showBedrock;
        _javaSoftware.Enabled = showJava;
        var desiredSoftware = crossplay ? new[] { "Paper", "Fabric" } : new[] { "Vanilla", "Paper", "Purpur", "Spigot", "Fabric", "Forge", "NeoForge", "Quilt" };
        var selectedSoftware = _javaSoftware.SelectedItem?.ToString();
        if (_javaSoftware.Items.Count != desiredSoftware.Length || !desiredSoftware.SequenceEqual(_javaSoftware.Items.Cast<string>()))
        {
            _javaSoftware.Items.Clear();
            _javaSoftware.Items.AddRange(desiredSoftware);
            _javaSoftware.SelectedItem = desiredSoftware.Contains(selectedSoftware) ? selectedSoftware : desiredSoftware[0];
        }
        foreach (Control control in Controls)
        {
            if (control is Panel panel && panel.Controls.Count > 0)
            {
                foreach (Control child in panel.Controls)
                {
                    if (child is Button button && button.Text == "Browse")
                    {
                        var isJavaButton = button.Location.Y < 260;
                        button.Visible = isJavaButton ? showJava : showBedrock;
                        button.Enabled = isJavaButton ? showJava : showBedrock;
                    }
                }
            }
        }
    }

    private void BrowseJava()
    {
        using var picker = new OpenFileDialog
        {
            Title = "Choose a Minecraft Java server JAR",
            Filter = "Java server (*.jar)|*.jar|All files (*.*)|*.*",
            CheckFileExists = true
        };
        if (picker.ShowDialog(this) == DialogResult.OK)
        {
            _javaFile.Text = picker.FileName;
            UpdateSpaceEstimate();
        }
    }

    private void BrowseBedrock()
    {
        using var picker = new OpenFileDialog
        {
            Title = "Choose bedrock_server.exe from the extracted Bedrock server folder",
            Filter = "Bedrock server (bedrock_server.exe)|bedrock_server.exe|Executable (*.exe)|*.exe",
            CheckFileExists = true
        };
        if (picker.ShowDialog(this) == DialogResult.OK)
        {
            _bedrockFile.Text = picker.FileName;
            UpdateSpaceEstimate();
        }
    }

    private void UpdateSpaceEstimate()
    {
        long bytes = 0;
        if (File.Exists(_javaFile.Text))
            bytes += new FileInfo(_javaFile.Text).Length;
        if (File.Exists(_bedrockFile.Text))
            bytes += GetDirectorySize(Path.GetDirectoryName(_bedrockFile.Text)!);
        if (_edition.SelectedIndex is 0 or 2)
            bytes += 300L * 1024 * 1024;
        var mb = bytes / 1024d / 1024;
        _estimate.Text = $"Estimated additional space: {(mb < 1024 ? $"{mb:0} MB" : $"{mb / 1024:0.00} GB")}  ·  includes an approximate Java runtime allowance";
    }

    private static long GetDirectorySize(string directory)
    {
        try
        {
            return Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories)
                .Sum(path => new FileInfo(path).Length);
        }
        catch
        {
            return 0;
        }
    }

    private async Task InstallAsync()
    {
        var choice = _edition.SelectedIndex;
        var wantsJava = choice is 0 or 2;
        var wantsBedrock = choice == 1;
        if (string.IsNullOrWhiteSpace(_name.Text))
        {
            MessageBox.Show(this, "Enter a server profile name.", "Missing information", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (wantsJava && !File.Exists(_javaFile.Text))
        {
            MessageBox.Show(this, "Choose a Java server JAR file.", "Missing Java server", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (wantsBedrock && _bedrockSoftware.SelectedIndex != 0)
        {
            MessageBox.Show(this, "This plugin server engine is listed in the software catalog, but its dedicated runtime and plugin installer are not implemented yet. Choose Official Bedrock Dedicated Server for this build.", "Coming in a later update", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (wantsBedrock && !File.Exists(_bedrockFile.Text))
        {
            MessageBox.Show(this, "Choose bedrock_server.exe from the extracted Bedrock server folder.", "Missing Bedrock server", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        int javaMajor = 0;
        if (wantsJava)
        {
            try
            {
                javaMajor = JavaRuntimeManager.GetRequiredMajor(_version.Text.Trim());
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Invalid Minecraft version", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }

        var required = (wantsJava ? 300L * 1024 * 1024 + new FileInfo(_javaFile.Text).Length : 0)
            + (wantsBedrock ? GetDirectorySize(Path.GetDirectoryName(_bedrockFile.Text)!) : 0);
        try
        {
            var root = Path.GetPathRoot(PortablePaths.Root);
            if (root is not null)
            {
                var drive = new DriveInfo(root);
                if (drive.IsReady && drive.AvailableFreeSpace < required + 150L * 1024 * 1024)
                {
                    MessageBox.Show(this, "There may not be enough free space on this drive. Free up space or use a larger USB drive.", "Not enough USB space", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Could not check USB space", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _install.Enabled = false;
        _progress.Value = 0;
        try
        {
            var safeName = _name.Text.Trim();
            if (wantsJava)
            {
                _status.Text = "Copying Java server files to the USB...";
                var javaProfile = new ServerProfile
                {
                    Name = safeName,
                    Edition = "Java",
                    ServerSoftware = _javaSoftware.SelectedItem?.ToString() ?? "Vanilla",
                    MinecraftVersion = _version.Text.Trim(),
                    JavaMajorVersion = javaMajor,
                    BedrockCrossplayEnabled = choice == 2
                };
                _store.Create(javaProfile, _javaFile.Text);
                _progress.Value = 30;
                await JavaRuntimeManager.EnsureRuntimeAsync(javaMajor, message => SetStatus(message));
                _progress.Value = wantsBedrock ? 65 : 100;
            }

            if (wantsBedrock)
            {
                _status.Text = "Copying Bedrock server files to the USB...";
                var bedrockProfile = new ServerProfile
                {
                    Name = choice == 2 ? safeName + " (Bedrock)" : safeName,
                    Edition = "Bedrock",
                    ServerSoftware = _bedrockSoftware.SelectedItem?.ToString() ?? "Official Bedrock Dedicated Server",
                    MinecraftVersion = "Bedrock"
                };
                _store.Create(bedrockProfile, _bedrockFile.Text);
                _progress.Value = 100;
            }

            _status.Text = "Installation completed. Your server profile is ready.";
            DialogResult = DialogResult.OK;
            var completion = choice == 2
                ? "Java server profile created. Geyser crossplay is selected, but automatic Geyser/Floodgate installation is not available in this build yet."
                : "Setup completed! Your server is now available in the MISG dashboard.";
            MessageBox.Show(this, completion, "Installation complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
            Close();
        }
        catch (Exception ex)
        {
            _status.Text = "Installation failed. Check the error and try again.";
            MessageBox.Show(this, ex.Message, "Installation failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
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
