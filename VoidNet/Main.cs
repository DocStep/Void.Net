using System.Runtime.InteropServices;

namespace VoidNet;

public partial class Main : Form {
    public Main (string name) {
        InitializeComponent();
        lib.EnableDarkMode(this.Handle);

        client = new NetClient(name);
        client.de_MessageReceived += AddMessage;
    }

    private NetServer server;
    private NetClient client;


    private async void Main_Load (object sender, EventArgs e) {
        server = new NetServer();
        _ = server.Start();

        _ = client.Connect();
        //new Task(async () => await server.Start()).Start();
        //new Task(async () => await client.Connect()).Start();

        Console.WriteLine();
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
        _ = client.Disconnect();
        client.de_MessageReceived -= AddMessage;
        Application.Exit();
    }

}
