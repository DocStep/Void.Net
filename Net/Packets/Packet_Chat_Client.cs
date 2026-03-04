namespace VoidNet;


internal class Packet_Chat_Client {
    [Newtonsoft.Json.JsonConstructor]
    protected Packet_Chat_Client () { }
    public Packet_Chat_Client (string message, Guid guidTarget) {
        guid = NetConfig.guid;
        this.message = message;
        this.chatGuid = guidTarget;
    }
    
    public Guid guid;
    public Guid chatGuid;
    public string message;

}
