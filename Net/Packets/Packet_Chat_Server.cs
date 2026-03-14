namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
public class Packet_Chat_Server {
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


    public Guid guid;
    public Guid userGuid;
    public Guid chatGuid;
    public byte[] cipher;
    public long timestamp;

    public override string ToString () {
        return NetConfig.ToLineFormat(this, NetClient.guid_userName(userGuid));
    }

    public Packet_Chat_Client To_Packet_Message_Client () {
        return new Packet_Chat_Client(cipher, chatGuid);
    }

}
