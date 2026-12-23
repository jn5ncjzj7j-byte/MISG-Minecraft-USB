using System.Net;
using System.Net.Sockets;

namespace MISG.Host;

public static class PortAvailabilityChecker
{
    public static void EnsureAvailable(ServerProfile profile, string directory)
    {
        var port = ReadPort(directory, profile.Edition);
        if (profile.Edition.Equals("Bedrock", StringComparison.OrdinalIgnoreCase))
        {
            using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            try { socket.Bind(new IPEndPoint(IPAddress.Any, port)); }
            catch (SocketException) { throw new InvalidOperationException("UDP port " + port + " is already in use. Change server-port in server.properties or stop the other application."); }
            using var tcp = new TcpListener(IPAddress.Any, port);
            try { tcp.Start(); }
            catch (SocketException) { throw new InvalidOperationException("TCP port " + port + " is already in use. Change server-port in server.properties or stop the other application."); }
            finally { tcp.Stop(); }
        }
        else
        {
            var listener = new TcpListener(IPAddress.Any, port);
            try { listener.Start(); }
            catch (SocketException) { throw new InvalidOperationException("TCP port " + port + " is already in use. Change server-port in server.properties or stop the other application."); }
            finally { listener.Stop(); }
        }
        if (profile.BedrockCrossplayEnabled)
        {
            using var geyser = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            try { geyser.Bind(new IPEndPoint(IPAddress.Any, 19132)); }
            catch (SocketException) { throw new InvalidOperationException("UDP port 19132 for Geyser is already in use."); }
        }
    }

    private static int ReadPort(string directory, string edition)
    {
        var fallback = edition.Equals("Bedrock", StringComparison.OrdinalIgnoreCase) ? 19132 : 25565;
        var path = Path.Combine(directory, "server.properties");
        if (!File.Exists(path))
            return fallback;
        var line = File.ReadLines(path).FirstOrDefault(value => value.StartsWith("server-port=", StringComparison.OrdinalIgnoreCase));
        if (line is null || !int.TryParse(line[(line.IndexOf('=') + 1)..].Trim(), out var port) || port is < 1 or > 65535)
            return fallback;
        return port;
    }
}
