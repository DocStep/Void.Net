namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
public class ClientInfo {
    [Newtonsoft.Json.JsonConstructor]
    public ClientInfo () { }
    public ClientInfo (string login, byte[] hash, byte[] salt) {
        guid = NetConfig.guid;
        this.login = login;
        this.name = login;
        this.hash = Convert.ToBase64String(hash);
        this.salt = Convert.ToBase64String(salt);
        this.hashIterations = PasswordHasher.HashIterations;
        timestampLastChange = NetConfig.currectTimeLong;
    }

    public Guid guid;
    public string login;
    public string name;
    public string hash;
    public string salt;
    /// PBKDF2 iteration count used for hash; 0 = legacy accounts (100k).
    public int hashIterations;
    public string colorUser = "DarkGray";
    public string colorChat = "MediumPurple";
    /// Base64 encoded avatar image; empty means use the placeholder.
    public string avatar = string.Empty;
    [Newtonsoft.Json.JsonIgnore] public bool hostable;
    public long timestampLastChange;


    public void ChangeName (string newName) {
        login = newName;
        timestampLastChange = NetConfig.currectTimeLong;
    }
    public void ChangePassword (string newPassword) {
        //password = newPassword;
        timestampLastChange = NetConfig.currectTimeLong;
    }

    public override string ToString () {
        return name;
    }

}
