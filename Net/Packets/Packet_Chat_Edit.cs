namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
public class Packet_Chat_Edit {
    [Newtonsoft.Json.JsonConstructor]
    public Packet_Chat_Edit () { }
    public Packet_Chat_Edit (Guid roomGuid, Guid messageGuid, string message) {
        this.roomGuid = roomGuid;
        this.messageGuid = messageGuid;
        cipher = Crypt.EncryptString(message);
    }

    public Guid roomGuid;
    public Guid messageGuid;
    public byte[] cipher;

}
