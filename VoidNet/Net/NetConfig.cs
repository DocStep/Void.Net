using System.Net;
using System.Net.Sockets;

namespace VoidNet;


internal static class NetConfig {
    //internal const char messageSeparator = '\u001F';
    internal const char messageSeparator = '|';

    internal static int port = 7777;
    internal static int portBroadcaster = 7778;



    public static string nicknameMessage_payloadS (string name, string message) {
        string text = name + NetConfig.messageSeparator + message;
        //text = Crypt.Encrypt(text, Crypt.password);
        //Console.WriteLine($"--- Crypted: {text}");
        return text;
    }
    public static string[] payloadS_nicknameMessage (string payloadS) {
        Console.WriteLine($"--- Crypted: {Crypt.Decrypt(payloadS, Crypt.password)}" );
        //payloadS = Crypt.Decrypt(payloadS, Crypt.password);
        string[] parts = payloadS.Split(NetConfig.messageSeparator);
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
        if (string.IsNullOrEmpty(input)) return false;
        if (input.Length < 4) return false;
        for (int i = 0; i < invalidPasswordCharacters.Count; i++) {
            if (input.Contains(invalidPasswordCharacters[i])) return false;
        }

        return true;
    }


}