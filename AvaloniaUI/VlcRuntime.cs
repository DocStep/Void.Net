using System;
using System.IO;
using System.Runtime.InteropServices;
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
                Core.Initialize(BundledLibVlcDirectory());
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


    /// <summary>
    /// The folder the build places LibVLC's native runtime in, next to the exe
    /// (lib/&lt;rid&gt; on Windows, see AvaloniaUI.csproj). Returns null when that layout is
    /// not present so LibVLCSharp falls back to its own search (Linux, dev layouts, Mac).
    /// </summary>
    private static string? BundledLibVlcDirectory () {
        string rid;
        string library;
        if (OperatingSystem.IsWindows()) {
            rid = RuntimeInformation.ProcessArchitecture switch {
                Architecture.X86 => "win-x86",
                Architecture.Arm64 => "win-arm64",
                _ => "win-x64",
            };
            library = "libvlc.dll";
        } else if (OperatingSystem.IsMacOS()) {
            rid = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "osx-arm64" : "osx-x64";
            library = "libvlc.dylib";
        } else {
            // Linux supports one native LibVLC per process via LD_LIBRARY_PATH; LibVLCSharp
            // ignores a directory argument there.
            return null;
        }
        string dir = Path.Combine(AppContext.BaseDirectory, "lib", rid);
        return File.Exists(Path.Combine(dir, library)) ? dir : null;
    }
}
