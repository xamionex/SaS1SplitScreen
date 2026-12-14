using System;
using HarmonyLib;
using MapEdit;
using Microsoft.Xna.Framework;
using ProjectTower.game;
using ProjectTower.player;
using ProjectTower.player.dialog;
using ProjectTower.player.dialog.levels;

namespace SaS1SplitScreen
{
    /// <summary>
    /// Shrinks in-game menus while the view is split. The skill tree always uses its own Display
    /// scale because it also needs shrinking at 1080p. Everything else uses the optional menu
    /// scale, which turns itself on at 720p or lower when the setting is first created.
    /// </summary>
    [HarmonyPatch]
    internal static class SplitMenuScale
    {
        private static bool _autoChecked;

        [HarmonyPatch(typeof(PlayerInv), "Draw")]
        [HarmonyPrefix]
        private static void InventoryDraw_Prefix(ref float scale)
        {
            if (SplitScreenState.SplitActive && MenuScalingOn())
            {
                scale *= Scale(GlobalSettings.MenuScale);
            }
        }

        [HarmonyPatch(typeof(PlayerDialog), "Draw")]
        [HarmonyPrefix]
        private static void DialogDraw_Prefix(PlayerDialog __instance, ref float scale)
        {
            if (!SplitScreenState.SplitActive)
            {
                return;
            }
            if (IsSkillTreeMenu(__instance != null ? __instance.menuMgr : null))
            {
                if (MenuScalingOn())
                {
                    scale *= Scale(GlobalSettings.MenuScale);
                }
                scale *= Scale(GlobalSettings.SkillTreeScale);
                return;
            }
            if (MenuScalingOn())
            {
                scale *= Scale(GlobalSettings.MenuScale);
            }
        }

        [HarmonyPatch(typeof(GameUpdate), "Update")]
        [HarmonyPostfix]
        private static void GameUpdate_Postfix()
        {
            if (_autoChecked)
            {
                return;
            }
            Vector2 total = ScrollManager.totalScreenSize;
            if (total.X <= 1f || total.Y <= 1f)
            {
                return;
            }
            _autoChecked = true;
            if (GlobalSettings.MenuScalingWasConfigured)
            {
                return;
            }
            if (total.X > 1280f && total.Y > 720f)
            {
                return;
            }
            var setting = GlobalSettings.MenuScalingEnabled;
            if (setting != null && !setting.Value)
            {
                setting.Value = true;
                setting.ConfigFile.Save();
            }
        }

        private static bool MenuScalingOn()
        {
            return GlobalSettings.MenuScalingEnabled != null && GlobalSettings.MenuScalingEnabled.Value;
        }

        private static bool IsSkillTreeMenu(DialogMenuMgr manager)
        {
            if (manager == null || !manager.active || manager.menuLevel == null
                || manager.curLev < 0 || manager.curLev >= manager.menuLevel.Length)
            {
                return false;
            }
            DialogMenuLevel level = manager.menuLevel[manager.curLev];
            if (IsSkillTreeLevel(level))
            {
                return true;
            }
            return level != null && level.showParent > -1 && level.showParent < manager.menuLevel.Length
                && IsSkillTreeLevel(manager.menuLevel[level.showParent]);
        }

        private static bool IsSkillTreeLevel(DialogMenuLevel level)
        {
            return level is MenuSkillTree || level is AcceptLevel || level is LevelUpYouSure;
        }

        private static float Scale(BepInEx.Configuration.ConfigEntry<float> entry)
        {
            float value = entry != null ? entry.Value : 0.85f;
            return Math.Max(0.5f, Math.Min(1f, value));
        }
    }
}
