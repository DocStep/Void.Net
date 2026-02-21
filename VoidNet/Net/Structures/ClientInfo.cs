using System;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Text;

namespace VoidNet;


internal class ClientInfo : Jsonable {
    [Newtonsoft.Json.JsonConstructor]
    protected ClientInfo () { }
    public ClientInfo (string login, string password) {
        id = NetConfig.id;
        this.login = login;
        this.password = password;
        timestampLastChange = NetConfig.currectTimeLong;
    }

    public long id;
    public string login;
    public string password;
    public long timestampLastChange;


    internal void ChangeName (string newName) {
        login = newName;
        timestampLastChange = NetConfig.currectTimeLong;
    }
    internal void ChangePassword (string newPassword) {
        password = newPassword;
        timestampLastChange = NetConfig.currectTimeLong;
    }

}
