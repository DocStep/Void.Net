namespace VoidNet;

internal class Message_PasswordChange_Request : Message {
    [Newtonsoft.Json.JsonConstructor]
    public Message_PasswordChange_Request (string login, string password, string newPassword) {
        this.login = login;
        this.password = password;
        this.newPassword = newPassword;
    }
    public string login;
    public string password;
    public string newPassword;
}
