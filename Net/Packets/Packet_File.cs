namespace VoidNet;

internal class Packet_File : Jsonable {
    public Packet_File (string name, byte[] payload, Guid? guidTarget) {
        this.name = name;
        this.payload = payload;
        this.guidTarget = guidTarget;
    }

    public string name;
    public byte[] payload;
    public Guid? guidTarget;

}
