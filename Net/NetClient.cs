using System;
using System.Collections.Generic;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Runtime.CompilerServices;
using System.Collections.ObjectModel;

namespace VoidNet;


internal class NetClient : NetMember {
    internal NetClient () : base(Name) {
        libn.ConsoleTitle(name);

        instance = this;

        colorLog = ConsoleColor.DarkGray;
        colorLogInfo = ConsoleColor.Cyan;
        colorLogWarning = ConsoleColor.DarkYellow;
        colorLogError = ConsoleColor.Magenta;

        Config = Config.Init();

        Start(true);
    }
    public static NetClient instance = null;

    internal const string Name = "Client";

    internal Config Config;

    internal TcpClient tcpClient;

    internal Action de_Login_Accepted;
    internal Action de_PasswordChange_Accepted;

    internal Action<string> de_ConnectionAttempt;
    internal Action<string> de_Connecting;
    internal Action<string> de_Connected;
    internal Action<string> de_NoServerBroadcaster;

    internal Action<ObservableCollection<ClientInfo>> de_Sync_Login_All;
    internal Action<Room> de_Sync_Room;
    internal Action<Packet_Sync_Finished> de_Sync_Finished;

    internal Action<ClientInfo> de_Sync_Login;

    internal Action<Packet_Chat_Server> de_Chat_Server;

    internal Action<Packet_ServerMessage_Runtime> de_Chat_ServerMessage;
    internal Action<string> de_Server_Message_Status;

    internal Action<string> de_File_Server;
    internal Action<string> de_File_Server_Finished;

    internal Action<ClientInfo> de_Server_Client_Connect;
    internal Action<ObservableCollection<ClientInfo>> de_Server_Client_Connect_All;
    internal Action<int> de_Server_Client_Disconnect;

    internal Action<string> de_Server_Room_Add;
    internal Action de_Server_Room_All;
    internal Action<int> de_Server_Room_Remove;

    //internal Action de_ScrollDown;

    internal Action de_Connection_Lost;
    internal Action de_Close;

    internal Action de_Rehost;
    internal bool doRehost = true;

    private int queue = -1;


    internal ObservableCollection<ClientInfo> UsersOnline = new ObservableCollection<ClientInfo>();
    internal ObservableCollection<ClientInfo> UsersAll = new ObservableCollection<ClientInfo>();
    public static string guid_userName (Guid userGuid) {
        ClientInfo info = instance.UsersAll.FirstOrDefault(x => x.guid == userGuid);
        if (info is null) return string.Empty;
        return info.name;
    }
    internal void UsersReset () {
        UsersOnline.Clear();
        UsersAll.Clear();
    }

    internal ObservableCollection<Room> Rooms = new ObservableCollection<Room>();
    internal List<Guid> RoomGuids = new List<Guid>();
    internal Dictionary<Guid, string> RoomNames = new Dictionary<Guid, string>();
    internal void RoomAdd (Room room) {
        Rooms.Add(room);
        RoomGuids.Add(room.chatGuid);
        RoomNames.Add(room.chatGuid, room.name);
        Room_Save(room);
    }
    internal void RoomsReset () {
        Rooms.Clear();
        RoomGuids.Clear();
        RoomNames.Clear();
    }


    internal void Reset () {
        UsersReset();
        RoomsReset();

        de_Rehost?.Invoke();
    }




    internal async void Start (bool startHandler) {
        LogInfo(NetConfig.message_clientStart(guid));
        if (tcpClient != null) {
            tcpClient.Close();
            tcpClient.Dispose();
        }

        tcpClient = new TcpClient();
        if (startHandler)
            _ = HandleClient(tcpClient, debug: NetConfig.consoleClient);

        await TryConnect();
    }

