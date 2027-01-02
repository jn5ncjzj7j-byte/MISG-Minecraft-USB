using System.Diagnostics;
using System.Drawing;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using MISG.Host;

namespace MISG.Setup;

internal sealed class SetupBootstrapForm : Form
{
    private const string Repository = "jn5ncjzj7j-byte/MISG-Minecraft-Server";
    private static readonly HttpClient Client = CreateHttpClient();
    private readonly TextBox _destination = new();
    private readonly CheckBox _shortcuts = new();
    private readonly RadioButton _desktopMode = new();
    private readonly RadioButton _webOnlyMode = new();
    private readonly Label _status = new();
    private readonly Label _progressText = new();
    private readonly ProgressBar _progress = new();
    private readonly Button _install = new();

    public SetupBootstrapForm()
    {
        MISG.Host.ResponsiveLayout.Enable(this);
        Text = "MISG Minecraft Server Manager Setup";
        ClientSize = new Size(620, 560);
        MinimumSize = new Size(560, 540);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(14, 17, 24);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10);

        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "logo.ico");
        if (File.Exists(iconPath))
            Icon = new Icon(iconPath);

        Controls.Add(new Label { Text = "MISG Minecraft Server Manager", Font = new Font("Segoe UI", 23, FontStyle.Bold), AutoSize = true, Location = new Point(28, 28) });
        Controls.Add(new Label { Text = "Install MISG and choose a folder on this PC, an external drive, or a USB drive for your server data.", ForeColor = Color.Silver, AutoSize = true, Location = new Point(30, 82) });
        Controls.Add(new Label { Text = "Choose destination folder", AutoSize = true, Location = new Point(30, 132) });
        Controls.Add(new Label { Text = "Storage space: at least 2 GB free for a small setup; 8 GB or more is recommended. Large worlds, mods and backups need extra space.", ForeColor = Color.FromArgb(255, 205, 120), AutoSize = false, Location = new Point(30, 325), Size = new Size(560, 30) });

        _destination.SetBounds(30, 160, 435, 36);
        _destination.ReadOnly = true;
        _destination.BackColor = Color.FromArgb(34, 41, 56);
        _destination.ForeColor = Color.White;
        _destination.BorderStyle = BorderStyle.FixedSingle;
        Controls.Add(_destination);

        var browse = MakeButton("Browse", 478, 159, 112, 38);
        browse.Click += (_, _) => BrowseDestination();
        Controls.Add(browse);

        _shortcuts.Text = "Create one MISG Desktop shortcut";
        _shortcuts.Checked = true;
        _shortcuts.AutoSize = true;
        _shortcuts.Location = new Point(30, 295);
        Controls.Add(_shortcuts);

        var modeLabel = new Label { Text = "Installation type", AutoSize = true, Location = new Point(30, 210) };
        Controls.Add(modeLabel);
        _desktopMode.Text = "Desktop App — full Windows manager";
        _desktopMode.AutoSize = true;
        _desktopMode.Checked = true;
        _desktopMode.Location = new Point(30, 235);
        Controls.Add(_desktopMode);
        _webOnlyMode.Text = "Web Only — background host and browser dashboard";
        _webOnlyMode.AutoSize = true;
        _webOnlyMode.Location = new Point(30, 265);
        _webOnlyMode.CheckedChanged += (_, _) =>
        {
            if (_webOnlyMode.Checked)
                _status.Text = "For shared servers, choose the same USB destination folder used by your MISG Desktop App.";
            else
                _status.Text = "The installer downloads and verifies the required files automatically.";
        };
        Controls.Add(_webOnlyMode);

        _status.Text = "The installer downloads and verifies the required files automatically.";
        _status.ForeColor = Color.Silver;
        _status.Location = new Point(30, 360);
        _status.Size = new Size(560, 48);
        Controls.Add(_status);

        _progressText.Text = "0%";
        _progressText.ForeColor = Color.Silver;
        _progressText.Location = new Point(30, 408);
        _progressText.Size = new Size(560, 22);
        _progressText.Visible = false;
        Controls.Add(_progressText);

        _progress.Minimum = 0;
        _progress.Maximum = 100;
        _progress.Value = 0;
        _progress.SetBounds(30, 432, 560, 12);
        _progress.Visible = false;
        Controls.Add(_progress);

        _install.Text = "Download and Install";
        _install.SetBounds(30, 475, 210, 44);
        _install.BackColor = Color.FromArgb(105, 92, 255);
        _install.ForeColor = Color.White;
        _install.FlatStyle = FlatStyle.Flat;
        _install.FlatAppearance.BorderSize = 0;
        _install.Click += async (_, _) => await InstallAsync();
        Controls.Add(_install);

        var close = MakeButton("Close", 478, 475, 112, 44);
        close.Click += (_, _) => Close();
        Controls.Add(close);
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

    private void BrowseDestination()
    {
        using var picker = new FolderBrowserDialog { Description = "Select a USB drive or any folder on this PC", UseDescriptionForTitle = true, ShowNewFolderButton = true };
        if (picker.ShowDialog(this) == DialogResult.OK)
            _destination.Text = picker.SelectedPath;
    }

    private async Task InstallAsync()
    {
        if (string.IsNullOrWhiteSpace(_destination.Text))
        {
            MessageBox.Show(this, "Please choose a destination folder first.", "MISG Setup", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        _install.Enabled = false;
        var packageName = _webOnlyMode.Checked ? "MISG-WebOnly-Windows-x64.zip" : "MISG-Minecraft-USB-Windows-x64.zip";
        SetProgress(0, "Preparing installation...");
        var work = Path.Combine(Path.GetTempPath(), "MISG-Setup-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(work);
            var archive = Path.Combine(work, packageName);
            var checksumFile = Path.Combine(work, "SHA256SUMS.txt");
            var extract = Path.Combine(work, "package");

            SetProgress(3, "Connecting to the official MISG release...");
            using var response = await Client.GetAsync($"https://api.github.com/repos/{Repository}/releases?per_page=20");
            await EnsureSuccessAsync(response, "GitHub release lookup");
            using var releases = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            if (releases.RootElement.ValueKind != JsonValueKind.Array)
                throw new InvalidDataException("GitHub did not return a valid release list.");
            var release = releases.RootElement.EnumerateArray().FirstOrDefault(item =>
                !item.GetProperty("draft").GetBoolean() &&
                item.GetProperty("assets").EnumerateArray().Any(asset => asset.GetProperty("name").GetString() == packageName) &&
                item.GetProperty("assets").EnumerateArray().Any(asset => asset.GetProperty("name").GetString() == "SHA256SUMS.txt"));
            if (release.ValueKind == JsonValueKind.Undefined)
                throw new InvalidDataException("No published MISG release package was found. Publish a versioned release first.");
            var assets = release.GetProperty("assets").EnumerateArray().ToList();
            var package = assets.FirstOrDefault(item => item.GetProperty("name").GetString() == packageName);
            var checksums = assets.FirstOrDefault(item => item.GetProperty("name").GetString() == "SHA256SUMS.txt");
            if (package.ValueKind == JsonValueKind.Undefined || checksums.ValueKind == JsonValueKind.Undefined)
                throw new InvalidDataException("No published MISG release package was found. Publish a versioned release first.");

            SetProgress(5, "Downloading MISG package...");
            await DownloadAsync(GetAssetUrl(package), archive, (received, total) =>
            {
                var value = total > 0 ? 5 + (int)(received * 55L / total) : 5;
                SetProgress(Math.Clamp(value, 5, 60), "Downloading MISG package...", $"{FormatBytes(received)} / {FormatBytes(total)}");
            });
            SetProgress(62, "Downloading package checksum...");
            await DownloadAsync(GetAssetUrl(checksums), checksumFile, (received, total) =>
            {
                var value = total > 0 ? 62 + (int)(received * 5L / total) : 62;
                SetProgress(Math.Clamp(value, 62, 67), "Downloading package checksum...", $"{FormatBytes(received)} / {FormatBytes(total)}");
            });

            var line = (await File.ReadAllLinesAsync(checksumFile)).FirstOrDefault(value => value.EndsWith("  " + packageName, StringComparison.Ordinal));
            var expected = line?.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            if (string.IsNullOrWhiteSpace(expected) || expected.Length != 64)
                throw new InvalidDataException("The release checksum is missing or invalid.");

            await using (var input = File.OpenRead(archive))
            {
                var actual = Convert.ToHexString(await SHA256.HashDataAsync(input)).ToLowerInvariant();
                if (!CryptographicOperations.FixedTimeEquals(Convert.FromHexString(actual), Convert.FromHexString(expected)))
                    throw new InvalidDataException("The downloaded package failed SHA-256 verification. Nothing was installed.");
            }

            SetProgress(70, "Verifying package integrity...");
            SetProgress(74, "Extracting installation files...");
            Directory.CreateDirectory(extract);
            ZipFile.ExtractToDirectory(archive, extract);
            var webOnly = _webOnlyMode.Checked;
            var executableName = webOnly ? "MISG.WebHost.exe" : "MISG.Host.exe";
            if (!File.Exists(Path.Combine(extract, executableName)))
                throw new InvalidDataException("The selected package is missing " + executableName + ".");

            SetProgress(86, "Copying MISG into the selected folder...");
            PortableSetupService.CopyUsbToUsb(extract, _destination.Text, _shortcuts.Checked, webOnly);
            var installDirectory = File.Exists(Path.Combine(_destination.Text, "MISG-PORTABLE.ID")) ||
                File.Exists(Path.Combine(_destination.Text, "MISG.Host.exe")) ||
                File.Exists(Path.Combine(_destination.Text, "MISG.WebHost.exe"))
                ? _destination.Text
                : Path.Combine(_destination.Text, "MISG");
            var installedExe = Path.Combine(installDirectory, executableName);
            if (!File.Exists(installedExe))
                throw new FileNotFoundException("MISG was not found after installation.");

            SetProgress(97, "Checking installed files and shortcuts...");
            SetProgress(100, "Installation completed successfully. Starting MISG...");
            Process.Start(new ProcessStartInfo
            {
                FileName = installedExe,
                WorkingDirectory = Path.GetDirectoryName(installedExe)!,
                Arguments = _webOnlyMode.Checked ? "--web-only" : "",
                UseShellExecute = true
            });
            Close();
        }
        catch (Exception ex)
        {
            SetProgress(_progress.Value, "Installation failed.");
            MessageBox.Show(this, ex.Message, "MISG Setup", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            try
            {
                if (Directory.Exists(work))
                    Directory.Delete(work, true);
            }
            catch
            {
            }
            if (!IsDisposed)
                _install.Enabled = true;
        }
    }

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("MISG-Setup/1.0");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        client.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");
        return client;
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, string operation)
    {
        if (response.IsSuccessStatusCode)
            return;

        var details = await response.Content.ReadAsStringAsync();
        if (details.Length > 1200)
            details = details[..1200];

        throw new HttpRequestException(
            $"{operation} failed with HTTP {(int)response.StatusCode} ({response.ReasonPhrase}). {details}");
    }

    private static string GetAssetUrl(JsonElement asset)
    {
        var value = asset.GetProperty("browser_download_url").GetString();
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || uri.Host != "github.com")
            throw new InvalidDataException("GitHub returned an invalid release download URL.");
        return uri.ToString();
    }

    private static async Task DownloadAsync(string url, string destination, Action<long, long> reportProgress)
    {
        using var response = await Client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
        await EnsureSuccessAsync(response, "Release asset download");
        var total = response.Content.Headers.ContentLength ?? 0;
        await using var source = await response.Content.ReadAsStreamAsync();
        await using var target = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        var buffer = new byte[81920];
        long received = 0;
        int read;
        while ((read = await source.ReadAsync(buffer)) > 0)
        {
            await target.WriteAsync(buffer.AsMemory(0, read));
            received += read;
            reportProgress(received, total);
        }
        reportProgress(received, total);
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes <= 0)
            return "size unknown";
        var megabytes = bytes / 1024d / 1024d;
        return megabytes >= 1024
            ? $"{megabytes / 1024d:F1} GB"
            : $"{megabytes:F1} MB";
    }

    private void SetProgress(int value, string message, string? transferDetails = null)
    {
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => SetProgress(value, message, transferDetails)));
            return;
        }

        _progress.Visible = true;
        _progressText.Visible = true;
        _progress.Value = Math.Clamp(value, _progress.Minimum, _progress.Maximum);
        _progressText.Text = string.IsNullOrWhiteSpace(transferDetails)
            ? _progress.Value + "%"
            : transferDetails + " · " + _progress.Value + "%";
        _status.Text = message;
    }

    private void SetStatus(string message)
    {
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => SetStatus(message)));
            return;
        }
        _status.Text = message;
    }
}
