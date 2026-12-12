using System;
using HarmonyLib;
using MapEdit;
using Microsoft.Xna.Framework;
using ProjectTower;
using ProjectTower.character;
using ProjectTower.director;
using ProjectTower.gamestate;
using ProjectTower.player;

namespace SaS1SplitScreen
{
    /// <summary>
    ///     The co-op player camera can still be at its default position when the split first activates.
    ///     That makes the P2 half start at the map origin and then fly across the level.
    ///     When the split turns on, place an uninitialized or clearly misplaced P2 camera on the co-op
    ///     character before the frame draws, and keep retrying until the co-op character exists.
    ///     After that, keep the co-op camera on player 1's zoom every frame, matching the single
    ///     shared zoom the SaS2 split uses for both halves.
    /// </summary>
    [HarmonyPatch]
    internal static class SplitCameraSync
    {
        private static bool _splitActive;
        private static bool _initialSnapDone;
        private static bool _snapLogged;

        [HarmonyPatch(typeof(PlayerMgr), "Update")]
        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)]
        private static void PlayerMgr_Update_Postfix()
        {
            bool split = GameStateManager.splitScreenCoopMode && SplitScreenState.ModActive;
            if (!split)
            {
                _splitActive = false;
                _initialSnapDone = false;
                return;
            }

            if (!_splitActive)
            {
                _splitActive = true;
                _initialSnapDone = false;
            }

            if (!_initialSnapDone && SnapCoopCamera())
                _initialSnapDone = true;

            // Both cameras have updated for this frame: player 2's zoom follows player 1's.
            ShareZoom();
        }

        [HarmonyPatch(typeof(Game1), "SetCoopTargs")]
        [HarmonyPostfix]
        private static void SetCoopTargs_Postfix()
        {
            if (!GameStateManager.splitScreenCoopMode || !SplitScreenState.ModActive)
                return;

            SnapCoopCamera();
        }

        private static bool SnapCoopCamera()
        {
            try
            {
                Player p1 = SplitScreenState.MainPlayer;
                Player p2 = SplitScreenState.CoopPlayer;
                Character c2 = SplitScreenState.CoopCharacter;
                if (p2?.camMgr == null || c2 == null)
                    return false;

                CamMgr cam = p2.camMgr;
                if (!NeedsSnap(cam, c2))
                    return true;

                cam.scroll = c2.loc + new Vector2(0f, -100f);
                cam.gScroll = cam.scroll;
                cam.zoom = PickZoom(p1?.camMgr, cam);

                ScrollManager.scroll = cam.scroll;
                ScrollManager.zoom = cam.zoom;
                ScrollManager.UpdateCannedValues();

                if (!_snapLogged)
                {
                    _snapLogged = true;
                    Info("Placed the P2 camera at the co-op character for split screen.");
                }

                return true;
            }
            catch (Exception ex)
            {
                Warn("P2 camera sync failed: " + ex.Message);
                return false;
            }
        }

        /// <summary>
        ///     SaS2 keeps the split zoom on player 1's camera, so both halves always zoom together.
        ///     The SaS1 draw path reads each half's own CamMgr.zoom, so the co-op camera has to be
        ///     brought back to player 1's value after its update every frame. Copying the zoom only
        ///     on the initial snap let the two cameras settle on different zoom levels.
        ///     A camera takeover already sets both cameras to the takeover zoom (CameraTakeover),
        ///     so leave those values alone until the takeover ends.
        /// </summary>
        private static void ShareZoom()
        {
            try
            {
                Player p1 = SplitScreenState.MainPlayer;
                Player p2 = SplitScreenState.CoopPlayer;
                if (p1?.camMgr == null || p2?.camMgr == null)
                    return;
                if (SplitScreenState.MainCharacter == null || SplitScreenState.CoopCharacter == null)
                    return;

                if (CameraTakeover.GetReason() == null && IsSaneZoom(p1.camMgr.zoom))
                    p2.camMgr.zoom = p1.camMgr.zoom;

                if (!IsSaneZoom(p2.camMgr.zoom))
                    return;

                // The draw pass copies the co-op camera's zoom into ScrollManager before drawing
                // the right half, and update-time effects read it too, so keep the global on the
                // finalized value.
                ScrollManager.zoom = p2.camMgr.zoom;
                ScrollManager.UpdateCannedValues();
            }
            catch (Exception ex)
            {
                Warn("Shared zoom sync failed: " + ex.Message);
            }
        }

        private static bool NeedsSnap(CamMgr cam, Character c)
        {
            if (float.IsNaN(cam.scroll.X) || float.IsNaN(cam.scroll.Y) ||
                float.IsInfinity(cam.scroll.X) || float.IsInfinity(cam.scroll.Y))
                return true;
            if (cam.scroll == Vector2.Zero)
                return true;
            if (!IsSaneZoom(cam.zoom))
                return true;
            return Vector2.DistanceSquared(cam.scroll, c.loc) > 500f * 500f;
        }

        private static float PickZoom(CamMgr mainCam, CamMgr coopCam)
        {
            float zoom = mainCam != null ? mainCam.zoom : 0f;
            if (!IsSaneZoom(zoom))
                zoom = coopCam.zoom;
            if (!IsSaneZoom(zoom))
                zoom = 1f;
            return zoom;
        }

        private static bool IsSaneZoom(float zoom)
        {
            return !float.IsNaN(zoom) && !float.IsInfinity(zoom) && Math.Abs(zoom) > 0.0001f;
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
