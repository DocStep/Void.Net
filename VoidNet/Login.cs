using System.Runtime.InteropServices;

namespace VoidNet;

public partial class Login : Form {
    public Login () {
        InitializeComponent();
        lib.EnableDarkMode(this.Handle);

        string name = NetClient.ConfigLoad();
        LoginTextField.Text = name;
        WaitingServerText.Text = string.Empty;
    }


    private void LoginTextField_KeyDown (object sender, KeyEventArgs e) {
        if (e.KeyCode == Keys.Enter) {
            e.Handled = true;
            e.SuppressKeyPress = true;
            LoginMain();
        }
    }
    private void LoginButton_Click (object sender, EventArgs e) {
        LoginMain();
    }

    private async void LoginMain () {
        string name = LoginTextField.Text.Trim();
        if (string.IsNullOrEmpty(name)) return;

        Main main = new Main(name);
        main.de_OnConnectionTry += ConnectionTryUpdate;

        LoginTextField.Enabled = false;
        LoginButton.Enabled = false;
        
        await main.Init();

        this.Hide();
        main.Show();
        Console.WriteLine();
    }

    private void ConnectionTryUpdate (string text) {
        WaitingServerText.Text = text;
    }

}
