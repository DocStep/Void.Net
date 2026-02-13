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

    TcpListener listener;

    public event Action<string> OnMessage;

    public async Task Start (int port) {
        listener = new TcpListener(IPAddress.Loopback, port);
        listener.Start();

        while (true) {
            var client = await listener.AcceptTcpClientAsync();
            _ = Handle(client);
        }
    }

    async Task Handle (TcpClient client) {
        using var stream = client.GetStream();
        byte[] buffer = new byte[1024];

        int read = await stream.ReadAsync(buffer, 0, buffer.Length);
        string msg = Encoding.UTF8.GetString(buffer, 0, read);

        form.Invoke(() => {
            form.AddMessage("server:", msg);
        });
    }

    /*internal NetServer (Main form) {
        this.form = form;
    }
    Main form;

    TcpListener listener;
    Thread listenThread;

    internal void Start () {
        listener = new TcpListener(IPAddress.Any, 5000);
        listener.Start();

        listenThread = new Thread(ListenLoop);
        listenThread.IsBackground = true;
        listenThread.Start();
    }

    void ListenLoop () {
        while (true) {
            TcpClient client = listener.AcceptTcpClient();
            Thread clientThread = new Thread(() => HandleClient(client));
            clientThread.IsBackground = true;
            clientThread.Start();
        }
    }

    void HandleClient (TcpClient client) {
        NetworkStream stream = client.GetStream();
        byte[] buffer = new byte[1024];

        int bytesRead = stream.Read(buffer, 0, buffer.Length);
        string message = Encoding.UTF8.GetString(buffer, 0, bytesRead);

        form.Invoke (() => {
            form.AddMessage("some user", message);
        });

        client.Close();
    }*/

}
