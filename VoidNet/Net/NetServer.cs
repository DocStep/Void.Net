using System;
using System.Collections.Generic;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.IO;

namespace VoidNet.Server;


internal class NetServer : NetMember {
    internal NetServer () : base(nameConsole) {
        lib.ConsoleTitle(name);
        //ChatHistoryLoad();
        id = new Random().Next(int.MaxValue);
    }

    private int id;
    internal const string nameConsole = "Server";
    internal const string nameBroadcasterConsole = "ServerBroadcaster";

    internal Action de_OnExit;

    private Dictionary<TcpClient, ClientConnection> Clients = new();
    //private Dictionary<string, string> Logins = new();
    private List<ClientInfo> Logins = new List<ClientInfo>();
    private List<Message_ChatServer> ChatHistorySaved = new List<Message_ChatServer>();
    private List<Message_ChatServer> ChatHistory = new List<Message_ChatServer>();



    internal static async Task Start () {
        NetServer server = new NetServer();
        _ = server.StartBroadcaster(NetConfig.portBroadcaster);
        _ = server.StartServer();
        return;
    }

    private async Task StartServer () {
        LogInfo($"Start {nameConsole}({id}) at {IPAddress.Any}:{NetConfig.port}");

        LoginLoad();
        ChatHistoryLoad();

        TcpListener tcpListener = new TcpListener(IPAddress.Any, NetConfig.port);
        tcpListener.Start();

        //_ = debug();
        while (true) {
            TcpClient tcpClient = await tcpListener.AcceptTcpClientAsync();
            _ = HandleClient(tcpClient, silenced: false);
        }
    }

    protected async Task debug () {
        while (true) {
            await Task.Delay(1000);
            Log($"id: {id}");
        }
    }

    protected override async Task HandleClient (TcpClient tcpClient, bool silenced = false) {
        await base.HandleClient(tcpClient, silenced);
        await ClientDisconnect(tcpClient);
    }


    //protected UdpClient udp;
    protected async Task StartBroadcaster (int port) {
        LogInfo($"Start {nameBroadcasterConsole} at {IPAddress.Any}:{port}");
        UdpClient udpClient = new UdpClient(port);
        udpClient.EnableBroadcast = true;

        while (true) {
            UdpReceiveResult result = await udpClient.ReceiveAsync();
            string msg = Encoding.UTF8.GetString(result.Buffer);

            if (msg == DISCOVER_MESSAGE) {
                string response = $"{DISCOVER_MESSAGE_RESPONSE}|{Environment.MachineName}";
                byte[] data = Encoding.UTF8.GetBytes(response);

                await udpClient.SendAsync(data, data.Length, result.RemoteEndPoint);
            }
        }
    }




