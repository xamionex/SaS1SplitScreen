using System;
using System.Reflection;
using DialogEdit;
using HarmonyLib;
using MapEdit;
using Microsoft.Xna.Framework;
using ProjectTower.character;
using ProjectTower.gamestate;
using ProjectTower.hud;
using ProjectTower.player;
using ProjectTower.player.dialog;
using ProjectTower.player.dialog.levels;

namespace SaS1SplitScreen
{
    /// <summary>
    /// Co-op modal handling. The sanctuary statue normally refuses the sellsword, so open the statue
    /// menu directly for Player 2 instead. Modal dialogs are centered on the full screen and the game
    /// shifts owner dialogs into a half, so draw them against the total screen size while split.
    /// </summary>
    [HarmonyPatch]
    internal static class CoopModalDialogs
    {
        private static readonly MethodInfo DoStatueStuff =
            AccessTools.Method(typeof(IconMain), "DoStatueStuff", new[] { typeof(Character), typeof(Player) });

        [HarmonyPatch(typeof(HUD), "AddModalDialog")]
        [HarmonyPrefix]
        private static bool AddModalDialog_Prefix(int owner, string title, string text)
        {
            try
            {
                if (GameStateManager.coopPlayerIdx < 0 || !SplitScreenState.SplitActive)
                {
                    return true;
                }
                if (GlobalSettings.SellswordSanctuaries == null || !GlobalSettings.SellswordSanctuaries.Value)
                {
                    return true;
                }
                if (PlayerMgr.player == null || owner < 0 || owner >= PlayerMgr.player.Length)
                {
                    return true;
                }

                Player p = PlayerMgr.player[owner];
                if (p == null || p.ID != GameStateManager.coopPlayerIdx)
                {
                    return true;
                }
                if (title != LocStrings.GetLocStr(460) || text != LocStrings.GetLocStr(1028))
                {
                    return true;
                }

                IconMain iconMain = FindIconMain(p);
                if (iconMain == null)
                {
                    return Warn("the sanctuary menu is not open");
                }

                Character c = GameRefs.CharacterOf(p);
                if (c == null)
                {
                    return Warn("the co-op character is missing");
                }
                if (DoStatueStuff == null)
                {
                    return Warn("DoStatueStuff not found");
                }

                DoStatueStuff.Invoke(iconMain, new object[] { c, p });
                return false;
            }
            catch (Exception ex)
            {
                return Warn(ex.InnerException != null ? ex.InnerException.Message : ex.Message);
            }
        }

        [HarmonyPatch(typeof(HUD), "DrawModalDialog")]
        [HarmonyPrefix]
        private static void DrawModalDialog_Prefix(ref Vector2 __state)
        {
            __state = ScrollManager.screenSize;
            if (SplitScreenState.SplitActive)
            {
                ScrollManager.screenSize = ScrollManager.totalScreenSize;
            }
        }

        [HarmonyPatch(typeof(HUD), "DrawModalDialog")]
        [HarmonyPostfix]
        private static void DrawModalDialog_Postfix(Vector2 __state)
        {
            ScrollManager.screenSize = __state;
        }

        private static IconMain FindIconMain(Player p)
        {
            DialogMenuMgr manager = p != null && p.dialog != null ? p.dialog.menuMgr : null;
            if (manager == null || manager.menuLevel == null)
            {
                return null;
            }

            foreach (DialogMenuLevel level in manager.menuLevel)
            {
                if (level is IconMain iconMain)
                {
                    return iconMain;
                }
            }
            return null;
        }

        private static bool Warn(string reason)
        {
            SaS1SplitScreen.Instance?.Log.LogWarning("[Co-op] Sellsword sanctuary redirect skipped: " + reason);
            return true;
        }
    }
}
