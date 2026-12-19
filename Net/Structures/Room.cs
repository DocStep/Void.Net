using System.Collections.ObjectModel;
using System.Text;
using Newtonsoft.Json;

namespace VoidNet;

public enum RoomType {
    DM,
    Room,
}


[JsonObject(MemberSerialization.Fields)]
public class Room {
    [JsonConstructor]
    protected Room () { }
    public Room (string name) {
        guid = NetConfig.guid;
        this.name = name;
    }
    public Room (RoomMeta meta) {
        guid = meta.roomGuid;
        name = meta.name;
        pinned = meta.pinned;
        MemberGuids = meta.MemberGuids;
    }

    [JsonIgnore] public static readonly Guid message_roomDefaultGuid = Guid.Empty;
    [JsonIgnore] public const string nameDefault = "General";

    public Guid guid;
    public string name;
    public bool pinned;
    //public RoomType type = RoomType.DM;

    public List<Guid> MemberGuids = new List<Guid>();

    public ObservableCollection<Chat_Message> Messages = new ObservableCollection<Chat_Message>();



    public void Save () {
        SaveMeta();
        SaveMessages();
    }

    public async void SaveMeta () {
        try {
            Dirs.DirectoryExists(Dirs.roomFolderPath(guid.ToString()));
            RoomMeta meta = new RoomMeta(this);
            await File.WriteAllTextAsync(Dirs.metaFilePath(guid.ToString()), meta.ToJson(pretty: true));
        } catch (Exception ex) {
            Console.WriteLine($"[ROOM] Meta save error: {ex.Message}");
        }
    }

    public async void SaveMessages () {
        try {
            Dirs.DirectoryExists(Dirs.roomFolderPath(guid.ToString()));
            string guidString = guid.ToString();

            StringBuilder text = new StringBuilder();
            for (int i = 0; i < Messages.Count; i++) {
                if (Messages[i] is not Packet_Chat_Server && Messages[i] is not Packet_File_Server) continue;
                /// Typed line so both message kinds round-trip through chat.dt.
                text.Append(Json.ToJsonTyped<Chat_Message>(Messages[i])).Append(Environment.NewLine);
            }
            await File.WriteAllTextAsync(Dirs.chatFilePath(guidString), text.ToString());
        } catch (Exception ex) {
            Console.WriteLine($"[ROOM] Chat save error: {ex.Message}");
        }
    }

    public override string ToString () {
        return name;
    }

}
