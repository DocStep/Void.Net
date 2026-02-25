namespace VoidNet;

internal class Packet_Message_Client : Jsonable {
    public Packet_Message_Client (string message) {
        this.message = message;
    }
    public string message;
}
