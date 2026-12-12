using HarmonyLib;
using ProjectTower.character;
using ProjectTower.map.triggers;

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
        [HarmonyPatch(typeof(Arena), "Update")]
        [HarmonyPostfix]
        private static void Arena_Update_Postfix(Arena __instance)
        {
            if (!SplitScreenState.ModActive || __instance == null)
                return;

            Character c = SplitScreenState.CoopCharacter;
            if (c == null || !__instance.GetIntersect(c.loc))
                return;
            if (__instance.bossCount <= 0 || __instance.active)
                return;
            if (!HasLivingBoss(__instance))
                return;

            __instance.active = true;
            SaS1SplitScreen.Instance?.Log.LogInfo(
                "[Split Screen] Activated a boss arena for the co-op player.");
        }

        private static bool HasLivingBoss(Arena arena)
        {
            if (arena.bossCharIdx == null || CharMgr.character == null)
                return false;

            for (int i = 0; i < arena.bossCount && i < arena.bossCharIdx.Length; i++)
            {
                int idx = arena.bossCharIdx[i];
                if (idx < 0 || idx >= CharMgr.character.Length)
                    continue;

                Character boss = CharMgr.character[idx];
                if (boss != null && boss.exists && boss.hp > 0f)
                    return true;
            }

            return false;
        }
    }
}
