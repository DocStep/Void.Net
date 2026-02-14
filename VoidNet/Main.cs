using System.Runtime.InteropServices;

namespace VoidNet;

public partial class Main : Form {
    public Main (string name) {
        InitializeComponent();
        lib.EnableDarkMode(this.Handle);
        client = new NetClient(name);
    }

    internal NetServer server;
    internal NetClient client;



    internal async Task Init () {
        client.de_MessageReceived += AddMessage;
        _ = client.Connect();

        for (int i = 0; i < 10; i++) {
            if (client.client.Connected) break;
            else {
                client.Log($"Waiting for {NetServer.name}...{i+1}");
                await Task.Delay(100);
            } 
        }
        
        if (!client.client.Connected) {
            server = new NetServer();
            _ = server.Start();
        }
    }


    private void TextField_KeyDown (object sender, KeyEventArgs e) {
        if (e.KeyCode == Keys.Enter) {
            e.Handled = true;
            e.SuppressKeyPress = true;
            SendMessage();
        }
    }
    private async void Send_Click (object sender, EventArgs e) {
        SendMessage();
    }

    private async void SendMessage () {
        string text = TextField.Text;
        if (string.IsNullOrEmpty(text)) return;

        await NetClient.SendMessage(client.client.GetStream(), MessageTypes.Chat, text);
        TextField.Text = string.Empty;
    }



    internal void AddMessage (string user, string message) {
        MessagesList.Items.Add(lib.ToLineFormat(user, message));
    }



    protected override void OnFormClosed (FormClosedEventArgs e) {
        base.OnFormClosed(e);

        client.de_MessageReceived -= AddMessage;
        client.Disconnect();

        server?.de_OnExit?.Invoke();

        Application.Exit();
    }

}
