using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using VoidNet;

namespace AvaloniaUI;


/// Room list row: colored direct/group icon + room name.
public class RoomItemTemplate : IDataTemplate {
    public Control Build (object? data) {
        Room? room = data as Room;

        Grid row = new Grid {
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
            ColumnSpacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Control icon = RoomIcon.Create(room, 26);
        Grid.SetColumn(icon, 0);
        row.Children.Add(icon);

        TextBlock name = new TextBlock {
            Text = room?.ToString() ?? data?.ToString() ?? string.Empty,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis,
            FontWeight = room?.pinned == true ? Avalonia.Media.FontWeight.SemiBold : Avalonia.Media.FontWeight.Normal,
            Classes = { "roomName" },
        };
        Grid.SetColumn(name, 1);
        row.Children.Add(name);

        if (room?.pinned == true) {
            TextBlock pin = new TextBlock {
                Text = "📌",
                VerticalAlignment = VerticalAlignment.Center,
                Opacity = 0.8,
                Classes = { "pinIcon" },
            };
            ToolTip.SetTip(pin, "Pinned");
            Grid.SetColumn(pin, 2);
            row.Children.Add(pin);
        }
        return row;
    }

    public bool Match (object? data) => true;
}
