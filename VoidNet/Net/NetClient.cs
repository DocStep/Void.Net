using System;
using System.Collections.Generic;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace VoidNet;


internal class NetClient {
    internal NetClient (string name) {
        this.nickname = name;
    }

    internal TcpClient client;
    //private const string name = "Client";
    private string nickname = "";

    internal Action<string, string> de_MessageReceived;


    internal async Task Connect () {
        client = new TcpClient();
        Log("Connecting");
        await client.ConnectAsync("127.0.0.1", lib.port);
        _ = StartReceiving(client);
        /// LogIn
        await SendMessage(client.GetStream(), MessageTypes.LogIn, nickname);
    }
    internal async Task Disconnect () {
        client.Dispose();
    }


    public async Task StartReceiving (TcpClient client) {
        Log("StartReceiving");
        NetworkStream stream = client.GetStream();

        try {
            while (client.Connected) {
                /// Read header (1 byte type + 4 bytes length)
                byte[] header = await ReadExact(stream, 5);
                MessageTypes type = (MessageTypes)header[0];
                int length = BitConverter.ToInt32(header, 1);

                /// Read payload
                byte[] payload = await ReadExact(stream, length);

                /// Dispatch
                HandleMessage(type, payload);
            }
        } catch (Exception ex) {
            Console.WriteLine("Disconnected or error: " + ex.Message);
        }
    }

    private async Task<byte[]> ReadExact (NetworkStream stream, int size) {
        byte[] buffer = new byte[size];
        int offset = 0;

        while (offset < size) {
            int read = await stream.ReadAsync(buffer, offset, size - offset);
            if (read == 0) throw new Exception("Disconnected");
            if (read == 0) return null;
            offset += read;
        }

        return buffer;
    }

    private void HandleMessage (MessageTypes type, byte[] payload) {
        switch (type) {
            case MessageTypes.Chat:
                string[] parts = lib.payload_nicknameMessage(lib.bytes_string(payload));
                string nickname = parts[0];
                string message = parts[1];

                Log($"{message}", nickname);
                de_MessageReceived?.Invoke(nickname, message);
                break;
            default:
                Log($" ! Unhandled header");
                break;
        }
    }




    internal async static Task SendMessage (NetworkStream stream, MessageTypes type, string message) {
        byte[] payload = lib.string_bytes(message);
        byte[] length = BitConverter.GetBytes(payload.Length); // 4 bytes

        if (!BitConverter.IsLittleEndian)
            Array.Reverse(length); // make sure endian matches

        byte[] packet = new byte[1 + 4 + payload.Length];
        packet[0] = (byte)type; // first byte = type
        Array.Copy(length, 0, packet, 1, 4); // next 4 bytes = length
        Array.Copy(payload, 0, packet, 5, payload.Length); // payload

        await stream.WriteAsync(packet, 0, packet.Length);
    }






    internal void Log (string text, string nickname = null) {
        if (nickname == null) Console.WriteLine(lib.ToLineFormat(this.nickname, text));
        else Console.WriteLine(lib.ToLineFormat(nickname, text));
    }

}
