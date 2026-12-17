using System.Text.Json;
using Microsoft.Win32;

namespace PurpleOS;

/// <summary>
/// Every Windows setting PurpleOS changes goes through here. Before a value is changed for the first time,
/// its original state is saved, so "Tout restaurer" can put Windows back exactly as it was.
/// Only the current user's registry (HKCU) is touched: no admin rights needed.
/// </summary>
public static class Reg
{
    public sealed class Entry
    {
        public string Path { get; set; } = "";
        public string Name { get; set; } = "";
        public bool IsKey { get; set; }
        public bool Existed { get; set; }
        public string Kind { get; set; } = "";
        public string? Value { get; set; }
    }

    public sealed class Backup
    {
        public DateTime Created { get; set; } = DateTime.Now;
        public List<Entry> Values { get; set; } = new();
        public Dictionary<string, string> Extras { get; set; } = new();
    }

    private static Backup? _backup;
    private static readonly object Gate = new();
    private static string FilePath => System.IO.Path.Combine(Log.Dir, "sauvegarde-windows.json");
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    private static Backup Data
    {
        get
        {
            if (_backup != null) return _backup;
            try
            {
                // backup made by the app when it was still called "Purple"
                var old = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Purple", "sauvegarde-windows.json");
                if (!File.Exists(FilePath) && File.Exists(old))
                {
                    Directory.CreateDirectory(Log.Dir);
                    File.Copy(old, FilePath);
                }
                if (File.Exists(FilePath))
                    _backup = JsonSerializer.Deserialize<Backup>(File.ReadAllText(FilePath), JsonOpts);
            }
            catch (Exception ex) { Log.Write("Backup read: " + ex.Message); }
            return _backup ??= new Backup();
        }
    }

    private static void SaveBackup()
    {
        try
        {
            Directory.CreateDirectory(Log.Dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(Data, JsonOpts));
        }
        catch (Exception ex) { Log.Write("Backup write: " + ex.Message); }
    }

    public static bool HasBackup => Data.Values.Count > 0 || Data.Extras.Count > 0;
    public static int ChangeCount => Data.Values.Count + Data.Extras.Count;

    // ---------------- Read ----------------

