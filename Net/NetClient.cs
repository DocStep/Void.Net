using System;
using System.Collections.Generic;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Runtime.CompilerServices;
using System.Collections.ObjectModel;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace VoidNet;

public enum FileTransferPhase { Upload, Download }
public enum FileTransferStatus { Progress, Completed, Failed }


public class NetClient : NetMember {
    public NetClient () : base(Name) {
        instance = this;

        colorLog = ConsoleColor.DarkGray;
        colorLogInfo = ConsoleColor.Cyan;
        colorLogWarning = ConsoleColor.DarkYellow;
        colorLogError = ConsoleColor.Magenta;

        Config = Config.Init();
        RegisterPacketHandlers();

        Start(true);
    }
    public static NetClient instance = null;

    public const string Name = "Client";

    public Config Config;

    public TcpClient tcpClient;

    public Action de_Login_Accepted;
    public Action de_PasswordChange_Accepted;

    public Action<string> de_ConnectionAttempt;
    public Action<string> de_Connecting;
    public Action<string> de_Connected;
    public Action<string> de_NoServerBroadcaster;

    public Action<ObservableCollection<ClientInfo>> de_Sync_Login_All;
    public Action<Room> de_Sync_Room;

    public Action<ClientInfo> de_Sync_Login;

    public Action<Packet_Chat_Server> de_Chat_Server;
    public Action<Guid, Guid> de_Chat_Deleted;
    public Action<Room> de_Room_Updated;
    public Action<Guid> de_Room_Deleted;

    public Action<Guid> de_Chat_Message_Received;
    public Action<Packet_ServerMessage_Runtime> de_Chat_ServerMessage;
    public Action<string> de_Server_Message_Status;

    public Action<string> de_File_Server;
    public Action<string> de_File_Server_Finished;
    public Action<Packet_File_Server> de_File_Received;
    /// <summary> Progress/terminal events for chunked uploads and downloads. </summary>
    public Action<Guid, Guid, FileTransferPhase, FileTransferStatus, long, long> de_File_Transfer;
    public Action de_LoggedOut;
    //new public Action<string, int, int> de_PacketSendProgress;
    //new public Action<string, int, int> de_PacketReadProgress;

    private sealed class DownloadState {
        public Guid RoomGuid;
        public Guid FileGuid;
        public string Name;
        public long Size;
        public string FinalPath;
        public string TempPath;
        public long Received;
        public long LastReported;
        public long ProgressStep;
        public FileStream Stream;
        public bool Finished;
        public readonly object Sync = new object();
    }
    private readonly object transferGate = new object();
    private readonly Dictionary<Guid, DownloadState> activeDownloads = new Dictionary<Guid, DownloadState>();

    public Action<ClientInfo> de_Server_Client_Connect;
    public Action<ObservableCollection<ClientInfo>> de_Server_Client_Connect_All;
    public Action<int> de_Server_Client_Disconnect;

    public Action de_Connection_Lost;
    public Action de_Close;

    public Action de_Rehost;
    public bool doRehost = true;

    private int queue = -1;
    private volatile bool loggingOut = false;
    private volatile bool disconnecting = false;
    private readonly object logoutLock = new object();
    private readonly SemaphoreSlim loginsSaveLock = new SemaphoreSlim(1, 1);
    private string serverFingerprint = null;
    private TcpClient handlerClient = null;

    public ClientInfo SelfInfo => UsersAll.FirstOrDefault(x =>
        x is not null && string.Equals(x.login, Config?.login, StringComparison.OrdinalIgnoreCase));
    public bool IsLoggedIn => loginAccepted;
    private bool loginAccepted = false;

    /// True only after the TLS stream is installed and the receive loop is
    /// running. TcpClient.Connected turns true as soon as the raw socket
    /// connects, before the handshake finishes; auth packets sent in that
    /// window would corrupt the handshake on the plaintext stream.
    public bool IsConnectionReady => connectionReady;
    private volatile bool connectionReady = false;

    /// Auth request currently waiting for a server reply, so duplicate
    /// requests are ignored. Unknown accounts are not registered implicitly:
    /// the server answers NotRegistered and the UI points to the repeat-password
    /// field, which sends an explicit registration request.
    private enum AuthPhase { None, Login, PasswordChange }
    private readonly object authLock = new object();
    private AuthPhase authPhase = AuthPhase.None;


    public ObservableCollection<ClientInfo> UsersOnline = new ObservableCollection<ClientInfo>();
    public ObservableCollection<ClientInfo> UsersAll = new ObservableCollection<ClientInfo>();
    public static string guid_userName (Guid userGuid) {
        ClientInfo info = instance.UsersAll.FirstOrDefault(x => x.guid == userGuid);
        if (info is null) return string.Empty;
        return info.name;
    }
    public void UsersReset () {
        UsersOnline.Clear();
        UsersAll.Clear();
    }

    public ObservableCollection<Room> Rooms = new ObservableCollection<Room>();
    public List<Guid> RoomGuids = new List<Guid>();
    public Dictionary<Guid, string> RoomNames = new Dictionary<Guid, string>();
    public void RoomAdd (Room room) {
        if (room is null) return;

        int existing = RoomGuids.IndexOf(room.guid);
        if (0 <= existing) {
            Rooms[existing] = room;
        } else {
            Rooms.Add(room);
            RoomGuids.Add(room.guid);
        }
        RoomNames[room.guid] = room.name ?? string.Empty;
        try {
            room.Save();
        } catch (IOException ex) {
            /// A locked room file must not look like a socket failure to HandleClient
            LogError($"Room save failed:\n{ex.Message}");
        }
    }
    static bool MembersEqual (List<Guid>? a, List<Guid>? b) {
        if (ReferenceEquals(a, b)) return true;
        if (a is null || b is null || a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++)
            if (a[i] != b[i]) return false;
        return true;
    }
    public void RoomsReset () {
        Rooms.Clear();
        RoomGuids.Clear();
        RoomNames.Clear();
    }


    public void Reset () {
        loginAccepted = false;
        ResetAuthPhase();
        ResetTransfers();
        UsersReset();
        RoomsReset();
        queue = -1;

        de_Rehost?.Invoke();
    }




    /// Run the whole connection / receive loop on the thread pool. Starting it
    /// from a UI thread would otherwise capture the UI SynchronizationContext
    /// and run every socket continuation (including large file transfers) on
    /// the UI thread.
    public void Start (bool startHandler) {
        LogInfo(NetConfig.message_clientStart(guid));

        disconnecting = false;
        queue = -1;
        connectionReady = false;
        ResetAuthPhase();

        TcpClient previous = tcpClient;
        tcpClient = new TcpClient();
        if (previous is not null) {
            try { previous.Close(); } catch { }
            try { previous.Dispose(); } catch { }
        }

        _ = Task.Run(TryConnect);
    }

    private void EnsureHandler (TcpClient client) {
        if (ReferenceEquals(handlerClient, client)) return;
        handlerClient = client;
        _ = HandleClient(client, debug: NetConfig.consoleClient);
    }

    private static bool IsHex (string value) {
        if (string.IsNullOrEmpty(value)) return false;
        for (int i = 0; i < value.Length; i++) {
            char c = value[i];
            bool hex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
            if (!hex) return false;
        }
        return true;
    }

    public async Task<IPEndPoint> Discover (int port) {
        string message;
        serverFingerprint = null;
        using UdpClient udpClient = new UdpClient();
        udpClient.EnableBroadcast = true;
        IPEndPoint broadcast = new IPEndPoint(IPAddress.Broadcast, port);

        byte[] data = Encoding.UTF8.GetBytes(DISCOVER_MESSAGE);
        for (int i = 0; i < NetConfig.connectAttempts; i++) {
            await udpClient.SendAsync(data, data.Length, broadcast);

            using var cts = new CancellationTokenSource(NetConfig.connectDelay);
            try {
                var result = await udpClient.ReceiveAsync(cts.Token);
                string response = Encoding.UTF8.GetString(result.Buffer);

                /// Response: VOID_SERVER|<machineName>|<cert SHA-256 fingerprint>
                if (response.StartsWith(DISCOVER_MESSAGE_RESPONSE + "|", StringComparison.Ordinal)) {
                    string[] parts = response.Split('|');
                    if (parts.Length >= 3) {
                        string fingerprint = parts[2].Trim();
                        if (fingerprint.Length == 64 && IsHex(fingerprint)) {
                            serverFingerprint = fingerprint.ToUpperInvariant();
                            return result.RemoteEndPoint;
                        }
                    }
                }
            } catch (OperationCanceledException) {
                /// Timeout occurred, continue to next attempt
            }

            message = NetConfig.message_connectionAttempt(i+1);
            Log(message);
            de_ConnectionAttempt?.Invoke(message);
        }

        message = NetConfig.message_noBroadcaster;
        Log(message);
        de_NoServerBroadcaster?.Invoke(message);
        return null;
    }

