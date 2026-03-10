using System.Text;
using System.Net;
using System.Net.Sockets;

namespace VoidNet;


public static class NetConfig {

    internal const string version = "0.3.0.0";
    internal const string versionMin = "0.3.0.0";
    internal const string versionMax = "0.4.0.0";

    internal static int port = 7777;
    internal static int portBroadcaster = 7778;
    internal static bool console = false;
    internal static bool consoleFull = false;
    internal static bool consoleClient = false;

    internal const int connectAttempts = 5;
    internal const int connectDelay = 200;
    internal const int connectionFailedDelay = 1000;

    internal static readonly int queueMax = 1;

    /// <summary> 1 byte type + 4 bytes length </summary>
    internal const int headerSize = 5;

    internal static readonly string Name = "Void.Net";
    internal static readonly string NameLogin = "Void.Net/Login";
    internal static readonly string NameChat = "Void.Net";
    internal static readonly string NameUsers = "Void.Net/Users";

    internal static readonly string console_chat = "Chat";


    public static void Params (string[] args) {
        if (args.Contains("-console")) {
            console = true;
            libn.ConsoleStart();
        }
        if (args.Contains("+console")) {
            console = true;
            consoleFull = true;
            libn.ConsoleStart();
        }

        if (args.Contains("-client")) {
            console = true;
            consoleClient = true;
            libn.ConsoleStart();
        }
        if (args.Contains("+client")) {
            console = true;
            consoleFull = true;
            consoleClient = true;
            libn.ConsoleStart();
        }

        for (int i = 0; i < args.Length; i++) {
            if (args[i] == "-port" && i+1 < args.Length) {
                if (int.TryParse(args[i+1], out int portI))
                    port = portI;
            }
            if (args[i] == "-portBroadcaster" && i+1 < args.Length) {
                if (int.TryParse(args[i+1], out int portI))
                    portBroadcaster = portI;
            }
        }
    }



    public static Guid guid => Guid.NewGuid();
    public static string uuid => guid.ToString("N");
    public static long id => BitConverter.ToInt64(Guid.NewGuid().ToByteArray(), 0);


    internal static string ToPayloadString (this byte[] bytes) {
        return Encoding.UTF8.GetString(bytes);
    }
    internal static byte[] ToPayload (this string text) {
        return Encoding.UTF8.GetBytes(text);
    }
    internal static string ToJson (this object obj, bool pretty = false) {
        return Json.ToJson(obj, pretty);
    }




    internal static string ToLineFormat (string name, string text) {
        if (name == Server.NetServer.Name) return ToLineFormatSystem(name, text);
        else return ToLineFormatClient(name, text);
    }
    internal static string ToLineFormatSystem (string name, string text) {
        return string.Concat('<', name, "> ", text);
    }
    internal static string ToLineFormatClient (string name, string text) {
        return string.Concat('[', name, "] ", text);
    }


    internal static string ToLineFormat (Packet_Chat_Server packet_Chat_Server, string name) {
        DateTime dateTime = long_time(packet_Chat_Server.timestamp);
        string dateTimeFormatted = dateTime.ToString(timeFormat);
        return string.Concat(dateTimeFormatted, ToLineFormatClient(name, Crypt.DecryptToString(packet_Chat_Server.cipher)));
    }
    internal static string ToLineFormat (Packet_ServerMessage_Runtime packet_ServerMessage, string name) {
        DateTime dateTime = long_time(packet_ServerMessage.timestamp);
        string dateTimeFormatted = dateTime.ToString(timeFormat);
        return string.Concat(dateTimeFormatted, ToLineFormatSystem(name, packet_ServerMessage.message));
    }

    internal static readonly string dateFormat = "-- dd/MM/yy --";
    internal static readonly string timeFormat = "HH:mm ";

    internal static long currectTimeLong => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    internal static DateTime currectTime => DateTimeOffset.FromUnixTimeMilliseconds(currectTimeLong).UtcDateTime;
    internal static DateTime long_time (long timestamp) => DateTimeOffset.FromUnixTimeMilliseconds(timestamp).UtcDateTime;



