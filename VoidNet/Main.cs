using System.Runtime.InteropServices;

namespace VoidNet;


public partial class Main : Form {
    public Main (string name) {
        InitializeComponent();
        lib.EnableDarkMode(this.Handle);

        MessagesList.Items.Clear();
        Text = Text + $" ({name})";
        client = new NetClient(this, name);
        client.de_MessageReceived += AddMessage;
        client.de_ScrollDown += ScrollDown;
        client.de_Close += Exit;

        //de_OnConnectionTry += client.de_TryConnect;
    }

    internal NetClient client;
    //private Server.NetServer server;
    internal Action<string> de_OnConnectionTry;
    internal Action de_Exit;


    /*internal async Task<bool> Init () {
        _ = client.Connect();

        /// Try Connect
        if (await TryConnect()) return true;

        /// Host Server
        await Server.NetServer.StartServer(client);

        /// Try Connect Again
        return await TryConnect();
    }*/


    /*private async Task<bool> TryConnect () {
        for (int i = 0; i < NetClient.attemptsFind; i++) {
            if (client.tcpClient.Connected) {
                Config.ConfigSave(client);
                return true;
            } else {
                string connectionLog = $"Waiting for {Server.NetServer.nameConsole}...{i+1}";
                de_OnConnectionTry?.Invoke(connectionLog);
                client.Log(connectionLog);
                await Task.Delay(100);
            }
        }
        return false;
    }*/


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
        if (!client.tcpClient.Connected) {
            client.Log("! Not connected");
            return;
        }
        string text = TextField.Text;
        string textTrimmed = text.Trim();
        if (string.IsNullOrEmpty(textTrimmed)) return;

        await NetClient.SendMessage(client.tcpClient.GetStream(), MessageTypes.Chat, text);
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

        de_Exit?.Invoke();

        Exit();
    }

}
