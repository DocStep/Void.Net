namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
public class Packet_Login_Request {
    [Newtonsoft.Json.JsonConstructor]
    public Packet_Login_Request () { }
    public Packet_Login_Request (string netVersion, string login, string password, bool hostable) {
        this.netVersion = netVersion;
        this.login = login;
        this.password = password;
        this.hostable = hostable;
    }

    public string netVersion;
    public string login;
    public string password;
    public bool hostable;

}
