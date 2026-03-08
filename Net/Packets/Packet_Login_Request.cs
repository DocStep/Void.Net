namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
internal class Packet_Login_Request {
    [Newtonsoft.Json.JsonConstructor]
    protected Packet_Login_Request () { }
    internal Packet_Login_Request (string netVersion, string login, string password, bool hostable) {
        this.netVersion = netVersion;
        this.login = login;
        this.password = password;
        this.hostable = hostable;
    }

    internal string netVersion;
    internal string login;
    internal string password;
    internal bool hostable;

}
