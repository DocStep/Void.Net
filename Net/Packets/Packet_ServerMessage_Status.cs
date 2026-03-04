namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
internal class Packet_ServerMessage_Status {
    [Newtonsoft.Json.JsonConstructor]
    protected Packet_ServerMessage_Status () { }
    internal Packet_ServerMessage_Status (string message) {
        this.message = message;
    }

    internal string message;

}
