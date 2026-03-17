namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
public class Packet_ServerMessage_Status {
    [Newtonsoft.Json.JsonConstructor]
    public Packet_ServerMessage_Status () { }
    public Packet_ServerMessage_Status (string message) {
        this.message = message;
    }

    public string message;

}
