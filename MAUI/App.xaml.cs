namespace MAUI;


public partial class App : Application {
    public App () {
        InitializeComponent();
    }

    protected override Window CreateWindow (IActivationState? activationState) {
        AppShell shell = new AppShell();
        Window window = new Window(shell);
        window.Title = "Void.Net/Login";
        window.Resize(600, 600).Center();

        return window;
    }

}