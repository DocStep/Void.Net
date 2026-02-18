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
        LogInfo("Receiving Start");
        try {
            while (true) {
                client.GetStream();
                (int typeI, byte[] payload) = await NetMember.StreamListenerParser(client.GetStream(), 
                    debug: $"[{name}] Listener", silenced: silenced);

                if (payload == null) {
                    client.Close();
                    LogWarning("client.Close");
                    break;
                }

                MessageTypes type = (MessageTypes)typeI;
                HandleMessage(client, type, payload);
            }
        } catch (Exception ex) {
            LogError($"Error: {ex.Message}");
        }
        LogWarning("Receiving Ended");
    }

    internal async static Task<(int typeI, byte[] payload)> StreamListenerParser (
        NetworkStream stream, string debug, bool silenced = false) {
        if (!silenced) Console.WriteLine($"{debug} started");
        byte[] header = new byte[5]; /// 1 byte type + 4 bytes length
        int read = await stream.ReadAsync(header, 0, 5);
        if (read == 0) {
            if (!silenced) Console.WriteLine($"{debug} disconnected");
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
        if (!silenced) Console.WriteLine($"{debug} parsed: {typeI}:{lib.bytes_string(payload)}");
        return (typeI, payload);
    }
    
    protected virtual async void HandleMessage (TcpClient tcpClient, MessageTypes type, byte[] payload) {
        
    }



    
    private object block = new object();
    protected async void ChatHistorySave (string text) {
        //lock (block) {
        string path = Dirs.chatFilePath;
        File.AppendAllText(path, text + Environment.NewLine);
        //Log("Chat Saved: " + path);
        //}
    }


    internal virtual void Log (string text, string name = null) {
        Console.WriteLine(NetConfig.ToLineFormat(name != null ? name : this.name, text));
    }
    internal virtual void LogInfo (string text, string name = null) {
        lib.ConsoleColorInfo();
        Log(NetConfig.ToLineFormat(text, name));
        lib.ConsoleColorDefault();
    }
    internal virtual void LogWarning (string text, string name = null) {
        lib.ConsoleColorWarning();
        Log(NetConfig.ToLineFormat(text, name));
        lib.ConsoleColorDefault();
    }
    internal virtual void LogError (string text, string name = null) {
        lib.ConsoleColorError();
        Log(NetConfig.ToLineFormat(text, name));
        lib.ConsoleColorDefault();
    }

}
