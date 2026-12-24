using System;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using VoidNet;

namespace AvaloniaUI;


public class MessagesStyles : IDataTemplate {

    /// Tag marking message controls that open the sender's profile on click.
    public const string ProfileTargetTag = "VoidNet.ProfileTarget";

    static readonly string[] imageExtensions = { ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".ico" };
    static readonly string[] videoExtensions = { ".mp4", ".webm", ".mov", ".mkv", ".avi", ".m4v", ".wmv" };

    public Control Build (object? data) {
        switch (data) {
            /// date separator: a centered small grey date between two subtle lines
            case Chat_Message_TimeStamp: {
                    Color support = Palette(c => c.Support, "#696969");
                    string dateText = (data.ToString() ?? string.Empty)
                        .Replace("--", string.Empty)
                        .Trim();
                    TextBlock date = new TextBlock {
                        Text = dateText,
                        FontSize = 12,
                        FontWeight = FontWeight.Normal,
                        Foreground = new SolidColorBrush(support),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(10, 0, 10, 0),
                        RenderTransform = new TranslateTransform(0, 0),
                    };
                    Border leftLine = new Border {
                        Height = 1,
                        Background = new SolidColorBrush(support),
                        Opacity = 0.45,
                        VerticalAlignment = VerticalAlignment.Center,
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                    };
                    Border rightLine = new Border {
                        Height = 1,
                        Background = new SolidColorBrush(support),
                        Opacity = 0.45,
                        VerticalAlignment = VerticalAlignment.Center,
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                    };
                    Grid separator = new Grid {
                        ColumnDefinitions = new ColumnDefinitions("*,Auto,*"),
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        Margin = new Thickness(10, 6, 10, 6),
                    };
                    Grid.SetColumn(leftLine, 0);
                    Grid.SetColumn(date, 1);
                    Grid.SetColumn(rightLine, 2);
                    separator.Children.Add(leftLine);
                    separator.Children.Add(date);
                    separator.Children.Add(rightLine);
                    return separator;
                }

            /// server / system message -> plain grey "HH:mm text"
            case Packet_ServerMessage_Runtime system: {
                    return new SelectableTextBlock {
                        Text = system.ToDateFormated() + system.Message,
                        Foreground = new SolidColorBrush(Palette(c => c.Support, "#696969")),
                        TextWrapping = TextWrapping.Wrap,
                        IsHitTestVisible = true,
                        Margin = new Thickness(10, 1, 10, 1),
                    };
                }

            /// file / image / video message
            case Packet_File_Server file: {
                    ClientInfo? info = FindUser(file.userGuid);
                    return BuildMessageRow(info, file.SourceName, file.ToDateFormated(), BuildFileContent(file));
                }

            /// user message
            case Packet_Chat_Server chat: {
                    ClientInfo? info = FindUser(chat.userGuid);
                    SelectableTextBlock body = new SelectableTextBlock {
                        Text = chat.Message,
                        Foreground = new SolidColorBrush(Palette(c => c.MessageText, "#E0E0E0")),
                        TextWrapping = TextWrapping.Wrap,
                        IsHitTestVisible = true,
                        Margin = new Thickness(0, 2, 0, 0),
                    };
                    return BuildMessageRow(info, chat.SourceName, chat.ToDateFormated(), body,
                        chat.edited ? chat.editedTimestamp : 0);
                }

            /// anything else
            default: {
                    return new TextBlock {
                        Text = data?.ToString() ?? "",
                        Foreground = new SolidColorBrush(Palette(c => c.Support, "#696969")),
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(10, 0, 0, 0),
                    };
                }
        }
    }


