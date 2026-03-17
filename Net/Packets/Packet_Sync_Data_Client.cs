namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
public class Packet_Sync_Data_Client {
    [Newtonsoft.Json.JsonConstructor]
    public Packet_Sync_Data_Client () { }
    public Packet_Sync_Data_Client (List<ClientInfo> Logins, List<Room> Rooms) {
        this.Logins = Logins;
        this.Rooms = Rooms;
    }

    public List<ClientInfo> Logins;
    public List<Room> Rooms;

}
