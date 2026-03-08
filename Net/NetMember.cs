using System;
using System.Collections.Generic;
using System.Text;
using System.Net;
using System.Net.Sockets;

namespace VoidNet;


internal class NetMember {
    internal NetMember (string name) {
        this.name = name;
        guid = NetConfig.guid;
    }
    internal readonly string name = string.Empty;
    protected Guid guid;


    protected const string DISCOVER_MESSAGE = "DISCOVER_VOID_SERVER";
    protected const string DISCOVER_MESSAGE_RESPONSE = "VOID_SERVER";

    protected ConsoleColor colorLog;
    protected ConsoleColor colorLogInfo;
    protected ConsoleColor colorLogWarning;
    protected ConsoleColor colorLogError;



    protected async Task HandleClient (TcpClient tcpClient, bool debug) {
        LogInfo($"Handle Receiving Start at {guid}");
        try {
            while (true) {
                if (!tcpClient.Connected) {
                    await Task.Delay(100);
                    continue;
                }
                (int typeI, byte[] payload) = await StreamListenerParser(tcpClient.GetStream(), 
                    debugPrefix: $"[{name}] Listener", debug: debug);

                if (payload == null) {
                    /// <> <?>
                    //tcpClient.Close();
                    LogWarning("payload == null");
                    break;
                }

                PacketTypes type = (PacketTypes)typeI;
                HandleMessage(tcpClient, type, payload);
            }
        } catch (IOException ex) when (ex.InnerException is SocketException se && se.SocketErrorCode == SocketError.ConnectionReset) {
            LogError("Error: Server connection reset (unexpected disconnect)");
        } catch (IOException) {
            LogWarning("Error: Server disconnected gracefully");
        } catch (Exception ex) {
            LogError($"Error: Unexpected:\n{ex}");
        } finally {
            tcpClient.Close();
            LogWarning($"Handle Receiving ended at {guid}");
            await HandleConnectionLost(tcpClient);
        }
    }

    protected virtual async Task HandleConnectionLost (TcpClient tcpClient) { }

    internal async Task<(int typeI, byte[] payload)> StreamListenerParser (
        NetworkStream stream, string debugPrefix, bool debug = true) {
        byte[] header = new byte[NetConfig.headerSize];
        int read = await stream.ReadAsync(header, 0, NetConfig.headerSize);
        /// <> <!>
        if (read == 0) {
            ListenerRead0(debugPrefix, debug);
            return (-1, null); /// Disconnected
        }

        int typeI = header[0];
        int length = BitConverter.ToInt32(header, 1);
        if (!BitConverter.IsLittleEndian)
            length = BitConverter.ToInt32(header.Reverse().ToArray(), 0);

        byte[] payload = new byte[length];
        await ReadExactAsync(stream, payload, length);

        string message = NetConfig.ToPayloadString(payload);
        return (typeI, payload);
    }
    private async Task ReadExactAsync (NetworkStream stream, byte[] payload, int length) {
        int totalRead = 0;
        while (totalRead < length) {
            int bytesRead = await stream.ReadAsync(payload, totalRead, length - totalRead);
            if (bytesRead == 0) break;
            totalRead += bytesRead;
        }
    }

    protected virtual async void HandleMessage (TcpClient tcpClient, PacketTypes type, byte[] payload) {
        
    }
    protected virtual void ListenerRead0 (string debugPrefix, bool debug = true) {
        LogWarning("ListenerRead0");
        if (debug) LogWarning(NetConfig.message_clientDisconnected(debugPrefix));
    }

    protected async Task SendMessage (TcpClient tcpClient, PacketTypes type, byte[] payload, bool debug = false) {
        NetworkStream stream = tcpClient.GetStream();
        if (stream == null || !stream.CanWrite) return;

        Log($"Send: {type}");
        byte[] packet = Packet.Build(type, payload);
        try {
            await stream.WriteAsync(packet, 0, packet.Length);
        } catch (IOException) {
            /// Transport-level failure (socket reset)
            LogError("Transport-level failure (socket reset)");
        } catch (ObjectDisposedException) {
            /// Stream closes
            LogError("Stream closes");
        } catch (SocketException) {
            /// Socket exception
            LogError("Send Error: Socket exception");
        } catch (Exception) {
            LogError("Send Error");
        }
    }
    protected async Task SendMessage (TcpClient tcpClient, PacketTypes type, string payloadS, bool debug = false) {
        NetworkStream stream = tcpClient.GetStream();
        if (stream == null || !stream.CanWrite) return;

        if (debug) Log($"Send: {type}:{payloadS}");
        byte[] payload = NetConfig.ToPayload(payloadS);
        await SendMessage(tcpClient, type, payload, false);
    }

