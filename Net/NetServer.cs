using System;
using System.Collections.Generic;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.IO;

namespace VoidNet.Server;


internal class NetServer : NetMember {
    internal NetServer () : base(nameConsole) {
        libn.ConsoleTitle(name);

        colorLog = ConsoleColor.DarkGray;
        colorLogInfo = ConsoleColor.White;
        colorLogWarning = ConsoleColor.Yellow;
        colorLogError = ConsoleColor.Red;

        guid = NetConfig.guid;
        uuid = NetConfig.uuid;
        id = NetConfig.id;
    }

    private Guid guid;
    private string uuid;
    private long id;
    internal const string nameConsole = "Server";
    internal const string nameBroadcasterConsole = "ServerBroadcaster";

    internal Action de_OnExit;

    private Dictionary<TcpClient, ClientInfo> ClientsLoggedIn = new Dictionary<TcpClient, ClientInfo>();
    //private Dictionary<TcpClient, ClientInfo> ClientsConnected = new Dictionary<TcpClient, ClientInfo>();

    private List<ClientInfo> ClientLogins = new List<ClientInfo>();

    //private List<Message_ChatServer> ChatHistorySaved = new List<Message_ChatServer>();
    private List<Packet_Message_Server> ChatHistory = new List<Packet_Message_Server>();



    internal static async Task Start () {
        NetServer server = new NetServer();
        _ = server.StartServer();
        _ = server.StartBroadcaster(NetConfig.portBroadcaster);
        return;
    }

    private async Task StartServer () {
        LogInfo($"Start {nameConsole}({guid}) at {IPAddress.Any}:{NetConfig.port}");

        List<ClientInfo> clientInfos = await LoginsAll_Load();
        ClientLogins.AddRange(clientInfos);

        List<Packet_Message_Server> chatAll = await ChatAll_Load(true);
        ChatHistory.AddRange(chatAll);

        TcpListener tcpListener = new TcpListener(IPAddress.Any, NetConfig.port);
        tcpListener.Start();

        while (true) {
            TcpClient tcpClient = await tcpListener.AcceptTcpClientAsync();
            _ = HandleClient(tcpClient, debug: false);
        }
    }

    protected async Task StartBroadcaster (int port) {
        LogInfo($"Start {nameBroadcasterConsole} at {IPAddress.Any}:{port}");
        UdpClient udpClient = new UdpClient(port);
        udpClient.EnableBroadcast = true;

        while (true) {
            UdpReceiveResult result = await udpClient.ReceiveAsync();
            string message = NetConfig.bytes_string(result.Buffer);

            if (message == DISCOVER_MESSAGE) {
                string response = $"{DISCOVER_MESSAGE_RESPONSE}|{Environment.MachineName}";
                byte[] data = NetConfig.string_bytes(response);

                await udpClient.SendAsync(data, data.Length, result.RemoteEndPoint);
            }
        }
    }


    protected override async Task HandleClient (TcpClient tcpClient, bool debug) {
        await base.HandleClient(tcpClient, debug);
        await ClientDisconnect(tcpClient);
    }


