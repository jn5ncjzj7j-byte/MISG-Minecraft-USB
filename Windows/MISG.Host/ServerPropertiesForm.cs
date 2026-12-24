using System.Drawing;

namespace MISG.Host;

public sealed class ServerPropertiesForm : Form
{
    private readonly string _propertiesPath;
    private readonly DataGridView _grid = new();
    private readonly List<string> _originalLines;

    public ServerPropertiesForm(string serverDirectory, string edition)
    {
        _propertiesPath = Path.Combine(serverDirectory, "server.properties");
        if (!File.Exists(_propertiesPath))
            File.WriteAllText(_propertiesPath, "");
        _originalLines = File.ReadAllLines(_propertiesPath).ToList();
        Text = edition + " server.properties";
        Size = new Size(760, 560);
        MinimumSize = new Size(620, 420);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(14, 17, 24);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 9.5f);

        _grid.Location = new Point(18, 18);
        _grid.Size = new Size(708, 440);
        _grid.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        _grid.BackgroundColor = Color.FromArgb(23, 28, 39);
        _grid.ForeColor = Color.Black;
        _grid.AllowUserToAddRows = true;
        _grid.AllowUserToDeleteRows = true;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grid.Columns.Add("Key", "Property");
        _grid.Columns.Add("Value", "Value");
        foreach (var line in _originalLines)
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith("#") || !trimmed.Contains('='))
                continue;
            var split = trimmed.IndexOf('=');
            _grid.Rows.Add(trimmed[..split], trimmed[(split + 1)..]);
        }
        Controls.Add(_grid);

        var save = new Button { Text = "Save changes", Location = new Point(586, 472), Size = new Size(140, 38), Anchor = AnchorStyles.Right | AnchorStyles.Bottom, BackColor = Color.FromArgb(105, 92, 255), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
        save.FlatAppearance.BorderSize = 0;
        save.Click += (_, _) => SaveChanges();
        Controls.Add(save);
        var cancel = new Button { Text = "Cancel", Location = new Point(18, 472), Size = new Size(110, 38), Anchor = AnchorStyles.Left | AnchorStyles.Bottom, DialogResult = DialogResult.Cancel };
        Controls.Add(cancel);
    }

    private void SaveChanges()
    {
        try
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (DataGridViewRow row in _grid.Rows)
            {
                if (row.IsNewRow)
                    continue;
                var key = Convert.ToString(row.Cells[0].Value)?.Trim();
                var value = Convert.ToString(row.Cells[1].Value) ?? "";
                if (string.IsNullOrWhiteSpace(key) || key.Contains('=') || key.Contains('\n') || key.Contains('\r'))
                    continue;
                values[key] = value.Replace("\r", "").Replace("\n", "");
            }

            var output = new List<string>();
            var written = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var line in _originalLines)
            {
                var trimmed = line.Trim();
                if (trimmed.Length == 0 || trimmed.StartsWith("#") || !trimmed.Contains('='))
                {
                    output.Add(line);
                    continue;
                }
                var split = trimmed.IndexOf('=');
                var key = trimmed[..split];
                if (values.TryGetValue(key, out var value))
                {
                    output.Add(key + "=" + value);
                    written.Add(key);
                }
            }
            foreach (var item in values.Where(item => !written.Contains(item.Key)))
                output.Add(item.Key + "=" + item.Value);
            File.WriteAllLines(_propertiesPath, output);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Could not save properties", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
