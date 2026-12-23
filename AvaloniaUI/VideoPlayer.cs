using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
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
                if (disposed || closing || player is null) return false;
                lock (sync) if (paused) return false;
                return player.IsPlaying;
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
                if (disposed || closing || player is null) return 0;
                target = player;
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
            lock (sync) {
                if (disposed || closing) return 0;
                pending = applyingSeekMs;
            }
            if (pending >= 0) return Math.Max(0, pending);
            try {
                return player is null ? 0 : Math.Max(0, player.Time);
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
                if (disposed || closing || player is null) return;
                target = player;
                source = media;

                /// While paused the native player is stopped, so a seek only
                /// moves the saved resume position. The frame updates when
                /// playback restarts from there.
                if (paused) {
                    pausedTimeMs = seek;
                    applyingSeekMs = seek;
                    restartSeekMs = seek;
                    return;
                }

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
        try {
            /// Single-threaded decoding avoids libavcodec frame-thread
            /// teardown races that log get_buffer()/thread_get_buffer() errors
            /// when the player is stopped or the LibVLC instance is released.
            lib = new LibVLC("--no-video-title-show", "--avcodec-hw=none", "--avcodec-threads=1", "--quiet", "--intf=dummy");
            media = new LibVLCSharp.Shared.Media(lib, path, FromType.FromPath);
            player = new MediaPlayer(lib);
            player.SetVideoFormatCallbacks(formatCb, cleanupCb);
            player.SetVideoCallbacks(lockCb, unlockCb, displayCb);
            player.EncounteredError += Player_EncounteredError;
            player.Playing += Player_Playing;
            player.Paused += Player_Paused;
            player.Stopped += Player_Stopped;
            player.EndReached += Player_EndReached;
            player.TimeChanged += Player_TimeChanged;
            player.LengthChanged += Player_TimeChanged;
            int startVolume;
            lock (sync) startVolume = volume;
            player.Volume = startVolume;

            if (!player.Play(media)) {
                error = "Could not start playback.";
                return false;
            }
            error = null;
            return true;
        } catch (Exception ex) {
            error = ex.Message;
            return false;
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
        MediaPlayer? target;
        LibVLCSharp.Shared.Media? source;
        long seek = 0;
        lock (sync) {
            if (disposed || closing || player is null) return;
            target = player;
            source = media;

            if (paused) {
                /// LibVLC's pause leaves audio buffered for a noticeable delay
                /// after pausing and can resume silently on Windows. Pause
                /// therefore really stops the input; resume starts a fresh
                /// input at the paused position so audio comes back cleanly.
                paused = false;
                seek = Math.Max(0, pausedTimeMs);
                hasEnded = false;
            } else if (hasEnded) {
                seek = 0;
                hasEnded = false;
            } else if (restarting || target.IsPlaying) {
                return;
            } else {
                seek = applyingSeekMs >= 0 ? applyingSeekMs : Math.Max(0, safeTime(target));
                hasEnded = false;
            }

            restarting = true;
            restartSeekMs = seek;
            applyingSeekMs = seek;
            restartToken++;
        }
        try {
            if (source is not null) {
                if (!target.Play(source)) {
                    target.Media = source;
                    target.Play();
                }
            } else {
                target.Play();
            }
            int targetVolume;
            lock (sync) {
                if (disposed || closing) return;
                targetVolume = volume;
            }
            target.Volume = targetVolume;
        } catch {
            lock (sync) {
                restarting = false;
                restartSeekMs = -1;
                applyingSeekMs = -1;
            }
        }
    }


    public void Pause () {
        MediaPlayer? target;
        lock (sync) {
            if (disposed || closing || player is null || paused || hasEnded) return;
            long time = applyingSeekMs >= 0 ? applyingSeekMs : safeTime(player);
            try {
                long length = player.Length;
                if (length > 0) knownLength = length;
            } catch { }
            paused = true;
            pausedTimeMs = Math.Max(0, time);
            applyingSeekMs = pausedTimeMs;
            hasEnded = false;
            restarting = false;
            restartSeekMs = pausedTimeMs;
            restartToken++;
            target = player;
        }
        /// Stop instead of SetPause: Stop flushes the audio output right away
        /// and cannot leave the decoder paused with sound still draining. The
        /// last displayed frame stays on the surface until playback resumes.
        try { target.Stop(); } catch { }
    }


    private static long safeTime (MediaPlayer player) {
        try { return Math.Max(0, player.Time); } catch { return 0; }
    }

    public void TogglePlayPause () {
        if (IsPlaying) Pause();
        else Play();
    }


    private void Player_EncounteredError (object? sender, EventArgs e) {
        bool raise;
        lock (sync) {
            raise = !disposed && !closing && !failureRaised;
            failureRaised = raise;
        }
        if (raise) {
            try { Failed?.Invoke("Could not play this video."); } catch { }
        }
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
        if (applySeek) ThreadPool.QueueUserWorkItem(_ => ApplyRestartSeek(token));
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
            target.Volume = targetVolume;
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
            if (disposed || closing || buffer == IntPtr.Zero || work is null || bufferSize <= 0 || work.Length < bufferSize) return;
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
        }

        try {
            if (Dispatcher.UIThread.CheckAccess()) Surface.Frame = null;
            else Dispatcher.UIThread.Post(() => Surface.Frame = null);
        } catch { }

        /// Stop and release LibVLC off the UI thread: Stop can wait for the
        /// native threads (especially while paused), which made closing the
        /// viewer or window hang until teardown finished.
        ThreadPool.QueueUserWorkItem(_ => DisposeNative(playerToStop, mediaToDispose, libToDispose));
    }


    private void DisposeNative (MediaPlayer? playerToStop, LibVLCSharp.Shared.Media? mediaToDispose, LibVLC? libToDispose) {
        if (playerToStop is not null) {
            try {
                playerToStop.EncounteredError -= Player_EncounteredError;
                playerToStop.Playing -= Player_Playing;
                playerToStop.Paused -= Player_Paused;
                playerToStop.Stopped -= Player_Stopped;
                playerToStop.EndReached -= Player_EndReached;
                playerToStop.TimeChanged -= Player_TimeChanged;
                playerToStop.LengthChanged -= Player_TimeChanged;
            } catch { }
            try { playerToStop.Stop(); } catch { }
            try { playerToStop.Dispose(); } catch { }
        }
        try { mediaToDispose?.Dispose(); } catch { }
        try { libToDispose?.Dispose(); } catch { }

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
