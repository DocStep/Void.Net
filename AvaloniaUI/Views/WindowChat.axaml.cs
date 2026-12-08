using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Interactivity;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Input.Raw;
using Avalonia.Threading;
using VoidNet;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using Avalonia.VisualTree;
using Avalonia.Platform.Storage;
using System.Collections.Specialized;
using System.Reflection;
using Avalonia.Media;

namespace AvaloniaUI;


public partial class WindowChat : Window {
    public WindowChat () {
        InitializeComponent();

        Loaded += (s, e) => {
            this.Resize(NetClient.instance.Config.width, NetClient.instance.Config.height).Center();
            Title = NetConfig.NameChat(NetClient.instance.Config.login);

            Account_Button.Content = NetClient.instance.Config.login;

            RoomSelect(NetClient.instance.Rooms.FirstOrDefault());
            Text_TextField.Focus();
        };
        SizeChanged += (s, e) => {
            resizeReleaseTimer.Stop();
            resizeReleaseTimer.Start();
        };
        resizeReleaseTimer.Elapsed += (s, e) => {
            Dispatcher.UIThread.Post(() => {
                if (NetClient.instance.Config.width == (int)Width && NetClient.instance.Config.height == (int)Height)
                    return;

                NetClient.instance.Config.width = (int)Width;
                NetClient.instance.Config.height = (int)Height;
                NetClient.instance.Config.Save();
            });
        };

        UsersOnline_ListView.SelectionChanged += (_, _) => {
            if (UsersOnline_ListView.SelectedItem != null)
                UsersAll_ListView.SelectedItem = null;
        };
        UsersAll_ListView.SelectionChanged += (_, _) => {
            if (UsersAll_ListView.SelectedItem != null)
                UsersOnline_ListView.SelectedItem = null;
        };

        UsersOnline_ListView.ItemsSource = NetClient.instance.UsersOnline;
        UsersAll_ListView.ItemsSource = NetClient.instance.UsersAll;

        Rooms_ListView.ItemsSource = NetClient.instance.Rooms;
        NetClient.instance.Rooms.CollectionChanged += Rooms_Changed;

        /// Select the item under a right click before opening its "Start chat" menu.
        UsersOnline_ListView.AddHandler(PointerPressedEvent, Users_ListView_PointerPressed, RoutingStrategies.Tunnel);
        UsersAll_ListView.AddHandler(PointerPressedEvent, Users_ListView_PointerPressed, RoutingStrategies.Tunnel);

        RightPanel.AddHandler(KeyDownEvent, async (sender, e) => {
            if (e.KeyModifiers != KeyModifiers.Control || e.Key != Key.V) return;
            if (Clipboard is null) return;

            var files = await Clipboard.TryGetFilesAsync();
            if (files is null) return;

            foreach (var file in files) {
                string path = file.Path.LocalPath;
                Console.WriteLine($"Copied file path: {path}");
                Text_TextField.Text = NetConfig.command_file_embed(path);
            }
            e.Handled = true;
        }, RoutingStrategies.Tunnel);



        Status_Text.Text = string.Empty;


        /// Net
        NetClient.instance.de_Server_Message_Status += Server_Status_Received;

        NetClient.instance.de_File_Server += Server_Status_Received;
        NetClient.instance.de_File_Server_Finished += Server_Status_Received;

        NetClient.instance.de_PacketSendProgress_Shared += Server_Status_File_Sending;
        NetClient.instance.de_PacketReadProgress_Shared += Server_Status_File_Receiving;

        NetClient.instance.de_Connection_Lost += Connection_Lost;
        NetClient.instance.de_Close += DisconnectClose;

        Closed += (_, _) => Closed_Unsubscribe();
    }


    private void OnKeyDown (object? sender, KeyEventArgs e) {
        if (e.Key == Key.Enter) {
            Send();
        }
    }


