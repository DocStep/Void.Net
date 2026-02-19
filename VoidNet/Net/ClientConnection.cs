using System;
using System.Collections.Generic;
using System.Text;
using System.Net;
using System.Net.Sockets;

namespace VoidNet;


internal class ClientConnection {
    public ClientConnection (TcpClient client) {
        Client = client;
        //Stream = client.GetStream();
    }

    public long id;
    public string name;
    public TcpClient Client;
    public NetworkStream Stream;

}

