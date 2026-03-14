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
            Window.Resize(MauiProgram.Client.Config.width, MauiProgram.Client.Config.height).Center();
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

        //MauiProgram.Client.de_Sync_Room += Sync_Server_Room_Received;

        //MauiProgram.Client.de_Chat_Server += Chat_Message_Server_Received;
        //MauiProgram.Client.de_Chat_ServerMessage += Chat_ServerMessage_Received;

        MauiProgram.Client.de_Server_Message_Status += Server_Status_Received;

        MauiProgram.Client.de_File_Server += Server_Status_Received;
        MauiProgram.Client.de_File_Server_Finished += Server_Status_Received;

    }

    System.Timers.Timer resizeReleaseTimer = new System.Timers.Timer(200) { AutoReset = false };
    


    private DateTime lastDate;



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

    public async void OnAddMessage (object sender, EventArgs e) {
        /*Label label = (Label)sender!;

        Console.WriteLine($"OnAddMessage {label}");*/
        VisualElement lastView = Messages_ListView.FindByName<VisualElement>("Message_Item");
        //Console.WriteLine($"OnAddMessage {sender}");
        if (lastView != null) {
            lastView.Opacity = 0;
            await lastView.FadeToAsync(1, 50);
        }
    }


    /*internal void Chat_Message_Server_Received (Packet_Chat_Server packet_Message_Server) {
        AddMessage(packet_Message_Server);
    }*/
    /*internal void Sync_Server_Room_Received (Room room) {
        //RoomMessagesResolve(room);
        //RoomSelect(room);
    }*/
    /*
        internal void RoomMessagesResolve (Room room) {
            //MessagesList.Items.Clear();

            lastDate = new DateTime();
            int messagesI = 0;
            int messagesRuntimeI = 0;

            AddMessage(room.Messages[messagesI]);

            while (messagesI < room.Messages.Count || messagesRuntimeI < room.Messages.Count) {
                if (messagesI < room.Messages.Count && messagesRuntimeI < room.Messages.Count) {
                    if (room.Messages[messagesI].timestamp < room.Messages[messagesRuntimeI].timestamp) {
                        AddMessage(room.Messages[messagesI]);
                        messagesI++;
                    } else {
                        AddMessage(room.Messages[messagesRuntimeI]);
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
        }*/
    /*private void MessagesList_MouseWheel (object sender, MouseEventArgs e) {
        MessagesList.TopIndex = MessagesList.Items.Count - 1;
    }*/

    /*internal void Chat_ServerMessage_Received (Packet_ServerMessage_Runtime message_Runtime) {
        AddMessage(message_Runtime);
    }*/

    internal async void Server_Status_Received (string message) {
        Status_Text.Text = message;

        await Task.Delay(WinLib.message_status_time);
        Status_Text.Text = string.Empty;
    }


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
        //RoomMessagesResolve(room);

        Console.WriteLine($"RoomSelect: {room}");
    }


    /*private void UsersButton_Click (object sender, EventArgs e) {
        if (!Program.FormUsers.Visible) Program.FormUsers.Show();
        else Program.FormUsers.Hide();
    }*/

    internal void AddMessage (Chat_Message chat_Message) {
        //Console.WriteLine($"{MauiProgram.Client.Rooms.Count}");
        //if (chat_Message.chatGuid != MauiProgram.Client.Rooms[roomSelectedI].chatGuid) return;

        //AddMessage(chat_Message);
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
