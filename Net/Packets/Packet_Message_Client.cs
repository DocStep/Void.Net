namespace VoidNet;


internal class Packet_Message_Client : Jsonable {
    [Newtonsoft.Json.JsonConstructor]
    protected Packet_Message_Client () { }
    public Packet_Message_Client (string message, Guid guidTarget) {
        guid = NetConfig.guid;
        this.message = message;
        this.chatGuid = guidTarget;
    }
    
    public Guid guid;
    public Guid chatGuid;
    public string message;

}
