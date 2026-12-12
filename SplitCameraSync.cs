using System;
using HarmonyLib;
using Microsoft.Xna.Framework;
using ProjectTower.character;
using ProjectTower.director;
using ProjectTower.gamestate;
using ProjectTower.player;

namespace SaS1SplitScreen
{
    /// <summary>
    ///     The co-op player camera can still be at its default position when the split first activates.
    ///     That makes the P2 half start at the map origin and then fly across the level.
    ///     When the split turns on, place an uninitialized or clearly misplaced P2 camera on the co-op character before the frame draws.
    /// </summary>
    [HarmonyPatch]
    internal static class SplitCameraSync
    {
        private static bool _wasSplit;
        private static bool _snapLogged;

        [HarmonyPatch(typeof(PlayerMgr), "Update")]
        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)]
        private static void PlayerMgr_Update_Postfix()
        {
            bool split = GameStateManager.splitScreenCoopMode && SplitScreenState.ModActive;
            if (split)
                SnapCoopCamera(!_wasSplit);
            _wasSplit = split;
        }

        private static void SnapCoopCamera(bool allowDistanceSnap)
        {
            try
            {
                Player p1 = SplitScreenState.MainPlayer;
                Player p2 = SplitScreenState.CoopPlayer;
                Character c2 = SplitScreenState.CoopCharacter;
                if (p2?.camMgr == null || c2 == null)
                    return;
                if (!NeedsSnap(p2.camMgr, c2, allowDistanceSnap))
                    return;

                p2.camMgr.scroll = c2.loc + new Vector2(0f, -100f);
                p2.camMgr.gScroll = p2.camMgr.scroll;
                if (p1?.camMgr != null)
                    p2.camMgr.zoom = p1.camMgr.zoom;
                if (!_snapLogged)
                {
                    _snapLogged = true;
                    Info("Placed the P2 camera at the co-op character for split screen.");
                }
            }
            catch (Exception ex)
            {
                Warn("P2 camera sync failed: " + ex.Message);
            }
        }

        private static bool NeedsSnap(CamMgr cam, Character c, bool allowDistanceSnap)
        {
            if (float.IsNaN(cam.scroll.X) || float.IsNaN(cam.scroll.Y) ||
                float.IsInfinity(cam.scroll.X) || float.IsInfinity(cam.scroll.Y))
                return true;
            if (cam.scroll == Vector2.Zero)
                return true;
            return allowDistanceSnap && Vector2.DistanceSquared(cam.scroll, c.loc) > 4000f * 4000f;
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
