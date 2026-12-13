using System;
using HarmonyLib;
using Microsoft.Xna.Framework.Graphics;
using ProjectTower;
using ProjectTower.gamestate;
using ProjectTower.game;
using ProjectTower.hud;
using ProjectTower.menu;
using ProjectTower.menu.levels;
using ProjectTower.menu.levels.createCharacter;
using ProjectTower.player;

namespace SaS1SplitScreen
{
    [HarmonyPatch(typeof(MenuMgr), "Update")]
    internal static class MenuCoopUpdatePatch
    {
        [HarmonyPrefix]
        private static bool Prefix(MenuMgr __instance)
        {
            if (MenuCoopJoin.SkipGameplayMenu(__instance))
            {
                return false;
            }
            MenuCoopJoin.BeforeMenuUpdate(__instance);
            return true;
        }

        [HarmonyPostfix]
        private static void Postfix(MenuMgr __instance)
        {
            MenuCoopJoin.OnMenuUpdated(__instance);
        }
    }

    [HarmonyPatch(typeof(GameUpdate), "Update")]
    internal static class MenuCoopStartExecutePatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            MenuCoopJoin.RunPendingStart();
        }
    }

    [HarmonyPatch(typeof(MenuMgr), "Draw")]
    internal static class MenuCoopSuppressPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(MenuMgr __instance)
        {
            return !DualMenuRenderer.Suppress(__instance);
        }
    }

    [HarmonyPatch(typeof(GameDraw), "DrawMenu")]
    internal static class MenuCoopDrawPatch
    {
        [HarmonyPrefix]
        private static void Prefix(GraphicsDevice GraphicsDevice)
        {
            DualMenuRenderer.PrepareCoopCreator(GraphicsDevice);
        }

        [HarmonyPostfix]
        private static void Postfix(GraphicsDevice GraphicsDevice)
        {
            if (DualMenuRenderer.Active)
            {
                DualMenuRenderer.Draw(GraphicsDevice);
            }
            else
            {
                DualMenuRenderer.DrawJoinHint();
            }
        }
    }

    [HarmonyPatch(typeof(Main), "Select")]
    internal static class MenuCoopMainSelectPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Main __instance, Player p)
        {
            if (!MenuCoopJoin.P2InMenu || p == null || !MenuCoopJoin.IsCoopMenuPlayer(p))
            {
                return true;
            }
            int selected = __instance.selected;
            if (selected == Main.LOAD_GAME)
            {
                MenuCoopJoin.BeginLoadFlow(p);
                return true;
            }
            if (selected == Main.NEW_GAME)
            {
                MenuCoopJoin.BeginNewFlow(p);
                return false;
            }
            if (selected >= 0 && __instance.item != null && selected == __instance.item.Length - 1)
            {
                if (p != MenuCoopJoin.MainPlayer)
                {
                    MenuCoopJoin.LeaveP2("Player 2 chose Exit");
                    return false;
                }
                MenuCoopJoin.LeaveP2("Player 1 quit");
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Main), "Cancel")]
    internal static class MenuCoopMainCancelPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Player p)
        {
            if (MenuCoopJoin.P2InMenu && p == MenuCoopJoin.P2)
            {
                MenuCoopJoin.LeaveP2("Player 2 backed out");
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(CharListLevel), "Select")]
    internal static class MenuCoopCharListSelectPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(CharListLevel __instance, Player p)
        {
            if (!MenuCoopJoin.P2InMenu || p == null || !MenuCoopJoin.IsCoopMenuPlayer(p))
            {
                return true;
            }
            int idx = __instance.selected;
            CharSaveChar[] saves = Game1.charSaveList != null ? Game1.charSaveList.charSaveChar : null;
            if (MenuCoopJoin.SavesLoading)
            {
                HUD.AddModalDialog(p.ID, "Character saves are still loading", "Wait a moment and try again.");
                return false;
            }
            if (saves == null || idx < 0 || idx >= saves.Length || !saves[idx].exists || saves[idx].deadForever)
            {
                HUD.AddModalDialog(p.ID, "Cannot use this character", "Pick a living character from the list.");
                return false;
            }
            MenuCoopJoin.ReadyLoad(p, idx);
            return false;
        }
    }

    [HarmonyPatch(typeof(CharListLevel), "Cancel")]
    internal static class MenuCoopCharListCancelPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Player p)
        {
            if (MenuCoopJoin.P2InMenu && MenuCoopJoin.IsCoopMenuPlayer(p))
            {
                MenuCoopJoin.ResetPlayerFlow(p);
            }
        }
    }

    [HarmonyPatch(typeof(VentureForth), "Select")]
    internal static class MenuCoopVentureForthPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(VentureForth __instance, Player p)
        {
            if (!MenuCoopJoin.P2InMenu || p == null || !MenuCoopJoin.IsCoopMenuPlayer(p))
            {
                return true;
            }
            if (__instance.selected != 0)
            {
                return true;
            }
            MenuCoopJoin.ReadyNew(p);
            return false;
        }
    }

    [HarmonyPatch(typeof(VentureForth), "Cancel")]
    internal static class MenuCoopVentureCancelPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Player p)
        {
            if (MenuCoopJoin.P2InMenu && MenuCoopJoin.IsCoopMenuPlayer(p))
            {
                MenuCoopJoin.Unready(p);
            }
        }
    }

    [HarmonyPatch(typeof(CreateCharacter), "Select")]
    internal static class MenuCoopCreateCharacterPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(CreateCharacter __instance, Player p)
        {
            if (!MenuCoopJoin.P2InMenu || p != MenuCoopJoin.P2)
            {
                return true;
            }
            if (__instance.selected == 11 || __instance.selected == 12)
            {
                HUD.AddModalDialog(p.ID, "Set by Player 1", "Player 2 uses Player 1's challenge and enhanced/classic settings.");
                GameRefs.PlayCancel?.Invoke();
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(PressStart), "Select")]
    internal static class MenuCoopPressStartPatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            MenuCoopJoin.ResetForPressStart();
        }
    }

    [HarmonyPatch(typeof(SelectName), "SelectedUpdate")]
    internal static class MenuCoopNameUpdatePatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Player p)
        {
            if (!MenuCoopJoin.P2InMenu || p == null || !MenuCoopJoin.IsCoopMenuPlayer(p))
            {
                return true;
            }
            CreateCharacter cc = (CreateCharacter)p.menuMgr.menuLevel[3];
            OnScreenNameEntry.Update(p, cc);
            cc.SelectedUpdate(p);
            return false;
        }
    }

    [HarmonyPatch(typeof(SelectName), "SelectedDraw")]
    internal static class MenuCoopNameDrawPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Player p, float alpha, float scale)
        {
            if (!MenuCoopJoin.P2InMenu || p == null || !MenuCoopJoin.IsCoopMenuPlayer(p))
            {
                return true;
            }
            CreateCharacter cc = (CreateCharacter)p.menuMgr.menuLevel[3];
            OnScreenNameEntry.Draw(p, cc, alpha, scale);
            return false;
        }
    }

    [HarmonyPatch(typeof(SelectName), "Select")]
    internal static class MenuCoopNameSelectPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Player p)
        {
            return !(MenuCoopJoin.P2InMenu && MenuCoopJoin.IsCoopMenuPlayer(p));
        }
    }

    [HarmonyPatch(typeof(SelectName), "Cancel")]
    internal static class MenuCoopNameCancelPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Player p)
        {
            // OnScreenNameEntry handles the cancel button itself: delete a character, or leave the screen when the name is empty.
            if (MenuCoopJoin.P2InMenu && MenuCoopJoin.IsCoopMenuPlayer(p))
            {
                return false;
            }
            return true;
        }
    }
}
