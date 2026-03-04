namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
internal class Packet_Chat_Client {
    [Newtonsoft.Json.JsonConstructor]
    protected Packet_Chat_Client () { }
    internal Packet_Chat_Client (string message, Guid guidTarget) {
        guid = NetConfig.guid;
        this.message = message;
        this.chatGuid = guidTarget;
    }
    
    internal Guid guid;
    internal Guid chatGuid;
    internal string message;

}