    System.Timers.Timer resizeReleaseTimer = new System.Timers.Timer(200) { AutoReset = false };
    private Room? selectedRoom;
    private NotifyCollectionChangedEventHandler? selectedMessagesChanged;
    private bool selectingRoom;
    private bool parsingDates;


    private void Closed_Unsubscribe () {
        NetClient.instance.de_Server_Message_Status -= Server_Status_Received;
        NetClient.instance.de_File_Server -= Server_Status_Received;
        NetClient.instance.de_File_Server_Finished -= Server_Status_Received;

        NetClient.instance.de_PacketSendProgress_Shared -= Server_Status_File_Sending;
        NetClient.instance.de_PacketReadProgress_Shared -= Server_Status_File_Receiving;

        NetClient.instance.de_Connection_Lost -= Connection_Lost;
        NetClient.instance.de_Close -= DisconnectClose;

        NetClient.instance.Rooms.CollectionChanged -= Rooms_Changed;

        if (selectedRoom is not null && selectedMessagesChanged is not null)
            selectedRoom.Messages.CollectionChanged -= selectedMessagesChanged;

        MessageStatus_CTS?.Cancel();
    }


    private void Rooms_Changed (object? sender, NotifyCollectionChangedEventArgs e) {
        if (!Dispatcher.UIThread.CheckAccess()) {
            Dispatcher.UIThread.Post(() => Rooms_Changed(sender, e));
            return;
        }

        if (selectedRoom is not null && NetClient.instance.Rooms.Contains(selectedRoom)) return;

        RoomSelect(NetClient.instance.Rooms.FirstOrDefault());
    }


    private void Users_ListView_PointerPressed (object? sender, PointerPressedEventArgs e) {
        if (sender is not ListBox list) return;
        if (!e.GetCurrentPoint(list).Properties.IsRightButtonPressed) return;

        ListBoxItem? item = e.Source as ListBoxItem;
        if (item is null && e.Source is Visual visual)
            item = visual.FindAncestorOfType<ListBoxItem>();

        if (item is not null)
            list.SelectedItem = item.DataContext;
    }


    private void Connection_Lost () {
        SetStatus(NetConfig.message_serverLost);
    }
    private void DisconnectClose () {
        Dispatcher.UIThread.Post(Close);
    }


    private void SetStatus (string message) {
        if (!Dispatcher.UIThread.CheckAccess()) {
            Dispatcher.UIThread.Post(() => Status_Text.Text = message);
            return;
        }

        Status_Text.Text = message;
    }


    private async void RoomStart (object? sender, RoutedEventArgs e) {
        ClientInfo? infoOnline = UsersOnline_ListView.SelectedItem as ClientInfo;
        ClientInfo? infoAll = UsersAll_ListView.SelectedItem as ClientInfo;
        if (infoOnline is null && infoAll is null) return;

        Guid userGuid;
        if (infoOnline is not null) {
            userGuid = infoOnline.guid;
        } else {
            userGuid = infoAll!.guid;
        }

        await NetClient.instance.SendMessage_Shared(
            NetClient.instance.tcpClient, PacketTypes.Room_Create, userGuid.ToString().ToPayload());

        UsersHide();
    }

    public void Rooms_ListView_SelectionChanged (object? sender, SelectionChangedEventArgs e) {
        if (selectingRoom) return;
        if (sender is not ListBox list) return;
        if (list.SelectedItem is not Room room) return;

        RoomSelect(room);
    }


    public void Users_OnClicked (object? sender, RoutedEventArgs e) {
        UsersToggle();
    }
    public void UsersOverlay_OnClicked (object? sender, PointerPressedEventArgs e) {
        //UsersToggle();
        e.Handled = true;
    }

    private void UsersToggle () {
        if (UsersOverlay.IsVisible) {
            UsersOverlay.IsVisible = false;
        } else {
            UsersOverlay.IsVisible = true;
        }
    }

