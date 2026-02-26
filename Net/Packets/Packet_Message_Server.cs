namespace VoidNet;


internal class Packet_Message_Server : Jsonable {
    [Newtonsoft.Json.JsonConstructor]
    protected Packet_Message_Server () { }
    public Packet_Message_Server (string name, string message, Guid chatGuid) {
        guid = NetConfig.guid;
        this.name = name;
        this.message = message;
        this.chatGuid = chatGuid;
        timestamp = NetConfig.currectTimeLong;
    }


    public Guid guid;
    public string name;
    public string message;
    public Guid chatGuid;
    public long timestamp;


    internal Packet_Message_Client To_Packet_Message_Client () {
        return new Packet_Message_Client(message, chatGuid);
    }

}
