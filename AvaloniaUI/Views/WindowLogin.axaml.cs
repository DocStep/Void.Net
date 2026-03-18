using Avalonia.Controls;
using Avalonia;
using Avalonia.Media;
using Avalonia.Input;

namespace AvaloniaUI.Views;


public partial class WindowLogin : Window {
    public WindowLogin () {
        InitializeComponent();

        Loaded += (s, e) => {
            this.Center();
        };

        //Login_Button.Button_Actions();

    }

    public void DragWindow (object sender, PointerPressedEventArgs e) {
        BeginMoveDrag(e);
    }

}