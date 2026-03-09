using System.Runtime.InteropServices;

namespace VoidNet;


internal partial class FormChat : NetForm {
    internal FormChat () {
        InitializeComponent();
        ApplyTheme();

        Size = new Size(Program.Client.Config.width, Program.Client.Config.height);
        Program.Client.de_Rehost += Reset;

        Program.Client.de_Sync_Rooms += Sync_Server_Room_Received;

        Program.Client.de_Server_Room_Add += Room_Add;
        Program.Client.de_Server_Room_All += Room_All;
        Program.Client.de_Server_Room_Remove += Room_Remove;

        Program.Client.de_Chat_Server += Chat_Message_Server_Received;
        Program.Client.de_Chat_ServerMessage += Chat_ServerMessage_Received;

        Program.Client.de_Server_Message_Status += Server_Status_Received;

        Program.Client.de_File_Server += Server_Status_Received;
        Program.Client.de_File_Server_Finished += Server_Status_Received;


        ToolStripMenuItem item_deleteRoom = new ToolStripMenuItem(NetConfig.message_deleteRoom);
        item_deleteRoom.Click += RoomDelete;
        roomContextMenu.Items.Add(item_deleteRoom);
    }

    new internal void Show () {
        base.Show();

        Text = $"{NetConfig.NameChat} ({Program.Client.Config.login})";
        StatusText.Text = string.Empty;
    }
    new internal void Hide () {
        base.Hide();

        Reset();
        StatusText.Text = string.Empty;
    }
    void Reset () {
        RoomsList.Items.Clear();
        MessagesList.Items.Clear();
    }

    private bool _isShuttingDown;
    private void FormChat_FormClosing (object sender, FormClosingEventArgs e) {
        if (_isShuttingDown) return;
        e.Cancel = true;
        _isShuttingDown = true;
        Exit();
    }
    private async Task ShutdownAsync () {
        Program.Client.Disconnect();
    }

