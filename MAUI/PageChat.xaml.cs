using System.Collections.ObjectModel;
using Microsoft.Maui.Controls;
using VoidNet;
#if WINDOWS
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
#endif
using System.Timers;

namespace MAUI;


public partial class PageChat : ContentPage {
    public PageChat () {
        InitializeComponent();

        Loaded += (s, e) => {
            Window.Title = NetConfig.NameChat(MauiProgram.Client.Config.login);
            Window.Resize(MauiProgram.Client.Config.width, MauiProgram.Client.Config.height);
        };
        SizeChanged += (s, e) => {
            resizeReleaseTimer.Stop();
            resizeReleaseTimer.Start();
        };
        resizeReleaseTimer.Elapsed += (s, e) => {
            MainThread.BeginInvokeOnMainThread(() => {
                if (MauiProgram.Client.Config.width == (int)Window.Width &&
                    MauiProgram.Client.Config.height == (int)Window.Height)
                    return;

                MauiProgram.Client.Config.width = (int)Window.Width;
                MauiProgram.Client.Config.height = (int)Window.Height;
                MauiProgram.Client.Config.Save();
            });
        };

        UsersOnline_ListView.SelectionChanged += (sender, e) => {
            if (UsersOnline_ListView.SelectedItem != null)
                UsersAll_ListView.SelectedItem = null;
        };
        UsersAll_ListView.SelectionChanged += (sender, e) => {
            if (UsersAll_ListView.SelectedItem != null)
                UsersOnline_ListView.SelectedItem = null;
        };

        UsersOnline_ListView.ItemsSource = MauiProgram.Client.UsersOnline;
        UsersAll_ListView.ItemsSource = MauiProgram.Client.UsersAll;

        Rooms_ListView.ItemsSource = MauiProgram.Client.Rooms;
        //Messages_ListView.ItemsSource = MauiProgram.Client.UsersAll;

        Users_Button.Button_Actions();
        Send_Button.Button_Actions();

        //Rooms_ListView.SelectedItem = RoomsList[0];

        if (0 < MauiProgram.Client.Rooms.Count)
            Rooms_ListView.SelectedItem = MauiProgram.Client.Rooms[0];


        //Size = new Size(Program.Client.Config.width, Program.Client.Config.height);
        //MauiProgram.Client.de_Rehost += Reset;

        MauiProgram.Client.de_Sync_Finished += Sync_Finished;

        MauiProgram.Client.de_Sync_Room += Sync_Server_Room_Received;

        MauiProgram.Client.de_Server_Room_Add += Room_Add;
        MauiProgram.Client.de_Server_Room_All += Room_All;
        MauiProgram.Client.de_Server_Room_Remove += Room_Remove;

        MauiProgram.Client.de_Chat_Server += Chat_Message_Server_Received;
        MauiProgram.Client.de_Chat_ServerMessage += Chat_ServerMessage_Received;

        MauiProgram.Client.de_Server_Message_Status += Server_Status_Received;

        MauiProgram.Client.de_File_Server += Server_Status_Received;
        MauiProgram.Client.de_File_Server_Finished += Server_Status_Received;

    }

    System.Timers.Timer resizeReleaseTimer = new System.Timers.Timer(200) { AutoReset = false };
    


    private DateTime lastDate;

    /*internal void Show () {
        //base.Show();

        //Text = $"{NetConfig.NameChat} ({Program.Client.Config.login})";
        Status_Text.Text = string.Empty;
    }
    internal void Hide () {
        //base.Hide();

        Reset();
        Status_Text.Text = string.Empty;
    }
    void Reset () {
        *//*RoomsList.Clear();
        MessageList.Clear();*//*


    }*/



    public void User_Text_RightTapped (object sender, EventArgs e) {
        var label = sender as Label;
        if (label is null) return;

        Element parent = label.Parent;
        while (parent is not null && parent is not CollectionView)
            parent = parent.Parent;

        var collection = parent as CollectionView;
        if (collection is null) return;

        collection.SelectedItem = label.BindingContext;
    }

    public void UserStartChat (object sender, EventArgs e) {
        var item = (MenuFlyoutItem)sender;
        if (item is null) return;
        var user = item.CommandParameter;
        if (user is null) return;


        Console.WriteLine($"debug start chat: {user.ToString()}");
    }

    private int roomSelectedI;
    public void Rooms_ListView_SelectionChanged (object sender, SelectionChangedEventArgs e) {
        var current = e.CurrentSelection.FirstOrDefault();
        if (current is null) return;

        Room room = (Room)current;
        roomSelectedI = MauiProgram.Client.Rooms.IndexOf(room);
        RoomSelect(room);
    }



    public void Users_OnClicked (object sender, EventArgs e) {
        if (OverlayUsers.IsVisible) {
            OverlayUsers.IsVisible = false;
        } else {
            OverlayUsers.IsVisible = true;
        }
    }

