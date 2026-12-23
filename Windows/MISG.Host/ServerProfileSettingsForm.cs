using System.Drawing;

namespace MISG.Host;

public sealed class ServerProfileSettingsForm : Form
{
    private readonly ServerProfile _profile;
    private readonly NumericUpDown _minRam = new();
    private readonly NumericUpDown _maxRam = new();
    private readonly TextBox _jvmArgs = new();

    public ServerProfileSettingsForm(ServerProfile profile)
    {
        _profile = profile;
        Text = "Performance settings · " + profile.Name;
        Size = new Size(520, 310);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Color.FromArgb(14, 17, 24);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 9.5f);

        AddLabel("Minimum RAM (MB)", 20, 24);
        ConfigureNumber(_minRam, profile.MinRamMb, 210, 20);
        Controls.Add(_minRam);
        AddLabel("Maximum RAM (MB)", 20, 76);
        ConfigureNumber(_maxRam, profile.MaxRamMb, 210, 72);
        Controls.Add(_maxRam);
        AddLabel("Additional JVM arguments", 20, 128);
        _jvmArgs.Location = new Point(20, 154);
        _jvmArgs.Size = new Size(460, 32);
        _jvmArgs.BackColor = Color.FromArgb(34, 41, 56);
        _jvmArgs.ForeColor = Color.White;
        _jvmArgs.Text = profile.ExtraJvmArgs;
        Controls.Add(_jvmArgs);
        Controls.Add(new Label { Text = "Separate arguments with spaces. MISG passes them directly to Java.", Location = new Point(20, 190), AutoSize = true, ForeColor = Color.FromArgb(160, 170, 190) });

        var save = new Button { Text = "Save", Location = new Point(360, 225), Size = new Size(120, 38), BackColor = Color.FromArgb(105, 92, 255), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
        save.FlatAppearance.BorderSize = 0;
        save.Click += (_, _) =>
        {
            if (_maxRam.Value < _minRam.Value)
            {
                MessageBox.Show(this, "Maximum RAM must be greater than or equal to minimum RAM.", "Invalid RAM settings", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            _profile.MinRamMb = (int)_minRam.Value;
            _profile.MaxRamMb = (int)_maxRam.Value;
            _profile.ExtraJvmArgs = _jvmArgs.Text.Trim();
            DialogResult = DialogResult.OK;
            Close();
        };
        Controls.Add(save);
        var cancel = new Button { Text = "Cancel", Location = new Point(20, 225), Size = new Size(100, 38), DialogResult = DialogResult.Cancel };
        Controls.Add(cancel);
    }

    private void AddLabel(string text, int x, int y) => Controls.Add(new Label { Text = text, Location = new Point(x, y), AutoSize = true, ForeColor = Color.FromArgb(205, 215, 230) });

    private static void ConfigureNumber(NumericUpDown control, int value, int x, int y)
    {
        control.Location = new Point(x, y);
        control.Size = new Size(150, 30);
        control.Minimum = 512;
        control.Maximum = 65536;
        control.Increment = 256;
        control.Value = Math.Clamp(value, 512, 65536);
        control.BackColor = Color.FromArgb(34, 41, 56);
        control.ForeColor = Color.White;
        control.ThousandsSeparator = true;
    }
}
