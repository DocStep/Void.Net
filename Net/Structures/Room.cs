namespace VoidNet;

internal enum RoomType {
    DM,
    Room,
}


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
internal class Room {
    [Newtonsoft.Json.JsonConstructor]
    protected Room (Guid chatGuid) { this.chatGuid = chatGuid; }
    internal Room (string name) {
        chatGuid = NetConfig.guid;
        this.name = name;
    }
    internal Room (RoomMeta meta) {
        chatGuid = meta.roomGuid;
        name = meta.name;
        MemberGuids = meta.MemberGuids;
    }

    [Newtonsoft.Json.JsonIgnore] internal static readonly Guid message_roomDefaultGuid = Guid.Empty;
    [Newtonsoft.Json.JsonIgnore] internal const string nameDefault = "General";

    internal Guid chatGuid;
    internal string name;
    //public RoomType type = RoomType.DM;

    internal List<Guid> MemberGuids = new List<Guid>();

    internal List<Packet_Chat_Server> Messages = new List<Packet_Chat_Server>();
    [Newtonsoft.Json.JsonIgnore]
    internal List<Packet_ServerMessage_Runtime> Messages_Runtime = new List<Packet_ServerMessage_Runtime>();

}
