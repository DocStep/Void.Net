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
    private readonly object nativeAccess = new();
    private readonly MediaPlayer.LibVLCVideoFormatCb formatCb;
    private int callbackToken;

    private static readonly MediaPlayer.LibVLCVideoCleanupCb cleanupCb = StaticCleanup;
    private static readonly MediaPlayer.LibVLCVideoLockCb lockCb = StaticLock;
    private static readonly MediaPlayer.LibVLCVideoUnlockCb unlockCb = StaticUnlock;
    private static readonly MediaPlayer.LibVLCVideoDisplayCb displayCb = StaticDisplay;

    private MediaPlayer? player;
    private LibVLCSharp.Shared.Media? media;
    private string? mediaPath;
    /// All sessions share one native queue: tearing a player down and starting
    /// another (on pause/resume, or closing one video and opening it again)
    /// must never overlap inside LibVLC.
    private static readonly object nativeQueueGate = new();
    private static Task nativeQueue = Task.CompletedTask;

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
    private bool endedWhilePaused;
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
            MediaPlayer? target = null;
            lock (nativeAccess) {
                lock (sync) {
                    volume = clamped;
                    if (!disposed && !closing && player is not null)
                        target = player;
                }
                if (target is not null) {
                    try { target.Volume = clamped; } catch { }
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
            MediaPlayer? target = null;
            LibVLCSharp.Shared.Media? source = null;
            bool restart = false;
            bool startRestart = false;
            bool pausedSeek = false;
            bool pausedNoPlayer = false;
            long seek = Math.Max(0, value);
            lock (sync) {
                if (disposed || closing) return;

                /// While paused the native player stays alive at the paused
                /// frame; move its input position so resuming continues from
                /// the requested spot without rebuilding the player.
                if (paused) {
                    pausedTimeMs = seek;
                    applyingSeekMs = seek;
                    restartSeekMs = -1;
                    if (player is not null) {
                        target = player;
                        pausedSeek = true;
                    } else {
                        pausedNoPlayer = true;
                    }
                } else if (player is null) {
                    /// Resume is still building the fresh native player.
                    if (restarting) {
                        restartSeekMs = seek;
                        applyingSeekMs = seek;
                    }
                } else {
                    target = player;
                    source = media;

                    if (hasEnded || restarting) {
                        restart = true;
                        if (hasEnded) {
                            /// After EndReached LibVLC ignores a plain Play()/seek until a
                            /// fresh media is assigned. Restart so the requested position
                            /// takes effect once the Playing event fires.
                            hasEnded = false;
                            if (!restarting) {
                                restarting = true;
                                restartToken++;
                                startRestart = true;
                            }
                        }
                        restartSeekMs = seek;
                        applyingSeekMs = seek;
                    }
                }
            }
            if (pausedSeek && target is not null) {
                MediaPlayer seekTarget = target;
                QueueNative(() => {
                    lock (nativeAccess) {
                        lock (sync) {
                            if (disposed || closing || !ReferenceEquals(player, seekTarget)) return;
                        }
                        try { seekTarget.Time = seek; } catch { }
                    }
                });
                return;
            }
            if (pausedNoPlayer) return;
            if (!restart) {
                if (target is null) return;
                MediaPlayer seekTarget = target;
                /// Seeks are queued off the UI thread: a seek near the end of a
                /// clip can wait on the native input thread.
                QueueNative(() => {
                    lock (nativeAccess) {
                        lock (sync) {
                            if (disposed || closing || !ReferenceEquals(player, seekTarget)) return;
                        }
                        try { seekTarget.Time = seek; } catch { }
                    }
                });
                return;
            }
            if (!startRestart || target is null) return;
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
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) {
            error = "The video file is no longer available.";
            return false;
        }
        if (!VlcRuntime.EnsureCore(out error)) return false;
        /// Native players are created lazily when Play() runs, on the shared
        /// native queue. Keeping creation off the UI thread and behind any
        /// still-running teardown from the previous video prevents LibVLC
        /// handle lifetimes from overlapping.
        lock (sync) {
            if (disposed || closing) {
                error = "Player was closed.";
                return false;
            }
            mediaPath = path;
            error = null;
            return true;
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


    private void DisposePlayerHandles (MediaPlayer? target, LibVLCSharp.Shared.Media? source) {
        if (target is not null) {
            DetachPlayerEvents(target);
            /// Let the decoder drain before Stop(): stopping while libavcodec
            /// still holds a frame makes H.264/HEVC log get_buffer()/no frame
            /// errors (and can crash native teardown). Pause from the native
            /// queue thread; the UI has already been told we are paused.
            try { target.SetPause(true); } catch { }
            try { Thread.Sleep(100); } catch { }
            try { target.Stop(); } catch { }
            try { target.Dispose(); } catch { }
        }
        try { source?.Dispose(); } catch { }
    }


    private static void QueueNative (Action action) {
        lock (nativeQueueGate) {
            nativeQueue = nativeQueue.ContinueWith(_ => {
                try { action(); } catch { }
            }, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
        }
    }


    /// <summary>
    /// Waits for native player creation/teardown already queued to finish.
    /// Called while the app window is closing so LibVLC's decoder/vout threads
    /// are stopped before the process exits.
    /// </summary>
    public static bool WaitForNativeIdle (int timeoutMs) {
        Task pending;
        lock (nativeQueueGate) pending = nativeQueue;
        try { return pending.Wait(timeoutMs); } catch { return false; }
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
        long time = Math.Max(0, milliseconds);
        lock (sync) {
            if (disposed || closing) return;
            target = player;
            if (target is not null && paused) {
                pausedTimeMs = time;
                applyingSeekMs = time;
                restartSeekMs = -1;
            }
        }
        if (target is null) return;
        MediaPlayer seekTarget = target;
        /// Queue preview seeks too so dragging the slider near the end of a
        /// clip never blocks the UI thread on the native input thread.
        QueueNative(() => {
            lock (nativeAccess) {
                lock (sync) {
                    if (disposed || closing || !ReferenceEquals(player, seekTarget)) return;
                }
                try {
                    long length = Math.Max(0, seekTarget.Length);
                    if (length > 0)
                        seekTarget.Position = (float)Math.Clamp((double)time / length, 0.0, 1.0);
                    else
                        seekTarget.Time = time;
                } catch {
                    /// Seek rejected (e.g. while not yet seekable).
                }
            }
        });
    }


    public void Play () {
        MediaPlayer? target = null;
        LibVLCSharp.Shared.Media? source = null;
        long seek = 0;
        int token = 0;
        bool needCreate = false;
        bool resumeNative = false;
        lock (sync) {
            if (disposed || closing) return;

            if (paused) {
                /// Keep the paused native player and unpause it in place:
                /// rebuilding a fresh MediaPlayer starts on its first frame
                /// and has to seek back, which flashes/jerks on resume.
                paused = false;
                bool endedNatively = endedWhilePaused;
                endedWhilePaused = false;
                seek = Math.Max(0, pausedTimeMs);
                hasEnded = false;
                restarting = true;
                restartToken++;
                token = restartToken;
                if (player is null) {
                    restartSeekMs = seek;
                    applyingSeekMs = seek;
                    needCreate = true;
                } else if (endedNatively) {
                    /// The decoder reached EndReached before the queued pause
                    /// landed. A paused player at EOF cannot be unpaused, so
                    /// restart its input and seek back to the paused spot.
                    restartSeekMs = seek;
                    applyingSeekMs = seek;
                    target = player;
                    source = media;
                } else {
                    restartSeekMs = -1;
                    applyingSeekMs = seek;
                    target = player;
                    source = media;
                    resumeNative = true;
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
                if (player is null) {
                    /// First playback: native handles are created lazily on
                    /// the shared native queue when Play() runs.
                    seek = applyingSeekMs >= 0 ? applyingSeekMs : Math.Max(0, pausedTimeMs);
                    hasEnded = false;
                    restarting = true;
                    restartSeekMs = seek;
                    applyingSeekMs = seek;
                    restartToken++;
                    token = restartToken;
                    needCreate = true;
                } else {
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
        }

        if (needCreate) {
            QueueCreateAndPlay(token);
            return;
        }
        if (resumeNative) {
            QueueNative(() => ResumeNative(target!, token));
            return;
        }

        lock (nativeAccess) {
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
    }


    private void ResumeNative (MediaPlayer target, int token) {
        bool skip = false;
        bool applySeek = false;
        int targetVolume = 100;
        lock (nativeAccess) {
            lock (sync) {
                if (disposed || closing || paused || token != restartToken || !ReferenceEquals(player, target)) {
                    skip = true;
                } else {
                    targetVolume = volume;
                }
            }
            if (!skip) {
                /// Unmute and restore volume around the native unpause so the
                /// paused player resumes with sound and at the exact frame.
                try {
                    ApplyAudioState(target, targetVolume);
                    target.SetPause(false);
                    ApplyAudioState(target, targetVolume);
                } catch {
                    lock (sync) {
                        if (!disposed && !closing && token == restartToken && ReferenceEquals(player, target)) {
                            paused = true;
                            pausedTimeMs = applyingSeekMs >= 0 ? applyingSeekMs : Math.Max(0, safeTime(target));
                            applyingSeekMs = pausedTimeMs;
                            restarting = false;
                            restartSeekMs = -1;
                        }
                    }
                    skip = true;
                }
            }
            if (!skip) {
                lock (sync) {
                    if (!disposed && !closing && !paused && token == restartToken &&
                        ReferenceEquals(player, target)) {
                        if (restartSeekMs >= 0) {
                            /// A seek arrived between Play() and this queued
                            /// unpause; finish it like a restart-seek.
                            if (restartScheduledToken != token) {
                                restartScheduledToken = token;
                                applySeek = true;
                            }
                        } else {
                            applyingSeekMs = -1;
                            restarting = false;
                        }
                    }
                }
            }
        }
        if (skip) return;
        try { TimeChanged?.Invoke(); } catch { }
        try { PlayingChanged?.Invoke(); } catch { }
        if (applySeek) QueueNative(() => ApplyRestartSeek(token));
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
            if (!VlcRuntime.TryGetPlayback(out LibVLC? sharedLib, out string? coreError) || sharedLib is null) {
                ResetRestartAfterFailure(token);
                RaiseFailed(string.IsNullOrWhiteSpace(coreError)
                    ? "In-app video playback is not available."
                    : "In-app video playback is not available: " + coreError);
                return;
            }

            LibVLCSharp.Shared.Media? newMedia = null;
            MediaPlayer? newPlayer = null;
            int newToken = NativeVideoCallbacks.Register(this);
            bool assigned = false;
            bool cleanupNeeded = true;
            string? failure = null;
            bool cancelled = false;
            lock (nativeAccess) {
                try {
                    newMedia = new LibVLCSharp.Shared.Media(sharedLib, path, FromType.FromPath);
                    newPlayer = new MediaPlayer(sharedLib);
                    newPlayer.SetVideoFormatCallbacks(formatCb, cleanupCb);
                    newPlayer.SetVideoCallbacks(lockCb, unlockCb, displayCb);
                    AttachPlayerEvents(newPlayer);
                    ApplyAudioState(newPlayer, startVolume);

                    lock (sync) {
                        if (!disposed && !closing && !paused && token == restartToken &&
                            restarting && player is null) {
                            callbackToken = newToken;
                            media = newMedia;
                            player = newPlayer;
                            assigned = true;
                        }
                    }
                    if (!assigned) {
                        DisposePlayerHandles(newPlayer, newMedia);
                        cleanupNeeded = false;
                        cancelled = true;
                    } else {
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
                            bool owned;
                            lock (sync) {
                                owned = ReferenceEquals(player, newPlayer);
                                if (owned) {
                                    player = null;
                                    media = null;
                                }
                            }
                            /// If closing took the player away, its queued
                            /// teardown owns the native handles and disposes
                            /// them exactly once.
                            if (owned) {
                                DisposePlayerHandles(newPlayer, newMedia);
                                ClearCallbackToken(newToken);
                            }
                            cleanupNeeded = false;
                            ResetRestartAfterFailure(token);
                            failure = "Could not start playback.";
                        }
                    }
                } catch (Exception ex) {
                    bool owned = false;
                    lock (sync) {
                        if (assigned && ReferenceEquals(player, newPlayer)) {
                            player = null;
                            media = null;
                            owned = true;
                        }
                    }
                    if (cleanupNeeded && (!assigned || owned))
                        DisposePlayerHandles(newPlayer, newMedia);
                    if (owned) ClearCallbackToken(newToken);
                    ResetRestartAfterFailure(token);
                    failure = "In-app video playback failed: " + ex.Message;
                }
                if (!assigned || failure is not null)
                    NativeVideoCallbacks.Unregister(newToken);
            }
            if (cancelled) return;
            if (failure is not null) RaiseFailed(failure);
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
        MediaPlayer? target = null;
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
                target = player;
            }
            /// Keep the native player alive and pause it in place. Tearing the
            /// player down here made resume rebuild it from the first frame
            /// (visible jump/jerk) and blocked the native queue near the end of
            /// a clip, freezing playback controls.
            paused = true;
            endedWhilePaused = false;
            pausedTimeMs = Math.Max(0, time);
            applyingSeekMs = pausedTimeMs;
            hasEnded = false;
            restarting = false;
            restartSeekMs = -1;
            restartToken++;
        }
        if (target is null) return;

        MediaPlayer pauseTarget = target;
        /// Silence the audio output synchronously when the native lock is free
        /// so buffered sound stops with the click; pausing itself is queued so
        /// a busy native thread (e.g. near EndReached) never freezes the UI.
        if (Monitor.TryEnter(nativeAccess)) {
            try {
                lock (sync) {
                    if (disposed || closing || !ReferenceEquals(player, pauseTarget)) return;
                }
                try { pauseTarget.Mute = true; } catch { }
                try { pauseTarget.Volume = 0; } catch { }
            } finally {
                Monitor.Exit(nativeAccess);
            }
        }
        QueueNative(() => {
            lock (nativeAccess) {
                lock (sync) {
                    if (disposed || closing || !ReferenceEquals(player, pauseTarget)) return;
                }
                try { pauseTarget.Mute = true; } catch { }
                try { pauseTarget.Volume = 0; } catch { }
                try { pauseTarget.SetPause(true); } catch { }
            }
        });
    }


    private void ClearCallbackToken (int token) {
        lock (sync) {
            if (callbackToken == token) callbackToken = 0;
        }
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
        bool skip = false;
        lock (nativeAccess) {
            MediaPlayer? target = null;
            long seek = 0;
            int targetVolume = 0;
            lock (sync) {
                if (disposed || closing || paused || token != restartToken || player is null) {
                    skip = true;
                } else {
                    target = player;
                    seek = restartSeekMs;
                    targetVolume = volume;
                    if (seek < 0) seek = 0;
                }
            }
            if (!skip) {
                try {
                    ApplyAudioState(target!, targetVolume);
                    long length = Math.Max(0, target!.Length);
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
            }
        }
        if (skip) return;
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
            if (disposed || closing) return;
            if (paused) {
                /// The pause was requested just before the clip ended and the
                /// native pause had not applied yet. Remember it so Play can
                /// restart the input and seek back instead of staying stuck.
                endedWhilePaused = true;
                return;
            }
            hasEnded = true;
            endedWhilePaused = false;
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
            if (disposed || callbackToken == 0) return 0;
            opaque = new IntPtr(callbackToken);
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


    private static void StaticCleanup (ref IntPtr opaque) {
        /// The frame buffer is intentionally left allocated here. LibVLC calls
        /// Cleanup while the video output is being torn down, but frame-threaded
        /// decoders (e.g. H.264) can still ask for a picture buffer afterwards;
        /// returning a freed/null plane makes them log "get_buffer() failed".
        /// The buffer is released in Dispose once the native player is gone.
    }


    private static IntPtr StaticLock (IntPtr opaque, IntPtr planes) {
        if (!NativeVideoCallbacks.TryResolve<VideoPlayerSession>(opaque, out VideoPlayerSession session))
            return IntPtr.Zero;
        return session.LockCore(planes);
    }


    private static void StaticUnlock (IntPtr opaque, IntPtr picture, IntPtr planes) {
    }


    private static void StaticDisplay (IntPtr opaque, IntPtr picture) {
        if (NativeVideoCallbacks.TryResolve<VideoPlayerSession>(opaque, out VideoPlayerSession session))
            session.DisplayCore();
    }


    private IntPtr LockCore (IntPtr planes) {
        lock (sync) {
            if (disposed || buffer == IntPtr.Zero) return IntPtr.Zero;
            Marshal.WriteIntPtr(planes, buffer);
            return buffer;
        }
    }


    private void DisplayCore () {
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
        int tokenToDrop;
        lock (sync) {
            if (disposed || closing) return;
            /// Keep native callbacks alive until the native player is gone:
            /// LibVLC may still call Lock/Display/Cleanup while shutting down,
            /// and returning an invalid plane during teardown can crash it.
            closing = true;
            restartToken++;
            playerToStop = player;
            mediaToDispose = media;
            tokenToDrop = callbackToken;
            player = null;
            media = null;
        }

        try {
            if (Dispatcher.UIThread.CheckAccess()) Surface.Frame = null;
            else Dispatcher.UIThread.Post(() => Surface.Frame = null);
        } catch { }

        /// Queue teardown behind any native work already in flight, including
        /// teardown from another session, so a player can never be created
        /// while the previous one is still shutting down.
        /// Stop/Dispose run off the UI thread so closing is immediate.
        QueueNative(() => DisposeNative(playerToStop, mediaToDispose, tokenToDrop));
    }


    private void DisposeNative (MediaPlayer? playerToStop, LibVLCSharp.Shared.Media? mediaToDispose, int tokenToDrop) {
        lock (nativeAccess) {
            DisposePlayerHandles(playerToStop, mediaToDispose);

            lock (sync) {
                disposed = true;
                player = null;
                media = null;
                callbackToken = 0;
                /// Safe to release now: the player and its decoders are gone.
                FreeBufferLocked();
                work = null;
                upload = null;
                hasFrame = false;
            }
            NativeVideoCallbacks.Unregister(tokenToDrop);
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
