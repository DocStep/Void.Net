namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
public class Packet_File_Request {
    [Newtonsoft.Json.JsonConstructor]
    public Packet_File_Request () { }
    public Packet_File_Request (Guid roomGuid, Guid fileGuid) {
        this.roomGuid = roomGuid;
        this.fileGuid = fileGuid;
    }

    public Guid roomGuid;
    public Guid fileGuid;

}
