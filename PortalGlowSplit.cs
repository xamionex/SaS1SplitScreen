using System;
using System.Reflection;
using HarmonyLib;
using MapEdit;
using Microsoft.Xna.Framework;
using ProjectTower.map;
using ProjectTower.particles;
using ProjectTower.player;

namespace SaS1SplitScreen
{
    /// <summary>
    ///     The vanilla portal glow manager builds one list around the first active player and draws that same list in both split halves.
    ///     When the players are far apart, P2's half has no door glow because the list covers P1's area.
    ///     This patch keeps one list per player, fills the second list while the first is updated, and swaps the right list in before each half draws.
    /// </summary>
    [HarmonyPatch]
    internal static class PortalGlowSplit
    {
        private const int MaxGlows = 32;

        private static readonly Vector2[] Player1Glow = new Vector2[MaxGlows];
        private static readonly Vector2[] Player2Glow = new Vector2[MaxGlows];
        private static readonly int[] Player1Dir = new int[MaxGlows];
        private static readonly int[] Player2Dir = new int[MaxGlows];
        private static readonly Random Rng = new Random();
        private static readonly FieldInfo VecDirField = AccessTools.Field(typeof(PortalGlowMgr), "vecDir");
        private static readonly FieldInfo CanGlowField = AccessTools.Field(typeof(PortalGlowMgr), "canGlow");

        private static int _player1Count;
        private static int _player2Count;
        private static int _updatingSlot;
        private static bool _updatingCanGlow;
        private static bool _logged;
        private static bool _warned;

        [HarmonyPatch(typeof(PortalGlowMgr), "Update", typeof(Player))]
        [HarmonyPrefix]
        private static void Update_Prefix(PortalGlowMgr __instance, Player p)
        {
            _updatingSlot = 0;
            _updatingCanGlow = false;
            if (!SplitScreenState.SplitActive || p == null)
                return;

            try
            {
                if (p == SplitScreenState.MainPlayer)
                {
                    if (Swap(__instance, Player1Glow, Player1Dir, _player1Count))
                        _updatingSlot = 1;
                }
                else if (p == SplitScreenState.CoopPlayer)
                {
                    if (Swap(__instance, Player2Glow, Player2Dir, _player2Count))
                        _updatingSlot = 2;
                }

                if (_updatingSlot != 0 && CanGlowField != null)
                    _updatingCanGlow = (bool)CanGlowField.GetValue(__instance);
            }
            catch (Exception ex)
            {
                WarnOnce("Portal glow update prefix failed: " + ex.Message);
                _updatingSlot = 0;
            }
        }

        [HarmonyPatch(typeof(PortalGlowMgr), "Update", typeof(Player))]
        [HarmonyPostfix]
        private static void Update_Postfix(PortalGlowMgr __instance)
        {
            if (_updatingSlot == 0 || !SplitScreenState.SplitActive)
                return;

            try
            {
                if (_updatingSlot == 1)
                {
                    _player1Count = __instance.totalVecs;
                    Player p2 = SplitScreenState.CoopPlayer;
                    if (p2?.camMgr != null)
                        _player2Count = Collect(p2, Player2Glow, Player2Dir);
                    if (_updatingCanGlow)
                        SpawnSparks(Player2Glow, Player2Dir, _player2Count);
                }
                else
                {
                    _player2Count = __instance.totalVecs;
                    Player p1 = SplitScreenState.MainPlayer;
                    if (p1?.camMgr != null)
                        _player1Count = Collect(p1, Player1Glow, Player1Dir);
                    if (_updatingCanGlow)
                        SpawnSparks(Player1Glow, Player1Dir, _player1Count);
                }

                if (!_logged)
                {
                    _logged = true;
                    Info("Portal glow split lists active.");
                }
            }
            catch (Exception ex)
            {
                WarnOnce("Portal glow update postfix failed: " + ex.Message);
            }
        }

        [HarmonyPatch(typeof(PortalGlowMgr), "Draw")]
        [HarmonyPrefix]
        private static void Draw_Prefix(PortalGlowMgr __instance, Player p)
        {
            if (!SplitScreenState.SplitActive)
                return;

            try
            {
                if (p == SplitScreenState.MainPlayer)
                {
                    _player1Count = Collect(p, Player1Glow, Player1Dir);
                    Swap(__instance, Player1Glow, Player1Dir, _player1Count);
                }
                else if (p == SplitScreenState.CoopPlayer)
                {
                    _player2Count = Collect(p, Player2Glow, Player2Dir);
                    Swap(__instance, Player2Glow, Player2Dir, _player2Count);
                }
            }
            catch (Exception ex)
            {
                WarnOnce("Portal glow draw prefix failed: " + ex.Message);
            }
        }

        private static bool Swap(PortalGlowMgr mgr, Vector2[] vecs, int[] dirs, int count)
        {
            if (mgr == null)
                return false;
            if (VecDirField == null)
            {
                WarnOnce("Portal glow vecDir field not found, per-player glow stays vanilla.");
                return false;
            }
            mgr.glowVec = vecs;
            mgr.totalVecs = count;
            VecDirField.SetValue(mgr, dirs);
            return true;
        }

        private static int Collect(Player p, Vector2[] vecs, int[] dirs)
        {
            if (MapMgr.map?.col == null || p?.camMgr == null)
                return 0;

            Player mainPlayer = SplitScreenState.MainPlayer;
            if (mainPlayer?.camMgr != null && mainPlayer.camMgr.latestArenaIdx > -1)
                return 0;

            int centerX = (int)(p.camMgr.scroll.X / 64f);
            int centerY = (int)(p.camMgr.scroll.Y / 32f);
            int count = 0;
            for (int j = centerX - 14; j < centerX + 14; j++)
            {
                for (int k = centerY - 15; k < centerY + 15; k++)
                {
                    if (j <= 0 || k <= 0 || j >= MapMgr.map.xUnits - 2 || k >= MapMgr.map.yUnits - 1)
                        continue;

                    var left = MapMgr.map.col[j, k];
                    var right = MapMgr.map.col[j + 1, k];
                    if (left.col != 0 || right.col != 0)
                        continue;

                    bool leftIndoors = LayerTintCatalog.layerTintData[left.layer].indoors;
                    bool rightIndoors = LayerTintCatalog.layerTintData[right.layer].indoors;
                    if (leftIndoors == rightIndoors)
                        continue;

                    if (count >= MaxGlows)
                        return count;

                    vecs[count] = new Vector2((float)j * 64f + 64f, (float)k * 64f * 0.5f);
                    dirs[count] = leftIndoors ? -1 : 1;
                    count++;
                }
            }

            return count;
        }

        private static void SpawnSparks(Vector2[] vecs, int[] dirs, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var loc = vecs[i] + new Vector2(0f, (float)Rng.NextDouble() * 32f);
                float rotation = dirs[i] * 0.1f;
                ParticleManager.AddAdditiveParticle(26, loc, default(Vector2), 0f, rotation, -1, -1);
                ParticleManager.AddBackAdditiveParticle(26, loc, default(Vector2), 0f, rotation, -1, -1);
            }
        }

        private static void Info(string message)
        {
            SaS1SplitScreen.Instance?.Log.LogInfo("[Split Screen] " + message);
        }

        private static void WarnOnce(string message)
        {
            if (_warned)
                return;
            _warned = true;
            SaS1SplitScreen.Instance?.Log.LogWarning("[Split Screen] " + message);
        }
    }
}
