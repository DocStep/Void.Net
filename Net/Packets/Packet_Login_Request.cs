namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
internal class Packet_Login_Request {
    [Newtonsoft.Json.JsonConstructor]
    protected Packet_Login_Request () { }
    internal Packet_Login_Request (string login, string password) {
        this.login = login;
        this.password = password;
    }

    internal string login;
    internal string password;

}
