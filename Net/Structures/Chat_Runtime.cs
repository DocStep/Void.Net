namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
internal class ChatMessage_Runtime {
    [Newtonsoft.Json.JsonConstructor]
    protected ChatMessage_Runtime () { }
    internal ChatMessage_Runtime (string message, Guid chatGuid) {
        this.chatGuid = chatGuid;
        this.message = message;
        timestamp = NetConfig.currectTimeLong;
    }

    internal Guid chatGuid;
    internal string message;
    internal long timestamp;

}
