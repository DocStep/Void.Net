using System.Collections.ObjectModel;
using Newtonsoft.Json;

namespace VoidNet;

internal enum RoomType {
    DM,
    Room,
}


[JsonObject(MemberSerialization.Fields)]
public class Room {
    [JsonConstructor]
    protected Room () { }
    public Room (string name) {
        chatGuid = NetConfig.guid;
        this.name = name;
    }
    public Room (RoomMeta meta) {
        chatGuid = meta.roomGuid;
        name = meta.name;
        MemberGuids = meta.MemberGuids;
    }

    [JsonIgnore] internal static readonly Guid message_roomDefaultGuid = Guid.Empty;
    [JsonIgnore] internal const string nameDefault = "General";

    public Guid chatGuid;
    public string name;
    //public RoomType type = RoomType.DM;

    public List<Guid> MemberGuids = new List<Guid>();

    public ObservableCollection<Chat_Message> Messages = new ObservableCollection<Chat_Message>();



    public async void Save () {
        Dirs.DirectoryExists(Dirs.roomFolderPath(chatGuid.ToString()));
        string guidString = chatGuid.ToString();

        RoomMeta meta = new RoomMeta(this);
        await File.WriteAllTextAsync(Dirs.metaFilePath(guidString), meta.ToJson(pretty: true));

        string text = string.Empty;
        for (int i = 0; i < Messages.Count; i++) {
            if (Messages[i] is Packet_ServerMessage_Runtime) continue;
            text += Json.ToJson(Messages[i]) + Environment.NewLine;
        }
        await File.WriteAllTextAsync(Dirs.chatFilePath(guidString), text);
    }

    public override string ToString () {
        return name;
    }

}
