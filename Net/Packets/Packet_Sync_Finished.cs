namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
public class Packet_Sync_Finished {
    [Newtonsoft.Json.JsonConstructor]
    public Packet_Sync_Finished () { }
    public Packet_Sync_Finished (int queue) {
        this.queue = queue;
    }

    public int queue;

}
