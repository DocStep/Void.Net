namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
internal class RoomMeta {
    [Newtonsoft.Json.JsonConstructor]
    protected RoomMeta () { }
    internal RoomMeta (Guid chatGuid, string name, List<Guid> MemberGuids) {
        this.roomGuid = chatGuid;
        this.name = name;
        this.MemberGuids = MemberGuids;
    }
    internal RoomMeta (Room room) {
        roomGuid = room.chatGuid;
        name = room.name;
        MemberGuids = room.MemberGuids;
    }

    internal Guid roomGuid;
    internal string name;

    internal List<Guid> MemberGuids = new List<Guid>();

}
