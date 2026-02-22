namespace VoidNet;

internal class Message_ServerMessage : Jsonable {
    public Message_ServerMessage (string message) {
        this.message = message;
    }
    public string message;
}
