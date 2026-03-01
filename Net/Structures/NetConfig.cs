using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace VoidNet;


public static class NetConfig {
    //internal const char messageSeparator = '\u001F';
    internal static readonly char messageSeparator = '|';

    internal static int port = 7777;
    internal static int portBroadcaster = 7778;
    internal static bool debugClient = false;

    internal static bool doRehost = true;
    internal static readonly int queueMax = 1;

    //internal static readonly int headerTagSize = 1;
    internal static readonly int headerSize = 5;

    internal static readonly string namesConsole_Chat = "Chat";



    public static Guid guid {
        get {
            return Guid.NewGuid();
        }
    }
    public static string uuid {
        get {
            return guid.ToString("N");
        }
    }

    public static long id {
        get {
            return BitConverter.ToInt64(Guid.NewGuid().ToByteArray(), 0);
        }
    }


    internal static string ToPayloadString (this byte[] bytes) {
        return Encoding.UTF8.GetString(bytes);
    }
    internal static byte[] ToPayload (this string text) {
        return Encoding.UTF8.GetBytes(text);
    }
    internal static string ToJson (this object obj, bool pretty = false) {
        return Json.ToJson(obj, pretty);
    }



    public static string nameMessage_line (string name, string message) {
        string line = string.Concat(name, messageSeparator, message);
        return line;
    }


    internal static string ToLineFormat (string name, string text) {
        if (name == Server.NetServer.nameConsole) return ToLineFormatSystem(name, text);
        else return ToLineFormatClient(name, text);
    }
    internal static string ToLineFormatSystem (string name, string text) {
        return string.Concat('<', name, "> ", text);
    }
    internal static string ToLineFormatClient (string name, string text) {
        return string.Concat('[', name, "] ", text);
    }


    internal static string ToLineFormat (Packet_Message_Server messageCR) {
        DateTime dateTime = long_time(messageCR.timestamp);
        string dateTimeFormatted = timeFormat(dateTime);
        return string.Concat(dateTimeFormatted, ' ', ToLineFormatClient(messageCR.name, messageCR.message));
    }

    internal static long currectTimeLong => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    internal static DateTime currectTime => DateTimeOffset.FromUnixTimeMilliseconds(currectTimeLong).UtcDateTime;
    internal static DateTime long_time (long timestamp) => DateTimeOffset.FromUnixTimeMilliseconds(timestamp).UtcDateTime;
    

    internal static string timeFormat (DateTime dateTime) {
        return dateTime.ToString("HH:mm");
    }


    internal static string message_clientConnected (string name) => $"{name} connected";
    internal static string message_clientDisconnect (string name) => $"{name} disconnected";




    internal static bool isValidIPv4 (string input) {
        if (!IPAddress.TryParse(input, out IPAddress address)) return false;
        return address.AddressFamily == AddressFamily.InterNetwork;
    }
    internal static bool isValidIPv6 (string input) {
        if (!IPAddress.TryParse(input, out IPAddress address)) return false;
        return address.AddressFamily == AddressFamily.InterNetworkV6;
    }


    internal readonly static List<char> invalidPasswordCharacters = new List<char>() {
        ' ', '|', ':', 
    };

    internal static bool isValidPassword (string input) {
        if (string.IsNullOrEmpty(input)) return false;
        if (input.Length < 4) return false;
        for (int i = 0; i < invalidPasswordCharacters.Count; i++) {
            if (input.Contains(invalidPasswordCharacters[i])) return false;
        }

        return true;
    }


}