    protected override async void HandleMessage (TcpClient tcpClient, PacketTypes type, byte[] payload) {
        string payloadString = NetConfig.bytes_string(payload);
        //LogInfo($"Received: {type}:{lib.bytes_string(payload)}");
        LogInfo($"Received: {type}");
        switch (type) {
            case PacketTypes.Login_Request: {
                    Packet_Login_Request message_LRq = Json.Json_Obj<Packet_Login_Request>(payloadString);
                    ClientInfo clientInfo = GetClientInfo(message_LRq.login);

                    Packet_ServerMessage packet_ServerMessage = null;
                    switch (CanConnectClient(tcpClient, message_LRq.login, message_LRq.password, clientInfo)) {
                        case LoginCodes.Accepted:
                            ClientsLoggedIn.Add(tcpClient, clientInfo);
                            await SendMessage(tcpClient, PacketTypes.Login_Accept, []);
                            return;

                        case LoginCodes.WrongPassword:
                            packet_ServerMessage = new Packet_ServerMessage("Wrong password");
                            break;
                        case LoginCodes.NotRegistered:
                            packet_ServerMessage = new Packet_ServerMessage("Not registered");
                            break;
                        case LoginCodes.AlreadyConnected:
                            packet_ServerMessage = new Packet_ServerMessage("Already connected");
                            break;
                        case LoginCodes.InvalidPassword:
                            packet_ServerMessage = new Packet_ServerMessage("Invalid password");
                            break;
                        default:
                            packet_ServerMessage = new Packet_ServerMessage("Refused");
                            break;
                    }
                    LogWarning($"? {packet_ServerMessage.message}");
                    await SendMessage(tcpClient, PacketTypes.Login_Refuse, packet_ServerMessage.ToJson());
                }
                return;
            case PacketTypes.Sync_Server_LoginsAll: {
                    bool changed = false;
                    List<ClientInfo> clientInfos = Json.Json_Obj<List<ClientInfo>>(payloadString);
                    for (int m = 0; m < clientInfos.Count; m++) {
                        ClientInfo clientInfo = ClientLogins.FirstOrDefault(x => x.id == clientInfos[m].id);
                        if (clientInfo != null) {
                            /// same id
                            if (clientInfo.timestampLastChange < clientInfos[m].timestampLastChange) {
                                changed = true;
                                int chI = ClientLogins.IndexOf(clientInfo);
                                ClientLogins[chI] = clientInfo;
                            }
                        } else {
                            changed = true;
                            ClientLogins.Add(clientInfos[m]);
                        }
                    }

                    if (changed) {
                        await SendMessage_All(PacketTypes.Sync_Client_LoginsAll, Json.ToJson(ClientLogins));
                    } else {
                        await SendMessage(tcpClient, PacketTypes.Sync_Client_LoginsAll, Json.ToJson(ClientLogins));
                    }
                }
                return;
            case PacketTypes.Sync_Server_ChatAll: {
                    bool changed = false;
                    List<Packet_Message_Server> chatAll = Json.Json_Obj<List<Packet_Message_Server>>(payloadString);
                    for (int m = 0; m < chatAll.Count; m++) {
                        Packet_Message_Server packet_ChatServer = ChatHistory.FirstOrDefault(x => x.id == chatAll[m].id);
                        if (packet_ChatServer != null) {
                            /// same id
                            if (packet_ChatServer.timestamp < chatAll[m].timestamp) {
                                changed = true;
                                int chI = ChatHistory.IndexOf(packet_ChatServer);
                                ChatHistory[chI] = packet_ChatServer;
                            }
                        } else {
                            changed = true;
                            ChatHistory.Add(chatAll[m]);
                        }
                    }

                    /// Finish
                    int queue = ClientsLoggedIn.Count-1 <= NetConfig.queue ? ClientsLoggedIn.Count-1 : -1;
                    Packet_Login_Finished packet_Login_ServerFinished = new Packet_Login_Finished(queue);
                    await SendMessage(tcpClient, PacketTypes.Sync_Client_Finished, packet_Login_ServerFinished.ToJson());

                    /// Notify All
                    string newPayloadString = NetConfig.message_clinetConnected(ClientsLoggedIn[tcpClient].login);
                    Packet_Message_Server packet_Message_Server = new Packet_Message_Server(nameConsole, newPayloadString);
                    await SendMessage_Except(tcpClient, PacketTypes.Server_Message, packet_Message_Server.ToJson());

                    /// Send Chat
                    if (changed) {
                        await SendMessage_All(PacketTypes.Sync_Client_ChatAll, Json.ToJson(ChatHistory));
                    } else {
                        await SendMessage(tcpClient, PacketTypes.Sync_Client_ChatAll, Json.ToJson(ChatHistory));
                    }

                    /// Notify Client
                    await SendMessage(tcpClient, PacketTypes.Server_Message, packet_Message_Server.ToJson());
                }
                return;

            case PacketTypes.ChangePassword_Client_Reqiest: {
                    Packet_PasswordChange_Request packet_PasswordChange_Request = Json.Json_Obj<Packet_PasswordChange_Request>(payloadString);
                    ClientInfo clientInfo = GetClientInfo(packet_PasswordChange_Request.login);

                    if (clientInfo != null) {
                        Log($"Registered: {packet_PasswordChange_Request.login}");
                        bool allowed = true;
                        if (packet_PasswordChange_Request.password == packet_PasswordChange_Request.newPassword) allowed = false;
                        if (!PasswordHasher.Verify(packet_PasswordChange_Request.password, clientInfo)) allowed = false;

                        if (!allowed) {
                            LogWarning($"Password change refused: {payloadString}");
                            Packet_ServerMessage packet_ServerMessage = new Packet_ServerMessage("Password change refused");
                            await SendMessage(tcpClient, PacketTypes.Server_Message, packet_ServerMessage.ToJson());
                            return;
                        }

                        LogInfo($"Password change accepted for: {clientInfo.login}");
                        PasswordHasher.Create(packet_PasswordChange_Request.newPassword, out clientInfo.hash, out clientInfo.salt);
                        await Sync_ClientsAll_LoginsAll();
                        await SendMessage(tcpClient, PacketTypes.ChangePassword_Server_Accept, []);
                    } else {
                        Log($"Not registered: {packet_PasswordChange_Request.login}");
                        if (CanAddLogin()) {
                            clientInfo = AddLogin(packet_PasswordChange_Request.login, packet_PasswordChange_Request.password);
                            ClientsLoggedIn.Add(tcpClient, clientInfo);
                            await SendMessage(tcpClient, PacketTypes.Login_Accept, []);
                            //await Sync_ClientsAll_Login(clientInfo);
                        } else {
                            await SendMessage(tcpClient, PacketTypes.Login_Refuse, []);
                        }
                        return;

                        bool CanAddLogin () {
                            if (!NetConfig.isValidPassword(packet_PasswordChange_Request.password)) return false;
                            if (!NetConfig.isValidPassword(packet_PasswordChange_Request.newPassword)) return false;
                            if (!string.Equals(packet_PasswordChange_Request.password, packet_PasswordChange_Request.newPassword)) return false;
                            return true;
                        }
                    }
                }
                return;

            case PacketTypes.Chat_Client: {
                    ClientInfo clientInfo = ClientsLoggedIn[tcpClient];
                    Packet_Message_Server packet_Message_Server = new Packet_Message_Server(clientInfo.login, payloadString);
                    ChatHistory.Add(packet_Message_Server);
                    await SendMessage_All(PacketTypes.Chat_Server, packet_Message_Server.ToJson());
                }
                return;
            case PacketTypes.File_Client: {
                    ClientInfo clientInfo = ClientsLoggedIn[tcpClient];
                    Packet_File packet_File = Json.Json_Obj<Packet_File>(payloadString);
                    Packet_ServerMessage packet_ServerMessage = new Packet_ServerMessage($"{clientInfo.login} sent: {packet_File.name}");
                    await SendMessage_All(PacketTypes.Server_Message, packet_ServerMessage.ToJson());
                    await SendMessage_Except(tcpClient, PacketTypes.File_Server, payload);
                }
                return;

            case PacketTypes.LogOut: {
                    await ClientDisconnect(tcpClient);
                }
                return;
            default: {
                    LogWarning($"! Unhandled header: {type}:{payload}");
                }
                return;
        }
    }



