namespace MAUI;


public partial class PageLogin : ContentPage {
    int count = 0;

    public PageLogin () {
        InitializeComponent();
    }

    private void OnLoginClicked (object sender, EventArgs e) {
        count++;

        if (count == 1)
            LoginButton.Text = $"Clicked {count} time";
        else
            LoginButton.Text = $"Clicked {count} times";



        SemanticScreenReader.Announce(LoginButton.Text);
    }
}
