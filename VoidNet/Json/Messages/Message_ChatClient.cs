namespace VoidNet;

internal class Message_ChatClient : Message {
    [Newtonsoft.Json.JsonConstructor]
    public Message_ChatClient (string message) {
        this.message = message;
    }
    public string message;
}
