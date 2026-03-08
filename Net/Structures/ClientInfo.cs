namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
internal class ClientInfo {
    [Newtonsoft.Json.JsonConstructor]
    internal ClientInfo () { }
    internal ClientInfo (string login, byte[] hash, byte[] salt) {
        guid = NetConfig.guid;
        this.login = login;
        this.hash = Convert.ToBase64String(hash);
        this.salt = Convert.ToBase64String(salt);
        timestampLastChange = NetConfig.currectTimeLong;
    }

    internal Guid guid;
    internal string login;
    internal string hash;
    internal string salt;
    [Newtonsoft.Json.JsonIgnore] internal bool hostable;
    internal long timestampLastChange;


    internal void ChangeName (string newName) {
        login = newName;
        timestampLastChange = NetConfig.currectTimeLong;
    }
    internal void ChangePassword (string newPassword) {
        //password = newPassword;
        timestampLastChange = NetConfig.currectTimeLong;
    }

    public override string ToString () {
        return login;
    }

}
