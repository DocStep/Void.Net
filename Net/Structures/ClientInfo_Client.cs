namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
internal class ClientInfo_Client {
    [Newtonsoft.Json.JsonConstructor]
    internal ClientInfo_Client () { }
    protected ClientInfo_Client (ClientInfo clientInfo) {
        guid = clientInfo.guid;
        //login = clientInfo.login;
    }

    internal Guid guid;
    //internal string login;

}
