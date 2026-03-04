namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
internal class Packet_Chat_Server {
    [Newtonsoft.Json.JsonConstructor]
    protected Packet_Chat_Server () { }
    internal Packet_Chat_Server (string message, Guid userGuid, Guid chatGuid) {
        guid = NetConfig.guid;
        this.chatGuid = chatGuid;
        this.userGuid = userGuid;
        this.message = message;
        timestamp = NetConfig.currectTimeLong;
    }
    internal Packet_Chat_Server (Packet_Chat_Client packet_Message_Client, Guid userGuid) {
        guid = NetConfig.guid;
        chatGuid = packet_Message_Client.chatGuid;
        this.userGuid = userGuid;
        message = packet_Message_Client.message;
        timestamp = NetConfig.currectTimeLong;
    }


    internal Guid guid;
    internal Guid chatGuid;
    internal Guid userGuid;
    internal string message;
    internal long timestamp;


    internal Packet_Chat_Client To_Packet_Message_Client () {
        return new Packet_Chat_Client(message, chatGuid);
    }

}
