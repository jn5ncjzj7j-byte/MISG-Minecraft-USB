using System.Drawing;

namespace MISG.Host;

public sealed class PortableSetupForm : Form
{
    private readonly TextBox _destination = new();
    private readonly TextBox _source = new();
    private readonly CheckBox _shortcuts = new();
    private readonly Label _status = new();
    private readonly Button _install = new();
    private readonly Button _copy = new();
    private readonly Button _repair = new();

    public PortableSetupForm()
    {
        Text = "MISG USB Setup";
        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "logo.ico");
        if (File.Exists(iconPath))
            Icon = new Icon(iconPath);
        Size = new Size(690, 510);
        MinimumSize = new Size(600, 470);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(14, 17, 24);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10);

        var logoPath = Path.Combine(AppContext.BaseDirectory, "Assets", "logo.png");
        if (File.Exists(logoPath))
        {
            using var image = Image.FromFile(logoPath);
            Controls.Add(new PictureBox
            {
                Image = new Bitmap(image),
                SizeMode = PictureBoxSizeMode.Zoom,
                Location = new Point(24, 20),
                Size = new Size(58, 58)
            });
        }

        Controls.Add(new Label { Text = "MISG USB Setup", Font = new Font("Segoe UI", 22, FontStyle.Bold), AutoSize = true, Location = new Point(96, 24) });
        Controls.Add(new Label { Text = "Install MISG on a USB drive or copy an existing MISG USB to another USB.", ForeColor = Color.Silver, AutoSize = true, Location = new Point(28, 88) });

        Controls.Add(new Label { Text = "Destination USB folder", AutoSize = true, Location = new Point(28, 138) });
        _destination.SetBounds(28, 166, 500, 34);
        ConfigureTextBox(_destination);
        Controls.Add(_destination);
        var browseDestination = MakeButton("Browse", 540, 164, 105, 38);
        browseDestination.Click += (_, _) => Browse(_destination);
        Controls.Add(browseDestination);

        Controls.Add(new Label { Text = "Source MISG USB folder (for USB-to-USB copy)", AutoSize = true, Location = new Point(28, 224) });
        _source.SetBounds(28, 252, 500, 34);
        ConfigureTextBox(_source);
        Controls.Add(_source);
        var browseSource = MakeButton("Browse", 540, 250, 105, 38);
        browseSource.Click += (_, _) => Browse(_source);
        Controls.Add(browseSource);

        _shortcuts.Text = "Create Desktop and Start Menu shortcuts";
        _shortcuts.Checked = true;
        _shortcuts.AutoSize = true;
        _shortcuts.Location = new Point(28, 310);
        Controls.Add(_shortcuts);

        _status.Text = "Choose a destination USB folder to begin.";
        _status.ForeColor = Color.Silver;
        _status.AutoSize = true;
        _status.Location = new Point(28, 354);
        Controls.Add(_status);

        _install.Text = "Install to USB";
        _install.SetBounds(28, 400, 175, 44);
        StylePrimary(_install);
        _install.Click += (_, _) => InstallCurrentApp();
        Controls.Add(_install);

        _copy.Text = "USB to USB";
        _copy.SetBounds(212, 400, 135, 44);
        StylePrimary(_copy);
        _copy.Click += (_, _) => CopyExistingUsb();
        Controls.Add(_copy);

        _repair.Text = "Repair / Update";
        _repair.SetBounds(356, 400, 145, 44);
        StylePrimary(_repair);
        _repair.Click += async (_, _) => await RepairInstallationAsync();
        Controls.Add(_repair);

        var close = MakeButton("Close", 510, 400, 135, 44);
        close.Click += (_, _) => Close();
        Controls.Add(close);
    }

    private static void ConfigureTextBox(TextBox box)
    {
        box.ReadOnly = true;
        box.BackColor = Color.FromArgb(34, 41, 56);
        box.ForeColor = Color.White;
        box.BorderStyle = BorderStyle.FixedSingle;
    }

    private Button MakeButton(string text, int x, int y, int width, int height) => new()
    {
        Text = text,
        Location = new Point(x, y),
        Size = new Size(width, height),
        BackColor = Color.FromArgb(55, 62, 78),
        ForeColor = Color.White,
        FlatStyle = FlatStyle.Flat,
        Cursor = Cursors.Hand
    };

    private static void StylePrimary(Button button)
    {
        button.BackColor = Color.FromArgb(105, 92, 255);
        button.ForeColor = Color.White;
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 0;
    }

    private void Browse(TextBox target)
    {
        using var picker = new FolderBrowserDialog { Description = "Choose a USB folder", UseDescriptionForTitle = true, ShowNewFolderButton = true };
        if (picker.ShowDialog(this) == DialogResult.OK)
            target.Text = picker.SelectedPath;
    }

    private void InstallCurrentApp()
    {
        if (string.IsNullOrWhiteSpace(_destination.Text))
        {
            MessageBox.Show(this, "Choose the destination USB folder first.");
            return;
        }

        try
        {
            _status.Text = "Copying MISG files to USB...";
            var executable = PortableSetupService.InstallTo(_destination.Text, _shortcuts.Checked);
            _status.Text = "MISG was copied to the USB.";
            if (MessageBox.Show(this, "MISG has been copied. Open the portable app from the USB now?", "Installation complete", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(executable) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            _status.Text = "Installation failed.";
            MessageBox.Show(this, ex.Message, "MISG USB Setup", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task RepairInstallationAsync()
    {
        if (string.IsNullOrWhiteSpace(_destination.Text))
        {
            MessageBox.Show(this, "Choose the USB drive that contains the MISG folder first.");
            return;
        }

        var installation = Path.Combine(_destination.Text, "MISG");
        _repair.Enabled = false;
        _install.Enabled = false;
        _copy.Enabled = false;
        try
        {
            _status.Text = "Preparing verified repair...";
            await PortableRepairService.RepairFromLatestReleaseAsync(installation, message => BeginInvoke(new Action(() => _status.Text = message)));
            _status.Text = "MISG repair completed.";
            MessageBox.Show(this, "MISG application files were repaired or updated. Existing server data, worlds, runtimes, tools, and backups were preserved.", "Repair complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            _status.Text = "Repair could not be completed.";
            MessageBox.Show(this, ex.Message, "MISG USB Setup", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _repair.Enabled = true;
            _install.Enabled = true;
            _copy.Enabled = true;
        }
    }

    private void CopyExistingUsb()
    {
        if (string.IsNullOrWhiteSpace(_source.Text) || string.IsNullOrWhiteSpace(_destination.Text))
        {
            MessageBox.Show(this, "Choose both the source and destination USB folders.");
            return;
        }

        try
        {
            _status.Text = "Copying MISG and its data to the destination USB...";
            PortableSetupService.CopyUsbToUsb(_source.Text, _destination.Text, _shortcuts.Checked);
            _status.Text = "USB-to-USB copy completed.";
            MessageBox.Show(this, "MISG was copied to the destination folder. Check that the files are present before removing the source USB.", "Copy complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            _status.Text = "Copy failed.";
            MessageBox.Show(this, ex.Message, "MISG USB Setup", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
