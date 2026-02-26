namespace VoidNet;

internal class Packet_Message_Server_All : Jsonable {
    public Packet_Message_Server_All (List<Packet_Message_Server> messages, Guid chatGuid) {
        this.chatGuid = chatGuid;
    }

    public List<Packet_Message_Server> messages = new List<Packet_Message_Server>();
    public Guid chatGuid;

}