    public static object? Get(string path, string name)
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(path);
            return k?.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        }
        catch { return null; }
    }

    public static int GetInt(string path, string name, int missing) => Get(path, name) switch
    {
        int i => i,
        string s when int.TryParse(s, out var i) => i,
        _ => missing,
    };

    public static string? GetString(string path, string name) => Get(path, name)?.ToString();

    public static bool KeyExists(string path)
    {
        try { using var k = Registry.CurrentUser.OpenSubKey(path); return k != null; }
        catch { return false; }
    }

    // ---------------- Write (with backup) ----------------

    public static void SetInt(string path, string name, int value) => Set(path, name, value, RegistryValueKind.DWord);
    public static void SetString(string path, string name, string value) => Set(path, name, value, RegistryValueKind.String);

    public static void Set(string path, string name, object value, RegistryValueKind kind)
    {
        Remember(path, name);
        using var k = Registry.CurrentUser.CreateSubKey(path, true);
        k.SetValue(name, value, kind);
    }

    public static void Delete(string path, string name)
    {
        Remember(path, name);
        using var k = Registry.CurrentUser.OpenSubKey(path, true);
        k?.DeleteValue(name, false);
    }

    /// <summary>Creates a key (with an empty default value). Restore deletes it if it did not exist.</summary>
    public static void CreateKey(string path)
    {
        RememberKey(path);
        using var k = Registry.CurrentUser.CreateSubKey(path, true);
        k.SetValue("", "", RegistryValueKind.String);
    }

    public static void DeleteKey(string path)
    {
        RememberKey(path);
        try { Registry.CurrentUser.DeleteSubKeyTree(path, false); } catch (Exception ex) { Log.Write("DeleteKey: " + ex.Message); }
    }

    /// <summary>Things that are not registry values (wallpaper, power plan…), saved once.</summary>
    public static void RememberExtra(string key, string value)
    {
        lock (Gate)
        {
            if (Data.Extras.ContainsKey(key)) return;
            Data.Extras[key] = value;
            SaveBackup();
        }
    }

    public static string? Extra(string key) => Data.Extras.TryGetValue(key, out var v) ? v : null;

    private static void Remember(string path, string name)
    {
        lock (Gate)
        {
            if (Data.Values.Any(e => !e.IsKey && e.Path.Equals(path, StringComparison.OrdinalIgnoreCase) && e.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) return;
            var e = new Entry { Path = path, Name = name };
            try
            {
                using var k = Registry.CurrentUser.OpenSubKey(path);
                var v = k?.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (v != null)
                {
                    e.Existed = true;
                    e.Kind = k!.GetValueKind(name).ToString();
                    e.Value = v switch
                    {
                        byte[] b => Convert.ToBase64String(b),
                        string[] arr => string.Join("\n", arr),
                        _ => Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture),
                    };
                }
            }
            catch (Exception ex) { Log.Write("Remember: " + ex.Message); }
            Data.Values.Add(e);
            SaveBackup();
        }
    }

    private static void RememberKey(string path)
    {
        lock (Gate)
        {
            if (Data.Values.Any(e => e.IsKey && e.Path.Equals(path, StringComparison.OrdinalIgnoreCase))) return;
            Data.Values.Add(new Entry { Path = path, IsKey = true, Existed = KeyExists(path) });
            SaveBackup();
        }
    }

    // ---------------- Restore ----------------

    /// <summary>Puts back every value PurpleOS changed. Returns the number of errors.</summary>
    public static int RestoreAll()
    {
        int errors = 0;
        lock (Gate)
        {
            foreach (var e in Data.Values.AsEnumerable().Reverse())
            {
                try
                {
                    if (e.IsKey)
                    {
                        // PurpleOS only creates keys; a key that existed before is left alone
                        if (!e.Existed) Registry.CurrentUser.DeleteSubKeyTree(e.Path, false);
                        continue;
                    }
                    if (!e.Existed)
                    {
                        using var k = Registry.CurrentUser.OpenSubKey(e.Path, true);
                        k?.DeleteValue(e.Name, false);
                        continue;
                    }
                    var kind = Enum.TryParse<RegistryValueKind>(e.Kind, out var kk) ? kk : RegistryValueKind.String;
                    object value = kind switch
                    {
                        RegistryValueKind.DWord => unchecked((int)Convert.ToInt64(e.Value, System.Globalization.CultureInfo.InvariantCulture)),
                        RegistryValueKind.QWord => Convert.ToInt64(e.Value, System.Globalization.CultureInfo.InvariantCulture),
                        RegistryValueKind.Binary => Convert.FromBase64String(e.Value ?? ""),
                        RegistryValueKind.MultiString => (e.Value ?? "").Split('\n'),
                        _ => e.Value ?? "",
                    };
                    using var key = Registry.CurrentUser.CreateSubKey(e.Path, true);
                    key.SetValue(e.Name, value, kind);
                }
                catch (Exception ex) { errors++; Log.Write($"Restore {e.Path}\\{e.Name}: {ex.Message}"); }
            }

            if (Data.Extras.TryGetValue("wallpaper", out var wp))
            {
                try { if (wp.Length == 0 || File.Exists(wp)) Native.SetWallpaper(wp); } catch { errors++; }
            }
            if (Data.Extras.TryGetValue("powerScheme", out var scheme))
            {
                try { Power.SetActive(scheme); } catch { errors++; }
            }
            _backup = new Backup();
            SaveBackup();
        }
        Native.ApplyMouseFromRegistry();
        Native.BroadcastAll();
        return errors;
    }
}
