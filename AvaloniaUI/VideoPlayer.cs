using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using LibVLCSharp.Shared;

namespace AvaloniaUI;


/// <summary>
/// Draws decoded video frames supplied by <see cref="VideoPlayerSession"/>.
/// </summary>
public sealed class VideoSurface : Control {
    private WriteableBitmap? frame;

    public WriteableBitmap? Frame {
        get => frame;
        set {
            frame = value;
            InvalidateVisual();
        }
    }


    public override void Render (DrawingContext context) {
        base.Render(context);
        WriteableBitmap? image = frame;
        if (image is null) return;

        double viewWidth = Bounds.Width;
        double viewHeight = Bounds.Height;
        double imageWidth = image.PixelSize.Width;
        double imageHeight = image.PixelSize.Height;
        if (viewWidth <= 0 || viewHeight <= 0 || imageWidth <= 0 || imageHeight <= 0) return;

        double scale = Math.Min(viewWidth / imageWidth, viewHeight / imageHeight);
        double width = imageWidth * scale;
        double height = imageHeight * scale;
        Rect destination = new Rect(
            (viewWidth - width) / 2,
            (viewHeight - height) / 2,
            width,
            height);
        context.DrawImage(image, new Rect(0, 0, imageWidth, imageHeight), destination);
    }
}


/// <summary>
/// In-app video playback backed by LibVLC's memory video callbacks. Frames are
/// rendered into an Avalonia bitmap, which keeps playback cross-platform and
/// avoids creating any native video window (and therefore never steals focus).
/// </summary>
public sealed class VideoPlayerSession : IDisposable {
    private const int maxWidth = 1280;
    private const int maxHeight = 720;

    private readonly object sync = new();
    private readonly MediaPlayer.LibVLCVideoFormatCb formatCb;
    private readonly MediaPlayer.LibVLCVideoCleanupCb cleanupCb;
    private readonly MediaPlayer.LibVLCVideoLockCb lockCb;
    private readonly MediaPlayer.LibVLCVideoUnlockCb unlockCb;
    private readonly MediaPlayer.LibVLCVideoDisplayCb displayCb;

    private LibVLC? lib;
    private MediaPlayer? player;
    private LibVLCSharp.Shared.Media? media;
    private string? mediaPath;
    /// Every native create/retire runs in order on this chain so a fresh
    /// player and the previous player's teardown can never overlap.
    private Task nativeQueue = Task.CompletedTask;

    private IntPtr buffer;
    private int bufferSize;
    private int frameWidth;
    private int frameHeight;
    private byte[]? work;
    private byte[]? upload;
    private int pendingWidth;
    private int pendingHeight;
    private WriteableBitmap? bitmap;
    private bool hasFrame;
    private int uiScheduled;
    private bool disposed;
    private bool closing;
    private bool failureRaised;
    private bool hasEnded;
    private bool firstFrameRaised;
    private bool restarting;
    private long restartSeekMs = -1;
    private long applyingSeekMs = -1;
    private int restartToken;
    private int restartScheduledToken;
    private long pausedTimeMs;
    private long knownLength;
    private bool paused;
    private int volume = 100;

    public VideoSurface Surface { get; }

    public event Action? PlayingChanged;
    public event Action? TimeChanged;
    public event Action? Ended;
    public event Action<string>? Failed;
    public event Action<int, int>? VideoSizeChanged;
    public event Action? FirstFrameReady;


    public VideoPlayerSession () {
        formatCb = Format;
        cleanupCb = Cleanup;
        lockCb = Lock;
        unlockCb = Unlock;
        displayCb = Display;
        Surface = new VideoSurface {
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Stretch,
        };
    }


    public int Volume {
        get {
            lock (sync) return volume;
        }
        set {
            int clamped = Math.Clamp(value, 0, 100);
            lock (sync) {
                volume = clamped;
                if (!disposed && !closing && player is not null) {
                    try { player.Volume = clamped; } catch { }
                }
            }
        }
    }

