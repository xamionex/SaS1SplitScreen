using HarmonyLib;
using Microsoft.Xna.Framework;
using ProjectTower.gamestate;
using ProjectTower.map;
using ProjectTower.player;

namespace SaS1SplitScreen
{
    /// <summary>
    ///     ReserveEntities.Update only tracks the main player's camera segment. In split screen the
    ///     co-op camera can move into a new segment while P1 stands still, so enemies and bosses
    ///     around P2 never leave the reserve and never spawn. Track both cameras and run the reserve
    ///     move when either segment changes.
    /// </summary>
    [HarmonyPatch]
    internal static class ReserveSync
    {
        [HarmonyPatch(typeof(ReserveEntities), "Update")]
        [HarmonyPrefix]
        private static bool Update_Prefix(ReserveEntities __instance)
        {
            if (GameStateManager.coopPlayerIdx <= -1 || !GameStateManager.splitScreenCoopMode)
                return true;

            Player p1 = GameStateManager.GetMainPlayer();
            Player p2 = SplitScreenState.CoopPlayer;
            if (p1?.camMgr == null || p2?.camMgr == null)
                return true;

            bool changed = UpdateSegment(__instance, 0, p1.camMgr.scroll);
            changed |= UpdateSegment(__instance, 1, p2.camMgr.scroll);

            if (changed)
            {
                __instance.MoveMapEntitiesToReserve();
                __instance.MoveReserveEntitiesToMap();
            }

            return false;
        }

        private static bool UpdateSegment(ReserveEntities entities, int index, Vector2 scroll)
        {
            if (entities.pSX == null || entities.pSY == null ||
                index < 0 || index >= entities.pSX.Length || index >= entities.pSY.Length)
                return false;

            int sx = (int)(scroll.X / 3200f);
            int sy = (int)(scroll.Y / 1600f);
            if (entities.pSX[index] == sx && entities.pSY[index] == sy)
                return false;

            entities.pSX[index] = sx;
            entities.pSY[index] = sy;
            return true;
        }
    }
}
