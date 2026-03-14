namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
public class Packet_ServerMessage_Runtime {
    [Newtonsoft.Json.JsonConstructor]
    public Packet_ServerMessage_Runtime () { }
    public Packet_ServerMessage_Runtime (string message, Guid chatGuid) {
        this.chatGuid = chatGuid;
        this.message = message;
        timestamp = NetConfig.currectTimeLong;
    }

    public Guid chatGuid;
    public string message;
    public long timestamp;

    public override string ToString () {
        return NetConfig.ToLineFormat(this, string.Empty);
    }

}