    public bool IsPlaying {
        get {
            try {
                MediaPlayer? target;
                lock (sync) {
                    if (disposed || closing || paused) return false;
                    if (restarting) return true;
                    target = player;
                    if (target is null) return false;
                }
                return target.IsPlaying;
            } catch {
                return false;
            }
        }
    }

    public bool HasEnded {
        get {
            lock (sync) return hasEnded && !disposed && !closing;
        }
    }

    public long Length {
        get {
            MediaPlayer? target;
            lock (sync) {
                if (disposed || closing) return 0;
                target = player;
                if (target is null) return knownLength;
            }
            long length = 0;
            try { length = Math.Max(0, target.Length); } catch { }
            if (length > 0) {
                lock (sync) {
                    if (!disposed && !closing) knownLength = length;
                }
                return length;
            }
            /// LibVLC reports no length once the player is stopped; keep the
            /// last real duration so pausing does not blank the timeline.
            lock (sync) return knownLength;
        }
    }

    public long Time {
        get {
            long pending;
            MediaPlayer? target;
            lock (sync) {
                if (disposed || closing) return 0;
                pending = applyingSeekMs;
                target = player;
            }
            if (pending >= 0) return Math.Max(0, pending);
            try {
                return target is null ? 0 : Math.Max(0, target.Time);
            } catch {
                return 0;
            }
        }
        set {
            MediaPlayer? target;
            LibVLCSharp.Shared.Media? source;
            bool restart = false;
            bool startRestart = false;
            long seek = Math.Max(0, value);
            lock (sync) {
                if (disposed || closing) return;

                /// While paused the native player is retired, so a seek only
                /// moves the saved resume position. The frame updates when
                /// playback restarts from there.
                if (paused) {
                    pausedTimeMs = seek;
                    applyingSeekMs = seek;
                    restartSeekMs = seek;
                    return;
                }

                if (player is null) {
                    /// Resume is still building the fresh native player.
                    if (restarting) {
                        restartSeekMs = seek;
                        applyingSeekMs = seek;
                    }
                    return;
                }

                target = player;
                source = media;

                if (hasEnded || restarting) {
                    /// After EndReached LibVLC ignores a plain Play()/seek until a
                    /// fresh media is assigned. Restart so the requested position
                    /// takes effect once the Playing event fires.
                    restart = true;
                    hasEnded = false;
                    if (!restarting) {
                        restarting = true;
                        restartToken++;
                        startRestart = true;
                    }
                    restartSeekMs = seek;
                    applyingSeekMs = seek;
                }
            }
            if (!restart) {
                try { target.Time = seek; } catch { }
                return;
            }
            if (!startRestart) return;
            try {
                /// Re-assigning the media restarts playback from the beginning
                /// without stopping the native player. Calling Stop() here can
                /// crash LibVLC's native thread; Play(media) resets the ended
                /// input while keeping the video output (and frame buffer)
                /// alive, so no Format/Cleanup cycle races the restart.
                if (source is not null) {
                    if (!target.Play(source)) {
                        target.Media = source;
                        target.Play();
                    }
                } else {
                    target.Play();
                }
            } catch { }
        }
    }

