using System.Runtime.InteropServices;

namespace VoidNet;


internal partial class FormChat : NetForm {
    public FormChat () {
        InitializeComponent();
        ApplyTheme();

        Text = Text + $" ({Config.config_nameV})";
        MessagesList.Items.Clear();
        Program.Client.de_ChatServer += ChatServer_Received;
        Program.Client.de_Sync_ChatServerAll += Sync_ChatServerAll_Received;
        Program.Client.de_ServerMessage += ServerMessage_Received;

        //Program.Client.de_Disconnected += Disconnected;
        //de_OnConnectionTry += client.de_TryConnect;
    }


    //internal NetClient client;
    //private Server.NetServer server;
    internal Action<string> de_OnConnectionTry;
    internal Action de_Exit;

    private DateTime lastDate = new DateTime();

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

        await Program.Client.SendMessage_Shared(Program.Client.tcpClient, MessageTypes.ChatClient, text);
        TextField.Text = string.Empty;
    }



    internal void ChatServer_Received (Message_ChatServer messageCR) {
        if (InvokeRequired) {
            Invoke(() => ChatServer_Received(messageCR));
            return;
        }

        AddMessage(messageCR);
    }
    internal void Sync_ChatServerAll_Received (List<Message_ChatServer> message_CSA) {
        if (InvokeRequired) {
            Invoke(() => Sync_ChatServerAll_Received(message_CSA));
            return;
        }

        for (int i = 0; i < message_CSA.Count; i++) {
            AddMessage(message_CSA[i]);
        }
    }

    internal void ServerMessage_Received (Message_ServerMessage message_SM) {
        if (InvokeRequired) {
            Invoke(() => ServerMessage_Received(message_SM));
            return;
        }
        
        AddMessage(NetConfig.ToLineFormat(Server.NetServer.nameConsole, message_SM.message));
    }


    internal void AddMessage (Message_ChatServer messageCR) {
        DateTime date = NetConfig.long_time(messageCR.timestamp);
        if (lastDate.Day < date.Day) {
            lastDate = date;
            AddMessage(date.ToString("yy/M/d"));
        }
        AddMessage(NetConfig.ToLineFormat(messageCR));
    }
    internal void AddMessage (string message) {
        MessagesList.Items.Add(message);
        ScrollDown();
    }

    internal void ScrollDown () {
        MessagesList.TopIndex = MessagesList.Items.Count-1;
    }

    /*private void Disconnected () {
        if (InvokeRequired) {
            Invoke(Disconnected);
            return;
        }

        //Hide();
        //MessagesList.Items.Clear();
        Dispose();
    }*/

}
