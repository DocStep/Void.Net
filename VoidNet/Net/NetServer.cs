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

    private Dictionary<TcpClient, ClientInfo> ClientsConnected = new Dictionary<TcpClient, ClientInfo>();
    private List<ClientInfo> ClientLogins = new List<ClientInfo>();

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
        ClientInfo clientInfo;
        //Log($"Received: {type}:{lib.bytes_string(payload)}");
        LogInfo($"Received: {type}:{lib.bytes_string(payload)}");
        switch (type) {
            case MessageTypes.Login_Request:
                Message_LoginRequest message_LRq = 
                    Json.Json_Obj<Message_LoginRequest>(payloadS);

                clientInfo = ClientLogins.FirstOrDefault(x => x.login == message_LRq.login);
                LoginCodes loginCodes = CanConnectClient(tcpClient, message_LRq.login, message_LRq.password, clientInfo);
                Message_ServerMessage message_SM = null;
                switch (loginCodes) {
                    case LoginCodes.Accepted:
                        ConnectClient(tcpClient, clientInfo);
                        return;

                    case LoginCodes.WrongPassword:
                        message_SM = new Message_ServerMessage("Wrong password");
                        break;
                    case LoginCodes.NotRegistered:
                        message_SM = new Message_ServerMessage("Not registered");
                        break;
                    case LoginCodes.AlreadyConnected:
                        message_SM = new Message_ServerMessage("Already connected");
                        break;
                    case LoginCodes.InvalidPassword:
                        message_SM = new Message_ServerMessage("Invalid password");
                        break;
                    default:
                        message_SM = new Message_ServerMessage("Refused");
                        break;
                }
                LogWarning($"? {message_SM.message}");
                await SendMessage(tcpClient, MessageTypes.Login_Refuse, message_SM.ToJson());
                break;
            case MessageTypes.ChangePassword_Reqiest:
                Message_PasswordChange_Request message_PCR = 
                    Json.Json_Obj<Message_PasswordChange_Request>(payloadS);

                clientInfo = ClientLogins.FirstOrDefault(x => x.login == message_PCR.login);
                if (clientInfo != null) {
                    Log($"Registered: {message_PCR.login}");

                    if (clientInfo.password == message_PCR.password) {
                        clientInfo.password = message_PCR.newPassword;
                        LoginsSaveAll();
                        LogInfo($"Password change accepted for: {clientInfo.login}");
                        await SendMessage(tcpClient, MessageTypes.ChangePassword_Accept, []);
                    } else {
                        LogWarning($"Password change refused: {payloadS}");
                        message_SM = new Message_ServerMessage("Password change refused");
                        await SendMessage(tcpClient, MessageTypes.ServerMessage, message_SM.ToJson());
                        return;
                    }
                } else {
                    Log($"Not registered: {message_PCR.login}");

                    if (CanAddLogin()) {
                        clientInfo = AddLogin(message_PCR.login, message_PCR.password);
                        ConnectClient(tcpClient, clientInfo);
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
                clientInfo = ClientsConnected[tcpClient];
                Message_ChatServer messageCS = new Message_ChatServer(clientInfo.login, messageCC.message);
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
        foreach (var clientConnectKV in ClientsConnected) {
            TcpClient client = clientConnectKV.Key;
            if (client.Connected) await SendMessage(client, type, payloadS, silenced: true);
        }
    }



    private LoginCodes CanConnectClient (TcpClient tcpClient, string login, string password, ClientInfo clientInfo) {
        if (!NetConfig.isValidPassword(password)) return LoginCodes.InvalidPassword;

        /*if (Clients.ContainsKey(tcpClient)) {
            Log($"? {NetClient.nameConsole} already connected: {login}");
            return LoginCodes.AlreadyConnected;
        }*/

        if (clientInfo != null) {
            /// Registered
            ClientInfo clientConnectedInfo = ClientsConnected.FirstOrDefault(x => x.Value.login == login).Value;
            if (clientConnectedInfo != null)
                return LoginCodes.AlreadyConnected;
            if (clientInfo.password != password) 
                return LoginCodes.WrongPassword;
        } else {
            /// Not registered
            return LoginCodes.NotRegistered;
        }

        return LoginCodes.Accepted;
    }
    private async void ConnectClient (TcpClient tcpClient, ClientInfo clientConnect) {
        ClientsConnected.Add(tcpClient, clientConnect);

        int queue = ClientsConnected.Count-1;
        queue = queue <= NetConfig.queue ? queue : -1;
        Message_LoginAccept messageLA = new Message_LoginAccept(queue);
        string jsonLA = messageLA.ToJson();
        await SendMessage(tcpClient, MessageTypes.Login_Accept, jsonLA);
        await SyncClientWithServer(tcpClient);

        string payloadS = NetConfig.message_clinetConnected(clientConnect.login);

        Message_ChatServer messageCS = new Message_ChatServer(nameConsole, payloadS);
        string jsonCS = Json.ToJson(messageCS);
        await SendMessageToAll(MessageTypes.ChatServer, jsonCS);

        string s = string.Empty;
        foreach (var item in ClientsConnected) {
            s += " " + item.Value.login;
        }
        LogWarning($"{payloadS}. Total ({ClientsConnected.Count}):{s}");
    }

    private TcpClient GetClient (string login) {
        TcpClient client = ClientsConnected.First(x => x.Value.login == login).Key;
        return client;
    }

    private ClientInfo AddLogin (string login, string password) {
        ClientInfo clientInfo = new ClientInfo(login, password);
        ClientLogins.Add(clientInfo);
        LoginSaveAdd(clientInfo);
        return clientInfo;
    }


    private async Task SyncClientWithServer (TcpClient client) {
        await SendChatHistory(client);

    }

    private async Task SendChatHistory (TcpClient tcpClient) {
        ClientInfo clientConnect = ClientsConnected[tcpClient];
        //Log($"Send {NetConfig.namesConsole_Chat} to {clientConnect.name}");
        for (int i = 0; i < ChatHistory.Count; i++) {
            string json = ChatHistory[i].ToJson();
            await SendMessage(tcpClient, MessageTypes.ChatServer, json, silenced: true);
        }
        await SendMessage(tcpClient, MessageTypes.ScrollToEnd, []);
    }





    private async Task ClientDisconnect (TcpClient tcpClient) {
        ClientsConnected.Remove(tcpClient);

        await SendMessage(tcpClient, MessageTypes.LogOut, []);

        string payloadS = NetConfig.message_clientDisconnect(ClientsConnected[tcpClient].login);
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
                ClientLogins.Add(clientInfo);
            }
            LogInfo($"Logins Loaded: {lines.Length} entries");
        } else {
            LogInfo("No Logins");
        }
    }

    private async void LoginsSaveAll () {
        string path = Dirs.loginsFilePath;
        string s = string.Empty;
        for (int l = 0; l < ClientLogins.Count; l++) {
            s += Json.ToJson(ClientLogins[l]) + Environment.NewLine;
        }
        await File.WriteAllTextAsync(path, s);
    }
    private async void LoginSaveAdd (ClientInfo clientInfo) {
        string path = Dirs.loginsFilePath;
        string json = Json.ToJson(clientInfo);
        await File.AppendAllTextAsync(path, json + Environment.NewLine);
    }

}
