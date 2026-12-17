using System.Text.Json;

namespace PurpleOS;

/// <summary>PurpleOS's own preferences (not the Windows settings it changes).</summary>
public sealed class AppSettings
{
    /// <summary>Auto (follows Windows), Clair or Sombre.</summary>
    public string Mode { get; set; } = "Auto";
    public string AccentHex { get; set; } = "#BF5AF2";
    /// <summary>Frosted-glass window (Windows 11 22H2+).</summary>
    public bool Glass { get; set; } = true;
    public bool Animations { get; set; } = true;
    public bool WelcomeShown { get; set; }

    // ---- PurpleOS desktop (Dock, menu bar) ----
    public bool DockEnabled { get; set; }
    public bool MenuBarEnabled { get; set; }
    public bool DockMagnify { get; set; } = true;
    /// <summary>Icon size in the Dock, in pixels (before magnification).</summary>
    public int DockSize { get; set; } = 52;
    /// <summary>Apps kept in the Dock (shortcuts or .exe). Null = start from the Windows taskbar pins.</summary>
    public List<string>? DockApps { get; set; }
    public bool HideTaskbar { get; set; } = true;
    /// <summary>Taskbar auto-hide state before PurpleOS changed it (-1 = untouched).</summary>
    public int TaskbarPrevState { get; set; } = -1;
    public bool ShellOffered { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool ShellActive => DockEnabled || MenuBarEnabled;

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PurpleOS", "settings.json");

    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), JsonOpts) ?? new AppSettings();
        }
        catch (Exception ex) { Log.Write("Settings load failed: " + ex.Message); }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, JsonOpts));
        }
        catch (Exception ex) { Log.Write("Settings save failed: " + ex.Message); }
    }
}
