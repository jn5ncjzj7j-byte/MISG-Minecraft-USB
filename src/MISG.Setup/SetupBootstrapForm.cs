using System.Drawing;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using MISG.Host;

namespace MISG.Setup;

internal sealed class SetupBootstrapForm : Form
{
    private const string Repository = "jn5ncjzj7j-byte/MISG-Minecraft-USB";
    private const string PackageName = "MISG-Minecraft-USB-Windows-x64.zip";
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromMinutes(10) };
    private readonly TextBox _destination = new();
    private readonly CheckBox _shortcuts = new();
    private readonly Label _status = new();
    private readonly Button _install = new();

    public SetupBootstrapForm()
    {
        Text = "MISG USB Setup";
        ClientSize = new Size(620, 390);
        MinimumSize = new Size(560, 350);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(14, 17, 24);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10);

        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "logo.ico");
        if (File.Exists(iconPath))
            Icon = new Icon(iconPath);

        Controls.Add(new Label { Text = "MISG USB Setup", Font = new Font("Segoe UI", 23, FontStyle.Bold), AutoSize = true, Location = new Point(28, 28) });
        Controls.Add(new Label { Text = "Download and install MISG directly to your USB drive.", ForeColor = Color.Silver, AutoSize = true, Location = new Point(30, 82) });
        Controls.Add(new Label { Text = "Choose USB destination", AutoSize = true, Location = new Point(30, 132) });
        Controls.Add(new Label { Text = "USB space: at least 2 GB free (small setup); 8 GB free or more is recommended. Large worlds, mods and backups need extra space.", ForeColor = Color.FromArgb(255, 205, 120), AutoSize = false, Location = new Point(30, 105), Size = new Size(560, 40) });

        _destination.SetBounds(30, 160, 435, 36);
        _destination.ReadOnly = true;
        _destination.BackColor = Color.FromArgb(34, 41, 56);
        _destination.ForeColor = Color.White;
        _destination.BorderStyle = BorderStyle.FixedSingle;
        Controls.Add(_destination);

        var browse = MakeButton("Browse", 478, 159, 112, 38);
        browse.Click += (_, _) => BrowseDestination();
        Controls.Add(browse);

        _shortcuts.Text = "Create Desktop, Start Menu and USB shortcuts";
        _shortcuts.Checked = true;
        _shortcuts.AutoSize = true;
        _shortcuts.Location = new Point(30, 218);
        Controls.Add(_shortcuts);

        _status.Text = "The installer downloads and verifies the required files automatically.";
        _status.ForeColor = Color.Silver;
        _status.Location = new Point(30, 258);
        _status.Size = new Size(560, 48);
        Controls.Add(_status);

        _install.Text = "Download and Install";
        _install.SetBounds(30, 322, 210, 44);
        _install.BackColor = Color.FromArgb(105, 92, 255);
        _install.ForeColor = Color.White;
        _install.FlatStyle = FlatStyle.Flat;
        _install.FlatAppearance.BorderSize = 0;
        _install.Click += async (_, _) => await InstallAsync();
        Controls.Add(_install);

        var close = MakeButton("Close", 478, 322, 112, 44);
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
        using var picker = new FolderBrowserDialog { Description = "Select the USB drive or destination folder", UseDescriptionForTitle = true, ShowNewFolderButton = true };
        if (picker.ShowDialog(this) == DialogResult.OK)
            _destination.Text = picker.SelectedPath;
    }

    private async Task InstallAsync()
    {
        if (string.IsNullOrWhiteSpace(_destination.Text))
        {
            MessageBox.Show(this, "Please choose your USB destination first.", "MISG USB Setup", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        _install.Enabled = false;
        var work = Path.Combine(Path.GetTempPath(), "MISG-Setup-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(work);
            var archive = Path.Combine(work, PackageName);
            var checksumFile = Path.Combine(work, "SHA256SUMS.txt");
            var extract = Path.Combine(work, "package");

            SetStatus("Connecting to the official MISG release...");
            using var response = await Client.GetAsync($"https://api.github.com/repos/{Repository}/releases/latest");
            response.EnsureSuccessStatusCode();
            using var release = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var assets = release.RootElement.GetProperty("assets").EnumerateArray().ToList();
            var package = assets.FirstOrDefault(item => item.GetProperty("name").GetString() == PackageName);
            var checksums = assets.FirstOrDefault(item => item.GetProperty("name").GetString() == "SHA256SUMS.txt");
            if (package.ValueKind == JsonValueKind.Undefined || checksums.ValueKind == JsonValueKind.Undefined)
                throw new InvalidDataException("No published MISG release package was found. Publish a versioned release first.");

            SetStatus("Downloading MISG files...");
            await DownloadAsync(GetAssetUrl(package), archive);
            await DownloadAsync(GetAssetUrl(checksums), checksumFile);

            var line = (await File.ReadAllLinesAsync(checksumFile)).FirstOrDefault(value => value.EndsWith("  " + PackageName, StringComparison.Ordinal));
            var expected = line?.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            if (string.IsNullOrWhiteSpace(expected) || expected.Length != 64)
                throw new InvalidDataException("The release checksum is missing or invalid.");

            await using (var input = File.OpenRead(archive))
            {
                var actual = Convert.ToHexString(await SHA256.HashDataAsync(input)).ToLowerInvariant();
                if (!CryptographicOperations.FixedTimeEquals(Convert.FromHexString(actual), Convert.FromHexString(expected)))
                    throw new InvalidDataException("The downloaded package failed SHA-256 verification. Nothing was installed.");
            }

            SetStatus("Extracting and checking installer files...");
            Directory.CreateDirectory(extract);
            ZipFile.ExtractToDirectory(archive, extract);
            if (!File.Exists(Path.Combine(extract, "MISG.Host.exe")))
                throw new InvalidDataException("The package is missing MISG.Host.exe.");

            SetStatus("Installing MISG and its files to the selected USB...");
            PortableSetupService.CopyUsbToUsb(extract, _destination.Text, _shortcuts.Checked);
            var installedExe = Path.Combine(_destination.Text, "MISG", "MISG.Host.exe");
            if (!File.Exists(installedExe))
                throw new FileNotFoundException("MISG was not found after installation.");

            SetStatus("Installation completed successfully.");
            if (MessageBox.Show(this, "MISG has been installed to your USB. Open MISG now?", "Installation complete", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(installedExe) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            SetStatus("Installation failed.");
            MessageBox.Show(this, ex.Message, "MISG USB Setup", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
            _install.Enabled = true;
        }
    }

    private static string GetAssetUrl(JsonElement asset)
    {
        var value = asset.GetProperty("browser_download_url").GetString();
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || uri.Host != "github.com")
            throw new InvalidDataException("GitHub returned an invalid release download URL.");
        return uri.ToString();
    }

    private static async Task DownloadAsync(string url, string destination)
    {
        using var response = await Client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        await using var source = await response.Content.ReadAsStreamAsync();
        await using var target = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await source.CopyToAsync(target);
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
