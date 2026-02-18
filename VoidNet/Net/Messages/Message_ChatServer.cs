namespace VoidNet;

internal class Message_ChatServer : Message {
    public Message_ChatServer (string name, string message) {
        this.name = name;
        this.message = message;
        timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    }
    public string name;
    public string message;
    public long timestamp;
}