    public bool Initialize (string path, out string? error) {
        if (disposed || closing) {
            error = "Player was closed.";
            return false;
        }
        if (!VlcRuntime.EnsureCore(out error)) return false;
        LibVLC? newLib = null;
        LibVLCSharp.Shared.Media? newMedia = null;
        MediaPlayer? newPlayer = null;
        bool assigned = false;
        try {
            /// Single-threaded decoding avoids libavcodec frame-thread
            /// teardown races that log get_buffer()/thread_get_buffer() errors
            /// when the player is stopped or the LibVLC instance is released.
            newLib = new LibVLC("--no-video-title-show", "--avcodec-hw=none", "--avcodec-threads=1", "--quiet", "--intf=dummy");
            newMedia = new LibVLCSharp.Shared.Media(newLib, path, FromType.FromPath);
            newPlayer = new MediaPlayer(newLib);
            newPlayer.SetVideoFormatCallbacks(formatCb, cleanupCb);
            newPlayer.SetVideoCallbacks(lockCb, unlockCb, displayCb);
            AttachPlayerEvents(newPlayer);
            int startVolume;
            lock (sync) startVolume = volume;
            ApplyAudioState(newPlayer, startVolume);

            lock (sync) {
                if (!disposed && !closing && player is null) {
                    lib = newLib;
                    media = newMedia;
                    player = newPlayer;
                    mediaPath = path;
                    assigned = true;
                }
            }
            if (!assigned) {
                DisposePlayerHandles(newPlayer, newMedia, newLib);
                error = "Player was closed.";
                return false;
            }
            /// Do not start playback yet: the viewer opens with its transition
            /// first, then Play() starts audio and video once the animation is
            /// done instead of playing sound on the click itself.
            error = null;
            return true;
        } catch (Exception ex) {
            if (!assigned) DisposePlayerHandles(newPlayer, newMedia, newLib);
            error = ex.Message;
            return false;
        }
    }


    private void AttachPlayerEvents (MediaPlayer target) {
        target.EncounteredError += Player_EncounteredError;
        target.Playing += Player_Playing;
        target.Paused += Player_Paused;
        target.Stopped += Player_Stopped;
        target.EndReached += Player_EndReached;
        target.TimeChanged += Player_TimeChanged;
        target.LengthChanged += Player_TimeChanged;
    }


    private void DetachPlayerEvents (MediaPlayer target) {
        try { target.EncounteredError -= Player_EncounteredError; } catch { }
        try { target.Playing -= Player_Playing; } catch { }
        try { target.Paused -= Player_Paused; } catch { }
        try { target.Stopped -= Player_Stopped; } catch { }
        try { target.EndReached -= Player_EndReached; } catch { }
        try { target.TimeChanged -= Player_TimeChanged; } catch { }
        try { target.LengthChanged -= Player_TimeChanged; } catch { }
    }


    private void DisposePlayerHandles (MediaPlayer? target, LibVLCSharp.Shared.Media? source, LibVLC? instance) {
        if (target is not null) {
            DetachPlayerEvents(target);
            try { target.Stop(); } catch { }
            try { target.Dispose(); } catch { }
        }
        try { source?.Dispose(); } catch { }
        try { instance?.Dispose(); } catch { }
    }


