using System.Drawing;

namespace MISG.Host;

public sealed class AutomationSettingsForm : Form
{
    private readonly CheckBox _enabled = new();
    private readonly CheckBox _startup = new();
    private readonly Label _selected = new();
    private AutomationSettings _settings = new();

    public AutomationSettingsForm()
    {
        Text = "MISG Settings";
        Size = new Size(560, 340);
        MinimumSize = new Size(520, 300);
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

        _selected.Text = string.IsNullOrWhiteSpace(_settings.AutomaticServerId)
            ? "Automatic server: not selected. Right-click a server version to choose one."
            : "An automatic server is selected. Choosing another version replaces it.";
        _selected.ForeColor = Color.Silver;
        _selected.Location = new Point(28, 178);
        _selected.Size = new Size(490, 48);
        Controls.Add(_selected);

        Controls.Add(new Label
        {
            Text = "MISG must be running in the background to detect a USB inserted after Windows has started.",
            ForeColor = Color.FromArgb(160, 170, 190),
            Location = new Point(28, 224),
            Size = new Size(490, 42)
        });

        var save = new Button { Text = "Save", Location = new Point(330, 270), Size = new Size(90, 38), BackColor = Color.FromArgb(105, 92, 255), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
        save.Click += (_, _) =>
        {
            try
            {
                _settings.Enabled = _enabled.Checked;
                _settings.RunAtWindowsStartup = _startup.Checked;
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

        var cancel = new Button { Text = "Cancel", Location = new Point(430, 270), Size = new Size(90, 38), BackColor = Color.FromArgb(55, 62, 78), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, DialogResult = DialogResult.Cancel };
        Controls.Add(cancel);
        AcceptButton = save;
        CancelButton = cancel;
    }
}
