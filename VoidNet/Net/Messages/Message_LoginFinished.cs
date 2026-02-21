namespace VoidNet;

internal class Message_LoginFinished : Jsonable {
    public Message_LoginFinished (int queue) {
        this.queue = queue;
    }
    public int queue;
}
