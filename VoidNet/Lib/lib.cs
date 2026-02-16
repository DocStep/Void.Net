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



    internal static int port = 7777;
    internal static int portBroadcaster = 7778;
    //internal const char messageSeparator = '\u001F';
    internal const char messageSeparator = '|';

    internal static string ToLineFormat (string name, string text, char left = '[', char right = ']') {
        return string.Concat(left, name, right, " ", text); //$"[{name}] {text}";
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
