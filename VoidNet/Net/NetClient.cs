using System;
using System.Collections.Generic;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace VoidNet;


internal class NetClient : NetMember {
    internal NetClient (string name) : base(nameConsole) {
        lib.ConsoleTitle(name);
        nickname = name;
    }

    internal TcpClient client;
    internal const string nameConsole = "Client";
    internal string nickname = string.Empty;

    internal Action<string, string> de_MessageReceived;
    internal Action<string> de_TryConnect;
    internal Action de_ScrollDown;
    internal Action de_Close;

    internal const int attempts = 5;


    internal async Task Connect () {
        client = new TcpClient();
        Log("Connecting");
        await client.ConnectAsync("127.0.0.1", lib.port);
        _ = StartReceiving(client);
        /// LogIn
        await SendMessage(client.GetStream(), MessageTypes.LogIn, nickname);
    }
    internal void Disconnect () {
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
            Log($"{NetServer.nameConsole} Disconnected or error: {ex.Message}");
        }
        Log("ReceivingEnded");
        de_Close?.Invoke();
    }

    private async Task<byte[]> ReadExact (NetworkStream stream, int size) {
        byte[] buffer = new byte[size];
        int offset = 0;

        while (offset < size) {
            int read = await stream.ReadAsync(buffer, offset, size - offset);
            if (read == 0) throw new Exception("Disconnected");
            //if (read == 0) return null;
            offset += read;
        }

        return buffer;
    }

    private void HandleMessage (MessageTypes type, byte[] payload) {
        string[] parts;
        string message;
        switch (type) {
            case MessageTypes.Chat:
                parts = lib.payloadS_nicknameMessage(lib.bytes_string(payload));
                string nickname = parts[0];
                message = parts[1];

                Log(message, "[Chat] " + nickname);
                de_MessageReceived?.Invoke(nickname, message);
                break;
            case MessageTypes.ScrollToEnd:
                de_ScrollDown?.Invoke();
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



    internal const string configFileFolder = @"/";
    internal const string configFileName = "config.cfg";

    internal const string config_name = "name";


    internal static string ConfigLoad () {
        string path = Path.Combine(Directory.GetCurrentDirectory(), configFileName);
        if (File.Exists(path)) {
            string[] lines = File.ReadAllLines(path);
            if (!string.IsNullOrEmpty(lines[0])) return lines[0].Split(":")[1];
            Console.WriteLine($"Config Loaded");
        } else {
            Console.WriteLine($"No Config");
        }
        return null;
    }
    internal void ConfigSave (string name) {
        string path = Path.Combine(Directory.GetCurrentDirectory(), configFileName);
        File.WriteAllText(path, $"{config_name}:{name}");
        Log($"Config Saved");
    }


    internal override void Log (string text, string nickname = null) {
        if (nickname == null) Console.WriteLine(lib.ToLineFormat($"[{name}]", text));
        else Console.WriteLine(lib.ToLineFormat(nickname, text));
    }

}
