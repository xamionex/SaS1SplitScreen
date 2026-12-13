using System.IO;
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
        internal static ConfigEntry<bool> SellswordSanctuaries;
        internal static ConfigEntry<bool> MenuScalingEnabled;
        internal static ConfigEntry<float> MenuScale;
        internal static ConfigEntry<float> SkillTreeScale;
        internal static bool MenuScalingWasConfigured;
        internal static ConfigEntry<string> SyncProgress;
        internal static ConfigEntry<string> LootType;
        internal static ConfigEntry<string> SanctuarySync;
        internal static ConfigEntry<string> SaveOnLeave;

        internal const string ModeVanilla = "Vanilla";
        internal const string ModeMerge = "Merge";
        internal const string ModeReplace = "Replace";
        internal const string ModeShared = "Shared";
        internal const string ModePersonal = "Personal";
        internal const string LeaveOff = "Off";
        internal const string LeavePlayer1 = "Only Player 1";
        internal const string LeavePlayer2 = "Only Player 2";
        internal const string LeaveBoth = "Both Players";

        internal static readonly string[] ProgressModes = { ModeVanilla, ModeMerge, ModeReplace };
        internal static readonly string[] LootModes = { ModeVanilla, ModeShared, ModePersonal };
        internal static readonly string[] SanctuaryModes = { ModeVanilla, ModeMerge, ModeReplace };
        internal static readonly string[] LeaveModes = { LeaveOff, LeavePlayer1, LeavePlayer2, LeaveBoth };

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

            MenuScalingWasConfigured = HasKey(cfg, "MenuScalingEnabled");
            MenuScalingEnabled = cfg.Bind(section, "MenuScalingEnabled", false,
                "Shrink the in-game menus while the view is split. On by default at 720p or lower when the setting is first created, off at higher resolutions. The skill tree has its own scale.");

            MenuScale = cfg.Bind(section, "MenuScale", 0.85f,
                new ConfigDescription(
                    "Scale of the in-game menus except the skill tree while the view is split and Menu Scaling is on. 100% is the vanilla size.",
                    new AcceptableValueRange<float>(0.5f, 1f)));

            SellswordSanctuaries = cfg.Bind(section, "SellswordSanctuaries", true,
                "Let Player 2 use the sanctuary statue's options as a sellsword while local co-op is active. Off keeps the game's sellsword cannot alter sanctuaries message.");

            SkillTreeScale = cfg.Bind(section, "SkillTreeScale", 0.85f,
                new ConfigDescription(
                    "Skill tree scale while the view is split. 100% is the vanilla size.",
                    new AcceptableValueRange<float>(0.5f, 1f)));

            SyncProgress = cfg.Bind(section, "SyncProgress", ModeMerge,
                new ConfigDescription(
                    "How the host's world progress and checkpoint are copied into Player 2's save when local co-op saves. Vanilla keeps the stock sellsword save behavior. Merge keeps Player 2's own progress and adds the host's. Replace overwrites Player 2's world progress and checkpoint with the host's.",
                    new AcceptableValueList<string>(ProgressModes)));

            LootType = cfg.Bind(section, "LootType", ModeShared,
                new ConfigDescription(
                    "How chest, map and enemy pickups are handled when both players are local. Vanilla keeps the sellsword salt/shard replacement. Shared gives both players a copy of every pickup. Personal gives each player the item they pick; keys and brands are still shared.",
                    new AcceptableValueList<string>(LootModes)));

            SanctuarySync = cfg.Bind(section, "SanctuarySync", ModeMerge,
                new ConfigDescription(
                    "How the host's claimed sanctuaries, pilgrims and visit counts are copied into Player 2's save. Vanilla keeps Player 2's table. Merge keeps Player 2's own claims and adds the host's. Replace uses the host's table.",
                    new AcceptableValueList<string>(SanctuaryModes)));

            SaveOnLeave = cfg.Bind(section, "SaveOnLeave", LeaveBoth,
                new ConfigDescription(
                    "Which character saves are written when Player 2 leaves an in-game co-op session. The normal quit menu saves are handled by the game separately.",
                    new AcceptableValueList<string>(LeaveModes)));
        }

        private static bool HasKey(ConfigFile cfg, string key)
        {
            try
            {
                return cfg != null && !string.IsNullOrEmpty(cfg.ConfigFilePath)
                    && File.Exists(cfg.ConfigFilePath)
                    && File.ReadAllText(cfg.ConfigFilePath).Contains(key);
            }
            catch
            {
                return false;
            }
        }
    }
}
