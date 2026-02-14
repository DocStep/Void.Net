using System.Runtime.InteropServices;

namespace VoidNet;

public partial class Login : Form {
    public Login () {
        InitializeComponent();
        lib.EnableDarkMode(this.Handle);
    }


    private void LoginTextField_KeyDown (object sender, KeyEventArgs e) {
        if (e.KeyCode == Keys.Enter) {
            e.Handled = true;
            e.SuppressKeyPress = true;
            LoginMain();
        }
    }
    private void LoginButton_Click (object sender, EventArgs e) {
        if (string.IsNullOrEmpty(LoginTextField.Text)) return;
        LoginMain();
    }

    private async void LoginMain () {
        this.Hide();
        string name = LoginTextField.Text;

        Main main = new Main(name);
        
        await main.Init();

        main.Show();
        Console.WriteLine();
    }

}
