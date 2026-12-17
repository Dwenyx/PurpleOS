using System.Management;

namespace PurpleOS;

/// <summary>Screen brightness of laptops (WMI). Desktop monitors usually do not support it.</summary>
public static class Brightness
{
    /// <summary>0..100, or -1 when this screen cannot be dimmed by Windows.</summary>
    public static int Get()
    {
        try
        {
            using var s = new ManagementObjectSearcher(@"root\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness");
            foreach (ManagementObject o in s.Get()) return Convert.ToInt32(o["CurrentBrightness"]);
        }
        catch { }
        return -1;
    }

    public static void Set(int percent)
    {
        try
        {
            using var s = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM WmiMonitorBrightnessMethods");
            foreach (ManagementObject o in s.Get())
            {
                o.InvokeMethod("WmiSetBrightness", new object[] { 1u, (byte)Math.Clamp(percent, 0, 100) });
                break;
            }
        }
        catch (Exception ex) { Log.Write("Brightness: " + ex.Message); }
    }
}
