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
    private static LibVLC? playbackCore;
    private static LibVLC? thumbnailCore;


    public static bool EnsureCore (out string? error) {
        lock (gate) return EnsureCoreLocked(out error);
    }


    private static bool EnsureCoreLocked (out string? error) {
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


    /// <summary>
    /// Returns the long-lived LibVLC instance used by video playback. Native
    /// players are created and disposed against this instance, but the instance
    /// itself stays alive for the process: tearing LibVLC down while its own
    /// decoder/vout threads are winding down is what makes replaying a video
    /// crash inside native code.
    /// </summary>
    internal static bool TryGetPlayback (out LibVLC? core, out string? error) {
        lock (gate) {
            if (!EnsureCoreLocked(out error)) {
                core = null;
                return false;
            }
            if (playbackCore is not null) {
                core = playbackCore;
                error = null;
                return true;
            }
            try {
                /// Single-threaded decoding avoids libavcodec frame-thread
                /// teardown races when a player is stopped.
                /// On Windows the default mmdevice audio output keeps draining
                /// its buffer to the end of the clip when playback is paused near
                /// the end, so mute/volume/pause only reach the audio output after
                /// the sound has already played out. DirectSound applies them
                /// immediately. Other platforms keep LibVLC's default output.
                var options = new System.Collections.Generic.List<string> {
                    "--no-video-title-show",
                    "--avcodec-hw=none",
                    "--avcodec-threads=1",
                };
                if (OperatingSystem.IsWindows())
                    options.Add("--aout=directsound");
                options.Add("--quiet");
                options.Add("--intf=dummy");
                playbackCore = new LibVLC(options.ToArray());
                core = playbackCore;
                error = null;
                return true;
            } catch (Exception ex) {
                core = null;
                error = ex.Message;
                return false;
            }
        }
    }


    /// <summary>
    /// Returns the long-lived LibVLC instance used for thumbnail extraction,
    /// kept separate from playback so the two never share native playback state.
    /// </summary>
    internal static bool TryGetThumbnail (out LibVLC? core, out string? error) {
        lock (gate) {
            if (!EnsureCoreLocked(out error)) {
                core = null;
                return false;
            }
            if (thumbnailCore is not null) {
                core = thumbnailCore;
                error = null;
                return true;
            }
            try {
                thumbnailCore = new LibVLC(
                    "--no-audio",
                    "--no-video-title-show",
                    "--avcodec-hw=none",
                    "--avcodec-threads=1",
                    "--quiet",
                    "--intf=dummy");
                core = thumbnailCore;
                error = null;
                return true;
            } catch (Exception ex) {
                core = null;
                error = ex.Message;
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
