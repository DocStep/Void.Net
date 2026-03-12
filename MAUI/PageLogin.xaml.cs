namespace MAUI;


public partial class PageLogin : ContentPage {
    int count = 0;

    public PageLogin () {
        InitializeComponent();
    }

    private async void OnLoginClicked (object sender, EventArgs e) {
        var newWindow = new Window(new PageChat());
        Application.Current.OpenWindow(new Window(new PageChat()));

        Application.Current.CloseWindow(Application.Current.Windows[0]);
    }
}
