namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
public class Packet_Chat_Server : Chat_Message {
    [Newtonsoft.Json.JsonConstructor]
    public Packet_Chat_Server () { }
    public Packet_Chat_Server (string message, Guid userGuid, Guid chatGuid) {
        guid = NetConfig.guid;
        this.roomGuid = chatGuid;
        this.userGuid = userGuid;
        this.cipher = Crypt.EncryptString(message);
        timestamp = NetConfig.currectTimeLong;
    }
    public Packet_Chat_Server (Packet_Chat_Client packet_Message_Client, Guid userGuid) {
        guid = NetConfig.guid;
        this.userGuid = userGuid;
        roomGuid = packet_Message_Client.chatGuid;
        cipher = packet_Message_Client.cipher;
        timestamp = NetConfig.currectTimeLong;
    }
    public Packet_Chat_Client To_Packet_Message_Client () {
        return new Packet_Chat_Client(cipher, roomGuid);
    }

    public Guid userGuid;
    public byte[] cipher;
    public bool edited;
    public long editedTimestamp;

    [Newtonsoft.Json.JsonIgnore] 
    public override string Message => Crypt.DecryptToString(cipher);
    [Newtonsoft.Json.JsonIgnore]
    public ClientInfo UserInfo {
        get {
            ClientInfo info = NetClient.instance?.UsersAll.FirstOrDefault(x => x.guid == userGuid);
            if (info is not null) return info;

            /// Unknown author (left or not synced yet): UI bindings must not get null
            userFallback ??= new ClientInfo(string.Empty, [], []) { name = NetConfig.userNone };
            return userFallback;
        }
    }
    [Newtonsoft.Json.JsonIgnore] private static ClientInfo userFallback;
    [Newtonsoft.Json.JsonIgnore]
    public override string SourceName {
        get {
            ClientInfo info = NetClient.instance.UsersAll.FirstOrDefault(x => x.guid == userGuid);
            string name;
            if (info is null) name = NetConfig.userNone;
            else name = info.name;
            return name;
        }
    }
    [Newtonsoft.Json.JsonIgnore] 
    public override string SourceNameFormated => NetConfig.NameFormatClient(SourceName);

}
