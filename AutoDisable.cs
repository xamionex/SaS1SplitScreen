using System;
using HarmonyLib;
using MapEdit;
using Microsoft.Xna.Framework;
using ProjectTower;
using ProjectTower.character;
using ProjectTower.gamestate;
using ProjectTower.hud;
using ProjectTower.map;
using ProjectTower.player;

namespace SaS1SplitScreen
{
    [HarmonyPatch]
    internal static class AutoDisable
    {
        private const float AutoFitX = 0.85f;
        private const float AutoFitY = 0.70f;
        private const float AutoEnterFactor = 0.9f;
        private const int AutoReleaseDelayMs = 500;
        private const float PlayerHeightMeters = 1.8f;
        private const float FallbackPlayerHeightUnits = 200f;

        private static bool _autoReleasing;
        private static int _autoReleaseStartTick;
        private static bool _autoScaleLogged;
        private static float _refScreenW;
        private static float _refScreenH;

        [HarmonyPatch(typeof(PlayerMgr), "Update")]
        [HarmonyPrefix]
        [HarmonyPriority(Priority.First)]
        private static void PlayerMgr_Update_Prefix()
        {
            try
            {
                UpdateAutoDisable();
            }
            catch (Exception ex)
            {
                SetAutoDisabled(false, "error");
                Warn("Auto-disable: " + ex.Message);
            }
        }

        private static void UpdateAutoDisable()
        {
            bool onClose = GlobalSettings.AutoDisableWhenClose != null && GlobalSettings.AutoDisableWhenClose.Value;
            bool onTakeover = GlobalSettings.AutoDisableInBossFights != null && GlobalSettings.AutoDisableInBossFights.Value;
            if (!(onClose || onTakeover) || !SplitScreenState.ModActive)
            {
                SetAutoDisabled(false, "disabled");
                return;
            }

            // Changing the render targets under an open menu would move the menu between frames.
            if (AnyInventoryOrModalActive())
                return;

            Player p1 = SplitScreenState.MainPlayer;
            Player p2 = SplitScreenState.CoopPlayer;
            Character c1 = SplitScreenState.MainCharacter;
            Character c2 = SplitScreenState.CoopCharacter;
            if (p1 == null || p2 == null || c1 == null || c2 == null)
            {
                SetAutoDisabled(false, "no second player");
                return;
            }

            if (p1.camMgr == null)
                return;

            float screenW = p1.camMgr.bR.X - p1.camMgr.tL.X;
            float screenH = p1.camMgr.bR.Y - p1.camMgr.tL.Y;
            if (screenW < 200f || screenH < 100f)
                return;

            // In split mode the camera bounds cover one half. Convert them to one full screen so both modes compare against the same visible width.
            if (ScrollManager.screenSize.X > 1f && ScrollManager.totalScreenSize.X > 1f)
                screenW *= ScrollManager.totalScreenSize.X / ScrollManager.screenSize.X;

            string takeover = CameraTakeover.GetReason();

            if (takeover == null && !_autoReleasing)
            {
                _refScreenW = screenW;
                _refScreenH = screenH;
            }
            else if (_refScreenW > 0f)
            {
                screenW = Math.Max(screenW, _refScreenW);
                screenH = Math.Max(screenH, _refScreenH);
            }

            float dx = Math.Abs(c1.loc.X - c2.loc.X);
            float dy = Math.Abs(c1.loc.Y - c2.loc.Y);
            float unitsPerMeter = UnitsPerMeter(c1, out float playerUnits);
            float distMeters = (float)Math.Sqrt(dx * dx + dy * dy) / unitsPerMeter;

            if (!_autoScaleLogged)
            {
                _autoScaleLogged = true;
                Info("Auto-disable scale: a player is " + playerUnits.ToString("0") + " units tall = " +
                     PlayerHeightMeters + " m, so 1 m = " + unitsPerMeter.ToString("0.0") +
                     " units; one screen is currently " + (screenW / unitsPerMeter).ToString("0.0") +
                     " m wide and " + (screenH / unitsPerMeter).ToString("0.0") + " m tall.");
            }

            bool sameLayer = CharCols.GetLayer(c1.loc + new Vector2(0f, -10f)) ==
                             CharCols.GetLayer(c2.loc + new Vector2(0f, -10f));
            bool custom = string.Equals(GlobalSettings.AutoDisableDistanceMode?.Value,
                GlobalSettings.ModeCustomDistance, StringComparison.OrdinalIgnoreCase);
            float limitMeters = custom ? GlobalSettings.AutoDisableCustomDistance?.Value ?? 10 : float.MaxValue;

            bool Within(float k)
            {
                return sameLayer
                       && dx <= screenW * AutoFitX * k
                       && dy <= screenH * AutoFitY * k
                       && distMeters <= limitMeters * k;
            }

            if (!onTakeover)
                takeover = null;

            if (!SplitScreenState.AutoDisabled)
            {
                if (!Within(AutoEnterFactor))
                    return;

                if (onClose)
                    SetAutoDisabled(true, "players are close (" + distMeters.ToString("0.0") + " m apart)");
                else if (takeover != null)
                    SetAutoDisabled(true, "game controls the camera: " + takeover);
                return;
            }

            // While the game owns the camera, keep the shared view even if the players drift
            // outside the fit test. Boss arenas have walls and a takeover camera should not flip
            // back to split in the middle of the fight or cutscene.
            if (onTakeover && takeover != null)
            {
                _autoReleasing = false;
                return;
            }

            if (!Within(1f))
            {
                SetAutoDisabled(false, sameLayer ? "players moved apart" : "players are on different layers");
                return;
            }

            if (onClose)
            {
                _autoReleasing = false;
                return;
            }

            int now = Environment.TickCount;
            if (!_autoReleasing)
            {
                _autoReleasing = true;
                _autoReleaseStartTick = now;
                return;
            }

            if (now - _autoReleaseStartTick >= AutoReleaseDelayMs)
                SetAutoDisabled(false, "the game gave the camera back");
        }

        private static bool AnyInventoryOrModalActive()
        {
            return InventoryOrModalActive(SplitScreenState.MainPlayer) ||
                   InventoryOrModalActive(SplitScreenState.CoopPlayer);
        }

        private static bool InventoryOrModalActive(Player p)
        {
            if (p == null)
                return false;

            // Covers the inventory, dialogs and the fast-travel window. Mod menus are not part of
            // the vanilla predicate, so keep the high-level check.
            if (p.CheckingInv())
                return true;

            return p.menuMgr != null && p.menuMgr.curLev >= 44;
        }

        private static void SetAutoDisabled(bool value, string reason)
        {
            _autoReleasing = false;
            if (SplitScreenState.AutoDisabled == value)
                return;

            SplitScreenState.AutoDisabled = value;
            Info(value
                ? "Auto-disabled split screen: " + reason + "."
                : "Split screen resumed: " + reason + ".");

            if (SplitScreenState.ModActive)
                Game1.SetCoopTargs();
        }

        private static float UnitsPerMeter(Character c, out float playerUnits)
        {
            playerUnits = FallbackPlayerHeightUnits;
            if (c != null && c.rects.height >= 60f)
                playerUnits = c.rects.height;
            return playerUnits / PlayerHeightMeters;
        }

        private static void Info(string message)
        {
            SaS1SplitScreen.Instance?.Log.LogInfo("[Split Screen] " + message);
        }

        private static void Warn(string message)
        {
            SaS1SplitScreen.Instance?.Log.LogWarning("[Split Screen] " + message);
        }
    }
}
