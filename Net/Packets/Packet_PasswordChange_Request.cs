namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
public class Packet_PasswordChange_Request {
    [Newtonsoft.Json.JsonConstructor]
    public Packet_PasswordChange_Request () { }
    public Packet_PasswordChange_Request (string login, string password, string newPassword) {
        this.login = login;
        this.password = password;
        this.newPassword = newPassword;
    }

    public string login;
    public string password;
    public string newPassword;

}
