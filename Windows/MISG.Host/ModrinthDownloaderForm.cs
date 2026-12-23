using System.Net.Http;
using System.Text.Json;

namespace MISG.Host;

public sealed class ModrinthDownloaderForm : Form
{
    private static readonly HttpClient Client = CreateClient();
    private readonly ServerProfile _profile;
    private readonly string _serverDirectory;
    private readonly TextBox _search = new();
    private readonly Button _searchButton = new();
    private readonly ListBox _results = new();
    private readonly ComboBox _versions = new();
    private readonly Button _install = new();
    private readonly Button _updatesButton = new();
    private readonly Label _status = new();
    private readonly ProgressBar _progress = new();
    private readonly bool _plugins;
    private string Loader => _plugins ? "paper" : _profile.ServerSoftware.ToLowerInvariant();
    private readonly Dictionary<string, Bitmap> _icons = new();
    private readonly Color _surface = Color.FromArgb(24, 30, 42);
    private readonly Color _muted = Color.FromArgb(155, 166, 188);

    public ModrinthDownloaderForm(ServerProfile profile, string serverDirectory)
    {
        _profile = profile;
        _serverDirectory = serverDirectory;
        _plugins = profile.ServerSoftware.Equals("Paper", StringComparison.OrdinalIgnoreCase) || profile.ServerSoftware.Equals("Purpur", StringComparison.OrdinalIgnoreCase);
        Text = _plugins ? "Modrinth Plugin Downloader" : "Modrinth Mod Downloader";
        Size = new Size(1120, 760);
        MinimumSize = new Size(820, 620);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(14, 17, 24);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10);
        BuildLayout();
        Shown += async (_, _) => await SearchAsync();
        FormClosed += (_, _) => { foreach (var icon in _icons.Values) icon.Dispose(); _icons.Clear(); };
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(45) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("MISG-Minecraft-USB/1.0 (Modrinth integration)");
        return client;
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(24), RowCount = 4, ColumnCount = 1, BackColor = BackColor };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 82));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 88));
        Controls.Add(root);

        var header = new Panel { Dock = DockStyle.Fill, BackColor = BackColor };
        header.Controls.Add(new Label { Text = _plugins ? "Plugin Browser" : "Mod Browser", Font = new Font("Segoe UI", 23, FontStyle.Bold), ForeColor = Color.White, AutoSize = true, Location = new Point(0, 2) });
        header.Controls.Add(new Label { Text = $"Discover projects for Minecraft {_profile.MinecraftVersion} · {(_plugins ? "Paper-compatible" : Loader)} · Powered by Modrinth", Font = new Font("Segoe UI", 10), ForeColor = _muted, AutoSize = true, Location = new Point(2, 43) });
        _updatesButton.Text = "Check installed updates";
        _updatesButton.Location = new Point(820, 14);
        _updatesButton.Size = new Size(250, 38);
        _updatesButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _updatesButton.BackColor = Color.FromArgb(55, 62, 78);
        _updatesButton.ForeColor = Color.White;
        _updatesButton.FlatStyle = FlatStyle.Flat;
        _updatesButton.FlatAppearance.BorderSize = 0;
        _updatesButton.Click += async (_, _) => await CheckInstalledUpdatesAsync();
        header.Controls.Add(_updatesButton);
        root.Controls.Add(header, 0, 0);

        var searchRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(0, 5, 0, 5) };
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 132));
        _search.Dock = DockStyle.Fill;
        _search.Font = new Font("Segoe UI", 12);
        _search.PlaceholderText = "  Search mods, performance, maps, minimaps...";
        _search.BackColor = _surface;
        _search.ForeColor = Color.White;
        _search.BorderStyle = BorderStyle.FixedSingle;
        _search.KeyDown += async (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await SearchAsync(); } };
        searchRow.Controls.Add(_search, 0, 0);
        _searchButton.Text = "Search";
        _searchButton.Dock = DockStyle.Fill;
        _searchButton.Margin = new Padding(10, 0, 0, 0);
        _searchButton.BackColor = Color.FromArgb(105, 92, 255);
        _searchButton.ForeColor = Color.White;
        _searchButton.FlatStyle = FlatStyle.Flat;
        _searchButton.FlatAppearance.BorderSize = 0;
        _searchButton.Font = new Font("Segoe UI", 10, FontStyle.Bold);
        _searchButton.Click += async (_, _) => await SearchAsync();
        searchRow.Controls.Add(_searchButton, 1, 0);
        root.Controls.Add(searchRow, 0, 1);

        var resultsPanel = new Panel { Dock = DockStyle.Fill, BackColor = _surface, Padding = new Padding(12) };
        _results.Dock = DockStyle.Fill;
        _results.BackColor = _surface;
        _results.ForeColor = Color.White;
        _results.BorderStyle = BorderStyle.None;
        _results.Font = new Font("Segoe UI", 10);
        _results.DrawMode = DrawMode.OwnerDrawFixed;
        _results.ItemHeight = 94;
        _results.IntegralHeight = false;
        _results.DrawItem += DrawProjectItem;
        _results.SelectedIndexChanged += async (_, _) => await LoadVersionsAsync();
        resultsPanel.Controls.Add(_results);
        root.Controls.Add(resultsPanel, 0, 2);

        var bottom = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Padding = new Padding(0, 10, 0, 0) };
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
        bottom.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        bottom.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        _versions.Dock = DockStyle.Fill;
        _versions.DropDownStyle = ComboBoxStyle.DropDownList;
        _versions.BackColor = _surface;
        _versions.ForeColor = Color.White;
        bottom.Controls.Add(_versions, 0, 0);
        _install.Text = _plugins ? "Install plugin" : "Install mod";
        _install.Dock = DockStyle.Fill;
        _install.Margin = new Padding(10, 0, 0, 0);
        _install.BackColor = Color.FromArgb(105, 92, 255);
        _install.ForeColor = Color.White;
        _install.FlatStyle = FlatStyle.Flat;
        _install.FlatAppearance.BorderSize = 0;
        _install.Font = new Font("Segoe UI", 10, FontStyle.Bold);
        _install.Enabled = false;
        _install.Click += async (_, _) => await InstallSelectedAsync();
        bottom.Controls.Add(_install, 1, 0);
        _status.Text = $"Ready · Minecraft {_profile.MinecraftVersion} · {(_plugins ? "Paper plugins" : "Fabric mods")}";
        _status.ForeColor = _muted;
        _status.Dock = DockStyle.Fill;
        _status.TextAlign = ContentAlignment.MiddleLeft;
        bottom.Controls.Add(_status, 0, 1);
        _progress.Dock = DockStyle.Fill;
        _progress.Margin = new Padding(10, 6, 0, 6);
        bottom.Controls.Add(_progress, 1, 1);
        root.Controls.Add(bottom, 0, 3);
    }

    private void DrawProjectItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _results.Items.Count)
            return;
        var project = (ModrinthProject)_results.Items[e.Index]!;
        var selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        using var background = new SolidBrush(selected ? Color.FromArgb(55, 62, 88) : _surface);
        e.Graphics.FillRectangle(background, e.Bounds);
        var iconRect = new Rectangle(e.Bounds.X + 10, e.Bounds.Y + 15, 64, 64);
        using var placeholder = new SolidBrush(Color.FromArgb(48, 56, 75));
        e.Graphics.FillRectangle(placeholder, iconRect);
        if (_icons.TryGetValue(project.Id, out var icon))
            e.Graphics.DrawImage(icon, iconRect);
        else
        {
            using var initialBrush = new SolidBrush(Color.White);
            using var initialFont = new Font("Segoe UI", 22, FontStyle.Bold);
            var initial = string.IsNullOrWhiteSpace(project.Title) ? "?" : project.Title[..1].ToUpperInvariant();
            var size = e.Graphics.MeasureString(initial, initialFont);
            e.Graphics.DrawString(initial, initialFont, initialBrush, iconRect.X + (iconRect.Width - size.Width) / 2, iconRect.Y + (iconRect.Height - size.Height) / 2);
        }
        using var titleBrush = new SolidBrush(Color.White);
        using var descriptionBrush = new SolidBrush(_muted);
        using var metaBrush = new SolidBrush(Color.FromArgb(133, 145, 169));
        using var titleFont = new Font("Segoe UI", 11, FontStyle.Bold);
        using var bodyFont = new Font("Segoe UI", 9);
        e.Graphics.DrawString(project.Title, titleFont, titleBrush, e.Bounds.X + 88, e.Bounds.Y + 12);
        var description = project.Description.Length > 150 ? project.Description[..147] + "..." : project.Description;
        e.Graphics.DrawString(description, bodyFont, descriptionBrush, new RectangleF(e.Bounds.X + 88, e.Bounds.Y + 39, e.Bounds.Width - 105, 32));
        e.Graphics.DrawString($"{project.Downloads:N0} downloads", bodyFont, metaBrush, e.Bounds.X + 88, e.Bounds.Y + 72);
        e.DrawFocusRectangle();
    }

    private async Task SearchAsync()
    {
        _searchButton.Enabled = false;
        _status.Text = "Searching Modrinth...";
        _results.Items.Clear();
        _versions.Items.Clear();
        _install.Enabled = false;
        try
        {
            var projectType = _plugins ? "plugin" : "mod";
            var loader = Loader;
            var facets = JsonSerializer.Serialize(new[]
            {
                new[] { $"project_type:{projectType}" },
                new[] { $"versions:{_profile.MinecraftVersion}" },
                new[] { $"categories:{loader}" }
            });
            var url = "https://api.modrinth.com/v2/search?query=" +
                      Uri.EscapeDataString(_search.Text.Trim()) +
                      "&limit=50&facets=" + Uri.EscapeDataString(facets);
            using var response = await Client.GetAsync(url);
            response.EnsureSuccessStatusCode();
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            foreach (var hit in document.RootElement.GetProperty("hits").EnumerateArray())
            {
                var item = new ModrinthProject(
                    hit.GetProperty("project_id").GetString() ?? "",
                    hit.GetProperty("title").GetString() ?? "Unknown project",
                    hit.TryGetProperty("description", out var description) ? description.GetString() ?? "" : "",
                    hit.TryGetProperty("downloads", out var downloads) ? downloads.GetInt64() : 0,
                    hit.TryGetProperty("icon_url", out var iconUrl) ? iconUrl.GetString() ?? "" : "");
                _results.Items.Add(item);
            }
            _status.Text = _results.Items.Count == 0
                ? "No compatible results. Try another search or check the loader and game version."
                : $"Found {_results.Items.Count} compatible projects.";
            _ = LoadProjectIconsAsync(_results.Items.Cast<ModrinthProject>().ToList());
        }
        catch (Exception ex)
        {
            _status.Text = "Search failed: " + ex.Message;
        }
        finally
        {
            _searchButton.Enabled = true;
        }
    }

    private async Task LoadProjectIconsAsync(IReadOnlyList<ModrinthProject> projects)
    {
        using var limiter = new SemaphoreSlim(6);
        var downloads = projects.Select(async project =>
        {
            if (string.IsNullOrWhiteSpace(project.IconUrl) || _icons.ContainsKey(project.Id))
                return (project.Id, Bitmap: (Bitmap?)null);
            await limiter.WaitAsync();
            try
            {
                var bytes = await Client.GetByteArrayAsync(project.IconUrl);
                using var stream = new MemoryStream(bytes);
                using var source = Image.FromStream(stream);
                return (project.Id, Bitmap: new Bitmap(source, new Size(64, 64)));
            }
            catch
            {
                return (project.Id, Bitmap: (Bitmap?)null);
            }
            finally
            {
                limiter.Release();
            }
        }).ToArray();
        for (var index = 0; index < downloads.Length; index++)
        {
            var result = await downloads[index];
            if (IsDisposed)
            {
                result.Bitmap?.Dispose();
                continue;
            }
            if (result.Bitmap is not null)
            {
                _icons[result.Id] = result.Bitmap;
                _results.Invalidate();
            }
        }
    }

    private async Task LoadVersionsAsync()
    {
        _install.Enabled = false;
        _versions.Items.Clear();
        if (_results.SelectedItem is not ModrinthProject project)
            return;
        try
        {
            var loader = _plugins ? "paper" : "fabric";
            var url = "https://api.modrinth.com/v2/project/" + Uri.EscapeDataString(project.Id) +
                      "/version?game_versions=" + Uri.EscapeDataString(JsonSerializer.Serialize(new[] { _profile.MinecraftVersion })) +
                      "&loaders=" + Uri.EscapeDataString(JsonSerializer.Serialize(new[] { loader }));
            using var response = await Client.GetAsync(url);
            response.EnsureSuccessStatusCode();
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            foreach (var version in document.RootElement.EnumerateArray())
            {
                var files = version.GetProperty("files");
                var file = files.EnumerateArray().FirstOrDefault(f =>
                    f.TryGetProperty("primary", out var primary) && primary.GetBoolean());
                if (file.ValueKind == JsonValueKind.Undefined)
                    file = files.EnumerateArray().FirstOrDefault();
                if (file.ValueKind == JsonValueKind.Undefined)
                    continue;
                var item = new ModrinthFile(
                    version.GetProperty("name").GetString() ?? version.GetProperty("version_number").GetString() ?? "Latest",
                    file.GetProperty("filename").GetString() ?? "download.jar",
                    file.GetProperty("url").GetString() ?? "",
                    version.GetProperty("id").GetString() ?? "",
                    version.GetProperty("version_number").GetString() ?? "");
                if (Uri.TryCreate(item.Url, UriKind.Absolute, out var fileUri) &&
                    (fileUri.Scheme == Uri.UriSchemeHttps))
                    _versions.Items.Add(item);
            }
            if (_versions.Items.Count > 0)
            {
                _versions.SelectedIndex = 0;
                _install.Enabled = true;
                _status.Text = $"{project.Title}: {_versions.Items.Count} compatible file versions.";
            }
            else
            {
                _status.Text = "No downloadable files matched this Minecraft version and loader.";
            }
        }
        catch (Exception ex)
        {
            _status.Text = "Could not load project versions: " + ex.Message;
        }
    }

    private async Task InstallSelectedAsync()
    {
        if (_results.SelectedItem is not ModrinthProject project || _versions.SelectedItem is not ModrinthFile file)
            return;
        var folderName = _plugins ? "plugins" : "mods";
        var destinationDirectory = Path.Combine(_serverDirectory, folderName);
        Directory.CreateDirectory(destinationDirectory);
        var safeFileName = Path.GetFileName(file.FileName);
        if (string.IsNullOrWhiteSpace(safeFileName))
            safeFileName = project.Id + ".jar";
        var destination = Path.Combine(destinationDirectory, safeFileName);
        if (File.Exists(destination))
        {
            var answer = MessageBox.Show(this, $"'{safeFileName}' already exists. Replace it?", "File already exists", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes)
                return;
        }

        _install.Enabled = false;
        _progress.Value = 0;
        var temporary = destination + ".download";
        try
        {
            _status.Text = "Downloading " + project.Title + "...";
            using var response = await Client.GetAsync(file.Url, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();
            await using (var input = await response.Content.ReadAsStreamAsync())
            await using (var output = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                var buffer = new byte[81920];
                int read;
                long total = 0;
                while ((read = await input.ReadAsync(buffer)) > 0)
                {
                    await output.WriteAsync(buffer.AsMemory(0, read));
                    total += read;
                    if (response.Content.Headers.ContentLength is long length && length > 0)
                        _progress.Value = (int)Math.Clamp(total * 100 / length, 0, 100);
                }
                if (total < 4)
                    throw new InvalidDataException("The downloaded file is empty or incomplete.");
            }
            File.Move(temporary, destination, true);
            SaveInstalledAddon(new InstalledAddon(project.Id, project.Title, file.VersionId, file.VersionNumber, safeFileName, _plugins ? "paper" : "fabric"));
            _progress.Value = 100;
            _status.Text = $"Installed {safeFileName} into {folderName}. Restart the server to load it.";
            MessageBox.Show(this, $"{project.Title} was installed. Restart the server to load it.", "Installation complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            _status.Text = "Download failed: " + ex.Message;
            MessageBox.Show(this, ex.Message, "Modrinth download failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
            _install.Enabled = _versions.Items.Count > 0;
        }
    }

    private string InstalledMetadataPath => Path.Combine(_serverDirectory, ".misg-modrinth-installed.json");

    private List<InstalledAddon> LoadInstalledAddons()
    {
        try
        {
            if (File.Exists(InstalledMetadataPath))
                return JsonSerializer.Deserialize<List<InstalledAddon>>(File.ReadAllText(InstalledMetadataPath)) ?? new List<InstalledAddon>();
        }
        catch
        {
        }
        return new List<InstalledAddon>();
    }

    private void SaveInstalledAddon(InstalledAddon addon)
    {
        var installed = LoadInstalledAddons();
        installed.RemoveAll(item => item.FileName.Equals(addon.FileName, StringComparison.OrdinalIgnoreCase));
        installed.Add(addon);
        File.WriteAllText(InstalledMetadataPath, JsonSerializer.Serialize(installed, new JsonSerializerOptions { WriteIndented = true }));
    }

    private async Task CheckInstalledUpdatesAsync()
    {
        _updatesButton.Enabled = false;
        try
        {
            var installed = LoadInstalledAddons();
            if (installed.Count == 0)
            {
                MessageBox.Show(this, "No add-ons installed through MISG have update metadata yet. Newly installed Modrinth files will be tracked automatically.", "No tracked add-ons", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var updates = new List<(InstalledAddon Installed, string VersionId, string VersionNumber, string FileName, string Url)>();
            foreach (var addon in installed)
            {
                _status.Text = "Checking " + addon.Title + "...";
                var url = "https://api.modrinth.com/v2/project/" + Uri.EscapeDataString(addon.ProjectId) +
                          "/version?game_versions=" + Uri.EscapeDataString(JsonSerializer.Serialize(new[] { _profile.MinecraftVersion })) +
                          "&loaders=" + Uri.EscapeDataString(JsonSerializer.Serialize(new[] { addon.Loader }));
                using var response = await Client.GetAsync(url);
                response.EnsureSuccessStatusCode();
                using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                var latest = document.RootElement.EnumerateArray().FirstOrDefault();
                if (latest.ValueKind == JsonValueKind.Undefined)
                    continue;
                var latestId = latest.GetProperty("id").GetString() ?? "";
                if (latestId.Equals(addon.VersionId, StringComparison.OrdinalIgnoreCase))
                    continue;
                var files = latest.GetProperty("files");
                var file = files.EnumerateArray().FirstOrDefault(item => item.TryGetProperty("primary", out var primary) && primary.GetBoolean());
                if (file.ValueKind == JsonValueKind.Undefined)
                    file = files.EnumerateArray().FirstOrDefault();
                if (file.ValueKind == JsonValueKind.Undefined)
                    continue;
                var fileUrl = file.GetProperty("url").GetString() ?? "";
                if (!Uri.TryCreate(fileUrl, UriKind.Absolute, out var fileUri) || fileUri.Scheme != Uri.UriSchemeHttps)
                    continue;
                updates.Add((addon, latestId, latest.GetProperty("version_number").GetString() ?? "", file.GetProperty("filename").GetString() ?? addon.FileName, fileUrl));
            }

            if (updates.Count == 0)
            {
                _status.Text = "All tracked add-ons are up to date.";
                MessageBox.Show(this, "All tracked add-ons are up to date.", "No updates available", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var summary = string.Join(Environment.NewLine, updates.Select(item => item.Installed.Title + ": " + item.Installed.VersionNumber + " → " + item.VersionNumber));
            if (MessageBox.Show(this, summary + Environment.NewLine + Environment.NewLine + "Download and install these updates now?", "Updates available", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            var folder = Path.Combine(_serverDirectory, _plugins ? "plugins" : "mods");
            Directory.CreateDirectory(folder);
            foreach (var update in updates)
            {
                _status.Text = "Updating " + update.Installed.Title + "...";
                var newName = Path.GetFileName(update.FileName);
                if (string.IsNullOrWhiteSpace(newName))
                    newName = update.Installed.FileName;
                var destination = Path.Combine(folder, newName);
                var temporary = destination + ".download";
                using var response = await Client.GetAsync(update.Url, HttpCompletionOption.ResponseHeadersRead);
                response.EnsureSuccessStatusCode();
                await using (var input = await response.Content.ReadAsStreamAsync())
                await using (var output = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
                    await input.CopyToAsync(output);
                if (new FileInfo(temporary).Length < 4)
                    throw new InvalidDataException("An updated add-on download was incomplete: " + update.Installed.Title);
                File.Move(temporary, destination, true);
                var oldPath = Path.Combine(folder, update.Installed.FileName);
                if (!oldPath.Equals(destination, StringComparison.OrdinalIgnoreCase) && File.Exists(oldPath))
                    File.Delete(oldPath);
                var current = LoadInstalledAddons();
                current.RemoveAll(item => item.ProjectId == update.Installed.ProjectId);
                current.Add(new InstalledAddon(update.Installed.ProjectId, update.Installed.Title, update.VersionId, update.VersionNumber, newName, update.Installed.Loader));
                File.WriteAllText(InstalledMetadataPath, JsonSerializer.Serialize(current, new JsonSerializerOptions { WriteIndented = true }));
            }
            _status.Text = "Updated " + updates.Count + " add-on(s). Restart the server to load them.";
            MessageBox.Show(this, "Updates installed. Restart the server to load the new versions.", "Update complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            _status.Text = "Update check failed: " + ex.Message;
            MessageBox.Show(this, ex.Message, "Modrinth update check failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _updatesButton.Enabled = true;
        }
    }

    private sealed record ModrinthProject(string Id, string Title, string Description, long Downloads, string IconUrl)
    {
        public override string ToString() => Title;
    }

    private sealed record InstalledAddon(string ProjectId, string Title, string VersionId, string VersionNumber, string FileName, string Loader);

    private sealed record ModrinthFile(string Name, string FileName, string Url, string VersionId, string VersionNumber)
    {
        public override string ToString() => Name + " — " + FileName;
    }
}
