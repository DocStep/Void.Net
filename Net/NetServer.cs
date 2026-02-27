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

    private List<ClientInfo> ClientLogins = new List<ClientInfo>();
    internal Dictionary<TcpClient, ClientInfo> ClientsLoggedIn = new Dictionary<TcpClient, ClientInfo>();


    private List<Room> Rooms = new List<Room>();
    /*private void RoomAdd (Room room) {
        Rooms.Add(room);
    }*/
    //internal Guid getChatGuid () {
    //    return Rooms[0].chatGuid;
    //}



    internal static async Task Start () {
        NetServer server = new NetServer();
        _ = server.StartServer();
        _ = server.StartBroadcaster(NetConfig.portBroadcaster);
        return;
    }

    private async Task StartServer () {
        LogInfo($"Start {nameConsole}({guid}) at {IPAddress.Any}:{NetConfig.port}");

        List<ClientInfo> clientInfos = await LoginsAll_Load(debug: true);
        ClientLogins.AddRange(clientInfos);

        Room empty = new Room();
        empty.chatGuid = Guid.Empty;
        Rooms.Add(empty);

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
            string message = NetConfig.ToPayloadString(result.Buffer);

            if (message == DISCOVER_MESSAGE) {
                string response = $"{DISCOVER_MESSAGE_RESPONSE}|{Environment.MachineName}";
                byte[] data = NetConfig.ToPayload(response);

                await udpClient.SendAsync(data, data.Length, result.RemoteEndPoint);
            }
        }
    }


    protected override async Task HandleClient (TcpClient tcpClient, bool debug) {
        await base.HandleClient(tcpClient, debug);
        await ClientDisconnect(tcpClient);
    }


    protected override async void HandleMessage (TcpClient tcpClient, PacketTypes type, byte[] payload) {
        //LogInfo($"Received: {type}:{lib.bytes_string(payload)}");
        LogInfo($"Received: {type}");
        switch (type) {
            case PacketTypes.Login_Request: {
                    string payloadString = NetConfig.ToPayloadString(payload);
                    Packet_Login_Request message_LRq = Json.ToObj<Packet_Login_Request>(payloadString);
                    ClientInfo clientInfo = GetClientInfo(message_LRq.login);

                    Packet_ServerMessage packet_ServerMessage = null;
                    switch (CanConnectClient(tcpClient, message_LRq.login, message_LRq.password, clientInfo)) {
                        case LoginCodes.Accepted:
                            ConnectClient(tcpClient, clientInfo);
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
            case PacketTypes.Sync_Data: {
                    string payloadString = payload.ToPayloadString();
                    Packet_Sync_Data packet_Sync_Data = Json.ToObj<Packet_Sync_Data>(payloadString);

                    /// Logins
                    bool changed = false;
                    List<ClientInfo> clientInfos = packet_Sync_Data.Logins;
                    for (int m = 0; m < clientInfos.Count; m++) {
                        ClientInfo clientInfo = ClientLogins.FirstOrDefault(x => x.guid == clientInfos[m].guid);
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
                        await SendMessage_All(PacketTypes.Sync_Server_Logins, Json.ToJson(ClientLogins));
                    } else {
                        await SendMessage(tcpClient, PacketTypes.Sync_Server_Logins, Json.ToJson(ClientLogins));
                    }

                    Console.WriteLine($"SERVER MESSAGE RECEIVED {packet_Sync_Data.Rooms[0].Messages.Count}");
                    /// Rooms
                    //List<Room> rooms = packet_Sync_Data.Rooms;
                    for (int r = 0; r < packet_Sync_Data.Rooms.Count; r++) {
                        Room roomData = packet_Sync_Data.Rooms[r];
                        Room roomFind = Rooms.FirstOrDefault(x => x.chatGuid == roomData.chatGuid);
                        if (roomFind != null) {
                            /// Has Room
                            
                            for (int g = 0; g < roomFind.MemberGuids.Count; g++) {
                                /// Has Message
                                int messageI = Rooms[r].MemberGuids.IndexOf(roomFind.MemberGuids[g]);
                                if (Rooms[r].MemberGuids.Contains(roomFind.MemberGuids[g])) {
                                    /// Has User

                                } else {
                                    Rooms[r].MemberGuids.Add(roomData.MemberGuids[g]);
                                }
                            }

                            Console.WriteLine($"SERVER MESSAGES TO RESOLVE {roomData.Messages.Count}");
                            for (int m = 0; m < roomData.Messages.Count; m++) {
                                int messageI = Rooms[r].Messages.FindIndex(x => x.guid == roomData.Messages[m].guid);
                                if (0 <= messageI) {
                                    /// Has Message
                                    Packet_Message_Server message = Rooms[r].Messages[messageI];
                                    if (message.timestamp < roomData.Messages[m].timestamp) {
                                        Rooms[r].Messages[messageI] = roomData.Messages[m];
                                    }
                                } else {
                                    Rooms[r].Messages.Add(roomData.Messages[m]);
                                }
                            }
                        } else {
                            Rooms.Add(roomData);
                            Console.WriteLine($"SERVER MESSAGE ROOM ADD");
                        }
                    }
                    Console.WriteLine($"ROOMS {Rooms.Count}");
                    Console.WriteLine($"SERVER MESSAGE FINAL {Rooms[0].Messages.Count}");

                    await SendMessage_All(PacketTypes.Sync_Server_Rooms, Json.ToJson(packet_Sync_Data.Rooms));


                    string newPayloadString = NetConfig.message_clientConnected(ClientsLoggedIn[tcpClient].login);

                    /// Notify All
                    Packet_ServerMessage packet_ServerMessage = new Packet_ServerMessage(newPayloadString);
                    await SendMessage_Except(tcpClient, PacketTypes.Server_Message, packet_ServerMessage.ToJson().ToPayload());

                    /// Finish & Notify
                    int queue = ClientsLoggedIn.Count-1 <= NetConfig.queue ? ClientsLoggedIn.Count-1 : -1;
                    Packet_Login_Finished packet_Login_ServerFinished = new Packet_Login_Finished(queue);
                    packet_Login_ServerFinished.message = newPayloadString;
                    await SendMessage(tcpClient, PacketTypes.Sync_Server_Finished, packet_Login_ServerFinished.ToJson());

                    ///// Notify Client
                    //await SendMessage(tcpClient, PacketTypes.Server_Message, packet_ServerMessage.ToJson());
                }
                return;


            case PacketTypes.ChangePassword_Client_Reqiest: {
                    string payloadString = payload.ToPayloadString();
                    Packet_PasswordChange_Request packet_PasswordChange_Request = Json.ToObj<Packet_PasswordChange_Request>(payloadString);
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
                    string payloadString = payload.ToPayloadString();
                    ClientInfo clientInfo = ClientsLoggedIn[tcpClient];
                    Packet_Message_Client packet_Message_Client = Json.ToObj<Packet_Message_Client>(payloadString);
                    if (packet_Message_Client.guidTarget != default) {
                        LogWarning("No target Chat");
                        packet_Message_Client.guidTarget = Rooms[0].chatGuid;
                        //return;
                    }

                    Packet_Message_Server packet_Message_Server = new Packet_Message_Server(packet_Message_Client.guidTarget, 
                        clientInfo.login, packet_Message_Client.message);
                    Room room = Rooms.FirstOrDefault(x => x.chatGuid == packet_Message_Server.chatGuid);
                    if (room == null) {
                        room = new Room();
                    }
                    packet_Message_Server.chatGuid = room.chatGuid;
                    room.Messages.Add(packet_Message_Server);
                    await SendMessage_All(PacketTypes.Chat_Server, packet_Message_Server.ToJson());
                }
                return;
            case PacketTypes.File_Client: {
                    string payloadString = payload.ToPayloadString();
                    ClientInfo clientInfo = ClientsLoggedIn[tcpClient];
                    Packet_File packet_File = Json.ToObj<Packet_File>(payloadString);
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


    /*internal async Task SendMessage_All (PacketTypes type, byte[] payload, bool debugFull = false) {
        if (debugFull) Log($"Send_All: {type}:{payload.Length}");
        else Log($"Send_All: {type}");
        foreach (var clientConnectKV in ClientsLoggedIn) {
            TcpClient client = clientConnectKV.Key;
            if (client.Connected)
                await SendMessage(client, type, payload, debug: false);
        }
    }*/
    internal async Task SendMessage_All (PacketTypes type, string payloadS, bool debugFull = false) {
        if (debugFull) Log($"Send_All: {type}:{payloadS}");
        else Log($"Send_All: {type}");
        byte[] payload = NetConfig.ToPayload(payloadS);
        foreach (var clientConnectKV in ClientsLoggedIn) {
            TcpClient client = clientConnectKV.Key;
            if (client.Connected)
                await SendMessage(client, type, payload, debug: false);
        }
    }

    internal async Task SendMessage_In (List<Guid> users, PacketTypes type, byte[] payload, bool debugFull = false) {
        if (debugFull) Log($"Send_All: {type}:{payload.Length}");
        else Log($"Send_All: {type}");

        for (int u = 0; u < users.Count; u++) {
            KeyValuePair<TcpClient, ClientInfo>? clientKV = GetClientLoggedIn(users[u]);
            if (!clientKV.HasValue) continue;

            TcpClient client = clientKV.Value.Key;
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
    /*internal async Task SendMessage_Except (TcpClient tcpClientException, PacketTypes type, string payloadS, bool debugFull = false) {
        if (debugFull) Log($"Send_Except: {type}:{payloadS.Length}");
        else Log($"Send_Except: {type}");
        foreach (var clientConnectKV in ClientsLoggedIn) {
            TcpClient client = clientConnectKV.Key;
            if (client == tcpClientException) continue;
            if (client.Connected)
                await SendMessage(client, type, payloadS, debug: false);
        }
    }*/



    internal LoginCodes CanConnectClient (TcpClient tcpClient, string login, string password, ClientInfo clientInfo) {
        if (!NetConfig.isValidPassword(password)) return LoginCodes.InvalidPassword;

        if (clientInfo != null) {
            /// Registered
            ClientInfo clientConnectedInfo = GetClientLoggedIn(login).Value;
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
    internal void ConnectClient (TcpClient tcpClient, ClientInfo clientInfo) {
        ClientsLoggedIn.Add(tcpClient, clientInfo);
        Rooms[0].MemberGuids.Add(clientInfo.guid);
    }


    private string getClientNames () {
        string s = string.Empty;
        foreach (var item in ClientsLoggedIn)
            s += " " + item.Value.login;
        return s;
    }

    private KeyValuePair<TcpClient, ClientInfo> GetClientLoggedIn (string login) {
        KeyValuePair<TcpClient, ClientInfo> client =
            ClientsLoggedIn.FirstOrDefault(x => x.Value.login == login);
        return client;
    }
    private KeyValuePair<TcpClient, ClientInfo>? GetClientLoggedIn (Guid guid) {
        KeyValuePair<TcpClient, ClientInfo> client =
            ClientsLoggedIn.FirstOrDefault(x => x.Value.guid == guid);
        return client;
    }
    private ClientInfo GetClientInfo (string login) {
        ClientInfo clientInfo = ClientLogins.FirstOrDefault(x => x.login == login);
        return clientInfo;
    }
    private ClientInfo GetClientInfo (Guid guid) {
        ClientInfo clientInfo = ClientLogins.FirstOrDefault(x => x.guid == guid);
        return clientInfo;
    }
    private ClientInfo AddLogin (string login, string password) {
        PasswordHasher.Create(password, out byte[] hash, out byte[] salt);
        ClientInfo clientInfo = new ClientInfo(login, hash, salt);
        ClientLogins.Add(clientInfo);
        return clientInfo;
    }


    /*private async Task SyncClient (TcpClient client) {
        await SyncClient_ChatServerAll(client);

    }*/

    /*private async Task SyncClient_ChatServerAll (TcpClient tcpClient) {
        string json = Json.ToJson(Rooms[0].ChatHistory);
        await SendMessage(tcpClient, PacketTypes.Sync_Client_ChatAll, json, debug: false);
    }*/



    private async Task ClientDisconnect (TcpClient tcpClient) {
        ClientsLoggedIn.Remove(tcpClient);

        await SendMessage(tcpClient, PacketTypes.LogOut, []);

        List<Guid> rooms = new List<Guid>();
        for (int r = 0; r < Rooms.Count; r++) {
            if (Rooms[r].MemberGuids.Contains(ClientsLoggedIn[tcpClient].guid)) {
                string payloadString = NetConfig.message_clientDisconnect(ClientsLoggedIn[tcpClient].login);
                Packet_Message_Server packet_Message_Server = new Packet_Message_Server(Rooms[r].chatGuid, nameConsole, payloadString);
                string json = Json.ToJson(packet_Message_Server);
                await SendMessage_All(PacketTypes.Chat_Server, json);
            }
        }
    }




    

    private async Task Sync_ClientsAll_LoginsAll () {
        await SendMessage_All(PacketTypes.Sync_Server_Logins, Json.ToJson(ClientLogins));
    }
    /*private async Task Sync_ClientsAll_Login (ClientInfo clientInfo) {
        await SendMessage_All(PacketTypes.Sync_Client_Login, Json.ToJson(clientInfo));
    }*/


}
