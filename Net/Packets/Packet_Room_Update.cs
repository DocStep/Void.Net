namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
public class Packet_Room_Update {
    [Newtonsoft.Json.JsonConstructor]
    public Packet_Room_Update () { }
    public Packet_Room_Update (Guid roomGuid, string name, bool pinned) {
        this.roomGuid = roomGuid;
        this.name = name;
        this.pinned = pinned;
    }

    public Guid roomGuid;
    public string name;
    public bool pinned;

}