    private void QueueNative (Action action) {
        lock (sync) {
            nativeQueue = nativeQueue.ContinueWith(_ => {
                try { action(); } catch { }
            }, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
        }
    }


    private void RaiseFailed (string message) {
        bool raise;
        lock (sync) {
            raise = !disposed && !closing && !failureRaised;
            failureRaised = raise;
        }
        if (raise) {
            try { Failed?.Invoke(message); } catch { }
        }
    }


    /// <summary>
    /// Fast, keyframe-based seek used while the timeline slider is dragged:
    /// it trades exactness for a much quicker preview frame.
    /// </summary>
    public void SeekPreview (long milliseconds) {
        MediaPlayer? target;
        lock (sync) {
            if (disposed || closing) return;
            target = player;
        }
        if (target is null) return;
        try {
            long length = Math.Max(0, target.Length);
            long time = Math.Max(0, milliseconds);
            if (length > 0)
                target.Position = (float)Math.Clamp((double)time / length, 0.0, 1.0);
            else
                target.Time = time;
        } catch {
            /// Seek rejected (e.g. while not yet seekable).
        }
    }


    public void Play () {
        MediaPlayer? target = null;
        LibVLCSharp.Shared.Media? source = null;
        long seek = 0;
        int token = 0;
        bool needCreate = false;
        lock (sync) {
            if (disposed || closing) return;

            if (paused) {
                /// Pause retires the native player so its audio output is
                /// really gone. Resume builds a fresh LibVLC player and starts
                /// it at the saved position, so audio comes back cleanly.
                paused = false;
                seek = Math.Max(0, pausedTimeMs);
                hasEnded = false;
                restarting = true;
                restartSeekMs = seek;
                applyingSeekMs = seek;
                restartToken++;
                token = restartToken;
                if (player is null) {
                    needCreate = true;
                } else {
                    target = player;
                    source = media;
                }
            } else if (hasEnded) {
                if (player is null) return;
                target = player;
                source = media;
                seek = 0;
                hasEnded = false;
                restarting = true;
                restartSeekMs = seek;
                applyingSeekMs = seek;
                restartToken++;
                token = restartToken;
            } else if (restarting) {
                return;
            } else {
                if (player is null) return;
                bool playing;
                try { playing = player.IsPlaying; } catch { playing = false; }
                if (playing) return;
                target = player;
                source = media;
                seek = applyingSeekMs >= 0 ? applyingSeekMs : Math.Max(0, safeTime(player));
                hasEnded = false;
                restarting = true;
                restartSeekMs = seek;
                applyingSeekMs = seek;
                restartToken++;
                token = restartToken;
            }
        }

        if (needCreate) {
            QueueCreateAndPlay(token);
            return;
        }

        try {
            ApplyAudioState(target!, volume);
            if (source is not null) {
                if (!target!.Play(source)) {
                    target.Media = source;
                    target.Play();
                }
            } else {
                target!.Play();
            }
            int targetVolume;
            lock (sync) {
                if (disposed || closing) return;
                targetVolume = volume;
            }
            ApplyAudioState(target, targetVolume);
        } catch {
            lock (sync) {
                if (token == restartToken) {
                    restarting = false;
                    restartSeekMs = -1;
                    applyingSeekMs = -1;
                }
            }
        }
    }


    private void QueueCreateAndPlay (int token) {
        QueueNative(() => {
            string? path;
            int startVolume;
            lock (sync) {
                if (disposed || closing || paused || token != restartToken || !restarting || player is not null)
                    return;
                path = mediaPath;
                startVolume = volume;
            }
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) {
                ResetRestartAfterFailure(token);
                RaiseFailed("The video file is no longer available.");
                return;
            }
            if (!VlcRuntime.EnsureCore(out string? coreError)) {
                ResetRestartAfterFailure(token);
                RaiseFailed(string.IsNullOrWhiteSpace(coreError)
                    ? "In-app video playback is not available."
                    : "In-app video playback is not available: " + coreError);
                return;
            }

            LibVLC? newLib = null;
            LibVLCSharp.Shared.Media? newMedia = null;
            MediaPlayer? newPlayer = null;
            bool assigned = false;
            bool cleanupNeeded = true;
            try {
                newLib = new LibVLC("--no-video-title-show", "--avcodec-hw=none", "--avcodec-threads=1", "--quiet", "--intf=dummy");
                newMedia = new LibVLCSharp.Shared.Media(newLib, path, FromType.FromPath);
                newPlayer = new MediaPlayer(newLib);
                newPlayer.SetVideoFormatCallbacks(formatCb, cleanupCb);
                newPlayer.SetVideoCallbacks(lockCb, unlockCb, displayCb);
                AttachPlayerEvents(newPlayer);
                ApplyAudioState(newPlayer, startVolume);

                lock (sync) {
                    if (!disposed && !closing && !paused && token == restartToken &&
                        restarting && player is null) {
                        lib = newLib;
                        media = newMedia;
                        player = newPlayer;
                        assigned = true;
                    }
                }
                if (!assigned) {
                    DisposePlayerHandles(newPlayer, newMedia, newLib);
                    cleanupNeeded = false;
                    return;
                }

                bool started;
                try {
                    started = newPlayer.Play(newMedia);
                    if (!started) {
                        newPlayer.Media = newMedia;
                        started = newPlayer.Play();
                    }
                    if (started) ApplyAudioState(newPlayer, startVolume);
                } catch {
                    started = false;
                }
                if (!started) {
                    lock (sync) {
                        if (ReferenceEquals(player, newPlayer)) {
                            player = null;
                            media = null;
                            lib = null;
                        }
                    }
                    DisposePlayerHandles(newPlayer, newMedia, newLib);
                    cleanupNeeded = false;
                    ResetRestartAfterFailure(token);
                    RaiseFailed("Could not start playback.");
                }
            } catch (Exception ex) {
                lock (sync) {
                    if (assigned && ReferenceEquals(player, newPlayer)) {
                        player = null;
                        media = null;
                        lib = null;
                    }
                }
                if (cleanupNeeded) DisposePlayerHandles(newPlayer, newMedia, newLib);
                ResetRestartAfterFailure(token);
                RaiseFailed("In-app video playback failed: " + ex.Message);
            }
        });
    }


