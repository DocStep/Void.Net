using System;
using System.Collections.Generic;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Runtime.CompilerServices;
using System.Collections.ObjectModel;

namespace VoidNet;


public class NetClient : NetMember {
    public NetClient () : base(Name) {
        instance = this;

        colorLog = ConsoleColor.DarkGray;
        colorLogInfo = ConsoleColor.Cyan;
        colorLogWarning = ConsoleColor.DarkYellow;
        colorLogError = ConsoleColor.Magenta;

        Config = Config.Init();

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

    public Action<Guid> de_Chat_Message_Received;
    public Action<Packet_ServerMessage_Runtime> de_Chat_ServerMessage;
    public Action<string> de_Server_Message_Status;

    public Action<string> de_File_Server;
    public Action<string> de_File_Server_Finished;
    //new public Action<string, int, int> de_PacketSendProgress;
    //new public Action<string, int, int> de_PacketReadProgress;

    public Action<ClientInfo> de_Server_Client_Connect;
    public Action<ObservableCollection<ClientInfo>> de_Server_Client_Connect_All;
    public Action<int> de_Server_Client_Disconnect;

    public Action de_Connection_Lost;
    public Action de_Close;

    public Action de_Rehost;
    public bool doRehost = true;

    private int queue = -1;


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
        Rooms.Add(room);
        RoomGuids.Add(room.guid);
        RoomNames.Add(room.guid, room.name);
        room.Save();
    }
    public void RoomsReset () {
        Rooms.Clear();
        RoomGuids.Clear();
        RoomNames.Clear();
    }


    public void Reset () {
        UsersReset();
        RoomsReset();

        de_Rehost?.Invoke();
    }




    public async void Start (bool startHandler) {
        LogInfo(NetConfig.message_clientStart(guid));
        if (tcpClient != null) {
            tcpClient.Close();
            tcpClient.Dispose();
        }

        tcpClient = new TcpClient();
        //return;
        if (startHandler)
            _ = HandleClient(tcpClient, debug: NetConfig.consoleClient);

        await TryConnect();
    }

