namespace VoidNet;

internal class Packet_File : Jsonable {
    public Packet_File (string name, byte[] payload, Guid chatGuid) {
        this.name = name;
        this.payload = payload;
        this.chatGuid = chatGuid;
    }

    public string name;
    public byte[] payload;
    public Guid chatGuid;

}
