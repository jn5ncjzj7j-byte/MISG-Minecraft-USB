using System.Diagnostics;
using System.Drawing;

namespace MISG.Host;

public sealed class PlayitSetupForm : Form
{
    private readonly Color _background = Color.FromArgb(14, 17, 24);
    private readonly Color _panel = Color.FromArgb(23, 28, 39);
    private readonly Color _accent = Color.FromArgb(105, 92, 255);

    public PlayitSetupForm()
    {
        Text = "Playit Setup";
        Size = new Size(650, 470);
        MinimumSize = new Size(610, 440);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = _background;
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10);
        BuildLayout();
    }

    private void BuildLayout()
    {
        var heading = new Label
        {
            Text = "Set up Playit for your server",
            Font = new Font("Segoe UI", 23, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(28, 24)
        };
        Controls.Add(heading);

        var description = new Label
        {
            Text = "Configure optional remote access whenever you need it. Your Minecraft server does not need to be reinstalled.",
            ForeColor = Color.FromArgb(175, 185, 205),
            AutoSize = true,
            Location = new Point(31, 70)
        };
        Controls.Add(description);

        var card = new Panel
        {
            Location = new Point(28, 112),
            Size = new Size(578, 190),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            BackColor = _panel
        };
        Controls.Add(card);

        card.Controls.Add(new Label
        {
            Text = "Let friends join from outside your home network",
            Font = new Font("Segoe UI", 15, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(20, 18)
        });
        card.Controls.Add(new Label
        {
            Text = "Playit can provide a public address for your Minecraft server without setting up router port forwarding. You install its agent on the same Windows PC that runs the server. Your friends do not need to install the agent.",
            ForeColor = Color.FromArgb(185, 195, 212),
            Location = new Point(22, 58),
            Size = new Size(530, 76)
        });

        var learn = MakeButton("What is Playit?", 22, 143, 160, 36, Color.FromArgb(55, 62, 78));
        learn.Click += (_, _) => ShowWhatIsPlayit();
        card.Controls.Add(learn);

        var guide = MakeButton("How do I set it up?", 192, 143, 190, 36, Color.FromArgb(55, 62, 78));
        guide.Click += (_, _) => ShowSetupGuide();
        card.Controls.Add(guide);

        var setup = MakeButton("Set up Playit", 28, 326, 190, 46, _accent);
        setup.Font = new Font("Segoe UI", 10, FontStyle.Bold);
        setup.Click += (_, _) => OpenUrl("https://playit.gg/download");
        Controls.Add(setup);

        var later = MakeButton("Not now", 476, 326, 130, 46, Color.FromArgb(55, 62, 78));
        later.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
        later.DialogResult = DialogResult.OK;
        Controls.Add(later);
        AcceptButton = later;

        Controls.Add(new Label
        {
            Text = "Playit runs separately from MISG. Start your Minecraft server from the dashboard when you are ready.",
            ForeColor = Color.FromArgb(145, 155, 175),
            AutoSize = true,
            Location = new Point(31, 390),
            Anchor = AnchorStyles.Left | AnchorStyles.Bottom
        });
    }

    private Button MakeButton(string text, int x, int y, int width, int height, Color color)
    {
        return new Button
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(width, height),
            BackColor = color,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            FlatAppearance = { BorderSize = 0 },
            Cursor = Cursors.Hand
        };
    }

    private void ShowWhatIsPlayit()
    {
        MessageBox.Show(
            this,
            "Playit is an optional tunneling service for game servers. It gives your server a public address that friends can use to connect, without you configuring port forwarding on your router. The Playit agent runs on the PC hosting the Minecraft server. Your server still needs to be running for players to join.",
            "What is Playit?",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }

    private void ShowSetupGuide()
    {
        using var guide = new Form
        {
            Text = "Set up Playit",
            Size = new Size(590, 390),
            MinimumSize = new Size(550, 360),
            StartPosition = FormStartPosition.CenterParent,
            BackColor = _background,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 10)
        };

        var steps = new Label
        {
            Text = "1. Open the official Playit download page and download the Windows agent.\n\n2. Install or run the agent on the same PC where MISG will run your Minecraft server.\n\n3. Follow Playit's sign-in or agent-claim steps.\n\n4. In Playit, create a Minecraft Java or Minecraft Bedrock tunnel that matches your server.\n\n5. Start your server in MISG, then check Playit for the public address and share that address with your friends.",
            Location = new Point(24, 22),
            Size = new Size(520, 225),
            ForeColor = Color.FromArgb(205, 215, 230)
        };
        guide.Controls.Add(steps);

        var docs = MakeButton("Open official Playit guides", 24, 275, 230, 42, _accent);
        docs.Click += (_, _) => OpenUrl("https://playit.gg/support/");
        guide.Controls.Add(docs);

        var download = MakeButton("Download Playit", 268, 275, 150, 42, Color.FromArgb(55, 62, 78));
        download.Click += (_, _) => OpenUrl("https://playit.gg/download");
        guide.Controls.Add(download);

        var close = MakeButton("Close", 430, 275, 110, 42, Color.FromArgb(55, 62, 78));
        close.DialogResult = DialogResult.OK;
        guide.Controls.Add(close);
        guide.AcceptButton = close;
        guide.ShowDialog(this);
    }

    private void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Could not open link", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
