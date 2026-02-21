namespace VoidNet;

internal class Message_ChatServer : Jsonable {
    [Newtonsoft.Json.JsonConstructor]
    protected Message_ChatServer () { }
    public Message_ChatServer (string name, string message) {
        id = NetConfig.id;
        this.name = name;
        this.message = message;
        timestamp = NetConfig.currectTimeLong;
    }


    public long id;
    public string name;
    public string message;
    public long timestamp;

}
