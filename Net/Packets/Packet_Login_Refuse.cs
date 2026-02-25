namespace VoidNet;

internal class Packet_Login_Refuse : Jsonable {
    public Packet_Login_Refuse (string message) {
        this.message = message;
    }
    public string message;
}
