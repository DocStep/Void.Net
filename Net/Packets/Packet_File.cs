namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
public class Packet_File {
    [Newtonsoft.Json.JsonConstructor]
    public Packet_File () { }
    public Packet_File (string name, byte[] payload, Guid chatGuid) {
        this.name = name;
        this.cypher = Crypt.Encrypt(payload);
        this.chatGuid = chatGuid;
    }

    public string name;
    public byte[] cypher;
    public Guid chatGuid;

}
