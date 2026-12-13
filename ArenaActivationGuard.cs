using System;
using System.Collections.Generic;
using HarmonyLib;
using MonsterEdit.monsters;
using ProjectTower.character;
using ProjectTower.map.triggers;
using ProjectTower.player;

namespace SaS1SplitScreen
{
    /// <summary>
    ///     The vanilla arena tracker normally activates a boss arena through either player's camera.
    ///     In split screen the co-op camera can be valid while the arena still ends up inactive, and
    ///     the boss trigger then never fires for P2 when P1 is far away. Keep a live boss arena active
    ///     while the co-op character is inside it.
    /// </summary>
    [HarmonyPatch]
    internal static class ArenaActivationGuard
    {
        private static readonly HashSet<Arena> Logged = new HashSet<Arena>();

        [HarmonyPatch(typeof(Arena), "Update")]
        [HarmonyPostfix]
        private static void Arena_Update_Postfix(Arena __instance)
        {
            if (__instance == null)
            {
                return;
            }

            ClearStaleBossSlots(__instance);

            if (!SplitScreenState.ModActive)
                return;

            Character c = SplitScreenState.CoopCharacter;
            if (c == null || !__instance.GetIntersect(c.loc))
                return;
            if (__instance.bossCount <= 0 || __instance.active)
                return;
            if (!HasLivingBoss(__instance))
                return;

            __instance.active = true;
            if (Logged.Add(__instance))
            {
                SaS1SplitScreen.Instance?.Log.LogInfo(
                    "[Split Screen] Activated a boss arena for the co-op player.");
            }
            else
            {
                SaS1SplitScreen.Instance?.Log.LogDebug(
                    "[Split Screen] Re-activated a boss arena for the co-op player.");
            }
        }

        /// <summary>
        /// Arena.Update leaves bossCharIdx alone when no matching character exists. Character slots are
        /// reused, so a stale index can point at a random enemy. Clear provably wrong slots so the
        /// camera never focuses a reused character. A dead boss that still owns its map slot is kept.
        /// </summary>
        private static void ClearStaleBossSlots(Arena arena)
        {
            if (arena.bossCharIdx == null || arena.bossMapIdx == null || CharMgr.character == null)
            {
                return;
            }

            int count = Math.Min(arena.bossCount, Math.Min(arena.bossCharIdx.Length, arena.bossMapIdx.Length));
            for (int i = 0; i < count; i++)
            {
                int idx = arena.bossCharIdx[i];
                if (idx < 0)
                {
                    continue;
                }
                if (idx >= CharMgr.character.Length)
                {
                    arena.bossCharIdx[i] = -1;
                    continue;
                }

                Character character = CharMgr.character[idx];
                if (character == null || !character.boss || character.mapIdx != arena.bossMapIdx[i])
                {
                    arena.bossCharIdx[i] = -1;
                }
            }
        }

        private static bool HasLivingBoss(Arena arena)
        {
            if (arena.bossCharIdx == null || CharMgr.character == null)
                return false;

            int count = Math.Min(arena.bossCount, arena.bossCharIdx.Length);
            for (int i = 0; i < count; i++)
            {
                int idx = arena.bossCharIdx[i];
                if (idx < 0 || idx >= CharMgr.character.Length)
                    continue;

                Character boss = CharMgr.character[idx];
                if (boss == null || !boss.exists || boss.hp <= 0f || !boss.boss)
                    continue;

                if (arena.bossMapIdx != null && i < arena.bossMapIdx.Length && boss.mapIdx != arena.bossMapIdx[i])
                    continue;

                if (arena.bossMonsterIdx != null && i < arena.bossMonsterIdx.Length
                    && arena.bossMonsterIdx[i] > -1 && boss.monsterIdx != arena.bossMonsterIdx[i])
                    continue;

                if (IsVanquishedAi(boss))
                    continue;

                if (IsBossFlagSet(arena, i))
                    continue;

                return true;
            }

            return false;
        }

        private static bool IsVanquishedAi(Character boss)
        {
            if (MonsterCatalog.catalog == null || boss.monsterIdx < 0 || boss.monsterIdx >= MonsterCatalog.catalog.Length)
                return false;
            MonsterDef def = MonsterCatalog.catalog[boss.monsterIdx];
            return def != null && def.ai == 32;
        }

        /// <summary>The vanquish handler stamps the arena's boss flags on the player when the boss dies.</summary>
        private static bool IsBossFlagSet(Arena arena, int index)
        {
            if (arena.bossFlag == null || index < 0 || index >= arena.bossFlag.Length)
                return false;
            string flag = arena.bossFlag[index];
            if (string.IsNullOrEmpty(flag))
                return false;

            Player main = SplitScreenState.MainPlayer;
            if (main != null && main.flags != null && main.flags.Contains(flag))
                return true;

            Player coop = SplitScreenState.CoopPlayer;
            return coop != null && coop.flags != null && coop.flags.Contains(flag);
        }
    }
}
