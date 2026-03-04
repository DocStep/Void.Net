namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
internal class Packet_Room_Messages {
    [Newtonsoft.Json.JsonConstructor]
    protected Packet_Room_Messages () { }
    internal Packet_Room_Messages (Guid chatGuid, List<Packet_Chat_Server> Messages) {
        this.chatGuid = chatGuid;
        this.Messages = Messages;
    }

    internal Guid chatGuid;
    internal List<Packet_Chat_Server> Messages;

}