    public async Task<IPEndPoint> Discover (int port) {
        string message;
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

                if (response.StartsWith(DISCOVER_MESSAGE_RESPONSE))
                    return result.RemoteEndPoint;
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




    public async Task TryConnect () {
        if (!await Connect()) {
            if (Config.host)
                await Server.NetServer.Start();
            while (!await Connect()) { }
        }
    }
    public async Task<bool> Connect () {
        LogInfo(NetConfig.message_searchingServer);
        IPEndPoint serverEndPoint = await Discover(NetConfig.portBroadcaster);
        if (serverEndPoint == null) return false;

        if (tcpClient.Connected) {
            Log(NetConfig.message_alreadyConnectedLogin);
            IPEndPoint remote = (IPEndPoint)tcpClient.Client.RemoteEndPoint;
            if (remote.Address == serverEndPoint.Address && remote.Port == serverEndPoint.Port) 
                return true;

            tcpClient.Close();
            tcpClient.Dispose();
            tcpClient = new TcpClient();
        }

        try {
            LogInfo(NetConfig.message_connectingTo(serverEndPoint.Address, NetConfig.port));
            de_Connecting?.Invoke(NetConfig.message_connecting);

            await tcpClient.ConnectAsync(serverEndPoint.Address, NetConfig.port);
            de_Connected?.Invoke(NetConfig.message_connected);
        } catch (Exception ex) {
            LogError(NetConfig.message_connectionFailedFull(ex));
            await Task.Delay(NetConfig.connectionFailedDelay);
            return false;
        }

        return true;
    }


    public async void LoginRequest () {
        Packet_Login_Request packet_Login_ClientRequest = 
            new Packet_Login_Request(NetConfig.version, Config.login, Config.password, Config.host);
        await SendMessage_Shared(tcpClient, PacketTypes.Login_Request, packet_Login_ClientRequest.ToJson().ToPayload());
    }
    public async void ChangePassword () {
        Packet_PasswordChange_Request packet_PasswordChange_Request = new Packet_PasswordChange_Request(Config.login, 
            Config.password, Config.newPassword);
        await SendMessage_Shared(tcpClient, PacketTypes.ChangePassword_Client_Reqiest, packet_PasswordChange_Request.ToJson().ToPayload());
    }

    public void Disconnect () {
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

        Packet_ServerMessage_Runtime message_Runtime = 
            new Packet_ServerMessage_Runtime(NetConfig.message_serverLost, Room.message_roomDefaultGuid);
        de_Chat_ServerMessage?.Invoke(message_Runtime);

        if (Config.doReshost && Config.host) {
            LogInfo(NetConfig.message_rehostQueue(queue));
            if (0 <= queue) {
                Log(NetConfig.message_rehostTry(name));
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

    protected override async Task HandleMessage (TcpClient tcpClient, PacketTypes type, byte[] payload) {
        //if (NetConfig.debugClient) Log($"Received: {type}");
        switch (type) {
            case PacketTypes.Login_Refuse: {
                    //string payloadString = payload.ToPayloadString();
                    Packet_ServerMessage_Status packet_ServerMessage_Status = Json.ToObj<Packet_ServerMessage_Status>(payload);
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
                    //string payloadString = payload.ToPayloadString();
                    List<ClientInfo> clientInfos = Json.ToObj<List<ClientInfo>>(payload);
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
                    //string payloadString = payload.ToPayloadString();
                    List<Room> rooms = Json.ToObj<List<Room>>(payload);
                    RoomsReset();
                    for (int r = 0; r < rooms.Count; r++) {
                        RoomAdd(rooms[r]);
                    }
                    Console.WriteLine($"de_Server_Room_All");
                }
                return;

            case PacketTypes.Sync_Server_Finished: {
                    //string payloadString = payload.ToPayloadString();
                    Packet_Sync_Finished packet_Sync_Finished = Json.ToObj<Packet_Sync_Finished>(payload);
                    queue = packet_Sync_Finished.queue;

                    de_Login_Accepted?.Invoke();
                    LogInfo($"Logged as {Config.login}");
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
                    ClientInfo info = Json.ToObj<ClientInfo>(payload);
                    de_Server_Client_Connect?.Invoke(info);
                    UsersOnline.Add(info);
                }
                return;
            case PacketTypes.Sync_Server_User_Connected_All: {
                    List<ClientInfo> clientsLoggedIn = Json.ToObj<List<ClientInfo>>(payload);
                    UsersOnline.Clear();
                    for (int c = 0; c < clientsLoggedIn.Count; c++) {
                        UsersOnline.Add(clientsLoggedIn[c]);
                    }
                    de_Server_Client_Connect_All?.Invoke(UsersOnline);
                }
                return;
            case PacketTypes.Sync_Server_User_Disconnected: {
                    Packet_ServerMessage_Runtime packet_ServerMessage = 
                        Json.ToObj<Packet_ServerMessage_Runtime>(payload);

                    Guid guid = Guid.Parse(packet_ServerMessage.message);
                    ClientInfo clientInfo = UsersOnline.First(x => x.guid == guid);
                    packet_ServerMessage.message = NetConfig.message_clientDisconnected(clientInfo.name);

                    int idx = UsersOnline.IndexOf(clientInfo);
                    UsersOnline.RemoveAt(idx);
                    de_Server_Client_Disconnect?.Invoke(idx);

                    Room room = Rooms.First(x => x.guid == packet_ServerMessage.roomGuid);
                    room.Messages.Add(packet_ServerMessage);
                }
                return;

            case PacketTypes.ChangePassword_Server_Accept:
                de_PasswordChange_Accepted?.Invoke();
                return;
            case PacketTypes.Server_Message: {
                    //string payloadString = payload.ToPayloadString();
                    Packet_ServerMessage_Runtime packet_ServerMessage = Json.ToObj<Packet_ServerMessage_Runtime>(payload);
                    Room room = Rooms.FirstOrDefault(x => x.guid == packet_ServerMessage.roomGuid);
                    if (room is null) return;

                    Packet_ServerMessage_Runtime chatMessage_Runtime = 
                        new Packet_ServerMessage_Runtime(packet_ServerMessage.message, packet_ServerMessage.roomGuid);
                    room.Messages.Add(chatMessage_Runtime);
                    de_Chat_ServerMessage?.Invoke(chatMessage_Runtime);
                }
                return;
            case PacketTypes.Server_Message_Status: {
                    //string payloadString = payload.ToPayloadString();
                    Packet_ServerMessage_Status packet_ServerMessage_Status = Json.ToObj<Packet_ServerMessage_Status>(payload);
                    de_Server_Message_Status?.Invoke(packet_ServerMessage_Status.message);

                    LogError($"{PacketTypes.Server_Message_Status}");
                }
                return;

            case PacketTypes.Room_Create: {
                    RoomMeta roomMeta = Json.ToObj<RoomMeta>(payload);
                    Room room = new Room(roomMeta);
                    RoomAdd(room);
                }
                return;

            case PacketTypes.Chat_Server: {
                    //string payloadString = payload.ToPayloadString();
                    Packet_Chat_Server packet_Message_Server = Json.ToObj<Packet_Chat_Server>(payload);
                    Room room = Rooms.FirstOrDefault(x => x.guid == packet_Message_Server.roomGuid);
                    if (room == null) return;

                    room.Messages.Add(packet_Message_Server);
                    Message_Save(packet_Message_Server);
                    de_Chat_Server?.Invoke(packet_Message_Server);
                    ClientInfo info = UsersOnline.First(x => x.guid == packet_Message_Server.userGuid);
                    Log(packet_Message_Server.ToDateNameMessage(), NetConfig.console_chat);
                }
                return;
            case PacketTypes.Chat_File: {
                    LogWarning($"Chat_File");
                    Packet.ParseFilePayload(payload, out byte[] payloadMeta, out byte[] payloadFile);
                    Packet_File packet_File = payloadMeta.ToObj<Packet_File>();

                    string folder = Dirs.chatFileFolderPath(packet_File.roomGuid.ToString());
                    Dirs.DirectoryExists(folder);
                    string path = Path.Combine(folder, packet_File.name);
                    //de_File_Server?.Invoke(NetConfig.message_fileDownloading(packet_File.name));
                    //await File.WriteAllBytesAsync(path, Crypt.Decrypt(payloadFile));

                    //await Task.Run(async () => {
                        await File.WriteAllBytesAsync(path, payloadFile);
                    //});
                    
                    LogInfo($"File saved");

                    de_File_Server_Finished?.Invoke(NetConfig.message_downloaded(packet_File.name));

                    Packet_ServerMessage_Runtime packet_ServerMessage =
                        new Packet_ServerMessage_Runtime(NetConfig.message_fileSent(
                            guid_userName(packet_File.userGuid), packet_File.name), packet_File.roomGuid);
                    Room room = Rooms.FirstOrDefault(x => x.guid == packet_ServerMessage.roomGuid);
                    if (room is not null) {
                        room.Messages.Add(packet_ServerMessage);
                    }
                }
                return;

            default: {
                    string payloadString = NetConfig.ToPayloadString(payload);
                    LogWarning(NetConfig.message_unhandledHeader(type, payloadString));
                }

                return;
        }
    }


    public async Task SendMessage_Shared (TcpClient tcpClient, PacketTypes type, byte[] payload) {
        await SendMessage(tcpClient, type, payload, !NetConfig.consoleClient);
    }

    public async Task SendFile_Shared (TcpClient tcpClient, string path, Guid guidTarget, string name = null) {
        if (string.IsNullOrEmpty(name)) name = Path.GetFileName(path);
        Packet_File packet_File = new Packet_File(name, guidTarget);

        //byte[] payloadFile = await File.ReadAllBytesAsync(path);
        byte[] payloadFile = await ReadFileChunked(path);

        await SendFile(tcpClient, packet_File.ToJson().ToPayload(), payloadFile, !NetConfig.consoleClient);
    }

    public async Task<byte[]> ReadFileChunked (string path) {
        using FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);

        long length = fs.Length;
        byte[] result = new byte[length];

        int offset = 0;
        int bytesRead;
        byte[] buffer = new byte[NetConfig.fileChunk];
        int chunkCount = 0;
        while (0 < (bytesRead = await fs.ReadAsync(buffer, 0, buffer.Length))) {
            Buffer.BlockCopy(buffer, 0, result, offset, bytesRead);
            offset += bytesRead;

            Log($"File read chunk: {chunkCount}");
            chunkCount++;
        }
        LogInfo($"File read");

        return result;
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


    
    private async void Message_Save (Packet_Chat_Server packet_Message_Server) {
        Dirs.DirectoryExists(Dirs.roomsFolderPath);
        string guidString = packet_Message_Server.roomGuid.ToString();
        string path = Dirs.chatFilePath(guidString);
        File.AppendAllText(path, packet_Message_Server.ToJson() + Environment.NewLine);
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
