using System;
using System.Collections.Generic;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Collections.Concurrent;

namespace VoidNet;


public class NetMember {
    public NetMember (string name) {
        this.name = name;
        guid = NetConfig.guid;

        if (libn.usesConsole) Console.Title = NetConfig.TitleName(name);
    }

    /// Active stream per connection: TLS-wrapped on real connections,
    /// NetworkStream fallback when no TLS has been set up (e.g. unit-level use).
    private readonly ConcurrentDictionary<TcpClient, Stream> connectionStreams = new();

    protected delegate Task PacketHandler (TcpClient tcpClient, byte[] payload);
    protected readonly Dictionary<PacketTypes, PacketHandler> packetHandlers = new Dictionary<PacketTypes, PacketHandler>();
    protected void RegisterPacketHandler (PacketTypes type, PacketHandler handler) => packetHandlers[type] = handler;

    protected void SetConnectionStream (TcpClient tcpClient, Stream stream) =>
        connectionStreams[tcpClient] = stream;
    protected Stream GetConnectionStream (TcpClient tcpClient) =>
        connectionStreams.TryGetValue(tcpClient, out Stream stream) ? stream : tcpClient.GetStream();
    protected void RemoveConnectionStream (TcpClient tcpClient) =>
        connectionStreams.TryRemove(tcpClient, out _);


    protected Action<string, long, long> de_PacketSendProgress;
    public Action<string, long, long> de_PacketSendProgress_Shared;
    protected Action<string, long, long> de_PacketReadProgress;
    public Action<string, long, long> de_PacketReadProgress_Shared;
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
            while (true) {
                (PacketTypes type, byte[] payload) = await StreamListenerParser(GetConnectionStream(tcpClient),
                    debugPrefix: $"[{name}] Listener", debug: debug).ConfigureAwait(false);

                if (payload == null) {
                    LogWarning("payload == null");
                    break;
                }

                try {
                    await HandleMessage(tcpClient, type, payload).ConfigureAwait(false);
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
            RemoveConnectionStream(tcpClient);
            try { tcpClient.Close(); } catch { }
            LogWarning($"Handle Receiving ended at {guid}");
            await HandleConnectionLost(tcpClient).ConfigureAwait(false);
        }
    }
    protected virtual async Task HandleConnectionLost (TcpClient tcpClient) { }


    protected async Task<(PacketTypes type, byte[] payload)> StreamListenerParser (
        Stream stream, string debugPrefix, bool debug = true) {
        byte[] header = new byte[NetConfig.packet_Header_Size];
        int read = 0;
        while (read < header.Length) {
            int n = await stream.ReadAsync(header, read, header.Length - read).ConfigureAwait(false);
            if (n == 0) {
                /// Disconnected
                ListenerRead0(debugPrefix, debug);
                return default;
            }
            read += n;
        }

        int typeI = header[0];
        int length = ReadLEInt(header, 1);

        PacketTypes type = (PacketTypes)typeI;

        /// Never allocate from an untrusted length prefix blindly.
        if (length < 0 || length > NetConfig.maxPacketSize)
            throw new IOException($"Packet too large: {length} ({type})");

        byte[] payload = new byte[length];

        if (type == PacketTypes.Chat_File && length >= Packet.Length_Size)
            await ReadChatFilePayload(stream, payload).ConfigureAwait(false);
        else
            await ReadExactAsync(stream, payload, 0, length).ConfigureAwait(false);

        return (type, payload);
    }

    /// Chat_File payload: [metaLen][meta JSON][fileLen][file bytes].
    /// Read in parts so progress can be reported with the real file name.
    private async Task ReadChatFilePayload (Stream stream, byte[] payload) {
        await ReadExactAsync(stream, payload, 0, Packet.Length_Size).ConfigureAwait(false);
        int metaLength = ReadLEInt(payload, 0);

        if (metaLength < 0 || payload.Length < Packet.Length_Size + metaLength + Packet.Length_Size)
            throw new IOException($"Invalid file packet meta length {metaLength}");

        await ReadExactAsync(stream, payload, Packet.Length_Size, metaLength).ConfigureAwait(false);

        string fileName = "file";
        try {
            byte[] metaBytes = new byte[metaLength];
            Buffer.BlockCopy(payload, Packet.Length_Size, metaBytes, 0, metaLength);
            Packet_File meta = metaBytes.ToObj<Packet_File>();
            if (meta is not null && !string.IsNullOrEmpty(meta.name))
                fileName = Dirs.SanitizeFileName(meta.name);
        } catch { }

        int fileLenOffset = Packet.Length_Size + metaLength;
        await ReadExactAsync(stream, payload, fileLenOffset, Packet.Length_Size).ConfigureAwait(false);
        int fileLength = ReadLEInt(payload, fileLenOffset);
        int fileOffset = fileLenOffset + Packet.Length_Size;

        if (fileLength < 0 || payload.Length - fileOffset != fileLength)
            throw new IOException($"Invalid file packet length {fileLength}");

        /// Report progress roughly once per megabyte (plus a final 100%) instead
        /// of every small read, so a large transfer doesn't flood UI dispatchers.
        int progressStep = Math.Max(1, (int)NetConfig.fileChunkSize);
        int nextProgress = progressStep;
        int received = 0;
        while (received < fileLength) {
            int n = Math.Min(progressStep, fileLength - received);
            int got = await stream.ReadAsync(payload, fileOffset + received, n).ConfigureAwait(false);
            if (got == 0) throw new IOException("Connection closed during file transfer");

            received += got;
            if (received >= nextProgress || received == fileLength) {
                nextProgress = ((received / progressStep) + 1) * progressStep;
                de_PacketReadProgress_Shared?.Invoke(fileName, received, fileLength);
            }
        }
    }

