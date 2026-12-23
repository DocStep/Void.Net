namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
public class Packet_File {
    [Newtonsoft.Json.JsonConstructor]
    public Packet_File () { }
    public Packet_File (string name, Guid roomGuid) {
        guid = NetConfig.guid;
        this.name = name;
        this.roomGuid = roomGuid;
        timestamp = NetConfig.currectTimeLong;
    }

    /// Id of the file message; also the key the file is stored under.
    public Guid guid;
    public string name;
    public Guid userGuid;
    public Guid roomGuid;
    public long size;
    public long timestamp;
    /// Content hash (SHA-256 hex) used to reuse identical attachments.
    public string hash;
    /// Message id whose storage file this attachment shares; Empty = own id.
    public Guid storageGuid;

}