    /*private readonly SemaphoreSlim _sendLock = new SemaphoreSlim(1, 1);
    internal async Task SendAsync (NetworkStream stream, byte[] packet) {
        await _sendLock.WaitAsync();
        try {
            await stream.WriteAsync(packet, 0, packet.Length);
        } finally {
            _sendLock.Release();
        }
    }*/




    protected async Task<List<ClientInfo>> LoginsAll_Load (bool debug) {
        List<ClientInfo> ClientLogins = new List<ClientInfo>();
        string path = Dirs.loginsFilePath;
        if (File.Exists(path)) {
            string[] lines = File.ReadAllLines(path);
            for (int i = 0; i < lines.Length; i++) {
                ClientInfo clientInfo = Json.Get_ClientInfo(lines[i]);
                ClientLogins.Add(clientInfo);
            }
            if (debug) LogInfo($"Logins loaded: {lines.Length} entries");
        } else {
            if (debug) LogInfo("No Logins");
        }
        return ClientLogins;
    }

    protected async Task<List<Room>> RoomAll_Load (bool debug) {
        List<Room> rooms = new List<Room>();

        string roomsFolderPath = Dirs.roomsFolderPath;
        Dirs.DirectoryExists(roomsFolderPath);
        string json;
        string[] roomPaths = Directory.GetDirectories(roomsFolderPath);
        //Log($"{roomPaths.Length} {roomsFolderPath}");
        for (int r = 0; r < roomPaths.Length; r++) {
            string guidString = Dirs.FolderName(roomPaths[r]);
            //Log($"{r} {guidString} {roomPaths[r]}");
            if (!Path.Exists(Dirs.metaFilePath(guidString))) continue;

            json = File.ReadAllText(Dirs.metaFilePath(guidString));
            RoomMeta meta = Json.ToObj<RoomMeta>(json);

            Room room = new Room(meta);

            string chatFilePath = Dirs.chatFilePath(guidString);
            if (!File.Exists(chatFilePath)) continue;

            //List<Packet_Message_Server> messagesAll = new List<Packet_Message_Server>();
            string[] lines = File.ReadAllLines(chatFilePath);
            for (int i = 0; i < lines.Length; i++) {
                json = lines[i];
                //Log($"{r} message: {json}");
                Packet_Chat_Server packet_Message_Server = Json.Get_Message_ChatServer(json);
                room.Messages.Add(packet_Message_Server);
            }

            rooms.Add(room);
        }

        if (debug) LogInfo($"Rooms loaded: {rooms.Count} entries");

        return rooms;
    }


    internal virtual void Console_WriteUsers () {

    }
    internal virtual void Console_WriteRooms () {

    }


    protected static readonly object block = new object();

    internal string ToLineFormat (string name, string text) {
        if (name == Server.NetServer.Name) return ToLineFormat_Server(name, text);
        else return ToLineFormat_Client(name, text);
    }
    internal string ToLineFormat_Server (string name, string text) {
        return string.Concat('<', name, "> ", text);
    }
    internal string ToLineFormat_Client (string name, string text) {
        return string.Concat('[', name, "] ", text);
    }

    internal virtual void LogSimple (string text, string name = null) {
        Console.WriteLine(ToLineFormat(nameResolve(name), text));
    }

    internal string nameResolve(string name) => name = name != null ? name : this.name;
    internal virtual void Log (string text, string name = null) {
        if (nameResolve(name) == NetClient.Name && !NetConfig.debugClient) return;

        Console.ForegroundColor = colorLog;
        LogSimple(text, name);
    }
    internal virtual void LogInfo (string text, string name = null) {
        Console.ForegroundColor = colorLogInfo;
        LogSimple(text, name);
        Console.ForegroundColor = colorLog;
    }
    internal virtual void LogWarning (string text, string name = null) {
        Console.ForegroundColor = colorLogWarning;
        LogSimple(text, name);
        Console.ForegroundColor = colorLog;
    }
    internal virtual void LogError (string text, string name = null) {
        Console.ForegroundColor = colorLogError;
        LogSimple(text, name);
        Console.ForegroundColor = colorLog;
    }


}
