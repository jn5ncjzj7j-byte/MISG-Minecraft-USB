using System.Drawing;

namespace MISG.Host;

public sealed class AutomationSettingsForm : Form
{
    private readonly CheckBox _enabled = new();
    private readonly CheckBox _startup = new();
    private readonly CheckBox _autoConnectPlayit = new();
    private readonly CheckBox _autoRestartCrash = new();
    private readonly CheckBox _scheduledRestart = new();
    private readonly DateTimePicker _restartTime = new();
    private readonly Func<bool> _isServerRunning;
    private readonly Label _selected = new();
    private AutomationSettings _settings = new();

    public AutomationSettingsForm(Func<bool> isServerRunning)
    {
        _isServerRunning = isServerRunning;
        Text = "MISG Settings";
        Size = new Size(600, 640);
        MinimumSize = new Size(560, 620);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(14, 17, 24);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10);

        _settings = AutomationSettings.Load(PortablePaths.Root);
        Controls.Add(new Label { Text = "Automation", Font = new Font("Segoe UI", 22, FontStyle.Bold), AutoSize = true, Location = new Point(24, 20) });

        _enabled.Text = "Automatically start my selected server when the MISG USB is detected";
        _enabled.AutoSize = true;
        _enabled.Location = new Point(28, 88);
        _enabled.Checked = _settings.Enabled;
        Controls.Add(_enabled);

        _startup.Text = "Start MISG in the background when I sign in to Windows";
        _startup.AutoSize = true;
        _startup.Location = new Point(28, 130);
        _startup.Checked = _settings.RunAtWindowsStartup;
        Controls.Add(_startup);

        _autoConnectPlayit.Text = "Automatically connect Playit whenever MISG starts";
        _autoConnectPlayit.AutoSize = true;
        _autoConnectPlayit.Location = new Point(28, 172);
        _autoConnectPlayit.Checked = _settings.AutoConnectPlayit;
        Controls.Add(_autoConnectPlayit);

        _selected.Text = string.IsNullOrWhiteSpace(_settings.AutomaticServerId)
            ? "Automatic server: not selected. Right-click a server version to choose one."
            : "An automatic server is selected. Choosing another version replaces it.";
        _selected.ForeColor = Color.Silver;
        _autoRestartCrash.Text = "Automatically restart a server after an unexpected crash (maximum 3 attempts per hour)";
        _autoRestartCrash.AutoSize = true;
        _autoRestartCrash.Location = new Point(28, 214);
        _autoRestartCrash.Checked = _settings.AutoRestartOnCrash;
        Controls.Add(_autoRestartCrash);

        _scheduledRestart.Text = "Schedule a daily server restart";
        _scheduledRestart.AutoSize = true;
        _scheduledRestart.Location = new Point(28, 250);
        _scheduledRestart.Checked = _settings.ScheduledRestartEnabled;
        Controls.Add(_scheduledRestart);

        Controls.Add(new Label { Text = "Restart time", Location = new Point(28, 286), AutoSize = true, ForeColor = Color.Silver });
        _restartTime.Format = DateTimePickerFormat.Custom;
        _restartTime.CustomFormat = "HH:mm";
        _restartTime.ShowUpDown = true;
        _restartTime.Location = new Point(150, 282);
        _restartTime.Width = 100;
        if (TimeOnly.TryParse(_settings.ScheduledRestartTime, out var parsedRestartTime))
            _restartTime.Value = DateTime.Today.Add(parsedRestartTime.ToTimeSpan());
        Controls.Add(_restartTime);

        _selected.Location = new Point(28, 326);
        _selected.Size = new Size(520, 42);
        Controls.Add(_selected);

        Controls.Add(new Label
        {
            Text = "MISG must be running in the background to detect a USB inserted after Windows has started.",
            ForeColor = Color.FromArgb(160, 170, 190),
            Location = new Point(28, 366),
            Size = new Size(520, 38)
        });