    private void ResetRestartAfterFailure (int token) {
        lock (sync) {
            if (token != restartToken || disposed || closing) return;
            restarting = false;
            restartSeekMs = -1;
            applyingSeekMs = -1;
        }
    }


    public void Pause () {
        MediaPlayer? retirePlayer = null;
        LibVLCSharp.Shared.Media? retireMedia = null;
        LibVLC? retireLib = null;
        lock (sync) {
            if (disposed || closing || paused || hasEnded) return;
            long time = applyingSeekMs >= 0
                ? applyingSeekMs
                : (player is not null ? safeTime(player) : pausedTimeMs);
            if (player is not null) {
                try {
                    long length = player.Length;
                    if (length > 0) knownLength = length;
                } catch { }
            }
            paused = true;
            pausedTimeMs = Math.Max(0, time);
            applyingSeekMs = pausedTimeMs;
            hasEnded = false;
            restarting = false;
            restartSeekMs = pausedTimeMs;
            restartToken++;
            if (player is not null) {
                retirePlayer = player;
                retireMedia = media;
                retireLib = lib;
                player = null;
                media = null;
                lib = null;
            }
        }
        if (retirePlayer is null) return;

        /// Pause the audio output synchronously on the UI thread so sound
        /// stops immediately; stopping/disposing the native player afterwards
        /// can block near the end of a clip, so that still runs off-thread.
        try { retirePlayer.SetPause(true); } catch { }
        try { retirePlayer.Volume = 0; } catch { }
        try { retirePlayer.Mute = true; } catch { }
        LibVLCSharp.Shared.Media? oldMedia = retireMedia;
        LibVLC? oldLib = retireLib;
        QueueNative(() => DisposePlayerHandles(retirePlayer, oldMedia, oldLib));
    }


    private static long safeTime (MediaPlayer player) {
        try { return Math.Max(0, player.Time); } catch { return 0; }
    }


    /// <summary>
    /// LibVLC keeps the audio mute flag across player/LibVLC instances in the
    /// same process, so a player paused with Mute=true would leave the next
    /// fresh player silent. Always clear mute before applying the volume.
    /// </summary>
    private static void ApplyAudioState (MediaPlayer target, int startVolume) {
        try { target.Mute = false; } catch { }
        try { target.Volume = startVolume; } catch { }
    }

    public void TogglePlayPause () {
        if (IsPlaying) Pause();
        else Play();
    }


    private void Player_EncounteredError (object? sender, EventArgs e) {
        RaiseFailed("Could not play this video.");
    }


    private void Player_Paused (object? sender, EventArgs e) {
        lock (sync) if (disposed || closing) return;
        try { PlayingChanged?.Invoke(); } catch { }
    }


    private void Player_Stopped (object? sender, EventArgs e) {
        lock (sync) if (disposed || closing) return;
        /// A user pause stops the native player and must keep `paused` set;
        /// event ordering is asynchronous, so only the intent flag decides.
        try { PlayingChanged?.Invoke(); } catch { }
    }


