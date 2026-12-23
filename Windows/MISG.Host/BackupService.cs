using System.IO.Compression;

namespace MISG.Host;

public sealed record BackupEntry(string FilePath, DateTime CreatedAt, long SizeBytes)
{
    public string DisplayName => CreatedAt.ToString("yyyy-MM-dd HH:mm:ss") + " · " + (SizeBytes / 1024d / 1024d).ToString("F1") + " MB";
}

public static class BackupService
{
    public static string CreateBackup(ServerProfile profile, string serverDirectory, string root)
    {
        var worldPath = GetWorldPath(profile, serverDirectory);
        if (!Directory.Exists(worldPath))
            throw new DirectoryNotFoundException("The world folder could not be found: " + worldPath);
        var backupDirectory = Path.Combine(root, "data", "backups");
        Directory.CreateDirectory(backupDirectory);
        var destination = Path.Combine(backupDirectory, profile.Id + "_" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip");
        ZipFile.CreateFromDirectory(worldPath, destination, CompressionLevel.Fastest, false);
        return destination;
    }

    public static List<BackupEntry> GetBackups(ServerProfile profile, string root)
    {
        var directory = Path.Combine(root, "data", "backups");
        if (!Directory.Exists(directory))
            return new List<BackupEntry>();
        return Directory.EnumerateFiles(directory, profile.Id + "_*.zip")
            .Select(path => new FileInfo(path))
            .OrderByDescending(file => file.CreationTimeUtc)
            .Select(file => new BackupEntry(file.FullName, file.CreationTime, file.Length))
            .ToList();
    }

    public static void RestoreBackup(ServerProfile profile, string serverDirectory, string backupFile)
    {
        if (!File.Exists(backupFile))
            throw new FileNotFoundException("The selected backup could not be found.", backupFile);
        var worldPath = GetWorldPath(profile, serverDirectory);
        var parent = Path.GetDirectoryName(worldPath) ?? throw new InvalidOperationException("The world folder path is invalid.");
        var temporary = Path.Combine(parent, ".misg-restore-" + Guid.NewGuid().ToString("N"));
        var previous = Path.Combine(parent, ".misg-previous-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temporary);
        var movedPrevious = false;
        try
        {
            ZipFile.ExtractToDirectory(backupFile, temporary);
            if (Directory.Exists(worldPath))
            {
                Directory.Move(worldPath, previous);
                movedPrevious = true;
            }
            Directory.Move(temporary, worldPath);
            if (movedPrevious && Directory.Exists(previous))
                Directory.Delete(previous, true);
        }
        catch
        {
            if (Directory.Exists(worldPath) && movedPrevious)
                Directory.Delete(worldPath, true);
            if (movedPrevious && Directory.Exists(previous) && !Directory.Exists(worldPath))
                Directory.Move(previous, worldPath);
            if (Directory.Exists(temporary))
                Directory.Delete(temporary, true);
            throw;
        }
    }

    public static void ApplyRetention(ServerProfile profile, string root, int keepCount)
    {
        if (keepCount < 1)
            throw new ArgumentOutOfRangeException(nameof(keepCount));
        foreach (var backup in GetBackups(profile, root).Skip(keepCount))
            File.Delete(backup.FilePath);
    }

    public static string GetWorldPath(ServerProfile profile, string serverDirectory)
    {
        if (profile.Edition.Equals("Bedrock", StringComparison.OrdinalIgnoreCase))
            return Path.Combine(serverDirectory, "worlds");
        var levelName = "world";
        var properties = Path.Combine(serverDirectory, "server.properties");
        if (File.Exists(properties))
        {
            var line = File.ReadLines(properties).FirstOrDefault(value => value.StartsWith("level-name=", StringComparison.OrdinalIgnoreCase));
            if (line is not null && line.Contains('='))
                levelName = line[(line.IndexOf('=') + 1)..].Trim();
        }
        if (string.IsNullOrWhiteSpace(levelName) || levelName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new InvalidOperationException("The world name in server.properties is invalid.");
        var result = Path.GetFullPath(Path.Combine(serverDirectory, levelName));
        var root = Path.GetFullPath(serverDirectory) + Path.DirectorySeparatorChar;
        if (!result.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The world folder is outside the server directory.");
        return result;
    }
}
