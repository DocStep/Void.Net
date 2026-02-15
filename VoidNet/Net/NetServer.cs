using System;
using System.Collections.Generic;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.IO;

namespace VoidNet;


internal class NetServer : NetMember {
    internal NetServer () : base(nameConsole) {
        lib.ConsoleTitle(name);
        ChatHistoryLoad();
    }

    internal const string nameConsole = "Server";

    internal Action de_OnExit;

    private Dictionary<TcpClient, ClientConnection> Clients = new();
    private List<string> ChatHistorySaved = new List<string>();
    private List<string> ChatHistory = new List<string>();



    internal async Task Start () {
        Log("Started");
        TcpListener listener = new TcpListener(IPAddress.Loopback, lib.port);
        listener.Start();

        while (true) {
            TcpClient client = await listener.AcceptTcpClientAsync();
            _ = HandleClient(client);
        }
    }


    private async Task HandleClient (TcpClient client) {
        try {
            while (true) {
                (int typeI, string s_payload) = 
                    await lib.StreamListenerParser(client.GetStream(), debug: $"[{name}]: Listener");
                if (s_payload == null) {
                    client.Close();
                    break;
                }

                MessageTypes type = (MessageTypes)typeI;
                Log($"Received: ({type}:{s_payload})");
                switch (type) {
                    case MessageTypes.LogIn:
                        RegisterClient(client, s_payload);
                        await SyncClientWithServer(client);
                        break;
                    case MessageTypes.Chat:
                        ClientConnection clientConnection = Clients[client];
                        string message = 
                            lib.nicknameMessage_payloadS(clientConnection.nickname, s_payload);

                        ChatHistory.Add(message);
                        ChatHistorySave(message);

                        await SendMessageToClientAll(type, lib.string_bytes(message));
                        break;
                    case MessageTypes.LogOut:
                        await ClientDisconnect();
                        break;
                }
            }
        } catch (Exception ex) {
            Log("Client error: " + ex.Message);
        }
    }


    internal async Task ClientDisconnect () {
        await SendMessageToClientAll(MessageTypes.LogOut, lib.string_bytes($"Disconneted(1)"));
    } 

    internal async Task SendMessageToClient (TcpClient client, MessageTypes type, byte[] payload, bool silenced = false) {
        if (client == null || !client.Connected) return;

        NetworkStream stream = client.GetStream();
        byte[] packet = new byte[5 + payload.Length];

        packet[0] = (byte)type;
        BitConverter.GetBytes(payload.Length).CopyTo(packet, 1);
        payload.CopyTo(packet, 5);

        await stream.WriteAsync(packet, 0, packet.Length);

        if (!silenced) Log($"Send:{packet.Length}");
    }
    internal async Task SendMessageToClientAll (MessageTypes type, byte[] payload) {
        Log($"SendToAll Payload:{payload.Length}");
        foreach (var clientConnectKV in Clients) {
            TcpClient client = clientConnectKV.Value.Client;
            if (client.Connected) await SendMessageToClient(client, type, payload);
        }
    }


    private TcpClient GetClient (string nickname) {
        TcpClient client = Clients.First(x => x.Value.nickname == nickname).Value.Client;
        return client;
    }
    private bool RegisterClient (TcpClient client, string payload) {
        if (Clients.ContainsKey(client)) {
            Log("! Already Exists");
            client.Close();
            return false;
        }

        ClientConnection clientConnect = new ClientConnection(client);
        clientConnect.nickname = payload;
        Clients.Add(client, clientConnect);

        Log($"{payload} connected. Total: {Clients.Count}");
        return true;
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


    /*protected async void ChatHistorySaveAll () {
        string path = Dirs.chatFilePath;
        File.AppendAllLines(path, ChatHistorySaved);
        Log("Chat Saved: " + path);
    }*/
    private async void ChatHistoryLoad () {
        string path = Dirs.chatFilePath;
        if (File.Exists(path)) {
            string[] lines = File.ReadAllLines(path);
            ChatHistorySaved = lines.ToList();
            ChatHistory.AddRange(ChatHistorySaved);
            Log($"Chat History {lines.Length} entries");
        } else {
            Log("No Chat History");
        }
    }

}
