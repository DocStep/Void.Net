namespace VoidNet;

internal class Message_ChatServer : Message {
    [Newtonsoft.Json.JsonConstructor]
    public Message_ChatServer (string name, string message) {
        this.name = name;
        this.message = message;
    }
    public string name;
    public string message;
}
