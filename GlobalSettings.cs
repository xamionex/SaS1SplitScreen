using BepInEx.Configuration;

namespace SaS1SplitScreen
{
    internal static class GlobalSettings
    {
        private const string ModeScreenWidth = "Screen Width";
        internal const string ModeCustomDistance = "Custom Distance";

        internal static ConfigEntry<bool> SplitscreenEnabled;
        internal static ConfigEntry<bool> JoinFromMainMenu;
        internal static ConfigEntry<bool> IndependentDoors;
        internal static ConfigEntry<bool> AutoDisableWhenClose;
        internal static ConfigEntry<bool> AutoDisableInBossFights;
        internal static ConfigEntry<string> AutoDisableDistanceMode;
        internal static ConfigEntry<int> AutoDisableCustomDistance;
        internal static ConfigEntry<bool> SoundCentralized;
        internal static ConfigEntry<bool> SoundSplit;

        internal static readonly string[] DistanceModes = { ModeScreenWidth, ModeCustomDistance };

        internal static void Bind(ConfigFile cfg)
        {
            const string section = "Split Screen";

            SplitscreenEnabled = cfg.Bind(section, "Enabled", true,
                "Enable the dormant split-screen co-op render path when local co-op starts.");

            JoinFromMainMenu = cfg.Bind(section, "JoinFromMainMenu", true,
                "Player 2 can join from the main menu with a second controller and pick or create a character before the game starts. This skips the sellsword hire. Works with split rendering on or off.");

            IndependentDoors = cfg.Bind(section, "IndependentDoors", true,
                "When enabled, walking through a layer door moves only the triggering player. The other player stays where they are. Boss arena entry still pulls both players in.");

            AutoDisableWhenClose = cfg.Bind(section, "AutoDisableWhenClose", false,
                "Temporarily switches back to the normal shared screen while the players are close together, and splits again as soon as they move apart. Close is decided by AutoDisableDistanceMode. Players on different layers are never merged.");

            AutoDisableInBossFights = cfg.Bind(section, "AutoDisableInBossFights", true,
                "Temporarily switches back to the normal shared screen while the game takes over the camera: boss intros, arenas, focus shots, deaths and level-up messages. The shared view holds until the takeover ends, even if the players drift apart; boss arenas have walls. The merge still starts only while the players are close.");

            AutoDisableDistanceMode = cfg.Bind(section, "AutoDisableDistanceMode", ModeScreenWidth,
                new ConfigDescription(
                    "What counts as close for both auto-disable options. Screen Width: both players fit on a single screen. Custom Distance: the players are within AutoDisableCustomDistance meters of each other, and also fit on a single screen.",
                    new AcceptableValueList<string>(DistanceModes)));

            AutoDisableCustomDistance = cfg.Bind(section, "AutoDisableCustomDistance", 10,
                new ConfigDescription(
                    "Used when AutoDisableDistanceMode is Custom Distance. Straight-line distance between the two characters in meters. A meter is the height of a player divided by 1.8.",
                    new AcceptableValueRange<int>(1, 50)));

            SoundCentralized = cfg.Bind(section, "SoundCentralized", true,
                "When the view is split, play all 3D sounds centered for both players. Turn this off to use Split Sound Panning.");

            SoundSplit = cfg.Bind(section, "SoundSplit", true,
                "When Centered Audio is off, pan 3D sounds into the screen half of the nearer player (P1 left, P2 right). Positional sounds near the co-op player play regardless of the audio settings.");
        }
    }
}
