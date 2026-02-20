namespace VoidNet;

internal class Message_ChatServer : Jsonable {
    public Message_ChatServer (string name, string message) {
        this.name = name;
        this.message = message;
        timestamp = NetConfig.currectTimeLong;
    }
    public string name;
    public string message;
    public long timestamp;
}
