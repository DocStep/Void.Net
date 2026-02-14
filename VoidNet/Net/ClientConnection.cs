using System;
using System.Collections.Generic;
using System.Text;
using System.Net;
using System.Net.Sockets;

namespace VoidNet;


internal class ClientConnection {
    public string nickname;
    public TcpClient Client;
    public NetworkStream Stream;

    public ClientConnection (TcpClient client) {
        Client = client;
        Stream = client.GetStream();
    }
}