    private void Player_Playing (object? sender, EventArgs e) {
        bool applySeek = false;
        int token = 0;
        lock (sync) {
            if (disposed || closing || paused) return;
            hasEnded = false;
            if (restarting) {
                if (restartSeekMs >= 0 && restartScheduledToken != restartToken) {
                    restartScheduledToken = restartToken;
                    applySeek = true;
                    token = restartToken;
                } else if (restartSeekMs < 0) {
                    restarting = false;
                }
            }
        }
        try { PlayingChanged?.Invoke(); } catch { }
        if (applySeek) QueueNative(() => ApplyRestartSeek(token));
    }


    /// <summary>
    /// LibVLC ignores seeks issued while it is still starting playback, and
    /// calling into it from its own event callbacks can deadlock, so finish a
    /// restart-seek from a short-lived worker once playback is live.
    /// </summary>
    private void ApplyRestartSeek (int token) {
        Thread.Sleep(50);
        MediaPlayer? target;
        long seek;
        int targetVolume;
        lock (sync) {
            if (disposed || closing || paused || token != restartToken || player is null)
                return;
            target = player;
            seek = restartSeekMs;
            targetVolume = volume;
            if (seek < 0) seek = 0;
        }
        try {
            ApplyAudioState(target, targetVolume);
            long length = Math.Max(0, target.Length);
            if (length > 0) {
                seek = Math.Clamp(seek, 0, length);
                lock (sync) {
                    if (!disposed && !closing) knownLength = length;
                }
            }
            target.Time = Math.Max(0, seek);
        } catch {
            /// Restart seek rejected; playback simply starts from the beginning.
        }
        lock (sync) {
            if (token != restartToken || disposed || closing) return;
            restartSeekMs = -1;
            applyingSeekMs = -1;
            restarting = false;
        }
        try { TimeChanged?.Invoke(); } catch { }
        try { PlayingChanged?.Invoke(); } catch { }
    }


    private void Player_EndReached (object? sender, EventArgs e) {
        lock (sync) {
            if (disposed || closing || paused) return;
            hasEnded = true;
            paused = false;
            restarting = false;
            restartSeekMs = -1;
            applyingSeekMs = -1;
            restartToken++;
        }
        try { PlayingChanged?.Invoke(); } catch { }
        /// Never call back into LibVLC from inside its EndReached callback.
        try { Ended?.Invoke(); } catch { }
    }


    private void Player_TimeChanged (object? sender, EventArgs e) {
        lock (sync) if (disposed || closing) return;
        try { TimeChanged?.Invoke(); } catch { }
    }


    private uint Format (ref IntPtr opaque, IntPtr chroma, ref uint width, ref uint height, ref uint pitches, ref uint lines) {
        int outWidth;
        int outHeight;
        lock (sync) {
            if (disposed) return 0;
            int inputWidth = width > 0 ? (int)width : 2;
            int inputHeight = height > 0 ? (int)height : 2;
            double scale = Math.Min(1.0, Math.Min((double)maxWidth / inputWidth, (double)maxHeight / inputHeight));
            outWidth = Math.Max(2, (int)Math.Round(inputWidth * scale));
            outHeight = Math.Max(2, (int)Math.Round(inputHeight * scale));
            outWidth &= ~1;
            outHeight &= ~1;
            if (outWidth < 2) outWidth = 2;
            if (outHeight < 2) outHeight = 2;

            WriteChroma(chroma, "RV32");
            width = (uint)outWidth;
            height = (uint)outHeight;
            pitches = (uint)(outWidth * 4);
            lines = (uint)outHeight;

            FreeBufferLocked();
            bufferSize = outWidth * outHeight * 4;
            buffer = Marshal.AllocHGlobal(bufferSize);
            frameWidth = outWidth;
            frameHeight = outHeight;
            work = new byte[bufferSize];
            upload = new byte[bufferSize];
            pendingWidth = outWidth;
            pendingHeight = outHeight;
            hasFrame = false;
        }
        try { VideoSizeChanged?.Invoke(outWidth, outHeight); } catch { }
        return 1;
    }


