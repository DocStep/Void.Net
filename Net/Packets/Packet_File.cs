namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
internal class Packet_File {
    [Newtonsoft.Json.JsonConstructor]
    protected Packet_File () { }
    internal Packet_File (string name, byte[] payload, Guid chatGuid) {
        this.name = name;
        this.cypher = Crypt.Encrypt(payload);
        this.chatGuid = chatGuid;
    }

    internal string name;
    internal byte[] cypher;
    internal Guid chatGuid;

}
