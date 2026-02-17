using System.Runtime.InteropServices;

namespace VoidNet;

public partial class Login : Form {
    public Login () {
        InitializeComponent();
        lib.EnableDarkMode(this.Handle);

        LoginTextField.Text = Config.config_nameV;
        PasswordTextField.Text = Config.config_passwordV;

        WaitingServerText.Text = string.Empty;

        Program.Client.de_LoginAccepted += ConnectionAccepted;
        Program.Client.de_LoginRefused += ConnectionRefused;
    }


    private void LoginTextField_KeyDown (object sender, KeyEventArgs e) {
        if (e.KeyCode == Keys.Enter) {
            e.Handled = true;
            e.SuppressKeyPress = true;
            LogIn();
        }
    }
    private void LoginButton_Click (object sender, EventArgs e) {
        LogIn();
    }


    private async void LogIn () {
        string name = LoginTextField.Text.Trim();
        if (string.IsNullOrEmpty(name)) return;
        Config.config_nameV = name;

        string password = PasswordTextField.Text.Trim();
        if (!Config.isValidPassword(password)) return;
        Config.config_passwordV = password;

        FormLock(true);

        Program.Client.Login();

        //main.de_OnConnectionTry += ConnectionTryUpdate;

        //FormLock(true);

        //Console.WriteLine();
    }


    private void ConnectionAccepted () {
        if (InvokeRequired) {
            Invoke(ConnectionAccepted);
            return;
        }

        Console.WriteLine("Connection Accepted");
        OpenMain();
        Config.Save();

    }
    private void ConnectionRefused () {
        if (InvokeRequired) {
            Invoke(ConnectionRefused);
            return;
        }

        Console.WriteLine("Connection Refused");
        FormLock(false);
        ConnectionTryUpdate("Refused");
    }

    private void FormLock (bool locked) {
        if (locked) {
            LoginTextField.Enabled = false;
            PasswordTextField.Enabled = false;
            LoginButton.Enabled = false;
            ConnectionTryUpdate($"Waiting {Server.NetServer.nameConsole} response...");
        } else {
            LoginTextField.Enabled = true;
            PasswordTextField.Enabled = true;
            LoginButton.Enabled = true;
            ConnectionTryUpdate(string.Empty);
        }
    }



    private void OpenMain () {
        Main main = new Main();
        Hide();
        main.Show();
    }


    private void ConnectionTryUpdate (string text) {
        WaitingServerText.Text = text;
    }

    private void LoginTextField_TextChanged (object sender, EventArgs e) {
        ConnectionTryUpdate(string.Empty);
    }

    private void PasswordTextField_TextChanged (object sender, EventArgs e) {
        ConnectionTryUpdate(string.Empty);
    }

}
