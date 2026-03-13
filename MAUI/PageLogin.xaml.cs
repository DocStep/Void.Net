namespace MAUI;


public partial class PageLogin : ContentPage {
    public PageLogin () {
        InitializeComponent();

        Login_Button.Button_Actions();
    }

    private async void OnLoginClicked (object sender, EventArgs e) {
        Window newWindow = new Window(new PageChat());
        newWindow.Resize(1200, 800).Center();

        Application.Current?.OpenWindow(newWindow);
        Application.Current?.CloseWindow(Application.Current.Windows[0]);
    }
}
