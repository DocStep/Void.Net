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
    internal Action<Message_ChatServer> de_ChatServerReceived;
    internal Action<string> de_ServerMessageReceived;
    internal Action de_ScrollDown;
    internal Action de_Close;

    internal const int connectAttempts = 5;
    internal const int connectDelay = 100;


    internal async void Start () {
        tcpClient = new TcpClient();
        if (!await Connect()) {
            LogInfo($"No {nameConsole}");
            await Server.NetServer.Start();
            await Connect();
        }
        
        _ = HandleClient(tcpClient, silenced: true);
    }

    internal async Task<bool> Connect () {
        LogInfo($"Searching {Server.NetServer.nameBroadcasterConsole}...");
        IPEndPoint server = await Discover(NetConfig.portBroadcaster, connectAttempts, connectDelay);
        if (server == null) return false;

        try {
            LogInfo($"Connecting to {server}...");
            await tcpClient.ConnectAsync(server.Address, NetConfig.port);
        } catch {
            LogError("TCP connect failed");
            return false;
        }

        return true;
    }


    internal async void LoginRequest () {
        Message_Login_Request messageLR = new Message_Login_Request(Config.config_nameV, Config.config_passwordV);
        string json = Json.Packet_Json(messageLR);
        await SendMessage(tcpClient.GetStream(), MessageTypes.Login_Request, json);
    }
    internal async void ChangePassword () {
        Message_PasswordChange_Request messagePCR = new Message_PasswordChange_Request(Config.config_nameV, 
            Config.config_passwordV, Config.config_newPasswordV);
        string json = Json.Packet_Json(messagePCR);
        await SendMessage(tcpClient.GetStream(), MessageTypes.ChangePassword_Reqiest, json);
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

        LogInfo($"No {Server.NetServer.nameBroadcasterConsole}...");
        return null;
    }





    protected override async Task HandleClient (TcpClient tcpClient, bool silenced = false) {
        await base.HandleClient(tcpClient, silenced);
        de_Close?.Invoke();
    }


    protected override async void HandleMessage (TcpClient tcpClient, MessageTypes type, byte[] payload) {
        string payloadS = lib.bytes_string(payload);
        switch (type) {
            case MessageTypes.Login_Accept:
                de_Login_Accepted?.Invoke();
                break;
            case MessageTypes.Login_Refuse:
                de_Login_Refused?.Invoke();
                break;
            case MessageTypes.ChangePassword_Accept:
                de_PasswordChange_Accepted?.Invoke();
                break;
            case MessageTypes.Server_Message:
                Message_ServerMessage messageSM = Json.Json_Packet<Message_ServerMessage>(payloadS);
                de_ServerMessageReceived?.Invoke(messageSM.message);
                break;

            case MessageTypes.ChatServer:
                Message_ChatServer messageCS = Json.Json_Packet<Message_ChatServer>(payloadS);
                de_ChatServerReceived?.Invoke(messageCS);
                Log(NetConfig.ToLineFormat(messageCS), NetConfig.namesConsole_Chat);
                break;
            case MessageTypes.ScrollToEnd:
                de_ScrollDown?.Invoke();
                break;

            default:
                LogWarning($"! Unhandled header: {type}:{payloadS}");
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