    static int ReadLEInt (byte[] buffer, int offset) {
        if (BitConverter.IsLittleEndian)
            return BitConverter.ToInt32(buffer, offset);

        return (buffer[offset] << 24) | (buffer[offset + 1] << 16) | (buffer[offset + 2] << 8) | buffer[offset + 3];
    }

    private async Task ReadExactAsync (Stream stream, byte[] payload, int offset, int length) {
        int totalRead = 0;
        while (totalRead < length) {
            int bytesRead = await stream.ReadAsync(payload, offset + totalRead, length - totalRead).ConfigureAwait(false);
            if (bytesRead == 0)
                throw new IOException("Connection closed while reading payload");

            totalRead += bytesRead;
        }
    }

    protected virtual async Task HandleMessage (TcpClient tcpClient, PacketTypes type, byte[] payload) {
        
    }
    protected virtual void ListenerRead0 (string debugPrefix, bool debug = true) {
        if (debug) LogWarning(NetConfig.message_clientDisconnected(debugPrefix));
    }

    /// One write lock per connection so a large file transfer can't interleave
    /// bytes with a regular message sent from another task.
    private readonly System.Collections.Concurrent.ConcurrentDictionary<TcpClient, SemaphoreSlim> sendLocks = new();
    protected SemaphoreSlim SendLock (TcpClient tcpClient) =>
        sendLocks.GetOrAdd(tcpClient, _ => new SemaphoreSlim(1, 1));

    protected Task<bool> SendMessage (TcpClient tcpClient, PacketTypes type, byte[] payload, bool debug) =>
        SendMessage(tcpClient, type, payload, 0, payload?.Length ?? 0, debug);

    protected async Task<bool> SendMessage (TcpClient tcpClient, PacketTypes type, byte[] payload, int offset, int count, bool debug) {
        if (tcpClient is null) return false;
        byte[] packet = Packet.Build(type, payload, offset, count);
        SemaphoreSlim gate = SendLock(tcpClient);
        await gate.WaitAsync().ConfigureAwait(false);
        try {
            Stream stream = GetConnectionStream(tcpClient);
            if (stream == null || !stream.CanWrite) return false;

            if (debug) Log($"Send: {type}:{count}");
            await stream.WriteAsync(packet, 0, packet.Length).ConfigureAwait(false);
            return true;
        } catch (IOException ex) {
            LogError($"Transport-level failure (socket reset):\n{ex}");
            return false;
        } catch (ObjectDisposedException ex) {
            LogError($"Stream closes:\n{ex}");
            return false;
        } catch (SocketException ex) {
            LogError($"Socket exception:\n{ex}");
            return false;
        } catch (Exception ex) {
            LogError($"Send Error:\n{ex}");
            return false;
        } finally {
            gate.Release();
        }
    }
    protected async Task SendFile (TcpClient tcpClient, byte[] packet, bool debug) {
        if (tcpClient is null) return;
        SemaphoreSlim gate = SendLock(tcpClient);
        await gate.WaitAsync().ConfigureAwait(false);
        try {
            Stream stream = GetConnectionStream(tcpClient);
            if (stream == null || !stream.CanWrite) return;

            if (debug) Log($"Send: {PacketTypes.Chat_File}:{packet.Length}");

            int totalSent = 0;
            int length = packet.Length;
            while (totalSent < length) {
                int chunk = Math.Min(NetConfig.fileChunk, length - totalSent);
                await stream.WriteAsync(packet, totalSent, chunk).ConfigureAwait(false);

                totalSent += chunk;

                /// Progress
                de_PacketSendProgress_Shared?.Invoke(fileNameDownloading, totalSent, length);
            }

            LogInfo($"File sent chunks");
        } catch (Exception ex) {
            LogError($"(Error) SendFile:\n{ex}");
        } finally {
            gate.Release();
        }
    }
    protected async Task SendFile (TcpClient tcpClient, byte[] payloadMeta, byte[] payloadFile, bool debug, string fileName = null) {
        if (fileName is not null) fileNameDownloading = fileName;
        if (debug) Log($"Send: {PacketTypes.Chat_File}:{payloadMeta.Length}-{payloadFile.Length}");
        byte[] packet = await Packet.BuildFile(PacketTypes.Chat_File, payloadMeta, payloadFile).ConfigureAwait(false);
        await SendFile(tcpClient, packet, true).ConfigureAwait(false);
    }


    protected async Task SendMessage (TcpClient tcpClient, PacketTypes type, string payloadS) {
        if (tcpClient is null) return;
        Stream stream = GetConnectionStream(tcpClient);
        if (stream == null || !stream.CanWrite) return;

        if (NetConfig.consoleFull) Log($"Send: {type}:{payloadS}");
        else Log($"Send: {type}:{payloadS.Length}");
        byte[] payload = NetConfig.ToPayload(payloadS);
        await SendMessage(tcpClient, type, payload, false).ConfigureAwait(false);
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
            room.name ??= string.Empty;
            room.MemberGuids ??= new List<Guid>();
            room.Messages ??= new System.Collections.ObjectModel.ObservableCollection<Chat_Message>();

            string chatFilePath = Dirs.chatFilePath(guidString);
            if (!File.Exists(chatFilePath)) {
                rooms.Add(room);
                continue;
            }

            string[] lines = File.ReadAllLines(chatFilePath);
            for (int i = 0; i < lines.Length; i++) {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                json = lines[i];
                Chat_Message message_Server = Json.ToChatMessage(json);
                if (message_Server is null) continue;
                room.Messages.Add(message_Server);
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
