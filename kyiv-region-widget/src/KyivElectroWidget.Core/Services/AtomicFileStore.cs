using System.Text;

namespace KyivElectroWidget.Core.Services;

/// <summary>
/// Crash-resilient atomic file writer with automatic <c>.bak</c> backup fallback
/// so sudden power loss during disk writes never wipes user settings or caches.
/// </summary>
public static class AtomicFileStore
{
    public static void WriteAllTextAtomic(string targetPath, string content, bool keepBackup = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(targetPath);

        string? directory = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string tempPath = $"{targetPath}.tmp";
        string backupPath = $"{targetPath}.bak";

        byte[] bytes = Encoding.UTF8.GetBytes(content);
        using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
        {
            fs.Write(bytes, 0, bytes.Length);
            fs.Flush(flushToDisk: true);
        }

        if (keepBackup && File.Exists(targetPath))
        {
            try
            {
                File.Replace(tempPath, targetPath, backupPath, ignoreMetadataErrors: true);
                return;
            }
            catch
            {
                // Fall back to atomic move below if Replace is unsupported on the volume
            }
        }

        File.Move(tempPath, targetPath, overwrite: true);
    }

    public static T? ReadWithBackupFallback<T>(string targetPath, Func<string, T?> deserializer) where T : class
    {
        if (TryReadValid(targetPath, deserializer, out var primaryResult))
        {
            return primaryResult;
        }

        string backupPath = $"{targetPath}.bak";
        if (TryReadValid(backupPath, deserializer, out var backupResult))
        {
            // Self-heal corrupted primary file from valid backup
            try
            {
                File.Copy(backupPath, targetPath, overwrite: true);
            }
            catch
            {
                // Ignore if locked
            }
            return backupResult;
        }

        return null;
    }

    private static bool TryReadValid<T>(string path, Func<string, T?> deserializer, out T? result) where T : class
    {
        result = null;
        try
        {
            if (!File.Exists(path))
                return false;

            string raw = File.ReadAllText(path, Encoding.UTF8);
            if (string.IsNullOrWhiteSpace(raw) || raw.All(ch => ch == '\0'))
                return false;

            result = deserializer(raw);
            return result is not null;
        }
        catch
        {
            result = null;
            return false;
        }
    }
}
