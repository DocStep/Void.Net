namespace MAUI;


public partial class App : Application {
    public App () {
        InitializeComponent();
    }

    protected override Window CreateWindow (IActivationState? activationState) {
        AppShell shell = new AppShell();
        Window window = new Window(shell) {
            Width = 600,
            Height = 700
        };
        return window;
    }
}