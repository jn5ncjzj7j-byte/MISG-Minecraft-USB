using System.Text.Json;

namespace MISG.Host;

public sealed class ServerProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "My Server";
    public string Edition { get; set; } = "Java";
    public string ServerSoftware { get; set; } = "Vanilla";
    public string LoaderVersion { get; set; } = "";
    public bool BedrockCrossplayEnabled { get; set; }
    public bool EulaAccepted { get; set; }
    public string Executable { get; set; } = "";
    public string MinecraftVersion { get; set; } = "1.21.1";
    public int JavaMajorVersion { get; set; } = 21;
    public int MinRamMb { get; set; } = 1024;
    public int MaxRamMb { get; set; } = 2048;
    public string ExtraJvmArgs { get; set; } = "";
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
                if (profile is not null && File.Exists(Path.Combine(Path.GetDirectoryName(file)!, profile.Executable.Replace('/', Path.DirectorySeparatorChar))))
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
        string destination;
        if (profile.Edition == "Java")
        {
            destination = Path.Combine(directory, "server.jar");
            File.Copy(sourceFile, destination, true);
            if (profile.EulaAccepted)
                File.WriteAllText(Path.Combine(directory, "eula.txt"), "eula=true" + Environment.NewLine);
        }
        else
        {
            var sourceDirectory = Path.GetDirectoryName(Path.GetFullPath(sourceFile))!;
            CopyDirectory(sourceDirectory, directory);
            destination = Path.Combine(directory, Path.GetFileName(sourceFile));
        }
        profile.Executable = Path.GetFileName(destination);
        File.WriteAllText(Path.Combine(directory, "profile.json"), JsonSerializer.Serialize(profile, Options));
    }

    public void CreateFromDirectory(ServerProfile profile, string sourceDirectory, string executableRelativePath)
    {
        var safeName = string.Concat(profile.Name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim();
        if (string.IsNullOrWhiteSpace(safeName))
            safeName = "Java Server";
        var directory = Path.Combine(_profilesDirectory, safeName + "-" + profile.Id[..6]);
        CopyDirectory(sourceDirectory, directory);
        profile.Executable = executableRelativePath.Replace('\\', '/');
        var executablePath = Path.Combine(directory, profile.Executable.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(executablePath))
            throw new FileNotFoundException("The installed server launch arguments file could not be found.", executablePath);
        File.WriteAllText(Path.Combine(directory, "profile.json"), JsonSerializer.Serialize(profile, Options));
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.EnumerateFiles(source))
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), true);
        foreach (var subdirectory in Directory.EnumerateDirectories(source))
            CopyDirectory(subdirectory, Path.Combine(destination, Path.GetFileName(subdirectory)));
    }

    public void Save(ServerProfile profile)
    {
        var directory = GetDirectory(profile);
        if (string.IsNullOrEmpty(directory))
            throw new DirectoryNotFoundException("The server profile folder could not be found.");
        File.WriteAllText(Path.Combine(directory, "profile.json"), JsonSerializer.Serialize(profile, Options));
    }

    public void Duplicate(ServerProfile source, string name)
    {
        var sourceDirectory = GetDirectory(source);
        if (string.IsNullOrEmpty(sourceDirectory) || !Directory.Exists(sourceDirectory))
            throw new DirectoryNotFoundException("The source server folder could not be found.");

        var duplicate = JsonSerializer.Deserialize<ServerProfile>(JsonSerializer.Serialize(source, Options))
            ?? throw new InvalidOperationException("Could not copy the server profile.");
        duplicate.Id = Guid.NewGuid().ToString("N");
        duplicate.Name = name;
        duplicate.CreatedAt = DateTimeOffset.Now.ToString("O");

        var safeName = string.Concat(name.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch)).Trim();
        if (string.IsNullOrWhiteSpace(safeName))
            safeName = "Server Copy";
        var destination = Path.Combine(_profilesDirectory, safeName + "-" + duplicate.Id[..6]);
        CopyDirectory(sourceDirectory, destination);
        File.WriteAllText(Path.Combine(destination, "profile.json"), JsonSerializer.Serialize(duplicate, Options));
    }

    public void Delete(ServerProfile profile)
    {
        var directory = GetDirectory(profile);
        if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
            throw new DirectoryNotFoundException("The server folder could not be found.");
        var fullRoot = Path.GetFullPath(_profilesDirectory) + Path.DirectorySeparatorChar;
        var fullDirectory = Path.GetFullPath(directory);
        if (!fullDirectory.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The selected folder is outside the MISG profiles directory.");
        Directory.Delete(fullDirectory, true);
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
