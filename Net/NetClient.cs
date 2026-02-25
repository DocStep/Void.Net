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
    internal Action<List<Packet_Message_Server>> de_Sync_Chat_ServerAll;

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
        string json = Json.ToJson(packet_Login_ClientRequest);
        await SendMessage_Shared(tcpClient, PacketTypes.Login_Request, json);
    }
    internal async void ChangePassword () {
        Packet_PasswordChange_Request packet_PasswordChange_Request = new Packet_PasswordChange_Request(Config.config_nameV, 
            Config.config_passwordV, Config.config_newPasswordV);
        string json = Json.ToJson(packet_PasswordChange_Request);
        await SendMessage_Shared(tcpClient, PacketTypes.ChangePassword_Client_Reqiest, json);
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
                    string payloadS = NetConfig.bytes_string(payload);
                    Packet_ServerMessage packet_ServerMessage = Json.Json_Obj<Packet_ServerMessage>(payloadS);
                    de_Chat_ServerNotification?.Invoke(packet_ServerMessage.message);
                }
                return;

            case PacketTypes.Login_Accept: {
                    List<ClientInfo> clientInfos = await LoginsAll_Load();
                    await SendMessage_Shared(tcpClient, PacketTypes.Sync_Server_LoginsAll, Json.ToJson(clientInfos));
                    List<Packet_Message_Server> chatAll = await ChatAll_Load(NetConfig.debugClient);
                    await SendMessage_Shared(tcpClient, PacketTypes.Sync_Server_ChatAll, Json.ToJson(chatAll));
                }
                return;
            case PacketTypes.Sync_Client_LoginsAll: {
                    string payloadS = NetConfig.bytes_string(payload);
                    List<ClientInfo> clientInfos = Json.Json_Obj<List<ClientInfo>>(payloadS);
                    LoginsAll_Save(clientInfos);
                }
                return;
            case PacketTypes.Sync_Client_ChatAll: {
                    string payloadS = NetConfig.bytes_string(payload);
                    List<Packet_Message_Server> chatAll = Json.Json_Obj<List<Packet_Message_Server>>(payloadS);
                    ChatAll_Save(chatAll);
                    de_Sync_Chat_ServerAll?.Invoke(chatAll);
                }
                return;
            case PacketTypes.Sync_Client_Finished: {
                    string payloadS = NetConfig.bytes_string(payload);
                    Packet_Login_Finished packet_Login_ServerFinished = Json.Json_Obj<Packet_Login_Finished>(payloadS);
                    queue = packet_Login_ServerFinished.queue;
                    de_Login_Accepted?.Invoke();
                }
                return;

            case PacketTypes.ChangePassword_Server_Accept:
                de_PasswordChange_Accepted?.Invoke();
                return;
            case PacketTypes.Server_Message: {
                    string payloadS = NetConfig.bytes_string(payload);
                    Packet_ServerMessage packet_ServerMessage = Json.Json_Obj<Packet_ServerMessage>(payloadS);
                    de_Chat_ServerNotification?.Invoke(packet_ServerMessage.message);
                }
                return;
            case PacketTypes.Server_Message_Status: {
                    string payloadS = NetConfig.bytes_string(payload);
                    Packet_ServerMessage packet_ServerMessage = Json.Json_Obj<Packet_ServerMessage>(payloadS);
                    de_Server_Message_Status?.Invoke(packet_ServerMessage.message);
                }
                return;

            case PacketTypes.Sync_Client_Login: {
                    string payloadS = NetConfig.bytes_string(payload);
                    ClientInfo clientInfo = Json.Json_Obj<ClientInfo>(payloadS);
                    Login_Save(clientInfo);
                    de_Sync_Login?.Invoke(clientInfo);
                }
                return;

            case PacketTypes.Chat_Server: {
                    string payloadS = NetConfig.bytes_string(payload);
                    Packet_Message_Server packet_Message_Server = Json.Json_Obj<Packet_Message_Server>(payloadS);
                    Message_Save(packet_Message_Server);
                    de_Chat_Server?.Invoke(packet_Message_Server);
                    Log(NetConfig.ToLineFormat(packet_Message_Server), NetConfig.namesConsole_Chat);
                }
                return;
            case PacketTypes.File_Server: {
                    string payloadS = NetConfig.bytes_string(payload);
                    Packet_File packet_File = Json.Json_Obj<Packet_File>(payloadS);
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
                    string payloadS = NetConfig.bytes_string(payload);
                    LogWarning($"! Unhandled header: {type}:{payloadS}");
                }

                return;
        }
    }



    /*internal async Task SendMessage_Shared (TcpClient tcpClient, MessageTypes type, byte[] payload) {
        await SendMessage(tcpClient, type, payload, !NetConfig.debugClient);
    }*/
    internal async Task SendMessage_Shared (TcpClient tcpClient, PacketTypes type, string payloadS) {
        await SendMessage(tcpClient, type, payloadS, !NetConfig.debugClient);
    }

    internal async Task SendFile_Shared (TcpClient tcpClient, string path, string name = null) {
        if (string.IsNullOrEmpty(name)) name = Path.GetFileName(path);
        byte[] data = await File.ReadAllBytesAsync(path);
        Packet_File message_F = new Packet_File(name, data);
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


    private async void ChatAll_Save (List<Packet_Message_Server> message_CSA) {
        string path = Dirs.chatFilePath;
        string s = string.Empty;
        for (int i = 0; i < message_CSA.Count; i++) {
            s += Json.ToJson(message_CSA[i]) + Environment.NewLine;
        }
        File.WriteAllText(path, s);
    }
    private async void Message_Save (Packet_Message_Server message_CS) {
        string path = Dirs.chatFilePath;
        File.AppendAllText(path, message_CS.ToJson() + Environment.NewLine);
    }

}
