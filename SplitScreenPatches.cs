using System;
using HarmonyLib;
using MapEdit;
using ProjectTower;
using ProjectTower.gamestate;
using ProjectTower.player;

namespace SaS1SplitScreen
{
    [HarmonyPatch]
    internal static class SplitScreenPatches
    {
        private static bool _restoreFullTargets;
        private static bool _lastEnabled;

        internal static void Init()
        {
            _lastEnabled = GlobalSettings.SplitscreenEnabled != null && GlobalSettings.SplitscreenEnabled.Value;
        }

        [HarmonyPatch(typeof(Game1), "SetCoopTargs")]
        [HarmonyPrefix]
        private static void SetCoopTargs_Prefix()
        {
            bool wantsSplit = SplitScreenState.SplitActive;
            bool wasSplit = GameStateManager.splitScreenCoopMode;
            _restoreFullTargets = wasSplit && !wantsSplit;
            GameStateManager.splitScreenCoopMode = wantsSplit;
        }

        [HarmonyPatch(typeof(Game1), "SetCoopTargs")]
        [HarmonyPostfix]
        private static void SetCoopTargs_Postfix()
        {
            if (!_restoreFullTargets)
                return;

            _restoreFullTargets = false;
            try
            {
                Game1.CreateTargs();
                ScrollManager.Init(Game1.graphics.GraphicsDevice, ScrollManager.screenSize);
            }
            catch (Exception ex)
            {
                SaS1SplitScreen.Instance?.Log.LogError("Failed to restore full-screen targets: " + ex);
            }
        }

        [HarmonyPatch(typeof(PlayerMgr), "Update")]
        [HarmonyPostfix]
        private static void PlayerMgr_Update_Postfix()
        {
            if (GlobalSettings.SplitscreenEnabled == null)
                return;

            bool enabled = GlobalSettings.SplitscreenEnabled.Value;
            if (_lastEnabled == enabled)
                return;

            _lastEnabled = enabled;
            if (GameStateManager.gameState == 1 && GameStateManager.coopPlayerIdx > -1)
                Game1.SetCoopTargs();
        }
    }
}
