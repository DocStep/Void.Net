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
        LogError("Handle Receiving Start");
        try {
            NetworkStream stream = client.GetStream();
            while (true) {
                //Console.WriteLine($"\n{client.Connected} {stream != null}");
                (int typeI, byte[] payload) = await StreamListenerParser(stream, 
                    debug: $"[{name}] Listener", silenced: silenced);

                if (payload == null) {
                    client.Close();
                    break;
                }

                MessageTypes type = (MessageTypes)typeI;
                HandleMessage(client, type, payload);
            }
        } catch (IOException ex) when (ex.InnerException is SocketException se && se.SocketErrorCode == SocketError.ConnectionReset) {
            LogWarning("Server connection reset (unexpected disconnect)");
        } catch (IOException) {
            LogWarning("Server disconnected gracefully");
        } catch (Exception ex) {
            LogError($"Unexpected error:\n{ex}");
        } finally {
            //client.Close();
            LogWarning("Receiving Ended");
            await HandleConnectionLost();
        }

        LogError("Handle Receiving Ended");
        //await Task.Delay(10000);
    }

    protected virtual async Task HandleConnectionLost () {

    }

    internal async static Task<(int typeI, byte[] payload)> StreamListenerParser (
        NetworkStream stream, string debug, bool silenced = false) {
        //if (!silenced) Console.WriteLine($"{debug} {Config.config_nameV} started");
        byte[] header = new byte[5]; /// 1 byte type + 4 bytes length
        int read = await stream.ReadAsync(header, 0, 5);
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



    
    private object block = new object();
    protected async void ChatHistoryAddSave (Message_ChatServer messageCS) {
        //lock (block) {
        string path = Dirs.chatFilePath;
        string json = messageCS.ToJson();
        File.AppendAllText(path, json + Environment.NewLine);
        //Log("Chat Saved: " + path);
        //}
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
