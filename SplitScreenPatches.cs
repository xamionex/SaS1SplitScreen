using System;
using HarmonyLib;
using MapEdit;
using Microsoft.Xna.Framework;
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
                // The last split frame left the global camera on the co-op half. The menu and the
                // shared view use that global, so put it back on the main player before they draw.
                RestoreMainCamera();
            }
            catch (Exception ex)
            {
                SaS1SplitScreen.Instance?.Log.LogError("Failed to restore full-screen targets: " + ex);
            }
        }

        private static void RestoreMainCamera()
        {
            Player main = SplitScreenState.MainPlayer;
            if (main == null || main.camMgr == null)
                return;

            float zoom = main.camMgr.zoom;
            if (float.IsNaN(zoom) || float.IsInfinity(zoom) || Math.Abs(zoom) < 0.0001f)
                zoom = 1f;

            ScrollManager.scroll = main.camMgr.scroll;
            ScrollManager.zoom = zoom;
            ScrollManager.UpdateCannedValues();
            ScrollManager.tL = ScrollManager.GetRealLoc(Vector2.Zero, 1f);
            ScrollManager.bR = ScrollManager.GetRealLoc(ScrollManager.screenSize, 1f);
        }

        [HarmonyPatch(typeof(PlayerMgr), "Update")]
        [HarmonyPostfix]
        private static void PlayerMgr_Update_Postfix()
        {
            // Some paths (notably the Exit to Desktop countdown) can clear the co-op player without
            // turning the split off. Put the full-screen targets and camera back before the frame draws.
            if (GameStateManager.splitScreenCoopMode && GameStateManager.coopPlayerIdx < 0)
            {
                Game1.SetCoopTargs();
            }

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
