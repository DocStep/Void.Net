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

    internal Action<Message_ChatServer> de_Chat_Server;
    internal Action<string> de_File_Server;
    internal Action<string> de_File_Server_Finished;
    internal Action<List<Message_ChatServer>> de_Sync_Chat_ServerAll;

    internal Action<ClientInfo> de_Sync_Login;

    internal Action<string> de_Chat_ServerNotification;
    internal Action<string> de_Server_Message_Status;

    //internal Action de_ScrollDown;
    internal Action de_Disconnected;
    internal Action de_Close;

    internal const int connectAttempts = 5;
    internal const int connectDelay = 100;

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
        Message_LoginRequest message_LR = new Message_LoginRequest(Config.config_nameV, Config.config_passwordV);
        string json = Json.ToJson(message_LR);
        await SendMessage_Shared(tcpClient, MessageTypes.Login_Request, json);
    }
    internal async void ChangePassword () {
        Message_PasswordChange_Request messagePCR = new Message_PasswordChange_Request(Config.config_nameV, 
            Config.config_passwordV, Config.config_newPasswordV);
        string json = Json.ToJson(messagePCR);
        await SendMessage_Shared(tcpClient, MessageTypes.ChangePassword_Client_Reqiest, json);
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

    protected override async void HandleMessage (TcpClient tcpClient, MessageTypes type, byte[] payload) {
        string payloadS = NetConfig.bytes_string(payload);
        //Log($"HandleMessage: {type}:{payloadS}");
        switch (type) {
            case MessageTypes.Login_Refuse: {
                    Message_ServerMessage message_SM = Json.Json_Obj<Message_ServerMessage>(payloadS);
                    de_Chat_ServerNotification?.Invoke(message_SM.message);
                }
                break;

            case MessageTypes.Login_Accept: {
                    List<ClientInfo> clientInfos = await LoginsAll_Load();
                    await SendMessage_Shared(tcpClient, MessageTypes.Sync_Server_LoginsAll, Json.ToJson(clientInfos));
                    List<Message_ChatServer> chatAll = await ChatAll_Load(NetConfig.debugClient);
                    await SendMessage_Shared(tcpClient, MessageTypes.Sync_Server_ChatAll, Json.ToJson(chatAll));
                }
                break;
            case MessageTypes.Sync_Client_LoginsAll: {
                    List<ClientInfo> clientInfos = Json.Json_Obj<List<ClientInfo>>(payloadS);
                    LoginsAll_Save(clientInfos);
                }
                break;
            case MessageTypes.Sync_Client_ChatAll:
                {
                    List<Message_ChatServer> chatAll = Json.Json_Obj<List<Message_ChatServer>>(payloadS);
                    ChatAll_Save(chatAll);
                    de_Sync_Chat_ServerAll?.Invoke(chatAll);
                }
                break;
            case MessageTypes.Sync_Client_Finished: {
                    de_Login_Accepted?.Invoke();
                    Message_LoginFinished message_LF = Json.Json_Obj<Message_LoginFinished>(payloadS);
                    queue = message_LF.queue;
                }
                break;

            case MessageTypes.ChangePassword_Server_Accept:
                de_PasswordChange_Accepted?.Invoke();
                break;
            case MessageTypes.Server_Message: {
                    Message_ServerMessage message_SM = Json.Json_Obj<Message_ServerMessage>(payloadS);
                    de_Chat_ServerNotification?.Invoke(message_SM.message);
                }
                break;
            case MessageTypes.Server_Message_Status: {
                    Message_ServerMessage message_SM = Json.Json_Obj<Message_ServerMessage>(payloadS);
                    de_Server_Message_Status?.Invoke(message_SM.message);
                }
                break;

            case MessageTypes.Sync_Client_Login: {
                    ClientInfo clientInfo = Json.Json_Obj<ClientInfo>(payloadS);
                    Login_Save(clientInfo);
                    de_Sync_Login?.Invoke(clientInfo);
                }
                break;

            case MessageTypes.Chat_Server: {
                    Message_ChatServer messageCS = Json.Json_Obj<Message_ChatServer>(payloadS);
                    Message_Save(messageCS);
                    de_Chat_Server?.Invoke(messageCS);
                    Log(NetConfig.ToLineFormat(messageCS), NetConfig.namesConsole_Chat);
                }
                break;
            case MessageTypes.File_Server: {
                    Message_File message_F = Json.Json_Obj<Message_File>(payloadS);
                    de_File_Server?.Invoke("Downloading " + message_F.name);
                    Dirs.DirectoryExists(Dirs.filesFolder);
                    string path = Path.Combine(Dirs.filesFolder, message_F.name);
                    await File.WriteAllBytesAsync(path, message_F.payload);
                    de_File_Server_Finished?.Invoke(message_F.name);

                }
                break;
            //case MessageTypes.ScrollToEnd:
            //    de_ScrollDown?.Invoke();
            //    break;

            default:
                LogWarning($"! Unhandled header: {type}:{payloadS}");
                break;
        }
    }



    /*internal async Task SendMessage_Shared (TcpClient tcpClient, MessageTypes type, byte[] payload) {
        await SendMessage(tcpClient, type, payload, !NetConfig.debugClient);
    }*/
    internal async Task SendMessage_Shared (TcpClient tcpClient, MessageTypes type, string payloadS) {
        await SendMessage(tcpClient, type, payloadS, !NetConfig.debugClient);
    }

    internal async Task SendFile_Shared (TcpClient tcpClient, string path, string name = null) {
        if (string.IsNullOrEmpty(name)) name = Path.GetFileName(path);
        byte[] data = await File.ReadAllBytesAsync(path);
        Message_File message_F = new Message_File(name, data);
        await SendMessage(tcpClient, MessageTypes.File_Client, message_F.ToJson(), !NetConfig.debugClient);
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


    private async void ChatAll_Save (List<Message_ChatServer> message_CSA) {
        string path = Dirs.chatFilePath;
        string s = string.Empty;
        for (int i = 0; i < message_CSA.Count; i++) {
            s += Json.ToJson(message_CSA[i]) + Environment.NewLine;
        }
        File.WriteAllText(path, s);
    }
    private async void Message_Save (Message_ChatServer message_CS) {
        string path = Dirs.chatFilePath;
        File.AppendAllText(path, message_CS.ToJson() + Environment.NewLine);
    }

}
