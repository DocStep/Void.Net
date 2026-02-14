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

    private readonly Dictionary<string, ClientConnection> clients = new();


    internal async Task Start () {
        Log("Started");
        TcpListener listener = new TcpListener(IPAddress.Loopback, lib.port);
        listener.Start();

        while (true) {
            TcpClient client = await listener.AcceptTcpClientAsync();
            while (true) {
                (int typeI, string payload) = await lib.StreamListenerParser(client.GetStream(), $"{name}: Listener");
                if (payload == null) {
                    client.Close();
                    break; /// Disconnected
                }

                MessageTypes type = (MessageTypes)typeI;
                Log($"Received: ({type}:{payload})");
                switch (type) {
                    case MessageTypes.LogIn:
                        RegisterClient(client, payload);

                        break;
                    case MessageTypes.LogOut:

                        break;
                    case MessageTypes.Chat:
                        await SendToClientAll(type, lib.string_bytes(payload));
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
        foreach (var clientConnectKV in clients) {
            TcpClient client = clientConnectKV.Value.Client;
            if (client.Connected) await SendToClient(client, type, payload);
        }
    }


    private bool RegisterClient (TcpClient client, string payload) {
        if (clients.ContainsKey(payload)) {
            Log("! Already Exists");
            client.Close();
            return false;
        }

        ClientConnection clientConnect = new ClientConnection(client);
        clientConnect.nickname = payload;
        clients.Add(payload, clientConnect);

        Log($"{payload} connected. Total: {clients.Count}");
        return true;
    }
    private async void RegisterClientHandler (TcpClient client) {
        ClientConnection clientConnect = new ClientConnection(client);

        byte[] buffer = new byte[1024];
        (int typeI, string payload) = await lib.StreamListenerParser(clientConnect.Stream, "Register");
        if (payload == null) {
            client.Close();
            return; /// Disconnected
        }

        if (clients.ContainsKey(payload)) {
            /// reject duplicate nickname
            client.Close();
            return;
        }

        clientConnect.nickname = payload;
        clients.Add(payload, clientConnect);

        Log("{payload.Length} Connected");
    }
    void HandleLogin (ClientConnection connection, byte[] payload) {
        string nickname = lib.bytes_string(payload);

        if (clients.ContainsKey(nickname)) {
            connection.Client.Close();
            return;
        }

        connection.nickname = nickname;
        clients.Add(nickname, connection);

        Log("Connected");
    }


    internal void Log (string text) {
        Console.WriteLine(lib.ToLineFormat(name, text));
    }

}
