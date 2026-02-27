namespace VoidNet;

internal class Packet_Login_Finished : Jsonable {
    public Packet_Login_Finished (int queue) {
        this.queue = queue;
    }

    public int queue;
    public string message;

}
