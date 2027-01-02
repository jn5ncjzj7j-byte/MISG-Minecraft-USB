using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using System.Net.Sockets;
using Microsoft.Extensions.DependencyInjection;

using MISG.Host;

namespace MISG.WebHost;

internal sealed class WebDashboardServer : IAsyncDisposable
{
    private readonly WebHostService _host;
    private readonly WebApplication _app;
    private readonly ConcurrentDictionary<string, DateTime> _sessions = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, LoginAttempt> _loginAttempts = new(StringComparer.Ordinal);
    private readonly string _pin;
    private readonly int _requestedPort;
    private readonly string _lastPinHashPath;
    private const string SessionCookie = "MISG.Web.Session";
    public int Port { get; private set; }

    public WebDashboardServer(WebHostService host)
    {
        _host = host;
        var config = Path.Combine(PortablePaths.Root, "data", "config");
        Directory.CreateDirectory(config);
        _lastPinHashPath = Path.Combine(config, "web-dashboard.last-pin.sha256");
        var previousPinHash = File.Exists(_lastPinHashPath) ? File.ReadAllText(_lastPinHashPath).Trim() : "";
        _pin = CreateSessionPin(previousPinHash);
        _requestedPort = 80;
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.ConfigureKestrel(options => options.ListenAnyIP(_requestedPort));
        _app = builder.Build();
        MapRoutes();
    }

    public string GetPin() => _pin;

