using System;
using LibVLCSharp.Shared;

namespace AvaloniaUI;


/// <summary>
/// Loads LibVLC's native library once. Kept separate from the player and
/// thumbnail code so both can share the same initialisation result.
/// </summary>
public static class VlcRuntime {
    private static readonly object gate = new();
    private static int state; // 0 = not initialised, 1 = ready, 2 = failed
    private static string? errorMessage;


    public static bool EnsureCore (out string? error) {
        lock (gate) {
            if (state == 1) {
                error = null;
                return true;
            }
            if (state == 2) {
                error = errorMessage;
                return false;
            }
            try {
                Core.Initialize();
                state = 1;
                error = null;
                return true;
            } catch (Exception ex) {
                state = 2;
                errorMessage = ex.Message;
                error = errorMessage;
                return false;
            }
        }
    }
}
