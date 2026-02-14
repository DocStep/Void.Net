using System;
using System.Collections.Generic;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace VoidNet;


internal class NetServer {
    internal NetServer (Main form) {
        this.form = form;
    }
    Main form;

    internal const string name = "server";
    TcpListener listener;

    //public event Action<string> OnConnect;
    //public event Action<string> OnMessage;

    public async Task Start (int port) {
        listener = new TcpListener(IPAddress.Loopback, port);
        listener.Start();

        while (true) {
            TcpClient client = await listener.AcceptTcpClientAsync();
            form.AddMessage(name, "user" + " connected");
            _ = HandleClient(client);
        }
    }

    async Task HandleClient (TcpClient client) {
        try {
            var stream = client.GetStream();
            byte[] buffer = new byte[1024];

            int read;
            while ((read = await stream.ReadAsync(buffer, 0, buffer.Length)) > 0) {
                string message = Encoding.UTF8.GetString(buffer, 0, read);
                form?.Invoke(() =>
                    form.AddMessage(name, message)
                );
            }
        } catch (Exception ex) {
            form.AddMessage(name, "Error: " + ex.Message);
        } finally {
            form.AddMessage(name, "User disconnected");
            client.Close();
        }
    }

    /*async Task HandleClient (TcpClient client) {
        using var stream = client.GetStream();
        byte[] buffer = new byte[1024];

        int read = await stream.ReadAsync(buffer, 0, buffer.Length);
        string msg = Encoding.UTF8.GetString(buffer, 0, read);

        form.AddMessage("server", msg);
    }*/

}
