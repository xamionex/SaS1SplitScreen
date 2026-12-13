using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Microsoft.Xna.Framework;
using ProjectTower.character;
using ProjectTower.character.update;
using ProjectTower.director;
using ProjectTower.player;

namespace SaS1SplitScreen
{
    [HarmonyPatch]
    internal static class IndependentDoors
    {
        private static readonly MethodInfo MoveCoopMethod =
            AccessTools.Method(typeof(PlayerMgr), "MoveCoopCharToMainChar");

        // The boss arena entry in CamMgr.Update still pulls the other player in. This flag is
        // raised only for the duration of CamMgr.Update, so door and screen-edge merges stay independent.
        private static bool _allowMerge;

        // Menu teleports go through CloseCoopPlayers, which calls MoveCoopCharToMainChar directly.
        // Allow that path so closing a menu reunites the players unless SaS1Tweaks suppresses it.
        private static bool _allowMenuMerge;

        [HarmonyPatch(typeof(CamMgr), "Update")]
        [HarmonyPrefix]
        private static void CamMgr_Update_Prefix()
        {
            _allowMerge = true;
        }

        [HarmonyPatch(typeof(CamMgr), "Update")]
        [HarmonyFinalizer]
        private static void CamMgr_Update_Finalizer()
        {
            _allowMerge = false;
        }

        [HarmonyPatch(typeof(PlayerMgr), "CloseCoopPlayers")]
        [HarmonyPrefix]
        private static void CloseCoopPlayers_Prefix()
        {
            _allowMenuMerge = true;
        }

        [HarmonyPatch(typeof(PlayerMgr), "CloseCoopPlayers")]
        [HarmonyFinalizer]
        private static void CloseCoopPlayers_Finalizer()
        {
            _allowMenuMerge = false;
        }

        [HarmonyPatch(typeof(PlayerMgr), "MoveCoopCharToMainChar")]
        [HarmonyPrefix]
        private static bool MoveCoopCharToMainChar_Prefix()
        {
            return !SplitScreenState.IndependentDoorsActive || _allowMerge || _allowMenuMerge;
        }

        internal static void SetLocIfIndependent(Character c, Vector2 loc)
        {
            if (SplitScreenState.IndependentDoorsActive)
                return;
            if (c != null)
                c.loc = loc;
        }

        internal static void SetLocXIfIndependent(ref Vector2 loc, float x)
        {
            if (SplitScreenState.IndependentDoorsActive)
                return;
            loc.X = x;
        }

        [HarmonyPatch(typeof(CharMovement), "Move", typeof(Vector2), typeof(Vector2))]
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Move_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var original = new List<CodeInstruction>(instructions);
            try
            {
                var codes = new List<CodeInstruction>(original);

                int moveCall = FindCall(codes, MoveCoopMethod);
                if (moveCall < 0)
                {
                    Warn("MoveCoopCharToMainChar call not found, independent doors inactive.");
                    return original;
                }

                int locWrap = FindP2LayerSnap(codes, moveCall);
                if (locWrap < 0)
                {
                    Warn("P2 layer snap not found, independent doors inactive.");
                    return original;
                }

                codes[locWrap] = new CodeInstruction(OpCodes.Call,
                    AccessTools.Method(typeof(IndependentDoors), nameof(SetLocIfIndependent)))
                {
                    labels = codes[locWrap].labels
                };

                int xWraps = 0;
                MethodInfo setX = AccessTools.Method(typeof(IndependentDoors), nameof(SetLocXIfIndependent));
                for (int i = locWrap + 1; i < codes.Count - 3 && xWraps < 2; i++)
                {
                    if (!IsStfld(codes[i], typeof(Vector2), "X"))
                        continue;
                    if (!IsLdfld(codes[i - 1], typeof(Vector2), "X"))
                        continue;
                    if (codes[i - 2].opcode != OpCodes.Ldarg_1)
                        continue;
                    if (!IsLdflda(codes[i - 3], typeof(Character), "loc"))
                        continue;

                    codes[i] = new CodeInstruction(OpCodes.Call, setX) { labels = codes[i].labels };
                    xWraps++;
                }

                if (xWraps < 2)
                {
                    Warn("Screen-edge snaps not found, independent doors inactive.");
                    return original;
                }

                Info("Independent door transpiler applied.");
                return codes;
            }
            catch (Exception ex)
            {
                Warn("Independent door transpiler failed: " + ex.Message);
                return original;
            }
        }

        private static int FindP2LayerSnap(List<CodeInstruction> codes, int moveCall)
        {
            for (int i = moveCall + 1; i < codes.Count; i++)
            {
                if (!IsStfld(codes[i], typeof(Character), "loc"))
                    continue;
                if (i < 3)
                    continue;
                if (codes[i - 1].opcode != OpCodes.Ldarg_1)
                    continue;
                if (!IsLdfld(codes[i - 2], typeof(CharMovement), "c"))
                    continue;
                if (codes[i - 3].opcode != OpCodes.Ldarg_0)
                    continue;

                return i;
            }

            return -1;
        }

        private static int FindCall(List<CodeInstruction> codes, MethodInfo method)
        {
            for (int i = 0; i < codes.Count; i++)
            {
                if ((codes[i].opcode == OpCodes.Call || codes[i].opcode == OpCodes.Callvirt) &&
                    Equals(codes[i].operand, method))
                    return i;
            }

            return -1;
        }

        private static bool IsStfld(CodeInstruction instruction, Type declaringType, string name)
        {
            return instruction.opcode == OpCodes.Stfld &&
                   instruction.operand is FieldInfo field &&
                   field.DeclaringType == declaringType &&
                   field.Name == name;
        }

        private static bool IsLdfld(CodeInstruction instruction, Type declaringType, string name)
        {
            return instruction.opcode == OpCodes.Ldfld &&
                   instruction.operand is FieldInfo field &&
                   field.DeclaringType == declaringType &&
                   field.Name == name;
        }

        private static bool IsLdflda(CodeInstruction instruction, Type declaringType, string name)
        {
            return instruction.opcode == OpCodes.Ldflda &&
                   instruction.operand is FieldInfo field &&
                   field.DeclaringType == declaringType &&
                   field.Name == name;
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
