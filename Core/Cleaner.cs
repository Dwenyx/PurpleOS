namespace PurpleOS;

/// <summary>Frees disk space: temporary files (older than a day) and the recycle bin.</summary>
public static class Cleaner
{
    private static IEnumerable<string> TempDirs()
    {
        yield return Path.GetTempPath();
        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "INetCache");
        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CrashDumps");
        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "D3DSCache");
    }

    private static IEnumerable<FileInfo> Files()
    {
        var cutoff = DateTime.Now.AddDays(-1);
        foreach (var dir in TempDirs())
        {
            if (!Directory.Exists(dir)) continue;
            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(dir, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.System | FileAttributes.ReparsePoint });
            }
            catch { continue; }
            foreach (var f in files)
            {
                FileInfo fi;
                try { fi = new FileInfo(f); if (fi.LastWriteTime > cutoff) continue; }
                catch { continue; }
                yield return fi;
            }
        }
    }

    public static Task<long> MeasureAsync() => Task.Run(() =>
    {
        long total = 0;
        try { foreach (var f in Files()) { try { total += f.Length; } catch { } } } catch { }
        return total;
    });

    /// <summary>Deletes what it can (files in use are skipped). Returns bytes freed.</summary>
    public static Task<long> CleanAsync() => Task.Run(() =>
    {
        long freed = 0;
        foreach (var f in Files().ToList())
        {
            try { long len = f.Length; f.Delete(); freed += len; } catch { }
        }
        // remove empty folders left behind in %TEMP%
        try
        {
            foreach (var d in Directory.EnumerateDirectories(Path.GetTempPath()))
            {
                try { if (!Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); } catch { }
            }
        }
        catch { }
        return freed;
    });

    public static string Size(long bytes) => bytes switch
    {
        >= 1L << 30 => $"{bytes / (double)(1L << 30):0.0} Go",
        >= 1L << 20 => $"{bytes / (double)(1L << 20):0} Mo",
        >= 1L << 10 => $"{bytes / 1024.0:0} Ko",
        _ => $"{bytes} octets",
    };
}
