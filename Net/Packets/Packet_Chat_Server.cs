namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
public class Packet_Chat_Server : Chat_Message {
    [Newtonsoft.Json.JsonConstructor]
    public Packet_Chat_Server () { }
    public Packet_Chat_Server (string message, Guid userGuid, Guid chatGuid) {
        guid = NetConfig.guid;
        this.chatGuid = chatGuid;
        this.userGuid = userGuid;
        this.cipher = Crypt.EncryptString(message);
        timestamp = NetConfig.currectTimeLong;
    }
    public Packet_Chat_Server (Packet_Chat_Client packet_Message_Client, Guid userGuid) {
        guid = NetConfig.guid;
        this.userGuid = userGuid;
        chatGuid = packet_Message_Client.chatGuid;
        cipher = packet_Message_Client.cipher;
        timestamp = NetConfig.currectTimeLong;
    }
    public Packet_Chat_Client To_Packet_Message_Client () {
        return new Packet_Chat_Client(cipher, chatGuid);
    }

    public Guid userGuid;
    public byte[] cipher;

    [Newtonsoft.Json.JsonIgnore] 
    public override string Message => Crypt.DecryptToString(cipher);
    [Newtonsoft.Json.JsonIgnore] 
    public ClientInfo UserInfo {
        get {
            ClientInfo info = NetClient.instance.UsersAll.First(x => x.guid == userGuid);
            Console.WriteLine($"hex {info.colorChat}");
            return info;
        }
    }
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
