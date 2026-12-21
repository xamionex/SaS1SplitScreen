using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Timers;
using BepInEx;
using BepInEx.NET.Common;
using HarmonyLib;
using ProjectTower;
using ProjectTower.audio;
using ProjectTower.character.update;
using ProjectTower.director;
using ProjectTower.game;
using ProjectTower.hud;
using ProjectTower.map;
using ProjectTower.menu;
using ProjectTower.menu.levels;
using ProjectTower.menu.levels.createCharacter;
using ProjectTower.map.pickups;
using ProjectTower.map.triggers;
using ProjectTower.player;
using ProjectTower.storage;

namespace SaS1SplitScreen
{
    [BepInPlugin(PluginInfo.PluginGuid, PluginInfo.PluginName, PluginInfo.PluginVersion)]
    [BepInDependency("amione.SaS1ModOptions", BepInDependency.DependencyFlags.SoftDependency)]
    public class SaS1SplitScreen : BasePlugin
    {
        internal static SaS1SplitScreen Instance;

        private FileSystemWatcher _configWatcher;
        private Timer _debounceTimer;

        public override void Load()
        {
            Instance = this;

            GlobalSettings.Bind(Config);
            StartConfigWatcher();
            SplitScreenPatches.Init();

            var modOptionsType = Type.GetType("SaS1ModOptions.SaS1ModOptions, amione.SaS1ModOptions");
            if (modOptionsType != null)
            {
                TryRegisterModOptions();
                Log.LogInfo("Registered configs with SaS1ModOptions.");
            }
            else
            {
                Log.LogInfo("SaS1ModOptions not present, config file only.");
            }

            HarmonyInstance.PatchAll();
            VerifyPatch(typeof(GameDraw), "DrawGame", "finalizer");
            VerifyPatch(typeof(Game1), "CreateTargs", "prefix");
            VerifyPatch(typeof(Game1), "Draw", "finalizer");
            VerifyPatch(typeof(PlayerMgr), "MoveCoopCharToMainChar", "prefix");
            VerifyPatch(typeof(PlayerMgr), "CloseCoopPlayers", "prefix");
            VerifyPatch(typeof(PlayerMgr), "CloseCoopPlayers", "finalizer");
            VerifyPatch(typeof(CharMovement), "Move", "transpiler");
            VerifyPatch(typeof(CamMgr), "Update", "prefix");
            VerifyPatch(typeof(CamMgr), "Update", "finalizer");
            VerifyPatch(typeof(PlayerMgr), "Update", "prefix");
            VerifyPatch(typeof(PlayerMgr), "Update", "postfix");
            VerifyPatch(typeof(Sound), "Update", "postfix");
            VerifyPatch(typeof(Sound), "Play3DSound", "transpiler");
            VerifyPatch(typeof(PortalGlowMgr), "Draw", "prefix");
            VerifyPatch(typeof(PlayerDraw), "Draw", "transpiler");
            VerifyPatch(typeof(MenuMgr), "Update", "prefix");
            VerifyPatch(typeof(MenuMgr), "Update", "postfix");
            VerifyPatch(typeof(MenuMgr), "Draw", "prefix");
            VerifyPatch(typeof(PlayerInv), "Draw", "prefix");
            VerifyPatch(typeof(PlayerDialog), "Draw", "prefix");
            VerifyPatch(typeof(HUD), "AddModalDialog", "prefix");
            VerifyPatch(typeof(HUD), "DrawModalDialog", "prefix");
            VerifyPatch(typeof(HUD), "DrawModalDialog", "postfix");
            VerifyPatch(typeof(GameDraw), "DrawMenu", "prefix");
            VerifyPatch(typeof(GameDraw), "DrawMenu", "postfix");
            VerifyPatch(typeof(GameUpdate), "Update", "prefix");
            VerifyPatch(typeof(GameUpdate), "Update", "postfix");
            VerifyPatch(typeof(Player), "WriteCharSave", "postfix");
            VerifyPatch(typeof(StorageJob), "Init", "postfix");
            VerifyPatch(typeof(Player), "Deactivate", "prefix");
            VerifyPatch(typeof(Pickup), "AddToInv", "prefix");
            VerifyPatch(typeof(Pickup), "AddToInv", "postfix");
            VerifyPatch(typeof(Pickup), "CheckIsShared", "postfix");
            VerifyPatch(typeof(Arena), "Update", "postfix");
            VerifyPatch(typeof(Main), "Select", "prefix");
            VerifyPatch(typeof(Main), "Cancel", "prefix");
            VerifyPatch(typeof(CharListLevel), "Select", "prefix");
            VerifyPatch(typeof(CharListLevel), "Cancel", "postfix");
            VerifyPatch(typeof(VentureForth), "Select", "prefix");
            VerifyPatch(typeof(VentureForth), "Cancel", "postfix");
            VerifyPatch(typeof(CreateCharacter), "Select", "prefix");
            VerifyPatch(typeof(PressStart), "Select", "prefix");
            VerifyPatch(typeof(PressStart), "Select", "postfix");
            VerifyPatch(typeof(SelectName), "SelectedUpdate", "prefix");
            VerifyPatch(typeof(SelectName), "SelectedDraw", "prefix");
            VerifyPatch(typeof(SelectName), "Select", "prefix");
            VerifyPatch(typeof(SelectName), "Cancel", "prefix");

            Log.LogInfo(PluginInfo.PluginName + " v" + PluginInfo.PluginVersion + " loaded.");
        }

