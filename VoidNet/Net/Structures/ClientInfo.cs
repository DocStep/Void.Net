using System;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Text;

namespace VoidNet;


internal class ClientInfo : Jsonable {
    /// <summary> Do not use. Use: public ClientInfo (string login, string password) </summary>
    [Newtonsoft.Json.JsonConstructor]
    public ClientInfo () { }
    public ClientInfo (string login, string password) {
        id = RandomNumberGenerator.GetInt32(0, int.MaxValue);
        this.login = login;
        this.password = password;
        lastChange_timestamp = NetConfig.currectTimeLong;
    }

    public int id;
    public string login;
    public string password;
    public long lastChange_timestamp;


    internal void ChangeName (string newName) {
        login = newName;
        lastChange_timestamp = NetConfig.currectTimeLong;
    }
    internal void ChangePassword (string newPassword) {
        password = newPassword;
        lastChange_timestamp = NetConfig.currectTimeLong;
    }

}
