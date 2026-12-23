using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

namespace MISG.Host;

public sealed class ServerMetrics
{
    private TimeSpan _lastCpu;
    private DateTime _lastSample = DateTime.UtcNow;
    private int? _playersOnline;
    private double? _tps;

    public void ObserveOutput(string line)
    {
        var playerMatch = Regex.Match(line, @"(?:There are\\s+)?(\\d+)(?:\\s*/\\s*\\d+)?(?:\\s+of a max of\\s+\\d+)?\\s+players? online", RegexOptions.IgnoreCase);
        if (playerMatch.Success && int.TryParse(playerMatch.Groups[1].Value, out var players))
            _playersOnline = players;
        var tpsMatch = Regex.Match(line, @"TPS[^0-9]*([0-9]+(?:\\.[0-9]+)?)", RegexOptions.IgnoreCase);
        if (tpsMatch.Success && double.TryParse(tpsMatch.Groups[1].Value, CultureInfo.InvariantCulture, out var tps))
            _tps = tps;
    }

    public string GetSummary(Process process, DateTime startedAt)
    {
        if (process.HasExited)
            return "Offline";
        var memoryMb = process.WorkingSet64 / 1024d / 1024d;
        var now = DateTime.UtcNow;
        var cpuNow = process.TotalProcessorTime;
        var elapsed = Math.Max(1, (now - _lastSample).TotalMilliseconds);
        var cpuDelta = Math.Max(0, (cpuNow - _lastCpu).TotalMilliseconds);
        var cpuPercent = Math.Clamp(cpuDelta / elapsed / Environment.ProcessorCount * 100d, 0, 100);
        _lastCpu = cpuNow;
        _lastSample = now;
        var uptime = DateTime.Now - startedAt;
        var players = _playersOnline.HasValue ? _playersOnline.Value.ToString(CultureInfo.InvariantCulture) : "—";
        var tps = _tps.HasValue ? _tps.Value.ToString("F1", CultureInfo.InvariantCulture) : "—";
        return "RAM " + memoryMb.ToString("F0") + " MB · CPU " + cpuPercent.ToString("F1") + "% · Players " + players + " · TPS " + tps + " · Uptime " + uptime.ToString(@"d\.hh\:mm\:ss");
    }
}
