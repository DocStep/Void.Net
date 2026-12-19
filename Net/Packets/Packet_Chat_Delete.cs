namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
public class Packet_Chat_Delete {
    [Newtonsoft.Json.JsonConstructor]
    public Packet_Chat_Delete () { }
    public Packet_Chat_Delete (Guid roomGuid, Guid messageGuid) {
        this.roomGuid = roomGuid;
        this.messageGuid = messageGuid;
    }

    public Guid roomGuid;
    public Guid messageGuid;

}
