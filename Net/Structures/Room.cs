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

    //[Newtonsoft.Json.JsonIgnore]
    public ObservableCollection<Chat_Message> Messages = new ObservableCollection<Chat_Message>();

    /*[Newtonsoft.Json.JsonProperty("Messages")]
    public IEnumerable<Chat_Message> Messages_Serialized {
        get {
            return Messages.Where(m => m is not Packet_ServerMessage_Runtime);
        }
        set {
            Messages = new ObservableCollection<Chat_Message>(value);
        }
    }*/

    public override string ToString () {
        return name;
    }

}
