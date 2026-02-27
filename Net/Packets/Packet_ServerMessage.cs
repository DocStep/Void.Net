namespace VoidNet;

internal class Packet_ServerMessage : Jsonable {
    public Packet_ServerMessage (string message) {
        this.message = message;
    }

    public string message;

}
