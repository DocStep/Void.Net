namespace VoidNet;


internal class Packet_Sync_Data : Jsonable {
    [Newtonsoft.Json.JsonConstructor]
    public Packet_Sync_Data () { }
    internal Packet_Sync_Data (List<ClientInfo> Logins, List<Room> Rooms) {
        this.Logins = Logins;
        this.Rooms = Rooms;
    }

    public List<ClientInfo> Logins;
    public List<Room> Rooms;

}
