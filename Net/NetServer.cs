using System;
using System.Collections.Generic;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.IO;
using System.Collections.Concurrent;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace VoidNet.Server;


public sealed class NetServer : NetMember {
    internal NetServer () : base(Name) {
        colorLog = ConsoleColor.DarkGray;
        colorLogInfo = ConsoleColor.White;
        colorLogWarning = ConsoleColor.Yellow;
        colorLogError = ConsoleColor.Red;

        serverCertificate = CreateServerCertificate();
        serverCertificateFingerprint = Convert.ToHexString(SHA256.HashData(serverCertificate.RawData));
    }

    /// Self-signed cert for this server instance. Clients pin the SHA-256
    /// fingerprint advertised in the UDP discovery reply (protects against
    /// passive sniffing; a LAN attacker controlling discovery still could
    /// swap both, so this is not full PKI authentication).
    private readonly X509Certificate2 serverCertificate;
    private readonly string serverCertificateFingerprint;

    private static X509Certificate2 CreateServerCertificate () {
        using RSA rsa = RSA.Create(2048);
        CertificateRequest request = new CertificateRequest(
            "CN=Void.Net", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, false));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(
            X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, false));

        SubjectAlternativeNameBuilder san = new SubjectAlternativeNameBuilder();
        san.AddDnsName("Void.Net");
        san.AddDnsName(Environment.MachineName);
        request.CertificateExtensions.Add(san.Build());

        using X509Certificate2 ephemeral = request.CreateSelfSigned(
            DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(2));
        byte[] pfx = ephemeral.Export(X509ContentType.Pfx);
        X509KeyStorageFlags flags = X509KeyStorageFlags.Exportable |
            (OperatingSystem.IsWindows() ? X509KeyStorageFlags.UserKeySet : X509KeyStorageFlags.EphemeralKeySet);
        return X509CertificateLoader.LoadPkcs12(pfx, null, flags);
    }

    private async Task HandleClientTLS (TcpClient tcpClient) {
        try {
            SslStream ssl = new SslStream(tcpClient.GetStream(), leaveInnerStreamOpen: false);
            await ssl.AuthenticateAsServerAsync(new SslServerAuthenticationOptions {
                ServerCertificate = serverCertificate,
                ClientCertificateRequired = false,
                EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
                CertificateRevocationCheckMode = X509RevocationMode.NoCheck,
            });
            SetConnectionStream(tcpClient, ssl);
            await HandleClient(tcpClient, debug: false);
        } catch (Exception ex) {
            LogWarning($"TLS handshake failed: {ex.GetType().Name}");
            RemoveRates(tcpClient);
            RemoveConnectionStream(tcpClient);
            try { tcpClient.Close(); } catch { }
        }
    }

    /// Simple sliding-window rate limiter per connection.
    private sealed class RateWindow { public long WindowStart; public int Count; }
    private readonly ConcurrentDictionary<TcpClient, RateWindow> chatRates = new();
    private readonly ConcurrentDictionary<TcpClient, RateWindow> fileRates = new();
    private readonly ConcurrentDictionary<TcpClient, RateWindow> fileRequestRates = new();
    private readonly ConcurrentDictionary<TcpClient, RateWindow> roomCreateRates = new();
    private readonly ConcurrentDictionary<TcpClient, RateWindow> roomUpdateRates = new();
    private readonly ConcurrentDictionary<TcpClient, RateWindow> profileRates = new();

    private static bool AllowRate (ConcurrentDictionary<TcpClient, RateWindow> map, TcpClient c, int limit, long windowMs) {
        long now = Environment.TickCount64;
        RateWindow window = map.GetOrAdd(c, _ => new RateWindow { WindowStart = now });
        lock (window) {
            if (now - window.WindowStart >= windowMs) {
                window.WindowStart = now;
                window.Count = 0;
            }
            if (window.Count >= limit) return false;
            window.Count++;
            return true;
        }
    }

    private void RemoveRates (TcpClient c) {
        chatRates.TryRemove(c, out _);
        fileRates.TryRemove(c, out _);
        fileRequestRates.TryRemove(c, out _);
        roomCreateRates.TryRemove(c, out _);
        roomUpdateRates.TryRemove(c, out _);
        profileRates.TryRemove(c, out _);
    }

    /// Login/registration brute-force throttle per remote address. Only failed
    /// attempts count; a successful login resets the window so legitimate
    /// retries never lock the user out.
    private sealed class LoginWindow { public long WindowStart; public int Count; }
    private readonly Dictionary<IPAddress, LoginWindow> loginAttempts = new();
    private readonly object loginAttemptsLock = new object();
    private const int maxLoginAttempts = 10;
    private const long loginAttemptWindowMs = 60_000;

    private static IPAddress LoginAddress (TcpClient tcpClient) =>
        (tcpClient.Client.RemoteEndPoint as IPEndPoint)?.Address ?? IPAddress.None;

    private bool IsLoginThrottled (TcpClient tcpClient) {
        IPAddress address = LoginAddress(tcpClient);
        long now = Environment.TickCount64;
        lock (loginAttemptsLock) {
            PruneLoginAttempts(now);
            if (!loginAttempts.TryGetValue(address, out LoginWindow window) ||
                now - window.WindowStart >= loginAttemptWindowMs)
                return false;
            return window.Count >= maxLoginAttempts;
        }
    }

    private void LoginAttemptFailed (TcpClient tcpClient) {
        IPAddress address = LoginAddress(tcpClient);
        long now = Environment.TickCount64;
        lock (loginAttemptsLock) {
            PruneLoginAttempts(now);
            if (!loginAttempts.TryGetValue(address, out LoginWindow window) ||
                now - window.WindowStart >= loginAttemptWindowMs) {
                window = new LoginWindow { WindowStart = now, Count = 0 };
                loginAttempts[address] = window;
            }
            window.Count++;
        }
    }

    private void LoginAttemptSucceeded (TcpClient tcpClient) {
        IPAddress address = LoginAddress(tcpClient);
        lock (loginAttemptsLock) loginAttempts.Remove(address);
    }

    private void PruneLoginAttempts (long now) {
        if (loginAttempts.Count <= 2048) return;
        List<IPAddress> expired = new List<IPAddress>();
        foreach (var kv in loginAttempts)
            if (now - kv.Value.WindowStart >= loginAttemptWindowMs) expired.Add(kv.Key);
        for (int i = 0; i < expired.Count; i++) loginAttempts.Remove(expired[i]);
    }

    public const string Name = "Server";
    public const string nameBroadcasterConsole = "ServerBroadcaster";

    public Action de_OnExit;

    /// <summary> Guards ClientLogins, ClientsLogged, Rooms and activeUploads; each connection is handled on its own task. </summary>
    private readonly object gate = new object();

    private sealed class UploadState {
        public TcpClient Client;
        public Guid RoomGuid;
        public Guid FileGuid;
        public string Name;
        public long Size;
        public long Received;
        public string FinalPath;
        public string TempPath;
        public FileStream Stream;
        public Packet_File_Server Message;
        public bool Aborted;
        public bool Completed;
        public readonly object Sync = new object();
        public readonly TaskCompletionSource<bool> CompletedSignal =
            new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
    }
    /// <summary> In-progress chunked uploads keyed by file guid; guarded by gate. </summary>
    private readonly Dictionary<Guid, UploadState> activeUploads = new Dictionary<Guid, UploadState>();

    private List<ClientInfo> ClientLogins = new List<ClientInfo>();
    public Dictionary<TcpClient, ClientInfo> ClientsLogged = new Dictionary<TcpClient, ClientInfo>();

    /// <summary> The hostable flag from Login_Request; the registration flow must not lose it. </summary>
    private readonly Dictionary<TcpClient, bool> hostablePending = new Dictionary<TcpClient, bool>();

    private List<KeyValuePair<TcpClient, ClientInfo>> ClientsSnapshot () {
        lock (gate) return ClientsLogged.ToList();
    }
    private List<ClientInfo> ClientLoginsSnapshot () {
        lock (gate) return ClientLogins.ToList();
    }
    private List<Room> RoomsSnapshot () {
        lock (gate) return Rooms.ToList();
    }
    private Room RoomFind (Guid guid) {
        lock (gate) return Rooms.FirstOrDefault(x => x.guid == guid);
    }
    private List<Guid> RoomMemberSnapshot (Room room) {
        lock (gate) return room.MemberGuids.ToList();
    }

    /// <summary> A half-open socket still reports Connected == true; Poll reveals the dead peer. </summary>
    public static bool IsConnectionAlive (TcpClient tcpClient) {
        try {
            return !(tcpClient.Client.Poll(0, SelectMode.SelectRead) && tcpClient.Client.Available == 0);
        } catch {
            return false;
        }
    }

    public ClientInfo Tcp_Info (TcpClient tcpClient) {
        lock (gate) {
            ClientsLogged.TryGetValue(tcpClient, out ClientInfo clientInfo);
            if (clientInfo is null) LogError($"No tcpClient found");
            return clientInfo;
        }
    }

    public void InfoLoggedAdd (TcpClient tcpClient, ClientInfo clientInfo) {
        lock (gate) {
            ClientsLogged[tcpClient] = clientInfo;
        }
    }

    /*public void InfoLoggedRemove (TcpClient tcpClient) {
        if (ClientsLogged.ContainsKey(tcpClient))
            ClientsLogged.Remove(tcpClient);
        else LogError($"Can't remove tcpClient");
    }*/

    private List<Room> Rooms = new List<Room>();
    private Room RoomGeneral;

    private static NetServer current;
    private volatile bool running;

    /// <summary> True while this process is serving as the room host. </summary>
    public static bool IsHosting => current is not null && current.running;

    public static async Task Start () {
        /// The same process can trigger a rehost while its server is still listening;
        /// a second listener would fail to bind and leave a dead server behind.
        if (current is not null && current.running) return;

        NetServer server = new NetServer();
        current = server;
        /// Run listeners on the thread pool so they never capture a caller's
        /// SynchronizationContext (the UI thread when started from Avalonia).
        _ = Task.Run(server.StartServer);
        _ = Task.Run(() => server.StartBroadcaster(NetConfig.portBroadcaster));
        return;
    }

    private async Task StartServer () {
        LogInfo(NetConfig.message_serverStart(guid));

        List<ClientInfo> clientInfos = await LoginsAll_Load(debug: true);
        lock (gate) {
            ClientLogins.AddRange(clientInfos);

            RoomGeneral = new Room(Room.nameDefault);
            RoomGeneral!.guid = Room.message_roomDefaultGuid;
            Rooms.Add(RoomGeneral);
        }

        TcpListener tcpListener = new TcpListener(IPAddress.Any, NetConfig.port);
        try {
            tcpListener.Start();
        } catch (SocketException ex) {
            LogError($"Can't start {Name} listener at {IPAddress.Any}:{NetConfig.port}:\n{ex.Message}");
            return;
        }
        running = true;

        while (true) {
            TcpClient tcpClient;
            try {
                tcpClient = await tcpListener.AcceptTcpClientAsync();
            } catch (Exception ex) {
                LogError($"Accept failed:\n{ex.Message}");
                await Task.Delay(NetConfig.connectionFailedDelay);
                continue;
            }
            _ = HandleClientTLS(tcpClient);
        }
    }

    private async Task StartBroadcaster (int port) {
        LogInfo(NetConfig.message_broadcasterStart(guid));
        UdpClient udpClient;
        try {
            udpClient = new UdpClient(port);
        } catch (SocketException ex) {
            /// Someone else already answers discovery on this machine
            LogError($"Can't start {nameBroadcasterConsole} at {IPAddress.Any}:{port}:\n{ex.Message}");
            return;
        }
        udpClient.EnableBroadcast = true;

        while (true) {
            UdpReceiveResult result;
            try {
                result = await udpClient.ReceiveAsync();
            } catch (Exception ex) {
                LogError($"Broadcaster receive failed:\n{ex.Message}");
                await Task.Delay(NetConfig.connectionFailedDelay);
                continue;
            }
            string message = NetConfig.ToPayloadString(result.Buffer);

            if (message == DISCOVER_MESSAGE) {
                string response = $"{DISCOVER_MESSAGE_RESPONSE}|{Environment.MachineName}|{serverCertificateFingerprint}";
                byte[] data = NetConfig.ToPayload(response);
                try {
                    await udpClient.SendAsync(data, data.Length, result.RemoteEndPoint);
                } catch (Exception ex) {
                    LogError($"Broadcaster response failed:\n{ex.Message}");
                }
            }
        }
    }

    protected override async Task HandleMessage (TcpClient tcpClient, PacketTypes type, byte[] payload) {
        LogInfo($"Received: {type}");
        switch (type) {
            case PacketTypes.Login_Request: {
                    Packet_Login_Request message_Login_Request = Json.ToObj<Packet_Login_Request>(payload);
                    if (message_Login_Request is null) return;
                    if (IsLoginThrottled(tcpClient)) {
                        LogWarning("Login throttled");
                        await SendMessage(tcpClient, PacketTypes.Login_Refuse,
                            new Packet_ServerMessage_Status(NetConfig.message_tooManyAttempts).ToJson());
                        return;
                    }
                    lock (gate) hostablePending[tcpClient] = message_Login_Request.hostable;

                    ClientInfo clientInfo = string.IsNullOrEmpty(message_Login_Request.login)
                        ? null
                        : login_info(message_Login_Request.login);

                    Packet_ServerMessage_Status packet_ServerMessage_Status = null;
                    switch (await CanConnectClient(tcpClient, message_Login_Request, clientInfo)) {
                        case LoginCodes.Accepted:
                            if (clientInfo.hostable != message_Login_Request.hostable) {
                                clientInfo.hostable = message_Login_Request.hostable;
                                clientInfo.timestampLastChange = NetConfig.currectTimeLong;
                            }
                            await ConnectClient(tcpClient, clientInfo);
                            return;

                        case LoginCodes.Version_Incompatible:
                            packet_ServerMessage_Status =
                                new Packet_ServerMessage_Status(NetConfig.message_versionIncompatible);
                            break;
                        case LoginCodes.WrongPassword:
                            packet_ServerMessage_Status =
                                new Packet_ServerMessage_Status(NetConfig.message_wrongPassword);
                            break;
                        case LoginCodes.NotRegistered:
                            packet_ServerMessage_Status =
                                new Packet_ServerMessage_Status(NetConfig.message_notRegistered(message_Login_Request.login ?? string.Empty));
                            break;
                        case LoginCodes.AlreadyConnected:
                            packet_ServerMessage_Status =
                                new Packet_ServerMessage_Status(NetConfig.message_alreadyConnectedLogin);
                            break;
                        case LoginCodes.InvalidPassword:
                            packet_ServerMessage_Status =
                                new Packet_ServerMessage_Status(NetConfig.message_invalidPassword);
                            break;
                        default:
                            packet_ServerMessage_Status =
                                new Packet_ServerMessage_Status(NetConfig.message_refused);
                            break;
                    }
                    LogWarning(NetConfig.message_undefined(packet_ServerMessage_Status.message));
                    LoginAttemptFailed(tcpClient);
                    await SendMessage(tcpClient, PacketTypes.Login_Refuse, packet_ServerMessage_Status.ToJson());
                }
                return;
            case PacketTypes.Sync_Data: {
                    Packet_Sync_Data_Client packet_Sync_Data = Json.ToObj<Packet_Sync_Data_Client>(payload);
                    if (packet_Sync_Data is null) return;
                    ClientInfo clientInfo = Tcp_Info(tcpClient);
                    if (clientInfo is null) return;
                    long now = NetConfig.currectTimeLong;

                    // Logins: clients share the full account set (friendly LAN
                    // trust model); validate fields/bounds and never accept
                    // malformed auth material.
                    bool changed = false;
                    List<ClientInfo> clientInfos = packet_Sync_Data.Logins;
                    if (clientInfos is not null) {
                        lock (gate) {
                            for (int m = 0; m < clientInfos.Count; m++) {
                                ClientInfo incoming = clientInfos[m];
                                if (incoming is null || incoming.guid == Guid.Empty) continue;
                                if (!IsValidLogin(incoming.login)) continue;
                                if (!TryNormalizeAuth(incoming, out string hash, out string salt, out int iterations)) continue;

                                long incomingTimestamp = Math.Min(incoming.timestampLastChange, now);
                                ClientInfo existing = ClientLogins.FirstOrDefault(x => x.guid == incoming.guid);
                                if (existing != null) {
                                    if (existing.timestampLastChange >= incomingTimestamp) continue;

                                    string newName = SanitizeDisplayName(incoming.name, existing.login);
                                    string avatar = incoming.avatar ?? string.Empty;
                                    if (avatar.Length > 0 && !IsValidAvatar(avatar)) continue;

                                    changed = true;
                                    existing.name = newName;
                                    existing.avatar = avatar;
                                    if (IsValidColorName(incoming.colorUser)) existing.colorUser = incoming.colorUser;
                                    if (IsValidColorName(incoming.colorChat)) existing.colorChat = incoming.colorChat;
                                    existing.hash = hash;
                                    existing.salt = salt;
                                    existing.hashIterations = iterations;
                                    existing.timestampLastChange = incomingTimestamp;
                                } else {
                                    if (ClientLogins.Any(x => x.login == incoming.login)) continue;
                                    ClientInfo added = new ClientInfo();
                                    added.guid = incoming.guid;
                                    added.login = incoming.login;
                                    added.name = SanitizeDisplayName(incoming.name, incoming.login);
                                    string avatar = incoming.avatar ?? string.Empty;
                                    if (avatar.Length > 0 && !IsValidAvatar(avatar)) avatar = string.Empty;
                                    added.avatar = avatar;
                                    if (IsValidColorName(incoming.colorUser)) added.colorUser = incoming.colorUser;
                                    if (IsValidColorName(incoming.colorChat)) added.colorChat = incoming.colorChat;
                                    added.hash = hash;
                                    added.salt = salt;
                                    added.hashIterations = iterations;
                                    added.timestampLastChange = incomingTimestamp;
                                    ClientLogins.Add(added);
                                    changed = true;
                                }
                            }
                        }
                    }
                    if (changed) SaveClientLogins();

                    List<ClientInfo> loginsSnapshot = ClientLoginsSnapshot();
                    if (changed) {
                        await SendMessage_All(PacketTypes.Sync_Server_Logins, loginsSnapshot.ToJson().ToPayload());
                    } else {
                        await SendMessage(tcpClient, PacketTypes.Sync_Server_Logins, loginsSnapshot.ToJson().ToPayload(), false);
                    }

                    // Users
                    var payloadNew = ClientsSnapshot().Select(x => x.Value).ToList().ToJson();
                    await SendMessage(tcpClient, PacketTypes.Sync_Server_User_Connected_All, payloadNew.ToPayload(), false);

                    if (clientInfo != null) {
                        await SendMessage_Except(tcpClient, PacketTypes.Sync_Server_User_Connected, clientInfo.ToJson().ToPayload());
                    }

                    // Rooms: clients share room history with the host; keep the
                    // merge permissive but structurally validated.
                    HashSet<Room> roomsChanged = new HashSet<Room>();
                    List<Room> incomingRooms = packet_Sync_Data.Rooms;
                    if (incomingRooms is not null) {
                        lock (gate) {
                            for (int r = 0; r < incomingRooms.Count; r++) {
                                Room room_packet = incomingRooms[r];
                                if (room_packet is null) continue;
                                room_packet.MemberGuids ??= new List<Guid>();
                                room_packet.Messages ??= new System.Collections.ObjectModel.ObservableCollection<Chat_Message>();

                                Room room_Found = Rooms.FirstOrDefault(x => x.guid == room_packet.guid);
                                if (room_Found != null) {
                                    room_Found.MemberGuids ??= new List<Guid>();
                                    for (int g = 0; g < room_packet.MemberGuids.Count; g++) {
                                        Guid memberGuid = room_packet.MemberGuids[g];
                                        if (memberGuid == Guid.Empty) continue;
                                        if (!room_Found.MemberGuids.Contains(memberGuid)) {
                                            room_Found.MemberGuids.Add(memberGuid);
                                            roomsChanged.Add(room_Found);
                                        }
                                    }

                                    Dictionary<Guid, int> indexByGuid = new Dictionary<Guid, int>();
                                    for (int m = 0; m < room_Found.Messages.Count; m++)
                                        indexByGuid[room_Found.Messages[m].guid] = m;

                                    for (int m = 0; m < room_packet.Messages.Count; m++) {
                                        Chat_Message incoming = ValidateSyncedMessage(room_packet.Messages[m], room_Found.guid, now);
                                        if (incoming is null) continue;

                                        if (indexByGuid.TryGetValue(incoming.guid, out int index)) {
                                            if (MessageVersion(room_Found.Messages[index]) < MessageVersion(incoming)) {
                                                room_Found.Messages[index] = incoming;
                                                roomsChanged.Add(room_Found);
                                            }
                                        } else {
                                            if (room_Found.Messages.Count >= NetConfig.maxMessagesPerRoom) break;
                                            indexByGuid[incoming.guid] = room_Found.Messages.Count;
                                            room_Found.Messages.Add(incoming);
                                            roomsChanged.Add(room_Found);
                                        }
                                    }
                                } else {
                                    if (Rooms.Count >= NetConfig.maxRooms) continue;

                                    Room newRoom = new Room(SanitizeRoomName(room_packet.name));
                                    newRoom.guid = room_packet.guid;
                                    newRoom.pinned = room_packet.pinned;
                                    newRoom.MemberGuids = new List<Guid>();
                                    for (int g = 0; g < room_packet.MemberGuids.Count && newRoom.MemberGuids.Count < 1024; g++) {
                                        Guid memberGuid = room_packet.MemberGuids[g];
                                        if (memberGuid != Guid.Empty && !newRoom.MemberGuids.Contains(memberGuid))
                                            newRoom.MemberGuids.Add(memberGuid);
                                    }
                                    HashSet<Guid> seenGuids = new HashSet<Guid>();
                                    for (int m = 0; m < room_packet.Messages.Count; m++) {
                                        if (newRoom.Messages.Count >= NetConfig.maxMessagesPerRoom) break;
                                        Chat_Message message = ValidateSyncedMessage(room_packet.Messages[m], newRoom.guid, now);
                                        if (message is null) continue;
                                        if (!seenGuids.Add(message.guid)) continue;
                                        newRoom.Messages.Add(message);
                                    }
                                    Rooms.Add(newRoom);
                                    roomsChanged.Add(newRoom);
                                }
                            }
                        }
                    }

                    List<Guid> targets = new List<Guid>();
                    foreach (Room roomChanged in roomsChanged) {
                        foreach (Guid memberGuid in RoomMemberSnapshot(roomChanged)) {
                            if (!targets.Contains(memberGuid)) targets.Add(memberGuid);
                        }
                    }
                    List<Room> allRooms = RoomsSnapshot();
                    List<KeyValuePair<TcpClient, ClientInfo>> clientsSnapshot = ClientsSnapshot();
                    for (int t = 0; t < targets.Count; t++) {
                        Guid targetGuid = targets[t];
                        if (clientInfo is not null && targetGuid == clientInfo.guid) continue;
                        TcpClient tcpClientToUpdate = clientsSnapshot.FirstOrDefault(x => x.Value.guid == targetGuid).Key;
                        if (tcpClientToUpdate is null || tcpClientToUpdate == tcpClient) continue;

                        List<Room> roomsForClient = allRooms
                            .Where(x => x.MemberGuids.Contains(targetGuid)).ToList();
                        if (roomsForClient.Count == 0) continue;

                        await SendMessage(tcpClientToUpdate, PacketTypes.Sync_Server_Rooms, roomsForClient.ToJson().ToPayload(), true);
                    }

                    if (clientInfo != null) {
                        List<Room> syncRooms = RoomsSnapshot()
                            .Where(x => x.MemberGuids.Contains(clientInfo.guid)).ToList();
                        await SendMessage(tcpClient, PacketTypes.Sync_Server_Rooms, syncRooms.ToJson().ToPayload(), true);

                        int queue = Queue();
                        Logger.Log($"Queue:{queue}");
                        Packet_Sync_Finished packet_Login_ServerFinished = new Packet_Sync_Finished(queue);
                        await SendMessage(tcpClient, PacketTypes.Sync_Server_Finished, packet_Login_ServerFinished.ToJson());

                        /// Announce the login once per shared room
                        string newPayloadString = NetConfig.message_clientConnected(clientInfo.name);
                        foreach (Room room in RoomsSnapshot()) {
                            List<Guid> memberGuids = RoomMemberSnapshot(room);
                            if (!memberGuids.Contains(clientInfo.guid)) continue;

                            foreach (var clientKV in ClientsSnapshot()) {
                                if (!memberGuids.Contains(clientKV.Value.guid)) continue;
                                /// Don't tell a user that they themselves connected.
                                if (clientKV.Value.guid == clientInfo.guid) continue;

                                Packet_ServerMessage_Runtime packet_ServerMessage =
                                    new Packet_ServerMessage_Runtime(newPayloadString, room.guid);
                                await SendMessage(clientKV.Key, PacketTypes.Server_Message, packet_ServerMessage.ToJson());
                            }
                        }
                    }
                }
                return;

            case PacketTypes.ChangePassword_Client_Reqiest: {
                    Packet_PasswordChange_Request packet_PasswordChange_Request = Json.ToObj<Packet_PasswordChange_Request>(payload);
                    if (packet_PasswordChange_Request is null) return;
                    if (IsLoginThrottled(tcpClient)) {
                        await SendMessage(tcpClient, PacketTypes.Server_Message_Status,
                            new Packet_ServerMessage_Status(NetConfig.message_tooManyAttempts).ToJson());
                        return;
                    }
                    ClientInfo clientInfo = string.IsNullOrEmpty(packet_PasswordChange_Request.login)
                        ? null
                        : login_info(packet_PasswordChange_Request.login);

                    if (clientInfo != null) {
                        Log(NetConfig.message_resgistered(packet_PasswordChange_Request.login));
                        bool allowed = true;
                        if (packet_PasswordChange_Request.password == packet_PasswordChange_Request.newPassword) allowed = false;
                        if (!NetConfig.isValidPassword(packet_PasswordChange_Request.newPassword)) allowed = false;
                        if (!PasswordHasher.Verify(packet_PasswordChange_Request.password, clientInfo)) allowed = false;

                        if (!allowed) {
                            LogWarning(NetConfig.message_passwordChangeRefusedLogin(clientInfo.login));
                            LoginAttemptFailed(tcpClient);
                            Packet_ServerMessage_Status packet_ServerMessage =
                                new Packet_ServerMessage_Status(NetConfig.message_passwordChangeRefused);
                            await SendMessage(tcpClient, PacketTypes.Server_Message_Status, packet_ServerMessage.ToJson());
                            return;
                        }

                        LoginAttemptSucceeded(tcpClient);
                        LogInfo(NetConfig.message_passwordChangeAccepted(clientInfo.name));
                        PasswordHasher.Create(packet_PasswordChange_Request.newPassword, out clientInfo.hash, out clientInfo.salt);
                        clientInfo.hashIterations = PasswordHasher.HashIterations;
                        clientInfo.timestampLastChange = NetConfig.currectTimeLong;
                        SaveClientLogins();
                        await SendMessage_All(PacketTypes.Sync_Server_Logins, Json.ToJson(ClientLoginsSnapshot()));
                        await SendMessage(tcpClient, PacketTypes.ChangePassword_Server_Accept, [], false);
                    } else {
                        Log(NetConfig.message_notRegistered(packet_PasswordChange_Request.login ?? string.Empty));
                        if (CanAddLogin()) {
                            clientInfo = AddLogin(packet_PasswordChange_Request.login, packet_PasswordChange_Request.password);

                            /// The registrant never got a Login_Accept, so preserve the hostable hint here
                            lock (gate) {
                                if (hostablePending.TryGetValue(tcpClient, out bool hostablePendingValue))
                                    clientInfo.hostable = hostablePendingValue;
                            }

                            SaveClientLogins();
                            /// Everyone has to learn about the new login, not only the registrant
                            await SendMessage_All(PacketTypes.Sync_Server_Logins, Json.ToJson(ClientLoginsSnapshot()));
                            await ConnectClient(tcpClient, clientInfo);
                        } else {
                            LoginAttemptFailed(tcpClient);
                            Packet_ServerMessage_Status packet_ServerMessage =
                                new Packet_ServerMessage_Status(NetConfig.message_invalidPassword);
                            await SendMessage(tcpClient, PacketTypes.Login_Refuse, packet_ServerMessage.ToJson());
                        }
                        return;

                        bool CanAddLogin () {
                            if (!IsValidLogin(packet_PasswordChange_Request.login)) return false;
                            if (!NetConfig.isValidPassword(packet_PasswordChange_Request.password)) return false;
                            if (!NetConfig.isValidPassword(packet_PasswordChange_Request.newPassword)) return false;
                            if (!string.Equals(packet_PasswordChange_Request.password, packet_PasswordChange_Request.newPassword))
                                return false;
                            return true;
                        }
                    }
                }
                return;

            case PacketTypes.Room_Create: {
                    ClientInfo clientInfo = Tcp_Info(tcpClient);
                    if (clientInfo == null) return;
                    if (!AllowRate(roomCreateRates, tcpClient, 10, 60_000)) return;

                    Guid userGuid = clientInfo.guid;
                    if (!Guid.TryParse(payload.ToPayloadString(), out Guid userGuidTarget)) return;
                    if (userGuidTarget == userGuid) return;

                    ClientInfo clientInfoWith = guid_info(userGuidTarget);
                    if (clientInfoWith == null) return;

                    Room room = RoomFind_Direct(userGuid, userGuidTarget);
                    if (room is null) {
                        List<Guid> roomMembers = new List<Guid>() { clientInfo.guid, clientInfoWith.guid };
                        room = RoomAdd(NetConfig.message_roomName(clientInfo.name, clientInfoWith.name), roomMembers);
                    }

                    RoomMeta roomMeta = new RoomMeta(room);
                    await SendMessage(tcpClient, PacketTypes.Room_Create, roomMeta.ToJson());

                    TcpClient tcpClientWith = guid_clientInfoKV(userGuidTarget).Key;
                    if (tcpClientWith == null) return;
                    await SendMessage(tcpClientWith, PacketTypes.Room_Create, roomMeta.ToJson());
                }
                return;

            case PacketTypes.Room_Update: {
                    ClientInfo clientInfo = Tcp_Info(tcpClient);
                    if (clientInfo == null) return;
                    if (!AllowRate(roomUpdateRates, tcpClient, 30, 60_000)) return;

                    Packet_Room_Update packet = Json.ToObj<Packet_Room_Update>(payload);
                    if (packet is null) return;
                    Room room = RoomFind(packet.roomGuid);
                    if (room is null) return;
                    if (!RoomMemberSnapshot(room).Contains(clientInfo.guid)) return;

                    room.name = SanitizeRoomName(packet.name);
                    room.pinned = packet.pinned;
                    Packet_Room_Update updated = new Packet_Room_Update(room.guid, room.name, room.pinned);
                    await SendMessage_List(clientsInRoom(room), PacketTypes.Room_Update, updated.ToJson());
                }
                return;

            case PacketTypes.Room_Delete: {
                    ClientInfo clientInfo = Tcp_Info(tcpClient);
                    if (clientInfo == null) return;
                    if (!AllowRate(roomUpdateRates, tcpClient, 30, 60_000)) return;

                    if (!Guid.TryParse(payload.ToPayloadString(), out Guid roomGuid)) return;
                    if (roomGuid == Room.message_roomDefaultGuid) return;
                    Room room = RoomFind(roomGuid);
                    if (room is null) return;
                    if (!RoomMemberSnapshot(room).Contains(clientInfo.guid)) return;

                    List<TcpClient> targets = clientsInRoom(room);
                    lock (gate) Rooms.Remove(room);
                    await SendMessage_List(targets, PacketTypes.Room_Delete, roomGuid.ToString());
                }
                return;

            case PacketTypes.Chat_Client: {
                    ClientInfo clientInfo = Tcp_Info(tcpClient);
                    if (clientInfo == null) return;
                    if (!AllowRate(chatRates, tcpClient, 30, 5_000)) return;

                    Packet_Chat_Client packet_Message_Client = Json.ToObj<Packet_Chat_Client>(payload);
                    if (packet_Message_Client?.cipher is null) return;
                    if (packet_Message_Client.cipher.Length > NetConfig.maxMessageLength) return;
                    Room room = RoomFind(packet_Message_Client.chatGuid);
                    if (room == null) {
                        LogWarning(NetConfig.message_noTargetRoom(packet_Message_Client.chatGuid));
                        return;
                    }
                    if (!RoomMemberSnapshot(room).Contains(clientInfo.guid)) {
                        LogWarning($"Chat: {clientInfo.login} is not a member of {room.guid}");
                        return;
                    }

                    Packet_Chat_Server packet_Message_Server = new Packet_Chat_Server(packet_Message_Client, clientInfo.guid);
                    packet_Message_Server.roomGuid = room.guid;
                    lock (gate) {
                        if (room.Messages.Count >= NetConfig.maxMessagesPerRoom) return;
                        room.Messages.Add(packet_Message_Server);
                    }
                    var list = clientsInRoom(room);
                    await SendMessage_List(list, PacketTypes.Chat_Server, packet_Message_Server.ToJson());
                }
                return;

            case PacketTypes.Chat_Edit: {
                    ClientInfo clientInfo = Tcp_Info(tcpClient);
                    if (clientInfo == null) return;
                    if (!AllowRate(chatRates, tcpClient, 30, 5_000)) return;

                    Packet_Chat_Edit packet = Json.ToObj<Packet_Chat_Edit>(payload);
                    if (packet is null) return;
                    if (packet.cipher is null || packet.cipher.Length > NetConfig.maxMessageLength) return;

                    Room room = RoomFind(packet.roomGuid);
                    if (room is null) return;
                    if (!RoomMemberSnapshot(room).Contains(clientInfo.guid)) return;

                    Packet_Chat_Server updated;
                    lock (gate) {
                        int index = -1;
                        for (int i = 0; i < room.Messages.Count; i++) {
                            if (room.Messages[i] is Packet_Chat_Server chat && chat.guid == packet.messageGuid) {
                                index = i;
                                break;
                            }
                        }
                        if (index < 0) return;
                        Packet_Chat_Server existing = (Packet_Chat_Server)room.Messages[index];
                        /// Only the author may edit their own message.
                        if (existing.userGuid != clientInfo.guid) return;

                        updated = new Packet_Chat_Server();
                        updated.guid = existing.guid;
                        updated.roomGuid = room.guid;
                        updated.userGuid = existing.userGuid;
                        updated.timestamp = existing.timestamp;
                        updated.cipher = packet.cipher;
                        updated.edited = true;
                        updated.editedTimestamp = NetConfig.currectTimeLong;
                        room.Messages[index] = updated;
                    }

                    await SendMessage_List(clientsInRoom(room), PacketTypes.Chat_Edit, updated.ToJson());
                }
                return;

            case PacketTypes.Chat_Delete: {
                    ClientInfo clientInfo = Tcp_Info(tcpClient);
                    if (clientInfo == null) return;
                    if (!AllowRate(chatRates, tcpClient, 30, 5_000)) return;

                    Packet_Chat_Delete packet = Json.ToObj<Packet_Chat_Delete>(payload);
                    if (packet is null || packet.messageGuid == Guid.Empty) return;

                    Room room = RoomFind(packet.roomGuid);
                    if (room is null) return;
                    if (!RoomMemberSnapshot(room).Contains(clientInfo.guid)) return;

                    string fileToDelete = null;
                    lock (gate) {
                        int index = -1;
                        Guid authorGuid = Guid.Empty;
                        Packet_File_Server removedFile = null;
                        for (int i = 0; i < room.Messages.Count; i++) {
                            Chat_Message message = room.Messages[i];
                            if (message.guid != packet.messageGuid) continue;
                            if (message is Packet_Chat_Server chat) {
                                authorGuid = chat.userGuid;
                                index = i;
                                break;
                            }
                            if (message is Packet_File_Server file) {
                                authorGuid = file.userGuid;
                                removedFile = file;
                                index = i;
                                break;
                            }
                        }
                        if (index < 0) return;
                        /// Only the author may delete their own message.
                        if (authorGuid != clientInfo.guid) return;
                        room.Messages.RemoveAt(index);
                        if (removedFile is not null) {
                            Guid storage = removedFile.storageGuid == Guid.Empty
                                ? removedFile.guid : removedFile.storageGuid;
                            bool shared = false;
                            for (int i = 0; i < room.Messages.Count; i++) {
                                if (room.Messages[i] is Packet_File_Server other) {
                                    Guid otherStorage = other.storageGuid == Guid.Empty
                                        ? other.guid : other.storageGuid;
                                    if (otherStorage == storage) { shared = true; break; }
                                }
                            }
                            if (!shared) {
                                fileToDelete = Dirs.chatFileResolvePath(room.guid.ToString(),
                                    removedFile.guid, storage, removedFile.name);
                            }
                        }
                    }

                    if (fileToDelete is not null) {
                        try { if (File.Exists(fileToDelete)) File.Delete(fileToDelete); }
                        catch (Exception ex) { LogWarning($"Chat_Delete file remove failed: {ex.GetType().Name}"); }
                        UploadState upload;
                        lock (gate) activeUploads.TryGetValue(packet.messageGuid, out upload);
                        if (upload is not null) AbortUpload(upload, broadcastDelete: false, "deleted");
                    }

                    await SendMessage_List(clientsInRoom(room), PacketTypes.Chat_Delete,
                        new Packet_Chat_Delete(room.guid, packet.messageGuid).ToJson());
                }
                return;

            case PacketTypes.File_Upload_Start: {
                    ClientInfo clientInfo = Tcp_Info(tcpClient);
                    if (clientInfo == null) return;
                    if (!AllowRate(fileRates, tcpClient, 20, 30_000)) return;

                    Packet_File packet_File = Json.ToObj<Packet_File>(payload);
                    if (packet_File is null || packet_File.guid == Guid.Empty) return;

                    Room room = RoomFind(packet_File.roomGuid);
                    if (room is null) return;
                    if (!RoomMemberSnapshot(room).Contains(clientInfo.guid)) {
                        LogWarning($"File_Upload_Start: {clientInfo.login} is not a member of {room.guid}");
                        return;
                    }
                    long size = packet_File.size;
                    if (size < 0 || size > NetConfig.maxFileSize) {
                        LogWarning($"File_Upload_Start too large: {size}");
                        return;
                    }

                    Guid fileGuid = packet_File.guid;
                    string name = Dirs.SanitizeFileName(packet_File.name ?? string.Empty);
                    if (string.IsNullOrWhiteSpace(name)) name = "file";
                    string roomGuidString = room.guid.ToString();
                    string finalPath = Dirs.chatFileMessagePath(roomGuidString, fileGuid, name);
                    string tempPath = finalPath + ".part";

                    FileStream stream = null;
                    try {
                        Dirs.DirectoryExists(Dirs.chatFileFolderPath(roomGuidString));
                        string folder = Path.GetDirectoryName(tempPath);
                        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                        if (File.Exists(tempPath)) File.Delete(tempPath);
                        stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write,
                            FileShare.None, 64 * 1024, FileOptions.SequentialScan);
                    } catch (Exception ex) {
                        LogWarning($"File_Upload_Start unavailable: {ex.Message}");
                        try { stream?.Dispose(); } catch { }
                        try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
                        return;
                    }

                    UploadState state = null;
                    Packet_File_Server fileMessage = null;
                    lock (gate) {
                        bool valid = room.Messages.Count < NetConfig.maxMessagesPerRoom &&
                            !activeUploads.ContainsKey(fileGuid) &&
                            !room.Messages.Any(x => x.guid == fileGuid);
                        if (valid) {
                            fileMessage = new Packet_File_Server();
                            fileMessage.guid = fileGuid;
                            fileMessage.roomGuid = room.guid;
                            fileMessage.userGuid = clientInfo.guid;
                            fileMessage.name = name;
                            fileMessage.size = size;
                            fileMessage.timestamp = NetConfig.currectTimeLong;

                            state = new UploadState {
                                Client = tcpClient,
                                RoomGuid = room.guid,
                                FileGuid = fileGuid,
                                Name = name,
                                Size = size,
                                FinalPath = finalPath,
                                TempPath = tempPath,
                                Stream = stream,
                                Message = fileMessage,
                            };
                            room.Messages.Add(fileMessage);
                            activeUploads[fileGuid] = state;
                        }
                    }
                    if (state is null) {
                        try { stream.Dispose(); } catch { }
                        try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
                        return;
                    }

                    LogInfo($"File upload start: {name} ({size} bytes)");
                    await SendMessage_List(clientsInRoom(room), PacketTypes.File_Notify,
                        fileMessage.ToJson().ToPayload());
                }
                return;

            case PacketTypes.File_Upload_Chunk: {
                    if (payload is null || payload.Length <= 16) return;
                    Guid fileGuid = new Guid(payload.AsSpan(0, 16));
                    UploadState state;
                    lock (gate) activeUploads.TryGetValue(fileGuid, out state);
                    if (state is null || !ReferenceEquals(state.Client, tcpClient)) return;

                    int dataOffset = 16;
                    int dataLen = payload.Length - dataOffset;
                    if ((long)dataLen > NetConfig.fileChunkSize) {
                        AbortUpload(state);
                        return;
                    }

                    bool abort = false;
                    lock (state.Sync) {
                        if (state.Aborted || state.Completed) return;
                        if (state.Received + dataLen > state.Size) {
                            abort = true;
                        } else {
                            try {
                                state.Stream.Write(payload, dataOffset, dataLen);
                                state.Received += dataLen;
                            } catch (Exception ex) {
                                LogWarning($"File_Upload_Chunk write failed: {ex.Message}");
                                abort = true;
                            }
                        }
                    }
                    if (abort) AbortUpload(state);
                }
                return;

            case PacketTypes.File_Upload_End: {
                    if (payload is null || payload.Length < 17) return;
                    Guid fileGuid = new Guid(payload.AsSpan(0, 16));
                    byte status = payload[16];
                    UploadState state;
                    lock (gate) activeUploads.TryGetValue(fileGuid, out state);
                    if (state is null || !ReferenceEquals(state.Client, tcpClient)) return;

                    if (status != 1) {
                        AbortUpload(state);
                        return;
                    }
                    bool sizeOk;
                    lock (state.Sync) {
                        if (state.Aborted || state.Completed) return;
                        sizeOk = state.Received == state.Size;
                    }
                    if (!sizeOk) {
                        AbortUpload(state, true, "size mismatch");
                        return;
                    }
                    await CompleteUpload(state);
                }
                return;

            case PacketTypes.Chat_File: {
                    ClientInfo clientInfo = Tcp_Info(tcpClient);
                    if (clientInfo == null) return; /// Invalid User
                    if (!AllowRate(fileRates, tcpClient, 5, 30_000)) return;

                    Packet_File packet_File;
                    byte[] payloadFile;
                    try {
                        Packet.ParseFilePayload(payload, out byte[] payloadMeta, out payloadFile);
                        packet_File = payloadMeta.ToObj<Packet_File>();
                    } catch (Exception ex) {
                        LogWarning($"Chat_File invalid payload: {ex.GetType().Name}");
                        return;
                    }
                    if (packet_File is null) return;

                    Room room = RoomFind(packet_File.roomGuid);
                    if (room is null) return; /// Invalid Room
                    if (!RoomMemberSnapshot(room).Contains(clientInfo.guid)) {
                        LogWarning($"Chat_File: {clientInfo.login} is not a member of {room.guid}");
                        return;
                    }
                    if (payloadFile.LongLength > NetConfig.maxFileSize) {
                        LogWarning($"Chat_File too large: {payloadFile.LongLength}");
                        return;
                    }
                    if (packet_File.guid == Guid.Empty) return;
                    lock (gate) {
                        if (room.Messages.Count >= NetConfig.maxMessagesPerRoom) return;
                        if (room.Messages.Any(x => x.guid == packet_File.guid)) return;
                    }

                    /// Host is authoritative for author, name, size and time.
                    packet_File.userGuid = clientInfo.guid;
                    packet_File.name = Dirs.SanitizeFileName(packet_File.name ?? string.Empty);
                    if (string.IsNullOrWhiteSpace(packet_File.name)) packet_File.name = "file";
                    packet_File.size = payloadFile.LongLength;
                    packet_File.timestamp = NetConfig.currectTimeLong;

                    string hash = Dirs.FileHashSha256(payloadFile);
                    Guid storage = Guid.Empty;
                    bool legacyHashesChanged = false;
                    List<Chat_Message> snapshot;
                    lock (gate) snapshot = room.Messages.ToList();
                    foreach (Packet_File_Server candidate in snapshot.OfType<Packet_File_Server>()) {
                        if (candidate.guid == packet_File.guid || candidate.size != payloadFile.LongLength) continue;
                        string candidateHash = candidate.hash;
                        if (string.IsNullOrEmpty(candidateHash)) {
                            string candidatePath = Dirs.chatFileResolvePath(room.guid.ToString(),
                                candidate.guid, candidate.storageGuid, candidate.name);
                            try {
                                if (!File.Exists(candidatePath) || new FileInfo(candidatePath).Length != candidate.size) continue;
                                candidateHash = Dirs.FileHashSha256(candidatePath);
                            } catch { continue; }
                            candidate.hash = candidateHash;
                            legacyHashesChanged = true;
                        }
                        if (candidateHash == hash) {
                            storage = candidate.storageGuid == Guid.Empty ? candidate.guid : candidate.storageGuid;
                            break;
                        }
                    }
                    packet_File.hash = hash;
                    packet_File.storageGuid = storage;

                    /// Keep the host's own copy so late joiners / File_Request can be served.
                    if (storage == Guid.Empty) {
                        string roomGuidString = room.guid.ToString();
                        Dirs.DirectoryExists(Dirs.chatFileFolderPath(roomGuidString));
                        await File.WriteAllBytesAsync(
                            Dirs.chatFileMessagePath(roomGuidString, packet_File.guid, packet_File.name), payloadFile);
                    }

                    byte[] payloadMetaNew = packet_File.ToJson().ToPayload();
                    byte[] filePayload = Packet.BuildFilePayload(payloadMetaNew, payloadFile);

                    Packet_File_Server fileMessage = new Packet_File_Server(packet_File);
                    lock (gate) room.Messages.Add(fileMessage);
                    if (legacyHashesChanged) room.SaveMessages();

                    var list = clientsInRoom(room);
                    await SendMessage_List(list, PacketTypes.Chat_File, filePayload);
                }
                return;

            case PacketTypes.File_Request: {
                    ClientInfo clientInfo = Tcp_Info(tcpClient);
                    if (clientInfo == null) return;
                    if (!AllowRate(fileRequestRates, tcpClient, 300, 30_000)) return;

                    Packet_File_Request request = Json.ToObj<Packet_File_Request>(payload);
                    if (request is null) return;

                    Room room = RoomFind(request.roomGuid);
                    if (room is null || !RoomMemberSnapshot(room).Contains(clientInfo.guid)) return;

                    Packet_File_Server fileMessage;
                    lock (gate) {
                        fileMessage = room.Messages.OfType<Packet_File_Server>()
                            .FirstOrDefault(x => x.guid == request.fileGuid);
                    }
                    if (fileMessage is null) return;

                    string name = Dirs.SanitizeFileName(fileMessage.name ?? string.Empty);
                    if (string.IsNullOrWhiteSpace(name)) name = "file";
                    Guid roomGuid = room.guid;
                    Guid fileGuid = fileMessage.guid;
                    long expectedSize = fileMessage.size;

                    /// Never await an upload/download from the receive loop: a client
                    /// requesting its own upload would otherwise deadlock the connection.
                    _ = Task.Run(() => ServeFileAsync(tcpClient, roomGuid, fileGuid, name, expectedSize));
                }
                return;

            case PacketTypes.Profile_Update_Client: {
                    ClientInfo clientInfo = Tcp_Info(tcpClient);
                    if (clientInfo == null) return;
                    if (!AllowRate(profileRates, tcpClient, 5, 10_000)) return;

                    ClientInfo packet = Json.ToObj<ClientInfo>(payload);
                    if (packet is null) return;

                    string newName = SanitizeDisplayName(packet.name, clientInfo.login);
                    clientInfo.name = newName;

                    string avatar = packet.avatar ?? string.Empty;
                    if (avatar.Length == 0) {
                        clientInfo.avatar = string.Empty;
                    } else if (IsValidAvatar(avatar)) {
                        clientInfo.avatar = avatar;
                    }

                    if (IsValidColorName(packet.colorUser)) clientInfo.colorUser = packet.colorUser;
                    if (IsValidColorName(packet.colorChat)) clientInfo.colorChat = packet.colorChat;

                    clientInfo.timestampLastChange = NetConfig.currectTimeLong;

                    ClientInfo stored = login_info(clientInfo.login);
                    if (stored != null && !ReferenceEquals(stored, clientInfo)) {
                        stored.name = clientInfo.name;
                        stored.avatar = clientInfo.avatar;
                        stored.colorUser = clientInfo.colorUser;
                        stored.colorChat = clientInfo.colorChat;
                        stored.timestampLastChange = clientInfo.timestampLastChange;
                    }
                    SaveClientLogins();

                    await SendMessage_All(PacketTypes.Sync_Server_Logins, ClientLoginsSnapshot().ToJson().ToPayload());
                }
                return;

            case PacketTypes.LogOut_Client: {
                    await Client_Disconnected(tcpClient);
                    /// Client waits for the socket to close before showing
                    /// the login form again.
                    try { tcpClient.Close(); } catch { }
                }
                return;

            default: {
                    LogWarning(NetConfig.message_unhandledHeader(type, payload));
                }
                return;
        }
    }

    protected override async Task HandleConnectionLost (TcpClient tcpClient) {
        await Client_Disconnected(tcpClient);
    }

    private void SaveClientLogins () {
        try {
            List<ClientInfo> logins = ClientLoginsSnapshot();
            StringBuilder text = new StringBuilder();
            for (int l = 0; l < logins.Count; l++) {
                text.Append(Json.ToJson(logins[l])).Append(Environment.NewLine);
            }
            File.WriteAllText(Dirs.loginsFilePath, text.ToString());
        } catch (Exception ex) {
            LogError($"Logins save error: {ex.Message}");
        }
    }

    private static string SanitizeDisplayName (string name, string fallback) {
        name = (name ?? string.Empty).Trim();
        if (name.Length == 0) name = fallback ?? string.Empty;
        if (name.Length > NetConfig.maxDisplayNameLength)
            name = name.Substring(0, NetConfig.maxDisplayNameLength);
        return name;
    }

    private static string SanitizeRoomName (string name) {
        name = (name ?? string.Empty).Trim();
        if (name.Length == 0) name = "Chat";
        if (name.Length > NetConfig.maxRoomNameLength)
            name = name.Substring(0, NetConfig.maxRoomNameLength);
        return name;
    }

    private static bool IsValidLogin (string login) {
        if (string.IsNullOrWhiteSpace(login)) return false;
        if (login.Length > 64) return false;
        if (login != login.Trim()) return false;
        for (int i = 0; i < login.Length; i++)
            if (char.IsControl(login[i])) return false;
        return true;
    }

    private static bool IsValidColorName (string value) {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 32) return false;
        for (int i = 0; i < value.Length; i++) {
            char c = value[i];
            bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '#';
            if (!ok) return false;
        }
        return true;
    }

    private static bool IsValidAvatar (string base64) {
        if (string.IsNullOrEmpty(base64) || base64.Length > NetConfig.maxAvatarLength) return false;
        try {
            Convert.FromBase64String(base64);
            return true;
        } catch {
            return false;
        }
    }

    /// Validate shared auth material coming from client sync.
    private static bool TryNormalizeAuth (ClientInfo info, out string hash, out string salt, out int iterations) {
        hash = info.hash;
        salt = info.salt;
        iterations = info.hashIterations;
        if (string.IsNullOrEmpty(hash) || string.IsNullOrEmpty(salt)) return false;
        try {
            byte[] h = Convert.FromBase64String(hash);
            byte[] s = Convert.FromBase64String(salt);
            if (h.Length != 32 || s.Length < 8) return false;
        } catch {
            return false;
        }
        if (iterations <= 0) iterations = PasswordHasher.LegacyIterations;
        if (iterations < PasswordHasher.LegacyIterations || iterations > 5_000_000) return false;
        return true;
    }

    /// Sanitize a message coming from a client's Sync_Data before it enters
    /// the host's room history.
    private static long MessageVersion (Chat_Message message) {
        if (message is Packet_Chat_Server chat && chat.edited &&
            chat.editedTimestamp > chat.timestamp)
            return chat.editedTimestamp;
        return message.timestamp;
    }

    private static Chat_Message ValidateSyncedMessage (Chat_Message message, Guid roomGuid, long now) {
        if (message is null || message.guid == Guid.Empty || message.roomGuid != roomGuid) return null;
        if (message.timestamp <= 0) return null;
        if (message.timestamp > now) message.timestamp = now;

        if (message is Packet_Chat_Server chat) {
            chat.cipher ??= Array.Empty<byte>();
            if (chat.cipher.Length > NetConfig.maxMessageLength) return null;
            if (chat.edited) {
                if (chat.editedTimestamp <= 0) chat.editedTimestamp = chat.timestamp;
                if (chat.editedTimestamp > now) chat.editedTimestamp = now;
            } else {
                chat.editedTimestamp = 0;
            }
            return chat;
        }
        if (message is Packet_File_Server file) {
            if (file.size < 0 || file.size > NetConfig.maxFileSize) return null;
            file.name = Dirs.SanitizeFileName(file.name ?? string.Empty);
            if (string.IsNullOrWhiteSpace(file.name)) file.name = "file";
            return file;
        }
        return null;
    }

    private Room RoomAdd (string name, List<Guid> userGuids) {
        Room room = new Room(name);
        room.MemberGuids = userGuids;
        lock (gate) {
            Rooms.Add(room);
        }
        return room;
    }

    /// <summary> Direct room between the two users, if one already exists. </summary>
    private Room RoomFind_Direct (Guid guid1, Guid guid2) {
        lock (gate) {
            return Rooms.FirstOrDefault(x => x.guid != Room.message_roomDefaultGuid
                && x.MemberGuids.Count == 2
                && x.MemberGuids.Contains(guid1) && x.MemberGuids.Contains(guid2));
        }
    }

    private int Queue () {
        int q = -1;

        /// The peer that hosts this server must not count itself in its own queue.
        /// The server-side socket is a different object than the client's, so match endpoints.
        foreach (var clientsLoggedInKV in ClientsSnapshot()) {
            if (IsLocalClientConnection(clientsLoggedInKV.Key)) continue;
            if (clientsLoggedInKV.Value.hostable) q++;
        }
        q = q < NetConfig.rehostQueueMax ? q : -1;
        return q;
    }

    /// <summary> True for the connection of this process's own NetClient (the hosting peer). </summary>
    private static bool IsLocalClientConnection (TcpClient serverSide) {
        TcpClient local = NetClient.instance?.tcpClient;
        if (local?.Client is null || serverSide?.Client is null) return false;
        try {
            if (local.Client.LocalEndPoint is not IPEndPoint localEndPoint) return false;
            if (serverSide.Client.RemoteEndPoint is not IPEndPoint remoteEndPoint) return false;
            if (localEndPoint.Port != remoteEndPoint.Port) return false;

            /// The local socket often reports an IPv4-mapped IPv6 address while the
            /// accepted socket reports plain IPv4, so compare normalized addresses.
            IPAddress localAddress = localEndPoint.Address;
            if (localAddress.IsIPv4MappedToIPv6) localAddress = localAddress.MapToIPv4();
            IPAddress remoteAddress = remoteEndPoint.Address;
            if (remoteAddress.IsIPv4MappedToIPv6) remoteAddress = remoteAddress.MapToIPv4();
            return localAddress.Equals(remoteAddress);
        } catch {
            return false;
        }
    }

    public async Task SendMessage_All (PacketTypes type, byte[] payload) {
        if (NetConfig.console) Log($"Send_All: {type}:{payload.Length}");

        foreach (var clientConnectKV in ClientsSnapshot()) {
            TcpClient client = clientConnectKV.Key;
            if (client.Connected)
                await SendMessage(client, type, payload, debug: false);
        }
    }

    public async Task SendMessage_All (PacketTypes type, string payloadS) {
        if (NetConfig.consoleFull) Log($"Send_All: {type}:{payloadS}");
        else Log($"Send_All: {type}");

        byte[] payload = NetConfig.ToPayload(payloadS);
        foreach (var clientConnectKV in ClientsSnapshot()) {
            TcpClient client = clientConnectKV.Key;
            if (client.Connected)
                await SendMessage(client, type, payload, debug: false);
        }
    }

    public async Task SendMessage_List (List<TcpClient> tcpClients, PacketTypes type, byte[] payload) {
        if (NetConfig.console) Log($"Send_List: {type}:{payload.Length}");

        for (int c = 0; c < tcpClients.Count; c++) {
            if (tcpClients[c].Connected)
                await SendMessage(tcpClients[c], type, payload, debug: false);
        }
    }

    public async Task SendMessage_List (List<TcpClient> tcpClients, PacketTypes type, string payloadS) {
        if (NetConfig.consoleFull) Log($"Send_List: {type}:{payloadS}");
        else Log($"Send_List: {type}");

        byte[] payload = NetConfig.ToPayload(payloadS);
        for (int c = 0; c < tcpClients.Count; c++) {
            if (tcpClients[c].Connected)
                await SendMessage(tcpClients[c], type, payload, debug: false);
        }
    }

    public async Task SendMessage_Except (TcpClient tcpClientException, PacketTypes type, byte[] payload) {
        if (NetConfig.console) Log($"Send_Except: {type}:{payload.Length}");

        foreach (var clientConnectKV in ClientsSnapshot()) {
            TcpClient client = clientConnectKV.Key;
            if (client == tcpClientException) continue;
            if (client.Connected)
                await SendMessage(client, type, payload, debug: false);
        }
    }

    public async Task SendMessage_Except (TcpClient tcpClientException, PacketTypes type, string payloadS) {
        if (NetConfig.consoleFull) Log($"Send_Except: {type}:{payloadS}");
        else Log($"Send_Except: {type}");

        byte[] payload = NetConfig.ToPayload(payloadS);
        foreach (var clientConnectKV in ClientsSnapshot()) {
            TcpClient client = clientConnectKV.Key;
            if (client == tcpClientException) continue;
            if (client.Connected)
                await SendMessage(client, type, payload, debug: false);
        }
    }

    public async Task<LoginCodes> CanConnectClient (TcpClient tcpClient, Packet_Login_Request message_Login_Request, ClientInfo clientInfo) {
        if (message_Login_Request is null || string.IsNullOrEmpty(message_Login_Request.login))
            return LoginCodes.NotRegistered;
        if (!NetConfig.isValidVersion(message_Login_Request.netVersion, NetConfig.versionMin, NetConfig.versionMax))
            return LoginCodes.Version_Incompatible;

        if (!NetConfig.isValidPassword(message_Login_Request.password))
            return LoginCodes.InvalidPassword;

        if (clientInfo is null) return LoginCodes.NotRegistered;

        KeyValuePair<TcpClient, ClientInfo> existingClient = login_clientInfoKV(message_Login_Request.login);
        if (existingClient.Key is not null && existingClient.Key != tcpClient) {
            if (IsConnectionAlive(existingClient.Key)) {
                Console_WriteUsers();
                return LoginCodes.AlreadyConnected;
            }

            /// The old connection is dead but its receive loop hasn't noticed yet;
            /// take the login over instead of refusing it forever.
            await Client_Disconnected(existingClient.Key);
            try {
                existingClient.Key.Close();
                existingClient.Key.Dispose();
            } catch { }
        }

        if (!PasswordHasher.Verify(message_Login_Request.password, clientInfo))
            return LoginCodes.WrongPassword;

        /// Transparently upgrade old 100k-iteration hashes on successful login.
        if (clientInfo.hashIterations < PasswordHasher.HashIterations) {
            PasswordHasher.Create(message_Login_Request.password, out clientInfo.hash, out clientInfo.salt);
            clientInfo.hashIterations = PasswordHasher.HashIterations;
            SaveClientLogins();
        }

        return LoginCodes.Accepted;
    }

    public async Task ConnectClient (TcpClient tcpClient, ClientInfo clientInfo) {
        LoginAttemptSucceeded(tcpClient);
        lock (gate) {
            hostablePending.Remove(tcpClient);
            ClientsLogged[tcpClient] = clientInfo;
            RoomGeneral ??= new Room(Room.nameDefault) { guid = Room.message_roomDefaultGuid };
            if (!RoomGeneral.MemberGuids.Contains(clientInfo.guid)) {
                RoomGeneral.MemberGuids.Add(clientInfo.guid);
            }
        }
        await SendMessage(tcpClient, PacketTypes.Login_Accept, [], false);
    }

    public List<TcpClient> clientsInRoom (Room room) {
        List<Guid> guids = RoomMemberSnapshot(room);
        List<TcpClient> tcpClients = new List<TcpClient>();
        List<KeyValuePair<TcpClient, ClientInfo>> clients = ClientsSnapshot();
        for (int g = 0; g < guids.Count; g++) {
            TcpClient tcpClient = clients.FirstOrDefault(x => x.Value.guid == guids[g]).Key;
            if (tcpClient is null || tcpClients.Contains(tcpClient)) continue;
            tcpClients.Add(tcpClient);
        }
        return tcpClients;
    }

    public List<Room> clientRooms (TcpClient tcpClient) {
        ClientInfo clientInfo;
        lock (gate) {
            if (!ClientsLogged.TryGetValue(tcpClient, out clientInfo)) return null;
        }

        List<Room> rooms = new List<Room>();
        foreach (Room room in RoomsSnapshot()) {
            if (RoomMemberSnapshot(room).Contains(clientInfo.guid)) rooms.Add(room);
        }
        return rooms;
    }

    public List<TcpClient> clientsToSend (List<Guid> guids) {
        List<TcpClient> tcpClients = new List<TcpClient>();
        List<KeyValuePair<TcpClient, ClientInfo>> clients = ClientsSnapshot();
        for (int g = 0; g < guids.Count; g++) {
            TcpClient tcpClient = clients.FirstOrDefault(x => x.Value.guid == guids[g]).Key;
            if (tcpClient is null) continue;

            tcpClients.Add(tcpClient);
        }
        return tcpClients;
    }

    public List<TcpClient> clientsToSend_Except (List<Guid> guids, Guid guid) {
        List<TcpClient> tcpClients = new List<TcpClient>();
        List<KeyValuePair<TcpClient, ClientInfo>> clients = ClientsSnapshot();
        for (int g = 0; g < guids.Count; g++) {
            if (guids[g] == guid) continue;

            TcpClient tcpClient = clients.FirstOrDefault(x => x.Value.guid == guids[g]).Key;
            if (tcpClient != null) tcpClients.Add(tcpClient);
        }
        return tcpClients;
    }

    private KeyValuePair<TcpClient, ClientInfo> login_clientInfoKV (string login) {
        lock (gate) {
            return ClientsLogged.FirstOrDefault(x => x.Value.login == login);
        }
    }

    private KeyValuePair<TcpClient, ClientInfo> guid_clientInfoKV (Guid guid) {
        lock (gate) {
            return ClientsLogged.FirstOrDefault(x => x.Value.guid == guid);
        }
    }

    private ClientInfo login_info (string login) {
        lock (gate) {
            return ClientLogins.FirstOrDefault(x => x.login == login);
        }
    }

    private ClientInfo guid_info (Guid guid) {
        lock (gate) {
            return ClientLogins.FirstOrDefault(x => x.guid == guid);
        }
    }

    private ClientInfo AddLogin (string login, string password) {
        PasswordHasher.Create(password, out byte[] hash, out byte[] salt);
        ClientInfo clientInfo = new ClientInfo(login, hash, salt);
        lock (gate) {
            ClientInfo clientExisting = ClientLogins.FirstOrDefault(x => x.login == login);
            if (clientExisting is not null) return clientExisting;
            ClientLogins.Add(clientInfo);
        }
        return clientInfo;
    }

    private void AbortUpload (UploadState state, bool broadcastDelete = true, string reason = null) {
        lock (state.Sync) {
            if (state.Completed || state.Aborted) return;
            state.Aborted = true;
            try { state.Stream?.Dispose(); } catch { }
            state.Stream = null;
            try { if (File.Exists(state.TempPath)) File.Delete(state.TempPath); } catch { }
        }

        bool wasActive = false;
        bool removedMessage = false;
        Room room = null;
        lock (gate) {
            if (activeUploads.TryGetValue(state.FileGuid, out UploadState current) &&
                ReferenceEquals(current, state)) {
                activeUploads.Remove(state.FileGuid);
                wasActive = true;
            }
            room = Rooms.FirstOrDefault(x => x.guid == state.RoomGuid);
            if (room != null) {
                int index = -1;
                for (int i = 0; i < room.Messages.Count; i++) {
                    if (room.Messages[i] is Packet_File_Server file && file.guid == state.FileGuid) {
                        index = i;
                        break;
                    }
                }
                if (index >= 0) {
                    room.Messages.RemoveAt(index);
                    removedMessage = true;
                }
            }
        }

        state.CompletedSignal.TrySetResult(false);
        if (wasActive || removedMessage)
            LogWarning($"File upload aborted: {state.Name} ({reason ?? "cancelled"})");
        if (broadcastDelete && removedMessage && room != null) {
            Room target = room;
            Guid messageGuid = state.FileGuid;
            _ = Task.Run(() => SendUploadDeleted(target, messageGuid));
        }
    }

    private async Task SendUploadDeleted (Room room, Guid messageGuid) {
        try {
            await SendMessage_List(clientsInRoom(room), PacketTypes.Chat_Delete,
                new Packet_Chat_Delete(room.guid, messageGuid).ToJson()).ConfigureAwait(false);
        } catch (Exception ex) {
            LogWarning($"Upload abort broadcast failed: {ex.GetType().Name}");
        }
    }

    private async Task CompleteUpload (UploadState state) {
        try {
            lock (state.Sync) {
                if (state.Aborted || state.Completed) return;
                state.Stream?.Flush();
                state.Stream?.Dispose();
                state.Stream = null;
            }
        } catch (Exception ex) {
            AbortUpload(state, true, ex.Message);
            return;
        }

        string hash;
        try {
            hash = await Task.Run(() => Dirs.FileHashSha256(state.TempPath)).ConfigureAwait(false);
        } catch (Exception ex) {
            AbortUpload(state, true, ex.Message);
            return;
        }

        /// Reuse an existing physical file when another attachment in the room
        /// has the same content, so pasting the same file doesn't duplicate it.
        Room room = RoomFind(state.RoomGuid);
        Packet_File_Server duplicate = null;
        bool legacyHashesChanged = false;
        if (room is not null) {
            List<Packet_File_Server> candidates;
            lock (gate) {
                candidates = room.Messages.OfType<Packet_File_Server>()
                    .Where(x => x.guid != state.FileGuid && x.size == state.Size).ToList();
            }
            for (int i = 0; i < candidates.Count; i++) {
                Packet_File_Server candidate = candidates[i];
                string candidateHash = candidate.hash;
                if (string.IsNullOrEmpty(candidateHash)) {
                    string candidatePath = Dirs.chatFileResolvePath(room.guid.ToString(),
                        candidate.guid, candidate.storageGuid, candidate.name);
                    try {
                        if (!File.Exists(candidatePath) ||
                            new FileInfo(candidatePath).Length != candidate.size) continue;
                        candidateHash = Dirs.FileHashSha256(candidatePath);
                    } catch { continue; }
                    candidate.hash = candidateHash;
                    legacyHashesChanged = true;
                }
                if (candidateHash == hash) {
                    duplicate = candidate;
                    break;
                }
            }
            if (legacyHashesChanged) room.SaveMessages();
        }
        Guid storage = duplicate is null
            ? Guid.Empty
            : (duplicate.storageGuid == Guid.Empty ? duplicate.guid : duplicate.storageGuid);

        bool ok = false;
        string failure = null;
        lock (state.Sync) {
            if (state.Aborted || state.Completed) return;
            try {
                if (duplicate is null) {
                    string folder = Path.GetDirectoryName(state.FinalPath);
                    if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                    File.Move(state.TempPath, state.FinalPath, overwrite: true);
                } else {
                    if (File.Exists(state.TempPath)) File.Delete(state.TempPath);
                }
                if (state.Message is not null) {
                    state.Message.hash = hash;
                    state.Message.storageGuid = storage;
                }
                state.Completed = true;
                ok = true;
            } catch (Exception ex) {
                failure = ex.Message;
            }
        }
        if (!ok) {
            AbortUpload(state, true, failure ?? "finalize failed");
            return;
        }

        lock (gate) {
            if (activeUploads.TryGetValue(state.FileGuid, out UploadState current) &&
                ReferenceEquals(current, state))
                activeUploads.Remove(state.FileGuid);
        }
        state.CompletedSignal.TrySetResult(true);
        if (duplicate is null)
            LogInfo($"File upload complete: {state.Name} ({state.Size} bytes)");
        else
            LogInfo($"File upload complete (shared): {state.Name} ({state.Size} bytes)");

        /// Re-announce the file now that it is on disk; clients that were
        /// waiting for the upload (including the host's own UI client, which
        /// shares this data folder) refresh the row to the real preview.
        if (room is null) return;
        Packet_File_Server fileMessage;
        lock (gate) {
            fileMessage = room.Messages.OfType<Packet_File_Server>()
                .FirstOrDefault(x => x.guid == state.FileGuid);
        }
        if (fileMessage is null) return;
        try {
            await SendMessage_List(clientsInRoom(room), PacketTypes.File_Notify,
                fileMessage.ToJson().ToPayload()).ConfigureAwait(false);
        } catch (Exception ex) {
            LogWarning($"File upload complete notify failed: {ex.GetType().Name}");
        }
    }

    private async Task ServeFileAsync (TcpClient tcpClient, Guid roomGuid, Guid fileGuid, string name, long expectedSize) {
        try {
            UploadState uploading;
            lock (gate) activeUploads.TryGetValue(fileGuid, out uploading);
            if (uploading is not null && uploading.RoomGuid == roomGuid) {
                bool uploadOk = await uploading.CompletedSignal.Task.ConfigureAwait(false);
                if (!uploadOk) {
                    await SendDownloadEnd(tcpClient, fileGuid, 0).ConfigureAwait(false);
                    return;
                }
            }

            Packet_File_Server fileMessage = null;
            Room room = RoomFind(roomGuid);
            if (room is not null) {
                lock (gate) {
                    fileMessage = room.Messages.OfType<Packet_File_Server>()
                        .FirstOrDefault(x => x.guid == fileGuid);
                }
            }
            if (fileMessage is null) {
                LogWarning($"File_Request: message gone: {name}");
                await SendDownloadEnd(tcpClient, fileGuid, 0).ConfigureAwait(false);
                return;
            }

            string path = Dirs.chatFileResolvePath(roomGuid.ToString(), fileMessage.guid,
                fileMessage.storageGuid, fileMessage.name);
            if (!File.Exists(path)) {
                LogWarning($"File_Request: missing on host: {name}");
                await SendDownloadEnd(tcpClient, fileGuid, 0).ConfigureAwait(false);
                return;
            }

            FileInfo info = new FileInfo(path);
            if (info.Length < 0 || info.Length > NetConfig.maxFileSize) {
                await SendDownloadEnd(tcpClient, fileGuid, 0).ConfigureAwait(false);
                return;
            }
            if (expectedSize >= 0 && info.Length != expectedSize) {
                LogWarning($"File_Request: size mismatch for {name}: {info.Length} != {expectedSize}");
                await SendDownloadEnd(tcpClient, fileGuid, 0).ConfigureAwait(false);
                return;
            }

            int chunkSize = (int)Math.Min(NetConfig.fileChunkSize, int.MaxValue - 16);
            byte[] buffer = new byte[16 + chunkSize];
            byte[] guidBytes = fileGuid.ToByteArray();
            Buffer.BlockCopy(guidBytes, 0, buffer, 0, 16);

            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete, 64 * 1024,
                FileOptions.Asynchronous | FileOptions.SequentialScan)) {
                long total = fs.Length;
                long sent = 0;
                while (sent < total) {
                    int want = (int)Math.Min(chunkSize, total - sent);
                    int read = 0;
                    while (read < want) {
                        int n = await fs.ReadAsync(buffer.AsMemory(16 + read, want - read)).ConfigureAwait(false);
                        if (n <= 0) break;
                        read += n;
                    }
                    if (read <= 0) {
                        await SendDownloadEnd(tcpClient, fileGuid, 0).ConfigureAwait(false);
                        return;
                    }
                    bool ok = await SendMessage(tcpClient, PacketTypes.File_Download_Chunk,
                        buffer, 0, 16 + read, false).ConfigureAwait(false);
                    if (!ok) {
                        LogWarning($"File_Request: client disconnected during {name}");
                        return;
                    }
                    sent += read;
                }
            }

            await SendDownloadEnd(tcpClient, fileGuid, 1).ConfigureAwait(false);
        } catch (Exception ex) {
            LogWarning($"File_Request failed for {name}: {ex.GetType().Name}");
            try { await SendDownloadEnd(tcpClient, fileGuid, 0).ConfigureAwait(false); } catch { }
        }
    }

    private Task<bool> SendDownloadEnd (TcpClient tcpClient, Guid fileGuid, byte status) {
        byte[] endPayload = new byte[17];
        Buffer.BlockCopy(fileGuid.ToByteArray(), 0, endPayload, 0, 16);
        endPayload[16] = status;
        return SendMessage(tcpClient, PacketTypes.File_Download_End,
            endPayload, 0, endPayload.Length, false);
    }

    private async Task Client_Disconnected (TcpClient tcpClient) {
        RemoveRates(tcpClient);

        ClientInfo clientInfo;
        List<Room> roomsWithClient;
        List<UploadState> uploadsToAbort = new List<UploadState>();
        lock (gate) {
            hostablePending.Remove(tcpClient);
            foreach (UploadState upload in activeUploads.Values) {
                if (ReferenceEquals(upload.Client, tcpClient)) uploadsToAbort.Add(upload);
            }
            if (!ClientsLogged.TryGetValue(tcpClient, out clientInfo)) {
                LogInfo("Client disconnected before login");
                clientInfo = null;
                roomsWithClient = null;
            } else {
                ClientsLogged.Remove(tcpClient);
                roomsWithClient = Rooms.Where(x => x.MemberGuids.Contains(clientInfo.guid)).ToList();
            }
        }
        for (int i = 0; i < uploadsToAbort.Count; i++)
            AbortUpload(uploadsToAbort[i], true, "client disconnected");
        if (clientInfo is null) return;

        /// Notify rooms with client
        string guidS = clientInfo.guid.ToString();
        for (int r = 0; r < roomsWithClient.Count; r++) {
            Packet_ServerMessage_Runtime packet_ServerMessage =
                new Packet_ServerMessage_Runtime(guidS, roomsWithClient[r].guid);
            string json = packet_ServerMessage.ToJson();
            await SendMessage_Room(roomsWithClient[r], PacketTypes.Sync_Server_User_Disconnected, json.ToPayload(), false);
        }
    }

    private async Task SendMessage_Room (Room room, PacketTypes type, byte[] payload, bool debug) {
        List<Guid> guids = RoomMemberSnapshot(room);
        List<KeyValuePair<TcpClient, ClientInfo>> clients = ClientsSnapshot();
        for (int g = 0; g < guids.Count; g++) {
            TcpClient tcpClient = clients.FirstOrDefault(x => x.Value.guid == guids[g]).Key;
            if (tcpClient is null) continue;

            await SendMessage(tcpClient, type, payload, debug);
        }
    }

    private async Task SendFile_Room (Room room, byte[] packet, bool debug) {
        List<Guid> guids = RoomMemberSnapshot(room);
        List<KeyValuePair<TcpClient, ClientInfo>> clients = ClientsSnapshot();
        for (int g = 0; g < guids.Count; g++) {
            TcpClient tcpClient = clients.FirstOrDefault(x => x.Value.guid == guids[g]).Key;
            if (tcpClient is null) continue;

            await SendFile(tcpClient, packet, true);
        }
    }


    public override void Console_WriteUsers () {
        List<ClientInfo> clientLogins = ClientLoginsSnapshot();
        LogInfo($"Logins {clientLogins.Count}:");
        for (int r = 0; r < clientLogins.Count; r++) {
            LogInfo($"[{r}] ({clientLogins[r].guid}) {clientLogins[r].login}-{clientLogins[r].name}");
        }

        List<KeyValuePair<TcpClient, ClientInfo>> clientsLogged = ClientsSnapshot();
        LogInfo($"Users {clientsLogged.Count}:");
        for (int u = 0; u < clientsLogged.Count; u++) {
            LogInfo($"[{u}] {clientsLogged[u].Value} ({clientsLogged[u].Key})");
        }
    }

    public override void Console_WriteRooms () {
        List<Room> rooms = RoomsSnapshot();
        LogInfo($"Rooms {rooms.Count}:");
        for (int r = 0; r < rooms.Count; r++) {
            LogInfo($"[{r}] ({rooms[r].guid}) {rooms[r].name}: {rooms[r].Messages.Count}");
        }
    }

}