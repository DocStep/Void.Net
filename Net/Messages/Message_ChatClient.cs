namespace VoidNet;

internal class Message_ChatClient : Jsonable {
    public Message_ChatClient (string message) {
        this.message = message;
    }
    public string message;
}
