using System;
using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using ProjectTower.audio;

namespace SaS1SplitScreen
{
    [HarmonyPatch]
    internal static class SoundSplit
    {
        private static FieldInfo _bankField;
        private static FieldInfo _cueField;
        private static FieldInfo _locField;
        private static bool _initTried;
        private static bool _initOk;
        private static bool _invalidPanLogged;

        [HarmonyPatch(typeof(Sound), "Update")]
        [HarmonyPostfix]
        private static void Update_Postfix()
        {
            if (!SplitScreenState.SplitActive)
                return;

            bool centralized = GlobalSettings.SoundCentralized != null && GlobalSettings.SoundCentralized.Value;
            bool splitPanning = GlobalSettings.SoundSplit != null && GlobalSettings.SoundSplit.Value;
            if (!centralized && !splitPanning)
                return;

            try
            {
                if (!EnsureInit())
                    return;

                var bank = _bankField.GetValue(null) as Array;
                if (bank == null)
                    return;

                if (SplitScreenState.MainPlayer?.camMgr == null || SplitScreenState.CoopPlayer?.camMgr == null)
                    return;

                for (int i = 0; i < bank.Length; i++)
                {
                    object entry = bank.GetValue(i);
                    if (entry == null)
                        continue;

                    var cue = _cueField.GetValue(entry) as SoundEffectInstance;
                    if (cue == null || cue.State != SoundState.Playing)
                        continue;

                    var loc = (Vector2)_locField.GetValue(entry);
                    float pan = centralized ? 0f : SoundScope.PanFor(loc);
                    if (float.IsNaN(pan) || float.IsInfinity(pan))
                    {
                        if (!_invalidPanLogged)
                        {
                            _invalidPanLogged = true;
                            Warn("Invalid split pan skipped for a sound cue.");
                        }
                        continue;
                    }
                    cue.Pan = pan;
                }
            }
            catch
            {
                // Audio must never break the split render path.
            }
        }

        private static bool EnsureInit()
        {
            if (_initTried)
                return _initOk;
            _initTried = true;

            try
            {
                _bankField = AccessTools.Field(typeof(Sound), "cueBank");
                if (_bankField == null)
                {
                    Warn("cueBank field not found, split sound stays vanilla.");
                    return false;
                }

                Type nested = typeof(Sound).GetNestedType("Cue3D", BindingFlags.NonPublic);
                if (nested == null)
                {
                    Warn("Cue3D type not found, split sound stays vanilla.");
                    return false;
                }

                _cueField = nested.GetField("cue", BindingFlags.Public | BindingFlags.Instance);
                _locField = nested.GetField("loc", BindingFlags.Public | BindingFlags.Instance);
                if (_cueField == null || _locField == null)
                {
                    Warn("Cue3D fields not found, split sound stays vanilla.");
                    return false;
                }

                _initOk = true;
                Info("Split sound audio control applied.");
                return true;
            }
            catch (Exception ex)
            {
                Warn("Split sound setup failed: " + ex.Message);
                return false;
            }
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
