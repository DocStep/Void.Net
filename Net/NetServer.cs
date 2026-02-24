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
    private List<Message_ChatServer> ChatHistory = new List<Message_ChatServer>();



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

        List<Message_ChatServer> chatAll = await ChatAll_Load(true);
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


    protected override async void HandleMessage (TcpClient tcpClient, MessageTypes type, byte[] payload) {
        string payloadS = NetConfig.bytes_string(payload);
        ClientInfo clientInfo;
        //LogInfo($"Received: {type}:{lib.bytes_string(payload)}");
        LogInfo($"Received: {type}");
        switch (type) {
            case MessageTypes.Login_Request: {
                    Message_LoginRequest message_LRq = Json.Json_Obj<Message_LoginRequest>(payloadS);
                    clientInfo = GetClientInfo(message_LRq.login);

                    Message_ServerMessage message_SM = null;
                    switch (CanConnectClient(tcpClient, message_LRq.login, message_LRq.password, clientInfo)) {
                        case LoginCodes.Accepted:
                            ClientsLoggedIn.Add(tcpClient, clientInfo);
                            await SendMessage(tcpClient, MessageTypes.Login_Accept, []);
                            return;

                        case LoginCodes.WrongPassword:
                            message_SM = new Message_ServerMessage("Wrong password");
                            break;
                        case LoginCodes.NotRegistered:
                            message_SM = new Message_ServerMessage("Not registered");
                            break;
                        case LoginCodes.AlreadyConnected:
                            message_SM = new Message_ServerMessage("Already connected");
                            break;
                        case LoginCodes.InvalidPassword:
                            message_SM = new Message_ServerMessage("Invalid password");
                            break;
                        default:
                            message_SM = new Message_ServerMessage("Refused");
                            break;
                    }
                    LogWarning($"? {message_SM.message}");
                    await SendMessage(tcpClient, MessageTypes.Login_Refuse, message_SM.ToJson());
                }
                break;
            case MessageTypes.Sync_Server_LoginsAll: {
                    bool changed = false;
                    List<ClientInfo> clientInfos = Json.Json_Obj<List<ClientInfo>>(payloadS);
                    for (int m = 0; m < clientInfos.Count; m++) {
                        clientInfo = ClientLogins.FirstOrDefault(x => x.id == clientInfos[m].id);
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
                        await SendMessage_All(MessageTypes.Sync_Client_LoginsAll, Json.ToJson(ClientLogins));
                    } else {
                        await SendMessage(tcpClient, MessageTypes.Sync_Client_LoginsAll, Json.ToJson(ClientLogins));
                    }
                }
                break;
            case MessageTypes.Sync_Server_ChatAll: {
                    bool changed = false;
                    List<Message_ChatServer> chatAll = Json.Json_Obj<List<Message_ChatServer>>(payloadS);
                    for (int m = 0; m < chatAll.Count; m++) {
                        Message_ChatServer message = ChatHistory.FirstOrDefault(x => x.id == chatAll[m].id);
                        if (message != null) {
                            /// same id
                            if (message.timestamp < chatAll[m].timestamp) {
                                changed = true;
                                int chI = ChatHistory.IndexOf(message);
                                ChatHistory[chI] = message;
                            }
                        } else {
                            changed = true;
                            ChatHistory.Add(chatAll[m]);
                        }
                    }

                    /// Finish
                    int queue = ClientsLoggedIn.Count-1 <= NetConfig.queue ? ClientsLoggedIn.Count-1 : -1;
                    Message_LoginFinished messageLF = new Message_LoginFinished(queue);
                    await SendMessage(tcpClient, MessageTypes.Sync_Client_Finished, messageLF.ToJson());

                    /// Notify All
                    payloadS = NetConfig.message_clinetConnected(ClientsLoggedIn[tcpClient].login);
                    Message_ChatServer messageCS = new Message_ChatServer(nameConsole, payloadS);
                    await SendMessage_Except(tcpClient, MessageTypes.Server_Message, messageCS.ToJson());

                    /// Send Chat
                    if (changed) {
                        await SendMessage_All(MessageTypes.Sync_Client_ChatAll, Json.ToJson(ChatHistory));
                    } else {
                        await SendMessage(tcpClient, MessageTypes.Sync_Client_ChatAll, Json.ToJson(ChatHistory));
                    }

                    /// Notify Client
                    await SendMessage(tcpClient, MessageTypes.Server_Message, messageCS.ToJson());
                }

                break;

            case MessageTypes.ChangePassword_Client_Reqiest: {
                    Message_PasswordChange_Request message_PCR = Json.Json_Obj<Message_PasswordChange_Request>(payloadS);
                    clientInfo = GetClientInfo(message_PCR.login);

                    if (clientInfo != null) {
                        Log($"Registered: {message_PCR.login}");
                        if (message_PCR.password == message_PCR.newPassword || 
                            !PasswordHasher.Verify(message_PCR.password, clientInfo)) {
                            await refuse();
                            break;
                        }

                        LogInfo($"Password change accepted for: {clientInfo.login}");

                        PasswordHasher.Create(message_PCR.newPassword, out clientInfo.hash, out clientInfo.salt);
                        await Sync_ClientsAll_LoginsAll();
                        await SendMessage(tcpClient, MessageTypes.ChangePassword_Server_Accept, []);

                        async Task refuse () {
                            LogWarning($"Password change refused: {payloadS}");
                            Message_ServerMessage message_SM = new Message_ServerMessage("Password change refused");
                            await SendMessage(tcpClient, MessageTypes.Server_Message, message_SM.ToJson());
                        }
                    } else {
                        Log($"Not registered: {message_PCR.login}");
                        if (CanAddLogin()) {
                            clientInfo = AddLogin(message_PCR.login, message_PCR.password);
                            ClientsLoggedIn.Add(tcpClient, clientInfo);
                            await SendMessage(tcpClient, MessageTypes.Login_Accept, []);
                            //await Sync_ClientsAll_Login(clientInfo);
                        } else {
                            await SendMessage(tcpClient, MessageTypes.Login_Refuse, []);
                        }
                        return;

                        bool CanAddLogin () {
                            if (!NetConfig.isValidPassword(message_PCR.password)) return false;
                            if (!NetConfig.isValidPassword(message_PCR.newPassword)) return false;
                            if (!string.Equals(message_PCR.password, message_PCR.newPassword)) return false;
                            return true;
                        }
                    }
                }
                break;

            case MessageTypes.Chat_Client: {
                    clientInfo = ClientsLoggedIn[tcpClient];
                    Message_ChatServer messageCS = new Message_ChatServer(clientInfo.login, payloadS);
                    ChatHistory.Add(messageCS);
                    await SendMessage_All(MessageTypes.Chat_Server, messageCS.ToJson());
                }
                break;
            case MessageTypes.File_Client: {
                    clientInfo = ClientsLoggedIn[tcpClient];
                    Message_File message_F = Json.Json_Obj<Message_File>(payloadS);
                    Message_ServerMessage message_SM = new Message_ServerMessage($"{clientInfo.login} sent: {message_F.name}");
                    await SendMessage_All(MessageTypes.Server_Message, message_SM.ToJson());
                    await SendMessage_Except(tcpClient, MessageTypes.File_Server, payload);
                }
                break;

            case MessageTypes.LogOut: {
                    await ClientDisconnect(tcpClient);
                }
                break;
            default:
                LogWarning($"! Unhandled header: {type}:{payload}");
                break;
        }
    }



    internal async Task SendMessage_All (MessageTypes type, string payloadS, bool debugFull = false) {
        if (debugFull) Log($"Send_All: {type}:{payloadS.Length}");
        else Log($"Send_Except: {type}");
        byte[] payload = NetConfig.string_bytes(payloadS);
        foreach (var clientConnectKV in ClientsLoggedIn) {
            TcpClient client = clientConnectKV.Key;
            if (client.Connected) 
                await SendMessage(client, type, payload, debug: false);
        }
    }

    internal async Task SendMessage_Except (TcpClient tcpClientException, MessageTypes type, byte[] payload, bool debugFull = false) {
        if (debugFull) Log($"Send_Except: {type}:{payload.Length}");
        else Log($"Send_Except: {type}");
        foreach (var clientConnectKV in ClientsLoggedIn) {
            TcpClient client = clientConnectKV.Key;
            if (client == tcpClientException) continue;
            if (client.Connected)
                await SendMessage(client, type, payload, debug: false);
        }
    }
    internal async Task SendMessage_Except (TcpClient tcpClientException, MessageTypes type, string payloadS, bool debugFull = false) {
        if (debugFull) Log($"Send_Except: {type}:{payloadS.Length}");
        else Log($"Send_Except: {type}");
        foreach (var clientConnectKV in ClientsLoggedIn) {
            TcpClient client = clientConnectKV.Key;
            if (client == tcpClientException) continue;
            if (client.Connected)
                await SendMessage(client, type, payloadS, debug: false);
        }
    }



    private LoginCodes CanConnectClient (TcpClient tcpClient, string login, string password, ClientInfo clientInfo) {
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
    private ClientInfo GetClientInfo (string login) {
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
        await SendMessage(tcpClient, MessageTypes.Sync_Client_ChatAll, json, debug: false);
    }



    private async Task ClientDisconnect (TcpClient tcpClient) {
        ClientsLoggedIn.Remove(tcpClient);

        await SendMessage(tcpClient, MessageTypes.LogOut, []);

        string payloadS = NetConfig.message_clientDisconnect(ClientsLoggedIn[tcpClient].login);
        Message_ChatServer messageCS = new Message_ChatServer(nameConsole, payloadS);
        string json = Json.ToJson(messageCS);
        await SendMessage_All(MessageTypes.Chat_Server, json);
    }




    

    private async Task Sync_ClientsAll_LoginsAll () {
        await SendMessage_All(MessageTypes.Sync_Client_LoginsAll, Json.ToJson(ClientLogins));
    }
    private async Task Sync_ClientsAll_Login (ClientInfo clientInfo) {
        await SendMessage_All(MessageTypes.Sync_Client_Login, Json.ToJson(clientInfo));
    }


}
