using System;
using System.Collections.Generic;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.IO;

namespace VoidNet;


internal class NetServer {
    internal NetServer () {
        //de_OnExit += ChatHistorySaveAll;
        ChatHistoryLoad();
    }

    internal const string name = "Server";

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
            while (true) {
                (int typeI, string s_payload) = await lib.StreamListenerParser(client.GetStream(), $"[{name}]: Listener");
                if (s_payload == null) {
                    client.Close();
                    break; /// Disconnected
                }

                MessageTypes type = (MessageTypes)typeI;
                Log($"Received: ({type}:{s_payload})");
                switch (type) {
                    case MessageTypes.LogIn:
                        RegisterClient(client, s_payload);
                        await SendChatHistory(client);
                        break;
                    case MessageTypes.LogOut:

                        break;
                    case MessageTypes.Chat:
                        ClientConnection clientConnection = Clients[client];
                        string s_payloadMessage = lib.nicknameMessage_payloadS(clientConnection.nickname, s_payload);
                        ChatHistory.Add(s_payloadMessage);
                        _ = ChatHistorySave(s_payloadMessage);
                        //string chatLine = lib.nicknameMessage_payloadS(clientConnection.nickname, s_payload);
                        //ChatHistory.Add(chatLine);
                        await SendMessageToClientAll(type, lib.string_bytes(s_payloadMessage));
                        break;
                    default:
                        Log($" ! Unhandled header");
                        break;
                }

                Console.WriteLine();
            }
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
    }



    const string chatFileFolder = @"/";
    const string chatFileName = "ChatHistory.txt";

    private object block = new object();
    private async Task ChatHistorySave (string text) {
        //lock (block) {
        string path = Path.Combine(Directory.GetCurrentDirectory(), chatFileName);
        File.AppendAllText(path, text + Environment.NewLine);
        //Log("Chat Saved: " + path);
        //}
    }
    private async void ChatHistorySaveAll () {
        string path = Path.Combine(Directory.GetCurrentDirectory(), chatFileName);
        File.AppendAllLines(path, ChatHistorySaved);
        Log("Chat Saved: " + path);
    }
    private async void ChatHistoryLoad () {
        string path = Path.Combine(Directory.GetCurrentDirectory(), chatFileName);
        if (File.Exists(path)) {
            string[] lines = File.ReadAllLines(path);
            ChatHistorySaved = lines.ToList();
            ChatHistory.AddRange(ChatHistorySaved);
            Log($"Chat History {lines.Length} entries");
        } else {
            Log("No Chat History");
        }
    }


    internal static void Log (string text) {
        Console.WriteLine(lib.ToLineFormat($"[{name}]", text));
    }

}
