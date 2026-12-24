using System.Diagnostics;
using System.Drawing;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace MISG.Host;

public sealed class PlayitSetupForm : Form
{
    private static readonly HttpClient Client = CreateClient();
    private readonly Color _background = Color.FromArgb(14, 17, 24);
    private readonly Color _panel = Color.FromArgb(23, 28, 39);
    private readonly Color _accent = Color.FromArgb(105, 92, 255);
    private readonly Label _status = new();
    private readonly Button _setup = new();
    private string AgentPath => Path.Combine(PortablePaths.Root, "tools", "playit", "playit-gui.exe");

    public PlayitSetupForm()
    {
        Text = "Playit Setup";
        Size = new Size(650, 430);
        MinimumSize = new Size(610, 400);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = _background;
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10);
        BuildLayout();
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("MISG-Minecraft-USB/1.0");
        return client;
    }

    private void BuildLayout()
    {
        Controls.Add(new Label { Text = "Set up Playit for your server", Font = new Font("Segoe UI", 23, FontStyle.Bold), AutoSize = true, Location = new Point(28, 24) });
        Controls.Add(new Label { Text = "Download and launch the official Windows agent directly from MISG.", ForeColor = Color.FromArgb(175, 185, 205), AutoSize = true, Location = new Point(31, 70) });
        var card = new Panel { Location = new Point(28, 112), Size = new Size(578, 170), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, BackColor = _panel };
        Controls.Add(card);
        card.Controls.Add(new Label { Text = "Playit agent", Font = new Font("Segoe UI", 15, FontStyle.Bold), AutoSize = true, Location = new Point(20, 18) });
        card.Controls.Add(new Label { Text = "MISG downloads the latest signed 64-bit Playit GUI agent into your selected USB storage and checks its SHA-256 when the release provides one. Playit account sign-in and tunnel configuration are completed in the agent.", ForeColor = Color.FromArgb(185, 195, 212), Location = new Point(22, 58), Size = new Size(530, 82) });
        _setup.Text = "Download and launch";
        _setup.Location = new Point(28, 304);
        _setup.Size = new Size(210, 46);
        _setup.BackColor = _accent;
        _setup.ForeColor = Color.White;
        _setup.FlatStyle = FlatStyle.Flat;
        _setup.FlatAppearance.BorderSize = 0;
        _setup.Font = new Font("Segoe UI", 10, FontStyle.Bold);
        _setup.Click += async (_, _) => await DownloadAndLaunchAsync();
        Controls.Add(_setup);
        var close = new Button { Text = "Close", Location = new Point(476, 304), Size = new Size(130, 46), BackColor = Color.FromArgb(55, 62, 78), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, DialogResult = DialogResult.OK, Anchor = AnchorStyles.Right | AnchorStyles.Bottom };
        close.FlatAppearance.BorderSize = 0;
        Controls.Add(close);
        AcceptButton = close;
        _status.Text = File.Exists(AgentPath) ? "Playit agent is already downloaded to this USB." : "Ready · Windows 64-bit";
        _status.ForeColor = Color.FromArgb(155, 166, 188);
        _status.AutoSize = true;
        _status.Location = new Point(31, 370);
        _status.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
        Controls.Add(_status);
    }

    private async Task DownloadAndLaunchAsync()
    {
        _setup.Enabled = false;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(AgentPath)!);
            if (!File.Exists(AgentPath))
            {
                _status.Text = "Checking the latest official Playit release...";
                using var releaseResponse = await Client.GetAsync("https://api.github.com/repos/playit-cloud/playit-agent/releases/latest");
                releaseResponse.EnsureSuccessStatusCode();
                using var release = JsonDocument.Parse(await releaseResponse.Content.ReadAsStringAsync());
                var asset = release.RootElement.GetProperty("assets").EnumerateArray().FirstOrDefault(item => item.GetProperty("name").GetString() == "playit-gui-windows-x86_64-signed.exe");
                if (asset.ValueKind == JsonValueKind.Undefined)
                    throw new InvalidDataException("The latest Playit release does not contain the signed Windows 64-bit GUI agent.");
                var downloadUrl = asset.GetProperty("browser_download_url").GetString();
                if (!Uri.TryCreate(downloadUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || uri.Host != "github.com")
                    throw new InvalidDataException("GitHub returned an invalid Playit download URL.");
                var temporary = AgentPath + ".download";
                try
                {
                    _status.Text = "Downloading Playit to your USB...";
                    using var response = await Client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead);
                    response.EnsureSuccessStatusCode();
                    await using (var input = await response.Content.ReadAsStreamAsync())
                    await using (var output = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
                        await input.CopyToAsync(output);
                    var expectedDigest = asset.TryGetProperty("digest", out var digestElement) ? digestElement.GetString() : null;
                    if (!string.IsNullOrWhiteSpace(expectedDigest) && expectedDigest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
                    {
                        await using var file = File.OpenRead(temporary);
                        var actual = Convert.ToHexString(await SHA256.HashDataAsync(file));
                        if (!actual.Equals(expectedDigest[7..], StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("Playit download failed its SHA-256 verification.");
                    }
                    File.Move(temporary, AgentPath, true);
                }
                finally
                {
                    if (File.Exists(temporary))
                        File.Delete(temporary);
                }
            }
            _status.Text = "Launching Playit...";
            Process.Start(new ProcessStartInfo { FileName = AgentPath, WorkingDirectory = Path.GetDirectoryName(AgentPath)!, UseShellExecute = true });
            _status.Text = "Playit launched from your USB. Complete sign-in and tunnel setup in Playit.";
        }
        catch (Exception ex)
        {
            _status.Text = "Playit setup failed: " + ex.Message;
            MessageBox.Show(this, ex.Message, "Playit setup failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _setup.Enabled = true;
        }
    }
}
