using System.Text.Json;

namespace MISG.Host;

public sealed class ServerProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "My Server";
    public string Edition { get; set; } = "Java";
    public string Executable { get; set; } = "";
    public string CreatedAt { get; set; } = DateTimeOffset.Now.ToString("O");
}

public sealed class ProfileStore
{
    private readonly string _profilesDirectory;
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public ProfileStore(string root)
    {
        _profilesDirectory = Path.Combine(root, "data", "profiles");
        Directory.CreateDirectory(_profilesDirectory);
    }

    public List<ServerProfile> Load()
    {
        var profiles = new List<ServerProfile>();
        foreach (var file in Directory.EnumerateFiles(_profilesDirectory, "profile.json", SearchOption.AllDirectories))
        {
            try
            {
                var profile = JsonSerializer.Deserialize<ServerProfile>(File.ReadAllText(file));
                if (profile is not null && File.Exists(Path.Combine(Path.GetDirectoryName(file)!, profile.Executable)))
                    profiles.Add(profile);
            }
            catch
            {
            }
        }
        return profiles.OrderBy(p => p.Name).ToList();
    }

    public void Create(ServerProfile profile, string sourceFile)
    {
        var safeName = string.Concat(profile.Name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim();
        if (string.IsNullOrWhiteSpace(safeName))
            safeName = profile.Edition + " Server";
        var directory = Path.Combine(_profilesDirectory, safeName + "-" + profile.Id[..6]);
        Directory.CreateDirectory(directory);
        var destination = Path.Combine(directory, profile.Edition == "Java" ? "server.jar" : "bedrock_server.exe");
        File.Copy(sourceFile, destination, true);
        profile.Executable = Path.GetFileName(destination);
        File.WriteAllText(Path.Combine(directory, "profile.json"), JsonSerializer.Serialize(profile, Options));
    }

    public string GetDirectory(ServerProfile profile)
    {
        var file = Directory.EnumerateFiles(_profilesDirectory, "profile.json", SearchOption.AllDirectories)
            .FirstOrDefault(path =>
            {
                try { return JsonSerializer.Deserialize<ServerProfile>(File.ReadAllText(path))?.Id == profile.Id; }
                catch { return false; }
            });
        return file is null ? "" : Path.GetDirectoryName(file)!;
    }
}
