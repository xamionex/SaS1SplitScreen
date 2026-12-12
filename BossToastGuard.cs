using HarmonyLib;
using MapEdit;
using Microsoft.Xna.Framework;
using ProjectTower;
using ProjectTower.director;
using ProjectTower.gamestate;
using ProjectTower.player;

namespace SaS1SplitScreen
{
    /// <summary>
    ///     In split screen the two cameras share ScrollManager. BossToast.Set reads ScrollManager
    ///     for its origin, so a boss intro triggered from the co-op camera can start P1's intro from
    ///     the co-op scroll. Point ScrollManager at the target camera around the call, then restore
    ///     it. Also skip duplicate UpdateScroll calls in the same frame, because both cameras run
    ///     the cutscene scroll.
    /// </summary>
    [HarmonyPatch]
    internal static class BossToastGuard
    {
        private static Vector2 _savedScroll;
        private static float _savedZoom;
        private static bool _restoreScroll;
        private static int _frame;
        private static int _scrolledFrame = -1;

        [HarmonyPatch(typeof(Game1), "Update")]
        [HarmonyPrefix]
        private static void Game1_Update_Prefix()
        {
            _frame++;
        }

        [HarmonyPatch(typeof(BossToast), "Set")]
        [HarmonyPrefix]
        private static void Set_Prefix(CamMgr camMgr)
        {
            _restoreScroll = false;
            if (!GameStateManager.splitScreenCoopMode || camMgr == null)
                return;

            _savedScroll = ScrollManager.scroll;
            _savedZoom = ScrollManager.zoom;
            _restoreScroll = true;

            ScrollManager.scroll = camMgr.scroll;
            ScrollManager.zoom = camMgr.zoom;
        }

        [HarmonyPatch(typeof(BossToast), "Set")]
        [HarmonyFinalizer]
        private static void Set_Finalizer()
        {
            if (!_restoreScroll)
                return;

            _restoreScroll = false;
            ScrollManager.scroll = _savedScroll;
            ScrollManager.zoom = _savedZoom;
        }

        [HarmonyPatch(typeof(BossToast), "UpdateScroll")]
        [HarmonyPrefix]
        private static bool UpdateScroll_Prefix()
        {
            if (!GameStateManager.splitScreenCoopMode)
                return true;

            if (_scrolledFrame == _frame)
                return false;

            _scrolledFrame = _frame;
            return true;
        }
    }
}
