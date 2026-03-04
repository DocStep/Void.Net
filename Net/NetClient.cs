using System;
using System.Collections.Generic;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Runtime.CompilerServices;

namespace VoidNet;


internal class NetClient : NetMember {
    internal NetClient () : base(nameConsole) {
        libn.ConsoleTitle(name);

        colorLog = ConsoleColor.DarkGray;
        colorLogInfo = ConsoleColor.Cyan;
        colorLogWarning = ConsoleColor.DarkYellow;
        colorLogError = ConsoleColor.Magenta;

        Config = Config.Init();

        Start(true);
    }

    internal const string nameConsole = "Client";

    internal Config Config;

    internal TcpClient tcpClient;

    internal Action de_Login_Accepted;
    internal Action de_PasswordChange_Accepted;

    internal Action<Packet_Message_Server> de_Chat_Server;
    internal Action<Room> de_Sync_Rooms;

    internal Action<ChatMessage_Runtime> de_Chat_ServerMessage;
    internal Action<string> de_Server_Message_Status;

    internal Action<string> de_File_Server;
    internal Action<string> de_File_Server_Finished;

    internal Action<ClientInfo> de_Sync_Login;


    internal Action<string> de_Server_Client_Connect;
    internal Action<List<string>> de_Server_Client_Connect_All;
    internal Action<int> de_Server_Client_Disconnect;

    internal Action<string> de_Server_Room_Add;
    internal Action de_Server_Room_All;
    internal Action<int> de_Server_Room_Remove;

    //internal Action de_ScrollDown;

    internal Action de_Connection_Lost;
    internal Action de_Close;

    internal Action de_Rehost;

    internal const int connectAttempts = 5;
    internal const int connectDelay = 100;

    private int queue = -1;


    internal Dictionary<Guid, string> UserNames = new Dictionary<Guid, string>();

    internal List<Room> Rooms = new List<Room>();
    internal List<Guid> RoomGuids = new List<Guid>();
    internal Dictionary<Guid, string> RoomNames = new Dictionary<Guid, string>();
    internal void RoomAdd (Room room) {
        Rooms.Add(room);
        RoomGuids.Add(room.chatGuid);
        RoomNames.Add(room.chatGuid, room.name);
        Room_Save(room);
    }

    internal void Reset () {
        UserNames.Clear();

        Rooms.Clear();
        RoomGuids.Clear();
        RoomNames.Clear();

        de_Rehost?.Invoke();
    }




    internal async void Start (bool startHandler) {
        if (tcpClient != null) {
            tcpClient.Close();
            tcpClient.Dispose();
        }

        tcpClient = new TcpClient();
        if (startHandler)
            _ = HandleClient(tcpClient, debug: NetConfig.debugClient);

        await TryConnect();
    }

    public async Task<IPEndPoint> Discover (int port, int attemptsConnect, int delayMs) {
        using UdpClient udpClient = new UdpClient();
        udpClient.EnableBroadcast = true;

        byte[] data = Encoding.UTF8.GetBytes(DISCOVER_MESSAGE);
        IPEndPoint broadcast = new IPEndPoint(IPAddress.Broadcast, port);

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

            Log($"Waiting for {Server.NetServer.nameConsole}...{i+1}");
            /// Small spacing between attempts (optional but cleaner)
            //await Task.Delay(10);
        }

