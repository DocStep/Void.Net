using System.Runtime.InteropServices;

namespace VoidNet;


public partial class Main : Form {
    public Main (string name) {
        InitializeComponent();
        lib.EnableDarkMode(this.Handle);

        MessagesList.Items.Clear();
        Text = Text + $" ({name})";
        client = new NetClient(name);
        client.de_ScrollDown += ScrollDown;
        client.de_Close += Exit;
    }

    internal NetServer server;
    internal NetClient client;
    internal Action<string> de_OnConnectionTry;


    internal async Task Init () {
        client.de_MessageReceived += AddMessage;
        _ = client.Connect();

        for (int i = 0; i < NetClient.attempts; i++) {
            if (client.client.Connected) break;
            else {
                string connectionLog = $"Waiting for {NetServer.nameConsole}...{i+1}";
                de_OnConnectionTry?.Invoke(connectionLog);
                client.Log(connectionLog);
                await Task.Delay(100);
            } 
        }

        client.Log($"Connected: {client.client.Connected}");
        if (!client.client.Connected) {
            server = new NetServer();
            _ = server.Start();
        }

        client.ConfigSave(client.nickname);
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
        string textTrimmed = text.Trim();
        if (string.IsNullOrEmpty(textTrimmed)) return;

        await NetClient.SendMessage(client.client.GetStream(), MessageTypes.Chat, text);
        TextField.Text = string.Empty;
    }



    internal void AddMessage (string user, string message) {
        MessagesList.Items.Add(lib.ToLineFormat(user, message));
    }


    internal void ScrollDown () {
        MessagesList.TopIndex = MessagesList.Items.Count-1;
    }



    internal void Exit () {
        Application.Exit();
    }


    protected override void OnFormClosed (FormClosedEventArgs e) {
        base.OnFormClosed(e);

        //client.de_MessageReceived -= AddMessage;
        client.Disconnect();

        server?.de_OnExit?.Invoke();

        Exit();
    }

}
