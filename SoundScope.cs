using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Microsoft.Xna.Framework;
using ProjectTower.audio;
using ProjectTower.character;
using ProjectTower.director;
using ProjectTower.player;

namespace SaS1SplitScreen
{
    /// <summary>
    ///     Makes the vanilla positional sound gate aware of both players.
    ///     The game drops range 0 sounds whose map layer differs from the main player's layer, so a co-op player on another layer loses footsteps, hits, pickups, doors and ambient sounds.
    ///     Independent doors are the usual way to get there.
    ///     The pan helper also places each player's sounds in their half of the split screen instead of centering them on the nearest player.
    /// </summary>
    [HarmonyPatch]
    internal static class SoundScope
    {
        private static bool _p2LayerLogged;

        [HarmonyPatch(typeof(Sound), "Play3DSound")]
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Play3DSound_Transpiler(
            IEnumerable<CodeInstruction> instructions)
        {
            var original = new List<CodeInstruction>(instructions);
            try
            {
                var codes = new List<CodeInstruction>(original);
                MethodInfo getLayer = AccessTools.Method(typeof(CharCols), "GetLayer");
                MethodInfo helper = AccessTools.Method(typeof(SoundScope), nameof(LayerForSound));
                if (getLayer == null || helper == null)
                {
                    Warn("Sound layer helper not found, split sound stays vanilla.");
                    return original;
                }

                for (int i = 0; i < codes.Count; i++)
                {
                    if ((codes[i].opcode != OpCodes.Call && codes[i].opcode != OpCodes.Callvirt) ||
                        !Equals(codes[i].operand, getLayer))
                        continue;

                    codes[i] = new CodeInstruction(OpCodes.Call, helper)
                    {
                        labels = codes[i].labels,
                        blocks = codes[i].blocks
                    };
                    Info("Split sound layer transpiler applied.");
                    return codes;
                }

                Warn("Play3DSound layer check not found, split sound stays vanilla.");
                return original;
            }
            catch (Exception ex)
            {
                Warn("Split sound transpiler failed: " + ex.Message);
                return original;
            }
        }

        /// <summary>
        ///     Returns the main player's layer when the sound is on the co-op player's layer, so the vanilla main-player-only layer check lets the sound through.
        ///     Other layers stay vanilla.
        /// </summary>
        internal static int LayerForSound(Vector2 loc)
        {
            int layer = CharCols.GetLayer(loc);
            if (!SplitScreenState.SplitActive)
                return layer;

            Player p1 = SplitScreenState.MainPlayer;
            Player p2 = SplitScreenState.CoopPlayer;
            if (p1?.camMgr == null || p2?.camMgr == null)
                return layer;

            int p1Layer = p1.camMgr.curLayer;
            int p2Layer = p2.camMgr.curLayer;
            if (layer != p2Layer || layer == p1Layer)
                return layer;

            if (!_p2LayerLogged)
            {
                _p2LayerLogged = true;
                Info("Split sound: P2 layer " + layer + " is audible while P1 is on layer " + p1Layer + ".");
            }

            return p1Layer;
        }

        /// <summary>
        ///     Pans a sound into the half of the player it belongs to.
        ///     P1 owns the left half (-1 to 0) and P2 the right half (0 to 1), matching the left/right split composite.
        /// </summary>
        internal static float PanFor(Vector2 loc)
        {
            if (float.IsNaN(loc.X) || float.IsNaN(loc.Y) ||
                float.IsInfinity(loc.X) || float.IsInfinity(loc.Y))
                return 0f;

            Player p1 = SplitScreenState.MainPlayer;
            Player p2 = SplitScreenState.CoopPlayer;
            if (p1?.camMgr == null || p2?.camMgr == null)
                return 0f;

            bool p2Owner;
            int layer = CharCols.GetLayer(loc + new Vector2(0f, -16f));
            int p1Layer = p1.camMgr.curLayer;
            int p2Layer = p2.camMgr.curLayer;
            if (layer == p2Layer && layer != p1Layer)
            {
                p2Owner = true;
            }
            else if (layer == p1Layer && layer != p2Layer)
            {
                p2Owner = false;
            }
            else
            {
                p2Owner = Math.Abs(loc.X - p2.camMgr.scroll.X) < Math.Abs(loc.X - p1.camMgr.scroll.X);
            }

            CamMgr owner = p2Owner ? p2.camMgr : p1.camMgr;
            if (float.IsNaN(owner.scroll.X) || float.IsInfinity(owner.scroll.X))
                return 0f;

            float halfWidth = (owner.bR.X - owner.tL.X) * 0.5f;
            if (float.IsNaN(halfWidth) || float.IsInfinity(halfWidth) || halfWidth < 32f)
                halfWidth = 640f;

            float n = (loc.X - owner.scroll.X) / halfWidth;
            if (float.IsNaN(n) || float.IsInfinity(n))
                return 0f;
            if (n > 1f)
                n = 1f;
            if (n < -1f)
                n = -1f;

            float pan = p2Owner ? 0.5f + n * 0.5f : -0.5f + n * 0.5f;
            if (float.IsNaN(pan) || float.IsInfinity(pan))
                return 0f;
            if (pan > 1f)
                pan = 1f;
            if (pan < -1f)
                pan = -1f;
            return pan;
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
