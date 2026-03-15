namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
public class ClientInfo_Client {
    [Newtonsoft.Json.JsonConstructor]
    public ClientInfo_Client () { }
    protected ClientInfo_Client (ClientInfo clientInfo) {
        guid = clientInfo.guid;
        //login = clientInfo.login;
    }

    public Guid guid;
    //public string login;

}
