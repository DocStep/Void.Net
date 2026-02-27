using System.Runtime.InteropServices;

namespace VoidNet;


internal partial class FormChat : NetForm {
    internal FormChat () {
        InitializeComponent();
        ApplyTheme();
        //AcceptButton = SendButton;

        Text = Text + $" ({Config.config_nameV})";
        StatusText.Text = string.Empty;
        //MessagesList.Items.Clear();

        Program.Client.de_Chat_Server += Chat_Server_Received;
        Program.Client.de_Sync_Rooms += Sync_Chat_Server_All_Received;
        Program.Client.de_File_Server += Server_Status_Received;
        Program.Client.de_File_Server_Finished += File_Download_Finished;

        Program.Client.de_Chat_ServerNotification += Chat_ServerNotification_Received;
        Program.Client.de_Server_Message_Status += Server_Status_Received;

        Console.WriteLine($"INIT FormChat");
    }
    /*internal void Reset () {
        MessagesList.Items.Clear();
        StatusText.Text = string.Empty;
    }*/
    /*internal void HideForm () {
        Hide();
        Reset();
    }*/


    private void FormChat_FormClosing (object sender, FormClosingEventArgs e) {
        Exit();
    }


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
                //case "clear":
                //    MessagesList.Items.Clear();
                //    break;
                case "file":
                    if (parts.Length < 2) return;

                    string path = command.Substring("file".Length+1);
                    if (!File.Exists(path)) return;

                    TextField.Text = string.Empty;
                    {
                        Dirs.DirectoryExists(Dirs.filesFolder);
                        string pathNew = Path.Combine(Dirs.fileFolderPath, Path.GetFileName(path));
                        if (!Path.Equals(path, pathNew))
                            File.Copy(path, pathNew, false);

                        string name = Path.GetFileName(path);
                        StatusText.Text = "Sending " + name;
                        byte[] data = await File.ReadAllBytesAsync(path);

                        Guid guidTarget = Program.Client.getChatGuid();
                        Packet_File packet_File = new Packet_File(name, data, guidTarget);
                        string json = packet_File.ToJson();
                        await Program.Client.SendMessage_Shared(Program.Client.tcpClient, PacketTypes.File_Client, json.ToPayload());
                        StatusText.Text = string.Empty;
                    }
                    return;
                default:
                    return;
            }
            TextField.Text = string.Empty;
            return;
        }

        Guid guid = Program.Client.getChatGuid();
        Console.WriteLine(guid);
        Packet_Message_Client packet_Message_Client = new Packet_Message_Client(textTrimed, guid);
        await Program.Client.SendMessage_Shared(Program.Client.tcpClient, PacketTypes.Chat_Client, packet_Message_Client.ToJson().ToPayload());
        TextField.Text = string.Empty;
    }



    internal void Chat_Server_Received (Packet_Message_Server packet_Message_Server) {
        if (InvokeRequired) {
            Invoke(() => Chat_Server_Received(packet_Message_Server));
            return;
        }

        AddMessage(packet_Message_Server);
    }
    internal void Sync_Chat_Server_All_Received (Room room) {
        if (InvokeRequired) {
            Invoke(() => Sync_Chat_Server_All_Received(room));
            return;
        }

        if (MessagesList.IsHandleCreated) {
            MessagesList.Items.Clear();
            Console.WriteLine($"CLEAR");
        }

        Console.WriteLine($"PASS {room.Messages.Count}");

        int csI = 0;
        int rtI = 0;
        while (csI < room.Messages.Count || rtI < Program.Client.ChatMessages_RT.Count) {
            Console.WriteLine($"RESOLVING");
            if (csI < room.Messages.Count && rtI < Program.Client.ChatMessages_RT.Count) {
                if (room.Messages[csI].timestamp < Program.Client.ChatMessages_RT[rtI].timestamp) {
                    AddMessage(room.Messages[csI]);
                    csI++;
                } else {
                    AddMessage(Program.Client.ChatMessages_RT[rtI]);
                    rtI++;
                }
            } else {
                if (csI < room.Messages.Count) {
                    AddMessage(room.Messages[csI]);
                    csI++;
                } else {
                    AddMessage(Program.Client.ChatMessages_RT[rtI]);
                    rtI++;
                }
            }
        }
    }

    internal void Chat_ServerNotification_Received (string message) {
        if (InvokeRequired) {
            Invoke(() => Chat_ServerNotification_Received(message));
            return;
        }

        ChatMessage_RT chatMessage_RT = new ChatMessage_RT(message);
        Program.Client.ChatMessages_RT.Add(chatMessage_RT);
        AddMessage(chatMessage_RT);
    }

    internal void Server_Status_Received (string message) {
        if (InvokeRequired) {
            Invoke(() => Server_Status_Received(message));
            return;
        }

        StatusText.Text = message;
    }

    internal void File_Download_Finished (string message) {
        if (InvokeRequired) {
            Invoke(() => File_Download_Finished(message));
            return;
        }

        StatusText.Text = string.Empty;
        AddMessage("Downloaded " + message);
    }

    internal void AddMessage (Packet_Message_Server messageCR) {
        DateTime date = NetConfig.long_time(messageCR.timestamp);
        if (lastDate.Day < date.Day) {
            lastDate = date;
            AddMessage(date.ToString("yy/M/d"));
        }
        AddMessage(NetConfig.ToLineFormat(messageCR));
    }
    internal void AddMessage (ChatMessage_RT chatMessage_RT) {
        AddMessage(NetConfig.ToLineFormat(Server.NetServer.nameConsole, chatMessage_RT.message));
    }
    internal void AddMessage (string message) {
        Console.WriteLine($"ADD {message}");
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


}