    internal async Task SendMessage_All (PacketTypes type, string payloadS, bool debugFull = false) {
        if (debugFull) Log($"Send_All: {type}:{payloadS}");
        else Log($"Send_All: {type}");
        byte[] payload = NetConfig.string_bytes(payloadS);
        foreach (var clientConnectKV in ClientsLoggedIn) {
            TcpClient client = clientConnectKV.Key;
            if (client.Connected) 
                await SendMessage(client, type, payload, debug: false);
        }
    }

    internal async Task SendMessage_Except (TcpClient tcpClientException, PacketTypes type, byte[] payload, bool debugFull = false) {
        if (debugFull) Log($"Send_Except: {type}:{payload.Length}");
        else Log($"Send_Except: {type}");
        foreach (var clientConnectKV in ClientsLoggedIn) {
            TcpClient client = clientConnectKV.Key;
            if (client == tcpClientException) continue;
            if (client.Connected)
                await SendMessage(client, type, payload, debug: false);
        }
    }
    internal async Task SendMessage_Except (TcpClient tcpClientException, PacketTypes type, string payloadS, bool debugFull = false) {
        if (debugFull) Log($"Send_Except: {type}:{payloadS.Length}");
        else Log($"Send_Except: {type}");
        foreach (var clientConnectKV in ClientsLoggedIn) {
            TcpClient client = clientConnectKV.Key;
            if (client == tcpClientException) continue;
            if (client.Connected)
                await SendMessage(client, type, payloadS, debug: false);
        }
    }



