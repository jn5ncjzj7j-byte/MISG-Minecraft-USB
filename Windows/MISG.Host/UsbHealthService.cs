namespace MISG.Host;

public static class UsbHealthService
{
    public static string Check(string root, ProfileStore? store = null)
    {
        try
        {
            var fullPath = Path.GetFullPath(root);
            var driveRoot = Path.GetPathRoot(fullPath);
            if (string.IsNullOrWhiteSpace(driveRoot))
                return "Storage root could not be identified.";
            var drive = new DriveInfo(driveRoot);
            if (!drive.IsReady)
                return "Storage drive is not ready.";
            var freeGb = drive.AvailableFreeSpace / 1024d / 1024d / 1024d;
            var totalGb = drive.TotalSize / 1024d / 1024d / 1024d;
            var result = "Drive ready · " + freeGb.ToString("F1") + " GB free of " + totalGb.ToString("F1") + " GB";
            var warnings = new List<string>();
            if (freeGb < 2)
                warnings.Add("low free space");
            if (store is not null)
            {
                foreach (var profile in store.Load())
                {
                    var directory = store.GetDirectory(profile);
                    if (string.IsNullOrWhiteSpace(directory))
                        continue;
                    try
                    {
                        var world = BackupService.GetWorldPath(profile, directory);
                        if (Directory.Exists(world))
                        {
                            var hasLevelData = profile.Edition.Equals("Bedrock", StringComparison.OrdinalIgnoreCase)
                                ? Directory.EnumerateFiles(world, "level.dat", SearchOption.AllDirectories).Any()
                                : File.Exists(Path.Combine(world, "level.dat"));
                            if (!hasLevelData)
                                warnings.Add(profile.Name + " world metadata not found");
                        }
                    }
                    catch
                    {
                        warnings.Add(profile.Name + " world folder could not be checked");
                    }
                }
            }
            return warnings.Count == 0 ? result : result + " · Warning: " + string.Join(", ", warnings) + ".";
        }
        catch (Exception ex)
        {
            return "Could not check storage: " + ex.Message;
        }
    }
}
