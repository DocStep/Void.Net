using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.IO;

namespace VoidNet.Server;


public sealed class NetServer : NetMember {
    internal NetServer () : base(Name) {
        colorLog = ConsoleColor.DarkGray;
        colorLogInfo = ConsoleColor.White;
        colorLogWarning = ConsoleColor.Yellow;
        colorLogError = ConsoleColor.Red;
    }

    public const string Name = "Server";
    public const string nameBroadcasterConsole = "ServerBroadcaster";

    public Action de_OnExit;

    /// <summary> Guards ClientLogins, ClientsLogged and Rooms; each connection is handled on its own task. </summary>
    private readonly object gate = new object();

    private List<ClientInfo> ClientLogins = new List<ClientInfo>();
    public Dictionary<TcpClient, ClientInfo> ClientsLogged = new Dictionary<TcpClient, ClientInfo>();

    /// <summary> The hostable flag from Login_Request; the registration flow must not lose it. </summary>
    private readonly Dictionary<TcpClient, bool> hostablePending = new Dictionary<TcpClient, bool>();

    public ClientInfo Tcp_Info (TcpClient tcpClient) {
        lock (gate) {
            ClientsLogged.TryGetValue(tcpClient, out ClientInfo clientInfo);
            return clientInfo;
        }
    }

    public void InfoLoggedAdd (TcpClient tcpClient, ClientInfo clientInfo) {
        lock (gate) {
            ClientsLogged[tcpClient] = clientInfo;
        }
    }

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

