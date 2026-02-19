namespace VoidNet;

internal class Message_LoginRequest : Message {
    public Message_LoginRequest (string login, string password) {
        this.login = login;
        this.password = password;
    }
    public string login;
    public string password;
}
