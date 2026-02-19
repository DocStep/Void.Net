namespace VoidNet;

internal class Message_Login_Accept : Message {
    public Message_Login_Accept (int queue) {
        this.queue = queue;
    }
    public int queue;
}
