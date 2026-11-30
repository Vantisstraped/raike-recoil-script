using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RaikeRecoil;

public sealed class Profile
{
    public string Name { get; set; } = "Profile";
    public double Pull { get; set; } = 3.0;
    public double Horizontal { get; set; } = 0.0;
    public int IntervalMs { get; set; } = 8;
    public int DelayMs { get; set; } = 0;

    public static Profile Of(string name, double pull, double horizontal = 0, int interval = 8, int delay = 0) =>
        new() { Name = name, Pull = pull, Horizontal = horizontal, IntervalMs = interval, DelayMs = delay };
}

/// <summary>A game (matched by process name) with its own four profiles.</summary>
public sealed class Game
{
    public string Name { get; set; } = "";
    /// <summary>Process names without ".exe". Empty means "any app".</summary>
    public string[] Processes { get; set; } = [];
    public bool Custom { get; set; }
    public int Slot { get; set; }
    public Profile[] Profiles { get; set; } = [];

    [JsonIgnore] public Profile Current => Profiles[Math.Clamp(Slot, 0, Profiles.Length - 1)];
    [JsonIgnore] public bool IsAnyApp => Processes.Length == 0;

    public bool Matches(string process) =>
        Processes.Any(p => string.Equals(p, process, StringComparison.OrdinalIgnoreCase));
}

public sealed class Settings
{
    public const string General = "General";

    public List<Game> Games { get; set; } = [];
    public string SelectedGame { get; set; } = General;
    public bool OnlyInGames { get; set; } = true;
    public bool AutoSwitch { get; set; } = true;

    public bool RequireRmb { get; set; }
    public bool VerticalOn { get; set; } = true;
    public bool HorizontalOn { get; set; } = true;
    public int ToggleVk { get; set; } = 0x75; // F6
    public bool Beep { get; set; } = true;
    public bool TopMost { get; set; }

    // v1.1 stored a single profile set here; migrated into "General" on load.
    public Profile[]? Profiles { get; set; }
    public int? Slot { get; set; }

    [JsonIgnore] public Game Selected => Games.FirstOrDefault(g => g.Name == SelectedGame) ?? Games[0];
    [JsonIgnore] public Profile Current => Selected.Current;

    public static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RaikeRecoil");
    public static string FilePath => Path.Combine(Dir, "settings.json");
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static Settings Load()
    {
        Settings s;
        try
        {
            s = File.Exists(FilePath)
                ? JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings()
                : new Settings();
        }
        catch { s = new Settings(); }
        s.Normalize();
        return s;
    }

    private void Normalize()
    {
        Games ??= [];
        Games.RemoveAll(g => g is null || string.IsNullOrWhiteSpace(g.Name));

        // Add any built-in game that isn't saved yet (new presets arrive with updates).
        foreach (var preset in Presets.All())
            if (!Games.Any(g => g.Name == preset.Name))
                Games.Add(preset);

        foreach (var g in Games)
        {
            if (g.Profiles is not { Length: 4 } || g.Profiles.Any(p => p is null))
                g.Profiles = Presets.Generic();
            g.Processes ??= [];
            g.Slot = Math.Clamp(g.Slot, 0, 3);
        }

        // Keep General first, built-ins in preset order, custom games last.
        var order = Presets.All().Select(p => p.Name).ToList();
        Games = Games.OrderBy(g => g.Custom ? int.MaxValue : order.IndexOf(g.Name)).ToList();

        if (Profiles is { Length: 4 } legacy && legacy.All(p => p is not null))
        {
            var general = Games.First(g => g.Name == General);
            for (int i = 0; i < 4; i++) legacy[i].Name = $"Profile {i + 1}";
            general.Profiles = legacy;
            general.Slot = Math.Clamp(Slot ?? 0, 0, 3);
        }
        Profiles = null;
        Slot = null;

        if (!Games.Any(g => g.Name == SelectedGame)) SelectedGame = General;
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
