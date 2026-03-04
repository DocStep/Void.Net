namespace VoidNet;

internal class Packet_ServerMessage {
    public Packet_ServerMessage (string message) {
        this.message = message;
    }

    public Guid chatGuid;
    public string message;

}
