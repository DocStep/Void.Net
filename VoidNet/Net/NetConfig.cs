using System.Net;
using System.Net.Sockets;

namespace VoidNet;


internal static class NetConfig {
    //internal const char messageSeparator = '\u001F';
    internal const char messageSeparator = '|';

    internal static int port = 7777;
    internal static int portBroadcaster = 7778;

    internal const string namesConsole_Chat = "Chat";



    public static string nameMessage_line (string name, string message) {
        string line = string.Concat(name, messageSeparator, message);
        return line;
    }


    internal static string ToLineFormat (string name, string text, char left = '[', char right = ']') {
        return string.Concat(left, name, right, " ", text); //$"[{name}] {text}";
    }

    internal static string ToLineFormat (Message_ChatServer messageCR) {
        var time = DateTimeOffset.FromUnixTimeMilliseconds(messageCR.timestamp).UtcDateTime;
        return string.Concat("[", messageCR.name, "] ", messageCR.message); //$"[{name}] {text}";
    }


    internal static string message_clinetConnected (string name) {
        return $"{name} connected";
    }
    internal static string message_clientDisconnect (string name) {
        return $"{name} disconnected";
    }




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