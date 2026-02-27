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

        Start(true);
    }

    internal const string nameConsole = "Client";

    internal TcpClient tcpClient;

    internal Action de_Login_Accepted;
    internal Action de_PasswordChange_Accepted;

    internal Action<Packet_Message_Server> de_Chat_Server;
    internal Action<string> de_File_Server;
    internal Action<string> de_File_Server_Finished;
    internal Action<Room> de_Sync_Rooms;

    internal Action<ClientInfo> de_Sync_Login;

    internal Action<string> de_Chat_ServerNotification;
    internal Action<string> de_Server_Message_Status;

    //internal Action de_ScrollDown;
    internal Action de_Disconnected;
    internal Action de_Close;

    internal const int connectAttempts = 5;
    internal const int connectDelay = 100;


    internal List<ChatMessage_RT> ChatMessages_RT = new List<ChatMessage_RT>();

    private int queue = -1;
    internal List<Guid> ChatGuids = new List<Guid>();
    List<Room> Rooms = new List<Room>();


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
        string json = packet_Login_ClientRequest.ToJson();
        await SendMessage_Shared(tcpClient, PacketTypes.Login_Request, json.ToPayload());
    }
    internal async void ChangePassword () {
        Packet_PasswordChange_Request packet_PasswordChange_Request = new Packet_PasswordChange_Request(Config.config_nameV, 
            Config.config_passwordV, Config.config_newPasswordV);
        string json = packet_PasswordChange_Request.ToJson();
        await SendMessage_Shared(tcpClient, PacketTypes.ChangePassword_Client_Reqiest, json.ToPayload());
    }

    internal void Disconnect () {
        tcpClient.Dispose();
    }








    /*protected override async Task HandleClient (TcpClient tcpClient, bool silenced = false) {
        await base.HandleClient(tcpClient, silenced);
        de_Close?.Invoke();
    }*/

    protected override async Task HandleConnectionLost () {
        de_Disconnected?.Invoke();

        tcpClient.Close();
        tcpClient.Dispose();
        tcpClient = new TcpClient();

        de_Chat_ServerNotification?.Invoke($"{Server.NetServer.nameConsole} lost");

        if (NetConfig.doRehost) {
            LogInfo($"{Server.NetServer.nameConsole} Rehost {queue}");
            if (0 <= queue) {
                Log($"Try {Server.NetServer.nameConsole} Rehost {name}");
                await Server.NetServer.Start();
                _ = HandleClient(tcpClient, debug: true);
                await Connect();
                LoginRequest();
            } else {
                de_Close?.Invoke();
            }
        }
    }

    protected override async void HandleMessage (TcpClient tcpClient, PacketTypes type, byte[] payload) {
        //Log($"HandleMessage: {type}:{payloadS}");
        switch (type) {
            case PacketTypes.Login_Refuse: {
                    string payloadString = payload.ToPayloadString();
                    Packet_ServerMessage packet_ServerMessage = Json.ToObj<Packet_ServerMessage>(payloadString);
                    de_Chat_ServerNotification?.Invoke(packet_ServerMessage.message);
                }
                return;

            case PacketTypes.Login_Accept: {
                    List<ClientInfo> logins = await LoginsAll_Load(debug: true);
                    List<Room> roomChats = await RoomAll_Load(NetConfig.debugClient);
                    Packet_Sync_Data packet_Sync_Data = new Packet_Sync_Data(logins, roomChats);

                    Console.WriteLine($"MESSAGE SEND {roomChats[0].Messages.Count}");

                    await SendMessage_Shared(tcpClient, PacketTypes.Sync_Data, packet_Sync_Data.ToJson().ToPayload());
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

                    Console.WriteLine($"messages from server {rooms[0].Messages.Count}");
                    for (int r = 0; r < rooms.Count; r++) {
                        Rooms.Add(rooms[r]);
                        ChatGuids.Add(rooms[r].chatGuid);
                        Room_Save(rooms[r]);
                        de_Sync_Rooms?.Invoke(rooms[r]);
                    }
                }
                return;

            case PacketTypes.Sync_Server_Finished: {
                    string payloadString = payload.ToPayloadString();
                    Packet_Login_Finished packet_Login_ServerFinished = Json.ToObj<Packet_Login_Finished>(payloadString);
                    queue = packet_Login_ServerFinished.queue;
                    de_Login_Accepted?.Invoke();
                    de_Chat_ServerNotification?.Invoke(packet_Login_ServerFinished.message);
                }
                return;

            case PacketTypes.ChangePassword_Server_Accept:
                de_PasswordChange_Accepted?.Invoke();
                return;
            case PacketTypes.Server_Message: {
                    string payloadString = payload.ToPayloadString();
                    Packet_ServerMessage packet_ServerMessage = Json.ToObj<Packet_ServerMessage>(payloadString);
                    de_Chat_ServerNotification?.Invoke(packet_ServerMessage.message);
                }
                return;
            case PacketTypes.Server_Message_Status: {
                    string payloadString = payload.ToPayloadString();
                    Packet_ServerMessage packet_ServerMessage = Json.ToObj<Packet_ServerMessage>(payloadString);
                    de_Server_Message_Status?.Invoke(packet_ServerMessage.message);
                }
                return;


            case PacketTypes.Chat_Server: {
                    string payloadString = payload.ToPayloadString();
                    Packet_Message_Server packet_Message_Server = Json.ToObj<Packet_Message_Server>(payloadString);
                    Message_Save(packet_Message_Server);
                    Console.WriteLine(packet_Message_Server.chatGuid);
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
    internal Guid getChatGuid () {
        return ChatGuids[0];
    }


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
        Packet_File message_F = new Packet_File(name, data, guidTarget);
        await SendMessage(tcpClient, PacketTypes.File_Client, message_F.ToJson(), !NetConfig.debugClient);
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

        RoomMeta meta = new RoomMeta(room.chatGuid);
        meta.MemberGuids = room.MemberGuids;
        File.WriteAllText(Dirs.metaFilePath(guidString), meta.ToJson(pretty: true));

        string s = string.Empty;
        for (int i = 0; i < room.Messages.Count; i++) {
            s += Json.ToJson(room.Messages[i]) + Environment.NewLine;
        }
        Console.WriteLine($"messages save {room.Messages.Count}");
        await File.WriteAllTextAsync(Dirs.chatFilePath(guidString), s);
    }
    private async void Message_Save (Packet_Message_Server packet_Message_Server) {
        Dirs.DirectoryExists(Dirs.roomsFolderPath);
        string guidString = packet_Message_Server.chatGuid.ToString();
        string path = Dirs.chatFilePath(guidString);
        File.AppendAllText(path, packet_Message_Server.ToJson() + Environment.NewLine);
    }

}
