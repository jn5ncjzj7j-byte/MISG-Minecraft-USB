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
    private readonly Label _status = new();
    private readonly ProgressBar _progress = new();
    private readonly bool _plugins;

    public ModrinthDownloaderForm(ServerProfile profile, string serverDirectory)
    {
        _profile = profile;
        _serverDirectory = serverDirectory;
        _plugins = profile.ServerSoftware.Equals("Paper", StringComparison.OrdinalIgnoreCase);
        Text = _plugins ? "Modrinth Plugin Downloader" : "Modrinth Mod Downloader";
        Size = new Size(850, 650);
        MinimumSize = new Size(680, 520);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(14, 17, 24);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10);
        BuildLayout();
        Shown += async (_, _) => await SearchAsync();
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(45) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("MISG-Minecraft-USB/1.0 (Modrinth integration)");
        return client;
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(20),
            RowCount = 5,
            ColumnCount = 1,
            BackColor = BackColor
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        Controls.Add(root);

        root.Controls.Add(new Label
        {
            Text = _plugins ? "Discover Paper plugins on Modrinth" : "Discover Fabric mods on Modrinth",
            Font = new Font("Segoe UI", 18, FontStyle.Bold),
            AutoSize = true,
            ForeColor = Color.White
        }, 0, 0);

        var searchRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        _search.Dock = DockStyle.Fill;
        _search.PlaceholderText = "Search mods and plugins...";
        _search.BackColor = Color.FromArgb(34, 41, 56);
        _search.ForeColor = Color.White;
        _search.BorderStyle = BorderStyle.FixedSingle;
        _search.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                await SearchAsync();
            }
        };
        searchRow.Controls.Add(_search, 0, 0);
        _searchButton.Text = "Search";
        _searchButton.Dock = DockStyle.Fill;
        _searchButton.BackColor = Color.FromArgb(105, 92, 255);
        _searchButton.ForeColor = Color.White;
        _searchButton.FlatStyle = FlatStyle.Flat;
        _searchButton.FlatAppearance.BorderSize = 0;
        _searchButton.Click += async (_, _) => await SearchAsync();
        searchRow.Controls.Add(_searchButton, 1, 0);
        root.Controls.Add(searchRow, 0, 1);

        _results.Dock = DockStyle.Fill;
        _results.BackColor = Color.FromArgb(23, 28, 39);
        _results.ForeColor = Color.White;
        _results.BorderStyle = BorderStyle.None;
        _results.Font = new Font("Segoe UI", 10);
        _results.SelectedIndexChanged += async (_, _) => await LoadVersionsAsync();
        root.Controls.Add(_results, 0, 2);

        var versionRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        versionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        versionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        _versions.Dock = DockStyle.Fill;
        _versions.DropDownStyle = ComboBoxStyle.DropDownList;
        _versions.BackColor = Color.FromArgb(34, 41, 56);
        _versions.ForeColor = Color.White;
        versionRow.Controls.Add(_versions, 0, 0);
        _install.Text = _plugins ? "Install plugin" : "Install mod";
        _install.Dock = DockStyle.Fill;
        _install.BackColor = Color.FromArgb(105, 92, 255);
        _install.ForeColor = Color.White;
        _install.FlatStyle = FlatStyle.Flat;
        _install.FlatAppearance.BorderSize = 0;
        _install.Enabled = false;
        _install.Click += async (_, _) => await InstallSelectedAsync();
        versionRow.Controls.Add(_install, 1, 0);
        root.Controls.Add(versionRow, 0, 3);

        var footer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180));
        _status.Text = $"Minecraft {_profile.MinecraftVersion} · {(_plugins ? "Paper plugins" : "Fabric mods")} · Modrinth";
        _status.ForeColor = Color.FromArgb(165, 175, 195);
        _status.Dock = DockStyle.Fill;
        _status.TextAlign = ContentAlignment.MiddleLeft;
        footer.Controls.Add(_status, 0, 0);
        _progress.Dock = DockStyle.Fill;
        footer.Controls.Add(_progress, 1, 0);
        root.Controls.Add(footer, 0, 4);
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
            var loader = _plugins ? "paper" : "fabric";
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
                    hit.TryGetProperty("downloads", out var downloads) ? downloads.GetInt64() : 0);
                _results.Items.Add(item);
            }
            _status.Text = _results.Items.Count == 0
                ? "No compatible results. Try another search or check the loader and game version."
                : $"Found {_results.Items.Count} compatible projects.";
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
                    file.GetProperty("url").GetString() ?? "");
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

    private sealed record ModrinthProject(string Id, string Title, string Description, long Downloads)
    {
        public override string ToString() => $"{Title}  ·  {Downloads:N0} downloads{Environment.NewLine}{Description}";
    }

    private sealed record ModrinthFile(string Name, string FileName, string Url)
    {
        public override string ToString() => Name + " — " + FileName;
    }
}
