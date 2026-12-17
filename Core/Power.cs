using System.Text.RegularExpressions;

namespace PurpleOS;

/// <summary>Windows power plans, switched with powercfg (works without admin rights).</summary>
public static class Power
{
    public const string Saver = "a1841308-3541-4fab-bc81-f71556f20b4a";
    public const string Balanced = "381b4222-f694-41f0-9685-ff5bb260df2e";
    public const string High = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";

    private static string Run(string args)
    {
        var psi = new ProcessStartInfo("powercfg.exe", args)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true,
        };
        using var p = Process.Start(psi)!;
        string output = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
        p.WaitForExit(8000);
        if (p.ExitCode != 0) throw new InvalidOperationException(output.Trim());
        return output;
    }

    private static string? _cached;
    private static DateTime _cachedAt;

    /// <summary>Last known plan, without waiting (powercfg can take a moment). Refreshes in the background.</summary>
    public static string? ActiveCached()
    {
        if (_cached == null || DateTime.Now - _cachedAt > TimeSpan.FromSeconds(20))
            ThreadPool.QueueUserWorkItem(_ => { var a = Active(); if (a != null) { _cached = a; _cachedAt = DateTime.Now; } });
        return _cached;
    }

    public static string? Active()
    {
        try
        {
            var m = Regex.Match(Run("/getactivescheme"), "[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}");
            return m.Success ? m.Value.ToLowerInvariant() : null;
        }
        catch (Exception ex) { Log.Write("powercfg: " + ex.Message); return null; }
    }

    public static bool Exists(string guid)
    {
        try { return Run("/list").Contains(guid, StringComparison.OrdinalIgnoreCase); }
        catch { return false; }
    }

    public static void SetActive(string guid)
    {
        var current = Active();
        if (current != null) Reg.RememberExtra("powerScheme", current);
        Run("/setactive " + guid);
        _cached = guid; _cachedAt = DateTime.Now;
    }
}
