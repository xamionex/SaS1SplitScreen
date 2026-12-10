using BepInEx.Configuration;

namespace SaS1SplitScreen
{
    internal static class GlobalSettings
    {
        private const string ModeScreenWidth = "Screen Width";
        internal const string ModeCustomDistance = "Custom Distance";

        internal static ConfigEntry<bool> SplitscreenEnabled;
        internal static ConfigEntry<bool> IndependentDoors;
        internal static ConfigEntry<bool> AutoDisableWhenClose;
        internal static ConfigEntry<bool> AutoDisableInBossFights;
        internal static ConfigEntry<string> AutoDisableDistanceMode;
        internal static ConfigEntry<int> AutoDisableCustomDistance;
        internal static ConfigEntry<bool> SoundSplit;

        internal static readonly string[] DistanceModes = { ModeScreenWidth, ModeCustomDistance };

        internal static void Bind(ConfigFile cfg)
        {
            const string section = "Split Screen";

            SplitscreenEnabled = cfg.Bind(section, "Enabled", true,
                "Enable the dormant split-screen co-op render path when local co-op starts.");

            IndependentDoors = cfg.Bind(section, "IndependentDoors", true,
                "When enabled, walking through a layer door moves only the triggering player. The other player stays where they are. Boss arena entry still pulls both players in.");

            AutoDisableWhenClose = cfg.Bind(section, "AutoDisableWhenClose", false,
                "Temporarily switches back to the normal shared screen while the players are close together, and splits again as soon as they move apart. Close is decided by AutoDisableDistanceMode. Players on different layers are never merged.");

            AutoDisableInBossFights = cfg.Bind(section, "AutoDisableInBossFights", true,
                "Temporarily switches back to the normal shared screen whenever the game takes over the camera: boss intros, arenas, focus shots, deaths, level-up messages and resting. Only happens while the players are close. Players who are far apart keep their own halves.");

            AutoDisableDistanceMode = cfg.Bind(section, "AutoDisableDistanceMode", ModeScreenWidth,
                new ConfigDescription(
                    "What counts as close for both auto-disable options. Screen Width: both players fit on a single screen. Custom Distance: the players are within AutoDisableCustomDistance meters of each other, and also fit on a single screen.",
                    new AcceptableValueList<string>(DistanceModes)));

            AutoDisableCustomDistance = cfg.Bind(section, "AutoDisableCustomDistance", 10,
                new ConfigDescription(
                    "Used when AutoDisableDistanceMode is Custom Distance. Straight-line distance between the two characters in meters. A meter is the height of a player divided by 1.8.",
                    new AcceptableValueRange<int>(1, 50)));

            SoundSplit = cfg.Bind(section, "SoundSplit", true,
                "When the view is split, pan 3D sounds relative to the nearer player instead of the midpoint between both players.");
        }
    }
}
