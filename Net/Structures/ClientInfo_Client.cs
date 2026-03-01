using System;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Text;

namespace VoidNet;


internal class ClientInfo_Client {
    protected ClientInfo_Client (ClientInfo clientInfo) {
        guid = clientInfo.guid;
        login = clientInfo.login;
    }

    public Guid guid;
    public string login;

}
