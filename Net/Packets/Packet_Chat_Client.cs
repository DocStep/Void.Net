namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
internal class Packet_Chat_Client {
    [Newtonsoft.Json.JsonConstructor]
    protected Packet_Chat_Client () { }
    internal Packet_Chat_Client (string message, Guid guidTarget) {
        guid = NetConfig.guid;
        cipher = Crypt.EncryptString(message);
        chatGuid = guidTarget;
    }
    internal Packet_Chat_Client (byte[] cipher, Guid guidTarget) {
        guid = NetConfig.guid;
        this.cipher = cipher;
        chatGuid = guidTarget;
    }

    internal Guid guid;
    internal Guid chatGuid;
    internal byte[] cipher;
}
