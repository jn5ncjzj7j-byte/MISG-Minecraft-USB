using System.Drawing;

namespace MISG.Host;

public sealed class DatapackManagerForm : Form
{
    private readonly string _datapacksDirectory;
    private readonly ListBox _items = new();
    private readonly Label _status = new();

    public DatapackManagerForm(ServerProfile profile, string serverDirectory)
    {
        if (!profile.Edition.Equals("Java", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("This datapack manager currently supports Java servers.");
        _datapacksDirectory = Path.Combine(BackupService.GetWorldPath(profile, serverDirectory), "datapacks");
        Directory.CreateDirectory(_datapacksDirectory);
        Text = "Datapack manager · " + profile.Name;
        Size = new Size(600, 420);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(14, 17, 24);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 9.5f);

        _items.Location = new Point(18, 18);
        _items.Size = new Size(548, 270);
        _items.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        _items.BackColor = Color.FromArgb(23, 28, 39);
        _items.ForeColor = Color.White;
        _items.BorderStyle = BorderStyle.None;
        Controls.Add(_items);

        var import = MakeButton("Import ZIP", 18, 305, 130);
        import.Click += (_, _) => ImportPack();
        Controls.Add(import);
        var remove = MakeButton("Remove selected", 158, 305, 150);
        remove.Click += (_, _) => RemoveSelected();
        Controls.Add(remove);
        var close = MakeButton("Close", 436, 305, 130);
        close.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
        close.DialogResult = DialogResult.Cancel;
        Controls.Add(close);

        _status.Location = new Point(18, 355);
        _status.Size = new Size(548, 28);
        _status.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
        _status.ForeColor = Color.Silver;
        Controls.Add(_status);
        RefreshItems();
    }

    private Button MakeButton(string text, int x, int y, int width) => new()
    {
        Text = text,
        Location = new Point(x, y),
        Size = new Size(width, 38),
        BackColor = Color.FromArgb(55, 62, 78),
        ForeColor = Color.White,
        FlatStyle = FlatStyle.Flat,
        FlatAppearance = { BorderSize = 0 }
    };

    private void ImportPack()
    {
        using var picker = new OpenFileDialog { Filter = "Datapack ZIP (*.zip)|*.zip", CheckFileExists = true };
        if (picker.ShowDialog(this) != DialogResult.OK)
            return;
        try
        {
            using var archive = System.IO.Compression.ZipFile.OpenRead(picker.FileName);
            if (archive.Entries.Count == 0 || !archive.Entries.Any(entry => entry.FullName.EndsWith("pack.mcmeta", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("The ZIP does not appear to contain a Java datapack with pack.mcmeta.");
            var destination = Path.Combine(_datapacksDirectory, Path.GetFileName(picker.FileName));
            File.Copy(picker.FileName, destination, true);
            RefreshItems();
            _status.Text = "Datapack copied. Run /reload in the server console or restart the server.";
        }
        catch (Exception ex)
        {
            _status.Text = "Import failed: " + ex.Message;
        }
    }

    private void RemoveSelected()
    {
        if (_items.SelectedItem is not string file)
            return;
        var path = Path.Combine(_datapacksDirectory, file);
        if (File.Exists(path))
            File.Delete(path);
        RefreshItems();
        _status.Text = "Datapack removed. Reload or restart the server.";
    }

    private void RefreshItems()
    {
        _items.Items.Clear();
        foreach (var file in Directory.EnumerateFiles(_datapacksDirectory, "*.zip").Select(Path.GetFileName).Where(name => name is not null))
            _items.Items.Add(file!);
        _status.Text = _items.Items.Count + " datapack ZIP file(s) in this world.";
    }
}
