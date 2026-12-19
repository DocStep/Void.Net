using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.VisualTree;
using System.Linq;

namespace AvaloniaUI;


public static class LibAvalonia {

    public static void ApplyButtonStyle (Button button) {
        if (button is null) return;

        //button.FontSize = 18;

        // Base colors
        button.Background = Brushes.MediumPurple;
        button.Foreground = Brushes.Black;

        // Attach class so style can target it
        button.Classes.Add("lib-btn");
    }



    public static void Button_Actions (this Button button) {
        if (button is null) return;

        //button.FontSize = 18;
        button.Background = Brushes.MediumPurple;
        button.Foreground = Brushes.LightGray;

        /// Pointer hover
        button.PointerEntered += (s, e) => button.Background = Brushes.MediumOrchid;
        button.Tapped += (s, e) => button.Background = Brushes.MediumOrchid;

        button.PointerPressed += (_, _) => {
            button.Background = Brushes.MediumOrchid;
            button.RenderTransform = new ScaleTransform(0.95, 0.95);
        };
        button.PointerReleased += (_, _) => {
            button.Background = Brushes.MediumPurple;
            button.RenderTransform = new ScaleTransform(1, 1);
        };

        // Pressed animation
        //button.AddHandler(InputElement.PointerPressedEvent, (s, e) => Button_Pressed(button), handledEventsToo: true);
        //button.AddHandler(InputElement.PointerReleasedEvent, (s, e) => Button_Released(button), handledEventsToo: true);
    }

    public static void Button_Pressed (Button button) {
        if (button is null) return;
        button.RenderTransform = new ScaleTransform(0.1, 0.1);
    }

    public static void Button_Released (Button button) {
        if (button is null) return;
        button.RenderTransform = new ScaleTransform(1, 1);
    }

    /// <summary>
    /// Resize the window to specified width and height.
    /// </summary>
    public static Window Resize (this Window window, double width, double height) {
        window.Width = width;
        window.Height = height;
        return window;
    }

    /// <summary>
    /// Center the window on the primary screen.
    /// </summary>
    public static Window Center (this Window window) {
        var screen = window.Screens.Primary;
        if (screen != null) {
            window.Position = new PixelPoint(
                (screen.WorkingArea.Width - (int)window.Width) / 2,
                (screen.WorkingArea.Height - (int)window.Height) / 2
            );
        }
        return window;
    }


    public static void ScrollToEnd (this ListBox listBox, bool debug = false) {
        if (debug) Console.WriteLine($"ScrollToEnd");

        var scrollViewer = listBox.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();
        if (scrollViewer is null) return;

        double maxOffset = Math.Max(0, scrollViewer.Extent.Height - scrollViewer.Viewport.Height);
        scrollViewer.Offset = new Vector(scrollViewer.Offset.X, maxOffset);
    }

}
