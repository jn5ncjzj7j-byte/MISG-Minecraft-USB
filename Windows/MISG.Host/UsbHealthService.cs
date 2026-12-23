namespace MISG.Host;

public static class UsbHealthService
{
    public static string Check(string root)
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
            return freeGb < 2 ? result + " · Warning: low free space." : result;
        }
        catch (Exception ex)
        {
            return "Could not check storage: " + ex.Message;
        }
    }
}