    /// <summary> A half-open socket still reports Connected == true; Poll reveals the dead peer. </summary>
    public static bool IsConnectionAlive (TcpClient tcpClient) {
        try {
            return !(tcpClient.Client.Poll(0, SelectMode.SelectRead) && tcpClient.Client.Available == 0);
        } catch {
            return false;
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

    public static async Task Start () {
        /// The same process can trigger a rehost while its server is still listening;
        /// a second listener would fail to bind and leave a dead server behind.
        if (current is not null && current.running) return;

        NetServer server = new NetServer();
        current = server;
        _ = server.StartServer();
        _ = server.StartBroadcaster(NetConfig.portBroadcaster);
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
            _ = HandleClient(tcpClient, debug: false);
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
                string response = $"{DISCOVER_MESSAGE_RESPONSE}|{Environment.MachineName}";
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
                    //string payloadString = NetConfig.ToPayloadString(payload);
                    Packet_Login_Request message_Login_Request = Json.ToObj<Packet_Login_Request>(payload);
                    if (message_Login_Request is null) return;

                    lock (gate) hostablePending[tcpClient] = message_Login_Request.hostable;

                    ClientInfo clientInfo = login_info(message_Login_Request.login);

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
                                new Packet_ServerMessage_Status(NetConfig.message_notRegistered(message_Login_Request.login));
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
                    await SendMessage(tcpClient, PacketTypes.Login_Refuse, packet_ServerMessage_Status.ToJson());
                }
                return;
            case PacketTypes.Sync_Data: {
                    //string payloadString = payload.ToPayloadString();
                    Packet_Sync_Data_Client packet_Sync_Data = Json.ToObj<Packet_Sync_Data_Client>(payload);
                    if (packet_Sync_Data?.Logins is null) return;
                    packet_Sync_Data.Rooms ??= new List<Room>();

                    ClientInfo clientInfo = Tcp_Info(tcpClient);

                    // Logins
                    bool changed = MergeLogins(packet_Sync_Data.Logins);
                    string loginsJson = Json.ToJson(ClientLoginsSnapshot());
                    if (changed) {
                        await SendMessage_All(PacketTypes.Sync_Server_Logins, loginsJson.ToPayload());
                    } else {
                        await SendMessage(tcpClient, PacketTypes.Sync_Server_Logins, loginsJson.ToPayload(), false);
                    }

                    // Users
                    List<ClientInfo> clientsLogged = ClientsSnapshot().Select(x => x.Value).ToList();
                    await SendMessage(tcpClient, PacketTypes.Sync_Server_User_Connected_All, clientsLogged.ToJson().ToPayload(), false);

                    if (clientInfo != null) {
                        await SendMessage_Except(tcpClient, PacketTypes.Sync_Server_User_Connected, clientInfo.ToJson().ToPayload());
                    }

                    // Rooms
                    HashSet<Room> roomsChanged = MergeRooms(packet_Sync_Data.Rooms);

                    /// Clients replace their whole room set on Sync_Server_Rooms,
                    /// so send every room the client is a member of, not only the changed ones.
                    List<Guid> targets = new List<Guid>();
                    foreach (Room roomChanged in roomsChanged) {
                        foreach (Guid memberGuid in RoomMemberSnapshot(roomChanged)) {
                            if (!targets.Contains(memberGuid)) targets.Add(memberGuid);
                        }
                    }

                    for (int t = 0; t < targets.Count; t++) {
                        if (clientInfo != null && targets[t] == clientInfo.guid) continue;

                        TcpClient tcpClientToUpdate = guid_clientInfoKV(targets[t]).Key;
                        if (tcpClientToUpdate is null || tcpClientToUpdate == tcpClient) continue;

                        await SendMessage(tcpClientToUpdate, PacketTypes.Sync_Server_Rooms, RoomsForMemberJson(targets[t]).ToPayload(), false);
                    }

                    if (clientInfo != null) {
                        await SendMessage(tcpClient, PacketTypes.Sync_Server_Rooms, RoomsForMemberJson(clientInfo.guid).ToPayload(), false);

                        int queue = Queue();
                        Logger.Log($"Queue:{queue}");
                        Packet_Sync_Finished packet_Login_ServerFinished = new Packet_Sync_Finished(queue);
                        await SendMessage(tcpClient, PacketTypes.Sync_Server_Finished, packet_Login_ServerFinished.ToJson());

                        /// Announce the login once per shared room
                        string newPayloadString = NetConfig.message_clientConnected(clientInfo.name);
                        foreach (Room room in RoomsSnapshot()) {
                            if (!room.MemberGuids.Contains(clientInfo.guid)) continue;

                            foreach (var clientKV in ClientsSnapshot()) {
                                if (!room.MemberGuids.Contains(clientKV.Value.guid)) continue;

                                Packet_ServerMessage_Runtime packet_ServerMessage =
                                    new Packet_ServerMessage_Runtime(newPayloadString, room.guid);
                                await SendMessage(clientKV.Key, PacketTypes.Server_Message, packet_ServerMessage.ToJson());
                            }
                        }
                    }
                }
                return;

            case PacketTypes.ChangePassword_Client_Reqiest: {
                    //string payloadString = payload.ToPayloadString();
                    Packet_PasswordChange_Request packet_PasswordChange_Request = Json.ToObj<Packet_PasswordChange_Request>(payload);
                    if (packet_PasswordChange_Request is null) return;
                    ClientInfo clientInfo = login_info(packet_PasswordChange_Request.login);

                    if (clientInfo != null) {
                        Log(NetConfig.message_resgistered(packet_PasswordChange_Request.login));
                        bool allowed = true;
                        if (packet_PasswordChange_Request.password == packet_PasswordChange_Request.newPassword) allowed = false;
                        if (!PasswordHasher.Verify(packet_PasswordChange_Request.password, clientInfo)) allowed = false;

                        if (!allowed) {
                            LogWarning(NetConfig.message_passwordChangeRefusedFull(payload.ToPayloadString()));
                            Packet_ServerMessage_Status packet_ServerMessage =
                                new Packet_ServerMessage_Status(NetConfig.message_passwordChangeRefused);
                            await SendMessage(tcpClient, PacketTypes.Server_Message_Status, packet_ServerMessage.ToJson());
                            return;
                        }

                        LogInfo(NetConfig.message_passwordChangeAccepted(clientInfo.name));
                        PasswordHasher.Create(packet_PasswordChange_Request.newPassword, out clientInfo.hash, out clientInfo.salt);
                        clientInfo.timestampLastChange = NetConfig.currectTimeLong;
                        await SendMessage_All(PacketTypes.Sync_Server_Logins, Json.ToJson(ClientLoginsSnapshot()));
                        await SendMessage(tcpClient, PacketTypes.ChangePassword_Server_Accept, [], false);
                    } else {
                        Log(NetConfig.message_notRegistered(packet_PasswordChange_Request.login));
                        if (CanAddLogin()) {
                            clientInfo = AddLogin(packet_PasswordChange_Request.login, packet_PasswordChange_Request.password);

                            /// The registrant never got a Login_Accept, so preserve the hostable hint here
                            lock (gate) {
                                if (hostablePending.TryGetValue(tcpClient, out bool hostablePendingValue))
                                    clientInfo.hostable = hostablePendingValue;
                            }

                            /// Everyone has to learn about the new login, not only the registrant
                            await SendMessage_All(PacketTypes.Sync_Server_Logins, Json.ToJson(ClientLoginsSnapshot()));
                            await ConnectClient(tcpClient, clientInfo);
                        } else {
                            Packet_ServerMessage_Status packet_ServerMessage =
                                new Packet_ServerMessage_Status(NetConfig.message_invalidPassword);
                            await SendMessage(tcpClient, PacketTypes.Login_Refuse, packet_ServerMessage.ToJson());
                        }
                        return;

                        bool CanAddLogin () {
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

            case PacketTypes.Chat_Client: {
                    ClientInfo clientInfo = Tcp_Info(tcpClient);
                    if (clientInfo == null) return;

                    //string payloadString = payload.ToPayloadString();
                    Packet_Chat_Client packet_Message_Client = Json.ToObj<Packet_Chat_Client>(payload);
                    if (packet_Message_Client?.cipher is null) return;

                    Room room = RoomFind(packet_Message_Client.chatGuid);
                    if (room == null) {
                        LogWarning(NetConfig.message_noTargetRoom(packet_Message_Client.chatGuid));
                        return;
                    }
                    if (!RoomMemberSnapshot(room).Contains(clientInfo.guid)) {
                        LogWarning($"No access to room {room.guid} for {clientInfo.name}");
                        return;
                    }

                    Packet_Chat_Server packet_Message_Server = new Packet_Chat_Server(packet_Message_Client, clientInfo.guid);
                    packet_Message_Server.roomGuid = room.guid;
                    lock (gate) {
                        room.Messages.Add(packet_Message_Server);
                    }
                    List<TcpClient> list = clientsInRoom(room);
                    await SendMessage_List(list, PacketTypes.Chat_Server, packet_Message_Server.ToJson());
                }
                return;

            case PacketTypes.Chat_File: {
                    ClientInfo clientInfo = Tcp_Info(tcpClient);
                    if (clientInfo == null) return; /// Invalid User

                    if (!Packet.TryParseFilePayload(payload, out byte[] payloadMeta, out byte[] payloadFile)) {
                        LogWarning("Invalid file payload");
                        return;
                    }
                    Packet_File packet_File = payloadMeta.ToObj<Packet_File>();
                    if (packet_File is null) return;

                    /// Never let a peer choose a path outside the room folder
                    packet_File.name = Path.GetFileName(packet_File.name);
                    if (string.IsNullOrEmpty(packet_File.name)) return;

                    Room room = RoomFind(packet_File.roomGuid);
                    if (room is null) return; /// Invalid Room
                    if (!RoomMemberSnapshot(room).Contains(clientInfo.guid)) {
                        LogWarning($"No access to room {room.guid} for {clientInfo.name}");
                        return;
                    }

                    packet_File.userGuid = clientInfo.guid;
                    byte[] payloadMetaNew = packet_File.ToJson().ToPayload();
                    byte[] payloadNew = Packet.BuildFilePayload(payloadMetaNew, payloadFile);

                    await SendMessage_Room(room, PacketTypes.Chat_File, payloadNew, false);
                }
                return;

            case PacketTypes.LogOut_Client: {
                    await Client_Disconnected(tcpClient);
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

    private List<Guid> RoomMemberSnapshot (Room room) {
        lock (gate) return room.MemberGuids.ToList();
    }

    private string RoomsForMemberJson (Guid guid) {
        lock (gate) {
            List<Room> rooms = Rooms.Where(x => x.MemberGuids.Contains(guid)).ToList();
            return Json.ToJson(rooms);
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

    /// <summary> Merges client logins into the registry; returns true when anything changed. </summary>
    private bool MergeLogins (List<ClientInfo> clientInfos) {
        bool changed = false;
        lock (gate) {
            for (int m = 0; m < clientInfos.Count; m++) {
                ClientInfo clientIncoming = clientInfos[m];
                if (clientIncoming is null || string.IsNullOrEmpty(clientIncoming.login)) continue;

                ClientInfo clientExisting = ClientLogins.FirstOrDefault(x => x.guid == clientIncoming.guid);
                /// A re-registration creates the same login under a new guid; keep one identity
                clientExisting ??= ClientLogins.FirstOrDefault(x => x.login == clientIncoming.login);

                if (clientExisting is null) {
                    ClientLogins.Add(clientIncoming);
                    changed = true;
                    continue;
                }

                if (clientExisting.timestampLastChange < clientIncoming.timestampLastChange) {
                    /// Keep the established guid so room memberships keep pointing at the same user
                    clientIncoming.guid = clientExisting.guid;
                    int chI = ClientLogins.IndexOf(clientExisting);
                    ClientLogins[chI] = clientIncoming;
                    changed = true;
                }
            }
        }
        return changed;
    }

    /// <summary> Merges client rooms (members and messages) into the server state. </summary>
    private HashSet<Room> MergeRooms (List<Room> roomsIncoming) {
        HashSet<Room> roomsChanged = new HashSet<Room>();
        lock (gate) {
            for (int r = 0; r < roomsIncoming.Count; r++) {
                Room room_packet = roomsIncoming[r];
                if (room_packet is null) continue;
                room_packet.MemberGuids ??= new List<Guid>();
                room_packet.Messages ??= new ObservableCollection<Chat_Message>();

                Room room_Found = Rooms.FirstOrDefault(x => x.guid == room_packet.guid);
                if (room_Found is null) {
                    Rooms.Add(room_packet);
                    roomsChanged.Add(room_packet);
                    continue;
                }

                for (int g = 0; g < room_packet.MemberGuids.Count; g++) {
                    if (!room_Found.MemberGuids.Contains(room_packet.MemberGuids[g])) {
                        room_Found.MemberGuids.Add(room_packet.MemberGuids[g]);
                        roomsChanged.Add(room_Found);
                    }
                }

                for (int m = 0; m < room_packet.Messages.Count; m++) {
                    Chat_Message chat_Message = room_packet.Messages[m];
                    if (chat_Message is null) continue;

                    Chat_Message message_Found =
                        room_Found.Messages.FirstOrDefault(x => x.guid == chat_Message.guid);
                    if (message_Found is not null) {
                        if (message_Found.timestamp < chat_Message.timestamp) {
                            int messageI = room_Found.Messages.IndexOf(message_Found);
                            room_Found.Messages[messageI] = chat_Message;
                            roomsChanged.Add(room_Found);
                        }
                    } else {
                        room_Found.Messages.Add(chat_Message);
                        roomsChanged.Add(room_Found);
                    }
                }
            }
        }
        return roomsChanged;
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

        return LoginCodes.Accepted;
    }

    public async Task ConnectClient (TcpClient tcpClient, ClientInfo clientInfo) {
        lock (gate) {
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
            if (room.MemberGuids.Contains(clientInfo.guid)) rooms.Add(room);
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

    private async Task Client_Disconnected (TcpClient tcpClient) {
        ClientInfo clientInfo;
        List<Room> roomsWithClient;
        lock (gate) {
            hostablePending.Remove(tcpClient);
            if (!ClientsLogged.TryGetValue(tcpClient, out clientInfo)) {
                LogInfo("Client disconnected before login");
                return;
            }

            ClientsLogged.Remove(tcpClient);
            roomsWithClient = Rooms.Where(x => x.MemberGuids.Contains(clientInfo.guid)).ToList();
        }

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