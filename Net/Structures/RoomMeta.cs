namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
public class RoomMeta {
    [Newtonsoft.Json.JsonConstructor]
    public RoomMeta () { }
    public RoomMeta (Guid chatGuid, string name, List<Guid> MemberGuids) {
        this.roomGuid = chatGuid;
        this.name = name;
        this.MemberGuids = MemberGuids;
    }
    public RoomMeta (Room room) {
        roomGuid = room.guid;
        name = room.name;
        pinned = room.pinned;
        MemberGuids = room.MemberGuids;
    }

    public Guid roomGuid;
    public string name;
    public bool pinned;

    public List<Guid> MemberGuids = new List<Guid>();

}
