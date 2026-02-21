using System;
using System.Collections.Generic;
using System.Text;
using System.Net;
using System.Net.Sockets;

namespace VoidNet;


internal class NetMember {
    internal NetMember (string name) {
        this.name = name;
    }
    internal readonly string name = string.Empty;


    protected const string DISCOVER_MESSAGE = "DISCOVER_VOID_SERVER";
    protected const string DISCOVER_MESSAGE_RESPONSE = "VOID_SERVER";


    protected virtual async Task HandleClient (TcpClient client, bool silenced) {
        LogInfo("Handle Receiving Start");
        try {
            //NetworkStream stream = client.GetStream();
            while (true) {
                //Console.WriteLine($"\n{client.Connected} {stream != null}");
                if (!client.Connected) {
                    await Task.Delay(100);
                    continue;
                }
                (int typeI, byte[] payload) = await StreamListenerParser(client.GetStream(), 
                    debug: $"[{name}] Listener", silenced: silenced);

                if (payload == null) {
                    client.Close();
                    break;
                }

                MessageTypes type = (MessageTypes)typeI;
                HandleMessage(client, type, payload);
            }
        } catch (IOException ex) when (ex.InnerException is SocketException se && se.SocketErrorCode == SocketError.ConnectionReset) {
            LogError("Server connection reset (unexpected disconnect)");
        } catch (IOException) {
            LogWarning("Server disconnected gracefully");
        } catch (Exception ex) {
            LogError($"Unexpected error:\n{ex}");
        } finally {
            //client.Close();
            LogWarning("Receiving Ended");
            await HandleConnectionLost();
        }

        LogWarning("Handle Receiving Ended");
        //await Task.Delay(10000);
    }

    protected virtual async Task HandleConnectionLost () {

    }

    internal async static Task<(int typeI, byte[] payload)> StreamListenerParser (
        NetworkStream stream, string debug, bool silenced = false) {
        //if (!silenced) Console.WriteLine($"{debug} {Config.config_nameV} started");
        byte[] header = new byte[NetConfig.headerSize]; /// 1 byte type + 4 bytes length
        int read = await stream.ReadAsync(header, 0, NetConfig.headerSize);
        if (read == 0) {
            if (!silenced) Console.WriteLine($"{debug} {Config.config_nameV} disconnected");
            return (-1, null); /// Disconnected
        }

        int typeI = header[0];
        int length = BitConverter.ToInt32(header, 1);
        if (!BitConverter.IsLittleEndian)
            length = BitConverter.ToInt32(header.Reverse().ToArray(), 0);

        byte[] payload = new byte[length];
        int totalRead = 0;
        while (totalRead < length) {
            int bytesRead = await stream.ReadAsync(payload, totalRead, length - totalRead);
            if (bytesRead == 0) break;
            totalRead += bytesRead;
        }

        string message = lib.bytes_string(payload);
        //if (!silenced) Console.WriteLine($"{debug} parsed: {typeI}:{lib.bytes_string(payload)}");
        return (typeI, payload);
    }
    internal static async Task ReadExactAsync (NetworkStream stream, byte[] buffer, int length) {
        int offset = 0;

        while (offset < length) {
            int read = await stream.ReadAsync(buffer, offset, length - offset);

            if (read == 0) 
                throw new IOException("Remote closed connection gracefully.");

            offset += read;
        }
    }

    protected virtual async void HandleMessage (TcpClient tcpClient, MessageTypes type, byte[] payload) {
        
    }


    protected async Task SendMessage (TcpClient tcpClient, MessageTypes type, string payloadS, bool silenced = false) {
        if (!silenced) Log($"Send: {type}:{payloadS}");
        byte[] payload = lib.string_bytes(payloadS);
        await SendMessage(tcpClient, type, payload);
    }
    protected async Task SendMessage (TcpClient tcpClient, MessageTypes type, byte[] payload, bool silenced = false) {
        NetworkStream stream = tcpClient.GetStream();
        if (stream == null || !stream.CanWrite) return;

        byte[] packet = PacketBuilder.Build(type, payload);
        await stream.WriteAsync(packet, 0, packet.Length);
    }





    protected async Task<List<ClientInfo>> LoginsAll_Load () {
        List<ClientInfo> ClientLogins = null;
        string path = Dirs.loginsFilePath;
        if (File.Exists(path)) {
            ClientLogins = new List<ClientInfo>();
            string[] lines = File.ReadAllLines(path);
            for (int i = 0; i < lines.Length; i++) {
                ClientInfo clientInfo = Json.Get_ClientInfo(lines[i]);
                ClientLogins.Add(clientInfo);
            }
            LogInfo($"Logins Loaded: {lines.Length} entries");
        } else {
            LogInfo("No Logins");
        }
        return ClientLogins;
    }
    protected async Task<List<Message_ChatServer>> ChatAll_Load () {
        List<Message_ChatServer> ChatAll = null;
        string path = Dirs.chatFilePath;
        if (File.Exists(path)) {
            ChatAll = new List<Message_ChatServer>();
            string[] lines = File.ReadAllLines(path);
            for (int i = 0; i < lines.Length; i++) {
                string json = lines[i];
                Message_ChatServer messageCS = Json.Get_Message_ChatServer(json);
                ChatAll.Add(messageCS);
            }
            //ChatHistory.AddRange(ChatAllSaved);
            LogInfo($"Chat History Loaded: {lines.Length} entries");
        } else {
            LogInfo("No Chat History");
        }
        return ChatAll;
    }






    internal virtual void Log (string text, string name = null) {
        Console.WriteLine(NetConfig.ToLineFormat(name != null ? name : this.name, text));
    }
    internal virtual void LogInfo (string text, string name = null) {
        lib.ConsoleColorInfo();
        Log(text, name);
        lib.ConsoleColorDefault();
    }
    internal virtual void LogWarning (string text, string name = null) {
        lib.ConsoleColorWarning();
        Log(text, name);
        lib.ConsoleColorDefault();
    }
    internal virtual void LogError (string text, string name = null) {
        lib.ConsoleColorError();
        Log(text, name);
        lib.ConsoleColorDefault();
    }

}