    public async Task<IPEndPoint> Discover (int port, int attemptsConnect, int delayMs) {
        string message;
        using UdpClient udpClient = new UdpClient();
        udpClient.EnableBroadcast = true;
        IPEndPoint broadcast = new IPEndPoint(IPAddress.Broadcast, port);

        byte[] data = Encoding.UTF8.GetBytes(DISCOVER_MESSAGE);
        for (int i = 0; i < attemptsConnect; i++) {
            await udpClient.SendAsync(data, data.Length, broadcast);
            var receiveTask = udpClient.ReceiveAsync();
            var delayTask = Task.Delay(delayMs);

            var completed = await Task.WhenAny(receiveTask, delayTask);
            if (completed == receiveTask) {
                UdpReceiveResult result = receiveTask.Result;
                string response = Encoding.UTF8.GetString(result.Buffer);

                if (response.StartsWith(DISCOVER_MESSAGE_RESPONSE))
                    return result.RemoteEndPoint;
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




    internal async Task TryConnect () {
        if (!await Connect()) {
            if (Config.host)
                await Server.NetServer.Start();
            while (!await Connect()) { }
        }
    }
    internal async Task<bool> Connect () {
        LogInfo(NetConfig.message_searchingServer);
        IPEndPoint serverEndPoint = await Discover(NetConfig.portBroadcaster, NetConfig.connectAttempts, NetConfig.connectDelay);
        if (serverEndPoint == null) return false;

        if (tcpClient.Connected) {
            Log(NetConfig.message_alreadyConnected);
            IPEndPoint remote = (IPEndPoint)tcpClient.Client.RemoteEndPoint;
            if (remote.Address == serverEndPoint.Address && remote.Port == serverEndPoint.Port) return true;

            tcpClient.Close();
            tcpClient.Dispose();
            tcpClient = new TcpClient();
        }

        try {
            string message = NetConfig.message_connecting(serverEndPoint.Address, NetConfig.port);
            LogInfo(message);
            de_Connecting?.Invoke(message);
            await tcpClient.ConnectAsync(serverEndPoint.Address, NetConfig.port);
            message = NetConfig.message_connected(serverEndPoint.Address, NetConfig.port);
            de_Connected?.Invoke(message);
        } catch (Exception ex) {
            LogError(NetConfig.message_connectionFailed(ex));
            await Task.Delay(NetConfig.connectionFailedDelay);
            return false;
        }

        return true;
    }


    internal async void LoginRequest () {
        Packet_Login_Request packet_Login_ClientRequest = 
            new Packet_Login_Request(NetConfig.version, Config.login, Config.password, Config.host);
        await SendMessage_Shared(tcpClient, PacketTypes.Login_Request, packet_Login_ClientRequest.ToJson().ToPayload());
    }
    internal async void ChangePassword () {
        Packet_PasswordChange_Request packet_PasswordChange_Request = new Packet_PasswordChange_Request(Config.login, 
            Config.password, Config.newPassword);
        await SendMessage_Shared(tcpClient, PacketTypes.ChangePassword_Client_Reqiest, packet_PasswordChange_Request.ToJson().ToPayload());
    }

    internal void Disconnect () {
        tcpClient.Close();
        tcpClient.Dispose();
    }


    protected override void ListenerRead0 (string debugPrefix, bool debug = true) {
        if (debug) LogWarning(NetConfig.message_clientDisconnected(Config.login));
    }





    /*protected override async Task HandleClient (TcpClient tcpClient, bool silenced = false) {
        await base.HandleClient(tcpClient, silenced);
        de_Close?.Invoke();
    }*/

    protected override async Task HandleConnectionLost (TcpClient tcpClient) {
        //await base.HandleConnectionLost();

        //LogError($"FORM HandleConnectionLost");
        de_Connection_Lost?.Invoke();

        this.tcpClient.Close();
        this.tcpClient.Dispose();
        this.tcpClient = new TcpClient();

        Packet_ServerMessage_Runtime message_Runtime = new Packet_ServerMessage_Runtime(NetConfig.message_serverLost, Room.message_roomDefaultGuid);
        de_Chat_ServerMessage?.Invoke(message_Runtime);

        if (Config.doReshost && Config.host) {
            LogWarning(NetConfig.message_rehostQueue(queue));
            if (0 <= queue) {
                LogWarning(NetConfig.message_rehostTry(name));
                Reset();
                await Server.NetServer.Start();
                _ = HandleClient(this.tcpClient, debug: true);
                await Connect();
                LoginRequest();
            } else {
                de_Close?.Invoke();
            }
        }
    }

    protected override async void HandleMessage (TcpClient tcpClient, PacketTypes type, byte[] payload) {
        //if (NetConfig.debugClient) Log($"Received: {type}");
        switch (type) {
            case PacketTypes.Login_Refuse: {
                    string payloadString = payload.ToPayloadString();
                    Packet_ServerMessage_Status packet_ServerMessage_Status = Json.ToObj<Packet_ServerMessage_Status>(payloadString);
                    de_Server_Message_Status?.Invoke(packet_ServerMessage_Status.message);
                }
                return;

            case PacketTypes.Login_Accept: {
                    List<ClientInfo> logins = await LoginsAll_Load(debug: true);
                    List<Room> roomChats = await RoomAll_Load(NetConfig.consoleClient);
                    Packet_Sync_Data_Client packet_Sync_Data_Client = new Packet_Sync_Data_Client(logins, roomChats);

                    await SendMessage_Shared(tcpClient, PacketTypes.Sync_Data, packet_Sync_Data_Client.ToJson().ToPayload());
                }
                return;

            case PacketTypes.Sync_Server_Logins: {
                    string payloadString = payload.ToPayloadString();
                    List<ClientInfo> clientInfos = Json.ToObj<List<ClientInfo>>(payloadString);
                    UsersAll.Clear();
                    for (int c = 0; c < clientInfos.Count; c++) {
                        UsersAll.Add(clientInfos[c]);
                    }
                    LoginsAll_Save(clientInfos);
                    de_Sync_Login_All?.Invoke(UsersAll);
                }
                return;
            /*case PacketTypes.Sync_Server_Login: {
                    string payloadString = payload.ToPayloadString();
                    ClientInfo clientInfo = Json.ToObj<ClientInfo>(payloadString);
                    Login_Save(clientInfo);
                    de_Sync_Login?.Invoke(clientInfo);
                }
                return;*/
            case PacketTypes.Sync_Server_Rooms: {
                    string payloadString = payload.ToPayloadString();
                    List<Room> rooms = Json.ToObj<List<Room>>(payloadString);
                    RoomsReset();
                    for (int r = 0; r < rooms.Count; r++) {
                        RoomAdd(rooms[r]);
                    }

                    de_Server_Room_All?.Invoke();
                    Console.WriteLine($"de_Server_Room_All");
                }
                return;

            case PacketTypes.Sync_Server_Finished: {
                    string payloadString = payload.ToPayloadString();
                    Packet_Sync_Finished packet_Sync_Finished = Json.ToObj<Packet_Sync_Finished>(payloadString);
                    queue = packet_Sync_Finished.queue;

                    de_Login_Accepted?.Invoke();
                    //de_Sync_Finished?.Invoke(packet_Sync_Finished);
                    /*for (int r = 0; r < Rooms.Count; r++) {
                        ChatMessage_Runtime chatMessage_Runtime = 
                            new ChatMessage_Runtime(packet_Login_ServerFinished.message, Rooms[r].chatGuid);
                        Rooms[r].Messages_Runtime.Add(chatMessage_Runtime);
                        de_Chat_ServerMessage?.Invoke(chatMessage_Runtime);
                    }*/
                }
                return;

            case PacketTypes.Sync_Server_User_Connected: {
                    ClientInfo info = Json.ToObj<ClientInfo>(payload.ToPayloadString());
                    de_Server_Client_Connect?.Invoke(info);
                    UsersOnline.Add(info);
                }
                return;
            case PacketTypes.Sync_Server_User_Connected_All: {
                    List<ClientInfo> clientsLoggedIn = Json.ToObj<List<ClientInfo>>(payload.ToPayloadString());
                    //UsersReset();
                    UsersOnline.Clear();
                    for (int c = 0; c < clientsLoggedIn.Count; c++) {
                        UsersOnline.Add(clientsLoggedIn[c]);
                    }
                    de_Server_Client_Connect_All?.Invoke(UsersOnline);
                }
                return;
            case PacketTypes.Sync_Server_User_Disconnected: {
                    Guid guid = Guid.Parse(payload.ToPayloadString());
                    ClientInfo info = UsersOnline.First(x => x.guid == guid);

                    int idx = UsersOnline.IndexOf(info);
                    UsersOnline.RemoveAt(idx);
                    de_Server_Client_Disconnect?.Invoke(idx);
                }
                return;

            case PacketTypes.ChangePassword_Server_Accept:
                de_PasswordChange_Accepted?.Invoke();
                return;
            case PacketTypes.Server_Message: {
                    string payloadString = payload.ToPayloadString();
                    Packet_ServerMessage_Runtime packet_ServerMessage = Json.ToObj<Packet_ServerMessage_Runtime>(payloadString);
                    Room room = Rooms.FirstOrDefault(x => x.chatGuid == packet_ServerMessage.chatGuid);
                    if (room is null) return;

                    Packet_ServerMessage_Runtime chatMessage_Runtime = 
                        new Packet_ServerMessage_Runtime(packet_ServerMessage.message, packet_ServerMessage.chatGuid);
                    room.Messages_Runtime.Add(chatMessage_Runtime);
                    de_Chat_ServerMessage?.Invoke(chatMessage_Runtime);
                }
                return;
            case PacketTypes.Server_Message_Status: {
                    string payloadString = payload.ToPayloadString();
                    Packet_ServerMessage_Status packet_ServerMessage_Status = Json.ToObj<Packet_ServerMessage_Status>(payloadString);
                    de_Server_Message_Status?.Invoke(packet_ServerMessage_Status.message);

                    LogError($"{PacketTypes.Server_Message_Status}");
                }
                return;

            case PacketTypes.Room_Create: {
                    RoomMeta roomMeta = Json.ToObj<RoomMeta>(payload.ToPayloadString());
                    Room room = new Room(roomMeta);
                    RoomAdd(room);
                    de_Server_Room_Add?.Invoke(room.name);
                }
                return;

            case PacketTypes.Chat_Server: {
                    string payloadString = payload.ToPayloadString();
                    Packet_Chat_Server packet_Message_Server = Json.ToObj<Packet_Chat_Server>(payloadString);
                    Room room = Rooms.FirstOrDefault(x => x.chatGuid == packet_Message_Server.chatGuid);
                    if (room == null) return;

                    room.Messages.Add(packet_Message_Server);
                    Message_Save(packet_Message_Server);
                    de_Chat_Server?.Invoke(packet_Message_Server);
                    ClientInfo info = UsersOnline.First(x => x.guid == packet_Message_Server.userGuid);
                    Log(NetConfig.ToLineFormat(packet_Message_Server, info.name), NetConfig.console_chat);
                }
                return;
            case PacketTypes.File_Server: {
                    LogWarning($"File_Server received: {payload.Length}");
                    string payloadString = payload.ToPayloadString();
                    Packet_File packet_File = Json.ToObj<Packet_File>(payloadString);
                    de_File_Server?.Invoke(NetConfig.message_downloading(packet_File.name));

                    Dirs.DirectoryExists(Dirs.chatFileFolderPath(packet_File.chatGuid.ToString()));
                    string path = Path.Combine(Dirs.filesFolder, packet_File.name);
                    await File.WriteAllBytesAsync(Dirs.chatFilePath(packet_File.chatGuid.ToString()), Crypt.Decrypt(packet_File.cypher));
                    de_File_Server_Finished?.Invoke(NetConfig.message_downloaded(packet_File.name));
                }
                return;

            default: {
                    string payloadString = NetConfig.ToPayloadString(payload);
                    LogWarning(NetConfig.message_unhandledHeader(type, payloadString));
                }

                return;
        }
    }


    internal async Task SendMessage_Shared (TcpClient tcpClient, PacketTypes type, byte[] payload) {
        await SendMessage(tcpClient, type, payload, !NetConfig.consoleClient);
    }

    internal async Task SendFile_Shared (TcpClient tcpClient, string path, Guid guidTarget, string name = null) {
        if (string.IsNullOrEmpty(name)) name = Path.GetFileName(path);
        byte[] data = await File.ReadAllBytesAsync(path);
        Packet_File packet_File = new Packet_File(name, data, guidTarget);
        await SendMessage(tcpClient, PacketTypes.File_Client, packet_File.ToJson().ToPayload(), !NetConfig.consoleClient);
    }


    
    private async void LoginsAll_Save (List<ClientInfo> clientInfos) {
        string path = Dirs.loginsFilePath;
        string text = string.Empty;
        for (int l = 0; l < clientInfos.Count; l++) {
            text += Json.ToJson(clientInfos[l]) + Environment.NewLine;
        }
        await File.WriteAllTextAsync(path, text);
    }
    /*private async void Login_Save (ClientInfo clientInfo) {
        string path = Dirs.loginsFilePath;
        await File.AppendAllTextAsync(path, Json.ToJson(clientInfo) + Environment.NewLine);
    }*/


    private async void Room_Save (Room room) {
        Dirs.DirectoryExists(Dirs.roomFolderPath(room.chatGuid.ToString()));
        string guidString = room.chatGuid.ToString();

        RoomMeta meta = new RoomMeta(room);
        await File.WriteAllTextAsync(Dirs.metaFilePath(guidString), meta.ToJson(pretty: true));

        string text = string.Empty;
        for (int i = 0; i < room.Messages.Count; i++) {
            text += Json.ToJson(room.Messages[i]) + Environment.NewLine;
        }
        await File.WriteAllTextAsync(Dirs.chatFilePath(guidString), text);
    }
    private async void Message_Save (Packet_Chat_Server packet_Message_Server) {
        Dirs.DirectoryExists(Dirs.roomsFolderPath);
        string guidString = packet_Message_Server.chatGuid.ToString();
        string path = Dirs.chatFilePath(guidString);
        File.AppendAllText(path, packet_Message_Server.ToJson() + Environment.NewLine);
    }



    internal override void Console_WriteUsers () {
        LogInfo($"Users {UsersOnline.Count}:");
        for (int u = 0; u < UsersOnline.Count; u++) {
            LogInfo($"[{u}] {UsersOnline[u].name} ({UsersOnline[u].guid})");
        }
    }
    internal override void Console_WriteRooms () {
        LogInfo($"Rooms {Rooms.Count}:");
        for (int r = 0; r < Rooms.Count; r++) {
            LogInfo($"[{r}] {Rooms[r].name} ({Rooms[r].chatGuid}): {Rooms[r].Messages.Count}");
        }
    }

}
