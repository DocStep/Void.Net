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
            //Window.Title = NetConfig.NameChat(NetClient.instance.Config.login);
            this.Resize(NetClient.instance.Config.width, NetClient.instance.Config.height).Center();

            Account_Button.Content = NetClient.instance.Config.login;

            if (0 < NetClient.instance.Rooms.Count) {
                RoomSelect(NetClient.instance.Rooms[0]);
            }
        };
        SizeChanged += (s, e) => {
            resizeReleaseTimer.Elapsed += (s, e) => {
                Dispatcher.UIThread.Post(() => {
                    if (NetClient.instance.Config.width == (int)Width && NetClient.instance.Config.height == (int)Height)
                        return;

                    NetClient.instance.Config.width = (int)Width;
                    NetClient.instance.Config.height = (int)Height;
                    NetClient.instance.Config.Save();
                });
            };
            resizeReleaseTimer.Stop();
            resizeReleaseTimer.Start();
        };

        /*Messages_ListView.ResourcesChanged += (_, _) => {
            Messages_ListView.ScrollToEnd();
            Messages_ListView.ScrollIntoView(Messages_ListView.Items.Count-1);
        };*/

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

        RightPanel.AddHandler(KeyDownEvent, async (sender, e) => {
            if (e.KeyModifiers == KeyModifiers.Control && e.Key == Key.V) {
                if (Clipboard is not null) {
                    var files = Clipboard.TryGetFilesAsync();
                    if (files?.Result is not null) {
                        foreach (var file in files.Result) {
                            string path = file.Path.LocalPath;
                            Console.WriteLine($"Copied file path: {path}");
                            Text_TextField.Text = NetConfig.command_file_embed(path);
                        }
                    }
                }
                //e.Handled = true;
            }
        }, RoutingStrategies.Tunnel);



        Status_Text.Text = string.Empty;


        /// Net
        NetClient.instance.de_Server_Message_Status += Server_Status_Received;

        //NetClient.instance.de_Chat_Message_Received += Chat_Message_Received;

        NetClient.instance.de_File_Server += Server_Status_Received;
        NetClient.instance.de_File_Server_Finished += Server_Status_Received;

        NetClient.instance.de_PacketSendProgress_Shared += Server_Status_File_Sending;
        NetClient.instance.de_PacketReadProgress_Shared += Server_Status_File_Receiving;


    }


    private void OnKeyDown (object? sender, KeyEventArgs e) {
        if (e.Key == Key.Enter) {
            Send();
        }
    }


    System.Timers.Timer resizeReleaseTimer = new System.Timers.Timer(200) { AutoReset = false };
    private DateTime lastDate;


    public void User_Text_RightTapped (object? sender, RoutedEventArgs e) {
        var text = sender as TextBlock;
        if (text is null) return;

        // Start with the logical parent as StyledElement
        StyledElement? parent = text.Parent as StyledElement;

        while (parent != null && parent is not ListBox)
            parent = parent.Parent as StyledElement;

        var list = parent as ListBox;
        if (list == null) return;

        // Set the selected item to this TextBlock's DataContext
        list.SelectedItem = text.DataContext;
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

    private int roomSelectedI;
    public void Rooms_ListView_SelectionChanged (object? sender, SelectionChangedEventArgs e) {
        if (sender is not ListBox list) return;
        if (list.SelectedItem is not Room room) return;

        roomSelectedI = NetClient.instance.Rooms.IndexOf(room);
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

                        Guid guidTarget = getSelectedChatGuid();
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

        Guid guid = getSelectedChatGuid();

        Packet_Chat_Client packet_Message_Client = new Packet_Chat_Client(textTrimed, guid);
        await NetClient.instance.SendMessage_Shared(
        NetClient.instance.tcpClient, PacketTypes.Chat_Client, packet_Message_Client.ToJson().ToPayload());
        Text_TextField.Text = string.Empty;
    }

    Guid getSelectedChatGuid () {
        return NetClient.instance.RoomGuids[roomSelectedI];
    }


    CancellationTokenSource MessageStatus_CTS;

    async void Server_Status_Received (string message) {
        //ResetStatusClearToken();

        Dispatcher.UIThread.Post(() => {
            Status_Text.Text = message;
        });

        await Status_Clear();
    }

    async void Server_Status_File_Sending (string fileName, int received, int length) {
        //ResetStatusClearToken();

        Dispatcher.UIThread.Post(() => {
            string message = NetConfig.message_fileSending(fileName, received, length);
            Status_Text.Text = message;
            //Console.WriteLine($"!!! {message}");
        });

        await Status_Clear();
    }
    async void Server_Status_File_Receiving (string fileName, int received, int length) {
        //ResetStatusClearToken();

        Dispatcher.UIThread.Post(() => {
            string message = NetConfig.message_fileDownloading(fileName, received, length);
            Status_Text.Text = message;
            //Console.WriteLine($"!!! {message}");
        });

        await Status_Clear();
    }


    void ResetStatusClearToken () {
        MessageStatus_CTS?.Cancel();
        MessageStatus_CTS = new CancellationTokenSource();
    }
    async Task Status_Clear () {
        try {
            if (MessageStatus_CTS is not null)
                await Task.Delay(WinLib.message_status_time, MessageStatus_CTS.Token);
            else
                await Task.Delay(WinLib.message_status_time);

            await Dispatcher.UIThread.InvokeAsync(() => {
                Status_Text.Text = string.Empty;
            });
        } catch (TaskCanceledException) {
            /// New message arrived (Ignore)
            Console.WriteLine($"Error: Status_Clear, Ignore");
        }
    }


    void RoomSelect (Room room) {
        ParseForDateTime(room.Messages);
        Dispatcher.UIThread.Invoke(() => {
            if (Rooms_ListView.SelectedItem is not null)
                ((Room)Rooms_ListView.SelectedItem).Messages.CollectionChanged -= Chat_Message_Received;

            Rooms_ListView.SelectedItem = room;

            room.Messages.CollectionChanged += Chat_Message_Received;

            Messages_ListView.ItemsSource = room.Messages;
            Room_Text.Text = room.ToString();
        });
        Dispatcher.UIThread.Post(() => {
            Messages_ListView.ScrollToEnd(false);
        });
    }

    private void Chat_Message_Received (object? sender, NotifyCollectionChangedEventArgs e) {
        Messages_ListView.ScrollToEnd(false);
    }


    void ParseForDateTime (System.Collections.ObjectModel.ObservableCollection<Chat_Message> Messages) {
        for (int i = Messages.Count-1; 0 <= i; i--) {
            if (Messages[i] is Chat_Message_TimeStamp)
                Messages.RemoveAt(i);
        }

        bool addFirst = false;
        if (0 < Messages.Count) {
            lastDate = NetConfig.long_time(Messages[^1].timestamp);
            addFirst = true;
        } else {
            lastDate = NetConfig.currectTime;
        }
        for (int i = Messages.Count-1; 0 <= i; i--) {
            if (AddMessageDate(Messages[i].timestamp, i) && i == 0) addFirst = false;
        }
        if (addFirst) {
            Chat_Message_TimeStamp chat_Message_TimeStamp = new Chat_Message_TimeStamp(Messages[^1].timestamp);
            Messages.Insert(0, chat_Message_TimeStamp);
        }
    }


    public bool AddMessageDate (long timestamp, int idx) {
        DateTime date = NetConfig.long_time(timestamp).Date;
        if (date < lastDate.Date) {
            lastDate = date;
            Chat_Message_TimeStamp chat_Message_TimeStamp = new Chat_Message_TimeStamp(timestamp);
            NetClient.instance.Rooms[roomSelectedI].Messages.Insert(idx, chat_Message_TimeStamp);
            return true;
        }
        return false;
    }


    void OnDragOver (object? sender, DragEventArgs e) {
        //var files = e.DataTransfer.TryGetFiles();
        //if (files is not null) {
        //    e.DragEffects = DragDropEffects.Copy;
        //} else {
        //    e.DragEffects = DragDropEffects.None;
        //}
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

    /*private async void RoomDelete (object sender, EventArgs e) {
    Guid roomGuid = MauiProgram.Client.Rooms[RoomsList.SelectedIndex].chatGuid;
    await MauiProgram.Client.SendMessage_Shared(Program.Client.tcpClient, PacketTypes.Room_Delete, roomGuid.ToString().ToPayload());
    }*/

    private Size size;
    private void FormChat_ResizeBegin (object? sender, RoutedEventArgs e) {
        //size = Size;
    }
    private void FormChat_ResizeEnd (object? sender, RoutedEventArgs e) {
        //if (size == Size) return;
        /*
        MauiProgram.Client.Config.width = Size.Width;
        MauiProgram.Client.Config.height = Size.Height;
        MauiProgram.Client.Config.Save();*/
    }

}