    protected override async void HandleMessage (TcpClient tcpClient, MessageTypes type, byte[] payload) {
        string payloadS = lib.bytes_string(payload);
        ClientConnection clientConnection;
        //Log($"Received: {type}:{lib.bytes_string(payload)}");
        LogInfo($"Received: {type}:{lib.bytes_string(payload)}");
        switch (type) {
            case MessageTypes.Login_Request:
                Message_LoginRequest message_LR = 
                    Json.Json_Obj<Message_LoginRequest>(payloadS);

                LoginCodes loginCodes = CanConnectClient(tcpClient, message_LR.login, message_LR.password);
                Message_LoginRefuse message_LRs = null;
                switch (loginCodes) {
                    case LoginCodes.Accepted:
                        ConnectClient(tcpClient, message_LR.login);
                        return;

                    case LoginCodes.WrongPassword:
                        message_LRs = new Message_LoginRefuse("Wrong password");
                        break;
                    case LoginCodes.NotRegistered:
                        message_LRs = new Message_LoginRefuse("Not registered");
                        break;
                    case LoginCodes.AlreadyConnected:
                        message_LRs = new Message_LoginRefuse("Already connected");
                        break;
                    default:
                        message_LRs = new Message_LoginRefuse("Refused");
                        break;
                }
                LogWarning($"? {message_LRs.message}");
                await SendMessage(tcpClient, MessageTypes.Login_Refuse, message_LRs.ToJson());
                break;
            case MessageTypes.ChangePassword_Reqiest:
                Message_PasswordChange_Request message_PCR = 
                    Json.Json_Obj<Message_PasswordChange_Request>(payloadS);

                ClientInfo clientInfo = Logins.FirstOrDefault(x => x.login == message_PCR.login);
                if (clientInfo != null) {
                    Log($"Registered: {message_PCR.login}");

                    if (clientInfo.password == message_PCR.password) {
                        clientInfo.password = message_PCR.newPassword;
                        LoginsSaveAll();
                        LogInfo($"Password change accepted for: {clientInfo.login}");
                        await SendMessage(tcpClient, MessageTypes.ChangePassword_Accept, []);
                    } else {
                        LogWarning($"Password change refused: {payloadS}");
                        message_LRs = new Message_LoginRefuse("Password change refused");
                        await SendMessage(tcpClient, MessageTypes.ServerMessage, message_LRs.ToJson());
                        return;
                    }
                } else {
                    Log($"Not registered: {message_PCR.login}");

                    if (CanAddLogin()) {
                        AddLogin(message_PCR.login, message_PCR.password);
                        ConnectClient(tcpClient, message_PCR.login);
                    } else {
                        await SendMessage(tcpClient, MessageTypes.Login_Refuse, []);
                    }
                    return;

                    bool CanAddLogin () {
                        if (!NetConfig.isValidPassword(message_PCR.password)) return false;
                        if (!NetConfig.isValidPassword(message_PCR.newPassword)) return false;
                        if (message_PCR.password != message_PCR.newPassword) return false;
                        return true;
                    }
                }
                break;
            case MessageTypes.ChatClient:
                Message_ChatClient messageCC = new Message_ChatClient(payloadS);
                clientConnection = Clients[tcpClient];
                Message_ChatServer messageCS = new Message_ChatServer(clientConnection.name, messageCC.message);
                ChatHistoryAdd(messageCS);

                string json = messageCS.ToJson();
                await SendMessageToAll(MessageTypes.ChatServer, json);
                break;
            case MessageTypes.LogOut:
                await ClientDisconnect(tcpClient);
                break;
            default:
                LogWarning($"! Unhandled header: {type}:{payload}");
                break;
        }
    }


    internal async Task SendMessage (TcpClient tcpClient, MessageTypes type, string payloadS, bool silenced = false) {
        if (!silenced) Log($"Send: {payloadS}");
        await SendMessage(tcpClient, type, lib.string_bytes(payloadS), silenced);
    }
    internal async Task SendMessage (TcpClient tcpClient, MessageTypes type, byte[] payload, bool silenced = false) {
        if (tcpClient == null || !tcpClient.Connected) return;

        NetworkStream stream = tcpClient.GetStream();
        byte[] packet = new byte[NetConfig.headerSize + payload.Length];

        packet[0] = (byte)type;
        BitConverter.GetBytes(payload.Length).CopyTo(packet, 1);
        payload.CopyTo(packet, NetConfig.headerSize);

        await stream.WriteAsync(packet, 0, packet.Length);

        //if (!silenced) Log($"Send: {packet.Length}");
    }
    internal async Task SendMessageToAll (MessageTypes type, string payloadS) {
        Log($"Send to All: {payloadS}");
        foreach (var clientConnectKV in Clients) {
            TcpClient client = clientConnectKV.Value.Client;
            if (client.Connected) await SendMessage(client, type, payloadS, silenced: true);
        }
    }



