using System.Net;
using System.Net.Sockets;

namespace VoidNet;

internal static class NetConfig {
    //internal const char messageSeparator = '\u001F';
    internal const char messageSeparator = '|';

    internal static int port = 7777;
    internal static int portBroadcaster = 7778;



    public static string nicknameMessage_payloadS (string name, string message) {
        return name + NetConfig.messageSeparator + message;
    }
    public static string[] payloadS_nicknameMessage (string payload) {
        string[] parts = payload.Split(NetConfig.messageSeparator);
        return parts;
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
        for (int i = 0; i < invalidPasswordCharacters.Count; i++) {
            if (input.Contains(invalidPasswordCharacters[i])) return false;
        }
        if (input.Length < 4) return false;

        return true;
    }


}