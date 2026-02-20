namespace VoidNet;

internal class Message_LoginRequest : Jsonable {
    public Message_LoginRequest (string login, string password) {
        this.login = login;
        this.password = password;
    }
    public string login;
    public string password;
}
