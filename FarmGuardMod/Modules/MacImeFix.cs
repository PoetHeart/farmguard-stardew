using System;
using System.Runtime.InteropServices;
using StardewValley;
using StardewValley.Menus;

namespace FarmGuardMod.Modules;

/// <summary>
/// Fixes macOS Chinese/CJK IME candidate window stuck at screen edge in Stardew Valley (SDL2)
/// by continuously reporting the active ChatBox / TextBox coordinates via SDL_SetTextInputRect.
/// </summary>
public static class MacImeFix
{
    [StructLayout(LayoutKind.Sequential)]
    private struct SdlRect
    {
        public int X;
        public int Y;
        public int W;
        public int H;
    }

    [DllImport("libSDL2-2.0.0.dylib", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr SDL_GetKeyboardFocus();

    [DllImport("libSDL2-2.0.0.dylib", CallingConvention = CallingConvention.Cdecl)]
    private static extern void SDL_GetWindowSize(IntPtr window, out int w, out int h);

    [DllImport("libSDL2-2.0.0.dylib", CallingConvention = CallingConvention.Cdecl)]
    private static extern void SDL_SetTextInputRect(ref SdlRect rect);

    private static bool _disabledDueToError;
    private static int _lastX = -1;
    private static int _lastY = -1;

    public static void UpdateIfActive()
    {
        if (_disabledDueToError || !OperatingSystem.IsMacOS())
            return;

        TextBox? tb = null;
        if (Game1.chatBox != null && Game1.chatBox.isActive())
        {
            tb = Game1.chatBox.chatBox;
        }
        else if (Game1.keyboardDispatcher?.Subscriber is TextBox activeTb && activeTb.Selected)
        {
            tb = activeTb;
        }

        if (tb == null)
        {
            _lastX = -1;
            _lastY = -1;
            return;
        }

        try
        {
            IntPtr win = SDL_GetKeyboardFocus();
            if (win == IntPtr.Zero)
                return;

            SDL_GetWindowSize(win, out int winW, out int winH);
            if (winW <= 0 || winH <= 0)
                return;

            int uiW = Math.Max(1, Game1.uiViewport.Width);
            int uiH = Math.Max(1, Game1.uiViewport.Height);
            float sx = (float)winW / uiW;
            float sy = (float)winH / uiH;

            float textPx = 16f;
            if (!string.IsNullOrEmpty(tb.Text) && tb.Font != null)
            {
                try { textPx = Math.Min(tb.Width - 24, tb.Font.MeasureString(tb.Text).X + 16f); }
                catch { textPx = 16f; }
            }

            int x = Math.Clamp((int)((tb.X + textPx) * sx), 24, Math.Max(24, winW - 240));
            int y = Math.Clamp((int)(tb.Y * sy), 24, Math.Max(24, winH - 70));
            int w = Math.Max(24, (int)(48 * sx));
            int h = Math.Max(24, (int)(Math.Max(32, tb.Height) * sy));

            if (Math.Abs(x - _lastX) < 3 && Math.Abs(y - _lastY) < 3)
                return;

            _lastX = x;
            _lastY = y;
            var rect = new SdlRect { X = x, Y = y, W = w, H = h };
            SDL_SetTextInputRect(ref rect);
        }
        catch
        {
            _disabledDueToError = true;
        }
    }
}
