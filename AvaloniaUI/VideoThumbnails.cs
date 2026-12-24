using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using LibVLCSharp.Shared;

namespace AvaloniaUI;


/// <summary>
/// Extracts the first decoded frame of a video into a small cached bitmap.
/// Runs LibVLC with memory video callbacks so no window is ever created and
/// the UI thread is not involved until the frame is ready.
/// </summary>
public static class VideoThumbnails {
    private const int maxWidth = 480;
    private const int maxHeight = 360;

    private sealed class CacheEntry {
        public long Length;
        public DateTime WriteUtc;
        public Bitmap? Bitmap;
    }

    private static readonly object cacheLock = new();
    private static readonly Dictionary<string, CacheEntry> cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> pending = new(StringComparer.OrdinalIgnoreCase);
    private static readonly SemaphoreSlim extractGate = new(1, 1);

    /// Raised (from a worker thread) after a thumbnail finishes extracting.
    /// Listeners should marshal to the UI thread.
    public static event Action<string>? ThumbnailReady;


    /// Returns a cached thumbnail when available; otherwise starts extraction
    /// in the background and returns null.
    public static Bitmap? TryGetBitmap (string path) {
        if (string.IsNullOrWhiteSpace(path)) return null;
        long length;
        DateTime writeUtc;
        try {
            FileInfo info = new FileInfo(path);
            if (!info.Exists || info.Length <= 0) return null;
            length = info.Length;
            writeUtc = info.LastWriteTimeUtc;
        } catch {
            return null;
        }

        lock (cacheLock) {
            if (cache.TryGetValue(path, out CacheEntry? entry) &&
                entry.Length == length && entry.WriteUtc == writeUtc) {
                return entry.Bitmap;
            }
            if (pending.Contains(path)) return null;
            pending.Add(path);
        }

        /// Extraction blocks on LibVLC frame decoding; keep it off the UI
        /// thread so rendering a video row never stalls the window.
        _ = Task.Run(() => ExtractAsync(path, length, writeUtc));
        return null;
    }


    /// Drops cached thumbnails so stale paths are not retained forever.
    public static void ClearCache () {
        lock (cacheLock) cache.Clear();
    }


    private static async Task ExtractAsync (string path, long length, DateTime writeUtc) {
        byte[]? data = null;
        int width = 0;
        int height = 0;
        try {
            await extractGate.WaitAsync().ConfigureAwait(false);
            try {
                if (VlcRuntime.EnsureCore(out _))
                    data = ExtractCore(path, out width, out height);
            } finally {
                extractGate.Release();
            }
        } catch {
            data = null;
        }

        Bitmap? bitmap = null;
        if (data is not null && width > 1 && height > 1) {
            try {
                bitmap = await Dispatcher.UIThread.InvokeAsync(() => CreateBitmap(data, width, height));
            } catch {
                bitmap = null;
            }
        }

        lock (cacheLock) {
            pending.Remove(path);
            if (cache.Count >= 48) {
                List<string> keys = new List<string>(cache.Keys);
                for (int i = 0; i < keys.Count / 4; i++) cache.Remove(keys[i]);
            }
            cache[path] = new CacheEntry { Length = length, WriteUtc = writeUtc, Bitmap = bitmap };
        }

        try {
            ThumbnailReady?.Invoke(path);
        } catch {
            /// UI listeners must not crash the extraction worker.
        }
    }


    private static byte[]? ExtractCore (string path, out int width, out int height) {
        width = 0;
        height = 0;
        if (!VlcRuntime.TryGetThumbnail(out LibVLC? lib, out _) || lib is null) return null;
        using Media media = new Media(lib, path, FromType.FromPath);
        using ThumbnailCapture capture = new ThumbnailCapture(maxWidth, maxHeight);

        bool ready;
        using (MediaPlayer player = new MediaPlayer(lib)) {
            player.EncounteredError += (_, _) => capture.Cancel();
            player.SetVideoFormatCallbacks(capture.FormatCb, capture.CleanupCb);
            player.SetVideoCallbacks(capture.LockCb, capture.UnlockCb, capture.DisplayCb);

            if (!player.Play(media)) return null;
            ready = capture.WaitForFrame(8000);
            /// Pause and give frame-threaded decoders time to finish so LibVLC
            /// does not tear the video output down mid-decode (which makes
            /// libavcodec log get_buffer() errors).
            try { player.SetPause(true); } catch { }
            Thread.Sleep(100);
            try { player.Stop(); } catch { }
        }
        if (!ready) return null;
        return capture.GetFrame(out width, out height);
    }


    private static Bitmap CreateBitmap (byte[] bgra, int width, int height) {
        WriteableBitmap bitmap = new WriteableBitmap(
            new PixelSize(width, height),
            new Vector(96, 96),
            PixelFormat.Bgra8888,
            AlphaFormat.Opaque);
        int rowBytes = width * 4;
        using (ILockedFramebuffer buffer = bitmap.Lock()) {
            if (buffer.RowBytes == rowBytes) {
                Marshal.Copy(bgra, 0, buffer.Address, rowBytes * height);
            } else {
                for (int y = 0; y < height; y++)
                    Marshal.Copy(bgra, y * rowBytes, buffer.Address + y * buffer.RowBytes, rowBytes);
            }
        }
        return bitmap;
    }


