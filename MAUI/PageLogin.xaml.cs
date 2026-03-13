namespace MAUI;


public partial class PageLogin : ContentPage {
    public PageLogin () {
        InitializeComponent();
        
        Login_Button.Button_Actions();
    }

    private async void OnLoginClicked (object sender, EventArgs e) {
        Window window = new Window(new PageChat())!;
        window.Title = "Void.Net";
        window.Resize(1200, 800).Center();

        Application.Current?.OpenWindow(window);
        Application.Current?.CloseWindow(Application.Current.Windows[0]);
    }
}
