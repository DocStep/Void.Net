using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Media;

namespace AvaloniaUI;


public class MessagesTemplateSelector : IDataTemplate {

    public Control Build (object? data) {
        string text = data?.ToString() ?? "";

        /// timestamp
        if (text.StartsWith("[") && text.EndsWith("]")) {
            return new TextBlock {
                Text = text,
                Foreground = Brushes.MediumPurple,
                Margin = new Avalonia.Thickness(5, 0, 0, 0)
            };
        }

        /// server message
        if (text.StartsWith("SERVER:")) {
            return new TextBlock {
                Text = text,
                Foreground = Brushes.Gray,
                Margin = new Avalonia.Thickness(15, 0, 0, 0)
            };
        }

        /// normal
        return new TextBlock {
            Text = text,
            Foreground = Brushes.LightGray,
            Margin = new Avalonia.Thickness(15, 0, 0, 0)
        };
    }

    public bool Match (object? data) => true;

}