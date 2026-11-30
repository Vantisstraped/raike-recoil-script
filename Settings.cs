using System.IO;
using System.Text.Json;

namespace RaikeRecoil;

public sealed class Profile
{
    public double Pull { get; set; } = 3.0;
    public double Horizontal { get; set; } = 0.0;
    public int IntervalMs { get; set; } = 8;
    public int DelayMs { get; set; } = 0;
}

public sealed class Settings
{
    public int Slot { get; set; }
    public Profile[] Profiles { get; set; } = [new(), new(), new(), new()];
    public bool RequireRmb { get; set; }
    public bool VerticalOn { get; set; } = true;
    public bool HorizontalOn { get; set; } = true;
    public int ToggleVk { get; set; } = 0x75; // F6
    public bool Beep { get; set; } = true;
    public bool TopMost { get; set; }

    public Profile Current => Profiles[Math.Clamp(Slot, 0, Profiles.Length - 1)];

    public static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RaikeRecoil");
    public static string FilePath => Path.Combine(Dir, "settings.json");
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static Settings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath));
                if (s is not null)
                {
                    if (s.Profiles is not { Length: 4 } || s.Profiles.Any(p => p is null)) s.Profiles = [new(), new(), new(), new()];
                    s.Slot = Math.Clamp(s.Slot, 0, 3);
                    return s;
                }
            }
        }
        catch { /* corrupt file: fall back to defaults */ }
        return new Settings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(this, Json));
            File.Move(tmp, FilePath, overwrite: true);
        }
        catch { /* non-fatal */ }
    }
}
