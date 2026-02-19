namespace VoidNet;

internal class Message_LoginRefuse : Message {
    public Message_LoginRefuse (string message) {
        this.message = message;
    }
    public string message;
}
