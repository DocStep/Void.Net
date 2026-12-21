using System.Text;
using System.Net;
using System.Net.Sockets;

namespace VoidNet;


public static class NetConfig {

    public const string ProjectName = "Void.Net";
    public static string TitleName (string title) => $"{ProjectName}/{title}";


    public const string version = "0.7.0.0";
    public const string versionMin = "0.7.0.0";
    public const string versionMax = "0.8.0.0";

    public static int port = 7777;
    public static int portBroadcaster = 7778;
    public static bool console = false;
    public static bool consoleFull = false;
    public static bool consoleClient = false;

    public const int connectAttempts = 5;
    public const int connectDelay = 200;
    public const int connectionFailedDelay = 1000;
    public const int connectionTimeout = 3000;

    public static readonly int rehostQueueMax = 1;

    /// <summary> 1 byte type + 4 bytes length </summary>
    public const int packet_Header_Size = 5;
    public const int packet_Length_Size = 4;
    public const int fileChunk = 33554432;

    /// Upper bound for a single incoming packet (protects against a forged
    /// length prefix allocating gigabytes). A little over maxFileSize so a
    /// max-size file plus its small metadata still fits.
    public const int maxPacketSize = 64 * 1024 * 1024 + 1024 * 1024;
    public const long maxFileSize = 64L * 1024 * 1024 * 1024;
    /// Base64 size cap for avatars (~1.5 MB raw).
    public const int maxAvatarLength = 2 * 1024 * 1024;
    public const int maxDisplayNameLength = 32;
    public const int maxMessageLength = 64 * 1024;
    public const int maxRoomNameLength = 64;
    public const int maxRooms = 500;
    public const int maxMessagesPerRoom = 50000;


    public static readonly string Name = "Void.Net";
    public static readonly string NameLogin = "Void.Net/Login";
    public static string NameChat (string name) => $"{Name} ({name})";
    public static readonly string NameUsers = "Void.Net/Users";

    public static readonly string console_chat = "Chat";

    public const string passwordMask = "•";


