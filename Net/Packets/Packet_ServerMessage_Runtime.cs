namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
internal class Packet_ServerMessage_Runtime {
    [Newtonsoft.Json.JsonConstructor]
    protected Packet_ServerMessage_Runtime () { }
    internal Packet_ServerMessage_Runtime (string message, Guid chatGuid) {
        this.chatGuid = chatGuid;
        this.message = message;
        timestamp = NetConfig.currectTimeLong;
    }

    internal Guid chatGuid;
    internal string message;
    internal long timestamp;

}
