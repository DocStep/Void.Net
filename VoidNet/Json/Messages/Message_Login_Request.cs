namespace VoidNet;

internal class Message_Login_Request : Message {
    [Newtonsoft.Json.JsonConstructor]
    public Message_Login_Request (string login, string password) {
        this.login = login;
        this.password = password;
    }
    public string login;
    public string password;
}