    /// Avatar | [name  time] on top, content below.
    static Control BuildMessageRow (ClientInfo? info, string userName, string time, Control content, long editedTimestamp = 0) {
        Grid row = new Grid {
            ColumnDefinitions = new ColumnDefinitions("Auto,*"),
            ColumnSpacing = 8,
            Margin = new Thickness(10, 2, 10, 4),
        };

        Control avatar = Avatar.Create(info, 38);
        avatar.VerticalAlignment = VerticalAlignment.Top;
        avatar.Margin = new Thickness(0, 2, 0, 0);
        MakeProfileClickable(avatar, info);
        Grid.SetColumn(avatar, 0);
        row.Children.Add(avatar);

        StackPanel column = new StackPanel {
            Orientation = Orientation.Vertical,
        };
        Grid.SetColumn(column, 1);
        row.Children.Add(column);

        BaselinePanel header = new BaselinePanel {
            Spacing = 6,
        };
        TextBlock nameBlock = new TextBlock {
            Text = userName,
            FontWeight = FontWeight.Normal,
            Foreground = new SolidColorBrush(UserColor(info)),
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = true,
            Classes = { "msgName" },
        };
        MakeProfileClickable(nameBlock, info);
        header.Children.Add(nameBlock);
        header.Children.Add(new TextBlock {
            Text = time.Trim(),
            Foreground = new SolidColorBrush(Palette(c => c.Support, "#696969")),
            VerticalAlignment = VerticalAlignment.Center,
            Classes = { "msgTime" },
        });
        if (editedTimestamp > 0) {
            TextBlock edited = new TextBlock {
                Text = "(edited)",
                Foreground = new SolidColorBrush(Palette(c => c.Support, "#696969")),
                FontStyle = FontStyle.Italic,
                VerticalAlignment = VerticalAlignment.Center,
                Classes = { "msgTime" },
            };
            ToolTip.SetTip(edited, "Edited " + NetConfig.long_time(editedTimestamp).ToString(NetConfig.timeFormat).Trim());
            header.Children.Add(edited);
        }

        column.Children.Add(header);
        column.Children.Add(content);
        return row;
    }


    static void MakeProfileClickable (Control control, ClientInfo? info) {
        if (info is null) return;

        control.Tag = ProfileTargetTag;
        control.Cursor = new Cursor(StandardCursorType.Hand);
        control.PointerPressed += (_, e) => {
            if (!e.GetCurrentPoint(control).Properties.IsLeftButtonPressed) return;
            if (TopLevel.GetTopLevel(control) is WindowChat chat) {
                chat.OpenUserAccount(info);
                e.Handled = true;
            }
        };
    }


    static Control BuildFileContent (Packet_File_Server file) {
        string roomGuid = file.roomGuid.ToString();
        string name = Dirs.SanitizeFileName(file.name);
        string path = Dirs.chatFileResolvePath(roomGuid, file.guid, file.storageGuid, name);
        string ext = Path.GetExtension(name).ToLowerInvariant();
        bool isImage = Array.IndexOf(imageExtensions, ext) >= 0;
        bool isVideo = Array.IndexOf(videoExtensions, ext) >= 0;

        /// While an upload/download is in flight, show the blurred preview
        /// placeholder with a progress bar instead of the download button.
        FileTransfers.Snapshot? transfer = FileTransfers.Get(file.guid);
        if (transfer is not null && transfer.IsActive)
            return new FileTransferCard(file, isVideo, isImage);

        if (!File.Exists(path)) {
            /// Not on disk yet: ask the host to resend it.
            Button download = new Button {
                Content = $"⬇ {name} ({FormatSize(file.size)}) — download",
                HorizontalAlignment = HorizontalAlignment.Left,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(10, 4, 10, 0),
                Height = 28,
                Margin = new Thickness(0, 2, 0, 0),
                MaxWidth = 420,
                Classes = { "msgFile" },
            };
            download.Click += (_, _) => NetClient.instance?.RequestFile(file.roomGuid, file.guid);
            download.ContextFlyout = BuildFileContextMenu(download, path, file);
            return download;
        }

        if (isImage) {
            var bitmap = Avatar.TryFileBitmap(path);
            if (bitmap is not null) {
                const double maxWidth = 520;
                const double maxHeight = 400;
                bool originalSize = NetClient.instance?.Config?.showImagesOriginalSize ?? true;

                double naturalWidth = bitmap.Size.Width;
                double naturalHeight = bitmap.Size.Height;
                if (naturalWidth <= 0 || naturalHeight <= 0) {
                    naturalWidth = bitmap.PixelSize.Width;
                    naturalHeight = bitmap.PixelSize.Height;
                }

                double scale = Math.Min(maxWidth / naturalWidth, maxHeight / naturalHeight);
                /// Original-size mode never enlarges small images; when off,
                /// images scale up to the chat frame's display box.
                if (originalSize) scale = Math.Min(scale, 1.0);

                Image image = new Image {
                    Source = bitmap,
                    Width = Math.Max(1, Math.Round(naturalWidth * scale)),
                    Height = Math.Max(1, Math.Round(naturalHeight * scale)),
                    Stretch = Stretch.Uniform,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, 4, 0, 2),
                    Cursor = new Cursor(StandardCursorType.Hand),
                };
                image.PointerPressed += (_, e) => {
                    if (e.GetCurrentPoint(image).Properties.IsLeftButtonPressed) {
                        OpenMediaInApp(image, path, name, isVideo: false);
                        e.Handled = true;
                    }
                };
                Border frame = new Border {
                    CornerRadius = new CornerRadius(6),
                    ClipToBounds = true,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Child = image,
                    ContextFlyout = BuildFileContextMenu(image, path, file),
                };
                return frame;
            }
            /// Could not decode: fall through to a plain file card.
        }

