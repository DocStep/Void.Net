namespace VoidNet;

internal class Message_LoginRefuse : Jsonable {
    public Message_LoginRefuse (string message) {
        this.message = message;
    }
    public string message;
}