        Controls.Add(new Label { Text = "Danger zone", Font = new Font("Segoe UI", 13, FontStyle.Bold), ForeColor = Color.FromArgb(255, 125, 125), AutoSize = true, Location = new Point(28, 420) });
        Controls.Add(new Label { Text = "Remove MISG from this USB. You can choose whether to keep or erase server data.", ForeColor = Color.Silver, Location = new Point(28, 450), Size = new Size(520, 38) });
        var delete = new Button { Text = "Delete MISG…", Location = new Point(28, 495), Size = new Size(150, 38), BackColor = Color.FromArgb(145, 48, 58), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
        delete.FlatAppearance.BorderSize = 0;
        delete.Click += (_, _) => ConfirmDelete();
        Controls.Add(delete);

        var save = new Button { Text = "Save", Location = new Point(350, 550), Size = new Size(90, 38), BackColor = Color.FromArgb(105, 92, 255), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
        save.Click += (_, _) =>
        {
            try
            {
                _settings.Enabled = _enabled.Checked;
                _settings.RunAtWindowsStartup = _startup.Checked;
                _settings.AutoConnectPlayit = _autoConnectPlayit.Checked;
                _settings.AutoRestartOnCrash = _autoRestartCrash.Checked;
                _settings.ScheduledRestartEnabled = _scheduledRestart.Checked;
                _settings.ScheduledRestartTime = _restartTime.Value.ToString("HH:mm");
                AutomationSettings.Save(PortablePaths.Root, _settings);
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Could not save settings", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        };
        Controls.Add(save);

        var cancel = new Button { Text = "Cancel", Location = new Point(450, 550), Size = new Size(90, 38), BackColor = Color.FromArgb(55, 62, 78), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, DialogResult = DialogResult.Cancel };
        Controls.Add(cancel);
        AcceptButton = save;
        CancelButton = cancel;
    }

    private void ConfirmDelete()
    {
        using var dialog = new Form
        {
            Text = "Delete MISG",
            ClientSize = new Size(520, 310),
            StartPosition = FormStartPosition.CenterParent,
            BackColor = Color.FromArgb(14, 17, 24),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 10),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false
        };
        dialog.Controls.Add(new Label { Text = "What would you like to delete?", Font = new Font("Segoe UI", 17, FontStyle.Bold), AutoSize = true, Location = new Point(22, 20) });
        var appOnly = new RadioButton { Text = "Just the app — keep servers, worlds, Java runtimes and tools", AutoSize = true, Location = new Point(26, 78), Checked = true, ForeColor = Color.White };
        var everything = new RadioButton { Text = "Delete everything — erase all MISG data and tools on this USB", AutoSize = true, Location = new Point(26, 122), ForeColor = Color.White };
        var cancelChoice = new RadioButton { Text = "Cancel", AutoSize = true, Location = new Point(26, 166), ForeColor = Color.White };
        dialog.Controls.Add(appOnly);
        dialog.Controls.Add(everything);
        dialog.Controls.Add(cancelChoice);
        dialog.Controls.Add(new Label { Text = "This action cannot be undone. Make sure no server is running.", ForeColor = Color.FromArgb(255, 150, 150), Location = new Point(26, 208), Size = new Size(460, 32) });
        var deleteButton = new Button { Text = "Delete", Location = new Point(300, 255), Size = new Size(90, 36), BackColor = Color.FromArgb(145, 48, 58), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
        deleteButton.FlatAppearance.BorderSize = 0;
        deleteButton.Click += (_, _) => dialog.DialogResult = DialogResult.OK;
        var cancelButton = new Button { Text = "Cancel", Location = new Point(400, 255), Size = new Size(90, 36), BackColor = Color.FromArgb(55, 62, 78), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, DialogResult = DialogResult.Cancel };
        dialog.Controls.Add(deleteButton);
        dialog.Controls.Add(cancelButton);
        dialog.AcceptButton = deleteButton;
        dialog.CancelButton = cancelButton;
        if (dialog.ShowDialog(this) != DialogResult.OK || cancelChoice.Checked)
            return;
        if (_isServerRunning())
        {
            MessageBox.Show(this, "Stop all Minecraft servers before deleting MISG.", "A server is still running", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var confirmation = MessageBox.Show(this,
            everything.Checked
                ? "This will permanently delete the MISG application, every server, every world, all runtimes, tools and backups from this USB. Continue?"
                : "This will remove the MISG application files but keep server data, worlds, runtimes and tools. Continue?",
            "Confirm deletion",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2);
        if (confirmation != DialogResult.Yes)
            return;
        try
        {
            UninstallService.Schedule(PortablePaths.Root, everything.Checked);
            MessageBox.Show(this, "MISG will close and remove the selected files from this USB.", "Uninstall scheduled", MessageBoxButtons.OK, MessageBoxIcon.Information);
            Application.Exit();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Could not schedule deletion", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
