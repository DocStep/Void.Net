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
    private List<string> ChatHistorySaved = new List<string>();
    private List<string> ChatHistory = new List<string>();



    internal static async Task Start (NetClient client) {
        if (client.tcpClient.Connected) return;

        client.Log($"No {nameConsole}");
        NetServer server = new NetServer();
        //server.de_OnExit += client.main.Exit;

        _ = server.StartEmitter(lib.portBroadcaster);
        _ = server.StartServer();

        return;
    }

    private async Task StartServer () {
        Log($"{nameConsole} Start at {IPAddress.Any}:{lib.port}");

        ChatHistoryLoad();

        TcpListener listener = new TcpListener(IPAddress.Any, lib.port);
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
        Log($"Received: ({type}:{lib.bytes_string(payload)})");
        switch (type) {
            case MessageTypes.LogIn:
                ConnectClient(client, lib.bytes_string(payload));
                await SyncClientWithServer(client);
                payloadS = lib.nicknameMessage_payloadS(nameConsole, $"{lib.bytes_string(payload)} connected");
                await SendMessageToAll(MessageTypes.Chat, payloadS);
                break;
            case MessageTypes.Chat:
                ClientConnection clientConnection = Clients[client];
                payloadS =
                    lib.nicknameMessage_payloadS(clientConnection.nickname, lib.bytes_string(payload));

                ChatHistory.Add(payloadS);
                ChatHistorySave(payloadS);

                await SendMessageToAll(type, payloadS);
                break;
            case MessageTypes.LogOut:
                await ClientDisconnect();
                break;
            default:
                Log($"! Unhandled header");
                break;
        }
    }


    internal async Task SendMessageToClient (TcpClient client, MessageTypes type, byte[] payload, bool silenced = false) {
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
            if (client.Connected) await SendMessageToClient(client, type, payload, silenced: true);
        }
    }


    private bool ConnectClient (TcpClient client, string payloadS) {
        if (Clients.ContainsKey(client)) {
            Log("! Already exists");
            client.Close();
            return false;
        }

        ClientConnection clientConnect = new ClientConnection(client);
        clientConnect.nickname = payloadS;
        Clients.Add(client, clientConnect);

        Log($"{payloadS} connected. Total: {Clients.Count}");
        return true;
    }
    private TcpClient GetClient (string nickname) {
        TcpClient client = Clients.First(x => x.Value.nickname == nickname).Value.Client;
        return client;
    }

    private async Task ClientDisconnect () {
        await SendMessageToAll(MessageTypes.LogOut, $"ClientDisconnected");
    }

    private async Task SendChatHistory (TcpClient client) {
        ClientConnection clientConnect = Clients[client];
        for (int i = 0; i < ChatHistory.Count; i++) {
            //Log($"Send to {clientConnect.nickname}: {ChatHistory[i]}");
            await SendMessageToClient(client, MessageTypes.Chat, lib.string_bytes(ChatHistory[i]), silenced: true);
        }
        await SendMessageToClient(client, MessageTypes.ScrollToEnd, lib.string_bytes(string.Empty));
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

}