    private void UsersHide (object? sender, PointerPressedEventArgs e) {
        UsersOverlay.IsVisible = false;
    }
    private void UsersHide () {
        UsersOverlay.IsVisible = false;
    }


    private void TextField_KeyDown (object? sender, KeyEventArgs e) {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        Send();
    }
    public void Send_OnClicked (object? sender, RoutedEventArgs e) {
        Send();
    }


    private async void Send () {
        if (!NetClient.instance.tcpClient.Connected) {
            NetClient.instance.LogWarning("! Not connected");
            return;
        }
        if (selectedRoom is null) {
            NetClient.instance.LogWarning("! No room selected");
            return;
        }

        string text = Text_TextField.Text!;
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
                    NetClient.instance.Console_WriteUsers();
                    break;
                case "rooms":
                    NetClient.instance.Console_WriteRooms();
                    break;
                case "file": {
                        if (parts.Length < 2) return;

                        string path = command.Substring("file".Length+1);
                        if (!File.Exists(path)) return;

                        Text_TextField.Text = string.Empty;

                        Guid guidTarget = selectedRoom.guid;
                        string guidTargetString = guidTarget.ToString();
                        Dirs.DirectoryExists(Dirs.chatFileFolderPath(guidTargetString));
                        string pathNew = Path.Combine(Dirs.chatFileFolderPath(guidTargetString), Path.GetFileName(path));

                        //if (!File.Exists(pathNew))
                        //    File.Copy(path, pathNew, false);

                        string name = Path.GetFileName(path);
                        //Status_Text.Text = "Sending " + name;
                        //byte[] data = await File.ReadAllBytesAsync(path);

                        //Packet_File packet_File = new Packet_File(name, data, guidTarget);
                        await NetClient.instance.SendFile_Shared(NetClient.instance.tcpClient, path, guidTarget);
                        Status_Text.Text = string.Empty;

                        return;
                    }
                default:
                    return;
            }
            Text_TextField.Text = string.Empty;
            return;
        }

        Guid guid = selectedRoom.guid;

        Packet_Chat_Client packet_Message_Client = new Packet_Chat_Client(textTrimed, guid);
        await NetClient.instance.SendMessage_Shared(
        NetClient.instance.tcpClient, PacketTypes.Chat_Client, packet_Message_Client.ToJson().ToPayload());
        Text_TextField.Text = string.Empty;
    }


    CancellationTokenSource? MessageStatus_CTS;

    async void Server_Status_Received (string message) {
        CancellationToken token = ResetStatusClearToken();
        SetStatus(message);
        await Status_Clear(token);
    }

    async void Server_Status_File_Sending (string fileName, int received, int length) {
        CancellationToken token = ResetStatusClearToken();
        SetStatus(NetConfig.message_fileSending(fileName, received, length));
        await Status_Clear(token);
    }
    async void Server_Status_File_Receiving (string fileName, int received, int length) {
        CancellationToken token = ResetStatusClearToken();
        SetStatus(NetConfig.message_fileDownloading(fileName, received, length));
        await Status_Clear(token);
    }


    CancellationToken ResetStatusClearToken () {
        MessageStatus_CTS?.Cancel();
        MessageStatus_CTS?.Dispose();
        MessageStatus_CTS = new CancellationTokenSource();
        return MessageStatus_CTS.Token;
    }
    async Task Status_Clear (CancellationToken token) {
        try {
            await Task.Delay(WinLib.message_status_time, token);

            await Dispatcher.UIThread.InvokeAsync(() => {
                Status_Text.Text = string.Empty;
            });
        } catch (OperationCanceledException) {
            /// New message arrived (Ignore)
        }
    }


    void RoomSelect (Room? room) {
        if (room is null) {
            if (selectedRoom is not null && selectedMessagesChanged is not null)
                selectedRoom.Messages.CollectionChanged -= selectedMessagesChanged;

            selectedRoom = null;
            selectedMessagesChanged = null;

            Messages_ListView.ItemsSource = null;
            Room_Text.Text = "Room";
            return;
        }

        if (!ReferenceEquals(room, selectedRoom)) {
            if (selectedRoom is not null && selectedMessagesChanged is not null)
                selectedRoom.Messages.CollectionChanged -= selectedMessagesChanged;

            selectedRoom = room;
            selectedMessagesChanged = Messages_Changed;
            room.Messages.CollectionChanged += selectedMessagesChanged;

            ParseForDateTime(room);

            Messages_ListView.ItemsSource = room.Messages;
            Room_Text.Text = room.ToString();
        }

        if (!ReferenceEquals(Rooms_ListView.SelectedItem, room)) {
            selectingRoom = true;
            try {
                Rooms_ListView.SelectedItem = room;
            } finally {
                selectingRoom = false;
            }
        }

        ScrollMessagesToEnd();
    }

    private void Messages_Changed (object? sender, NotifyCollectionChangedEventArgs e) {
        if (!Dispatcher.UIThread.CheckAccess()) {
            Dispatcher.UIThread.Post(() => Messages_Changed(sender, e));
            return;
        }

        /// A message added to the open room gets its own date separator
        /// when it starts a new day.
        if (!parsingDates && selectedRoom is not null &&
            e.Action == NotifyCollectionChangedAction.Add &&
            e.NewStartingIndex == selectedRoom.Messages.Count-1 &&
            e.NewItems is { Count: 1 } &&
            e.NewItems[0] is Chat_Message message &&
            message is not Chat_Message_TimeStamp) {
            EnsureDateSeparator(selectedRoom, e.NewStartingIndex);
        }

        ScrollMessagesToEnd();
    }


    private void EnsureDateSeparator (Room room, int idx) {
        DateTime date = NetConfig.long_time(room.Messages[idx].timestamp).Date;

        int previous = idx-1;
        while (0 <= previous && room.Messages[previous] is Chat_Message_TimeStamp)
            previous--;

        if (0 <= previous && NetConfig.long_time(room.Messages[previous].timestamp).Date == date)
            return;

        parsingDates = true;
        try {
            room.Messages.Insert(idx, new Chat_Message_TimeStamp(room.Messages[idx].timestamp));
        } finally {
            parsingDates = false;
        }
    }


    private void ScrollMessagesToEnd () {
        if (Dispatcher.UIThread.CheckAccess())
            Messages_ListView.ScrollToEnd(false);
        else
            Dispatcher.UIThread.Post(() => Messages_ListView.ScrollToEnd(false));
    }


    void ParseForDateTime (Room room) {
        var messages = room.Messages;

        parsingDates = true;
        try {
            for (int i = messages.Count-1; 0 <= i; i--) {
                if (messages[i] is Chat_Message_TimeStamp)
                    messages.RemoveAt(i);
            }

            DateTime? previousDate = null;
            for (int i = 0; i < messages.Count; i++) {
                DateTime date = NetConfig.long_time(messages[i].timestamp).Date;
                if (previousDate is null || date != previousDate) {
                    messages.Insert(i, new Chat_Message_TimeStamp(messages[i].timestamp));
                    i++; /// Skip the message, the separator now precedes it
                    previousDate = date;
                }
            }
        } finally {
            parsingDates = false;
        }
    }


    void OnDragOver (object? sender, DragEventArgs e) {
        var files = e.DataTransfer.TryGetFiles();
        e.DragEffects = files is { Length: > 0 } ? DragDropEffects.Copy : DragDropEffects.None;
    }
    async void OnDrop (object? sender, DragEventArgs e) {
        var files = e.DataTransfer.TryGetFiles();
        if (files is not null) {
            if (0 < files.Length) {
                string path = files[0].Path.LocalPath;
                Text_TextField.Text = NetConfig.command_file_embed(path);
            }
        }
    }


    private void Header_PointerPressed (object sender, PointerPressedEventArgs e) {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) {
            BeginMoveDrag(e);
        }
    }

}