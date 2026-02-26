namespace VoidNet;


internal class Packet_Message_Client : Jsonable {
    [Newtonsoft.Json.JsonConstructor]
    protected Packet_Message_Client () { }
    public Packet_Message_Client (string message, Guid guidTarget) {
        guid = NetConfig.guid;
        this.message = message;
        this.guidTarget = guidTarget;
    }
    
    public Guid guid;
    public string message;
    public Guid guidTarget;


}
