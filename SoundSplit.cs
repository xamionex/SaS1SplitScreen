using System;
using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using ProjectTower.audio;
using ProjectTower.player;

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

        [HarmonyPatch(typeof(Sound), "Update")]
        [HarmonyPostfix]
        private static void Update_Postfix()
        {
            if (!SplitScreenState.SplitActive)
                return;
            if (GlobalSettings.SoundSplit == null || !GlobalSettings.SoundSplit.Value)
                return;

            try
            {
                if (!EnsureInit())
                    return;

                var bank = _bankField.GetValue(null) as Array;
                if (bank == null)
                    return;

                Player p1 = SplitScreenState.MainPlayer;
                Player p2 = SplitScreenState.CoopPlayer;
                if (p1?.camMgr == null || p2?.camMgr == null)
                    return;

                float center1 = p1.camMgr.scroll.X;
                float center2 = p2.camMgr.scroll.X;

                for (int i = 0; i < bank.Length; i++)
                {
                    object entry = bank.GetValue(i);
                    if (entry == null)
                        continue;

                    var cue = _cueField.GetValue(entry) as SoundEffectInstance;
                    if (cue == null)
                        continue;

                    var loc = (Vector2)_locField.GetValue(entry);
                    float nearest = Math.Abs(loc.X - center1) <= Math.Abs(loc.X - center2) ? center1 : center2;
                    float pan = (loc.X - nearest) / 1280f;
                    if (pan > 1f)
                        pan = 1f;
                    if (pan < -1f)
                        pan = -1f;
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
                Info("Split sound patch applied.");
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
