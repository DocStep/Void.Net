namespace VoidNet;

internal class Message_LoginAccept : Message {
    public Message_LoginAccept (int queue) {
        this.queue = queue;
    }
    public int queue;
}
