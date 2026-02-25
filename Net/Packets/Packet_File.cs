namespace VoidNet;

internal class Packet_File : Jsonable {
    public Packet_File (string name, byte[] payload) {
        this.name = name;
        this.payload = payload;
    }

    public string name;
    public byte[] payload;

}
