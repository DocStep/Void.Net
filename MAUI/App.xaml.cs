namespace MAUI;


public partial class App : Application {
    public App () {
        InitializeComponent();
    }

    protected override Window CreateWindow (IActivationState? activationState) {
        var display = DeviceDisplay.MainDisplayInfo;
        double screenWidth = display.Width / display.Density;
        double screenHeight = display.Height / display.Density;

        double width = 600;
        double height = 600;
        AppShell shell = new AppShell();
        Window window = new Window(shell) {
            Width = width,
            Height = height,
            X = (screenWidth - width) / 2,
            Y = (screenHeight - height) / 2
        };

        return window;
    }
}