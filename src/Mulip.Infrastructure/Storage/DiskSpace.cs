namespace Mulip.Infrastructure.Storage;

internal static class DiskSpace
{
    private const int DiskFull = unchecked((int)0x80070070);
    private const int HandleDiskFull = unchecked((int)0x80070027);

    /// <summary>Linux ve macOS'ta ENOSPC.</summary>
    private const int NoSpaceLeft = 28;

    /// <summary>FAT32'de tek dosya en çok 4 GB eksi 1 bayt olabilir.</summary>
    public const long Fat32Limit = uint.MaxValue;

    public static bool IsFull(IOException exception) =>
        exception.HResult is DiskFull or HandleDiskFull || (!OperatingSystem.IsWindows() && exception.HResult == NoSpaceLeft);

    /// <returns>Boş alan ve FAT32 olup olmadığı; ağ klasörü gibi ölçülemeyen yerde boş alan <c>null</c>.</returns>
    public static (long? Available, bool IsFat32) Of(string path)
    {
        try
        {
            var full = Path.GetFullPath(path);
            var drive = DriveInfo.GetDrives().Where(drive => full.StartsWith(drive.Name, StringComparison.OrdinalIgnoreCase))
                .MaxBy(drive => drive.Name.Length);
            return drive is { IsReady: true }
                ? (drive.AvailableFreeSpace, drive.DriveFormat.ToUpperInvariant() is "FAT32" or "FAT" or "MSDOS" or "VFAT")
                : (null, false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return (null, false);
        }
    }
}