    internal static string message_serverStart (Guid guid) => 
        $"Start {Server.NetServer.Name} ({guid}) at {IPAddress.Any}:{NetConfig.port}";
    internal static string message_broadcasterStart (Guid guid) => 
        $"Start {Server.NetServer.nameBroadcasterConsole} ({guid}) at {IPAddress.Any}:{NetConfig.portBroadcaster}";
    internal static string message_clientStart (Guid guid) =>
        $"Start {NetClient.Name} ({guid})";

    internal static string message_connectionAttempt (int attempt) => $"Waiting for {Server.NetServer.Name}...{attempt}";
    internal static readonly string message_noBroadcaster = $"No {Server.NetServer.nameBroadcasterConsole}...";
    


    internal static readonly string message_alreadyConnected = $"Already connected";
    internal static readonly string message_searchingServer = $"Searching {Server.NetServer.nameBroadcasterConsole}...";
    internal static string message_connecting (IPAddress ip, int port) => $"Connecting to {ip}:{port}...";
    internal static string message_connected (IPAddress ip, int port) => $"Connected";
    internal static string message_connectionFailed (Exception ex) => $"TCP connection failed: \n{ex}";

    internal static string message_clientConnected (string name) => $"{name} connected";
    internal static string message_clientDisconnected (string name) => $"{name} disconnected";

    internal static string message_resgistered (string login) => $"Registered: {login}";
    internal static string message_notRegistered (string login) => $"Not registered: {login}";
    internal static readonly string message_invalidPassword = "Invalid password";
    internal static readonly string message_invalidNewPassword = "Invalid new password";
    internal static readonly string message_wrongPassword = "Wrong password";
    internal static readonly string message_refused = "Refused";
    internal static readonly string message_passwordChangeRefused = $"Password change refused";
    internal static string message_passwordChangeRefusedFull (string passwordNew) => $"{message_passwordChangeRefused}: {passwordNew}";
    internal static string message_passwordChangeAccepted (string login) => $"Password change accepted for: {login}";
    internal static readonly string message_versionIncompatible = $"Incompatible version";
    //internal static string message_versionWarning () => $"";
    
    internal static string message_roomName (string login1, string login2) => $"{login1}, {login2}";
    internal static string message_noTargetRoom (Guid chatGuid) => $"No target Room for: {chatGuid}";

    internal static string message_undefined (string message) => $"? {message}";
    internal static string message_unhandledHeader (PacketTypes type, byte[] payload) => $"! Unhandled header: {type}:[{payload.Length}]";
    internal static string message_unhandledHeader (PacketTypes type, string payloadString) => $"! Unhandled header: {type}:{payloadString}";

    internal static string message_rehostQueue (int queue) => $"{Server.NetServer.Name} Rehost queue: {queue}";
    internal static string message_rehostTry (string name) => $"Try {Server.NetServer.Name} rehost at {name}";
    internal static readonly string message_serverLost = $"{Server.NetServer.Name} lost";


    internal static string message_fileSent (string login, string name) => $"{login} sent: {name}";
    internal static string message_downloading (string name) => $"Downloading {name}";
    internal static string message_downloaded (string name) => $"Downloaded {name}";
    

    internal static readonly string message_createRoom = "Create chat";
    internal static readonly string message_deleteRoom = "Delete chat";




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

    internal static bool isValidVersion (string version, string versionMinInclude, string versionMaxExclude) {
        if (!Version.TryParse(version, out Version ver)) return false;
        if (!Version.TryParse(versionMinInclude, out Version verMin)) return false;
        if (!Version.TryParse(versionMaxExclude, out Version verMax)) return false;

        return verMin <= ver && ver < verMax;
    }

    internal static bool isValidPassword (string input) {
        if (string.IsNullOrEmpty(input)) return false;
        if (input.Length < 4) return false;
        for (int i = 0; i < invalidPasswordCharacters.Count; i++) 
            if (input.Contains(invalidPasswordCharacters[i])) return false;

        return true;
    }


}