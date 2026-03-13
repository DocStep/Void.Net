using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform;

namespace MAUI;


public static class LibMAUI {

    extension(Button button) {
        public void Button_Actions () {
            if (button is null) return;

            button.Loaded += (s, e) => {
                button.FontFamily="Consolas";
                button.FontSize=18;
                button.BackgroundColor = Colors.MediumPurple;
                button.TextColor = Colors.Black;

                button.Pressed += LibMAUI.Button_Pressed;
                button.Released += LibMAUI.Button_Released;

#if WINDOWS
                var mauiButton = button.Handler.PlatformView as Microsoft.UI.Xaml.Controls.Button;
                if (mauiButton is null) return;

                mauiButton.PointerEntered += (sender, args) => button.BackgroundColor = Colors.MediumOrchid;
                mauiButton.PointerExited += (sender, args) => button.BackgroundColor = Colors.MediumPurple;
#endif
            };
        }
    }
    
    public static void Button_Pressed (object? sender, EventArgs e) {
        if (sender is null) return;

        Button button = (sender as Button)!;
        button.Scale = 0.95f;
        //button.BackgroundColor = Colors.MediumPurple.AddLuminosity(0.1f);
    }

    public static void Button_Released (object? sender, EventArgs e) {
        if (sender is null) return;

        Button button = (sender as Button)!;
        button.Scale = 1f;
        //button.BackgroundColor = Colors.MediumPurple;
    }

    extension(Window window) {
        public Window Resize (double width, double height) {
            window.Width = width;
            window.Height = height;
            return window;
        }
    }
    extension(Window window) {
        public Window Center () {
            var display = DeviceDisplay.MainDisplayInfo;
            double screenWidth = display.Width / display.Density;
            double screenHeight = display.Height / display.Density;

            window.X = (screenWidth - window.Width) / 2;
            window.Y = (screenHeight - window.Height) / 2;
            return window;
        }
    }

}
