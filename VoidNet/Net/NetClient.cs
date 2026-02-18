using System;
using System.Collections.Generic;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace VoidNet;


internal class NetClient : NetMember {
    internal NetClient () : base(nameConsole) {
        lib.ConsoleTitle(name);

        Start();
    }

    internal const string nameConsole = "Client";

    internal TcpClient tcpClient;

    internal Action de_Login_Accepted;
    internal Action de_Login_Refused;
    internal Action de_PasswordChange_Accepted;
    //internal Action de_PasswordChange_Refused;
    internal Action<string, string> de_MessageReceived;
    internal Action<string> de_TryConnect;
    internal Action de_ScrollDown;
    internal Action de_Close;

    internal const int connectAttempts = 5;
    internal const int connectDelay = 100;


    internal async void Start () {
        tcpClient = new TcpClient();
        if (!await Connect()) {
            await Server.NetServer.Start(this);
            await Connect();
        }
        
        _ = HandleClient(tcpClient, silenced: true);
    }

    internal async Task<bool> Connect () {
        Log($"Searching {Server.NetServer.nameBroadcasterConsole}...");
        IPEndPoint server = await Discover(NetConfig.portBroadcaster, connectAttempts, connectDelay);
        if (server == null) return false;

        try {
            Log($"Connecting to {server}...");
            await tcpClient.ConnectAsync(server.Address, NetConfig.port);
        } catch {
            Log("TCP connect failed");
            return false;
        }

        return true;
    }


    internal async void Login () {
        await SendMessage(tcpClient.GetStream(), MessageTypes.LogIn_Reqiest,
            string.Concat(Config.config_nameV, NetConfig.messageSeparator, Config.config_passwordV));
        //Config.ConfigSave(this);
    }
    internal async void ChangePassword () {
        await SendMessage(tcpClient.GetStream(), MessageTypes.ChangePassword_Reqiest,
            string.Concat(Config.config_nameV, NetConfig.messageSeparator, Config.config_passwordV, 
            NetConfig.messageSeparator, Config.config_newPasswordV));
        //Config.ConfigSave(this);
    }

    internal void Disconnect () {
        tcpClient.Dispose();
    }




    public async Task<IPEndPoint> Discover (int port, int attemptsConnect, int delayMs) {
        using UdpClient udpClient = new UdpClient();
        udpClient.EnableBroadcast = true;

        byte[] data = Encoding.UTF8.GetBytes(DISCOVER_MESSAGE);
        IPEndPoint broadcast = new IPEndPoint(IPAddress.Broadcast, port);

        for (int i = 0; i < attemptsConnect; i++) {
            await udpClient.SendAsync(data, data.Length, broadcast);
            var receiveTask = udpClient.ReceiveAsync();
            var delayTask = Task.Delay(delayMs);

            var completed = await Task.WhenAny(receiveTask, delayTask);
            if (completed == receiveTask) {
                UdpReceiveResult result = receiveTask.Result;
                string response = Encoding.UTF8.GetString(result.Buffer);

                if (response.StartsWith(DISCOVER_MESSAGE_RESPONSE))
                    return result.RemoteEndPoint;
            }

            Log($"Waiting for {Server.NetServer.nameConsole}...{i+1}");
            /// Small spacing between attempts (optional but cleaner)
            //await Task.Delay(10);
        }

        Log($"No {Server.NetServer.nameBroadcasterConsole}...");
        return null;
    }





    protected override async Task HandleClient (TcpClient tcpClient, bool silenced = false) {
        await base.HandleClient(tcpClient, silenced);
        de_Close?.Invoke();
    }


    protected override async void HandleMessage (MessageTypes type, byte[] payload, TcpClient tcpClient = null) {
        string payloadS;
        string[] parts;
        string message;
        switch (type) {
            case MessageTypes.LogIn_Accept:
                de_Login_Accepted?.Invoke();
                break;
            case MessageTypes.LogIn_Refuse:
                de_Login_Refused?.Invoke();
                break;
            case MessageTypes.ChangePassword_Accept:
                de_PasswordChange_Accepted?.Invoke();
                break;
            case MessageTypes.Chat:
                payloadS = lib.bytes_string(payload);
                parts = NetConfig.payloadS_nicknameMessage(payloadS);
                string nickname = parts[0];
                message = parts[1];

                de_MessageReceived?.Invoke(nickname, message);
                Log(lib.ToLineFormat(nickname, message), "Chat");
                break;
            case MessageTypes.ScrollToEnd:
                de_ScrollDown?.Invoke();
                break;
            default:
                Log($"! Unhandled header {lib.bytes_string(payload)}");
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



}
