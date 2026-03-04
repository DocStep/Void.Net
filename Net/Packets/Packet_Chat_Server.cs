namespace VoidNet;


internal class Packet_Chat_Server {
    [Newtonsoft.Json.JsonConstructor]
    protected Packet_Chat_Server () { }
    public Packet_Chat_Server (Guid chatGuid, Guid userGuid, string message) {
        guid = NetConfig.guid;
        this.chatGuid = chatGuid;
        this.userGuid = userGuid;
        this.message = message;
        timestamp = NetConfig.currectTimeLong;
    }
    public Packet_Chat_Server (Packet_Chat_Client packet_Message_Client, Guid userGuid) {
        guid = NetConfig.guid;
        chatGuid = packet_Message_Client.chatGuid;
        this.userGuid = userGuid;
        message = packet_Message_Client.message;
        timestamp = NetConfig.currectTimeLong;
    }


    public Guid guid;
    public Guid chatGuid;
    public Guid userGuid;
    public string message;
    public long timestamp;


    internal Packet_Chat_Client To_Packet_Message_Client () {
        return new Packet_Chat_Client(message, chatGuid);
    }

}