    private LoginCodes CanConnectClient (TcpClient tcpClient, string login, string password) {
        if (!NetConfig.isValidPassword(password)) return LoginCodes.WrongPassword;
        if (Clients.ContainsKey(tcpClient)) {
            Log($"? {NetClient.nameConsole} already connected: {login}");
            return LoginCodes.AlreadyConnected;
        }

        ClientInfo clientInfo = Logins.FirstOrDefault(x => x.login == login);
        if (clientInfo != null) {
            if (clientInfo.password != password) 
                return LoginCodes.WrongPassword;
        } else {
            return LoginCodes.NotRegistered;
        }

        return LoginCodes.Accepted;
    }
    private async void ConnectClient (TcpClient tcpClient, string login) {
        ClientConnection clientConnect = new ClientConnection(tcpClient);
        clientConnect.name = login;
        Clients.Add(tcpClient, clientConnect);

        int queue = Clients.Count-1;
        queue = queue <= NetConfig.queue ? queue : -1;
        Message_LoginAccept messageLA = new Message_LoginAccept(queue);
        string jsonLA = messageLA.ToJson();
        await SendMessage(tcpClient, MessageTypes.Login_Accept, jsonLA);
        await SyncClientWithServer(tcpClient);

        string payloadS = NetConfig.message_clinetConnected(login);

        Message_ChatServer messageCS = new Message_ChatServer(nameConsole, payloadS);
        string jsonCS = Json.ToJson(messageCS);
        await SendMessageToAll(MessageTypes.ChatServer, jsonCS);

        string s = string.Empty;
        foreach (var item in Clients) {
            s += " " + item.Value.name;
        }
        LogWarning($"{payloadS}. Total ({Clients.Count}):{s}");
    }

    private TcpClient GetClient (string nickname) {
        TcpClient client = Clients.First(x => x.Value.name == nickname).Value.Client;
        return client;
    }

    private void AddLogin (string login, string password) {
        ClientInfo clientInfo = new ClientInfo(login, password);
        Logins.Add(clientInfo);
        LoginSaveAdd(clientInfo);
    }


    private async Task SyncClientWithServer (TcpClient client) {
        await SendChatHistory(client);

    }

    private async Task SendChatHistory (TcpClient tcpClient) {
        ClientConnection clientConnect = Clients[tcpClient];
        //Log($"Send {NetConfig.namesConsole_Chat} to {clientConnect.name}");
        for (int i = 0; i < ChatHistory.Count; i++) {
            string json = ChatHistory[i].ToJson();
            await SendMessage(tcpClient, MessageTypes.ChatServer, json, silenced: true);
        }
        await SendMessage(tcpClient, MessageTypes.ScrollToEnd, []);
    }





    private async Task ClientDisconnect (TcpClient tcpClient) {
        Clients.Remove(tcpClient);

        await SendMessage(tcpClient, MessageTypes.LogOut, []);

        string payloadS = NetConfig.message_clientDisconnect(Clients[tcpClient].name);
        Message_ChatServer messageCS = new Message_ChatServer(nameConsole, payloadS);
        string json = Json.ToJson(messageCS);
        await SendMessageToAll(MessageTypes.ChatServer, json);
    }




    protected async void ChatHistoryAdd (Message_ChatServer messageCS) {
        string line = NetConfig.nameMessage_line(messageCS.name, messageCS.message);
        ChatHistory.Add(messageCS);
        ChatHistoryAddSave(messageCS);
    }



    private async void ChatHistoryLoad () {
        string path = Dirs.chatFilePath;
        if (File.Exists(path)) {
            string[] lines = File.ReadAllLines(path);
            for (int i = 0; i < lines.Length; i++) {
                string json = lines[i];
                Message_ChatServer messageCS = Json.Get_Message_ChatServer(json);
                ChatHistorySaved.Add(messageCS);
            }
            ChatHistory.AddRange(ChatHistorySaved);
            LogInfo($"Chat History Loaded: {lines.Length} entries");
        } else {
            LogInfo("No Chat History");
        }
    }
    private async void LoginLoad () {
        string path = Dirs.loginsFilePath;
        if (File.Exists(path)) {
            string[] lines = File.ReadAllLines(path);
            for (int i = 0; i < lines.Length; i++) {
                ClientInfo clientInfo = Json.Get_ClientInfo(lines[i]);
                Logins.Add(clientInfo);
            }
            LogInfo($"Logins Loaded: {lines.Length} entries");
        } else {
            LogInfo("No Logins");
        }
    }

    private async void LoginsSaveAll () {
        string path = Dirs.loginsFilePath;
        string s = string.Empty;
        for (int l = 0; l < Logins.Count; l++) {
            s += Json.ToJson(Logins[l]) + Environment.NewLine;
        }
        await File.WriteAllTextAsync(path, s);
    }
    private async void LoginSaveAdd (ClientInfo clientInfo) {
        string path = Dirs.loginsFilePath;
        string json = Json.ToJson(clientInfo);
        await File.AppendAllTextAsync(path, json + Environment.NewLine);
    }

}
