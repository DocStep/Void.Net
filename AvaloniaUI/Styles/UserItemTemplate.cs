using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using VoidNet;

namespace AvaloniaUI;


/// Small avatar + name template for user lists.
public class UserItemTemplate : IDataTemplate {
    public Control Build (object? data) {
        ClientInfo? info = data as ClientInfo;

        StackPanel row = new StackPanel {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
        };
        row.Children.Add(Avatar.Create(info, 28));
        row.Children.Add(new TextBlock {
            Text = info?.ToString() ?? data?.ToString() ?? string.Empty,
            VerticalAlignment = VerticalAlignment.Center,
        });
        return row;
    }

    public bool Match (object? data) => true;
}
