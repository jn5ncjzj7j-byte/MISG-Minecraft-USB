using System.Drawing;

namespace MISG.Host;

public sealed class PlayerManagementForm : Form
{
    private readonly TextBox _player = new();
    private readonly Action<string> _sendCommand;
    private readonly string _edition;

    public PlayerManagementForm(string edition, Action<string> sendCommand)
    {
        _edition = edition;
        _sendCommand = sendCommand;
        Text = "Player manager";
        Size = new Size(520, 330);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(14, 17, 24);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 9.5f);
        Controls.Add(new Label { Text = "Player name", Location = new Point(22, 24), AutoSize = true });
        _player.Location = new Point(22, 52);
        _player.Size = new Size(455, 32);
        _player.BackColor = Color.FromArgb(34, 41, 56);
        _player.ForeColor = Color.White;
        Controls.Add(_player);
        AddAction("Add to allow-list", 22, 108, () => Send(_edition == "Bedrock" ? "allowlist add " : "whitelist add "));
        AddAction("Remove from allow-list", 252, 108, () => Send(_edition == "Bedrock" ? "allowlist remove " : "whitelist remove "));
        AddAction("Make operator", 22, 158, () => Send("op "));
        AddAction("Remove operator", 252, 158, () => Send("deop "));
        AddAction("Ban player", 22, 208, () => Send("ban "));
        AddAction("Unban player", 252, 208, () => Send("pardon "));
        Controls.Add(new Label { Text = "Commands are sent directly to the running server console.", Location = new Point(22, 265), AutoSize = true, ForeColor = Color.Silver });
    }

    private void AddAction(string text, int x, int y, Action action)
    {
        var button = new Button { Text = text, Location = new Point(x, y), Size = new Size(215, 38), BackColor = Color.FromArgb(55, 62, 78), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
        button.FlatAppearance.BorderSize = 0;
        button.Click += (_, _) => action();
        Controls.Add(button);
    }

    private void Send(string prefix)
    {
        var name = _player.Text.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Any(char.IsWhiteSpace))
        {
            MessageBox.Show(this, "Enter one valid player name.", "Player name required", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        try
        {
            _sendCommand(prefix + name);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Command failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
