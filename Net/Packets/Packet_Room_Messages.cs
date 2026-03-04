namespace VoidNet;


internal class Packet_Room_Messages {
    [Newtonsoft.Json.JsonConstructor]
    protected Packet_Room_Messages () { }
    public Packet_Room_Messages (Guid chatGuid, List<Packet_Chat_Server> Messages) {
        this.chatGuid = chatGuid;
        this.Messages = Messages;
    }

    public Guid chatGuid;
    public List<Packet_Chat_Server> Messages;

}
