using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;

namespace VoidNet;


public class NetMember {
    public NetMember (string name) {
        this.name = name;
        guid = NetConfig.guid;

        if (libn.usesConsole) Console.Title = NetConfig.TitleName(name);
    }


    protected Action<string, int, int> de_PacketSendProgress;
    public Action<string, int, int> de_PacketSendProgress_Shared;
    protected Action<string, int, int> de_PacketReadProgress;
    public Action<string, int, int> de_PacketReadProgress_Shared;
    protected string fileNameDownloading = string.Empty;


    public readonly string name = string.Empty;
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
            NetworkStream stream = tcpClient.GetStream();

            while (true) {
                (PacketTypes type, byte[] payload) = await StreamListenerParser(stream,
                    debugPrefix: $"[{name}] Listener", debug: debug);

                if (payload == null) {
                    LogWarning("payload == null");
                    break;
                }

                try {
                    await HandleMessage(tcpClient, type, payload);
                } catch (Exception ex) when (ex is not IOException and not ObjectDisposedException) {
                    /// One malformed packet must not tear down an otherwise healthy connection
                    LogError($"Error: HandleMessage({type}):\n{ex}");
                }
            }
        } catch (IOException ex) when (ex.InnerException is SocketException se &&
            se.SocketErrorCode == SocketError.ConnectionReset) {
            LogError("Error: Server connection reset (unexpected disconnect)");
        } catch (IOException) {
            LogWarning("Error: Server disconnected gracefully");
        } catch (ObjectDisposedException) {
            LogWarning("Connection closed");
        } catch (InvalidDataException ex) {
            LogError($"Error: Bad packet framing: {ex.Message}");
        } catch (Exception ex) {
            LogError($"Error: Unexpected:\n{ex}");
        } finally {
            tcpClient.Close();
            LogWarning($"Handle Receiving ended at {guid}");
            await HandleConnectionLost(tcpClient);
        }
    }
    protected virtual async Task HandleConnectionLost (TcpClient tcpClient) { }


    /// <summary>
    /// Reads one full frame: [1-byte type][4-byte little-endian length][payload].
    /// Returns a null payload when the peer closed the connection.
    /// </summary>
    protected async Task<(PacketTypes type, byte[] payload)> StreamListenerParser (
        NetworkStream stream, string debugPrefix, bool debug = true) {
        byte[] header = new byte[Packet.Header_Size];

        /// TCP is a stream: a single ReadAsync may return a partial header
        if (!await ReadExactAsync(stream, header, header.Length)) {
            /// Disconnected
            ListenerRead0(debugPrefix, debug);
            return default;
        }

        int typeI = header[0];
        int length = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(Packet.ID_Size, Packet.Length_Size));

        if (length < 0 || NetConfig.packet_MaxSize < length)
            throw new InvalidDataException($"{typeI}:{length}");

        PacketTypes type = (PacketTypes)typeI;
        if (type == PacketTypes.Chat_File) {
            de_PacketReadProgress += de_PacketReadProgress_Shared;
        }

        byte[] payload = new byte[length];
        bool complete = await ReadExactAsync(stream, payload, length);

        if (type == PacketTypes.Chat_File) {
            de_PacketReadProgress -= de_PacketReadProgress_Shared;
        }

        if (!complete) {
            LogWarning($"Incomplete payload: {type} {length}");
            ListenerRead0(debugPrefix, debug);
            return default;
        }

        return (type, payload);
    }

    private async Task<bool> ReadExactAsync (NetworkStream stream, byte[] payload, int length) {
        int totalRead = 0;
        while (totalRead < length) {
            int bytesRead = await stream.ReadAsync(payload, totalRead, length - totalRead);
            if (bytesRead == 0) return false;

            totalRead += bytesRead;

            /// Progress
            //de_PacketReadProgress?.Invoke(fileNameDownloading, totalRead, length);
        }

        return true;
    }

    protected virtual async Task HandleMessage (TcpClient tcpClient, PacketTypes type, byte[] payload) {

    }
    protected virtual void ListenerRead0 (string debugPrefix, bool debug = true) {
        if (debug) LogWarning(NetConfig.message_clientDisconnected(debugPrefix));
    }


    /// <summary>
    /// Writes are serialized per connection: several socket threads can send to the
    /// same peer concurrently and interleaved writes would corrupt the framing.
    /// </summary>
    private readonly ConditionalWeakTable<TcpClient, SemaphoreSlim> sendLocks = new();
    private SemaphoreSlim SendLock (TcpClient tcpClient) =>
        sendLocks.GetValue(tcpClient, _ => new SemaphoreSlim(1, 1));


    protected async Task SendMessage (TcpClient tcpClient, PacketTypes type, byte[] payload, bool debug) {
        if (debug) Log($"Send: {type}:{payload.Length}");
        byte[] packet = Packet.Build(type, payload);
        await SendPacket(tcpClient, packet);
    }
    protected async Task SendFile (TcpClient tcpClient, byte[] packet, bool debug) {
        if (debug) Log($"Send: {PacketTypes.Chat_File}:{packet.Length}");

        SemaphoreSlim sendLock = SendLock(tcpClient);
        await sendLock.WaitAsync();
        try {
            if (!TryGetWritableStream(tcpClient, out NetworkStream stream)) return;

            int totalSent = 0;
            int length = packet.Length;
            while (totalSent < length) {
                int chunk = Math.Min(NetConfig.fileChunk, length - totalSent);
                await stream.WriteAsync(packet, totalSent, chunk);

                totalSent += chunk;

                /// Progress
                de_PacketSendProgress_Shared?.Invoke(fileNameDownloading, totalSent, length);
            }

            LogInfo($"File sent chunks");
        } catch (Exception ex) {
            LogError($"(Error) SendFile:\n{ex}");
        } finally {
            sendLock.Release();
        }
    }
    protected async Task SendFile (TcpClient tcpClient, byte[] payloadMeta, byte[] payloadFile, bool debug) {
        if (debug) Log($"Send: {PacketTypes.Chat_File}:{payloadMeta.Length}-{payloadFile.Length}");
        byte[] packet = await Packet.BuildFile(PacketTypes.Chat_File, payloadMeta, payloadFile);
        await SendFile(tcpClient, packet, true);
    }


    protected async Task SendMessage (TcpClient tcpClient, PacketTypes type, string payloadS) {
        if (NetConfig.consoleFull) Log($"Send: {type}:{payloadS}");
        else Log($"Send: {type}:{payloadS.Length}");
        byte[] payload = NetConfig.ToPayload(payloadS);
        await SendMessage(tcpClient, type, payload, false);
    }

    private async Task SendPacket (TcpClient tcpClient, byte[] packet) {
        SemaphoreSlim sendLock = SendLock(tcpClient);
        await sendLock.WaitAsync();
        try {
            if (!TryGetWritableStream(tcpClient, out NetworkStream stream)) return;
            await stream.WriteAsync(packet, 0, packet.Length);
        } catch (IOException ex) {
            LogError($"Transport-level failure (socket reset):\n{ex}");
        } catch (ObjectDisposedException ex) {
            LogError($"Stream closes:\n{ex}");
        } catch (SocketException ex) {
            LogError($"Socket exception:\n{ex}");
        } catch (Exception ex) {
            LogError($"Send Error:\n{ex}");
        } finally {
            sendLock.Release();
        }
    }

    private bool TryGetWritableStream (TcpClient tcpClient, out NetworkStream stream) {
        stream = null;
        try {
            if (!tcpClient.Connected) return false;
            stream = tcpClient.GetStream();
            return stream != null && stream.CanWrite;
        } catch (InvalidOperationException) {
            /// TcpClient without an established connection (or disposed)
            return false;
        }
    }

    /*private readonly SemaphoreSlim _sendLock = new SemaphoreSlim(1, 1);
    public async Task SendAsync (NetworkStream stream, byte[] packet) {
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
                if (string.IsNullOrWhiteSpace(lines[i])) continue;

                ClientInfo clientInfo = lines[i].ToObj<ClientInfo>();
                if (clientInfo is null || string.IsNullOrEmpty(clientInfo.login)) continue;
                ClientLogins.Add(clientInfo);
            }
            if (debug) LogInfo($"Logins loaded: {ClientLogins.Count} entries");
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
        for (int r = 0; r < roomPaths.Length; r++) {
            string guidString = Dirs.FolderName(roomPaths[r]);
            if (!Path.Exists(Dirs.metaFilePath(guidString))) continue;

            json = File.ReadAllText(Dirs.metaFilePath(guidString));
            RoomMeta meta = json.ToObj<RoomMeta>();
            if (meta is null) continue;

            Room room = new Room(meta);
            room.MemberGuids ??= new List<Guid>();

            string chatFilePath = Dirs.chatFilePath(guidString);
            if (!File.Exists(chatFilePath)) continue;

            string[] lines = File.ReadAllLines(chatFilePath);
            for (int i = 0; i < lines.Length; i++) {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;

                json = lines[i];
                Packet_Chat_Server packet_Message_Server = json.ToObj<Packet_Chat_Server>();
                if (packet_Message_Server is null) continue;
                room.Messages.Add(packet_Message_Server);
            }

            rooms.Add(room);
        }

        if (debug) LogInfo($"Rooms loaded: {rooms.Count} entries");
        return rooms;
    }


    public virtual void Console_WriteUsers () {

    }
    public virtual void Console_WriteRooms () {

    }


    protected static readonly object block = new object();

    public string ToLineFormat (string name, string text) {
        if (name == Server.NetServer.Name) return ToLineFormat_Server(name, text);
        else return ToLineFormat_Client(name, text);
    }
    public string ToLineFormat_Server (string name, string text) {
        return string.Concat('<', name, "> ", text);
    }
    public string ToLineFormat_Client (string name, string text) {
        return string.Concat('[', name, "] ", text);
    }

    public virtual void LogSimple (string text, string name = null) {
        Console.WriteLine(ToLineFormat(nameResolve(name), text));
    }

    public string nameResolve(string name) => name = name != null ? name : this.name;
    public virtual void Log (string text, string name = null) {
        if (nameResolve(name) == NetClient.Name && !NetConfig.consoleClient) return;

        Console.ForegroundColor = colorLog;
        LogSimple(text, name);
    }
    public virtual void LogInfo (string text, string name = null) {
        Console.ForegroundColor = colorLogInfo;
        LogSimple(text, name);
        Console.ForegroundColor = colorLog;
    }
    public virtual void LogWarning (string text, string name = null) {
        Console.ForegroundColor = colorLogWarning;
        LogSimple(text, name);
        Console.ForegroundColor = colorLog;
    }
    public virtual void LogError (string text, string name = null) {
        Console.ForegroundColor = colorLogError;
        LogSimple(text, name);
        Console.ForegroundColor = colorLog;
    }


}