        if (isVideo) {
            Bitmap? thumbnail = VideoThumbnails.TryGetBitmap(path);
            if (thumbnail is not null)
                return BuildVideoThumbnail(file, path, name, thumbnail);
        }

        string prefix = isVideo ? "▶ " : "📄 ";
        string suffix = isVideo ? $" ({FormatSize(file.size)})" : $" ({FormatSize(file.size)})";
        Button open = new Button {
            Content = prefix + name + suffix,
            HorizontalAlignment = HorizontalAlignment.Left,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(10, 4, 10, 0),
            Height = 28,
            Margin = new Thickness(0, 2, 0, 0),
            MaxWidth = 420,
            Classes = { "msgFile" },
        };
        open.ContextFlyout = BuildFileContextMenu(open, path, file);
        open.Click += (_, _) => {
            if (isVideo)
                OpenMediaInApp(open, path, name, isVideo: true);
            else
                OpenFile(open, path);
        };
        return open;
    }


    static Control BuildVideoThumbnail (Packet_File_Server file, string path, string name, Bitmap thumbnail) {
        const double maxWidth = 360;
        const double maxHeight = 240;
        double naturalWidth = thumbnail.Size.Width;
        double naturalHeight = thumbnail.Size.Height;
        if (naturalWidth <= 0 || naturalHeight <= 0) {
            naturalWidth = thumbnail.PixelSize.Width;
            naturalHeight = thumbnail.PixelSize.Height;
        }
        double scale = Math.Min(maxWidth / naturalWidth, maxHeight / naturalHeight);
        if (!double.IsFinite(scale) || scale <= 0) scale = 1;
        double width = Math.Max(1, Math.Round(naturalWidth * scale));
        double height = Math.Max(1, Math.Round(naturalHeight * scale));

        Image image = new Image {
            Source = thumbnail,
            Width = width,
            Height = height,
            Stretch = Stretch.Uniform,
        };
        Border playBadge = new Border {
            Width = 46,
            Height = 46,
            CornerRadius = new CornerRadius(23),
            Background = new SolidColorBrush(Color.FromArgb(180, 0, 0, 0)),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
            Child = new Grid {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Children = {
                    new Avalonia.Controls.Shapes.Path {
                        Width = 14,
                        Height = 18,
                        Data = Geometry.Parse("M 0,0 L 14,9 L 0,18 Z"),
                        Fill = Brushes.White,
                        Stretch = Stretch.None,
                        Margin = new Thickness(2, 0, 0, 0),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                },
            },
        };
        Grid imageLayer = new Grid {
            Width = width,
            Height = height,
        };
        imageLayer.Children.Add(image);
        imageLayer.Children.Add(playBadge);

        Border frame = new Border {
            CornerRadius = new CornerRadius(6),
            ClipToBounds = true,
            HorizontalAlignment = HorizontalAlignment.Left,
            Background = Brushes.Black,
            Child = imageLayer,
            Classes = { "videoThumbnail" },
        };

        TextBlock caption = new TextBlock {
            Text = $"{name} · {FormatSize(file.size)}",
            Foreground = new SolidColorBrush(Palette(c => c.Support, "#696969")),
            FontSize = 11,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = Math.Max(width, 120),
        };

        StackPanel card = new StackPanel {
            Orientation = Orientation.Vertical,
            HorizontalAlignment = HorizontalAlignment.Left,
            Spacing = 2,
            Margin = new Thickness(0, 4, 0, 2),
            Cursor = new Cursor(StandardCursorType.Hand),
            Tag = path,
        };
        card.Children.Add(frame);
        card.Children.Add(caption);
        card.PointerPressed += (_, e) => {
            if (!e.GetCurrentPoint(card).Properties.IsLeftButtonPressed) return;
            OpenMediaInApp(card, path, name, isVideo: true);
            e.Handled = true;
        };
        card.ContextFlyout = BuildFileContextMenu(card, path, file);
        return card;
    }


    static MenuFlyout BuildFileContextMenu (Visual source, string path, Packet_File_Server file) {
        MenuItem openItem = new MenuItem { Header = "Open in default app" };
        openItem.Click += (_, _) => OpenFile(source, path);

        MenuItem folderItem = new MenuItem { Header = "Open in folder" };
        folderItem.Click += (_, _) => OpenFolder(source, path);

        MenuFlyout flyout = new MenuFlyout();
        flyout.Items.Add(openItem);
        flyout.Items.Add(folderItem);

        Guid selfGuid = NetClient.instance?.SelfInfo?.guid ?? Guid.Empty;
        if (selfGuid != Guid.Empty && file.userGuid == selfGuid && file.guid != Guid.Empty) {
            MenuItem deleteItem = new MenuItem { Header = "Delete message" };
            deleteItem.Click += (_, _) => {
                if (TopLevel.GetTopLevel(source) is WindowChat chat)
                    chat.ConfirmDeleteMessage(file.roomGuid, file.guid);
            };
            flyout.Items.Add(deleteItem);
        }
        return flyout;
    }


    static void OpenMediaInApp (Visual source, string path, string name, bool isVideo) {
        WindowChat? chat = TopLevel.GetTopLevel(source) as WindowChat;
        if (chat is not null) {
            chat.OpenMediaViewer(path, name, isVideo);
            return;
        }
        /// Not hosted in the chat window: fall back to the default app.
        OpenFile(source, path);
    }


    static async void OpenFile (Visual? source, string path) {
        try {
            TopLevel? topLevel = TopLevel.GetTopLevel(source);
            if (topLevel?.Launcher is null) return;
            await topLevel.Launcher.LaunchFileInfoAsync(new FileInfo(path));
        } catch {
            /// No handler / file moved: ignore.
        }
    }


    static async void OpenFolder (Visual? source, string path) {
        try {
            TopLevel? topLevel = TopLevel.GetTopLevel(source);
            if (topLevel?.Launcher is null) return;
            string? folder = Path.GetDirectoryName(path);
            if (string.IsNullOrEmpty(folder)) return;
            await topLevel.Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(folder));
        } catch {
            /// No handler / folder moved: ignore.
        }
    }


    public static string FormatSize (long bytes) {
        if (bytes < 1024) return $"{bytes} B";
        double kb = bytes / 1024.0;
        if (kb < 1024) return $"{kb:0.#} KB";
        double mb = kb / 1024.0;
        if (mb < 1024) return $"{mb:0.#} MB";
        double gb = mb / 1024.0;
        return $"{gb:0.##} GB";
    }


    static ClientInfo? FindUser (Guid guid) {
        NetClient? client = NetClient.instance;
        if (client is null) return null;
        ClientInfo? info = client.UsersAll?.FirstOrDefault(x => x.guid == guid);
        if (info is null) info = client.UsersOnline?.FirstOrDefault(x => x.guid == guid);
        return info;
    }


    static Color Palette (Func<VoidStyle, string?> pick, string fallback) {
        VoidStyle? style = VoidStyle.instance;
        return VoidStyle.ParseColor(style is null ? null : pick(style), Color.Parse(fallback));
    }


    static Color UserColor (ClientInfo? info) {
        Color fallback = Palette(c => c.Foreground, "#E0E0E0");
        return VoidStyle.ParseColor(UserColors.MessageColor(info, fallback.ToString()), fallback);
    }


    public bool Match (object? data) => true;

}
