namespace VoidNet;

internal class Message_ServerMessage : Message {
    public Message_ServerMessage (string message) {
        this.message = message;
    }
    public string message;
}
