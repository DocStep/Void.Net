using System;
using System.Collections.Generic;
using System.Text;
using System.Net;
using System.Net.Sockets;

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
            while (true) {
                if (!tcpClient.Connected) {
                    await Task.Delay(100);
                    continue;
                }
                (PacketTypes type, byte[] payload) = await StreamListenerParser(tcpClient.GetStream(), 
                    debugPrefix: $"[{name}] Listener", debug: debug);

                if (payload == null) {
                    LogWarning("payload == null");
                    break;
                }

                await HandleMessage(tcpClient, type, payload);
            }
        } catch (IOException ex) when (ex.InnerException is SocketException se && 
            se.SocketErrorCode == SocketError.ConnectionReset) {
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


    protected async Task<(PacketTypes type, byte[] payload)> StreamListenerParser (
        NetworkStream stream, string debugPrefix, bool debug = true) {
        byte[] header = new byte[NetConfig.packet_Header_Size];
        int read = await stream.ReadAsync(header, 0, NetConfig.packet_Header_Size);
        if (read == 0) {
            /// Disconnected
            ListenerRead0(debugPrefix, debug);
            return default;
        }

        int typeI = header[0];
        int length = BitConverter.ToInt32(header, 1);
        if (!BitConverter.IsLittleEndian)
            length = BitConverter.ToInt32(header.Reverse().ToArray(), 0);

        PacketTypes type = (PacketTypes)typeI;
        if (type == PacketTypes.Chat_File) {
            de_PacketReadProgress += de_PacketReadProgress_Shared;
        }

        byte[] payload = new byte[length];
        await ReadExactAsync(stream, payload, length);

        if (type == PacketTypes.Chat_File) {
            de_PacketReadProgress -= de_PacketReadProgress_Shared;
        }

        return (type, payload);
    }

    private async Task ReadExactAsync (NetworkStream stream, byte[] payload, int length) {
        int totalRead = 0;
        while (totalRead < length) {
            int bytesRead = await stream.ReadAsync(payload, totalRead, length - totalRead);
            if (bytesRead == 0) break;

            totalRead += bytesRead;

            /// Progress
            //de_PacketReadProgress?.Invoke(fileNameDownloading, totalRead, length);
        }
    }

    protected virtual async Task HandleMessage (TcpClient tcpClient, PacketTypes type, byte[] payload) {
        
    }
    protected virtual void ListenerRead0 (string debugPrefix, bool debug = true) {
        if (debug) LogWarning(NetConfig.message_clientDisconnected(debugPrefix));
    }

    protected async Task SendMessage (TcpClient tcpClient, PacketTypes type, byte[] payload, bool debug) {
        NetworkStream stream = tcpClient.GetStream();
        if (stream == null || !stream.CanWrite) return;

        if (debug) Log($"Send: {type}:{payload.Length}");
        byte[] packet = Packet.Build(type, payload);
        try {
            await stream.WriteAsync(packet, 0, packet.Length);
        } catch (IOException ex) {
            LogError($"Transport-level failure (socket reset):\n{ex}");
        } catch (ObjectDisposedException ex) {
            LogError($"Stream closes:\n{ex}");
        } catch (SocketException ex) {
            LogError($"Socket exception:\n{ex}");
        } catch (Exception ex) {
            LogError($"Send Error:\n{ex}");
        }
    }
    protected async Task SendFile (TcpClient tcpClient, byte[] packet, bool debug) {
        NetworkStream stream = tcpClient.GetStream();
        if (stream == null || !stream.CanWrite) return;

        if (debug) Log($"Send: {PacketTypes.Chat_File}:{packet.Length}");
        try {
            //await Task.Run(async () => {
            //await stream.WriteAsync(packet, 0, packet.Length);

            int totalSent = 0;
            int length = packet.Length;
            int chunkCount = 0;
            //de_PacketSendProgress += de_PacketSendProgress_Shared;
            while (totalSent < length) {
                int chunk = Math.Min(NetConfig.fileChunk, length - totalSent);
                await stream.WriteAsync(packet, totalSent, chunk);

                totalSent += chunk;

                //Log($"File sent chunk: {chunkCount}");

                /// Progress
                de_PacketSendProgress_Shared?.Invoke(fileNameDownloading, totalSent, length);

                chunkCount++;
            }

            //de_PacketSendProgress -= de_PacketSendProgress_Shared;
            LogInfo($"File sent chunks");
            //});
        } catch (Exception ex) {
            LogError($"(Error) SendFile:\n{ex}");
        }
    }
    protected async Task SendFile (TcpClient tcpClient, byte[] payloadMeta, byte[] payloadFile, bool debug) {
        NetworkStream stream = tcpClient.GetStream();
        if (stream == null || !stream.CanWrite) return;

        if (debug) Log($"Send: {PacketTypes.Chat_File}:{payloadMeta.Length}-{payloadFile.Length}");
        byte[] packet = await Packet.BuildFile(PacketTypes.Chat_File, payloadMeta, payloadFile);
        await SendFile(tcpClient, packet, true);
    }


    protected async Task SendMessage (TcpClient tcpClient, PacketTypes type, string payloadS) {
        NetworkStream stream = tcpClient.GetStream();
        if (stream == null || !stream.CanWrite) return;

        if (NetConfig.consoleFull) Log($"Send: {type}:{payloadS}");
        else Log($"Send: {type}:{payloadS.Length}");
        byte[] payload = NetConfig.ToPayload(payloadS);
        await SendMessage(tcpClient, type, payload, false);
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
                ClientInfo clientInfo = lines[i].ToObj<ClientInfo>();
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
        for (int r = 0; r < roomPaths.Length; r++) {
            string guidString = Dirs.FolderName(roomPaths[r]);
            if (!Path.Exists(Dirs.metaFilePath(guidString))) continue;

            json = File.ReadAllText(Dirs.metaFilePath(guidString));
            RoomMeta meta = json.ToObj<RoomMeta>();

            Room room = new Room(meta);

            string chatFilePath = Dirs.chatFilePath(guidString);
            if (!File.Exists(chatFilePath)) continue;

            string[] lines = File.ReadAllLines(chatFilePath);
            for (int i = 0; i < lines.Length; i++) {
                json = lines[i];
                Packet_Chat_Server packet_Message_Server = json.ToObj<Packet_Chat_Server>();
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