    private async Task AuthenticateConnection (TcpClient client, string expectedFingerprint) {
        if (string.IsNullOrEmpty(expectedFingerprint))
            throw new IOException("Missing server certificate fingerprint");
        byte[] expected = Encoding.ASCII.GetBytes(expectedFingerprint);

        SslStream ssl = new SslStream(client.GetStream(), leaveInnerStreamOpen: false,
            (sender, certificate, chain, errors) => {
                if (certificate is null) return false;
                byte[] raw = certificate.GetRawCertData();
                string actual = Convert.ToHexString(SHA256.HashData(raw));
                byte[] actualBytes = Encoding.ASCII.GetBytes(actual);
                return actualBytes.Length == expected.Length &&
                       CryptographicOperations.FixedTimeEquals(actualBytes, expected);
            });
        try {
            await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions {
                TargetHost = "Void.Net",
                EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
                CertificateRevocationCheckMode = X509RevocationMode.NoCheck,
            });
            SetConnectionStream(client, ssl);
        } catch {
            ssl.Dispose();
            throw;
        }
    }




    public async Task TryConnect () {
        while (!disconnecting) {
            if (await Connect()) return;

            if (Config.host)
                await Server.NetServer.Start();

            /// Keep looking: the server may come up later, also when hosting is disabled
            await Task.Delay(NetConfig.connectionFailedDelay);
        }
    }
    public async Task<bool> Connect () {
        LogInfo(NetConfig.message_searchingServer);
        IPEndPoint serverEndPoint = await Discover(NetConfig.portBroadcaster);
        if (serverEndPoint == null) return false;
        string expectedFingerprint = serverFingerprint;

        if (tcpClient.Connected) {
            Log(NetConfig.message_alreadyConnectedLogin);
            IPEndPoint remote = (IPEndPoint)tcpClient.Client.RemoteEndPoint;
            if (remote.Address == serverEndPoint.Address && remote.Port == serverEndPoint.Port) {
                EnsureHandler(tcpClient);
                connectionReady = true;
                return true;
            }

            connectionReady = false;
            ResetAuthPhase();
            tcpClient.Close();
            tcpClient.Dispose();
            tcpClient = new TcpClient();
        }

        try {
            LogInfo(NetConfig.message_connectingTo(serverEndPoint.Address, NetConfig.port));
            de_Connecting?.Invoke(NetConfig.message_connecting);

            using var cts = new CancellationTokenSource(NetConfig.connectionTimeout);
            await tcpClient.ConnectAsync(serverEndPoint.Address, NetConfig.port, cts.Token);
            await AuthenticateConnection(tcpClient, expectedFingerprint);
            EnsureHandler(tcpClient);
            connectionReady = true;
            de_Connected?.Invoke(NetConfig.message_connected);
        } catch (Exception ex) {
            connectionReady = false;
            ResetAuthPhase();
            LogError(NetConfig.message_connectionFailedFull(ex));
            try { tcpClient.Close(); } catch { }
            try { tcpClient.Dispose(); } catch { }
            tcpClient = new TcpClient();
            await Task.Delay(NetConfig.connectionFailedDelay);
            return false;
        }

        return true;
    }


    public async void LoginRequest () {
        if (!IsConnectionReady) return;
        TcpClient connection;
        lock (authLock) {
            if (authPhase != AuthPhase.None || !IsConnectionReady) return;
            authPhase = AuthPhase.Login;
            connection = tcpClient;
        }
        Packet_Login_Request packet_Login_ClientRequest =
            new Packet_Login_Request(NetConfig.version, Config.login, Config.password, Config.host);
        bool sent = await SendMessage(connection, PacketTypes.Login_Request,
            packet_Login_ClientRequest.ToJson().ToPayload(), !NetConfig.consoleClient);
        if (!sent) ResetAuthPhaseIf(connection, AuthPhase.Login);
    }
    public async void ChangePassword () {
        if (!IsConnectionReady) return;
        TcpClient connection;
        lock (authLock) {
            if (authPhase != AuthPhase.None || !IsConnectionReady) return;
            authPhase = AuthPhase.PasswordChange;
            connection = tcpClient;
        }
        Packet_PasswordChange_Request packet_PasswordChange_Request = new Packet_PasswordChange_Request(Config.login,
            Config.password, Config.newPassword);
        bool sent = await SendMessage(connection, PacketTypes.ChangePassword_Client_Reqiest,
            packet_PasswordChange_Request.ToJson().ToPayload(), !NetConfig.consoleClient);
        if (!sent) ResetAuthPhaseIf(connection, AuthPhase.PasswordChange);
    }

    private void ResetAuthPhase () {
        lock (authLock) {
            authPhase = AuthPhase.None;
        }
    }

    /// Clear a pending request only if it still belongs to the same connection
    /// (a newer connection may already have started its own attempt).
    private void ResetAuthPhaseIf (TcpClient connection, AuthPhase phase) {
        lock (authLock) {
            if (authPhase == phase && ReferenceEquals(tcpClient, connection))
                authPhase = AuthPhase.None;
        }
    }

    /// Send the edited profile to the host; the host validates and broadcasts it back.
    public async void UpdateProfile (string name, string avatar, string colorUser, string colorChat) {
        ClientInfo packet = new ClientInfo();
        packet.guid = SelfInfo?.guid ?? Guid.Empty;
        packet.login = Config.login;
        packet.name = name ?? string.Empty;
        packet.avatar = avatar ?? string.Empty;
        packet.colorUser = colorUser ?? string.Empty;
        packet.colorChat = colorChat ?? string.Empty;
        packet.timestampLastChange = NetConfig.currectTimeLong;
        await SendMessage_Shared(tcpClient, PacketTypes.Profile_Update_Client, packet.ToJson().ToPayload());
    }

    /// <summary> Message id whose storage file this attachment shares. </summary>
    private static Guid FileStorageGuid (Packet_File_Server file) =>
        file.storageGuid == Guid.Empty ? file.guid : file.storageGuid;

    /// <summary> On-disk path for an attachment, resolving shared files and legacy names. </summary>
    private static string FileMessagePath (Room room, Packet_File_Server file) {
        Guid storage = FileStorageGuid(file);
        string name = file.name;
        if (storage != file.guid) {
            try {
                Packet_File_Server owner = room.Messages.OfType<Packet_File_Server>()
                    .FirstOrDefault(x => x.guid == storage);
                if (owner is not null) name = owner.name;
            } catch { }
        }
        return Dirs.chatFileResolvePath(room.guid.ToString(), file.guid, storage, name);
    }

    private static bool FileExistsWithSize (string path, long size) {
        try {
            return File.Exists(path) && new FileInfo(path).Length == size;
        } catch {
            return false;
        }
    }

    /// Ask the host to resend a file this client doesn't have on disk.
    public void RequestFile (Guid roomGuid, Guid fileGuid) {
        if (fileGuid == Guid.Empty) return;
        Room room = Rooms.FirstOrDefault(x => x.guid == roomGuid);
        Packet_File_Server file = room?.Messages?.OfType<Packet_File_Server>()
            .FirstOrDefault(x => x.guid == fileGuid);
        if (file is null) return;

        string name = Dirs.SanitizeFileName(file.name ?? string.Empty);
        if (string.IsNullOrWhiteSpace(name)) name = "file";
        string finalPath = FileMessagePath(room, file);
        DownloadState state;
        lock (transferGate) {
            if (activeDownloads.ContainsKey(fileGuid)) return;
            state = new DownloadState {
                RoomGuid = roomGuid,
                FileGuid = fileGuid,
                Name = name,
                Size = Math.Max(0, file.size),
                FinalPath = finalPath,
                TempPath = finalPath + ".part",
                ProgressStep = Math.Max(1, Math.Min(5L * 1024 * 1024, Math.Max(1, file.size / 200))),
            };
            activeDownloads[fileGuid] = state;
        }

        if (FileExistsWithSize(finalPath, state.Size)) {
            bool removed;
            lock (transferGate) removed = activeDownloads.Remove(fileGuid);
            if (removed) {
                state.Finished = true;
                NotifyFileTransfer(state.RoomGuid, state.FileGuid, state.Name,
                    FileTransferPhase.Download, FileTransferStatus.Completed, state.Size, state.Size);
                de_File_Received?.Invoke(file);
            }
            return;
        }

        NotifyFileTransfer(state.RoomGuid, state.FileGuid, state.Name,
            FileTransferPhase.Download, FileTransferStatus.Progress, 0, state.Size);
        _ = SendFileRequestAsync(state);
    }

    private async Task SendFileRequestAsync (DownloadState state) {
        try {
            Packet_File_Request request = new Packet_File_Request(state.RoomGuid, state.FileGuid);
            bool ok = await SendMessage(tcpClient, PacketTypes.File_Request,
                request.ToJson().ToPayload(), !NetConfig.consoleClient).ConfigureAwait(false);
            if (!ok) FailDownload(state, "request send failed");
        } catch (Exception ex) {
            LogWarning($"File_Request send failed: {ex.GetType().Name}");
            FailDownload(state, "request send failed");
        }
    }

    private bool IsActiveDownload (DownloadState state) {
        lock (transferGate) {
            return activeDownloads.TryGetValue(state.FileGuid, out DownloadState current) &&
                ReferenceEquals(current, state);
        }
    }

    private void NotifyFileTransfer (Guid roomGuid, Guid fileGuid, string name,
        FileTransferPhase phase, FileTransferStatus status, long done, long total) {
        try {
            de_File_Transfer?.Invoke(roomGuid, fileGuid, phase, status, done, total);
        } catch (Exception ex) {
            LogWarning($"File transfer callback error: {ex.GetType().Name}");
        }
        if (status == FileTransferStatus.Failed) return;
        if (done <= 0 && status != FileTransferStatus.Completed) return;
        try {
            if (phase == FileTransferPhase.Upload) de_PacketSendProgress_Shared?.Invoke(name, done, total);
            else de_PacketReadProgress_Shared?.Invoke(name, done, total);
        } catch { }
    }

    private bool RemoveDownload (DownloadState state, bool deleteTemp) {
        bool changed = false;
        lock (state.Sync) {
            if (!state.Finished) {
                state.Finished = true;
                changed = true;
            }
            try { state.Stream?.Dispose(); } catch { }
            state.Stream = null;
            if (deleteTemp) {
                try { if (File.Exists(state.TempPath)) File.Delete(state.TempPath); } catch { }
            }
        }
        lock (transferGate) {
            if (activeDownloads.TryGetValue(state.FileGuid, out DownloadState current) &&
                ReferenceEquals(current, state))
                activeDownloads.Remove(state.FileGuid);
        }
        return changed;
    }

    private void FailDownload (DownloadState state, string reason) {
        bool changed = RemoveDownload(state, deleteTemp: true);
        if (!changed) return;
        LogWarning($"File download failed: {state.Name} ({reason})");
        NotifyFileTransfer(state.RoomGuid, state.FileGuid, state.Name,
            FileTransferPhase.Download, FileTransferStatus.Failed, state.Received, state.Size);
    }

    private bool EnsureDownloadStream (DownloadState state) {
        if (state.Stream is not null) return true;
        try {
            Dirs.DirectoryExists(Dirs.chatFileFolderPath(state.RoomGuid.ToString()));
            string folder = Path.GetDirectoryName(state.TempPath);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            if (File.Exists(state.TempPath)) File.Delete(state.TempPath);
            state.Stream = new FileStream(state.TempPath, FileMode.Create, FileAccess.Write,
                FileShare.None, 64 * 1024, FileOptions.SequentialScan);
            return true;
        } catch (Exception ex) {
            LogWarning($"File download open failed: {state.Name} ({ex.GetType().Name})");
            return false;
        }
    }

    private void FinishDownload (DownloadState state) {
        bool success = false;
        string failure = null;
        lock (state.Sync) {
            if (state.Finished) return;
            if (state.Received != state.Size) {
                failure = $"size mismatch ({state.Received}/{state.Size})";
            } else {
                try {
                    if (state.Stream is not null) {
                        state.Stream.Flush();
                        state.Stream.Dispose();
                        state.Stream = null;
                    }
                    Dirs.DirectoryExists(Dirs.chatFileFolderPath(state.RoomGuid.ToString()));
                    string folder = Path.GetDirectoryName(state.FinalPath);
                    if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);

                    if (File.Exists(state.FinalPath) && new FileInfo(state.FinalPath).Length == state.Size) {
                        /// The host may be in the same process (same _Data folder), so the
                        /// final file can already exist; just drop our temporary copy.
                        try { if (File.Exists(state.TempPath)) File.Delete(state.TempPath); } catch { }
                        success = true;
                    } else if (File.Exists(state.TempPath)) {
                        File.Move(state.TempPath, state.FinalPath, overwrite: true);
                        success = true;
                    } else if (state.Size == 0) {
                        File.WriteAllBytes(state.FinalPath, Array.Empty<byte>());
                        success = true;
                    } else {
                        failure = "temporary file missing";
                    }
                } catch (Exception ex) {
                    failure = ex.GetType().Name;
                }
            }
            if (success) state.Finished = true;
        }

        if (!success) {
            FailDownload(state, failure ?? "unknown");
            return;
        }

        lock (transferGate) {
            if (activeDownloads.TryGetValue(state.FileGuid, out DownloadState current) &&
                ReferenceEquals(current, state))
                activeDownloads.Remove(state.FileGuid);
        }

        Room room = Rooms.FirstOrDefault(x => x.guid == state.RoomGuid);
        Packet_File_Server fileMessage = room?.Messages?.OfType<Packet_File_Server>()
            .FirstOrDefault(x => x.guid == state.FileGuid);
        /// The file may have been deduplicated while it was downloading; move
        /// it to the shared storage path (or drop it if that copy exists).
        if (room is not null && fileMessage is not null) {
            string canonical = FileMessagePath(room, fileMessage);
            if (!string.Equals(canonical, state.FinalPath, StringComparison.OrdinalIgnoreCase)) {
                try {
                    if (FileExistsWithSize(canonical, state.Size)) {
                        if (File.Exists(state.FinalPath)) File.Delete(state.FinalPath);
                        state.FinalPath = canonical;
                    } else if (File.Exists(state.FinalPath)) {
                        string folder = Path.GetDirectoryName(canonical);
                        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                        File.Move(state.FinalPath, canonical, overwrite: true);
                        state.FinalPath = canonical;
                    }
                } catch { }
            }
        }

        LogInfo($"File downloaded: {state.Name}");
        NotifyFileTransfer(state.RoomGuid, state.FileGuid, state.Name,
            FileTransferPhase.Download, FileTransferStatus.Completed, state.Size, state.Size);
        de_File_Server_Finished?.Invoke(NetConfig.message_downloaded(state.Name));

        if (fileMessage is not null) de_File_Received?.Invoke(fileMessage);
    }

    private void ResetTransfers () {
        List<DownloadState> states;
        lock (transferGate) {
            states = activeDownloads.Values.ToList();
            activeDownloads.Clear();
        }
        for (int i = 0; i < states.Count; i++) {
            DownloadState state = states[i];
            bool changed = false;
            lock (state.Sync) {
                if (!state.Finished) {
                    state.Finished = true;
                    changed = true;
                }
                try { state.Stream?.Dispose(); } catch { }
                state.Stream = null;
                try { if (File.Exists(state.TempPath)) File.Delete(state.TempPath); } catch { }
            }
            if (changed) {
                NotifyFileTransfer(state.RoomGuid, state.FileGuid, state.Name,
                    FileTransferPhase.Download, FileTransferStatus.Failed, state.Received, state.Size);
            }
        }
    }

    public bool AutoDownloadAllowed (long size, string? fileName = null) {
        if (size < 0 || size > NetConfig.maxFileSize) return false;
        /// Shared media with the setting on skip the size limit; everything else
        /// (and media with the setting off) follows autoDownloadMaxFileSizeLimit.
        if (Config?.autoDownloadShareMedia == true && NetConfig.isSharedMedia(fileName ?? string.Empty)) return true;
        long limit = Config?.autoDownloadMaxFileSizeLimit ?? 0;
        if (limit < 0) limit = 0;
        return size <= limit;
    }

    private void TryAutoDownload (Room room, Packet_File_Server file) {
        if (room is null || file is null || file.guid == Guid.Empty) return;
        /// The host already stores every uploaded file in this process's data
        /// folder; downloading it back from itself would just duplicate IO.
        if (Server.NetServer.IsHosting) return;
        string name = Dirs.SanitizeFileName(file.name ?? string.Empty);
        if (string.IsNullOrWhiteSpace(name)) name = "file";
        if (!AutoDownloadAllowed(file.size, name)) return;
        string path = FileMessagePath(room, file);
        if (File.Exists(path)) return;
        RequestFile(room.guid, file.guid);
    }

    /// <summary> Start automatic downloads for every known file under the configured size limit. </summary>
    public void AutoDownloadPendingFiles () {
        if (!loginAccepted) return;
        List<Room> rooms;
        try { rooms = Rooms.ToList(); } catch { return; }
        for (int r = 0; r < rooms.Count; r++) {
            Room room = rooms[r];
            if (room?.Messages is null) continue;
            List<Chat_Message> messages;
            try { messages = room.Messages.ToList(); } catch { continue; }
            for (int m = 0; m < messages.Count; m++) {
                if (messages[m] is Packet_File_Server file && file.guid != Guid.Empty)
                    TryAutoDownload(room, file);
            }
        }
    }

    public async void RenameRoom (Guid roomGuid, string name) {
        Room room = Rooms.FirstOrDefault(x => x.guid == roomGuid);
        if (room is null) return;
        name = (name ?? string.Empty).Trim();
        if (name.Length == 0) return;
        if (name.Length > NetConfig.maxRoomNameLength)
            name = name.Substring(0, NetConfig.maxRoomNameLength);
        Packet_Room_Update packet = new Packet_Room_Update(roomGuid, name, room.pinned);
        await SendMessage_Shared(tcpClient, PacketTypes.Room_Update, packet.ToJson().ToPayload());
    }

    public async void SetRoomPinned (Guid roomGuid, bool pinned) {
        Room room = Rooms.FirstOrDefault(x => x.guid == roomGuid);
        if (room is null) return;
        Packet_Room_Update packet = new Packet_Room_Update(roomGuid, room.name ?? string.Empty, pinned);
        await SendMessage_Shared(tcpClient, PacketTypes.Room_Update, packet.ToJson().ToPayload());
    }

    public async void DeleteRoom (Guid roomGuid) {
        if (roomGuid == Room.message_roomDefaultGuid) return;
        await SendMessage_Shared(tcpClient, PacketTypes.Room_Delete, roomGuid.ToString().ToPayload());
    }

    public async void EditMessage (Guid roomGuid, Guid messageGuid, string message) {
        if (message is null) return;
        Packet_Chat_Edit packet = new Packet_Chat_Edit(roomGuid, messageGuid, message);
        if (packet.cipher is null || packet.cipher.Length > NetConfig.maxMessageLength) return;
        await SendMessage_Shared(tcpClient, PacketTypes.Chat_Edit, packet.ToJson().ToPayload());
    }

    public async void DeleteMessage (Guid roomGuid, Guid messageGuid) {
        if (messageGuid == Guid.Empty) return;
        Packet_Chat_Delete packet = new Packet_Chat_Delete(roomGuid, messageGuid);
        await SendMessage_Shared(tcpClient, PacketTypes.Chat_Delete, packet.ToJson().ToPayload());
    }

    /// Leave the account without closing the app. The socket is closed
    /// locally after notifying the host, so logout never depends on the host.
    public async void Logout () {
        TcpClient connection;
        lock (logoutLock) {
            if (loggingOut) return;
            loggingOut = true;
            loginAccepted = false;
            connectionReady = false;
            connection = tcpClient;
        }

        Config.autoLogin = false;
        Config.Save();

        if (connection is not null) {
            try {
                if (connection.Connected)
                    await SendMessage_Shared(connection, PacketTypes.LogOut_Client, Array.Empty<byte>());
            } catch { }
            try { connection.Close(); } catch { }
        }

        FinishLogout(connection);
    }

    private void FinishLogout (TcpClient connection) {
        lock (logoutLock) {
            if (!loggingOut) return;
            loggingOut = false;
            loginAccepted = false;
            connectionReady = false;
            if (connection is not null && ReferenceEquals(tcpClient, connection)) {
                try { tcpClient.Close(); } catch { }
                try { tcpClient.Dispose(); } catch { }
                tcpClient = new TcpClient();
            }
        }

        ResetAuthPhase();
        ResetTransfers();
        UsersReset();
        RoomsReset();
        de_LoggedOut?.Invoke();
    }

    public void Disconnect () {
        disconnecting = true;
        connectionReady = false;

        TcpClient client = tcpClient;
        if (client is null) return;

        try { client.Close(); } catch { }
        try { client.Dispose(); } catch { }
    }


    protected override void ListenerRead0 (string debugPrefix, bool debug = true) {
        if (debug) LogWarning(NetConfig.message_clientDisconnected(Config.login));
    }





    /*protected override async Task HandleClient (TcpClient tcpClient, bool silenced = false) {
        await base.HandleClient(tcpClient, silenced);
        de_Close?.Invoke();
    }*/

    protected override async Task HandleConnectionLost (TcpClient tcpClient) {
        TcpClient connectionToClose = null;
        lock (logoutLock) {
            if (!loggingOut) {
                /// Ignore events from connections that were already replaced.
                if (!ReferenceEquals(tcpClient, this.tcpClient)) return;
                connectionToClose = this.tcpClient;
                connectionReady = false;
                this.tcpClient = new TcpClient();
            }
        }

        if (connectionToClose is null) {
            ResetTransfers();
            FinishLogout(tcpClient);
            return;
        }

        ResetTransfers();
        de_Connection_Lost?.Invoke();

        try { connectionToClose.Close(); } catch { }
        try { connectionToClose.Dispose(); } catch { }

        if (loggingOut) {
            FinishLogout(tcpClient);
            return;
        }

        if (disconnecting) {
            de_Close?.Invoke();
            return;
        }

        loginAccepted = false;
        ResetAuthPhase();
        Packet_ServerMessage_Runtime message_Runtime =
            new Packet_ServerMessage_Runtime(NetConfig.message_serverLost, Room.message_roomDefaultGuid);
        de_Chat_ServerMessage?.Invoke(message_Runtime);

        bool rehost = Config.doReshost && Config.host && 0 <= queue;
        if (rehost) {
            /// This client is first in the rehost queue: become the server
            LogInfo(NetConfig.message_rehostQueue(queue));
            Log(NetConfig.message_rehostTry(name));
            Reset();
            await Server.NetServer.Start();
        }

        /// Whoever hosts now, everyone has to find the server again
        while (!disconnecting) {
            if (await Connect()) {
                /// Log back in with the credentials from the last session
                if (!string.IsNullOrEmpty(Config.login) && !string.IsNullOrEmpty(Config.password))
                    LoginRequest();
                return;
            }
            await Task.Delay(NetConfig.connectionFailedDelay);
        }
    }

    protected override async Task HandleMessage (TcpClient tcpClient, PacketTypes type, byte[] payload) {
        //if (NetConfig.debugClient) Log($"Received: {type}");
        if (packetHandlers.TryGetValue(type, out PacketHandler handler)) {
            await handler(tcpClient, payload);
            return;
        }
        LogWarning(NetConfig.message_unhandledHeader(type, payload));
    }

    private void RegisterPacketHandlers () {
        RegisterPacketHandler(PacketTypes.Login_Refuse, HandleLoginRefuse);
        RegisterPacketHandler(PacketTypes.Login_Accept, HandleLoginAccept);
        RegisterPacketHandler(PacketTypes.Sync_Server_Logins, HandleSyncServerLogins);
        RegisterPacketHandler(PacketTypes.Sync_Server_Rooms, HandleSyncServerRooms);
        RegisterPacketHandler(PacketTypes.Sync_Server_Finished, HandleSyncServerFinished);
        RegisterPacketHandler(PacketTypes.Sync_Server_User_Connected, HandleSyncServerUserConnected);
        RegisterPacketHandler(PacketTypes.Sync_Server_User_Connected_All, HandleSyncServerUserConnectedAll);
        RegisterPacketHandler(PacketTypes.Sync_Server_User_Disconnected, HandleSyncServerUserDisconnected);
        RegisterPacketHandler(PacketTypes.ChangePassword_Server_Accept, HandleChangePasswordServerAccept);
        RegisterPacketHandler(PacketTypes.Server_Message, HandleServerMessage);
        RegisterPacketHandler(PacketTypes.Server_Message_Status, HandleServerMessageStatus);
        RegisterPacketHandler(PacketTypes.Room_Create, HandleRoomCreate);
        RegisterPacketHandler(PacketTypes.Room_Update, HandleRoomUpdate);
        RegisterPacketHandler(PacketTypes.Room_Delete, HandleRoomDelete);
        RegisterPacketHandler(PacketTypes.Chat_Server, HandleChatServer);
        RegisterPacketHandler(PacketTypes.Chat_Edit, HandleChatEdit);
        RegisterPacketHandler(PacketTypes.Chat_Delete, HandleChatDelete);
        RegisterPacketHandler(PacketTypes.File_Notify, HandleFileNotify);
        RegisterPacketHandler(PacketTypes.File_Download_Chunk, HandleFileDownloadChunk);
        RegisterPacketHandler(PacketTypes.File_Download_End, HandleFileDownloadEnd);
        RegisterPacketHandler(PacketTypes.Chat_File, HandleChatFile);
    }

    private Task HandleLoginRefuse (TcpClient tcpClient, byte[] payload) {
        Packet_ServerMessage_Status packet_ServerMessage_Status = Json.ToObj<Packet_ServerMessage_Status>(payload);
        if (packet_ServerMessage_Status is null) return Task.CompletedTask;
        ResetAuthPhase();
        de_Server_Message_Status?.Invoke(packet_ServerMessage_Status.message);
        return Task.CompletedTask;
    }

    private async Task HandleLoginAccept (TcpClient tcpClient, byte[] payload) {
        ResetAuthPhase();
        List<ClientInfo> logins = await LoginsAll_Load(debug: true);
        List<Room> roomChats = await RoomAll_Load(NetConfig.consoleClient);
        Packet_Sync_Data_Client packet_Sync_Data_Client = new Packet_Sync_Data_Client(logins, roomChats);

        await SendMessage_Shared(tcpClient, PacketTypes.Sync_Data, packet_Sync_Data_Client.ToJson().ToPayload());
    }

    private Task HandleSyncServerLogins (TcpClient tcpClient, byte[] payload) {
        List<ClientInfo> clientInfos = Json.ToObj<List<ClientInfo>>(payload);
        if (clientInfos is null) return Task.CompletedTask;
        Dictionary<Guid, Guid> aliases = LoginMerge.Deduplicate(clientInfos);
        if (aliases.Count > 0) {
            for (int r = 0; r < Rooms.Count; r++) {
                if (LoginMerge.RemapRoom(Rooms[r], aliases)) Rooms[r].Save();
            }
        }
        UsersAll.Clear();
        for (int c = 0; c < clientInfos.Count; c++) {
            if (clientInfos[c] is not null) UsersAll.Add(clientInfos[c]);
        }
        /// Refresh online entries too (names / avatars / colors may have changed).
        for (int c = 0; c < UsersOnline.Count; c++) {
            Guid onlineGuid = UsersOnline[c].guid;
            ClientInfo updated = clientInfos.FirstOrDefault(x => x is not null && x.guid == onlineGuid);
            if (updated is null && aliases.TryGetValue(onlineGuid, out Guid canonical))
                updated = clientInfos.FirstOrDefault(x => x is not null && x.guid == canonical);
            if (updated is not null) UsersOnline[c] = updated;
        }
        LoginsAll_Save(clientInfos);
        de_Sync_Login_All?.Invoke(UsersAll);
        return Task.CompletedTask;
    }

    private Task HandleSyncServerRooms (TcpClient tcpClient, byte[] payload) {
        List<Room> rooms = Json.ToObj<List<Room>>(payload);
        if (rooms is null) return Task.CompletedTask;
        RoomsReset();
        HashSet<Guid> seenRooms = new HashSet<Guid>();
        for (int r = 0; r < rooms.Count && Rooms.Count < NetConfig.maxRooms; r++) {
            Room room = rooms[r];
            if (room is null) continue;
            if (!seenRooms.Add(room.guid)) continue;
            room.name = room.name ?? string.Empty;
            if (room.name.Length > NetConfig.maxRoomNameLength)
                room.name = room.name.Substring(0, NetConfig.maxRoomNameLength);
            room.MemberGuids ??= new List<Guid>();
            if (room.Messages is null)
                room.Messages = new ObservableCollection<Chat_Message>();
            while (room.Messages.Count > NetConfig.maxMessagesPerRoom)
                room.Messages.RemoveAt(room.Messages.Count - 1);
            RoomAdd(room);
        }
        Console.WriteLine($"de_Server_Room_All");
        return Task.CompletedTask;
    }

    private Task HandleSyncServerFinished (TcpClient tcpClient, byte[] payload) {
        Packet_Sync_Finished packet_Sync_Finished = Json.ToObj<Packet_Sync_Finished>(payload);
        if (packet_Sync_Finished is null) return Task.CompletedTask;
        queue = packet_Sync_Finished.queue;
        loginAccepted = true;

        de_Login_Accepted?.Invoke();
        AutoDownloadPendingFiles();
        LogInfo($"Logged as {Config.login}");
        //de_Sync_Finished?.Invoke(packet_Sync_Finished);
        /*for (int r = 0; r < Rooms.Count; r++) {
            ChatMessage_Runtime chatMessage_Runtime = 
                new ChatMessage_Runtime(packet_Login_ServerFinished.message, Rooms[r].chatGuid);
            Rooms[r].Messages_Runtime.Add(chatMessage_Runtime);
            de_Chat_ServerMessage?.Invoke(chatMessage_Runtime);
        }*/
        return Task.CompletedTask;
    }

    private Task HandleSyncServerUserConnected (TcpClient tcpClient, byte[] payload) {
        ClientInfo info = Json.ToObj<ClientInfo>(payload);
        if (info is null) return Task.CompletedTask;
        int existingIndex = -1;
        for (int u = 0; u < UsersOnline.Count; u++)
            if (UsersOnline[u].guid == info.guid) { existingIndex = u; break; }
        if (existingIndex >= 0) UsersOnline[existingIndex] = info;
        else UsersOnline.Add(info);
        de_Server_Client_Connect?.Invoke(info);
        return Task.CompletedTask;
    }

    private Task HandleSyncServerUserConnectedAll (TcpClient tcpClient, byte[] payload) {
        List<ClientInfo> clientsLoggedIn = Json.ToObj<List<ClientInfo>>(payload);
        if (clientsLoggedIn is null) return Task.CompletedTask;
        UsersOnline.Clear();
        for (int c = 0; c < clientsLoggedIn.Count; c++) {
            if (clientsLoggedIn[c] is not null) UsersOnline.Add(clientsLoggedIn[c]);
        }
        de_Server_Client_Connect_All?.Invoke(UsersOnline);
        return Task.CompletedTask;
    }

    private Task HandleSyncServerUserDisconnected (TcpClient tcpClient, byte[] payload) {
        Packet_ServerMessage_Runtime packet_ServerMessage =
            Json.ToObj<Packet_ServerMessage_Runtime>(payload);
        if (packet_ServerMessage is null) return Task.CompletedTask;

        if (!Guid.TryParse(packet_ServerMessage.message, out Guid guid)) return Task.CompletedTask;
        ClientInfo clientInfo = UsersOnline.FirstOrDefault(x => x.guid == guid);
        if (clientInfo is null) return Task.CompletedTask;
        packet_ServerMessage.message = NetConfig.message_clientDisconnected(clientInfo.name);

        int idx = UsersOnline.IndexOf(clientInfo);
        UsersOnline.RemoveAt(idx);
        de_Server_Client_Disconnect?.Invoke(idx);

        Room room = Rooms.FirstOrDefault(x => x.guid == packet_ServerMessage.roomGuid);
        room?.Messages.Add(packet_ServerMessage);
        return Task.CompletedTask;
    }

    private Task HandleChangePasswordServerAccept (TcpClient tcpClient, byte[] payload) {
        ResetAuthPhase();
        de_PasswordChange_Accepted?.Invoke();
        return Task.CompletedTask;
    }

    private Task HandleServerMessage (TcpClient tcpClient, byte[] payload) {
        Packet_ServerMessage_Runtime packet_ServerMessage = Json.ToObj<Packet_ServerMessage_Runtime>(payload);
        if (packet_ServerMessage is null) return Task.CompletedTask;
        Room room = Rooms.FirstOrDefault(x => x.guid == packet_ServerMessage.roomGuid);
        if (room is null) return Task.CompletedTask;

        Packet_ServerMessage_Runtime chatMessage_Runtime =
            new Packet_ServerMessage_Runtime(packet_ServerMessage.message, packet_ServerMessage.roomGuid);
        room.Messages.Add(chatMessage_Runtime);
        de_Chat_ServerMessage?.Invoke(chatMessage_Runtime);
        return Task.CompletedTask;
    }

    private Task HandleServerMessageStatus (TcpClient tcpClient, byte[] payload) {
        Packet_ServerMessage_Status packet_ServerMessage_Status = Json.ToObj<Packet_ServerMessage_Status>(payload);
        if (packet_ServerMessage_Status is null) return Task.CompletedTask;
        ResetAuthPhase();
        de_Server_Message_Status?.Invoke(packet_ServerMessage_Status.message);

        LogError($"{PacketTypes.Server_Message_Status}");
        return Task.CompletedTask;
    }

    private Task HandleRoomCreate (TcpClient tcpClient, byte[] payload) {
        RoomMeta roomMeta = Json.ToObj<RoomMeta>(payload);
        if (roomMeta is null) return Task.CompletedTask;
        Room room = new Room(roomMeta);
        room.name = room.name ?? string.Empty;
        if (room.name.Length > NetConfig.maxRoomNameLength)
            room.name = room.name.Substring(0, NetConfig.maxRoomNameLength);
        room.MemberGuids ??= new List<Guid>();

        /// Starting a chat with someone who already has a direct
        /// room echoes that room's meta. Merge the metadata into
        /// the local room instead of replacing it, which would
        /// wipe the already loaded messages.
        int existingIndex = RoomGuids.IndexOf(room.guid);
        if (existingIndex >= 0 && existingIndex < Rooms.Count) {
            Room existing = Rooms[existingIndex];
            bool changed = existing.name != room.name ||
                           existing.pinned != room.pinned ||
                           !MembersEqual(existing.MemberGuids, room.MemberGuids);
            existing.name = room.name;
            existing.pinned = room.pinned;
            existing.MemberGuids = room.MemberGuids;
            RoomNames[existing.guid] = existing.name;
            if (changed) existing.SaveMeta();
            /// Replacing the slot with the same instance raises
            /// CollectionChanged so the UI can select the room
            /// without dropping its Message list.
            Rooms[existingIndex] = existing;
        } else {
            RoomAdd(room);
        }
        return Task.CompletedTask;
    }

    private Task HandleRoomUpdate (TcpClient tcpClient, byte[] payload) {
        Packet_Room_Update packet = Json.ToObj<Packet_Room_Update>(payload);
        if (packet is null) return Task.CompletedTask;
        Room room = Rooms.FirstOrDefault(x => x.guid == packet.roomGuid);
        if (room is null) return Task.CompletedTask;
        string name = (packet.name ?? string.Empty).Trim();
        if (name.Length == 0) return Task.CompletedTask;
        if (name.Length > NetConfig.maxRoomNameLength)
            name = name.Substring(0, NetConfig.maxRoomNameLength);
        room.name = name;
        room.pinned = packet.pinned;
        RoomNames[room.guid] = room.name;
        room.SaveMeta();
        de_Room_Updated?.Invoke(room);
        return Task.CompletedTask;
    }

    private Task HandleRoomDelete (TcpClient tcpClient, byte[] payload) {
        if (!Guid.TryParse(payload.ToPayloadString(), out Guid roomGuid)) return Task.CompletedTask;
        if (roomGuid == Room.message_roomDefaultGuid) return Task.CompletedTask;
        Room room = Rooms.FirstOrDefault(x => x.guid == roomGuid);
        if (room is null) return Task.CompletedTask;
        Rooms.Remove(room);
        RoomGuids.Remove(roomGuid);
        RoomNames.Remove(roomGuid);
        try {
            string folder = Dirs.roomFolderPath(roomGuid.ToString());
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        } catch (Exception ex) {
            LogWarning($"Room folder delete failed: {ex.GetType().Name}");
        }
        de_Room_Deleted?.Invoke(roomGuid);
        return Task.CompletedTask;
    }

    private Task HandleChatServer (TcpClient tcpClient, byte[] payload) {
        Packet_Chat_Server packet_Message_Server = Json.ToObj<Packet_Chat_Server>(payload);
        if (packet_Message_Server is null) return Task.CompletedTask;
        if (packet_Message_Server.guid == Guid.Empty) return Task.CompletedTask;
        if (packet_Message_Server.cipher is not null &&
            packet_Message_Server.cipher.Length > NetConfig.maxMessageLength) return Task.CompletedTask;
        Room room = Rooms.FirstOrDefault(x => x.guid == packet_Message_Server.roomGuid);
        if (room == null) return Task.CompletedTask;
        if (room.Messages.Count >= NetConfig.maxMessagesPerRoom) return Task.CompletedTask;

        room.Messages.Add(packet_Message_Server);
        Message_Save(packet_Message_Server);
        de_Chat_Server?.Invoke(packet_Message_Server);
        Log(packet_Message_Server.ToDateNameMessage(), NetConfig.console_chat);
        return Task.CompletedTask;
    }

    private Task HandleChatEdit (TcpClient tcpClient, byte[] payload) {
        Packet_Chat_Server updated = Json.ToObj<Packet_Chat_Server>(payload);
        if (updated is null || updated.guid == Guid.Empty) return Task.CompletedTask;
        if (updated.cipher is null || updated.cipher.Length > NetConfig.maxMessageLength) return Task.CompletedTask;
        Room room = Rooms.FirstOrDefault(x => x.guid == updated.roomGuid);
        if (room is null) return Task.CompletedTask;

        int index = -1;
        for (int i = 0; i < room.Messages.Count; i++) {
            if (room.Messages[i] is Packet_Chat_Server chat && chat.guid == updated.guid) {
                index = i;
                break;
            }
        }
        if (index < 0) return Task.CompletedTask;

        Packet_Chat_Server existing = (Packet_Chat_Server)room.Messages[index];
        /// Identity, author and original time are immutable.
        updated.guid = existing.guid;
        updated.roomGuid = room.guid;
        updated.userGuid = existing.userGuid;
        updated.timestamp = existing.timestamp;
        updated.edited = true;
        long now = NetConfig.currectTimeLong;
        if (updated.editedTimestamp <= 0 || updated.editedTimestamp > now)
            updated.editedTimestamp = now;

        room.Messages[index] = updated;
        room.SaveMessages();
        de_Chat_Server?.Invoke(updated);
        Log(updated.ToDateNameMessage(), NetConfig.console_chat);
        return Task.CompletedTask;
    }

    private Task HandleChatDelete (TcpClient tcpClient, byte[] payload) {
        Packet_Chat_Delete packet = Json.ToObj<Packet_Chat_Delete>(payload);
        if (packet is null || packet.messageGuid == Guid.Empty) return Task.CompletedTask;
        Room room = Rooms.FirstOrDefault(x => x.guid == packet.roomGuid);
        if (room is null) return Task.CompletedTask;

        int index = -1;
        for (int i = 0; i < room.Messages.Count; i++) {
            Chat_Message message = room.Messages[i];
            if ((message is Packet_Chat_Server || message is Packet_File_Server) &&
                message.guid == packet.messageGuid) {
                index = i;
                break;
            }
        }
        if (index < 0) return Task.CompletedTask;

        Chat_Message removed = room.Messages[index];
        room.Messages.RemoveAt(index);

        if (removed is Packet_File_Server file) {
            Guid storage = FileStorageGuid(file);
            bool shared = false;
            for (int i = 0; i < room.Messages.Count; i++) {
                if (room.Messages[i] is Packet_File_Server other &&
                    FileStorageGuid(other) == storage) {
                    shared = true;
                    break;
                }
            }
            if (!shared) {
                try {
                    string path = Dirs.chatFileResolvePath(room.guid.ToString(), file.guid, storage, file.name);
                    if (File.Exists(path)) File.Delete(path);
                } catch (Exception ex) {
                    LogWarning($"Chat_Delete file remove failed: {ex.GetType().Name}");
                }
            }
        }

        room.SaveMessages();
        de_Chat_Deleted?.Invoke(room.guid, removed.guid);
        return Task.CompletedTask;
    }

    private Task HandleFileNotify (TcpClient tcpClient, byte[] payload) {
        Packet_File_Server fileMessage = Json.ToObj<Packet_File_Server>(payload);
        if (fileMessage is null || fileMessage.guid == Guid.Empty) return Task.CompletedTask;
        if (fileMessage.size < 0 || fileMessage.size > NetConfig.maxFileSize) return Task.CompletedTask;
        string name = Dirs.SanitizeFileName(fileMessage.name ?? string.Empty);
        if (string.IsNullOrWhiteSpace(name)) name = "file";
        fileMessage.name = name;

        Room room = Rooms.FirstOrDefault(x => x.guid == fileMessage.roomGuid);
        if (room is null) return Task.CompletedTask;

        bool added = false;
        bool changed = false;
        lock (transferGate) {
            Packet_File_Server existing = room.Messages.OfType<Packet_File_Server>()
                .FirstOrDefault(x => x.guid == fileMessage.guid);
            if (existing is null) {
                room.Messages.Add(fileMessage);
                added = true;
            } else {
                if (existing.name != name || existing.size != fileMessage.size ||
                    existing.hash != fileMessage.hash || existing.storageGuid != fileMessage.storageGuid) {
                    existing.name = name;
                    existing.size = fileMessage.size;
                    existing.hash = fileMessage.hash;
                    existing.storageGuid = fileMessage.storageGuid;
                    changed = true;
                }
                fileMessage = existing;
            }
        }
        if (added) Message_Save(fileMessage);
        else if (changed) room.SaveMessages();

        string path = FileMessagePath(room, fileMessage);
        if (FileExistsWithSize(path, fileMessage.size)) {
            de_File_Received?.Invoke(fileMessage);
        } else if (added) {
            TryAutoDownload(room, fileMessage);
        }
        return Task.CompletedTask;
    }

    private Task HandleFileDownloadChunk (TcpClient tcpClient, byte[] payload) {
        if (payload is null || payload.Length <= 16) return Task.CompletedTask;
        Guid fileGuid = new Guid(payload.AsSpan(0, 16));
        DownloadState state;
        lock (transferGate) activeDownloads.TryGetValue(fileGuid, out state);
        if (state is null) return Task.CompletedTask;

        int dataOffset = 16;
        int dataLen = payload.Length - dataOffset;
        bool fail = false;
        bool emit = false;
        long received = 0, total = 0;
        string fileName = null;
        Guid roomGuid = Guid.Empty;
        lock (state.Sync) {
            if (state.Finished) return Task.CompletedTask;
            if (state.Received + dataLen > state.Size) {
                fail = true;
            } else if (!EnsureDownloadStream(state)) {
                fail = true;
            } else {
                try {
                    state.Stream.Write(payload, dataOffset, dataLen);
                    state.Received += dataLen;
                    received = state.Received;
                    total = state.Size;
                    fileName = state.Name;
                    roomGuid = state.RoomGuid;
                    if (received == total || received - state.LastReported >= state.ProgressStep) {
                        state.LastReported = received;
                        emit = true;
                    }
                } catch {
                    fail = true;
                }
            }
        }
        if (fail) {
            FailDownload(state, "write failed");
            return Task.CompletedTask;
        }
        if (emit) {
            NotifyFileTransfer(roomGuid, state.FileGuid, fileName,
                FileTransferPhase.Download, FileTransferStatus.Progress, received, total);
        }
        return Task.CompletedTask;
    }

    private Task HandleFileDownloadEnd (TcpClient tcpClient, byte[] payload) {
        if (payload is null || payload.Length < 17) return Task.CompletedTask;
        Guid fileGuid = new Guid(payload.AsSpan(0, 16));
        byte status = payload[16];
        DownloadState state;
        lock (transferGate) activeDownloads.TryGetValue(fileGuid, out state);
        if (state is null) return Task.CompletedTask;
        if (status != 1) {
            FailDownload(state, $"server status {status}");
            return Task.CompletedTask;
        }
        FinishDownload(state);
        return Task.CompletedTask;
    }

    private async Task HandleChatFile (TcpClient tcpClient, byte[] payload) {
        Packet_File packet_File;
        byte[] payloadFile;
        try {
            Packet.ParseFilePayload(payload, out byte[] payloadMeta, out payloadFile);
            packet_File = payloadMeta.ToObj<Packet_File>();
        } catch (Exception ex) {
            LogWarning($"Chat_File invalid payload: {ex.GetType().Name}");
            return;
        }
        if (packet_File is null || packet_File.guid == Guid.Empty) return;
        if (payloadFile.LongLength > NetConfig.maxFileSize) return;

        Room room = Rooms.FirstOrDefault(x => x.guid == packet_File.roomGuid);
        if (room is null) return;

        string roomGuidString = packet_File.roomGuid.ToString();
        string name = Dirs.SanitizeFileName(packet_File.name ?? string.Empty);
        if (string.IsNullOrWhiteSpace(name)) name = "file";
        string hash = string.IsNullOrEmpty(packet_File.hash)
            ? Dirs.FileHashSha256(payloadFile)
            : packet_File.hash;

        Packet_File_Server duplicate = null;
        bool legacyHashesChanged = false;
        foreach (Packet_File_Server candidate in room.Messages.OfType<Packet_File_Server>()) {
            if (candidate.guid == packet_File.guid || candidate.size != payloadFile.LongLength) continue;
            string candidateHash = candidate.hash;
            if (string.IsNullOrEmpty(candidateHash)) {
                string candidatePath = FileMessagePath(room, candidate);
                if (!FileExistsWithSize(candidatePath, candidate.size)) continue;
                try {
                    candidateHash = Dirs.FileHashSha256(candidatePath);
                    candidate.hash = candidateHash;
                    legacyHashesChanged = true;
                } catch { continue; }
            }
            if (candidateHash == hash) {
                duplicate = candidate;
                break;
            }
        }

        Guid storage = duplicate is not null ? FileStorageGuid(duplicate) : Guid.Empty;
        if (duplicate is null) {
            Dirs.DirectoryExists(Dirs.chatFileFolderPath(roomGuidString));
            string path = Dirs.chatFileMessagePath(roomGuidString, packet_File.guid, name);
            await File.WriteAllBytesAsync(path, payloadFile);
            LogInfo($"File saved: {name}");
        } else {
            LogInfo($"File shared: {name}");
        }

        Packet_File_Server fileMessage = room.Messages.OfType<Packet_File_Server>()
            .FirstOrDefault(x => x.guid == packet_File.guid);

        if (fileMessage is null) {
            Packet_File_Server newMessage = new Packet_File_Server(packet_File);
            newMessage.name = name;
            newMessage.size = payloadFile.LongLength;
            newMessage.hash = hash;
            newMessage.storageGuid = storage;
            room.Messages.Add(newMessage);
            Message_Save(newMessage);
            fileMessage = newMessage;
        } else {
            fileMessage.name = name;
            fileMessage.size = payloadFile.LongLength;
            fileMessage.hash = hash;
            fileMessage.storageGuid = storage;
            legacyHashesChanged = true;
        }
        if (legacyHashesChanged) room.SaveMessages();

        de_File_Server_Finished?.Invoke(NetConfig.message_downloaded(name));
        if (fileMessage is not null) de_File_Received?.Invoke(fileMessage);
    }



    public async Task SendMessage_Shared (TcpClient tcpClient, PacketTypes type, byte[] payload) {
        await SendMessage(tcpClient, type, payload, !NetConfig.consoleClient);
    }

    public async Task SendFile_Shared (TcpClient tcpClient, string path, Guid guidTarget, string name = null) {
        if (string.IsNullOrEmpty(name)) name = Path.GetFileName(path);
        name = Dirs.SanitizeFileName(name);
        if (string.IsNullOrWhiteSpace(name)) name = "file";

        /// Check size before reading; the file is streamed in chunks so a
        /// multi-gigabyte upload never has to fit in memory or one packet.
        long fileLength;
        try {
            FileInfo info = new FileInfo(path);
            if (!info.Exists) {
                LogError($"File not found: {name}");
                return;
            }
            fileLength = info.Length;
        } catch (Exception ex) {
            LogError($"File check error: {ex.Message}");
            return;
        }
        if (fileLength < 0 || NetConfig.maxFileSize < fileLength) {
            LogError($"File too large: {name}");
            return;
        }

        Packet_File packet_File = new Packet_File(name, guidTarget);
        packet_File.userGuid = SelfInfo?.guid ?? Guid.Empty;
        packet_File.size = fileLength;
        Guid fileGuid = packet_File.guid;
        Guid roomGuid = guidTarget;

        bool started = await SendMessage(tcpClient, PacketTypes.File_Upload_Start,
            packet_File.ToJson().ToPayload(), !NetConfig.consoleClient).ConfigureAwait(false);
        if (!started) {
            LogError($"File upload start failed: {name}");
            NotifyFileTransfer(roomGuid, fileGuid, name, FileTransferPhase.Upload,
                FileTransferStatus.Failed, 0, fileLength);
            return;
        }
        NotifyFileTransfer(roomGuid, fileGuid, name, FileTransferPhase.Upload,
            FileTransferStatus.Progress, 0, fileLength);

        int chunkSize = (int)Math.Min(NetConfig.fileChunkSize, int.MaxValue - 16);
        byte[] chunkBuffer = new byte[16 + chunkSize];
        byte[] guidBytes = fileGuid.ToByteArray();
        Buffer.BlockCopy(guidBytes, 0, chunkBuffer, 0, 16);

        long sent = 0;
        long lastReported = 0;
        long progressStep = Math.Max(1, Math.Min(5L * 1024 * 1024, Math.Max(1, fileLength / 200)));
        string failReason = null;

        try {
            using FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete, 64 * 1024,
                FileOptions.Asynchronous | FileOptions.SequentialScan);
            if (fs.Length < fileLength) failReason = "file shortened";

            while (failReason is null && sent < fileLength) {
                int want = (int)Math.Min(chunkSize, fileLength - sent);
                int read = 0;
                while (read < want) {
                    int n = await fs.ReadAsync(chunkBuffer.AsMemory(16 + read, want - read)).ConfigureAwait(false);
                    if (n <= 0) break;
                    read += n;
                }
                if (read != want) {
                    failReason = "file changed while reading";
                    break;
                }

                bool chunkOk = await SendMessage(tcpClient, PacketTypes.File_Upload_Chunk,
                    chunkBuffer, 0, 16 + read, false).ConfigureAwait(false);
                if (!chunkOk) {
                    failReason = "connection lost";
                    break;
                }

                sent += read;
                if (sent == fileLength || sent - lastReported >= progressStep) {
                    lastReported = sent;
                    NotifyFileTransfer(roomGuid, fileGuid, name, FileTransferPhase.Upload,
                        FileTransferStatus.Progress, sent, fileLength);
                }
            }
        } catch (Exception ex) {
            failReason = ex.GetType().Name;
        }

        byte[] endPayload = new byte[17];
        Buffer.BlockCopy(guidBytes, 0, endPayload, 0, 16);
        endPayload[16] = failReason is null ? (byte)1 : (byte)0;
        bool endOk = await SendMessage(tcpClient, PacketTypes.File_Upload_End,
            endPayload, 0, endPayload.Length, !NetConfig.consoleClient).ConfigureAwait(false);

        if (failReason is null && endOk) {
            LogInfo($"File upload sent: {name}");
            NotifyFileTransfer(roomGuid, fileGuid, name, FileTransferPhase.Upload,
                FileTransferStatus.Completed, sent, fileLength);
        } else {
            LogError($"File upload failed: {name} ({failReason ?? "connection lost"})");
            NotifyFileTransfer(roomGuid, fileGuid, name, FileTransferPhase.Upload,
                FileTransferStatus.Failed, sent, fileLength);
        }
    }

    public async Task<byte[]> ReadFileChunked (string path) {
        using FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
            bufferSize: 1, FileOptions.Asynchronous | FileOptions.SequentialScan);

        long length = fs.Length;
        if (length < 0 || NetConfig.maxFileSize < length)
            throw new IOException("File too large");
        byte[] result = new byte[length];
        if (length == 0) return result;

        int offset = 0;
        int bytesRead;
        while (offset < result.Length &&
               0 < (bytesRead = await fs.ReadAsync(result.AsMemory(offset, result.Length - offset)).ConfigureAwait(false))) {
            offset += bytesRead;
        }
        if (offset != result.Length)
            throw new IOException("File changed while reading");
        LogInfo($"File read chunks");

        return result;
    }


    private async void LoginsAll_Save (List<ClientInfo> clientInfos) {
        try {
            string path = Dirs.loginsFilePath;
            StringBuilder text = new StringBuilder();
            for (int l = 0; l < clientInfos.Count; l++) {
                if (clientInfos[l] is null) continue;
                text.Append(Json.ToJson(clientInfos[l])).Append(Environment.NewLine);
            }

            await loginsSaveLock.WaitAsync();
            try {
                await File.WriteAllTextAsync(path, text.ToString());
            } finally {
                loginsSaveLock.Release();
            }
        } catch (Exception ex) {
            LogError($"Logins save error: {ex.Message}");
        }
    }
    /*private async void Login_Save (ClientInfo clientInfo) {
        string path = Dirs.loginsFilePath;
        await File.AppendAllTextAsync(path, Json.ToJson(clientInfo) + Environment.NewLine);
    }*/


    
    private async void Message_Save (Chat_Message message) {
        try {
            string guidString = message.roomGuid.ToString();
            Dirs.DirectoryExists(Dirs.roomFolderPath(guidString));
            string path = Dirs.chatFilePath(guidString);
            await File.AppendAllTextAsync(path, Json.ToJsonTyped<Chat_Message>(message) + Environment.NewLine);
        } catch (Exception ex) {
            LogError($"Message save error: {ex.Message}");
        }
    }



    public override void Console_WriteUsers () {
        LogInfo($"Users Online {UsersOnline.Count}:");
        for (int u = 0; u < UsersOnline.Count; u++) {
            LogInfo($"[{u}] {UsersOnline[u].login} ({UsersOnline[u].guid})");
        }

        LogInfo($"Users All {UsersAll.Count}:");
        for (int u = 0; u < UsersAll.Count; u++) {
            LogInfo($"[{u}] {UsersAll[u].login} ({UsersAll[u].guid})");
        }
    }
    public override void Console_WriteRooms () {
        LogInfo($"Rooms {Rooms.Count}:");
        for (int r = 0; r < Rooms.Count; r++) {
            LogInfo($"[{r}] {Rooms[r].name} ({Rooms[r].guid}): {Rooms[r].Messages.Count}");
        }
    }

}
