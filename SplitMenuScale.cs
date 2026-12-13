using System;
using HarmonyLib;
using ProjectTower.player.dialog.levels;

namespace SaS1SplitScreen
{
    /// <summary>
    /// Shrinks the skill tree while the screen is split so its full-screen layout fits one half.
    /// </summary>
    [HarmonyPatch]
    internal static class SplitMenuScale
    {
        [HarmonyPatch(typeof(MenuSkillTree), "Draw")]
        [HarmonyPrefix]
        private static void SkillTreeDraw_Prefix(ref float scale)
        {
            if (!SplitScreenState.SplitActive)
            {
                return;
            }

            float value = GlobalSettings.SkillTreeScale != null ? GlobalSettings.SkillTreeScale.Value : 0.85f;
            scale *= Math.Max(0.5f, Math.Min(1f, value));
        }
    }
}