        private void StartConfigWatcher()
        {
            var configDirectory = Path.GetDirectoryName(Config.ConfigFilePath);
            var configFileName = Path.GetFileName(Config.ConfigFilePath);
            if (string.IsNullOrEmpty(configDirectory) || string.IsNullOrEmpty(configFileName))
                return;

            _configWatcher = new FileSystemWatcher(configDirectory, configFileName)
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size,
                EnableRaisingEvents = true
            };
            _configWatcher.Changed += OnConfigFileChanged;

            _debounceTimer = new Timer(1000.0) { AutoReset = false };
            _debounceTimer.Elapsed += OnConfigReload;
        }

        private void OnConfigFileChanged(object sender, FileSystemEventArgs e)
        {
            if (_debounceTimer == null)
                return;

            _debounceTimer.Stop();
            _debounceTimer.Start();
        }

        private void OnConfigReload(object sender, ElapsedEventArgs e)
        {
            try
            {
                Config.Reload();
                Log.LogInfo("Configuration reloaded.");
            }
            catch (Exception ex)
            {
                Log.LogError("Configuration reload failed: " + ex);
            }
        }

        private void VerifyPatch(Type type, string methodName, string kind)
        {
            MethodBase method = AccessTools.Method(type, methodName);
            Patches info = method == null ? null : Harmony.GetPatchInfo(method);
            int count = 0;
            if (info != null)
            {
                switch (kind)
                {
                    case "prefix":
                        count = info.Prefixes.Count(p => p.owner == HarmonyInstance.Id);
                        break;
                    case "postfix":
                        count = info.Postfixes.Count(p => p.owner == HarmonyInstance.Id);
                        break;
                    case "finalizer":
                        count = info.Finalizers.Count(p => p.owner == HarmonyInstance.Id);
                        break;
                    case "transpiler":
                        count = info.Transpilers.Count(p => p.owner == HarmonyInstance.Id);
                        break;
                }
            }

            if (count > 0)
                Log.LogInfo("[Split Screen] " + type.Name + "." + methodName + " " + kind + " active.");
            else
                Log.LogWarning("[Split Screen] " + type.Name + "." + methodName + " " + kind + " NOT active.");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void TryRegisterModOptions()
        {
            SaS1ModOptions.SaS1ModOptions.RegisterConfig(GlobalSettings.SplitscreenEnabled, "Split Screen",
                "Display", "Enabled", 1);
            SaS1ModOptions.SaS1ModOptions.RegisterConfig(GlobalSettings.JoinFromMainMenu, "Split Screen",
                "Display", "Player 2 Joins From Main Menu", 4);
            SaS1ModOptions.SaS1ModOptions.RegisterConfig(GlobalSettings.ControllerJoinsAsPlayer2, "Split Screen",
                "Display", "First Controller Can Be Player 2", 5);
            SaS1ModOptions.SaS1ModOptions.RegisterConfig(GlobalSettings.MenuScalingEnabled, "Split Screen",
                "Display", "Menu Scaling", 6);
            SaS1ModOptions.SaS1ModOptions.RegisterConfig(GlobalSettings.MenuScale, "Split Screen",
                "Display", "Scaling of Menus", 7, false, null, true);
            SaS1ModOptions.SaS1ModOptions.RegisterConfig(GlobalSettings.SkillTreeScale, "Split Screen",
                "Display", "Skill Tree Scale", 8, false, null, true);
            SaS1ModOptions.SaS1ModOptions.RegisterConfig(GlobalSettings.SoundCentralized, "Split Screen",
                "Display", "Centralized Audio", 2);
            SaS1ModOptions.SaS1ModOptions.RegisterConfig(GlobalSettings.SoundSplit, "Split Screen",
                "Display", "Split Sound Panning", 3);

            SaS1ModOptions.SaS1ModOptions.RegisterConfig(GlobalSettings.IndependentDoors, "Split Screen",
                "Auto-Disable", "Allow P1/2 to travel through doors independently", 1);
            SaS1ModOptions.SaS1ModOptions.RegisterConfig(GlobalSettings.AutoDisableWhenClose, "Split Screen",
                "Auto-Disable", "Auto-Disable When Players Are Close", 2);
            SaS1ModOptions.SaS1ModOptions.RegisterConfig(GlobalSettings.AutoDisableInBossFights, "Split Screen",
                "Auto-Disable", "Auto-Disable in Boss-esque Fights", 3);
            SaS1ModOptions.SaS1ModOptions.RegisterConfig(GlobalSettings.AutoDisableDistanceMode, "Split Screen",
                "Auto-Disable", "Auto-Disable Distance", 4, false, GlobalSettings.DistanceModes);
            SaS1ModOptions.SaS1ModOptions.RegisterConfig(GlobalSettings.AutoDisableCustomDistance, "Split Screen",
                "Auto-Disable", "Custom Distance (meters)", 5);

            SaS1ModOptions.SaS1ModOptions.RegisterConfig(GlobalSettings.SellswordSanctuaries, "Split Screen",
                "Co-op", "Sellsword Can Alter Sanctuaries", 1);

            SaS1ModOptions.SaS1ModOptions.RegisterConfig(GlobalSettings.SyncProgress, "Split Screen",
                "Co-op Progress", "Sync Progress", 1, false, GlobalSettings.ProgressModes);
            SaS1ModOptions.SaS1ModOptions.RegisterConfig(GlobalSettings.LootType, "Split Screen",
                "Co-op Progress", "Loot Type", 2, false, GlobalSettings.LootModes);
            SaS1ModOptions.SaS1ModOptions.RegisterConfig(GlobalSettings.SanctuarySync, "Split Screen",
                "Co-op Progress", "Sanctuary Sync", 3, false, GlobalSettings.SanctuaryModes);
        }

        public override bool Unload()
        {
            if (_configWatcher != null)
            {
                _configWatcher.Dispose();
                _configWatcher = null;
            }

            if (_debounceTimer != null)
            {
                _debounceTimer.Dispose();
                _debounceTimer = null;
            }

            HarmonyInstance.UnpatchSelf();
            return true;
        }
    }
}
