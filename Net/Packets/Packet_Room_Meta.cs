namespace VoidNet;


internal class Packet_Room_Meta : Jsonable {
    [Newtonsoft.Json.JsonConstructor]
    protected Packet_Room_Meta () { }
    public Packet_Room_Meta (Guid chatGuid, List<Guid> UserGuids) {
        this.chatGuid = chatGuid;
        this.UserGuids = UserGuids;
    }

    public Guid chatGuid;
    public List<Guid> UserGuids;

}
