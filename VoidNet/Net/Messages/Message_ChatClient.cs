namespace VoidNet;

internal class Message_ChatClient : Message {
    public Message_ChatClient (string message) {
        this.message = message;
    }
    public string message;
}