    internal LoginCodes CanConnectClient (TcpClient tcpClient, string login, string password, ClientInfo clientInfo) {
        if (!NetConfig.isValidPassword(password)) return LoginCodes.InvalidPassword;

        if (clientInfo != null) {
            /// Registered
            ClientInfo clientConnectedInfo = GetClientConnected(login).Value;
            if (clientConnectedInfo != null)
                return LoginCodes.AlreadyConnected;

            if (!PasswordHasher.Verify(password, clientInfo)) 
                return LoginCodes.WrongPassword;
        } else {
            /// Not registered
            return LoginCodes.NotRegistered;
        }

        return LoginCodes.Accepted;
    }

    private string getClientNames () {
        string s = string.Empty;
        foreach (var item in ClientsLoggedIn)
            s += " " + item.Value.login;
        return s;
    }

    private KeyValuePair<TcpClient, ClientInfo> GetClientConnected (string login) {
        KeyValuePair<TcpClient, ClientInfo> client = 
            ClientsLoggedIn.FirstOrDefault(x => x.Value.login == login);
        return client;
    }
    internal ClientInfo GetClientInfo (string login) {
        ClientInfo clientInfo = ClientLogins.FirstOrDefault(x => x.login == login);
        return clientInfo;
    }
    private ClientInfo AddLogin (string login, string password) {
        PasswordHasher.Create(password, out byte[] hash, out byte[] salt);
        ClientInfo clientInfo = new ClientInfo(login, hash, salt);
        ClientLogins.Add(clientInfo);
        return clientInfo;
    }


    private async Task SyncClient (TcpClient client) {
        await SyncClient_ChatServerAll(client);

    }

    private async Task SyncClient_ChatServerAll (TcpClient tcpClient) {
        string json = Json.ToJson(ChatHistory);
        await SendMessage(tcpClient, PacketTypes.Sync_Client_ChatAll, json, debug: false);
    }



    private async Task ClientDisconnect (TcpClient tcpClient) {
        ClientsLoggedIn.Remove(tcpClient);

        await SendMessage(tcpClient, PacketTypes.LogOut, []);

        string payloadS = NetConfig.message_clientDisconnect(ClientsLoggedIn[tcpClient].login);
        Packet_Message_Server packet_Message_Server = new Packet_Message_Server(nameConsole, payloadS);
        string json = Json.ToJson(packet_Message_Server);
        await SendMessage_All(PacketTypes.Chat_Server, json);
    }




    

    private async Task Sync_ClientsAll_LoginsAll () {
        await SendMessage_All(PacketTypes.Sync_Client_LoginsAll, Json.ToJson(ClientLogins));
    }
    private async Task Sync_ClientsAll_Login (ClientInfo clientInfo) {
        await SendMessage_All(PacketTypes.Sync_Client_Login, Json.ToJson(clientInfo));
    }


}