    public static void Params (string[] args) {
        if (args.Contains("-console")) {
            console = true;
        }
        if (args.Contains("+console")) {
            console = true;
            consoleFull = true;
        }

        if (args.Contains("-client")) {
            console = true;
            consoleClient = true;
        }
        if (args.Contains("+client")) {
            console = true;
            consoleFull = true;
            consoleClient = true;
        }

        if (console) libn.ConsoleStart();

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


    public static string ToPayloadString (this byte[] bytes) {
        return Encoding.UTF8.GetString(bytes);
    }
    public static byte[] ToPayload (this string text) {
        return Encoding.UTF8.GetBytes(text);
    }
    public static string ToJson (this object obj, bool pretty = false) {
        return Json.ToJson(obj, pretty);
    }



    /*public static string ToLineFormat (string name, string text) {
        if (name == Server.NetServer.Name) return ToLineFormatSystem(name, text);
        else return ToLineFormatClient(name, text);
    }*/
    public const string userNone = "n/d";
    public static string NameFormatSystem (string name) {
        return string.Concat('<', name, "> ");
    }
    public static string NameFormatClient (string name) {
        return string.Concat('[', name, "] ");
    }

    /*extension(Chat_Message chat_Message) {
        public string Date_Name_Message (string name) {
            DateTime dateTime = long_time(chat_Message.timestamp);
            string dateTimeFormatted = dateTime.ToString(timeFormat);
            return string.Concat(dateTimeFormatted, chat_Message.Name_Message());
        }
    }*/

    public const string dateFormat = "-- dd/MM/yy --";
    public const string timeFormat = "HH:mm ";

    public static long currectTimeLong => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    public static DateTime currectTime => DateTimeOffset.FromUnixTimeMilliseconds(currectTimeLong).UtcDateTime;
    public static DateTime long_time (long timestamp) => DateTimeOffset.FromUnixTimeMilliseconds(timestamp).UtcDateTime;
    public static long time_long (DateTime dateTime) => new DateTimeOffset(dateTime).ToUnixTimeMilliseconds();



    public static string message_serverStart (Guid guid) => 
        $"Start {Server.NetServer.Name} ({guid}) at {IPAddress.Any}:{NetConfig.port}";
    public static string message_broadcasterStart (Guid guid) => 
        $"Start {Server.NetServer.nameBroadcasterConsole} ({guid}) at {IPAddress.Any}:{NetConfig.portBroadcaster}";
    public static string message_clientStart (Guid guid) =>
        $"Start {NetClient.Name} ({guid})";

    public static string message_connectionAttempt (int attempt) => $"Waiting for {Server.NetServer.Name}...{attempt}";
    public const string message_noBroadcaster = $"No {Server.NetServer.nameBroadcasterConsole}...";
    


    public static string message_alreadyConnected (string login) => $"Already connected {login}";
    public const string message_alreadyConnectedLogin = $"Already connected";
    public const string message_searchingServer = $"Searching {Server.NetServer.nameBroadcasterConsole}...";
    public const string message_connecting = $"Connecting";
    public const string message_connected = $"Connected";
    public static string message_connectingTo (IPAddress ip, int port) => $"Connecting to {ip}:{port}...";
    public static string message_connectedTo (IPAddress ip, int port) => $"Connected to {ip}:{port}";
    public static string message_connectionFailedFull (Exception ex) => $"TCP connection failed: \n{ex}";

    public static string message_clientConnected (string name) => $"{name} connected";
    public static string message_clientDisconnected (string name) => $"{name} disconnected";

    public static string message_resgistered (string login) => $"Registered: {login}";
    public static string message_notRegistered (string login) => $"Not registered: {login}";
    public const string message_invalidPassword = "Invalid password";
    public const string message_invalidNewPassword = "Invalid new password";
    public const string message_wrongPassword = "Wrong password";
    public const string message_refused = "Refused";
    public const string message_tooManyAttempts = "Too many attempts, try again later";
    public const string message_passwordChangeRefused = $"Password change refused";
    public static string message_passwordChangeRefusedLogin (string login) => $"{message_passwordChangeRefused}: {login}";
    public static string message_passwordChangeAccepted (string login) => $"Password change accepted for: {login}";
    public const string message_versionIncompatible = $"Incompatible version";
    //public static string message_versionWarning () => $"";
    
    public static string message_roomName (string login1, string login2) => $"{login1}, {login2}";
    public static string message_noTargetRoom (Guid chatGuid) => $"No target Room for: {chatGuid}";

    public static string message_undefined (string message) => $"? {message}";
    public static string message_unhandledHeader (PacketTypes type, byte[] payload) => $"! Unhandled header: {type}:[{payload.Length}]";
    public static string message_unhandledHeader (PacketTypes type, string payloadString) => $"! Unhandled header: {type}:{payloadString}";

    public static string message_rehostQueue (int queue) => $"{Server.NetServer.Name} Rehost queue: {queue}";
    public static string message_rehostTry (string name) => $"Try {Server.NetServer.Name} rehost at {name}";
    public const string message_serverLost = $"{Server.NetServer.Name} lost";

    public const long fileChunkSize = 1048576;
    public static string message_fileSending (string name, long sent, long length) =>
        $"Sending {name}: {sent/fileChunkSize}/{length/fileChunkSize}";
    public static string message_fileSent (string login, string name) => $"{login} sent: {name}";
    public static string message_fileDownloading (string name, long received, long length) =>
        $"Downloading {name}: {received/fileChunkSize}/{length/fileChunkSize}";
    public static string message_downloaded (string name) => $"Downloaded {name}";
    

    public const string message_createRoom = "Create chat";
    public const string message_deleteRoom = "Delete chat";

    public static string command_file_embed (string path) => $"/file {path}";





    public static bool isValidIPv4 (string input) {
        if (!IPAddress.TryParse(input, out IPAddress address)) return false;
        return address.AddressFamily == AddressFamily.InterNetwork;
    }
    public static bool isValidIPv6 (string input) {
        if (!IPAddress.TryParse(input, out IPAddress address)) return false;
        return address.AddressFamily == AddressFamily.InterNetworkV6;
    }


    public readonly static List<char> invalidPasswordCharacters = new List<char>() {
        ' ', '|', ':', 
    };

    public static bool isValidVersion (string version, string versionMinInclude, string versionMaxExclude) {
        if (!Version.TryParse(version, out Version ver)) return false;
        if (!Version.TryParse(versionMinInclude, out Version verMin)) return false;
        if (!Version.TryParse(versionMaxExclude, out Version verMax)) return false;

        return verMin <= ver && ver < verMax;
    }

    public static bool isValidPassword (string input) {
        if (string.IsNullOrEmpty(input)) return false;
        if (input.Length < 4) return false;
        for (int i = 0; i < invalidPasswordCharacters.Count; i++)
            if (input.Contains(invalidPasswordCharacters[i])) return false;

        return true;
    }


    /// <summary> Image, video and audio extensions: files treated as shared media. </summary>
    public static readonly string[] mediaExtensions = {
        ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".ico",
        ".mp4", ".webm", ".mov", ".mkv", ".avi", ".m4v", ".wmv",
        ".mp3", ".wav", ".flac", ".ogg", ".opus", ".aac", ".m4a", ".wma",
    };

    public static bool isSharedMedia (string fileName) {
        if (string.IsNullOrEmpty(fileName)) return false;
        string ext = Path.GetExtension(fileName);
        if (ext.Length == 0) return false;
        return Array.IndexOf(mediaExtensions, ext.ToLowerInvariant()) >= 0;
    }


}