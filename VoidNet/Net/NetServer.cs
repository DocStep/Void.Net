using System;
using System.Collections.Generic;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace VoidNet;


internal class NetServer {
    internal NetServer () {

    }

    private const string name = "Server";

    private readonly Dictionary<TcpClient, ClientConnection> Clients = new();
    private readonly List<string> ChatHistory = new List<string>();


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
                        string s_payloadMessage = lib.nicknameMessage_payload(Clients[client].nickname, s_payload);
                        ChatHistory.Add(s_payloadMessage);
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
    /*private async void RegisterClientHandler (TcpClient client) {
        ClientConnection clientConnect = new ClientConnection(client);

        byte[] buffer = new byte[1024];
        (int typeI, string payload) = await lib.StreamListenerParser(clientConnect.Stream, "Register");
        if (payload == null) {
            client.Close();
            return; /// Disconnected
        }

        if (Clients.ContainsKey(client)) {
            /// reject duplicate nickname
            client.Close();
            return;
        }

        clientConnect.nickname = payload;
        Clients.Add(client, clientConnect);

        Log("{payload.Length} Connected");
    }*/
    /*void HandleLogin (ClientConnection connection, byte[] payload) {
        string nickname = lib.bytes_string(payload);

        if (Clients.ContainsKey(nickname)) {
            connection.Client.Close();
            return;
        }

        connection.nickname = nickname;
        Clients.Add(nickname, connection);

        Log("Connected");
    }*/


    internal void Log (string text) {
        Console.WriteLine(lib.ToLineFormat(name, text));
    }

}
