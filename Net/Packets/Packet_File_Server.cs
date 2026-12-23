namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
public class Packet_File_Server : Chat_Message {
    [Newtonsoft.Json.JsonConstructor]
    public Packet_File_Server () { }
    public Packet_File_Server (Packet_File file) {
        guid = file.guid;
        roomGuid = file.roomGuid;
        userGuid = file.userGuid;
        name = file.name;
        size = file.size;
        timestamp = file.timestamp;
        hash = file.hash;
        storageGuid = file.storageGuid;
    }

    public Guid userGuid;
    public string name;
    public long size;
    public string hash;
    public Guid storageGuid;

    [Newtonsoft.Json.JsonIgnore]
    public override string Message => name;
    [Newtonsoft.Json.JsonIgnore]
    public override string SourceName {
        get {
            ClientInfo info = NetClient.instance?.UsersAll?.FirstOrDefault(x => x.guid == userGuid);
            if (info is null) return NetConfig.userNone;
            return info.name;
        }
    }
    [Newtonsoft.Json.JsonIgnore]
    public override string SourceNameFormated => NetConfig.NameFormatClient(SourceName);

}
