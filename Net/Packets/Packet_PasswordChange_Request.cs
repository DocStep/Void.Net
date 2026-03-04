namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
internal class Packet_PasswordChange_Request {
    [Newtonsoft.Json.JsonConstructor]
    protected Packet_PasswordChange_Request () { }
    internal Packet_PasswordChange_Request (string login, string password, string newPassword) {
        this.login = login;
        this.password = password;
        this.newPassword = newPassword;
    }

    internal string login;
    internal string password;
    internal string newPassword;

}
