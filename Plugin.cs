using System;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.NET.Common;
using HarmonyLib;

namespace SaS1SplitScreen
{
    [BepInPlugin(PluginInfo.PluginGuid, PluginInfo.PluginName, PluginInfo.PluginVersion)]
    [BepInDependency("amione.SaS1ModOptions", BepInDependency.DependencyFlags.SoftDependency)]
    public class SaS1SplitScreen : BasePlugin
    {
        internal static SaS1SplitScreen Instance;

        public override void Load()
        {
            Instance = this;

            GlobalSettings.Bind(Config);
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

            Log.LogInfo(PluginInfo.PluginName + " v" + PluginInfo.PluginVersion + " loaded.");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void TryRegisterModOptions()
        {
            SaS1ModOptions.SaS1ModOptions.RegisterConfig(GlobalSettings.SplitscreenEnabled, "Split Screen",
                "Display", "Enabled", 1);
            SaS1ModOptions.SaS1ModOptions.RegisterConfig(GlobalSettings.SoundSplit, "Split Screen",
                "Display", "Split Sound Panning", 2);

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
        }

        public override bool Unload()
        {
            HarmonyInstance.UnpatchSelf();
            return true;
        }
    }
}
