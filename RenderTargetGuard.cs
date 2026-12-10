using HarmonyLib;
using Microsoft.Xna.Framework.Graphics;
using ProjectTower;
using ProjectTower.game;

namespace SaS1SplitScreen
{
    /// <summary>
    ///     Keeps the graphics device from ending a frame with a render target bound.
    ///     The dormant vanilla split path draws the second half into splitScreenTarg[1] and never
    ///     returns to the backbuffer, so the final composite and the HUD are drawn into that target.
    ///     The backbuffer never updates and disposing the still bound target throws
    ///     "Disposing target that is still bound" when targets are recreated or the game exits.
    ///     Restoring no target after every DrawGame also makes the split composite land on the
    ///     backbuffer. The frame finalizer is a safety net for menu, loader and exception paths.
    /// </summary>
    [HarmonyPatch]
    internal static class RenderTargetGuard
    {
        [HarmonyPatch(typeof(GameDraw), "DrawGame")]
        [HarmonyFinalizer]
        // ReSharper disable once InconsistentNaming
        private static void DrawGame_Finalizer(GraphicsDevice GraphicsDevice)
        {
            Unbind(GraphicsDevice);
        }

        [HarmonyPatch(typeof(Game1), "CreateTargs")]
        [HarmonyPrefix]
        private static void CreateTargs_Prefix()
        {
            try
            {
                Unbind(Game1.graphics?.GraphicsDevice);
            }
            catch
            {
                // Never let the guard break target creation.
            }
        }

        [HarmonyPatch(typeof(Game1), "Draw")]
        [HarmonyFinalizer]
        private static void Draw_Finalizer()
        {
            try
            {
                Unbind(Game1.graphics?.GraphicsDevice);
            }
            catch
            {
                // Never let the guard break the frame.
            }
        }

        private static void Unbind(GraphicsDevice device)
        {
            if (device == null)
                return;

            try
            {
                device.SetRenderTarget(null);
            }
            catch
            {
                // The device can be gone during shutdown.
            }
        }
    }
}
