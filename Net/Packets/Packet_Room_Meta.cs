namespace VoidNet;


internal class Packet_Room_Meta {
    [Newtonsoft.Json.JsonConstructor]
    protected Packet_Room_Meta () { }
    public Packet_Room_Meta (Guid chatGuid, List<Guid> UserGuids) {
        this.chatGuid = chatGuid;
        this.UserGuids = UserGuids;
    }

    public Guid chatGuid;
    public List<Guid> UserGuids;

}
