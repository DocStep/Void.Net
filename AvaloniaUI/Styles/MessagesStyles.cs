using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Media;
using VoidNet;

namespace AvaloniaUI;


public class MessagesStyles : IDataTemplate {

    public Control Build (object? data) {
        switch (data) {
            /// date separator
            case Chat_Message_TimeStamp: {
                    return new TextBlock {
                        Text = data.ToString(),
                        Foreground = Brushes.MediumPurple,
                        FontWeight = FontWeight.Bold,
                        Margin = new Thickness(5, 4, 0, 2),
                    };
                }

            /// server / system message
            case Packet_ServerMessage_Runtime: {
                    return new TextBlock {
                        Text = data.ToString(),
                        Foreground = Brushes.Gray,
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(15, 0, 0, 0),
                    };
                }

            /// user message
            case Packet_Chat_Server chat: {
                    return new TextBlock {
                        Text = chat.ToString(),
                        Foreground = UserColor(chat),
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(15, 0, 0, 0),
                    };
                }

            /// anything else
            default: {
                    return new TextBlock {
                        Text = data?.ToString() ?? "",
                        Foreground = Brushes.LightGray,
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(15, 0, 0, 0),
                    };
                }
        }
    }

    static IBrush UserColor (Packet_Chat_Server chat) {
        ClientInfo? info = NetClient.instance?.UsersAll?.FirstOrDefault(x => x.guid == chat.userGuid);
        if (info is null || string.IsNullOrEmpty(info.colorChat))
            return Brushes.LightGray;

        try {
            return new SolidColorBrush(Color.Parse(info.colorChat));
        } catch {
            return Brushes.LightGray;
        }
    }

    public bool Match (object? data) => true;

}