    public async Task StartAsync()
    {
        await _app.StartAsync();
        Port = _requestedPort;
        var config = Path.Combine(PortablePaths.Root, "data", "config");
        File.WriteAllText(_lastPinHashPath, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(_pin))));
    }

    private static string CreateSessionPin(string previousHash)
    {
        for (var attempt = 0; attempt < 32; attempt++)
        {
            var pin = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(pin)));
            if (!string.Equals(hash, previousHash, StringComparison.OrdinalIgnoreCase))
                return pin;
        }
        throw new InvalidOperationException("A new Web Dashboard PIN could not be generated.");
    }

    private void MapRoutes()
    {
        _app.Use(async (context, next) =>
        {
            var remote = context.Connection.RemoteIpAddress;
            if (remote is null || (!IPAddress.IsLoopback(remote) && !IsPrivateNetworkAddress(remote)))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }
            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers.XContentTypeOptions = "nosniff";
            await next();
        });
        _app.MapGet("/", () => Results.Content(Page, "text/html; charset=utf-8"));
        _app.MapFallback(() => Results.Content(Page, "text/html; charset=utf-8"));
        _app.MapGet("/api/session", async context =>
        {
            await context.Response.WriteAsJsonAsync(new { authenticated = IsAuthenticated(context) });
        });
        _app.MapPost("/api/login", async context =>
        {
            var key = context.Connection.RemoteIpAddress?.MapToIPv4().ToString() ?? "unknown";
            var now = DateTime.UtcNow;
            var attempt = _loginAttempts.GetOrAdd(key, _ => new LoginAttempt(0, DateTime.MinValue));
            if (attempt.BlockedUntil > now)
            {
                context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                await context.Response.WriteAsJsonAsync(new { error = "Too many attempts. Wait one minute and try again." });
                return;
            }
            LoginRequest? request;
            try
            {
                request = await JsonSerializer.DeserializeAsync<LoginRequest>(context.Request.Body, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            }
            catch (JsonException)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new { error = "Invalid login request." });
                return;
            }
            if (request is null || !FixedEquals(request.Pin ?? "", _pin))
            {
                var count = attempt.Count + 1;
                _loginAttempts[key] = count >= 5 ? new LoginAttempt(0, now.AddMinutes(1)) : new LoginAttempt(count, attempt.BlockedUntil);
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await context.Response.WriteAsJsonAsync(new { error = "Incorrect PIN" });
                return;
            }
            _loginAttempts.TryRemove(key, out _);
                var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            _sessions[token] = DateTime.MaxValue;
            context.Response.Cookies.Append(SessionCookie, token, new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Strict,
                Secure = context.Request.IsHttps,
                Path = "/"
            });
            await context.Response.WriteAsJsonAsync(new { success = true });
        });
        _app.MapGet("/api/servers", async context =>
        {
            if (!IsAuthenticated(context)) { context.Response.StatusCode = StatusCodes.Status401Unauthorized; return; }
            await context.Response.WriteAsJsonAsync(_host.GetWebServerState());
        });
        _app.MapGet("/api/software/versions", async context =>
        {
            if (!IsAuthenticated(context)) { context.Response.StatusCode = StatusCodes.Status401Unauthorized; return; }
            try
            {
                await context.Response.WriteAsJsonAsync(await _host.GetMinecraftVersionsAsync());
            }
            catch (Exception ex)
            {
                context.Response.StatusCode = StatusCodes.Status502BadGateway;
                await context.Response.WriteAsJsonAsync(new { error = ex.Message });
            }
        });
        _app.MapPost("/api/servers/create", async context =>
        {
            if (!IsAuthenticated(context)) { context.Response.StatusCode = StatusCodes.Status401Unauthorized; return; }
            try
            {
                var request = await JsonSerializer.DeserializeAsync<CreateServerRequest>(context.Request.Body, new JsonSerializerOptions(JsonSerializerDefaults.Web));
                if (request is null)
                    throw new InvalidDataException("Enter the server details.");
                var id = await _host.CreateJavaServerAsync(request.Name ?? "", request.Version ?? "", request.Software ?? "");
                await context.Response.WriteAsJsonAsync(new { success = true, id });
            }
            catch (Exception ex)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new { error = ex.Message });
            }
        });
        _app.MapGet("/api/modrinth/search", async context =>
        {
            if (!IsAuthenticated(context)) { context.Response.StatusCode = StatusCodes.Status401Unauthorized; return; }
            try
            {
                var serverId = context.Request.Query["serverId"].ToString();
                var query = context.Request.Query["query"].ToString();
                var type = context.Request.Query["type"].ToString();
                if (string.IsNullOrWhiteSpace(serverId) || query.Length > 160 || string.IsNullOrWhiteSpace(type))
                    throw new InvalidDataException("Choose a server and enter a search term.");
                var results = await _host.SearchModrinthAsync(serverId, query, type);
                await context.Response.WriteAsJsonAsync(results);
            }
            catch (Exception ex)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new { error = ex.Message });
            }
        });
        _app.MapPost("/api/modrinth/{id}/install", async context =>
        {
            if (!IsAuthenticated(context)) { context.Response.StatusCode = StatusCodes.Status401Unauthorized; return; }
            try
            {
                var request = await JsonSerializer.DeserializeAsync<ModrinthInstallRequest>(context.Request.Body, new JsonSerializerOptions(JsonSerializerDefaults.Web));
                if (request is null || string.IsNullOrWhiteSpace(request.ProjectId))
                    throw new InvalidDataException("Select a Modrinth project to install.");
                var file = await _host.InstallModrinthProjectAsync(context.Request.RouteValues["id"]?.ToString() ?? "", request.ProjectId, request.Type ?? "");
                await context.Response.WriteAsJsonAsync(new { success = true, file });
            }
            catch (Exception ex)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new { error = ex.Message });
            }
        });
        _app.MapGet("/assets/logo.png", () =>
        {
            var logoPath = Path.Combine(AppContext.BaseDirectory, "Assets", "logo.png");
            return File.Exists(logoPath) ? Results.File(logoPath, "image/png") : Results.NotFound();
        });
        _app.MapGet("/api/servers/{id}/console", async context =>
        {
            if (!IsAuthenticated(context)) { context.Response.StatusCode = StatusCodes.Status401Unauthorized; return; }
            try
            {
                var id = context.Request.RouteValues["id"]?.ToString() ?? "";
                await context.Response.WriteAsJsonAsync(new { lines = _host.GetConsoleLines(id) });
            }
            catch (Exception ex)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new { error = ex.Message });
            }
        });
        _app.MapPost("/api/servers/{id}/backup", async context =>
        {
            if (!IsAuthenticated(context)) { context.Response.StatusCode = StatusCodes.Status401Unauthorized; return; }
            try
            {
                var id = context.Request.RouteValues["id"]?.ToString() ?? "";
                var backup = await _host.CreateBackupAsync(id);
                await context.Response.WriteAsJsonAsync(new { success = true, backup });
            }
            catch (Exception ex)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new { error = ex.Message });
            }
        });
        _app.MapPost("/api/servers/{id}/start", async context =>
        {
            if (!IsAuthenticated(context)) { context.Response.StatusCode = StatusCodes.Status401Unauthorized; return; }
            try
            {
                await _host.StartWebServerAsync(context.Request.RouteValues["id"]?.ToString() ?? "");
                await context.Response.WriteAsJsonAsync(new { success = true });
            }
            catch (Exception ex)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new { error = ex.Message });
            }
        });
        _app.MapPost("/api/servers/{id}/stop", async context =>
        {
            if (!IsAuthenticated(context)) { context.Response.StatusCode = StatusCodes.Status401Unauthorized; return; }
            try
            {
                await _host.StopWebServerAsync(context.Request.RouteValues["id"]?.ToString() ?? "");
                await context.Response.WriteAsJsonAsync(new { success = true });
            }
            catch (Exception ex)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new { error = ex.Message });
            }
        });
        _app.MapGet("/api/network", async context =>
        {
            if (!IsAuthenticated(context)) { context.Response.StatusCode = StatusCodes.Status401Unauthorized; return; }
            var hostName = Dns.GetHostName();
            var addresses = Dns.GetHostAddresses(hostName)
                .Where(address => address.AddressFamily == AddressFamily.InterNetwork && IsPrivateIpv4(address))
                .Select(address => address.ToString())
                .Distinct()
                .ToArray();
            await context.Response.WriteAsJsonAsync(new { hostName, port = Port, addresses });
        });
        _app.MapGet("/api/update", async context =>
        {
            if (!IsAuthenticated(context)) { context.Response.StatusCode = StatusCodes.Status401Unauthorized; return; }
            try
            {
                using var client = new HttpClient();
                client.DefaultRequestHeaders.UserAgent.ParseAdd("MISG-WebHost/1.0");
                client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
                using var response = await client.GetAsync("https://api.github.com/repos/jn5ncjzj7j-byte/MISG-Minecraft-Server/releases?per_page=10");
                response.EnsureSuccessStatusCode();
                using var releases = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                var release = releases.RootElement.EnumerateArray().FirstOrDefault(item =>
                    !item.GetProperty("draft").GetBoolean() &&
                    item.GetProperty("assets").EnumerateArray().Any(asset => asset.GetProperty("name").GetString() == "MISG.Setup.exe"));
                if (release.ValueKind == JsonValueKind.Undefined)
                {
                    await context.Response.WriteAsJsonAsync(new { available = false, message = "No published Windows setup release was found." });
                    return;
                }
                var url = release.GetProperty("html_url").GetString() ?? "";
                if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Host != "github.com" || uri.Scheme != Uri.UriSchemeHttps)
                    throw new InvalidDataException("GitHub returned an invalid release URL.");
                await context.Response.WriteAsJsonAsync(new
                {
                    available = true,
                    version = release.GetProperty("tag_name").GetString(),
                    name = release.GetProperty("name").GetString(),
                    prerelease = release.GetProperty("prerelease").GetBoolean(),
                    url
                });
            }
            catch (Exception ex)
            {
                context.Response.StatusCode = StatusCodes.Status502BadGateway;
                await context.Response.WriteAsJsonAsync(new { error = "Could not check GitHub releases: " + ex.Message });
            }
        });
        _app.MapPost("/api/shutdown", async context =>
        {
            if (!IsAuthenticated(context)) { context.Response.StatusCode = StatusCodes.Status401Unauthorized; return; }
            await context.Response.WriteAsJsonAsync(new { success = true });
            _ = Task.Run(async () => { await Task.Delay(250); _host.ShutdownWebOnly(); });
        });
        _app.MapPost("/api/servers/{id}/command", async context =>
        {
            if (!IsAuthenticated(context)) { context.Response.StatusCode = StatusCodes.Status401Unauthorized; return; }
            CommandRequest? request;
            try
            {
                request = await JsonSerializer.DeserializeAsync<CommandRequest>(context.Request.Body, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            }
            catch (JsonException)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new { error = "Invalid command request." });
                return;
            }
            if (request is null || string.IsNullOrWhiteSpace(request.Command) || request.Command.Length > 512)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new { error = "Enter a valid server command." });
                return;
            }
            try
            {
                await _host.SendWebServerCommandAsync(context.Request.RouteValues["id"]?.ToString() ?? "", request.Command);
                await context.Response.WriteAsJsonAsync(new { success = true });
            }
            catch (Exception ex)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new { error = ex.Message });
            }
        });
    }

    private bool IsAuthenticated(HttpContext context)
    {
        if (!context.Request.Cookies.TryGetValue(SessionCookie, out var token) || !_sessions.TryGetValue(token, out var expiry))
            return false;
        return expiry == DateTime.MaxValue;
    }

    private static bool IsPrivateNetworkAddress(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();
        var bytes = address.GetAddressBytes();
        if (address.AddressFamily == AddressFamily.InterNetwork)
            return bytes[0] == 10 ||
                (bytes[0] == 172 && bytes[1] is >= 16 and <= 31) ||
                (bytes[0] == 192 && bytes[1] == 168) ||
                (bytes[0] == 169 && bytes[1] == 254);
        return address.AddressFamily == AddressFamily.InterNetworkV6 &&
            ((bytes[0] & 0xfe) == 0xfc || (bytes[0] == 0xfe && (bytes[1] & 0xc0) == 0x80));
    }

    private static bool IsPrivateIpv4(IPAddress address)
    {
        return address.AddressFamily == AddressFamily.InterNetwork &&
            IsPrivateNetworkAddress(address);
    }

    private static bool FixedEquals(string left, string right)
    {
        var a = Encoding.UTF8.GetBytes(left);
        var b = Encoding.UTF8.GetBytes(right);
        return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    private sealed record LoginRequest(string? Pin);
    private sealed record CommandRequest(string Command);
    private sealed record ModrinthInstallRequest(string ProjectId, string? Type);
    private sealed record CreateServerRequest(string? Name, string? Version, string? Software);
    private sealed record LoginAttempt(int Count, DateTime BlockedUntil);

    private const string Page = """
<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<meta name="theme-color" content="#10141d">
<title>MISG · Minecraft Server</title>
<style>
:root{color-scheme:dark;font-family:Inter,"Segoe UI",Arial,sans-serif;background:#0d1119;color:#eef2fb;font-synthesis:none}
*{box-sizing:border-box}[hidden]{display:none!important}body{margin:0;min-height:100vh;background:radial-gradient(ellipse at 80% -20%,#25254b 0,transparent 38%),#0d1119}
button,input{font:inherit}button{cursor:pointer;border:0;color:inherit}button:disabled{opacity:.45;cursor:not-allowed}
.app{display:grid;grid-template-columns:246px minmax(0,1fr);min-height:100vh}.sidebar{position:sticky;top:0;height:100vh;padding:25px 16px;background:#111722;border-right:1px solid #242d3d;display:flex;flex-direction:column}
.brand{display:flex;align-items:center;gap:12px;padding:3px 10px 30px}.brand-image{width:42px;height:42px;object-fit:contain;border-radius:9px}.login-brand .brand-image{width:52px;height:52px}.brand-mark{display:none;width:38px;height:38px;border-radius:12px;background:linear-gradient(135deg,#7768ff,#3c9ee9);display:grid;place-items:center;font-weight:900;font-size:19px}.brand strong{display:block;font-size:15px;letter-spacing:.4px}.brand small{color:#8995aa;font-size:11px}
.nav-label{padding:12px 12px 8px;color:#69768c;font-size:10px;font-weight:800;letter-spacing:1.5px}.nav{display:grid;gap:5px}.nav button{background:transparent;text-align:left;padding:12px;border-radius:10px;color:#9eabc0;display:flex;align-items:center;gap:12px;font-size:13px}.nav button:hover,.nav button.active{background:#222a3a;color:#fff}.nav button.active{box-shadow:inset 3px 0 #887bff}.nav-icon{width:20px;text-align:center;font-size:16px}.side-bottom{margin-top:auto;border:1px solid #2a3547;background:#171f2d;padding:13px;border-radius:12px}.side-bottom b{font-size:12px}.side-bottom p{font-size:11px;color:#91a0b6;line-height:1.5;margin:7px 0 0}
.main{min-width:0;padding:28px clamp(18px,4vw,54px) 50px;max-width:1500px;width:100%;margin:0 auto}.topbar{display:flex;justify-content:space-between;align-items:center;gap:16px;margin-bottom:34px}.eyebrow{color:#8b98ad;font-size:11px;text-transform:uppercase;letter-spacing:1.6px;font-weight:700}.topbar h1{font-size:25px;margin:6px 0 0;letter-spacing:-.5px}.top-actions{display:flex;align-items:center;gap:10px}.host-pill{display:flex;align-items:center;gap:8px;border:1px solid #293748;background:#151e2b;padding:9px 12px;border-radius:30px;color:#b5c3d7;font-size:11px}.dot{width:7px;height:7px;border-radius:50%;background:#56d69b;box-shadow:0 0 12px #56d69b}
.btn{padding:10px 14px;border-radius:9px;background:#252f40;color:#eaf0fc;font-size:12px;font-weight:650}.btn:hover{filter:brightness(1.15)}.btn-primary{background:#7163ef}.btn-success{background:#187b58}.btn-danger{background:#8d3948}.btn-quiet{background:#1a2230;border:1px solid #2a3547}.btn-small{padding:8px 11px;font-size:11px}
.page{display:none}.page.active{display:block}.page-head{display:flex;justify-content:space-between;align-items:end;gap:15px;margin-bottom:20px}.page-head h2{font-size:20px;margin:5px 0}.sub{font-size:12px;color:#8d9ab0;line-height:1.6}
.stats{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:14px;margin-bottom:20px}.stat,.panel,.server-card,.usage-card{background:linear-gradient(145deg,#192231,#151c28);border:1px solid #283447;border-radius:15px}.stat{padding:17px 18px}.stat-label{color:#8d9bb0;font-size:11px}.stat-value{font-size:27px;font-weight:750;margin-top:9px;letter-spacing:-1px}.stat-note{font-size:10px;color:#78869b;margin-top:4px}.usage-grid{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:12px}.usage-card{padding:15px;min-width:0;background:linear-gradient(145deg,#1b2637,#141c29)}.usage-head{display:flex;justify-content:space-between;align-items:center;gap:8px;margin-bottom:15px}.usage-name{font-size:12px;font-weight:750;overflow-wrap:anywhere}.usage-edition{font-size:10px;color:#8795aa;margin-top:4px}.usage-state{font-size:9px;font-weight:800;letter-spacing:.5px;padding:5px 8px;border-radius:20px;background:#303644;color:#aab5c7}.usage-state.on{background:#123c32;color:#6ce2b0}.usage-metric{display:grid;grid-template-columns:1fr auto;gap:7px;align-items:center;margin-top:11px}.usage-metric span{font-size:10px;color:#9aa8bc}.usage-value{font-size:11px;font-weight:750;color:#eef2fb}.usage-track{grid-column:1/-1;height:6px;border-radius:20px;background:#0d1420;overflow:hidden}.usage-fill{height:100%;width:0;border-radius:20px;background:linear-gradient(90deg,#6b7cff,#54c7e8);transition:width .35s ease}.usage-fill.cpu{background:linear-gradient(90deg,#8a78ff,#5dc8ee)}.usage-fill.gpu{background:linear-gradient(90deg,#d18aff,#7d8cff)}.usage-empty{padding:22px;border:1px dashed #354258;border-radius:12px;color:#8997ad;font-size:12px;text-align:center}.sidebar-usage{margin:19px 2px 0;padding:12px;border:1px solid #2a3547;border-radius:12px;background:linear-gradient(145deg,#1b2637,#141c29)}.sidebar-usage-head{display:flex;justify-content:space-between;align-items:center;margin-bottom:10px}.sidebar-usage-head b{font-size:10px;letter-spacing:1px}.sidebar-usage-head span{font-size:9px;color:#8190a7}.sidebar-usage-list{display:grid;gap:9px}.sidebar-usage-item{min-width:0}.sidebar-usage-item div{display:flex;justify-content:space-between;gap:6px;font-size:9px;color:#aebbd0}.sidebar-usage-item strong{font-size:9px;color:#eef2fb}.sidebar-usage-track{height:4px;background:#0c1420;border-radius:10px;overflow:hidden;margin-top:5px}.sidebar-usage-track i{display:block;height:100%;background:linear-gradient(90deg,#8174ff,#5ac8e8);border-radius:10px}.sidebar-usage-empty{font-size:10px;color:#7f8da3;line-height:1.5}
.panel{padding:19px;margin-bottom:16px}.panel-head{display:flex;justify-content:space-between;align-items:center;gap:12px;margin-bottom:14px}.panel-head h3{font-size:14px;margin:0}.server-grid{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:14px}.server-card{padding:18px;min-width:0}.server-choice-row{display:flex;align-items:center;justify-content:space-between;gap:12px;padding:14px;border:1px solid #2b3850;background:#111a27;border-radius:12px}.server-choice-name{font-size:14px;font-weight:750}.server-choice-meta{font-size:11px;color:#91a0b6;margin-top:5px}.server-picker{display:grid;gap:7px;margin-top:10px;padding:10px;border:1px solid #2b3850;border-radius:12px;background:#101722}.server-picker-item{display:flex;justify-content:space-between;align-items:center;gap:12px;text-align:left;padding:12px;border-radius:9px;background:#1a2433;border:1px solid transparent}.server-picker-item:hover,.server-picker-item.selected{border-color:#8175f5;background:#24243e}.server-picker[hidden]{display:none}.server-picker-item strong{display:block;font-size:12px}.server-picker-item small{display:block;color:#91a0b6;font-size:10px;margin-top:4px}.server-picker-status{font-size:10px;font-weight:800;white-space:nowrap}.server-top{display:flex;justify-content:space-between;gap:12px;align-items:start}.server-name{font-size:15px;font-weight:700;overflow-wrap:anywhere}.server-meta{font-size:11px;color:#8e9cb1;margin-top:7px}.badge{display:inline-flex;align-items:center;gap:6px;padding:6px 9px;border-radius:20px;font-size:10px;font-weight:700;white-space:nowrap}.badge.on{background:#123c32;color:#6ce2b0}.badge.off{background:#303644;color:#aab5c7}.server-metrics{border-top:1px solid #293547;margin-top:17px;padding-top:13px;color:#9aa8bc;font-size:11px;min-height:35px}.card-actions{display:flex;gap:8px;margin-top:13px;flex-wrap:wrap}
.search{width:min(280px,100%);background:#121a26;border:1px solid #303c50;color:#eef2fb;padding:10px 12px;border-radius:9px;outline:none}.search:focus,input:focus{border-color:#8175f5}
.empty{padding:32px;text-align:center;color:#9ba8bb;border:1px dashed #354258;border-radius:13px;font-size:12px}.empty strong{display:block;color:#e5eaf4;font-size:14px;margin-bottom:7px}
.console-layout{display:grid;grid-template-columns:260px minmax(0,1fr);gap:14px}.console-list{display:grid;gap:7px}.console-choice{padding:12px;text-align:left;background:#121a26;border:1px solid #293548;border-radius:9px}.console-choice.selected{border-color:#8175f5;background:#25243f}.console-choice b{display:block;font-size:12px}.console-choice small{color:#8997ad;font-size:10px}.console-box{min-height:220px;display:flex;flex-direction:column;justify-content:space-between}.console-output{height:290px;overflow:auto;white-space:pre-wrap;overflow-wrap:anywhere;background:#0b111a;border:1px solid #273449;border-radius:9px;padding:12px;color:#c8d4e6;font:11px/1.55 Consolas,monospace}.console-placeholder{color:#8592a8;font-size:12px;line-height:1.7}.command-row{display:flex;gap:8px;margin-top:20px}.command-row input{flex:1;min-width:0;background:#0f1621;border:1px solid #303c50;border-radius:9px;padding:12px;color:#fff;outline:none}
.setting-row{display:flex;justify-content:space-between;align-items:center;gap:15px;padding:14px 0;border-bottom:1px solid #283447}.setting-row:last-child{border:0}.setting-row b{font-size:12px}.setting-row p{font-size:11px;color:#8d9bb0;margin:5px 0 0}
.login-wrap{min-height:100vh;min-height:100dvh;display:grid;place-items:center;padding:16px;overflow:hidden}.login-card{width:min(340px,100%);padding:24px;background:#171f2d;border:1px solid #2b3850;border-radius:16px;box-shadow:0 25px 80px #0008}.login-card input{width:100%;padding:14px;border-radius:9px;border:1px solid #354258;background:#0e1520;color:#fff;letter-spacing:8px;font-size:22px;text-align:center;outline:none;margin:0 0 12px}.login-card .btn{width:100%;padding:13px}.error{color:#ff8795!important;min-height:18px}.login-card h1,.login-card p:not(.error),.login-brand{display:none}.notice{position:fixed;right:22px;bottom:22px;padding:12px 16px;border:1px solid #39465d;border-radius:10px;background:#202b3c;box-shadow:0 10px 40px #0008;font-size:12px;z-index:5}
.mobile-menu{display:none}
@media(max-width:850px){.app{grid-template-columns:76px minmax(0,1fr)}.sidebar{padding:20px 9px}.brand{justify-content:center;padding:0 0 25px}.brand-copy,.nav-label,.nav-text,.side-bottom,.sidebar-usage{display:none}.nav button{justify-content:center;padding:13px}.nav-icon{font-size:18px}.main{padding:22px 18px 40px}.server-grid{grid-template-columns:1fr}.usage-grid{grid-template-columns:1fr}}
@media(max-width:600px){.app{display:block}.sidebar{position:fixed;z-index:4;top:auto;bottom:0;width:100%;height:65px;padding:6px 8px;border-right:0;border-top:1px solid #283447}.brand,.nav-label,.side-bottom{display:none}.nav{display:flex;justify-content:space-around}.nav button{display:grid;justify-items:center;gap:2px;padding:6px 10px;font-size:9px}.nav-icon{font-size:16px}.nav-text{display:block}.main{padding:20px 14px 88px}.topbar{margin-bottom:25px}.topbar h1{font-size:21px}.host-pill{display:none}.stats{gap:8px}.stat{padding:12px}.stat-value{font-size:22px}.stat-label{font-size:9px}.page-head{align-items:start;flex-direction:column}.console-layout{grid-template-columns:1fr}.console-list{grid-template-columns:repeat(2,minmax(0,1fr))}}
</style>
</head>
<body>
<section id="loginView" class="login-wrap">
<div class="login-card">
<input id="pin" inputmode="numeric" maxlength="6" autocomplete="one-time-code" placeholder="••••••" aria-label="6-digit access PIN">
<button class="btn btn-primary" id="connect">Verify PIN</button><p id="loginError" class="error"></p>
</div>
</section>
<div id="appView" class="app" hidden>
<aside class="sidebar">
<div class="brand"><img class="brand-image" src="/assets/logo.png" alt="MISG"><div class="brand-copy"><strong>MISG SERVER</strong><small>CONTROL PANEL</small></div></div>
<div class="nav-label">WORKSPACE</div>
<nav class="nav">
<button class="active" data-page="home"><span class="nav-icon">⌂</span><span class="nav-text">Home</span></button>
<button data-page="servers"><span class="nav-icon">▣</span><span class="nav-text">Server</span></button>
<button data-page="console"><span class="nav-icon">⌘</span><span class="nav-text">Console</span></button>
<button data-page="downloads"><span class="nav-icon">⇩</span><span class="nav-text">Downloads</span></button>
<button data-page="settings"><span class="nav-icon">⚙</span><span class="nav-text">Settings</span></button>
</nav>
<div class="sidebar-usage"><div class="sidebar-usage-head"><b>LIVE USAGE</b><span id="sidebarUsageCount">0 servers</span></div><div class="sidebar-usage-list" id="sidebarUsage"><div class="sidebar-usage-empty">Waiting for server metrics…</div></div></div>
 <div class="side-bottom"><b>MISG Web Only</b><p>Your server files stay on the connected USB drive. Keep this device on your trusted local network.</p></div>
</aside>
<main class="main">
<header class="topbar"><div><div class="eyebrow">MINECRAFT SERVER MANAGEMENT</div><h1 id="pageTitle">Overview</h1></div><div class="top-actions"><div class="host-pill"><span class="dot"></span> Web Host Online</div><button class="btn btn-quiet" id="refresh">↻ Refresh</button></div></header>
<section class="page active" id="page-home">
<div class="page-head"><div><div class="eyebrow">YOUR WORKSPACE</div><h2>Host a server</h2><div class="sub">Choose which saved server to host and view its connection addresses.</div></div><button class="btn btn-primary" data-go="servers">View all servers →</button></div>
<div class="panel usage-panel"><div class="panel-head"><div><h3>All server usage</h3><div class="sub">Combined resource usage across every running server</div></div><span class="badge on" id="usageLive">LIVE MONITOR</span></div><div id="usageGrid" class="usage-grid"><div class="usage-empty">Waiting for server usage data…</div></div></div><div class="panel"><div class="panel-head"><h3>Server to host</h3><button class="btn btn-primary" id="selectServerButton" type="button">Select server</button></div><div id="homeSelectedServer" class="server-choice-row"><span class="sub">Loading servers…</span></div><div id="homeServerPicker" class="server-picker" hidden></div><div class="setting-row"><div><b>Connection addresses</b><p id="homeAddressHint">Select a server to view its connection address.</p><div id="homeAddresses"></div></div></div></div>
 <div class="stats"><div class="stat"><div class="stat-label">TOTAL SERVERS</div><div class="stat-value" id="totalCount">—</div><div class="stat-note">Saved server profiles</div></div><div class="stat"><div class="stat-label">RUNNING</div><div class="stat-value" id="runningCount">—</div><div class="stat-note">Currently active</div></div><div class="stat"><div class="stat-label">OFFLINE</div><div class="stat-value" id="offlineCount">—</div><div class="stat-note">Ready to start</div></div></div>
<div class="panel"><div class="panel-head"><h3>Server activity</h3><span class="sub" id="lastUpdated">Waiting for data</span></div><div id="overviewServers" class="server-grid"></div></div>
</section>
<section class="page" id="page-servers">
<div class="page-head"><div><div class="eyebrow">MANAGE YOUR INSTANCES</div><h2>All servers</h2><div class="sub">Start, stop and inspect your saved server profiles.</div></div><input class="search" id="serverSearch" placeholder="Search servers..."></div>
<div id="allServers" class="server-grid"></div>
</section>
<section class="page" id="page-downloads">
<div class="page-head"><div><div class="eyebrow">MODRINTH INTEGRATION</div><h2>Mods & Plugins</h2><div class="sub">Search compatible Modrinth projects and install them directly into a saved server on the USB drive.</div></div></div>
<div class="panel"><div class="panel-head"><h3>Create Java server</h3><span class="badge on">REAL DOWNLOAD</span></div><p class="sub">Download a Minecraft server directly to the USB drive and add it to your server list.</p><div class="setting-row"><div><b>Server name</b><p>Choose a name for this server.</p></div><input class="search" id="createServerName" maxlength="48" placeholder="My Minecraft Server"></div><div class="setting-row"><div><b>Minecraft version</b><p>Latest Mojang release list.</p></div><select class="search" id="createServerVersion"></select></div><div class="setting-row"><div><b>Server software</b><p>Vanilla, Paper, Fabric or Purpur.</p></div><select class="search" id="createServerSoftware"><option>Vanilla</option><option>Paper</option><option>Fabric</option><option>Purpur</option></select></div><div class="card-actions"><button class="btn btn-primary" id="createServerButton">Download & create server</button><span class="sub" id="createServerStatus">Loading Minecraft versions…</span></div></div>
<div class="panel"><div class="setting-row"><div><b>Target server</b><p>Choose the server that will receive the download.</p></div><select id="modrinthServer" class="search" aria-label="Target server"></select></div>
<div class="command-row"><input id="modrinthQuery" class="search" style="flex:1;width:auto" placeholder="Search mods or plugins..." maxlength="160"><button class="btn btn-primary" id="modrinthSearch">Search Modrinth</button></div>
<p class="sub" id="modrinthStatus">Choose a server to search compatible projects.</p>
<div id="modrinthResults" class="server-grid"></div>
</div>
<div class="panel"><b style="font-size:12px">Compatibility</b><p class="sub">Results are filtered using the selected server's Minecraft version and server software. Mod installs are for supported modded server loaders; plugin installs are for Paper and Purpur. Some projects may still require additional dependencies.</p></div>
</section>
<section class="page" id="page-console">
<div class="page-head"><div><div class="eyebrow">LIVE SERVER CONTROL</div><h2>Server console</h2><div class="sub">Choose a running server and send a command.</div></div></div>
<div class="console-layout"><div class="panel"><div class="panel-head"><h3>Select server</h3></div><div id="consoleServers" class="console-list"></div></div><div class="panel console-box"><div><div class="panel-head"><h3 id="consoleTitle">Server console output</h3><span class="badge off" id="consoleStatus">NOT SELECTED</span></div><div class="console-output" id="consoleOutput" aria-live="polite">Server output from the selected Minecraft process will appear here.</div><p class="console-placeholder" id="consoleHint">Choose a server to view output and send commands.</p></div><form class="command-row" id="commandForm"><input id="commandInput" maxlength="512" placeholder="Enter a server command..." autocomplete="off" disabled><button class="btn btn-primary" id="sendCommand" disabled>Send ↗</button></form></div></div>
</section>
<section class="page" id="page-settings">
<div class="page-head"><div><div class="eyebrow">CONTROL PANEL</div><h2>Settings</h2><div class="sub">Web dashboard session and host controls.</div></div></div>
<div class="panel"><div class="panel-head"><h3>Web Host</h3><span class="badge on">ONLINE</span></div><div class="setting-row"><div><b>Connection security</b><p>PIN login with a local-network access restriction.</p></div><span class="badge on">Protected</span></div><div class="setting-row"><div><b>Session</b><p>Login stays active until the Web Host application closes.</p></div><span class="sub">Active</span></div><div class="setting-row"><div><b>Software updates</b><p id="updateStatus">Check GitHub for the latest Windows release.</p><a id="releaseLink" class="btn btn-quiet" href="https://github.com/jn5ncjzj7j-byte/MISG-Minecraft-Server/releases" target="_blank" rel="noopener" hidden>Open release</a></div><button class="btn btn-primary" id="checkUpdates">Check updates</button></div><div class="setting-row"><div><b>Stop Web Host</b><p>Stops the dashboard and closes the Web Host application on the USB host PC.</p></div><button class="btn btn-danger" id="shutdown">Stop host</button></div></div>
<div class="panel"><div class="panel-head"><h3>Local network address</h3><span class="badge on">LAN ONLY</span></div><p class="sub">Open one of these addresses from another device connected to the same Wi-Fi or local network.</p><div class="setting-row"><div><b>MISG local address</b><p id="networkHost">Loading MISG local address…</p><p class="sub">This short name requires your router or local DNS to resolve “misg-server”. Use the IP address below if it does not.</p></div><button class="btn btn-quiet" id="copyHost" type="button">Copy</button></div><div id="networkAddresses"><p class="sub">Loading local IP addresses…</p></div><div class="sub" style="margin-top:12px">The local computer name may depend on Windows name resolution. The IP address is the fallback. These addresses are not public internet domains.</div></div>
<div class="panel"><b style="font-size:12px">Network safety</b><p class="sub">This dashboard uses HTTP. Only use it on a trusted private LAN. Do not expose the Web Host port to the public internet.</p></div>
</section>
</main>
</div>
<div id="toast" class="notice" hidden></div>
<script>
const $=id=>document.getElementById(id);let servers=[];let selectedId=null;let toastTimer;let currentPage="home";
async function api(path,options={}){const response=await fetch(path,{...options,headers:{'Content-Type':'application/json',...(options.headers||{})}});const data=await response.json().catch(()=>({}));if(!response.ok)throw Error(data.error||'Request failed');return data}
function notify(message){$('toast').textContent=message;$('toast').hidden=false;clearTimeout(toastTimer);toastTimer=setTimeout(()=>$('toast').hidden=true,2800)}
async function loadNetwork(){try{const data=await api('/api/network');const hostUrl='http://misg-server';$('networkHost').textContent=hostUrl;$('copyHost').onclick=()=>{navigator.clipboard?.writeText(hostUrl).then(()=>notify('Local host address copied')).catch(()=>notify(hostUrl))};const container=$('networkAddresses');container.replaceChildren();if(!data.addresses.length){const note=document.createElement('p');note.className='sub';note.textContent='No private IPv4 address detected. Check that this PC is connected to your local network.';container.append(note)}for(const address of data.addresses){const url='http://'+address;const row=document.createElement('div');row.className='setting-row';const info=document.createElement('div');const title=document.createElement('b');title.textContent='Local IP address';const link=document.createElement('p');const anchor=document.createElement('a');anchor.href=url;anchor.target='_blank';anchor.rel='noopener';anchor.textContent=url;link.append(anchor);info.append(title,link);const button=document.createElement('button');button.className='btn btn-quiet';button.textContent='Copy';button.onclick=()=>navigator.clipboard?.writeText(url).then(()=>notify('Local IP copied')).catch(()=>notify(url));row.append(info,button);container.append(row)}}catch(error){$('networkHost').textContent='Could not load local addresses';$('networkAddresses').textContent=error.message}}
function showPage(name,push=true){const page=name==="overview"?"home":name;if(!["home","console","servers","downloads","settings"].includes(page))return;currentPage=page;if(push)history.pushState({page},"",page==="home"?"/home":"/"+(page==="servers"?"server":page));document.querySelectorAll(".page").forEach(p=>p.classList.toggle("active",p.id==="page-"+page));document.querySelectorAll(".nav button").forEach(b=>b.classList.toggle("active",b.dataset.page===page));$("pageTitle").textContent={home:"Home",servers:"Server",console:"Console",downloads:"Downloads",settings:"Settings"}[page];if(page==="console"&&selectedId)loadConsole();if(page==="downloads"){renderModrinthServers();loadCreateServerVersions();}if(page==="settings")loadNetwork();if(page==="home")renderHome()}
document.querySelectorAll('.nav button').forEach(b=>b.addEventListener('click',()=>showPage(b.dataset.page)));document.querySelectorAll('[data-go]').forEach(b=>b.addEventListener('click',()=>showPage(b.dataset.go)));
async function loadCreateServerVersions(){const select=$("createServerVersion");try{const versions=await api("/api/software/versions");select.replaceChildren();versions.forEach(version=>{const option=document.createElement("option");option.value=version;option.textContent=version;select.append(option)});$("createServerStatus").textContent=versions.length+" releases available."}catch(error){$("createServerStatus").textContent=error.message}}
async function createServer(){const name=$("createServerName").value.trim();const version=$("createServerVersion").value;const software=$("createServerSoftware").value;if(!name||!version){notify("Enter a server name and choose a version");return}const button=$("createServerButton");button.disabled=true;button.textContent="Downloading...";$("createServerStatus").textContent="Downloading "+software+" "+version+" to USB...";try{await api("/api/servers/create",{method:"POST",body:JSON.stringify({name,version,software})});$("createServerStatus").textContent="Server created successfully.";notify("Server downloaded and created");await refresh();showPage("servers")}catch(error){$("createServerStatus").textContent=error.message;notify(error.message)}finally{button.disabled=false;button.textContent="Download & create server"}}
function renderModrinthServers(){const select=$("modrinthServer");const previous=select.value;select.replaceChildren();servers.forEach(server=>{const option=document.createElement("option");option.value=server.id;option.textContent=server.name+" · "+server.edition+" · "+server.version;select.append(option)});if(servers.some(server=>server.id===previous))select.value=previous;else if(selectedId&&servers.some(server=>server.id===selectedId))select.value=selectedId;if(!servers.length){$("modrinthStatus").textContent="No servers available. Create a server in MISG first.";return}$("modrinthStatus").textContent="Ready to search "+(isPluginServer(select.value)?"Paper plugins.":"compatible mods.");}
function isPluginServer(id){const server=servers.find(item=>item.id===id);return !!server&&["paper","purpur"].includes((server.software||server.serverSoftware||"").toLowerCase())}
async function searchModrinth(){const id=$("modrinthServer").value;const query=$("modrinthQuery").value.trim();if(!id){notify("Choose a server first");return}if(!query){notify("Enter a search term");return}const server=servers.find(item=>item.id===id);const type=server&&["paper","purpur"].includes((server.software||server.serverSoftware||"").toLowerCase())?"plugin":"mod";$("modrinthSearch").disabled=true;$("modrinthStatus").textContent="Searching Modrinth...";$("modrinthResults").replaceChildren();try{const results=await api("/api/modrinth/search?serverId="+encodeURIComponent(id)+"&query="+encodeURIComponent(query)+"&type="+type);if(!results.length){$("modrinthStatus").textContent="No compatible projects found.";return}$("modrinthStatus").textContent=results.length+" compatible projects found.";for(const project of results){const card=document.createElement("article");card.className="server-card";const top=document.createElement("div");top.className="server-top";const info=document.createElement("div");const title=document.createElement("div");title.className="server-name";title.textContent=project.title;const description=document.createElement("div");description.className="server-meta";description.textContent=project.description||"No description provided.";info.append(title,description);const downloads=document.createElement("span");downloads.className="badge off";downloads.textContent=Number(project.downloads||0).toLocaleString()+" downloads";top.append(info,downloads);const actions=document.createElement("div");actions.className="card-actions";const install=document.createElement("button");install.className="btn btn-primary";install.textContent=type==="plugin"?"Install plugin":"Install mod";install.onclick=()=>installModrinth(id,project.id,type,install);const link=document.createElement("a");link.className="btn btn-quiet";link.href="https://modrinth.com/project/"+encodeURIComponent(project.id);link.target="_blank";link.rel="noopener";link.textContent="View project";actions.append(install,link);card.append(top,actions);$("modrinthResults").append(card)}}catch(error){$("modrinthStatus").textContent=error.message;notify(error.message)}finally{$("modrinthSearch").disabled=false}}
async function installModrinth(serverId,projectId,type,button){button.disabled=true;button.textContent="Installing...";try{const result=await api("/api/modrinth/"+encodeURIComponent(serverId)+"/install",{method:"POST",body:JSON.stringify({projectId,type})});notify("Installed "+result.file);button.textContent="Installed"}catch(error){notify(error.message);button.disabled=false;button.textContent=type==="plugin"?"Install plugin":"Install mod"}}
function makeServerCard(server){const card=document.createElement('article');card.className='server-card';const top=document.createElement('div');top.className='server-top';const info=document.createElement('div');const name=document.createElement('div');name.className='server-name';name.textContent=server.name;const meta=document.createElement('div');meta.className='server-meta';meta.textContent=server.edition+' Edition · '+server.version;info.append(name,meta);const badge=document.createElement('span');badge.className='badge '+(server.running?'on':'off');badge.textContent=server.running?'● RUNNING':'● OFFLINE';top.append(info,badge);const metrics=document.createElement('div');metrics.className='server-metrics';metrics.textContent=server.metrics||'No runtime metrics available';const actions=document.createElement('div');actions.className='card-actions';const toggle=document.createElement('button');toggle.className='btn '+(server.running?'btn-danger':'btn-success');toggle.textContent=server.running?'Stop server':'Start server';toggle.addEventListener('click',()=>serverAction(server,server.running?'stop':'start'));const consoleButton=document.createElement('button');consoleButton.className='btn btn-quiet';consoleButton.textContent='Open console';consoleButton.addEventListener('click',()=>{selectedId=server.id;showPage('console');renderConsole();loadConsole()});const backupButton=document.createElement('button');backupButton.className='btn btn-quiet';backupButton.textContent='Backup world';backupButton.addEventListener('click',()=>createBackup(server));actions.append(toggle,consoleButton,backupButton);card.append(top,metrics,actions);return card}
function metricValue(server,label){if(!server.running)return null;const match=(server.metrics||'').match(new RegExp(label+'\\s+([^·]+)'));return match?match[1].trim():null}
function percentValue(value){if(!value)return null;const match=value.match(/([0-9]+(?:\.[0-9]+)?)%/);return match?Math.max(0,Math.min(100,Number(match[1]))):null}
function renderUsage(){const grid=$("usageGrid");const sidebar=$("sidebarUsage");grid.replaceChildren();sidebar.replaceChildren();const active=servers.filter(s=>s.running);$("sidebarUsageCount").textContent=active.length+" active";if(!servers.length){grid.append(emptyState("No server profiles","Add a server in the MISG desktop app to see resource usage."));sidebar.innerHTML='<div class="sidebar-usage-empty">No servers available</div>';return}const cpuValues=active.map(s=>percentValue(metricValue(s,"CPU Usage"))).filter(v=>v!==null);const cpuTotal=cpuValues.reduce((sum,v)=>sum+v,0);const ramValues=active.map(s=>metricValue(s,"RAM Usage")).filter(Boolean);const ramBytes=ramValues.map(value=>{const match=value.match(/([0-9.]+)\s*(B|KB|MB|GB|TB)/i);if(!match)return 0;const power={B:0,KB:1,MB:2,GB:3,TB:4}[match[2].toUpperCase()];return Number(match[1])*Math.pow(1024,power)}).reduce((sum,value)=>sum+value,0);const gpuValues=active.map(s=>percentValue(metricValue(s,"GPU Usage"))).filter(v=>v!==null);const card=document.createElement("article");card.className="usage-card";const head=document.createElement("div");head.className="usage-head";const identity=document.createElement("div");const name=document.createElement("div");name.className="usage-name";name.textContent="All server instances";const edition=document.createElement("div");edition.className="usage-edition";edition.textContent=active.length+" of "+servers.length+" servers running";identity.append(name,edition);const state=document.createElement("span");state.className="usage-state"+(active.length?" on":"");state.textContent=active.length?"LIVE":"IDLE";head.append(identity,state);card.append(head);const add=(label,value,percent,kind)=>{const row=document.createElement("div");row.className="usage-metric";const title=document.createElement("span");title.textContent=label;const amount=document.createElement("strong");amount.className="usage-value";amount.textContent=value;row.append(title,amount);if(percent!==null){const track=document.createElement("div");track.className="usage-track";const fill=document.createElement("div");fill.className="usage-fill "+kind;fill.style.width=Math.min(100,Math.max(0,percent))+"%";track.append(fill);row.append(track)}card.append(row)};add("Combined CPU",cpuValues.length?cpuTotal.toFixed(1)+"%":"Unavailable",cpuValues.length?cpuTotal:null,"cpu");add("Combined memory",ramValues.length?(ramBytes>=1073741824?(ramBytes/1073741824).toFixed(2)+" GB":(ramBytes/1048576).toFixed(0)+" MB"):"Unavailable",null,"ram");add("GPU peak",gpuValues.length?Math.max(...gpuValues).toFixed(1)+"%":"Unavailable",gpuValues.length?Math.max(...gpuValues):null,"gpu");if(!active.length){const note=document.createElement("div");note.className="usage-edition";note.textContent="Start a server to collect live resource usage.";card.append(note)}grid.append(card);const mini=document.createElement("div");mini.className="sidebar-usage-item";const miniHead=document.createElement("div");const miniName=document.createElement("span");miniName.textContent="All servers";const miniValue=document.createElement("strong");miniValue.textContent=cpuValues.length?cpuTotal.toFixed(1)+"% CPU":active.length+" running";miniHead.append(miniName,miniValue);mini.append(miniHead);sidebar.append(mini)}
function renderHome(){const picker=$("homeServerPicker");const selectedRow=$("homeSelectedServer");if(!picker||!selectedRow)return;picker.replaceChildren();if(!servers.length){selectedRow.replaceChildren(emptyState("No servers found","Add or import a server in the MISG desktop app first."));$("selectServerButton").disabled=true;$("homeAddresses").replaceChildren();return}$("selectServerButton").disabled=false;if(!selectedId||!servers.some(s=>s.id===selectedId))selectedId=servers[0].id;const selected=servers.find(s=>s.id===selectedId);const info=document.createElement("div");const name=document.createElement("div");name.className="server-choice-name";name.textContent=selected.name;const meta=document.createElement("div");meta.className="server-choice-meta";meta.textContent=selected.edition+" · "+selected.version;info.append(name,meta);const action=document.createElement("button");action.className="btn "+(selected.running?"btn-danger":"btn-success");action.textContent=selected.running?"Stop hosting":"Start hosting";action.addEventListener("click",()=>serverAction(selected,selected.running?"stop":"start"));selectedRow.replaceChildren(info,action);servers.forEach(server=>{const item=document.createElement("button");item.type="button";item.className="server-picker-item"+(server.id===selectedId?" selected":"");const details=document.createElement("span");const title=document.createElement("strong");title.textContent=server.name;const description=document.createElement("small");description.textContent=server.edition+" · "+server.version;details.append(title,description);const status=document.createElement("span");status.className="server-picker-status";status.textContent=server.running?"RUNNING":"OFFLINE";status.style.color=server.running?"#6ce2b0":"#aab5c7";item.append(details,status);item.addEventListener("click",()=>{selectedId=server.id;localStorage.setItem("misg.selectedServerId",selectedId);picker.hidden=true;renderHome();renderConsole()});picker.append(item)});$("homeAddressHint").textContent=selected.name+" · "+selected.edition;const target=$("homeAddresses");target.replaceChildren();const note=document.createElement("p");note.className="sub";note.textContent="Connection addresses are available in the server details when the server is running.";target.append(note)}
function render(){const running=servers.filter(s=>s.running).length;$('totalCount').textContent=servers.length;$('runningCount').textContent=running;$('offlineCount').textContent=servers.length-running;$('lastUpdated').textContent='Updated '+new Date().toLocaleTimeString();const overview=$('overviewServers');overview.replaceChildren();servers.slice(0,4).forEach(s=>overview.append(makeServerCard(s)));if(!servers.length)overview.append(emptyState('No server profiles found','Create a server using the MISG desktop app first.'));renderUsage();renderHome();renderModrinthServers();const all=$('allServers');all.replaceChildren();const query=$('serverSearch').value.trim().toLowerCase();const filtered=servers.filter(s=>(s.name+' '+s.edition+' '+s.version).toLowerCase().includes(query));filtered.forEach(s=>all.append(makeServerCard(s)));if(!filtered.length)all.append(emptyState('No matching servers','Try another search term or create a server in MISG.'));renderConsole()}
function emptyState(title,message){const node=document.createElement('div');node.className='empty';node.style.gridColumn='1/-1';const strong=document.createElement('strong');strong.textContent=title;node.append(strong,document.createTextNode(message));return node}
async function refresh(){try{servers=await api('/api/servers');const saved=localStorage.getItem("misg.selectedServerId");if(saved&&servers.some(s=>s.id===saved))selectedId=saved;else if(selectedId&&!servers.some(s=>s.id===selectedId))selectedId=null;render()}catch(error){notify(error.message);if(error.message.toLowerCase().includes('unauthorized'))logout()}}
async function serverAction(server,action){try{notify((action==='start'?'Starting ':'Stopping ')+server.name+'...');await api('/api/servers/'+encodeURIComponent(server.id)+'/'+action,{method:'POST'});await refresh();notify(server.name+' '+(action==='start'?'started':'stopped'))}catch(error){notify(error.message)}}
async function loadConsole(){const server=servers.find(s=>s.id===selectedId);if(!server)return;try{const output=$("consoleOutput");const wasAtBottom=output.scrollHeight-output.scrollTop-output.clientHeight<32;const data=await api("/api/servers/"+encodeURIComponent(server.id)+"/console");const text=(data.lines||[]).join("\n");if(output.textContent!==text){output.textContent=text||"Waiting for server output...";if(wasAtBottom)output.scrollTop=output.scrollHeight}}catch(error){notify(error.message)}}
async function createBackup(server){if(!confirm('Create a world backup for '+server.name+'?'))return;try{notify('Creating world backup...');const result=await api('/api/servers/'+encodeURIComponent(server.id)+'/backup',{method:'POST'});notify('Backup created: '+result.backup)}catch(error){notify(error.message)}}
function renderConsole(){const list=$("consoleServers");list.replaceChildren();servers.forEach(server=>{const button=document.createElement("button");button.className="console-choice"+(server.id===selectedId?" selected":"");const name=document.createElement("b");name.textContent=server.name;const state=document.createElement("small");state.textContent=server.running?"RUNNING":"OFFLINE";button.append(name,state);button.addEventListener("click",()=>{if(selectedId===server.id)return;selectedId=server.id;renderConsole();loadConsole()});list.append(button)});const selected=servers.find(s=>s.id===selectedId);$("consoleTitle").textContent=selected?selected.name+" · server console":"Server console output";$("consoleStatus").textContent=selected?(selected.running?"RUNNING":"OFFLINE"):"NOT SELECTED";$("consoleStatus").className="badge "+(selected&&selected.running?"on":"off");$("commandInput").disabled=!selected||!selected.running;$("sendCommand").disabled=!selected||!selected.running;$("consoleHint").textContent=selected?(selected.running?"Console history is preserved while you scroll. Use Refresh to load the latest output.":"Start this server before sending commands."):"Select a server from the list to view its console."}

async function showLogin(push=true){$('appView').hidden=true;$('loginView').hidden=false;$('pin').value='';$('loginError').textContent='';if(push&&location.pathname!=='/verify')history.pushState({page:'verify'},'','/verify')}
async function login(){try{await api('/api/login',{method:'POST',body:JSON.stringify({pin:$('pin').value})});$('loginView').hidden=true;$('appView').hidden=false;await refresh();showPage('home')}catch(error){$('loginError').textContent=error.message}}
async function checkUpdates(){const button=$('checkUpdates');button.disabled=true;$('updateStatus').textContent='Checking GitHub releases...';$('releaseLink').hidden=true;try{const result=await api('/api/update');if(!result.available){$('updateStatus').textContent=result.message;return}$('updateStatus').textContent='Latest published release: '+result.version+(result.prerelease?' (pre-release)':'')+'. Open the release page to download the installer.';$('releaseLink').href=result.url;$('releaseLink').hidden=false;notify('Release information loaded')}catch(error){$('updateStatus').textContent=error.message;notify(error.message)}finally{button.disabled=false}}
function logout(){showLogin(true)}
async function shutdown(){if(confirm('Stop the MISG Web Host on the USB host PC?')){try{await api('/api/shutdown',{method:'POST'});$('appView').hidden=true;$('loginView').hidden=false;$('loginError').textContent='Web Host stopped. You can close this page.'}catch(error){notify(error.message)}}}
$('selectServerButton').addEventListener('click',()=>$('homeServerPicker').hidden=!$('homeServerPicker').hidden);$('connect').addEventListener('click',login);$('pin').addEventListener('keydown',event=>{if(event.key==='Enter')login()});$('refresh').addEventListener('click',async()=>{await refresh();if(currentPage==='console')await loadConsole()});$('serverSearch').addEventListener('input',render);$('shutdown').addEventListener('click',shutdown);$('checkUpdates').addEventListener('click',checkUpdates);$('commandForm').addEventListener('submit',async event=>{event.preventDefault();const server=servers.find(s=>s.id===selectedId);const input=$('commandInput');if(!server||!input.value.trim())return;try{await api('/api/servers/'+encodeURIComponent(server.id)+'/command',{method:'POST',body:JSON.stringify({command:input.value.trim()})});notify('Command sent');input.value=''}catch(error){notify(error.message)}});window.addEventListener("popstate",async()=>{const route=location.pathname.substring(1)||"verify";if(route==="verify"){const session=await api("/api/session").catch(()=>({authenticated:false}));if(session.authenticated){history.replaceState({page:"home"},"","/home");$("loginView").hidden=true;$("appView").hidden=false;showPage("home",false);return}showLogin(false);return}const session=await api("/api/session").catch(()=>({authenticated:false}));if(!session.authenticated){showLogin(false);return}$("loginView").hidden=true;$("appView").hidden=false;showPage(route==="server"?"servers":route,false)});async function initializeDashboard(){const session=await api("/api/session").catch(()=>({authenticated:false}));if(!session.authenticated){$("appView").hidden=true;$("loginView").hidden=false;if(location.pathname!=="/verify")history.replaceState({page:"verify"},"","/verify");showLogin(false);return}const route=location.pathname.substring(1)||"home";$("loginView").hidden=true;$("appView").hidden=false;showPage(route==="verify"?"home":route==="server"?"servers":route,false);await refresh()}initializeDashboard();let liveRefreshBusy=false;setInterval(async()=>{if(!$('loginView').hidden||liveRefreshBusy)return;liveRefreshBusy=true;try{await refresh();if(currentPage==='console')await loadConsole()}finally{liveRefreshBusy=false}},2000);
</script>
</body>
</html>
""";
}