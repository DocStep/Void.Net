namespace VoidNet;

internal class Message_LoginAccept : Jsonable {
    public Message_LoginAccept (int queue) {
        this.queue = queue;
    }
    public int queue;
}
