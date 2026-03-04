namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
internal class Packet_Sync_Data_Client {
    [Newtonsoft.Json.JsonConstructor]
    internal Packet_Sync_Data_Client () { }
    internal Packet_Sync_Data_Client (List<ClientInfo> Logins, List<Room> Rooms) {
        this.Logins = Logins;
        this.Rooms = Rooms;
    }

    internal List<ClientInfo> Logins;
    internal List<Room> Rooms;

}
