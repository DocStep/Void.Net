using System.Runtime.InteropServices;

namespace VoidNet;


internal partial class FormChat : NetForm {
    public FormChat () {
        InitializeComponent();
        ApplyTheme();
        //AcceptButton = SendButton;

        Text = Text + $" ({Config.config_nameV})";
        StatusText.Text = string.Empty;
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
            Send();
        }
    }
    private async void Send_Click (object sender, EventArgs e) {
        Send();
    }


    private async void Send () {
        if (!Program.Client.tcpClient.Connected) {
            Program.Client.LogWarning("! Not connected");
            return;
        }

        string text = TextField.Text;
        string textTrimed = text.Trim();
        if (string.IsNullOrEmpty(textTrimed)) return;

        if (textTrimed[0] == '/') {
            string command = text.Substring(1);
            if (command.Length == 0) return;

            string[] parts = command.Split(" ");
            switch (parts[0]) {
                case "cls":
                    Console.Clear();
                    break;
                case "clear":
                    MessagesList.Items.Clear();
                    break;
                case "file":
                    if (parts.Length < 2) return;

                    string path = command.Substring("file".Length+1);
                    if (!File.Exists(path)) return;
                    
                    TextField.Text = string.Empty;
                    string name = Path.GetFileName(path);
                    StatusText.Text = $"Sending {name}";
                    byte[] data = await File.ReadAllBytesAsync(path);
                    Message_File message_F = new Message_File(name, data);
                    await Program.Client.SendMessage_Shared(Program.Client.tcpClient, MessageTypes.File_Client, message_F.ToJson());
                    StatusText.Text = string.Empty;
                    return;
                default:
                    return;
            }
            TextField.Text = string.Empty;
            return;
        }


        await Program.Client.SendMessage_Shared(Program.Client.tcpClient, MessageTypes.Chat_Client, textTrimed);
        Console.WriteLine("string.Empty");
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


    private void FormChat_DragDrop (object sender, DragEventArgs e) {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;

        string[] items = (string[])e.Data.GetData(DataFormats.FileDrop);
        if (items.Length != 1) return;

        string path = items[0];
        if (!File.Exists(path)) return;

        TextField.Text = "/file " + path;
        TextField.Focus();
        Activate();
    }
    private void FormChat_DragEnter (object sender, DragEventArgs e) {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) {
            e.Effect = DragDropEffects.None;
            return;
        }

        string[] items = (string[])e.Data.GetData(DataFormats.FileDrop);

        if (items.Length != 1) {
            e.Effect = DragDropEffects.None;
            return;
        }

        if (File.Exists(items[0]))
            e.Effect = DragDropEffects.Copy;
        else
            e.Effect = DragDropEffects.None;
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
