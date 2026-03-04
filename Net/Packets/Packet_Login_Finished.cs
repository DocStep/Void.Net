namespace VoidNet;

internal class Packet_Login_Finished {
    public Packet_Login_Finished (string message, int queue) {
        this.message = message;
        this.queue = queue;
    }

    public int queue;
    public string message;

}
