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
        de_OnExit += ChatHistorySave;
        ChatHistoryLoad();
    }

    internal const string name = "Server";

    internal Action de_OnExit;

    private Dictionary<TcpClient, ClientConnection> Clients = new();
    private List<string> ChatHistory = new List<string>();



    internal async Task Start () {
        Log("Started");
        TcpListener listener = new TcpListener(IPAddress.Loopback, lib.port);
        listener.Start();

        while (true) {
            TcpClient client = await listener.AcceptTcpClientAsync();
            while (true) {
                (int typeI, string s_payload) = await lib.StreamListenerParser(client.GetStream(), $"{name}: Listener");
                if (s_payload == null) {
                    client.Close();
                    break; /// Disconnected
                }

                MessageTypes type = (MessageTypes)typeI;
                Log($"Received: ({type}:{s_payload})");
                switch (type) {
                    case MessageTypes.LogIn:
                        RegisterClient(client, s_payload);

                        break;
                    case MessageTypes.LogOut:

                        break;
                    case MessageTypes.Chat:
                        ClientConnection clientConnection = Clients[client];
                        string s_payloadMessage = lib.nicknameMessage_payloadS(clientConnection.nickname, s_payload);
                        ChatHistory.Add(s_payloadMessage);
                        //string chatLine = lib.nicknameMessage_payloadS(clientConnection.nickname, s_payload);
                        //ChatHistory.Add(chatLine);
                        await SendToClientAll(type, lib.string_bytes(s_payloadMessage));
                        break;
                    default:
                        Log($" ! Unhandled header");
                        break;
                }

                Console.WriteLine();
            }
        }
    }



    internal async Task SendToClient (TcpClient client, MessageTypes type, byte[] payload) {
        if (client == null || !client.Connected) return;

        NetworkStream stream = client.GetStream();
        byte[] packet = new byte[5 + payload.Length];

        packet[0] = (byte)type;
        BitConverter.GetBytes(payload.Length).CopyTo(packet, 1);
        payload.CopyTo(packet, 5);

        await stream.WriteAsync(packet, 0, packet.Length);

        Log($"Send:{packet.Length}");
    }
    internal async Task SendToClientAll (MessageTypes type, byte[] payload) {
        Log($"SendToAll Payload:{payload.Length}");
        foreach (var clientConnectKV in Clients) {
            TcpClient client = clientConnectKV.Value.Client;
            if (client.Connected) await SendToClient(client, type, payload);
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


    const string chatFileFolder = @"/";
    const string chatFileName = "Chat.txt";

    private async void ChatHistorySave () {
        string path = Path.Combine(Directory.GetCurrentDirectory(), chatFileName);
        File.AppendAllLines(path, ChatHistory);
        Log("Chat Saved: " + path);
    }
    private async void ChatHistoryLoad () {
        string path = Path.Combine(Directory.GetCurrentDirectory(), chatFileName);
        if (File.Exists(path)) {
            string[] lines = File.ReadAllLines(path);
            ChatHistory = lines.ToList();
            Log($"Chat History {lines.Length} entries");
        } else {
            Log("No Chat History");
        }
    }


    internal void Log (string text) {
        Console.WriteLine(lib.ToLineFormat(name, text));
    }

}
