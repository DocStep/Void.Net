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

        //tcpClient = new TcpClient();
        Start(true);
    }

    internal const string nameConsole = "Client";

    internal TcpClient tcpClient;

    internal Action de_Login_Accepted;
    internal Action de_PasswordChange_Accepted;
    internal Action<string> de_ServerMessage_Login;

    internal Action<Message_ChatServer> de_ChatServer;
    internal Action<Message_ServerMessage> de_ServerMessage_Chat;

    internal Action de_ScrollDown;
    internal Action de_Disconnected;
    internal Action de_Close;

    internal const int connectAttempts = 5;
    internal const int connectDelay = 100;

    private int queue = -1;


    internal async void Start (bool startHandler) {
        if (tcpClient != null) {
            tcpClient.Close();
            tcpClient.Dispose();
        }

        tcpClient = new TcpClient();
        if (startHandler)
            _ = HandleClient(tcpClient, silenced: true);

        await TryConnect();
    }

    internal async Task TryConnect () {
        if (!await Connect()) {
            await Server.NetServer.Start();
            await Connect();
        }
    }
    internal async Task<bool> Connect () {
        LogInfo($"Searching {Server.NetServer.nameBroadcasterConsole}...");
        IPEndPoint serverEndPoint = await Discover(NetConfig.portBroadcaster, connectAttempts, connectDelay);
        if (serverEndPoint == null) return false;

        if (tcpClient.Connected) {
            Log($"Already connected");
            IPEndPoint remote = (IPEndPoint)tcpClient.Client.RemoteEndPoint;
            if (remote.Address == serverEndPoint.Address && remote.Port == serverEndPoint.Port) return true;

            tcpClient.Close();
            tcpClient.Dispose();
            tcpClient = new TcpClient();
        }

        try {
            LogInfo($"Connecting to {serverEndPoint.Address}:{NetConfig.port}...");
            await tcpClient.ConnectAsync(serverEndPoint.Address, NetConfig.port);
        } catch (Exception ex) {
            LogError($"TCP connect failed: \n{ex}");
            await Task.Delay(30000);
            return false;
        }

        return true;
    }


    internal async void LoginRequest () {
        Message_LoginRequest message_LR = new Message_LoginRequest(Config.config_nameV, Config.config_passwordV);
        string json = Json.ToJson(message_LR);
        await SendMessage(tcpClient.GetStream(), MessageTypes.Login_Request, json);
    }
    internal async void ChangePassword () {
        Message_PasswordChange_Request messagePCR = new Message_PasswordChange_Request(Config.config_nameV, 
            Config.config_passwordV, Config.config_newPasswordV);
        string json = Json.ToJson(messagePCR);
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

        Log($"No {Server.NetServer.nameBroadcasterConsole}...");
        return null;
    }





    /*protected override async Task HandleClient (TcpClient tcpClient, bool silenced = false) {
        await base.HandleClient(tcpClient, silenced);
        de_Close?.Invoke();
    }*/

    protected override async Task HandleConnectionLost () {
        de_Disconnected?.Invoke();

        tcpClient.Close();
        tcpClient.Dispose();
        tcpClient = new TcpClient();

        //Message_ServerMessage messageSM = new Message_ServerMessage($"{Server.NetServer.nameConsole} lost");
        Message_ServerMessage message_SM = new Message_ServerMessage($"{Server.NetServer.nameConsole} lost");
        de_ServerMessage_Chat?.Invoke(message_SM);

        if (NetConfig.doRehost) {
            LogInfo($"Server Rehost {queue}");
            if (0 <= queue) {
                Log($"Try {name}");
                await Server.NetServer.Start();
                _ = HandleClient(tcpClient, silenced: true);
                await Connect();
                LoginRequest();
            } else {
                de_Close?.Invoke();
            }
        }
    }

    protected override async void HandleMessage (TcpClient tcpClient, MessageTypes type, byte[] payload) {
        string payloadS = lib.bytes_string(payload);
        switch (type) {
            case MessageTypes.Login_Accept:
                de_Login_Accepted?.Invoke();
                Message_LoginAccept messageLA = Json.Json_Obj<Message_LoginAccept>(payloadS);
                queue = messageLA.queue;
                break;
            case MessageTypes.Login_Refuse:
                Message_ServerMessage message_SM = Json.Json_Obj<Message_ServerMessage>(payloadS);
                de_ServerMessage_Login?.Invoke(message_SM.message);
                break;
            case MessageTypes.ChangePassword_Accept:
                de_PasswordChange_Accepted?.Invoke();
                break;
            case MessageTypes.ChangePassword_Refuse:
            case MessageTypes.ServerMessage:
                Message_ServerMessage messageSM = Json.Json_Obj<Message_ServerMessage>(payloadS);
                de_ServerMessage_Chat?.Invoke(messageSM);
                break;

            case MessageTypes.ChatServer:
                Message_ChatServer messageCS = Json.Json_Obj<Message_ChatServer>(payloadS);
                de_ChatServer?.Invoke(messageCS);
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

        byte[] packet = new byte[1 + NetConfig.headerSize-1 + payload.Length];
        packet[0] = (byte)type; // first byte = type
        Array.Copy(length, 0, packet, 1, NetConfig.headerSize-1); // next 4 bytes = length
        Array.Copy(payload, 0, packet, NetConfig.headerSize, payload.Length); // payload

        await stream.WriteAsync(packet, 0, packet.Length);
    }



}
