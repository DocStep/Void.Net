namespace VoidNet;


internal class Packet_Sync_Data_Server : Packet_Sync_Data_Client {
    [Newtonsoft.Json.JsonConstructor]
    public Packet_Sync_Data_Server () { }
    internal Packet_Sync_Data_Server (List<ClientInfo> Logins, List<Room> Rooms, List<Guid> UserGuids) : base(Logins, Rooms) {
        this.UserGuids = UserGuids;
    }

    public List<Guid> UserGuids;

}
