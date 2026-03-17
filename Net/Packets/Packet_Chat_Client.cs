namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
public class Packet_Chat_Client {
    [Newtonsoft.Json.JsonConstructor]
    public Packet_Chat_Client () { }
    public Packet_Chat_Client (string message, Guid guidTarget) {
        guid = NetConfig.guid;
        cipher = Crypt.EncryptString(message);
        chatGuid = guidTarget;
    }
    public Packet_Chat_Client (byte[] cipher, Guid guidTarget) {
        guid = NetConfig.guid;
        this.cipher = cipher;
        chatGuid = guidTarget;
    }

    public Guid guid;
    public Guid chatGuid;
    public byte[] cipher;

}