        Log($"No {Server.NetServer.nameBroadcasterConsole}...");
        return null;
    }




    internal async Task TryConnect () {
        if (!await Connect()) {
            await Server.NetServer.Start();
            await Connect();
        }
    }
    internal async Task<bool> Connect () {
        LogInfo($"Searching {Server.NetServer.nameBroadcasterConsole}...");
        IPEndPoint serverEndPoint = await Discover(NetConfig.portBroadcaster, connectAttempts, connectDelay);
        if (serverEndPoint == null) return false;

        if (tcpClient.Connected) {
            Log($"Already connected");
            IPEndPoint remote = (IPEndPoint)tcpClient.Client.RemoteEndPoint;
            if (remote.Address == serverEndPoint.Address && remote.Port == serverEndPoint.Port) return true;

            tcpClient.Close();
            tcpClient.Dispose();
            tcpClient = new TcpClient();
        }

        try {
            LogInfo($"Connecting to {serverEndPoint.Address}:{NetConfig.port}...");
            await tcpClient.ConnectAsync(serverEndPoint.Address, NetConfig.port);
        } catch (Exception ex) {
            LogError($"TCP connect failed: \n{ex}");
            await Task.Delay(30000);
            return false;
        }

        return true;
    }


    internal async void LoginRequest () {
        Packet_Login_Request packet_Login_ClientRequest = new Packet_Login_Request(Config.config_nameV, Config.config_passwordV);
        await SendMessage_Shared(tcpClient, PacketTypes.Login_Request, packet_Login_ClientRequest.ToJson().ToPayload());
    }
    internal async void ChangePassword () {
        Packet_PasswordChange_Request packet_PasswordChange_Request = new Packet_PasswordChange_Request(Config.config_nameV, 
            Config.config_passwordV, Config.config_newPasswordV);
        await SendMessage_Shared(tcpClient, PacketTypes.ChangePassword_Client_Reqiest, packet_PasswordChange_Request.ToJson().ToPayload());
    }

    internal void Disconnect () {
        tcpClient.Close();
        tcpClient.Dispose();
    }


    protected override void MessageRead0 (string debugPrefix, bool debug = true) {
        if (debug) LogWarning(NetConfig.message_clientDisconnect(Config.config_nameV));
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

        ChatMessage_Runtime chatMessage_Runtime = new ChatMessage_Runtime($"{Server.NetServer.nameConsole} lost", null);
        de_Chat_ServerMessage?.Invoke(chatMessage_Runtime);

        Logger.Log($"Queue: {queue}");
        if (NetConfig.doRehost) {
            LogWarning($"{Server.NetServer.nameConsole} Rehost queue: {queue}");
            if (0 <= queue) {
                LogWarning($"Try {Server.NetServer.nameConsole} Rehost {name}");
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
                    Packet_ServerMessage packet_ServerMessage = Json.ToObj<Packet_ServerMessage>(payloadString);
                    de_Server_Message_Status?.Invoke(packet_ServerMessage.message);
                }
                return;

            case PacketTypes.Login_Accept: {
                    List<ClientInfo> logins = await LoginsAll_Load(debug: true);
                    List<Room> roomChats = await RoomAll_Load(NetConfig.debugClient);
                    Packet_Sync_Data_Client packet_Sync_Data_Client = new Packet_Sync_Data_Client(logins, roomChats);

                    await SendMessage_Shared(tcpClient, PacketTypes.Sync_Data, packet_Sync_Data_Client.ToJson().ToPayload());
                }
                return;

            case PacketTypes.Sync_Server_Logins: {
                    string payloadString = payload.ToPayloadString();
                    List<ClientInfo> clientInfos = Json.ToObj<List<ClientInfo>>(payloadString);
                    LoginsAll_Save(clientInfos);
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
                    for (int r = 0; r < rooms.Count; r++) {
                        RoomAdd(rooms[r]);
                    }

                    de_Server_Room_All?.Invoke();
                }
                return;

            case PacketTypes.Sync_Server_Finished: {
                    string payloadString = payload.ToPayloadString();
                    Packet_Login_Finished packet_Login_ServerFinished = Json.ToObj<Packet_Login_Finished>(payloadString);
                    queue = packet_Login_ServerFinished.queue;
                    de_Login_Accepted?.Invoke();
                    for (int r = 0; r < Rooms.Count; r++) {
                        ChatMessage_Runtime chatMessage_Runtime = new ChatMessage_Runtime(packet_Login_ServerFinished.message, Rooms[r].chatGuid);
                        Rooms[r].Messages_Runtime.Add(chatMessage_Runtime);
                        de_Chat_ServerMessage?.Invoke(chatMessage_Runtime);
                    }
                }
                return;

            case PacketTypes.Sync_Server_User_Connect: {
                    KeyValuePair<Guid, string> guid = Json.ToObj<KeyValuePair<Guid, string>>(payload.ToPayloadString());
                    de_Server_Client_Connect?.Invoke(guid.Value);
                    UserNames.Add(guid.Key, guid.Value);
                }
                return;
            case PacketTypes.Sync_Server_User_Connect_All: {

                    Dictionary<Guid, string> clientsLoggedIn =  Json.ToObj<Dictionary<Guid, string>>(payload.ToPayloadString());
                    foreach (var kv in clientsLoggedIn) {
                        UserNames.Add(kv.Key, kv.Value);
                    }

                    List<string> list = clientsLoggedIn.Values.ToList();
                    de_Server_Client_Connect_All?.Invoke(list);
                    //UserNames.Concat(clientsLoggedIn);
                }
                return;
            case PacketTypes.Sync_Server_User_Disconnect: {
                    Guid guid = Guid.Parse(payload.ToPayloadString());
                    int idx = libn.DictIdx(UserNames, guid);
                    //string name = UsersLoggedIn[guid];
                    //if (idx < 0) return;

                    UserNames.Remove(guid);
                    de_Server_Client_Disconnect?.Invoke(idx);
                    //UserNames.Remove(guid);
                }
                return;

            case PacketTypes.ChangePassword_Server_Accept:
                de_PasswordChange_Accepted?.Invoke();
                return;
            case PacketTypes.Server_Message: {
                    string payloadString = payload.ToPayloadString();
                    Packet_ServerMessage packet_ServerMessage = Json.ToObj<Packet_ServerMessage>(payloadString);
                    for (int r = 0; r < Rooms.Count; r++) {
                        ChatMessage_Runtime chatMessage_Runtime = new ChatMessage_Runtime(packet_ServerMessage.message, Rooms[r].chatGuid);
                        Rooms[r].Messages_Runtime.Add(chatMessage_Runtime);

                        de_Chat_ServerMessage?.Invoke(chatMessage_Runtime);
                    }
                }
                return;
            case PacketTypes.Server_Message_Status: {
                    string payloadString = payload.ToPayloadString();
                    Packet_ServerMessage packet_ServerMessage = Json.ToObj<Packet_ServerMessage>(payloadString);
                    de_Server_Message_Status?.Invoke(packet_ServerMessage.message);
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
                    Packet_Message_Server packet_Message_Server = Json.ToObj<Packet_Message_Server>(payloadString);

                    Room room = Rooms.FirstOrDefault(x => x.chatGuid == packet_Message_Server.chatGuid);
                    if (room == null) return;

                    room.Messages.Add(packet_Message_Server);
                    Message_Save(packet_Message_Server);
                    de_Chat_Server?.Invoke(packet_Message_Server);
                    Log(NetConfig.ToLineFormat(packet_Message_Server), NetConfig.namesConsole_Chat);
                }
                return;
            case PacketTypes.File_Server: {
                    string payloadString = payload.ToPayloadString();
                    Packet_File packet_File = Json.ToObj<Packet_File>(payloadString);
                    de_File_Server?.Invoke("Downloading " + packet_File.name);
                    Dirs.DirectoryExists(Dirs.filesFolder);
                    string path = Path.Combine(Dirs.filesFolder, packet_File.name);
                    await File.WriteAllBytesAsync(path, packet_File.payload);
                    de_File_Server_Finished?.Invoke(packet_File.name);
                }
                return;
            //case MessageTypes.ScrollToEnd:
            //    de_ScrollDown?.Invoke();
            //    break;

            default: {
                    string payloadString = NetConfig.ToPayloadString(payload);
                    LogWarning($"! Unhandled header: {type}:{payloadString}");
                }

                return;
        }
    }


    /*internal Guid? getChatGuid () {
        return 0 < ChatGuids.Count ? ChatGuids[0] : null;
    }*/


    /*internal async Task SendMessage_Shared (TcpClient tcpClient, MessageTypes type, byte[] payload) {
        await SendMessage(tcpClient, type, payload, !NetConfig.debugClient);
    }*/
    internal async Task SendMessage_Shared (TcpClient tcpClient, PacketTypes type, byte[] payload) {
        await SendMessage(tcpClient, type, payload, !NetConfig.debugClient);
    }
    /*internal async Task SendMessage_Shared (TcpClient tcpClient, PacketTypes type, string payloadString) {
        await SendMessage(tcpClient, type, payloadString, !NetConfig.debugClient);
    }*/

    internal async Task SendFile_Shared (TcpClient tcpClient, string path, Guid guidTarget, string name = null) {
        if (string.IsNullOrEmpty(name)) name = Path.GetFileName(path);
        byte[] data = await File.ReadAllBytesAsync(path);
        Packet_File packet_File = new Packet_File(name, data, guidTarget);
        await SendMessage(tcpClient, PacketTypes.File_Client, packet_File.ToJson().ToPayload(), !NetConfig.debugClient);
    }


    private object block = new object();

    private async void LoginsAll_Save (List<ClientInfo> clientInfos) {
        string path = Dirs.loginsFilePath;
        string s = string.Empty;
        for (int l = 0; l < clientInfos.Count; l++) {
            s += Json.ToJson(clientInfos[l]) + Environment.NewLine;
        }
        await File.WriteAllTextAsync(path, s);
    }
    private async void Login_Save (ClientInfo clientInfo) {
        string path = Dirs.loginsFilePath;
        await File.AppendAllTextAsync(path, Json.ToJson(clientInfo) + Environment.NewLine);
    }


    private async void Room_Save (Room room) {
        Dirs.DirectoryExists(Dirs.roomFolderPath(room.chatGuid.ToString()));
        string guidString = room.chatGuid.ToString();

        RoomMeta meta = new RoomMeta(room);
        File.WriteAllText(Dirs.metaFilePath(guidString), meta.ToJson(pretty: true));

        string s = string.Empty;
        for (int i = 0; i < room.Messages.Count; i++) {
            s += Json.ToJson(room.Messages[i]) + Environment.NewLine;
        }
        await File.WriteAllTextAsync(Dirs.chatFilePath(guidString), s);
    }
    private async void Message_Save (Packet_Message_Server packet_Message_Server) {
        Dirs.DirectoryExists(Dirs.roomsFolderPath);
        string guidString = packet_Message_Server.chatGuid.ToString();
        string path = Dirs.chatFilePath(guidString);
        File.AppendAllText(path, packet_Message_Server.ToJson() + Environment.NewLine);
    }



    internal override void Console_WriteRooms () {
        Console.WriteLine($"Rooms {Rooms.Count}:");
        for (int r = 0; r < Rooms.Count; r++) {
            Console.WriteLine($"[{r}] {Rooms[r].name} ({Rooms[r].chatGuid}): {Rooms[r].Messages.Count}");
        }
    }

}