    private sealed class ThumbnailCapture : IDisposable {
        private readonly int limitWidth;
        private readonly int limitHeight;
        private readonly object sync = new();
        private readonly ManualResetEventSlim frameReady = new(false);
        private readonly int callbackToken;

        public readonly MediaPlayer.LibVLCVideoFormatCb FormatCb;
        public readonly MediaPlayer.LibVLCVideoCleanupCb CleanupCb;
        public readonly MediaPlayer.LibVLCVideoLockCb LockCb;
        public readonly MediaPlayer.LibVLCVideoUnlockCb UnlockCb;
        public readonly MediaPlayer.LibVLCVideoDisplayCb DisplayCb;

        private IntPtr buffer;
        private int bufferSize;
        private int frameWidth;
        private int frameHeight;
        private byte[]? raw;
        private byte[]? bgra;
        private int resultWidth;
        private int resultHeight;
        private bool stored;
        private bool disposed;
        private bool cancelled;


        public ThumbnailCapture (int maxWidth, int maxHeight) {
            limitWidth = maxWidth;
            limitHeight = maxHeight;
            callbackToken = NativeVideoCallbacks.Register(this);
            FormatCb = Format;
            CleanupCb = StaticCleanup;
            LockCb = StaticLock;
            UnlockCb = StaticUnlock;
            DisplayCb = StaticDisplay;
        }


        public void Cancel () {
            lock (sync) cancelled = true;
            try { frameReady.Set(); } catch (ObjectDisposedException) { }
        }


        public bool WaitForFrame (int timeoutMs) {
            if (!frameReady.Wait(timeoutMs)) return false;
            lock (sync) return stored && !disposed;
        }


        public byte[]? GetFrame (out int width, out int height) {
            lock (sync) {
                width = resultWidth;
                height = resultHeight;
                return stored ? bgra : null;
            }
        }


        private uint Format (ref IntPtr opaque, IntPtr chroma, ref uint width, ref uint height, ref uint pitches, ref uint lines) {
            opaque = new IntPtr(callbackToken);
            lock (sync) {
                if (disposed || cancelled) return 0;
                int inputWidth = width > 0 ? (int)width : 2;
                int inputHeight = height > 0 ? (int)height : 2;
                double scale = Math.Min(1.0, Math.Min((double)limitWidth / inputWidth, (double)limitHeight / inputHeight));
                int outWidth = Math.Max(2, (int)Math.Round(inputWidth * scale));
                int outHeight = Math.Max(2, (int)Math.Round(inputHeight * scale));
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
                raw = new byte[bufferSize];
                bgra = new byte[bufferSize];
                stored = false;
                return 1;
            }
        }


        private static void StaticCleanup (ref IntPtr opaque) {
            /// Keep the buffer alive until Dispose (after the native player is
            /// gone): LibVLC calls Cleanup during video output teardown while
            /// decoder threads may still ask for a picture buffer.
        }


        private static IntPtr StaticLock (IntPtr opaque, IntPtr planes) {
            if (!NativeVideoCallbacks.TryResolve<ThumbnailCapture>(opaque, out ThumbnailCapture capture))
                return IntPtr.Zero;
            return capture.LockCore(planes);
        }


        private static void StaticUnlock (IntPtr opaque, IntPtr picture, IntPtr planes) {
        }


        private static void StaticDisplay (IntPtr opaque, IntPtr picture) {
            if (NativeVideoCallbacks.TryResolve<ThumbnailCapture>(opaque, out ThumbnailCapture capture))
                capture.DisplayCore();
        }


        private IntPtr LockCore (IntPtr planes) {
            lock (sync) {
                if (disposed || cancelled || buffer == IntPtr.Zero) return IntPtr.Zero;
                Marshal.WriteIntPtr(planes, buffer);
                return buffer;
            }
        }


        private void DisplayCore () {
            bool signal = false;
            lock (sync) {
                if (disposed || cancelled || stored || buffer == IntPtr.Zero ||
                    raw is null || bgra is null || bufferSize <= 0) return;
                Marshal.Copy(buffer, raw, 0, bufferSize);
                /// RV32 is stored as B,G,R,A on little-endian, which already
                /// matches BGRA for the bitmap.
                for (int i = 0; i < raw.Length; i += 4) {
                    bgra[i] = raw[i];
                    bgra[i + 1] = raw[i + 1];
                    bgra[i + 2] = raw[i + 2];
                    bgra[i + 3] = 255;
                }
                resultWidth = frameWidth;
                resultHeight = frameHeight;
                stored = true;
                signal = true;
            }
            if (signal) {
                try { frameReady.Set(); } catch (ObjectDisposedException) { }
            }
        }


        private void FreeBufferLocked () {
            if (buffer != IntPtr.Zero) {
                Marshal.FreeHGlobal(buffer);
                buffer = IntPtr.Zero;
            }
            bufferSize = 0;
        }


        public void Dispose () {
            lock (sync) {
                if (disposed) return;
                disposed = true;
                FreeBufferLocked();
            }
            NativeVideoCallbacks.Unregister(callbackToken);
            try { frameReady.Set(); } catch (ObjectDisposedException) { }
            frameReady.Dispose();
        }


        private static void WriteChroma (IntPtr chroma, string code) {
            for (int i = 0; i < 4; i++)
                Marshal.WriteByte(chroma, i, (byte)code[i]);
        }
    }
}
