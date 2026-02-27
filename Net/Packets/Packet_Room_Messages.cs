namespace VoidNet;


internal class Packet_Room_Messages : Jsonable {
    [Newtonsoft.Json.JsonConstructor]
    protected Packet_Room_Messages () { }
    public Packet_Room_Messages (Guid chatGuid, List<Packet_Message_Server> Messages) {
        this.chatGuid = chatGuid;
        this.Messages = Messages;
    }

    public Guid chatGuid;
    public List<Packet_Message_Server> Messages;

}
