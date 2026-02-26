using System;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Text;

namespace VoidNet;


internal class ClientInfo : Jsonable {
    [Newtonsoft.Json.JsonConstructor]
    protected ClientInfo () { }
    /*public ClientInfo (string login, string hash, string salt) {
        guid = NetConfig.guid;
        this.login = login;
        this.hash = hash;
        this.salt = salt;
        timestampLastChange = NetConfig.currectTimeLong;
    }*/
    public ClientInfo (string login, byte[] hash, byte[] salt) {
        guid = NetConfig.guid;
        this.login = login;
        this.hash = Convert.ToBase64String(hash);
        this.salt = Convert.ToBase64String(salt);
        timestampLastChange = NetConfig.currectTimeLong;
    }

    public Guid guid;
    public string login;
    public string hash;
    public string salt;
    //public string password;
    public long timestampLastChange;


    internal void ChangeName (string newName) {
        login = newName;
        timestampLastChange = NetConfig.currectTimeLong;
    }
    internal void ChangePassword (string newPassword) {
        //password = newPassword;
        timestampLastChange = NetConfig.currectTimeLong;
    }

}
