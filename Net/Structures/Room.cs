using System.Collections.ObjectModel;

namespace VoidNet;

internal enum RoomType {
    DM,
    Room,
}


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
public class Room {
    [Newtonsoft.Json.JsonConstructor]
    protected Room (Guid chatGuid) { this.chatGuid = chatGuid; }
    public Room (string name) {
        chatGuid = NetConfig.guid;
        this.name = name;
    }
    public Room (RoomMeta meta) {
        chatGuid = meta.roomGuid;
        name = meta.name;
        MemberGuids = meta.MemberGuids;
    }

    [Newtonsoft.Json.JsonIgnore] internal static readonly Guid message_roomDefaultGuid = Guid.Empty;
    [Newtonsoft.Json.JsonIgnore] internal const string nameDefault = "General";

    public Guid chatGuid;
    public string name;
    //public RoomType type = RoomType.DM;

    public List<Guid> MemberGuids = new List<Guid>();

    public ObservableCollection<Packet_Chat_Server> Messages = new ObservableCollection<Packet_Chat_Server>();
    [Newtonsoft.Json.JsonIgnore]
    public ObservableCollection<Packet_ServerMessage_Runtime> Messages_Runtime = new ObservableCollection<Packet_ServerMessage_Runtime>();

    public override string ToString () {
        return name;
    }
}
