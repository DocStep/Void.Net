namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
internal class Packet_Login_Finished {
    [Newtonsoft.Json.JsonConstructor]
    protected Packet_Login_Finished () { }
    internal Packet_Login_Finished (int queue) {
        this.queue = queue;
    }

    internal int queue;

}
