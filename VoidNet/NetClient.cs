using System;
using System.Collections.Generic;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace VoidNet;


internal class NetClient {
    internal NetClient (string name) {
        this.name = name;
    }
    string name;

    public async Task Send (string message, int port) {
        using var client = new TcpClient();
        await client.ConnectAsync("127.0.0.1", port);

        byte[] data = Encoding.UTF8.GetBytes(message);
        await client.GetStream().WriteAsync(data, 0, data.Length);
    }



    //internal void Send () {
    //    string message = "Hello";
    //    using (TcpClient client = new TcpClient("127.0.0.1", port)) {
    //        NetworkStream stream = client.GetStream();
    //        byte[] data = Encoding.UTF8.GetBytes(message);
    //        stream.Write(data, 0, data.Length);
    //    }
    //}

}
