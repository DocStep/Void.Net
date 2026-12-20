using System;
using System.Collections.Concurrent;
using VoidNet;

namespace AvaloniaUI;


/// <summary>
/// UI-visible state for active uploads/downloads, keyed by file guid.
/// <see cref="NetClient.de_File_Transfer"/> events update it; message rows
/// read it to render a progress card while a file is in flight.
/// </summary>
public static class FileTransfers {
    private sealed class MutableState {
        public bool UploadActive;
        public long UploadDone;
        public long UploadTotal;
        public bool DownloadActive;
        public long DownloadDone;
        public long DownloadTotal;
    }

    public sealed class Snapshot {
        public bool UploadActive { get; init; }
        public long UploadDone { get; init; }
        public long UploadTotal { get; init; }
        public bool DownloadActive { get; init; }
        public long DownloadDone { get; init; }
        public long DownloadTotal { get; init; }

        public bool IsActive => UploadActive || DownloadActive;
        public bool IsUpload => UploadActive;
        public long Done => UploadActive ? UploadDone : DownloadDone;
        public long Total => UploadActive ? UploadTotal : DownloadTotal;
    }

    private static readonly object gate = new();
    private static readonly ConcurrentDictionary<Guid, MutableState> states = new();

    public static event Action<Guid>? Changed;


    public static void Update (Guid fileGuid, FileTransferPhase phase, FileTransferStatus status, long done, long total) {
        if (fileGuid == Guid.Empty) return;
        lock (gate) {
            if (!states.TryGetValue(fileGuid, out MutableState? state)) {
                state = new MutableState();
                states[fileGuid] = state;
            }

            bool upload = phase == FileTransferPhase.Upload;
            if (status == FileTransferStatus.Progress) {
                if (upload) {
                    state.UploadActive = true;
                    state.UploadDone = Math.Max(0, done);
                    state.UploadTotal = Math.Max(0, total);
                } else {
                    state.DownloadActive = true;
                    state.DownloadDone = Math.Max(0, done);
                    state.DownloadTotal = Math.Max(0, total);
                }
            } else {
                if (upload) {
                    state.UploadActive = false;
                    if (status == FileTransferStatus.Completed && total > 0) state.UploadDone = total;
                } else {
                    state.DownloadActive = false;
                    if (status == FileTransferStatus.Completed && total > 0) state.DownloadDone = total;
                }
                if (!state.UploadActive && !state.DownloadActive)
                    states.TryRemove(fileGuid, out _);
            }
        }
        try {
            Changed?.Invoke(fileGuid);
        } catch {
            /// Listener failures must not break netcode callbacks.
        }
    }


    public static Snapshot? Get (Guid fileGuid) {
        if (fileGuid == Guid.Empty) return null;
        lock (gate) {
            if (!states.TryGetValue(fileGuid, out MutableState? state)) return null;
            if (!state.UploadActive && !state.DownloadActive) return null;
            return new Snapshot {
                UploadActive = state.UploadActive,
                UploadDone = state.UploadDone,
                UploadTotal = state.UploadTotal,
                DownloadActive = state.DownloadActive,
                DownloadDone = state.DownloadDone,
                DownloadTotal = state.DownloadTotal,
            };
        }
    }


    public static void Clear () {
        lock (gate) states.Clear();
    }
}