    private DateTime lastDate;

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
                case "users":
                    Program.Client.Console_WriteUsers();
                    break;
                case "rooms":
                    Program.Client.Console_WriteRooms();
                    break;
                case "file": {
                        if (parts.Length < 2) return;

                        string path = command.Substring("file".Length+1);
                        if (!File.Exists(path)) return;

                        TextField.Text = string.Empty;

                        Guid guidTarget = getSelectedChatGuid();
                        string guidTargetString = guidTarget.ToString();
                        Dirs.DirectoryExists(Dirs.chatFileFolderPath(guidTargetString));
                        string pathNew = Path.Combine(Dirs.chatFileFolderPath(guidTargetString), Path.GetFileName(path));

                        if (!File.Exists(pathNew))
                            File.Copy(path, pathNew, false);

                        string name = Path.GetFileName(path);
                        StatusText.Text = "Sending " + name;
                        byte[] data = await File.ReadAllBytesAsync(path);

                        Packet_File packet_File = new Packet_File(name, data, guidTarget);
                        await Program.Client.SendMessage_Shared(Program.Client.tcpClient, PacketTypes.File_Client, packet_File.ToJson().ToPayload());
                        StatusText.Text = string.Empty;

                        return;
                    }
                default:
                    return;
            }
            TextField.Text = string.Empty;
            return;
        }

        Guid guid = getSelectedChatGuid();

        Console.WriteLine($"CHAT to {guid}");
        Packet_Chat_Client packet_Message_Client = new Packet_Chat_Client(textTrimed, guid);
        await Program.Client.SendMessage_Shared(Program.Client.tcpClient, PacketTypes.Chat_Client, packet_Message_Client.ToJson().ToPayload());
        TextField.Text = string.Empty;
    }

    internal Guid getSelectedChatGuid () {
        return Program.Client.RoomGuids[roomSelectedI];
    }


    internal void Chat_Message_Server_Received (Packet_Chat_Server packet_Message_Server) {
        if (InvokeRequired) {
            Invoke(() => Chat_Message_Server_Received(packet_Message_Server));
            return;
        }

        AddMessage(packet_Message_Server);
    }
    internal void Sync_Server_Room_Received (Room room) {
        if (InvokeRequired) {
            Invoke(() => Sync_Server_Room_Received(room));
            return;
        }

        RoomMessagesResolve(room);
    }

    internal void RoomMessagesResolve (Room room) {
        MessagesList.Items.Clear();

        lastDate = new DateTime();
        int messagesI = 0;
        int messagesRuntimeI = 0;


        while (messagesI < room.Messages.Count || messagesRuntimeI < room.Messages_Runtime.Count) {
            if (messagesI < room.Messages.Count && messagesRuntimeI < room.Messages_Runtime.Count) {
                if (room.Messages[messagesI].timestamp < room.Messages_Runtime[messagesRuntimeI].timestamp) {
                    AddMessage(room.Messages[messagesI]);
                    messagesI++;
                } else {
                    AddMessage(room.Messages_Runtime[messagesRuntimeI]);
                    messagesRuntimeI++;
                }
            } else {
                if (messagesI < room.Messages.Count) {
                    AddMessage(room.Messages[messagesI]);
                    messagesI++;
                } else {
                    AddMessage(room.Messages_Runtime[messagesRuntimeI]);
                    messagesRuntimeI++;
                }
            }
        }
    }
    /*private void MessagesList_MouseWheel (object sender, MouseEventArgs e) {
        MessagesList.TopIndex = MessagesList.Items.Count - 1;
    }*/

    internal void Chat_ServerMessage_Received (Packet_ServerMessage_Runtime message_Runtime) {
        if (InvokeRequired) {
            Invoke(() => Chat_ServerMessage_Received(message_Runtime));
            return;
        }

        AddMessage(message_Runtime);
    }

    internal async void Server_Status_Received (string message) {
        if (InvokeRequired) {
            Invoke(() => Server_Status_Received(message));
            return;
        }

        StatusText.Text = message;

        await Task.Delay(5000);
        StatusText.Text = string.Empty;
    }



    internal void Room_Add (string name) {
        if (InvokeRequired) {
            Invoke(() => Room_Add(name));
            return;
        }

        RoomsList.Items.Add(name);
    }
    internal void Room_All () {
        if (InvokeRequired) {
            Invoke(() => Room_All());
            return;
        }

        RoomsList.Items.AddRange(Program.Client.RoomNames.Values.ToArray());
        RoomsList.SelectedIndex = 0;
    }
    internal void Room_Remove (int idx) {
        if (InvokeRequired) {
            Invoke(() => Room_Remove(idx));
            return;
        }

        RoomsList.Items.RemoveAt(idx);
    }


    private int roomSelectedI;
    private void RoomsList_SelectedIndexChanged (object sender, EventArgs e) {
        RoomSelect(RoomsList.SelectedIndex);
    }

    internal void RoomSelect (int idx) {
        roomSelectedI = idx;
        if (idx < 0) return;

        RoomMessagesResolve(Program.Client.Rooms[idx]);
    }



    private void UsersButton_Click (object sender, EventArgs e) {
        if (!Program.FormUsers.Visible) Program.FormUsers.Show();
        else Program.FormUsers.Hide();
    }

    internal void AddMessage (Packet_Chat_Server packet_Message_Server) {
        if (packet_Message_Server.chatGuid != Program.Client.Rooms[roomSelectedI].chatGuid) return;

        ClientInfo info = Program.Client.UsersOnline.FirstOrDefault(x => x.guid == packet_Message_Server.userGuid);
        string name;
        if (info is null) name = Server.NetServer.Name;
        else name = info.login;

        AddMessage(NetConfig.ToLineFormat(packet_Message_Server, name), packet_Message_Server.timestamp);
    }
    internal void AddMessage (Packet_ServerMessage_Runtime message_Runtime) {
        if (message_Runtime.chatGuid != Program.Client.Rooms[roomSelectedI].chatGuid) return;

        AddMessage(NetConfig.ToLineFormat(message_Runtime, Server.NetServer.Name), message_Runtime.timestamp);
    }
    internal void AddMessageDate (long timestamp) {
        DateTime date = NetConfig.long_time(timestamp);
        if (lastDate.Day < date.Day) {
            lastDate = date;
            AddMessage(date.ToString(NetConfig.dateFormat));
        }
    }

    internal void AddMessage (string message, long timestamp) {
        AddMessageDate(timestamp);
        AddMessage(message);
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


    private void RoomsList_DrawItem (object sender, DrawItemEventArgs e) {
        if (e.Index < 0) return;

        e.DrawBackground();

        bool isSelected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        using (SolidBrush textBrush = new SolidBrush(MessagesList.ForeColor)) {
            StringFormat sf = new StringFormat();
            sf.LineAlignment = StringAlignment.Center;
            e.Graphics.DrawString(RoomsList.Items[e.Index].ToString(), e.Font, textBrush, e.Bounds, sf);
        }
    }
    private void RoomsList_MeasureItem (object sender, MeasureItemEventArgs e) {
        if (e.Index < 0) return;

        ListBox listBox = RoomsList;
        string text = listBox.Items[e.Index].ToString();
        SizeF size = e.Graphics.MeasureString(text, listBox.Font, listBox.Width);
        e.ItemHeight = (int)Math.Ceiling(size.Height + libf.listItem_Height_Add);
    }

    private void MessagesList_DrawItem (object sender, DrawItemEventArgs e) {
        if (e.Index < 0) return;

        using (SolidBrush bgBrush = new SolidBrush(MessagesList.BackColor))
            e.Graphics.FillRectangle(bgBrush, e.Bounds);

        using (SolidBrush textBrush = new SolidBrush(MessagesList.ForeColor))
            e.Graphics.DrawString(MessagesList.Items[e.Index].ToString(), e.Font, textBrush, e.Bounds);
    }
    private void MessagesList_MeasureItem (object sender, MeasureItemEventArgs e) {
        if (e.Index < 0) return;

        ListBox listBox = MessagesList;
        string text = listBox.Items[e.Index].ToString();
        SizeF size = e.Graphics.MeasureString(text, listBox.Font, listBox.Width);
        e.ItemHeight = (int)Math.Ceiling(size.Height + libf.listItem_Message_Height_Add);
    }


    private ContextMenuStrip roomContextMenu = new ContextMenuStrip();
    private void RoomsList_MouseDown (object sender, MouseEventArgs e) {
        if (e.Button == MouseButtons.Right) {
            int idx = RoomsList.IndexFromPoint(e.Location);
            if (idx != ListBox.NoMatches) RoomsList.SelectedIndex = idx;
            else RoomsList.SelectedIndex = -1;
            if (RoomsList.SelectedIndex < 0) return;

            roomContextMenu.Show(RoomsList, e.Location);
        }
    }




    private async void RoomDelete (object sender, EventArgs e) {
        Guid roomGuid = Program.Client.Rooms[RoomsList.SelectedIndex].chatGuid;
        await Program.Client.SendMessage_Shared(Program.Client.tcpClient, PacketTypes.Room_Delete, roomGuid.ToString().ToPayload());
    }

    private Size size;
    private void FormChat_ResizeBegin (object sender, EventArgs e) {
        size = Size;
    }
    private void FormChat_ResizeEnd (object sender, EventArgs e) {
        if (size == Size) return;

        Program.Client.Config.width = Size.Width;
        Program.Client.Config.height = Size.Height;
        Program.Client.Config.Save();
    }

}
