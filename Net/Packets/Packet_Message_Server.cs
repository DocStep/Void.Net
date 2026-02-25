namespace VoidNet;

internal class Packet_Message_Server : Jsonable {
    [Newtonsoft.Json.JsonConstructor]
    protected Packet_Message_Server () { }
    public Packet_Message_Server (string name, string message) {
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
