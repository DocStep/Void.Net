namespace VoidNet;


internal class Packet_Message_Server {
    [Newtonsoft.Json.JsonConstructor]
    protected Packet_Message_Server () { }
    public Packet_Message_Server (Guid chatGuid, string name, string message) {
        guid = NetConfig.guid;
        this.chatGuid = chatGuid;
        this.name = name;
        this.message = message;
        timestamp = NetConfig.currectTimeLong;
    }
    public Packet_Message_Server (Packet_Message_Client packet_Message_Client, string name) {
        guid = NetConfig.guid;
        chatGuid = packet_Message_Client.chatGuid;
        this.name = name;
        message = packet_Message_Client.message;
        timestamp = NetConfig.currectTimeLong;
    }


    public Guid guid;
    public Guid chatGuid;
    public string name;
    public string message;
    public long timestamp;


    internal Packet_Message_Client To_Packet_Message_Client () {
        return new Packet_Message_Client(message, chatGuid);
    }

}
