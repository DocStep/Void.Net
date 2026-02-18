using System.Runtime.InteropServices;

namespace VoidNet;


public partial class FormChat : Form {
    public FormChat () {
        InitializeComponent();
        lib.EnableDarkMode(this.Handle);

        Text = Text + $" ({Config.config_nameV})";
        MessagesList.Items.Clear();
        Program.Client.de_ChatServerReceived += ChatServerReceived;
        Program.Client.de_ServerMessageReceived += ServerMessageReceived;
        //de_OnConnectionTry += client.de_TryConnect;
    }

    //internal NetClient client;
    //private Server.NetServer server;
    internal Action<string> de_OnConnectionTry;
    internal Action de_Exit;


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
        string text = TextField.Text.Trim();
        if (string.IsNullOrEmpty(text)) return;

        if (text[0] == '/') {
            string command = text.Substring(1);
            switch (command) {
                case "cls":
                    Console.Clear();
                    break;
                case "clear":
                    MessagesList.Items.Clear();
                    break;
            }
            TextField.Text = string.Empty;
            return;
        }


        if (!Program.Client.tcpClient.Connected) {
            Program.Client.LogWarning("! Not connected");
            return;
        }

        await NetClient.SendMessage(Program.Client.tcpClient.GetStream(), MessageTypes.ChatClient, text);
        TextField.Text = string.Empty;
    }



    internal void ChatServerReceived (Message_ChatServer messageCR) {
        if (InvokeRequired) {
            Invoke(() => ChatServerReceived(messageCR));
            return;
        }

        AddMessage(NetConfig.ToLineFormat(messageCR));
    }

    internal void ServerMessageReceived (string message) {
        if (InvokeRequired) {
            Invoke(() => ServerMessageReceived(message));
            return;
        }

        AddMessage(NetConfig.ToLineFormat(Server.NetServer.nameConsole, message));
    }


    internal void AddMessage (string message) {
        MessagesList.Items.Add(message);
        ScrollDown();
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
        Program.Client.Disconnect();

        de_Exit?.Invoke();

        Exit();
    }

}
