namespace RaikeRecoil;

/// <summary>
/// Built-in games and starting values. These are rough starting points for an
/// 8 ms tick at around 800 DPI and default sensitivity; everyone tunes from here.
/// </summary>
public static class Presets
{
    private static Game G(string name, string[] processes, params Profile[] profiles) =>
        new() { Name = name, Processes = processes, Profiles = profiles };

    private static Profile P(string name, double pull, double horiz = 0, int interval = 8, int delay = 0) =>
        Profile.Of(name, pull, horiz, interval, delay);

    public static Profile[] Generic() =>
        [P("Light", 1.5), P("Medium", 2.5), P("Heavy", 3.5), P("Extra heavy", 4.5)];

    public static List<Game> All() =>
    [
        G(Settings.General, [],
            P("Profile 1", 3.0), P("Profile 2", 3.0), P("Profile 3", 3.0), P("Profile 4", 3.0)),

        G("Rainbow Six Siege", ["RainbowSix", "RainbowSix_Vulkan", "RainbowSix_BE"],
            P("Assault rifle", 4.0), P("SMG", 3.2), P("LMG", 5.0), P("Pistol / shotgun", 2.0, 0, 8, 30)),

        G("Call of Duty", ["cod", "ModernWarfare", "BlackOps6", "cod24-cod"],
            P("Assault rifle", 2.6), P("SMG", 2.0), P("LMG", 3.2), P("Marksman", 1.5, 0, 8, 40)),

        G("Apex Legends", ["r5apex", "r5apex_dx12"],
            P("Assault rifle", 3.0), P("SMG", 2.6), P("LMG", 3.6), P("Marksman", 1.6, 0, 8, 40)),

        G("Valorant", ["VALORANT-Win64-Shipping"],
            P("Vandal", 2.2, 0, 8, 120), P("Phantom", 1.9, 0, 8, 100), P("Spectre", 1.5, 0, 8, 60), P("Odin", 2.6, 0, 8, 200)),

        G("Counter-Strike 2", ["cs2"],
            P("AK-47", 3.2, 0, 8, 60), P("M4", 2.6, 0, 8, 60), P("SMG", 2.0, 0, 8, 40), P("Negev / M249", 3.6, 0, 8, 80)),

        G("Fortnite", ["FortniteClient-Win64-Shipping"],
            P("Assault rifle", 1.6), P("SMG", 1.3), P("Minigun / LMG", 2.2), P("Pistol", 1.0, 0, 8, 30)),

        G("Rust", ["RustClient"],
            P("AK", 4.6), P("LR-300", 3.6), P("MP5", 3.0), P("Thompson / Custom", 2.6)),

        G("PUBG", ["TslGame"],
            P("Assault rifle", 4.0), P("SMG", 3.0), P("DMR", 3.0, 0, 8, 30), P("LMG", 4.6)),

        G("Escape from Tarkov", ["EscapeFromTarkov"],
            P("Assault rifle", 3.6), P("SMG", 2.6), P("Battle rifle", 4.4), P("Pistol", 1.6)),

        G("Battlefield 2042", ["BF2042"],
            P("Assault rifle", 2.8), P("SMG", 2.2), P("LMG", 3.4), P("Marksman", 1.6, 0, 8, 40)),

        G("Overwatch 2", ["Overwatch"], Generic()),
        G("The Finals", ["Discovery"], Generic()),
        G("Marvel Rivals", ["Marvel-Win64-Shipping"], Generic()),
        G("Roblox", ["RobloxPlayerBeta"], Generic()),
    ];
}
