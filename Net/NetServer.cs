using System;
using System.Collections.Generic;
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

    //private static readonly Guid Guid = default;
    
    public const string Name = "Server";
    public const string nameBroadcasterConsole = "ServerBroadcaster";

    public Action de_OnExit;

    private List<ClientInfo> ClientLogins = new List<ClientInfo>();
    public Dictionary<TcpClient, ClientInfo> ClientsLoggedIn = new Dictionary<TcpClient, ClientInfo>();
    public ClientInfo Tcp_Info (TcpClient tcpClient) {
        ClientsLoggedIn.TryGetValue(tcpClient, out ClientInfo clientInfo);
        if (clientInfo is null) LogError($"No tcpClient found");
        return clientInfo;
    }
    public void InfoLoggedAdd (TcpClient tcpClient, ClientInfo clientInfo) {
        bool res = ClientsLoggedIn.TryAdd(tcpClient, clientInfo);
        if (!res) LogError($"Can't add tcpClient {clientInfo}");
    }
    public void InfoLoggedRemove (TcpClient tcpClient) {
        Console.WriteLine($"InfoLoggedRemove");
        if (ClientsLoggedIn.ContainsKey(tcpClient)) 
            ClientsLoggedIn.Remove(tcpClient);
        else LogError($"Can't remove tcpClient");
    }

    private List<Room> Rooms = new List<Room>();
    private Room RoomGeneral;
    /*private void RoomAdd (Room room) {
        Rooms.Add(room);
    }*/
    //public Guid getChatGuid () {
    //    return Rooms[0].chatGuid;
    //}



    public static async Task Start () {
        NetServer server = new NetServer();
        _ = server.StartServer();
        _ = server.StartBroadcaster(NetConfig.portBroadcaster);
        return;
    }

    private async Task StartServer () {
        LogInfo(NetConfig.message_serverStart(guid));

        List<ClientInfo> clientInfos = await LoginsAll_Load(debug: true);
        ClientLogins.AddRange(clientInfos);
        //ClientsLoggedIn.Add(null, new ClientInfo() { guid = Guid });

        RoomGeneral = new Room(Room.nameDefault);
        RoomGeneral!.chatGuid = Room.message_roomDefaultGuid;
        Rooms.Add(RoomGeneral);

        TcpListener tcpListener = new TcpListener(IPAddress.Any, NetConfig.port);
        tcpListener.Start();

        while (true) {
            TcpClient tcpClient = await tcpListener.AcceptTcpClientAsync();
            _ = HandleClient(tcpClient, debug: false);
        }
    }

    private async Task StartBroadcaster (int port) {
        LogInfo(NetConfig.message_broadcasterStart(guid));
        UdpClient udpClient = new UdpClient(port);
        udpClient.EnableBroadcast = true;

        while (true) {
            UdpReceiveResult result = await udpClient.ReceiveAsync();
            string message = NetConfig.ToPayloadString(result.Buffer);

            if (message == DISCOVER_MESSAGE) {
                string response = $"{DISCOVER_MESSAGE_RESPONSE}|{Environment.MachineName}";
                byte[] data = NetConfig.ToPayload(response);

                await udpClient.SendAsync(data, data.Length, result.RemoteEndPoint);
            }
        }
    }


    /*protected override async Task HandleClient (TcpClient tcpClient, bool debug) {
        await base.HandleClient(tcpClient, debug);
        await Client_Disconnected(tcpClient);
    }*/


    protected override async Task HandleMessage (TcpClient tcpClient, PacketTypes type, byte[] payload) {
        //LogInfo($"Received: {type}:{lib.bytes_string(payload)}");
        LogInfo($"Received: {type}");
        switch (type) {
            case PacketTypes.Login_Request: {
                    string payloadString = NetConfig.ToPayloadString(payload);
                    Packet_Login_Request message_Login_Request = Json.ToObj<Packet_Login_Request>(payloadString);
                    ClientInfo clientInfo = login_info(message_Login_Request.login);

                    Packet_ServerMessage_Status packet_ServerMessage_Status = null;
                    switch (CanConnectClient(tcpClient, message_Login_Request, clientInfo)) {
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
                                new Packet_ServerMessage_Status(NetConfig.message_alreadyConnected);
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
                    string payloadString = payload.ToPayloadString();
                    Packet_Sync_Data_Client packet_Sync_Data = Json.ToObj<Packet_Sync_Data_Client>(payloadString);
                    ClientInfo clientInfo;
                    /// Logins
                    bool changed = false;
                    List<ClientInfo> clientInfos = packet_Sync_Data.Logins;
                    for (int m = 0; m < clientInfos.Count; m++) {
                        clientInfo = ClientLogins.FirstOrDefault(x => x.guid == clientInfos[m].guid);
                        if (clientInfo != null) {
                            /// same id
                            if (clientInfo.timestampLastChange < clientInfos[m].timestampLastChange) {
                                changed = true;
                                int chI = ClientLogins.IndexOf(clientInfo);
                                ClientLogins[chI] = clientInfo;
                            }
                        } else {
                            changed = true;
                            ClientLogins.Add(clientInfos[m]);
                        }
                    }

                    if (changed) {
                        await SendMessage_All(PacketTypes.Sync_Server_Logins, ClientLogins.ToJson().ToPayload());
                    } else {
                        await SendMessage(tcpClient, PacketTypes.Sync_Server_Logins, ClientLogins.ToJson().ToPayload(), false);
                    }


                    /// Users
                    var payloadNew = ClientsLoggedIn.Values.ToList().ToJson();
                    await SendMessage(tcpClient, PacketTypes.Sync_Server_User_Connected_All, payloadNew.ToPayload(), false);

                    clientInfo = Tcp_Info(tcpClient);
                    await SendMessage_Except(tcpClient, PacketTypes.Sync_Server_User_Connected, clientInfo.ToJson().ToPayload());


                    /// Rooms
                    HashSet<Room> roomsChanged = new HashSet<Room>();
                    for (int r = 0; r < packet_Sync_Data.Rooms.Count; r++) {
                        Room room_packet = packet_Sync_Data.Rooms[r];
                        Room room_Found = Rooms.FirstOrDefault(x => x.chatGuid == room_packet.chatGuid);
                        if (room_Found != null) {
                            /// Has Room

                            for (int g = 0; g < room_packet.MemberGuids.Count; g++) {
                                int guidI = Rooms[r].MemberGuids.IndexOf(room_packet.MemberGuids[g]);
                                if (Rooms[r].MemberGuids.Contains(room_packet.MemberGuids[g])) {
                                    /// Has Member

                                } else {
                                    //Rooms[r].MemberGuids.Add(room_packet.MemberGuids[g]);
                                    roomsChanged.Add(Rooms[r]);
                                }
                            }

                            for (int m = 0; m < room_packet.Messages.Count; m++) {
                                Chat_Message chat_Message = 
                                    Rooms[r].Messages.FirstOrDefault(x => x.guid == room_packet.Messages[m].guid);
                                if (chat_Message is not null) {
                                    int messageI = Rooms[r].Messages.IndexOf(chat_Message);
                                    /// Has Message
                                    Chat_Message message = Rooms[r].Messages[messageI];
                                    if (message.timestamp < room_packet.Messages[m].timestamp) {
                                        Rooms[r].Messages[messageI] = room_packet.Messages[m];
                                        roomsChanged.Add(Rooms[r]);
                                    }
                                } else {
                                    Rooms[r].Messages.Add(room_packet.Messages[m]);
                                    roomsChanged.Add(Rooms[r]);
                                }
                            }
                        } else {
                            Rooms.Add(room_packet);
                            roomsChanged.Add(room_packet);
                        }
                    }

                    /// <> <!> <?> Rooms list to update
                    Dictionary<Guid, List<Room>> clientsRoomsToSend = new Dictionary<Guid, List<Room>>() {
                        [Tcp_Info(tcpClient).guid] = new List<Room>() { RoomGeneral },
                    };
                    for (int r = 0; r < roomsChanged.Count; r++) {
                        Room roomChanged = roomsChanged.ElementAt(r);
                        for (int u = 0; u < roomChanged.MemberGuids.Count; u++) {
                            Guid memberGuidToUpdate = roomChanged.MemberGuids[u];
                            KeyValuePair<TcpClient, ClientInfo> clientKV = guid_clientInfoKV(memberGuidToUpdate);
                            if (clientKV.Key == null) continue;

                            if (!clientsRoomsToSend.ContainsKey(memberGuidToUpdate))
                                clientsRoomsToSend.Add(memberGuidToUpdate, new List<Room>() { roomChanged });
                            else
                                clientsRoomsToSend[memberGuidToUpdate].Add(roomChanged);
                        }
                    }

                    /// Update Except Client
                    foreach (var roomKV in clientsRoomsToSend) {
                        Guid guid = roomKV.Key;
                        TcpClient tcpClientToUpdate = guid_clientInfoKV(roomKV.Key).Key;
                        if (tcpClientToUpdate == tcpClient) continue;

                        await SendMessage(tcpClientToUpdate, PacketTypes.Sync_Server_Rooms, roomKV.Value.ToJson().ToPayload(), true);
                    }

                    /// Update Client
                    List<Room> syncRooms = new List<Room>();
                    for (int r = 0; r < Rooms.Count; r++) {
                        if (Rooms[r].MemberGuids.Contains(clientInfo.guid)) syncRooms.Add(Rooms[r]);
                    }
                    await SendMessage(tcpClient, PacketTypes.Sync_Server_Rooms, syncRooms.ToJson().ToPayload(), true);

                    /// Finish
                    int queue = Queue();
                    Logger.Log($"Queue:{queue}");
                    Packet_Sync_Finished packet_Login_ServerFinished = new Packet_Sync_Finished(queue);
                    await SendMessage(tcpClient, PacketTypes.Sync_Server_Finished, packet_Login_ServerFinished.ToJson());

                    /// Notify All
                    string newPayloadString = NetConfig.message_clientConnected(Tcp_Info(tcpClient).name);
                    for (int r = 0; r < Rooms.Count; r++) {
                        for (int g = 0; g < Rooms[r].MemberGuids.Count; g++) {
                            var tcpClientKV = ClientsLoggedIn.FirstOrDefault(x => x.Value.guid == Rooms[r].MemberGuids[g]);
                            if (tcpClientKV.Key is null) continue;

                            Packet_ServerMessage_Runtime packet_ServerMessage = 
                                new Packet_ServerMessage_Runtime(newPayloadString, Rooms[r].chatGuid);
                            await SendMessage(tcpClientKV.Key, PacketTypes.Server_Message, packet_ServerMessage.ToJson());
                        }
                    }

                    int Queue () {
                        int q = -1;
                        bool first = true;
                        foreach (var clientsLoggedInKV in ClientsLoggedIn) {
                            if (first) {
                                first = false;
                                continue;
                            }
                            if (clientsLoggedInKV.Value.hostable) q++;
                        }
                        q = q < NetConfig.rehostQueueMax ? q : -1;
                        return q;
                    }
                }
                return;

            case PacketTypes.ChangePassword_Client_Reqiest: {
                    string payloadString = payload.ToPayloadString();
                    Packet_PasswordChange_Request packet_PasswordChange_Request = Json.ToObj<Packet_PasswordChange_Request>(payloadString);
                    ClientInfo clientInfo = login_info(packet_PasswordChange_Request.login);

                    if (clientInfo != null) {
                        Log(NetConfig.message_resgistered(packet_PasswordChange_Request.login));
                        bool allowed = true;
                        if (packet_PasswordChange_Request.password == packet_PasswordChange_Request.newPassword) allowed = false;
                        if (!PasswordHasher.Verify(packet_PasswordChange_Request.password, clientInfo)) allowed = false;

                        if (!allowed) {
                            LogWarning(NetConfig.message_passwordChangeRefusedFull(payloadString));
                            Packet_ServerMessage_Status packet_ServerMessage = 
                                new Packet_ServerMessage_Status(NetConfig.message_passwordChangeRefused);
                            await SendMessage(tcpClient, PacketTypes.Server_Message_Status, packet_ServerMessage.ToJson());
                            return;
                        }

                        LogInfo(NetConfig.message_passwordChangeAccepted(clientInfo.name));
                        PasswordHasher.Create(packet_PasswordChange_Request.newPassword, out clientInfo.hash, out clientInfo.salt);
                        await SendMessage_All(PacketTypes.Sync_Server_Logins, Json.ToJson(ClientLogins));
                        await SendMessage(tcpClient, PacketTypes.ChangePassword_Server_Accept, [], false);
                    } else {
                        Log(NetConfig.message_notRegistered(packet_PasswordChange_Request.login));
                        if (CanAddLogin()) {
                            clientInfo = AddLogin(packet_PasswordChange_Request.login, packet_PasswordChange_Request.password);
                            await ConnectClient(tcpClient, clientInfo);
                        } else {
                            await SendMessage(tcpClient, PacketTypes.Login_Refuse, [], false);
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
                    Guid userGuid = Tcp_Info(tcpClient).guid;
                    Guid userGuidTarget = Guid.Parse(payload.ToPayloadString());
                    if (userGuidTarget == userGuid) return;

                    ClientInfo clientInfo = guid_info(userGuid);
                    ClientInfo clientInfoWith = guid_info(userGuidTarget);

                    List<Guid> roomMembers = new List<Guid>() { clientInfo.guid, clientInfoWith.guid };
                    Room room = RoomAdd(NetConfig.message_roomName(clientInfo.name, clientInfoWith.name), roomMembers);

                    RoomMeta roomMeta = new RoomMeta(room);
                    await SendMessage(tcpClient, PacketTypes.Room_Create, roomMeta.ToJson());

                    TcpClient tcpClientWith = guid_clientInfoKV(userGuidTarget).Key;
                    if (tcpClientWith == default) return;
                    await SendMessage(tcpClientWith, PacketTypes.Room_Create, roomMeta.ToJson());
                }
                return;

            case PacketTypes.Chat_Client: {
                    string payloadString = payload.ToPayloadString();
                    ClientInfo clientInfo = Tcp_Info(tcpClient);
                    Packet_Chat_Client packet_Message_Client = Json.ToObj<Packet_Chat_Client>(payloadString);
                    Room room = Rooms.FirstOrDefault(x => x.chatGuid == packet_Message_Client.chatGuid);
                    if (room == null) {
                        LogWarning(NetConfig.message_noTargetRoom(packet_Message_Client.chatGuid));
                        return;
                    }

                    Packet_Chat_Server packet_Message_Server = new Packet_Chat_Server(packet_Message_Client, clientInfo.guid);
                    packet_Message_Server.chatGuid = room.chatGuid;
                    room.Messages.Add(packet_Message_Server);
                    var list = clientsInRoom(room);
                    string message = packet_Message_Server.ToJson();
                    await SendMessage_List(list, PacketTypes.Chat_Server, packet_Message_Server.ToJson());
                }
                return;
            case PacketTypes.File_Client: {
                    LogWarning($"File_Server received: {payload.Length}");
                    string payloadString = payload.ToPayloadString();
                    ClientInfo clientInfo = Tcp_Info(tcpClient);
                    Packet_File packet_File = Json.ToObj<Packet_File>(payloadString);
                    Room room = Rooms.FirstOrDefault(x => x.chatGuid == packet_File.chatGuid);
                    if (room == null) return;

                    List<TcpClient> clientsFile = clientsToSend_Except(room.MemberGuids, clientInfo.guid)!;
                    List<TcpClient> clientsNotify = new List<TcpClient>(clientsFile)!;
                    clientsNotify.Add(tcpClient);
                    Packet_ServerMessage_Runtime packet_ServerMessage = 
                        new Packet_ServerMessage_Runtime(NetConfig.message_fileSent(clientInfo.name, packet_File.name), packet_File.chatGuid);
                    await SendMessage_List(clientsNotify, PacketTypes.Server_Message, packet_ServerMessage.ToJson());

                    await SendMessage_List(clientsFile, PacketTypes.File_Server, payload);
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
        Rooms.Add(room);
        return room;
    }


    public async Task SendMessage_All (PacketTypes type, byte[] payload) {
        if (NetConfig.console) Log($"Send_All: {type}:{payload.Length}");

        foreach (var clientConnectKV in ClientsLoggedIn) {
            TcpClient client = clientConnectKV.Key;
            if (client.Connected)
                await SendMessage(client, type, payload, debug: false);
        }
    }
    public async Task SendMessage_All (PacketTypes type, string payloadS) {
        if (NetConfig.consoleFull) Log($"Send_All: {type}:{payloadS}");
        else Log($"Send_All: {type}");

        byte[] payload = NetConfig.ToPayload(payloadS);
        foreach (var clientConnectKV in ClientsLoggedIn) {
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

        foreach (var clientConnectKV in ClientsLoggedIn) {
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
        foreach (var clientConnectKV in ClientsLoggedIn) {
            TcpClient client = clientConnectKV.Key;
            if (client == tcpClientException) continue;
            if (client.Connected)
                await SendMessage(client, type, payload, debug: false);
        }
    }
    /*public async Task SendMessage_Except (TcpClient tcpClientException, PacketTypes type, string payloadS, bool debugFull = false) {
        if (debugFull) Log($"Send_Except: {type}:{payloadS.Length}");
        else Log($"Send_Except: {type}");
        foreach (var clientConnectKV in ClientsLoggedIn) {
            TcpClient client = clientConnectKV.Key;
            if (client == tcpClientException) continue;
            if (client.Connected)
                await SendMessage(client, type, payloadS, debug: false);
        }
    }*/



    public LoginCodes CanConnectClient (TcpClient tcpClient, Packet_Login_Request message_Login_Request, ClientInfo clientInfo) {
        if (!NetConfig.isValidVersion(message_Login_Request.netVersion, NetConfig.versionMin, NetConfig.versionMax)) 
            return LoginCodes.Version_Incompatible;
        
        if (!NetConfig.isValidPassword(message_Login_Request.password)) 
            return LoginCodes.InvalidPassword;

        if (clientInfo != null) {
            /// Registered
            ClientInfo clientInfoLogged = login_clientInfoKV(message_Login_Request.login).Value;
            if (clientInfoLogged is not null) {
                Console_WriteUsers();
                return LoginCodes.AlreadyConnected;
            }

            if (!PasswordHasher.Verify(message_Login_Request.password, clientInfo)) 
                return LoginCodes.WrongPassword;
        } else {
            /// Not registered
            return LoginCodes.NotRegistered;
        }

        return LoginCodes.Accepted;
    }
    public async Task ConnectClient (TcpClient tcpClient, ClientInfo clientInfo) {
        InfoLoggedAdd(tcpClient, clientInfo);
        RoomGeneral.MemberGuids.Add(clientInfo.guid);
        await SendMessage(tcpClient, PacketTypes.Login_Accept, [], false);
    }


    private string getClientNames () {
        string s = string.Empty;
        foreach (var item in ClientsLoggedIn)
            s += " " + item.Value.name;
        return s;
    }


    public List<TcpClient> clientsInRoom (Room room) {
        List<TcpClient> tcpClients = new List<TcpClient>();
        for (int g = 0; g < room.MemberGuids.Count; g++) {
            TcpClient tcpClient = ClientsLoggedIn.FirstOrDefault(x => x.Value.guid == room.MemberGuids[g]).Key;
            if (tcpClient is null) continue;

            tcpClients.Add(tcpClient);
        }
        return tcpClients;
    }
    public List<Room> clientRooms (TcpClient tcpClient) {
        if (!ClientsLoggedIn.TryGetValue(tcpClient, out ClientInfo clientInfo)) return null;

        List<Room> rooms = new List<Room>();
        for (int r = 0; r < Rooms.Count; r++) {
            if (Rooms[r].MemberGuids.Contains(clientInfo.guid)) {
                rooms.Add(Rooms[r]);
            }
        }
        return rooms;
    }

    public List<TcpClient> clientsToSend (List<Guid> guids) {
        List<TcpClient> tcpClients = new List<TcpClient>();
        for (int g = 0; g < guids.Count; g++) {
            TcpClient tcpClient = ClientsLoggedIn.FirstOrDefault(x => x.Value.guid == guids[g]).Key;
            if (tcpClient is null) continue;
            tcpClients.Add(tcpClient);
        }
        return tcpClients;
    }
    public List<TcpClient> clientsToSend_Except (List<Guid> guids, Guid guid) {
        List<TcpClient> tcpClients = new List<TcpClient>();
        var list = ClientsLoggedIn.Keys.ToList();
        for (int g = 0; g < guids.Count; g++) {
            //if (guids[g] == guid) continue;
            TcpClient tcpClient = ClientsLoggedIn.FirstOrDefault(x => x.Value.guid == guids[g]).Key;
            if (tcpClient is not null) {
                tcpClients.Add(tcpClient);
                int index = list.IndexOf(tcpClient);
                LogError($"{list.IndexOf(tcpClient)} {ClientsLoggedIn[tcpClient].name} {ClientsLoggedIn[tcpClient].guid}");
            }
        }
        return tcpClients;
    }

    private KeyValuePair<TcpClient, ClientInfo> login_clientInfoKV (string login) {
        KeyValuePair<TcpClient, ClientInfo> client =
            ClientsLoggedIn.FirstOrDefault(x => x.Value.login == login);
        return client;
    }
    private KeyValuePair<TcpClient, ClientInfo> guid_clientInfoKV (Guid guid) {
        KeyValuePair<TcpClient, ClientInfo> client =
            ClientsLoggedIn.FirstOrDefault(x => x.Value.guid == guid);
        return client;
    }
    private ClientInfo login_info (string login) {
        ClientInfo clientInfo = ClientLogins.FirstOrDefault(x => x.login == login);
        return clientInfo;
    }
    private ClientInfo guid_info (Guid guid) {
        ClientInfo clientInfo = ClientLogins.FirstOrDefault(x => x.guid == guid);
        return clientInfo;
    }
    private ClientInfo AddLogin (string login, string password) {
        PasswordHasher.Create(password, out byte[] hash, out byte[] salt);
        ClientInfo clientInfo = new ClientInfo(login, hash, salt);
        ClientLogins.Add(clientInfo);
        return clientInfo;
    }


    /*private async Task SyncClient (TcpClient client) {
        await SyncClient_ChatServerAll(client);

    }*/

    /*private async Task SyncClient_ChatServerAll (TcpClient tcpClient) {
        string json = Json.ToJson(Rooms[0].ChatHistory);
        await SendMessage(tcpClient, PacketTypes.Sync_Client_ChatAll, json, debug: false);
    }*/


    private async Task Client_Disconnected (TcpClient tcpClient) {
        LogWarning($"ClientDisconnected");

        ClientInfo clientInfo = Tcp_Info(tcpClient);
        string payloadString = NetConfig.message_clientDisconnected(clientInfo.name);
        //LogWarning(payloadString);

        /// Disconect for Client
        /*if (tcpClient.Connected) 
            await SendMessage(tcpClient, PacketTypes.LogOut_Server, []);*/

        /// Disconect for Except
        await SendMessage_Except(tcpClient, PacketTypes.Sync_Server_User_Disconnected, clientInfo.guid.ToString());

        /// Notify All
        List<Guid> rooms = new List<Guid>();
        for (int r = 0; r < Rooms.Count; r++) {
            if (Rooms[r].MemberGuids.Contains(clientInfo.guid)) {
                Packet_ServerMessage_Runtime packet_ServerMessage = new Packet_ServerMessage_Runtime(payloadString, Rooms[r].chatGuid);
                string json = packet_ServerMessage.ToJson();
                for (int m = 0; m < Rooms[r].MemberGuids.Count; m++) {
                    TcpClient tcpClientTo = ClientsLoggedIn.FirstOrDefault(x => x.Value.guid == Rooms[r].MemberGuids[m]).Key;
                    if (tcpClientTo is null) continue;
                    await SendMessage(tcpClientTo, PacketTypes.Server_Message, json);
                }
            }
        }

        InfoLoggedRemove(tcpClient);
    }




    

    public override void Console_WriteUsers () {
        LogInfo($"Logins {ClientLogins.Count}:");
        for (int r = 0; r < ClientLogins.Count; r++) {
            LogInfo($"[{r}] ({ClientLogins[r].guid}) {ClientLogins[r].login}-{ClientLogins[r].name}");
        }

        LogInfo($"Users {ClientsLoggedIn.Count}:");
        int u = 0;
        foreach (var userKV in ClientsLoggedIn) {
            LogInfo($"[{u}] {userKV.Value} ({userKV.Key})");
            u++;
        }
    }
    public override void Console_WriteRooms () {
        LogInfo($"Rooms {Rooms.Count}:");
        for (int r = 0; r < Rooms.Count; r++) {
            LogInfo($"[{r}] ({Rooms[r].chatGuid}) {Rooms[r].name}: {Rooms[r].Messages.Count}");
        }
    }

}
