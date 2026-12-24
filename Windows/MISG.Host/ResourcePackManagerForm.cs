using System.Drawing;

namespace MISG.Host;

public sealed class ResourcePackManagerForm : Form
{
    private readonly string _propertiesPath;
    private readonly TextBox _url = new();
    private readonly TextBox _sha1 = new();
    private readonly CheckBox _required = new();

    public ResourcePackManagerForm(string serverDirectory)
    {
        _propertiesPath = Path.Combine(serverDirectory, "server.properties");
        Text = "Server resource pack";
        Size = new Size(620, 360);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Color.FromArgb(14, 17, 24);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 9.5f);

        var properties = File.Exists(_propertiesPath) ? File.ReadAllLines(_propertiesPath) : Array.Empty<string>();
        _url.Text = ReadValue(properties, "resource-pack");
        _sha1.Text = ReadValue(properties, "resource-pack-sha1");
        _required.Checked = ReadValue(properties, "require-resource-pack").Equals("true", StringComparison.OrdinalIgnoreCase);

        Controls.Add(new Label { Text = "Public HTTPS resource-pack URL", Location = new Point(22, 22), AutoSize = true });
        Configure(_url, 22, 50, 555);
        Controls.Add(_url);
        Controls.Add(new Label { Text = "SHA-1 (40 hexadecimal characters)", Location = new Point(22, 100), AutoSize = true });
        Configure(_sha1, 22, 128, 555);
        Controls.Add(_sha1);
        _required.Text = "Require players to accept the resource pack";
        _required.AutoSize = true;
        _required.Location = new Point(22, 178);
        Controls.Add(_required);
        Controls.Add(new Label
        {
            Text = "MISG stores the URL and hash in server.properties. The ZIP must be hosted at a public HTTPS URL; MISG does not host files for remote players.",
            Location = new Point(22, 212),
            Size = new Size(555, 48),
            ForeColor = Color.FromArgb(165, 175, 195)
        });

        var save = new Button { Text = "Save", Location = new Point(457, 275), Size = new Size(120, 38), BackColor = Color.FromArgb(105, 92, 255), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
        save.FlatAppearance.BorderSize = 0;
        save.Click += (_, _) => SaveChanges();
        Controls.Add(save);
        var cancel = new Button { Text = "Cancel", Location = new Point(22, 275), Size = new Size(110, 38), DialogResult = DialogResult.Cancel };
        Controls.Add(cancel);
    }

    private static void Configure(TextBox box, int x, int y, int width)
    {
        box.Location = new Point(x, y);
        box.Size = new Size(width, 32);
        box.BackColor = Color.FromArgb(34, 41, 56);
        box.ForeColor = Color.White;
        box.BorderStyle = BorderStyle.FixedSingle;
    }

    private static string ReadValue(IEnumerable<string> lines, string key)
    {
        var line = lines.FirstOrDefault(value => value.StartsWith(key + "=", StringComparison.OrdinalIgnoreCase));
        return line is null ? "" : line[(line.IndexOf('=') + 1)..].Trim();
    }

    private void SaveChanges()
    {
        var url = _url.Text.Trim();
        if (url.Length > 0 && (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps))
        {
            MessageBox.Show(this, "Enter a valid public HTTPS URL.", "Invalid resource-pack URL", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var hash = _sha1.Text.Trim();
        if (hash.Length > 0 && (hash.Length != 40 || hash.Any(character => !Uri.IsHexDigit(character))))
        {
            MessageBox.Show(this, "The SHA-1 value must contain exactly 40 hexadecimal characters.", "Invalid SHA-1", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try
        {
            var lines = File.Exists(_propertiesPath) ? File.ReadAllLines(_propertiesPath).ToList() : new List<string>();
            SetValue(lines, "resource-pack", url);
            SetValue(lines, "resource-pack-sha1", hash);
            SetValue(lines, "require-resource-pack", _required.Checked ? "true" : "false");
            File.WriteAllLines(_propertiesPath, lines);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Could not save resource-pack settings", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static void SetValue(List<string> lines, string key, string value)
    {
        var index = lines.FindIndex(line => line.StartsWith(key + "=", StringComparison.OrdinalIgnoreCase));
        var updated = key + "=" + value;
        if (index >= 0)
            lines[index] = updated;
        else
            lines.Add(updated);
    }
}
