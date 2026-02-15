using System;
using System.Collections.Generic;
using System.Text;
using System.Runtime.InteropServices;
using System.Net;
using System.Net.Sockets;

namespace VoidNet;


internal class lib {

    [DllImport("kernel32.dll")]
    static extern bool AllocConsole ();
    public static bool usesConsole = false;
    public static void ConsoleStart () {
        usesConsole = true;
        AllocConsole();
    }
    public static void ConsoleTitle (string name) {
        if (!lib.usesConsole) return;
        Console.Title = name;
    }

    /// Win10 Dark Frame
    const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute (IntPtr hwnd, int attr, ref int attrValue, int attrSize);
    internal static void EnableDarkMode (IntPtr handle) {
        int useDark = 1;
        /// 91, 0, 255
        DwmSetWindowAttribute(handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDark, sizeof(int));
    }

    /// Win11 Dark Frame
    const int DWMWA_CAPTION_COLOR = 35;
    internal static void SetTitleBarColor (IntPtr handle) {
        int color = 0x000000; /// RGB black (0x00BBGGRR format not needed here)
        DwmSetWindowAttribute(handle, DWMWA_CAPTION_COLOR, ref color, sizeof(int));
    }



    internal static int port = 5000;
    //internal const char messageSeparator = '\u001F';
    internal const char messageSeparator = '|';

    internal static string ToLineFormat (string name, string text) {
        return $"[{name}] {text}";
    }


    internal async static Task<(int typeI, string payloadS)> StreamListenerParser (NetworkStream stream, string debug) {
        Console.WriteLine($"{debug} started");
        byte[] header = new byte[5]; /// 1 byte type + 4 bytes length
        int read = await stream.ReadAsync(header, 0, 5);
        if (read == 0) {
            Console.WriteLine($"{debug} disconnected");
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

        string message = bytes_string(payload);
        Console.WriteLine($"{debug} parsed ({typeI}:{message})");
        return (typeI, message);
    }

    public static string bytes_string (byte[] bytes) {
        return Encoding.UTF8.GetString(bytes);
    }
    public static byte[] string_bytes (string text) {
        return Encoding.UTF8.GetBytes(text);
    }

    public static string nicknameMessage_payloadS (string nickname, string message) {
        return nickname + messageSeparator + message;
    }
    public static string[] payloadS_nicknameMessage (string payload) {
        string[] parts = payload.Split(messageSeparator);
        return parts;
    }

}