    public void UsersHide (object sender, EventArgs e) {
        OverlayUsers.IsVisible = false;
    }



    public void Send_OnClicked (object sender, EventArgs e) {
        Send();
    }


    private async void Send () {
        if (!MauiProgram.Client.tcpClient.Connected) {
            MauiProgram.Client.LogWarning("! Not connected");
            return;
        }

        string text = Text_TextField.Text;
        if (string.IsNullOrEmpty(text)) return;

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
                    MauiProgram.Client.Console_WriteUsers();
                    break;
                case "rooms":
                    MauiProgram.Client.Console_WriteRooms();
                    break;
                case "file": {
                        if (parts.Length < 2) return;

                        string path = command.Substring("file".Length+1);
                        if (!File.Exists(path)) return;

                        Text_TextField.Text = string.Empty;

                        Guid guidTarget = getSelectedChatGuid();
                        string guidTargetString = guidTarget.ToString();
                        Dirs.DirectoryExists(Dirs.chatFileFolderPath(guidTargetString));
                        string pathNew = Path.Combine(Dirs.chatFileFolderPath(guidTargetString), Path.GetFileName(path));

                        if (!File.Exists(pathNew))
                            File.Copy(path, pathNew, false);

                        string name = Path.GetFileName(path);
                        Status_Text.Text = "Sending " + name;
                        byte[] data = await File.ReadAllBytesAsync(path);

                        Packet_File packet_File = new Packet_File(name, data, guidTarget);
                        await MauiProgram.Client.SendMessage_Shared(
                            MauiProgram.Client.tcpClient, PacketTypes.File_Client, packet_File.ToJson().ToPayload());
                        Status_Text.Text = string.Empty;

                        return;
                    }
                default:
                    return;
            }
            Text_TextField.Text = string.Empty;
            return;
        }

        Guid guid = getSelectedChatGuid();

        Console.WriteLine($"CHAT to {guid}");
        Packet_Chat_Client packet_Message_Client = new Packet_Chat_Client(textTrimed, guid);
        await MauiProgram.Client.SendMessage_Shared(
            MauiProgram.Client.tcpClient, PacketTypes.Chat_Client, packet_Message_Client.ToJson().ToPayload());
        Text_TextField.Text = string.Empty;
    }

    internal Guid getSelectedChatGuid () {
        return MauiProgram.Client.RoomGuids[roomSelectedI];
    }


    internal void Chat_Message_Server_Received (Packet_Chat_Server packet_Message_Server) {
        AddMessage(packet_Message_Server);
    }
    internal void Sync_Server_Room_Received (Room room) {
        RoomMessagesResolve(room);
        //RoomSelect(room);
    }

    internal void RoomMessagesResolve (Room room) {
        //MessagesList.Items.Clear();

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
        AddMessage(message_Runtime);
    }

    internal async void Server_Status_Received (string message) {
        Status_Text.Text = message;

        await Task.Delay(WinLib.message_status_time);
        Status_Text.Text = string.Empty;
    }



    internal void Room_Add (string name) {
        //RoomsList.Items.Add(name);
    }
    internal void Room_All () {
        //RoomsList.Items.AddRange(MauiProgram.Client.RoomNames.Values.ToArray());
        //RoomsList.SelectedIndex = 0;
        //Rooms_ListView.SelectedItem = Rooms_ListView.BindingContext[0];
        //Rooms_ListView.SelectedItem = MauiProgram.Client.Rooms[0];
        //RoomSelectAt(0);

        //Console.WriteLine($"Room_All");
    }

    internal void Room_Remove (int idx) {
        //RoomsList.Items.RemoveAt(idx);
    }


    internal void Sync_Finished (Packet_Sync_Finished packet_Sync_Finished) {
        //RoomSelectAt(0);
    }


    /*private void RoomsList_SelectedIndexChanged (object sender, EventArgs e) {
        RoomSelect(RoomsList.SelectedIndex);
    }*/

    internal void RoomSelectAt (int idx) {
        if (idx < 0) return;

        roomSelectedI = idx;
        Room room = MauiProgram.Client.Rooms[idx];
        RoomSelect(room);
    }
    internal void RoomSelect (Room room) {
        Rooms_ListView.SelectedItem = room;
        Room_Text.Text = room.ToString();
        Messages_ListView.ItemsSource = room.Messages;
        RoomMessagesResolve(room);

        Console.WriteLine($"RoomSelect: {room}");
    }


    /*private void UsersButton_Click (object sender, EventArgs e) {
        if (!Program.FormUsers.Visible) Program.FormUsers.Show();
        else Program.FormUsers.Hide();
    }*/

    internal void AddMessage (Packet_Chat_Server packet_Message_Server) {
        if (packet_Message_Server.chatGuid != MauiProgram.Client.Rooms[roomSelectedI].chatGuid) return;

        ClientInfo? info = MauiProgram.Client.UsersOnline.FirstOrDefault(x => x.guid == packet_Message_Server.userGuid);
        string name;
        if (info is null) name = VoidNet.Server.NetServer.Name;
        else name = info.login;

        AddMessage(NetConfig.ToLineFormat(packet_Message_Server, name), packet_Message_Server.timestamp);
    }
    internal void AddMessage (Packet_ServerMessage_Runtime message_Runtime) {
        if (message_Runtime.chatGuid != MauiProgram.Client.Rooms[roomSelectedI].chatGuid) return;

        AddMessage(NetConfig.ToLineFormat(message_Runtime, VoidNet.Server.NetServer.Name), message_Runtime.timestamp);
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
        //MessagesList.Items.Add(message);
        ScrollDown();
    }

    internal void ScrollDown () {
        //MessagesList.TopIndex = MessagesList.Items.Count-1;
    }

    void OnDragOver (object? sender, DragEventArgs e) {

    }
    public async void OnDrop (object sender, DropEventArgs e) {
        var filePaths = new List<string>();

#if WINDOWS
        if (e.PlatformArgs is not null && e.PlatformArgs.DragEventArgs.DataView.Contains(StandardDataFormats.StorageItems)) {
            var items = await e.PlatformArgs.DragEventArgs.DataView.GetStorageItemsAsync();
            if (items.Any()) {
                foreach (var item in items) {
                    if (item is StorageFile file)
                        filePaths.Add(item.Path);
                }
            }
        }
#endif

        string filePath = filePaths.FirstOrDefault();

        Text_TextField.Text = "/file " + filePath;
        //Text_TextField.Focus();
        //Activate();
    }


    /*private void FormChat_DragDrop (object sender, DragEventArgs e) {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;

        string[] items = (string[])e.Data.GetData(DataFormats.FileDrop);
        if (items.Length != 1) return;

        string path = items[0];
        if (!File.Exists(path)) return;

        TextField.Text = "/file " + path;
        TextField.Focus();
        Activate();
    }*/
    /*private void FormChat_DragEnter (object sender, DragEventArgs e) {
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
    }*/




    /*private ContextMenuStrip roomContextMenu;
    private void RoomsList_MouseDown (object sender, MouseEventArgs e) {
        if (e.Button == MouseButtons.Left) {

        }
        if (e.Button == MouseButtons.Right) {
            if (!listBoxClickOnItem(sender, e)) return;

            roomContextMenu.Show((Control)sender, e.Location);
        }
    }
    private void MessagesList_MouseDown (object sender, MouseEventArgs e) {
        ListBox listBox = MessagesList;
        if (e.Button == MouseButtons.Left) {
            int index = listBox.IndexFromPoint(e.Location);

            /// clicked empty area
            if (index == ListBox.NoMatches) {
                listBox.ClearSelected();
            }
        }
    }*/


    /*private void RoomsList_DrawItem (object sender, DrawItemEventArgs e) {
        ListBox_ItemDraw(sender, e);
    }
    private void RoomsList_MeasureItem (object sender, MeasureItemEventArgs e) {
        if (e.Index < 0) return;

        ListBox listBox = RoomsList;
        string text = listBox.Items[e.Index].ToString();
        SizeF size = e.Graphics.MeasureString(text, listBox.Font, listBox.Width);
        e.ItemHeight = (int)Math.Ceiling(size.Height + libf.listItem_Height_Add);
    }

    private void MessagesList_DrawItem (object sender, DrawItemEventArgs e) {
        ListBox_ItemDraw(sender, e);
    }
    private void MessagesList_MeasureItem (object sender, MeasureItemEventArgs e) {
        if (e.Index < 0) return;

        ListBox listBox = MessagesList;
        string text = listBox.Items[e.Index].ToString();
        SizeF size = e.Graphics.MeasureString(text, listBox.Font, listBox.Width);
        e.ItemHeight = (int)Math.Ceiling(size.Height + libf.listItem_Message_Height_Add);
    }*/





    /*private async void RoomDelete (object sender, EventArgs e) {
        Guid roomGuid = MauiProgram.Client.Rooms[RoomsList.SelectedIndex].chatGuid;
        await MauiProgram.Client.SendMessage_Shared(Program.Client.tcpClient, PacketTypes.Room_Delete, roomGuid.ToString().ToPayload());
    }*/

    private Size size;
    private void FormChat_ResizeBegin (object sender, EventArgs e) {
        //size = Size;
    }
    private void FormChat_ResizeEnd (object sender, EventArgs e) {
        //if (size == Size) return;
/*
        MauiProgram.Client.Config.width = Size.Width;
        MauiProgram.Client.Config.height = Size.Height;
        MauiProgram.Client.Config.Save();*/
    }

}
