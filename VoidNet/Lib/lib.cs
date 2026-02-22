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
    /*public static void ConsoleColorDefault () {
        Console.ForegroundColor = ConsoleColor.Gray;
    }
    public static void ConsoleColorInfo () {
        Console.ForegroundColor = ConsoleColor.Cyan;
    }
    public static void ConsoleColorWarning () {
        Console.ForegroundColor = ConsoleColor.Yellow;
    }
    public static void ConsoleColorError () {
        Console.ForegroundColor = ConsoleColor.Red;
    }*/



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



    public static string bytes_string (byte[] bytes) {
        return Encoding.UTF8.GetString(bytes);
    }
    public static byte[] string_bytes (string text) {
        return Encoding.UTF8.GetBytes(text);
    }





    internal static void Log (string text, string name = null) {
        if (name == NetClient.nameConsole && !NetConfig.debugClient) return;

        Console.ForegroundColor = ConsoleColor.Gray;
        Console.WriteLine(NetConfig.ToLineFormatClient(name, text));
    }
    internal static void LogInfo (string text, string name = null) {
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine(NetConfig.ToLineFormatClient(name, text));
        //Console.ForegroundColor = ConsoleColor.Gray;
    }
    internal static void LogWarning (string text, string name = null) {
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine(NetConfig.ToLineFormatClient(name, text));
        //Console.ForegroundColor = ConsoleColor.Gray;
    }
    internal static void LogError (string text, string name = null) {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine(NetConfig.ToLineFormatClient(name, text));
        //Console.ForegroundColor = ConsoleColor.Gray;
    }


}
