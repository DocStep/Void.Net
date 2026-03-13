namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
internal class Packet_Sync_Finished {
    [Newtonsoft.Json.JsonConstructor]
    public Packet_Sync_Finished () { }
    internal Packet_Sync_Finished (int queue) {
        this.queue = queue;
    }

    internal int queue;

}
