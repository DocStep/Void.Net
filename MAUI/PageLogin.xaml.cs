namespace MAUI;


public partial class PageLogin : ContentPage {
    int count = 0;

    public PageLogin () {
        InitializeComponent();
    }

    private async void OnLoginClicked (object sender, EventArgs e) {
        var display = DeviceDisplay.MainDisplayInfo;
        double screenWidth = display.Width / display.Density;
        double screenHeight = display.Height / display.Density;
        
        double width = 1200;
        double height = 800;
        Window newWindow = new Window(new PageChat()) {
            Width = width,
            Height = height,
            X = (screenWidth - width) / 2,
            Y = (screenHeight - height) / 2
        };


        Application.Current?.OpenWindow(newWindow);

        Application.Current?.CloseWindow(Application.Current.Windows[0]);
    }
}
