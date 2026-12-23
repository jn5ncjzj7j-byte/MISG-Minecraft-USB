using System.Drawing;

namespace MISG.Host;

public sealed class BackupManagerForm : Form
{
    private readonly ServerProfile _profile;
    private readonly string _serverDirectory;
    private readonly string _root;
    private readonly ListBox _backups = new();
    private readonly Label _status = new();

    public BackupManagerForm(ServerProfile profile, string serverDirectory, string root, bool restoreOnly)
    {
        _profile = profile;
        _serverDirectory = serverDirectory;
        _root = root;
        Text = "World backups · " + profile.Name;
        Size = new Size(620, 490);
        MinimumSize = new Size(540, 360);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(14, 17, 24);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 9.5f);

        _backups.Location = new Point(18, 18);
        _backups.Size = new Size(568, 280);
        _backups.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        _backups.BackColor = Color.FromArgb(23, 28, 39);
        _backups.ForeColor = Color.White;
        _backups.BorderStyle = BorderStyle.None;
        Controls.Add(_backups);

        var create = MakeButton("Back up now", 18, 316, 130);
        create.Click += (_, _) => CreateBackup();
        Controls.Add(create);

        var restore = MakeButton("Restore selected", 158, 316, 150);
        restore.Click += (_, _) => RestoreSelected();
        Controls.Add(restore);

        var export = MakeButton("Export selected", 18, 360, 150);
        export.Click += (_, _) => ExportSelected();
        Controls.Add(export);

        var import = MakeButton("Import backup ZIP", 178, 360, 150);
        import.Click += (_, _) => ImportBackup();
        Controls.Add(import);

        var close = MakeButton("Close", 456, 316, 130);
        close.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
        close.DialogResult = DialogResult.Cancel;
        Controls.Add(close);

        _status.Location = new Point(18, 410);
        _status.Size = new Size(568, 30);
        _status.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
        _status.ForeColor = Color.FromArgb(165, 175, 195);
        Controls.Add(_status);

        if (restoreOnly)
            create.Enabled = false;
        RefreshBackups();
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

    private void CreateBackup()
    {
        try
        {
            var path = BackupService.CreateBackup(_profile, _serverDirectory, _root);
            BackupService.ApplyRetention(_profile, _root, 10);
            _status.Text = "Backup created: " + Path.GetFileName(path);
            RefreshBackups();
        }
        catch (Exception ex)
        {
            _status.Text = "Backup failed: " + ex.Message;
        }
    }

    private void RestoreSelected()
    {
        if (_backups.SelectedItem is not BackupEntry backup)
            return;
        if (MessageBox.Show(this, "Restore this backup? The current world folder will be replaced.", "Confirm restore", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;
        try
        {
            BackupService.RestoreBackup(_profile, _serverDirectory, backup.FilePath);
            _status.Text = "World restored from " + Path.GetFileName(backup.FilePath);
        }
        catch (Exception ex)
        {
            _status.Text = "Restore failed: " + ex.Message;
        }
    }

    private void ExportSelected()
    {
        if (_backups.SelectedItem is not BackupEntry backup)
            return;
        using var picker = new SaveFileDialog
        {
            FileName = Path.GetFileName(backup.FilePath),
            Filter = "ZIP backup (*.zip)|*.zip"
        };
        if (picker.ShowDialog(this) != DialogResult.OK)
            return;
        try
        {
            File.Copy(backup.FilePath, picker.FileName, true);
            _status.Text = "Backup exported to " + picker.FileName;
        }
        catch (Exception ex)
        {
            _status.Text = "Export failed: " + ex.Message;
        }
    }

    private void ImportBackup()
    {
        using var picker = new OpenFileDialog { Filter = "ZIP backup (*.zip)|*.zip", CheckFileExists = true };
        if (picker.ShowDialog(this) != DialogResult.OK)
            return;
        try
        {
            using (var archive = System.IO.Compression.ZipFile.OpenRead(picker.FileName))
            {
                if (archive.Entries.Count == 0)
                    throw new InvalidDataException("The selected ZIP is empty.");
                foreach (var entry in archive.Entries)
                {
                    var destination = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "misg-backup-check", entry.FullName));
                    var root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "misg-backup-check")) + Path.DirectorySeparatorChar;
                    if (!destination.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("The ZIP contains an unsafe file path.");
                }
            }
            var backupDirectory = Path.Combine(_root, "data", "backups");
            Directory.CreateDirectory(backupDirectory);
            var destinationPath = Path.Combine(backupDirectory, _profile.Id + "_imported_" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip");
            File.Copy(picker.FileName, destinationPath, true);
            RefreshBackups();
            _status.Text = "Backup imported. Select it and choose Restore selected when ready.";
        }
        catch (Exception ex)
        {
            _status.Text = "Import failed: " + ex.Message;
        }
    }

    private void RefreshBackups()
    {
        _backups.Items.Clear();
        foreach (var backup in BackupService.GetBackups(_profile, _root))
            _backups.Items.Add(backup);
        _backups.DisplayMember = "DisplayName";
        _status.Text = _backups.Items.Count == 0 ? "No backups found for this server." : _backups.Items.Count + " backup(s) stored on this USB.";
    }
}
