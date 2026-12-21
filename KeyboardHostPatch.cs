using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using ProjectTower.game;
using ProjectTower.gamestate;
using ProjectTower.menu.levels;
using ProjectTower.player;

namespace SaS1SplitScreen
{
    /// <summary>
    /// Pressing Space or Enter at Press Start gives Player 1 the first controller as well, so with one controller nobody can join from the main menu.
    /// When Player 1 starts with the keyboard or mouse, Player 1 holds an unconnected controller slot instead, and gets the first controller back whenever no co-op player is in the game.
    /// </summary>
    [HarmonyPatch]
    internal static class KeyboardHostPatch
    {
        private static int _heldSlot = -1;
        private static int _originalPad = -1;

        internal static bool Enabled =>
            GlobalSettings.ControllerJoinsAsPlayer2 != null && GlobalSettings.ControllerJoinsAsPlayer2.Value && MenuCoopJoin.Enabled;

        [HarmonyPatch(typeof(PressStart), "Select")]
        [HarmonyPrefix]
        private static void PressStart_Select_Prefix(out bool __state)
        {
            _heldSlot = -1;
            __state = GameRefs.GetAcceptGamepadIdx != null && GameRefs.GetAcceptGamepadIdx(false) < 0;
        }

        [HarmonyPatch(typeof(PressStart), "Select")]
        [HarmonyPostfix]
        private static void PressStart_Select_Postfix(Player p, bool __state)
        {
            if (!__state || !Enabled || p == null || p.gamepadIdx < 0)
            {
                return;
            }
            int slot = FindUnconnectedSlot();
            if (slot < 0)
            {
                return;
            }
            _originalPad = p.gamepadIdx;
            _heldSlot = slot;
            p.gamepadIdx = slot;
            SaS1SplitScreen.Instance?.Log.LogInfo("[Menu Co-op] Player 1 started with the keyboard, so controller " + _originalPad + " can join as Player 2.");
        }

        [HarmonyPatch(typeof(GameUpdate), "Update")]
        [HarmonyPostfix]
        private static void GameUpdate_Update_Postfix()
        {
            if (_heldSlot < 0 || GameStateManager.gameState != 1 || MenuCoopJoin.P2InMenu || MenuCoopJoin.Starting ||
                GameStateManager.coopPlayerIdx > -1)
            {
                return;
            }
            Player main = MenuCoopJoin.MainPlayer;
            if (main != null && main.gamepadIdx == _heldSlot)
            {
                main.gamepadIdx = _originalPad;
            }
            _heldSlot = -1;
        }

        /// <summary>Returns -1 when no controller is connected, because then there is nothing to keep free, or when every slot is taken.</summary>
        private static int FindUnconnectedSlot()
        {
            int free = -1;
            bool anyConnected = false;
            for (int i = 0; i < 4; i++)
            {
                if (GamePad.GetState((PlayerIndex)i).IsConnected)
                {
                    anyConnected = true;
                }
                else
                {
                    free = i;
                }
            }
            return anyConnected ? free : -1;
        }
    }
}