    private IntPtr Lock (IntPtr opaque, IntPtr planes) {
        lock (sync) {
            if (disposed || buffer == IntPtr.Zero) return IntPtr.Zero;
            Marshal.WriteIntPtr(planes, buffer);
            return buffer;
        }
    }


    private void Unlock (IntPtr opaque, IntPtr picture, IntPtr planes) {
    }


    private void Display (IntPtr opaque, IntPtr picture) {
        bool schedule = false;
        lock (sync) {
            if (disposed || closing || paused || buffer == IntPtr.Zero || work is null || bufferSize <= 0 || work.Length < bufferSize) return;
            /// RV32 is stored as B,G,R,A on little-endian, which already
            /// matches BGRA for the bitmap; AlphaFormat.Opaque ignores the
            /// alpha byte, so the frame can be copied as-is with no per-pixel
            /// conversion.
            Marshal.Copy(buffer, work, 0, bufferSize);
            pendingWidth = frameWidth;
            pendingHeight = frameHeight;
            hasFrame = true;
            schedule = Interlocked.CompareExchange(ref uiScheduled, 1, 0) == 0;
        }
        if (schedule) PostFrame();
    }


    private void PostFrame () {
        try {
            Dispatcher.UIThread.Post(ApplyFrame);
        } catch {
            Interlocked.Exchange(ref uiScheduled, 0);
        }
    }


    private void ApplyFrame () {
        byte[]? source;
        int width;
        int height;
        lock (sync) {
            if (disposed || closing || !hasFrame || work is null || upload is null) {
                Interlocked.Exchange(ref uiScheduled, 0);
                return;
            }
            /// Hand the freshly decoded frame to the UI thread and take back
            /// the previous snapshot buffer, so decoding never waits for the
            /// bitmap upload or for the render thread.
            (work, upload) = (upload, work);
            source = upload;
            width = pendingWidth;
            height = pendingHeight;
            hasFrame = false;
        }

        bool firstFrame = false;
        try {
            if (width < 2 || height < 2) return;
            int rowBytes = width * 4;
            if (source is null || source.Length < rowBytes * height) return;
            if (bitmap is null || bitmap.PixelSize.Width != width || bitmap.PixelSize.Height != height) {
                bitmap = new WriteableBitmap(
                    new PixelSize(width, height),
                    new Vector(96, 96),
                    PixelFormat.Bgra8888,
                    AlphaFormat.Opaque);
            }
            using (ILockedFramebuffer locked = bitmap.Lock()) {
                if (locked.RowBytes == rowBytes) {
                    Marshal.Copy(source, 0, locked.Address, rowBytes * height);
                } else {
                    for (int y = 0; y < height; y++)
                        Marshal.Copy(source, y * rowBytes, locked.Address + y * locked.RowBytes, rowBytes);
                }
            }
            Surface.Frame = bitmap;
            if (!firstFrameRaised) {
                firstFrameRaised = true;
                firstFrame = true;
            }
        } catch {
            /// A frame that failed to upload is dropped; the next frame retries.
        } finally {
            Interlocked.Exchange(ref uiScheduled, 0);
            bool again;
            lock (sync) again = !disposed && !closing && hasFrame;
            if (again && Interlocked.CompareExchange(ref uiScheduled, 1, 0) == 0)
                PostFrame();
        }

        if (firstFrame) {
            try { FirstFrameReady?.Invoke(); } catch { }
        }
    }


    private void Cleanup (ref IntPtr opaque) {
        /// The frame buffer is intentionally left allocated here. LibVLC calls
        /// Cleanup while the video output is being torn down, but frame-threaded
        /// decoders (e.g. H.264) can still ask for a picture buffer afterwards;
        /// returning a freed/null plane makes them log "get_buffer() failed".
        /// The buffer is released in Dispose once the native player is gone.
    }


