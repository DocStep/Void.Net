namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
public class Packet_File {
    [Newtonsoft.Json.JsonConstructor]
    public Packet_File () { }
    public Packet_File (string name, Guid roomGuid) {
        this.name = name;
        this.roomGuid = roomGuid;
    }

    public string name;
    public Guid userGuid;
    public Guid roomGuid;

}
