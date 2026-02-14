using System.Runtime.InteropServices;

namespace VoidNet;

public partial class Login : Form {
    public Login () {
        InitializeComponent();
        lib.EnableDarkMode(this.Handle);
    }

    private void LoginButton_Click (object sender, EventArgs e) {
        if (string.IsNullOrEmpty(LoginTextField.Text)) return;
        LoginMain();
    }

    private void LoginTextField_KeyDown (object sender, KeyEventArgs e) {
        if (e.KeyCode == Keys.Enter) {
            e.Handled = true; // Mark the event as handled to potentially stop further processing
            e.SuppressKeyPress = true; // Prevents the system "ding" sound
            LoginMain();
        }
    }


    private void LoginMain () {
        this.Hide();
        Main main = new Main(LoginTextField.Text);
        main.Show();
    }

}
