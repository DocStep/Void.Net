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
    }

    internal const string nameConsole = "Server";
    internal const string nameBroadcasterConsole = "ServerBroadcaster";

    internal Action de_OnExit;

    private Dictionary<TcpClient, ClientConnection> Clients = new();
    private Dictionary<string, string> Logins = new();
    private List<string> ChatHistorySaved = new List<string>();
    private List<string> ChatHistory = new List<string>();



    internal static async Task Start (NetClient client) {
        if (client.tcpClient.Connected) return;

        client.Log($"No {nameConsole}");
        NetServer server = new NetServer();
        //server.de_OnExit += client.main.Exit;

        _ = server.StartEmitter(NetConfig.portBroadcaster);
        _ = server.StartServer();

        return;
    }

    private async Task StartServer () {
        Log($"{nameConsole} Start at {IPAddress.Any}:{NetConfig.port}");

        LoginLoad();
        ChatHistoryLoad();

        TcpListener listener = new TcpListener(IPAddress.Any, NetConfig.port);
        listener.Start();

        while (true) {
            TcpClient client = await listener.AcceptTcpClientAsync();
            _ = HandleClient(client, silenced: false);
        }
    }


    //protected UdpClient udp;
    protected async Task StartEmitter (int port) {
        Log($"{nameBroadcasterConsole} Start at {IPAddress.Any}:{port}");
        UdpClient udp = new UdpClient(port);
        udp.EnableBroadcast = true;

        while (true) {
            UdpReceiveResult result = await udp.ReceiveAsync();
            string msg = Encoding.UTF8.GetString(result.Buffer);

            if (msg == DISCOVER_MESSAGE) {
                string response = $"{DISCOVER_MESSAGE_RESPONSE}|{Environment.MachineName}";
                byte[] data = Encoding.UTF8.GetBytes(response);

                await udp.SendAsync(data, data.Length, result.RemoteEndPoint);
            }
        }
    }




    protected override async void HandleMessage (MessageTypes type, byte[] payload, TcpClient client) {
        string payloadS;
        string[] parts;
        ClientConnection clientConnection;
        Log($"Received: ({type}:{lib.bytes_string(payload)})");
        switch (type) {
            case MessageTypes.LogIn_Reqiest:
                payloadS = lib.bytes_string(payload);
                parts = payloadS.Split(NetConfig.messageSeparator);
                string login = parts[0];
                string password = parts[1];
                if (CanConnectClient(client, login, password)) {
                    ConnectClient(client, login);
                } else {
                    Log($"Login refused: {payloadS}");

                    await SendMessage(client, MessageTypes.LogIn_Refuse, []);
                }
                break;
            case MessageTypes.ChangePassword_Reqiest:
                payloadS = lib.bytes_string(payload);
                parts = payloadS.Split(NetConfig.messageSeparator);
                login = parts[0];
                password = parts[1];
                string newPassword = parts[2];

                if (Logins.TryGetValue(login, out string savedPassword)) {
                    Log($"Registered: {login}");

                    if (savedPassword == password) {
                        Log($"Password change accepted: {payloadS}");

                        Logins[login] = newPassword;
                        LoginsSaveAll();
                        await SendMessage(client, MessageTypes.ChangePassword_Accept, []);
                    } else {
                        Log($"Password change refused: {payloadS}");

                        await SendMessage(client, MessageTypes.ChangePassword_Refuse, []);
                        return;
                    }
                } else {
                    Log($"Not registered: {login}");

                    if (CanAddLogin()) {
                        AddLogin(login, password);
                        ConnectClient(client, login);
                    } else {
                        await SendMessage(client, MessageTypes.LogIn_Refuse, []);
                    }
                    return;

                    bool CanAddLogin () {
                        if (!NetConfig.isValidPassword(password)) return false;
                        if (!NetConfig.isValidPassword(newPassword)) return false;
                        if (password != newPassword) return false;
                        return true;
                    }
                }
                break;
            case MessageTypes.Chat:
                clientConnection = Clients[client];
                Console.WriteLine("send0: " + lib.bytes_string(payload));
                payloadS =
                    lib.nicknameMessage_payloadS(clientConnection.name, lib.bytes_string(payload));
                Console.WriteLine("send1: " + payloadS);

                ChatHistory.Add(payloadS);
                ChatHistorySave(payloadS);
                await SendMessageToAll(MessageTypes.Chat, payloadS);
                break;
            case MessageTypes.LogOut:
                await ClientDisconnect(client);
                break;
            default:
                Log($"! Unhandled header {lib.bytes_string(payload)}");
                break;
        }
    }


    internal async Task SendMessage (TcpClient client, MessageTypes type, byte[] payload, bool silenced = false) {
        if (client == null || !client.Connected) return;

        NetworkStream stream = client.GetStream();
        byte[] packet = new byte[5 + payload.Length];

        packet[0] = (byte)type;
        BitConverter.GetBytes(payload.Length).CopyTo(packet, 1);
        payload.CopyTo(packet, 5);

        await stream.WriteAsync(packet, 0, packet.Length);

        if (!silenced) Log($"Send (length:{packet.Length})");
    }
    internal async Task SendMessageToAll (MessageTypes type, string payloadS) {
        byte[] payload = lib.string_bytes(payloadS);
        Log($"Send to All (length:{payload.Length})");
        foreach (var clientConnectKV in Clients) {
            TcpClient client = clientConnectKV.Value.Client;
            if (client.Connected) await SendMessage(client, type, payload, silenced: true);
        }
    }



    private bool CanConnectClient (TcpClient client, string login, string password) {
        if (!NetConfig.isValidPassword(password)) return false;
        if (Clients.ContainsKey(client)) {
            Log($"? {NetClient.nameConsole} already connected: {login}");
            return false;
        }

        if (Logins.ContainsKey(login)) {
            if (Logins[login] != password) return false;
        } else {
            Log($"? Not registered: {login}");
            return false;
        }

        return true;
    }
    private async void ConnectClient (TcpClient client, string login) {
        ClientConnection clientConnect = new ClientConnection(client);
        clientConnect.name = login;
        Clients.Add(client, clientConnect);

        await SendMessage(client, MessageTypes.LogIn_Accept, []);
        await SyncClientWithServer(client);

        string payloadS = lib.nicknameMessage_payloadS(nameConsole, $"{login} connected");
        await SendMessageToAll(MessageTypes.Chat, payloadS);

        Log($"{payloadS}. Total: {Clients.Count}");
    }

    private TcpClient GetClient (string nickname) {
        TcpClient client = Clients.First(x => x.Value.name == nickname).Value.Client;
        return client;
    }

    private void AddLogin (string login, string password) {
        Logins.Add(login, password);
        LoginSaveAdd(string.Concat(login, NetConfig.messageSeparator, password));
    }



    private async Task ClientDisconnect (TcpClient client) {
        await SendMessage(client, MessageTypes.LogOut, []);
        await SendMessageToAll(MessageTypes.Chat, $"{Clients[client]} disconnected");
    }

    private async Task SendChatHistory (TcpClient client) {
        ClientConnection clientConnect = Clients[client];
        for (int i = 0; i < ChatHistory.Count; i++) {
            //Log($"Send to {clientConnect.nickname}: {ChatHistory[i]}");
            await SendMessage(client, MessageTypes.Chat, lib.string_bytes(ChatHistory[i]), silenced: true);
        }
        await SendMessage(client, MessageTypes.ScrollToEnd, lib.string_bytes(string.Empty));
    }



    private async Task SyncClientWithServer (TcpClient client) {
        await SendChatHistory(client);
        
    }


    private async void ChatHistoryLoad () {
        string path = Dirs.chatFilePath;
        if (File.Exists(path)) {
            string[] lines = File.ReadAllLines(path);
            ChatHistorySaved = lines.ToList();
            ChatHistory.AddRange(ChatHistorySaved);
            Log($"Chat History Loaded: {lines.Length} entries");
        } else {
            Log("No Chat History");
        }
    }
    private async void LoginLoad () {
        string path = Dirs.loginsFilePath;
        if (File.Exists(path)) {
            string[] lines = File.ReadAllLines(path);
            for (int i = 0; i < lines.Length; i++) {
                string[] parts = lines[i].Split(NetConfig.messageSeparator);
                Logins.Add(parts[0], parts[1]);
            }
            Log($"Logins Loaded: {lines.Length} entries");
        } else {
            Log("No Logins");
        }
    }

    private async void LoginsSaveAll () {
        string path = Dirs.loginsFilePath;
        string s = string.Empty;
        foreach (var itemKV in Logins) {
            s += string.Concat(itemKV.Key, NetConfig.messageSeparator, itemKV.Value, Environment.NewLine);
        }
        await File.WriteAllTextAsync(path, s);
    }
    private async void LoginSaveAdd (string text) {
        string path = Dirs.loginsFilePath;
        await File.AppendAllTextAsync(path, text + Environment.NewLine);
    }



}
