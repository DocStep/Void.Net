using System.Net;
using System.Net.Sockets;

namespace VoidNet;


internal static class NetConfig {
    //internal const char messageSeparator = '\u001F';
    internal static readonly char messageSeparator = '|';

    internal static int port = 7777;
    internal static int portBroadcaster = 7778;

    internal static readonly bool doRehost = true;
    internal static readonly int queue = 1;

    internal static readonly string namesConsole_Chat = "Chat";



    public static string nameMessage_line (string name, string message) {
        string line = string.Concat(name, messageSeparator, message);
        return line;
    }


    internal static string ToLineFormat (string name, string text, char left = '[', char right = ']') {
        return string.Concat(left, name, right, " ", text);
    }

    internal static string ToLineFormat (Message_ChatServer messageCR) {
        DateTime dateTime = DateTimeOffset.FromUnixTimeMilliseconds(messageCR.timestamp).UtcDateTime;
        string formatted = timeFormat(dateTime);
        return string.Concat(formatted, " [", messageCR.name, "] ", messageCR.message);
    }


    internal static DateTime currectTime () {
        return DateTimeOffset.FromUnixTimeMilliseconds(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()).UtcDateTime;
    }

    internal static string timeFormat (DateTime dateTime) {
        return dateTime.ToString("MM/dd HH:mm");
    }


    internal static string message_clinetConnected (string name) => $"{name} connected";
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