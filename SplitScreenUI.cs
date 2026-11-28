using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using ProjectTower.gamestate;
using ProjectTower.player;

namespace SaS1SplitScreen
{
    internal static class SplitScreenUI
    {
        internal static int HudOwnerId(int playerId)
        {
            return SplitScreenState.SplitActive ? playerId : GameStateManager.mainPlayerIdx;
        }

        [HarmonyPatch(typeof(PlayerDraw), "Draw")]
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Draw_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var original = new List<CodeInstruction>(instructions);
            var codes = new List<CodeInstruction>(original);
            try
            {
                FieldInfo mainIdx = AccessTools.Field(typeof(GameStateManager), "mainPlayerIdx");
                MethodInfo helper = AccessTools.Method(typeof(SplitScreenUI), nameof(HudOwnerId));

                bool trim = ReplaceBeforeCall(codes,
                    AccessTools.Method(typeof(PlayerDraw), "DrawBackgroundTrim"), mainIdx, helper);
                bool zone = ReplaceBeforeCall(codes,
                    AccessTools.Method(typeof(PlayerDrawOverlays), "DrawZoneTransition"), mainIdx, helper);

                if (trim && zone)
                    Info("Per-half HUD trim and zone transition patch applied.");
                else if (trim || zone)
                    Info("Per-half HUD patch partially applied.");
                else
                    Warn("PlayerDraw HUD conditions not found, P2 HUD elements stay vanilla.");

                return codes;
            }
            catch (Exception ex)
            {
                Warn("Split UI transpiler failed: " + ex.Message);
                return original;
            }
        }

        private static bool ReplaceBeforeCall(List<CodeInstruction> codes, MethodInfo target,
            FieldInfo mainIdx, MethodInfo helper)
        {
            if (target == null)
                return false;

            int callIndex = -1;
            for (int i = 0; i < codes.Count; i++)
            {
                if ((codes[i].opcode == OpCodes.Call || codes[i].opcode == OpCodes.Callvirt) &&
                    Equals(codes[i].operand, target))
                {
                    callIndex = i;
                    break;
                }
            }

            if (callIndex < 0)
                return false;

            int lowerBound = Math.Max(0, callIndex - 40);
            for (int i = callIndex - 1; i >= lowerBound; i--)
            {
                if (codes[i].opcode == OpCodes.Ldsfld && Equals(codes[i].operand, mainIdx))
                {
                    codes[i] = new CodeInstruction(OpCodes.Call, helper);
                    return true;
                }
            }

            return false;
        }

        private static void Info(string message)
        {
            SaS1SplitScreen.Instance?.Log.LogInfo("[Split Screen] " + message);
        }

        private static void Warn(string message)
        {
            SaS1SplitScreen.Instance?.Log.LogWarning("[Split Screen] " + message);
        }
    }
}
