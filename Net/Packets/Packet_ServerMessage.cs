namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
internal class Packet_ServerMessage {
    [Newtonsoft.Json.JsonConstructor]
    protected Packet_ServerMessage () { }
    internal Packet_ServerMessage (string message, Guid chatGuid) {
        this.chatGuid = chatGuid;
        this.message = message;
        timestamp = NetConfig.currectTimeLong;
    }

    internal Guid chatGuid;
    internal string message;
    internal long timestamp;

}
