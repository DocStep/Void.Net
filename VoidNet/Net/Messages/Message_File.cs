namespace VoidNet;

internal class Message_File : Jsonable {
    public Message_File (string name, byte[] payload) {
        this.name = name;
        this.payload = payload;
    }

    public string name;
    public byte[] payload;

}