    private void FreeBufferLocked () {
        if (buffer != IntPtr.Zero) {
            Marshal.FreeHGlobal(buffer);
            buffer = IntPtr.Zero;
        }
        bufferSize = 0;
    }


    /// <summary>
    /// Returns an independent snapshot of the frame currently shown by the
    /// surface, suitable for placing on the clipboard. Must be called on the
    /// UI thread, where <see cref="VideoSurface.Frame"/> is updated.
    /// </summary>
    public Bitmap? CopyCurrentFrame () {
        WriteableBitmap? source;
        lock (sync) {
            if (disposed || closing) return null;
            source = Surface.Frame;
        }
        if (source is null) return null;

        WriteableBitmap? copy = null;
        try {
            PixelSize size = source.PixelSize;
            if (size.Width < 1 || size.Height < 1) return null;
            copy = new WriteableBitmap(size, source.Dpi, PixelFormat.Bgra8888, AlphaFormat.Opaque);
            using (ILockedFramebuffer src = source.Lock())
            using (ILockedFramebuffer dst = copy.Lock()) {
                int rowBytes = size.Width * 4;
                byte[] row = new byte[rowBytes];
                for (int y = 0; y < size.Height; y++) {
                    Marshal.Copy(src.Address + y * src.RowBytes, row, 0, rowBytes);
                    Marshal.Copy(row, 0, dst.Address + y * dst.RowBytes, rowBytes);
                }
            }
            /// Decode through PNG: the platform clipboard handles a standalone
            /// Bitmap, while a locked WriteableBitmap caused failures/NREs.
            using MemoryStream stream = new MemoryStream();
            copy.Save(stream);
            stream.Position = 0;
            return new Bitmap(stream);
        } catch {
            return null;
        } finally {
            copy?.Dispose();
        }
    }


    public void Dispose () {
        MediaPlayer? playerToStop;
        LibVLCSharp.Shared.Media? mediaToDispose;
        LibVLC? libToDispose;
        lock (sync) {
            if (disposed || closing) return;
            /// Keep native callbacks alive until the native player is gone:
            /// LibVLC may still call Lock/Display/Cleanup while shutting down,
            /// and returning an invalid plane during teardown can crash it.
            closing = true;
            restartToken++;
            playerToStop = player;
            mediaToDispose = media;
            libToDispose = lib;
            player = null;
            media = null;
            lib = null;
        }

        try {
            if (Dispatcher.UIThread.CheckAccess()) Surface.Frame = null;
            else Dispatcher.UIThread.Post(() => Surface.Frame = null);
        } catch { }

        /// Queue teardown behind any native work already in flight so the
        /// serial queue can never create a player after closing started.
        /// Stop/Dispose run off the UI thread so closing is immediate.
        QueueNative(() => DisposeNative(playerToStop, mediaToDispose, libToDispose));
    }


    private void DisposeNative (MediaPlayer? playerToStop, LibVLCSharp.Shared.Media? mediaToDispose, LibVLC? libToDispose) {
        DisposePlayerHandles(playerToStop, mediaToDispose, libToDispose);

        lock (sync) {
            disposed = true;
            player = null;
            media = null;
            lib = null;
            /// Safe to release now: the player and its decoders are gone.
            FreeBufferLocked();
            work = null;
            upload = null;
            hasFrame = false;
        }
        Interlocked.Exchange(ref uiScheduled, 0);

        try {
            Dispatcher.UIThread.Post(() => {
                Surface.Frame = null;
                lock (sync) bitmap = null;
            });
        } catch { }
    }

    private static void WriteChroma (IntPtr chroma, string code) {
        for (int i = 0; i < 4; i++)
            Marshal.WriteByte(chroma, i, (byte)code[i]);
    }
}
