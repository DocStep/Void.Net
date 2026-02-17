using System.Runtime.InteropServices;

namespace VoidNet;

public partial class Login : Form {
    public Login () {
        InitializeComponent();
        lib.EnableDarkMode(this.Handle);

        LoginTextField.Text = Config.config_nameV;
        PasswordTextField.Text = Config.config_passwordV;

        WaitingServerText.Text = string.Empty;

        Program.Client.de_Login_Accepted += Connection_Accepted;
        Program.Client.de_Login_Refused += Connection_Refused;
        Program.Client.de_PasswordChange_Accepted += PasswordChange_Accepted;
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
        if (!Program.Client.tcpClient.Connected) return;

        string name = LoginTextField.Text.Trim();
        if (string.IsNullOrEmpty(name)) return;
        Config.config_nameV = name;

        string password = PasswordTextField.Text.Trim();
        if (!Config.isValidPassword(password)) return;
        Config.config_passwordV = password;

        NewPasswordTextField.Text = string.Empty;
        Config.config_newPasswordV = string.Empty;

        FormLock(true);

        Program.Client.Login();

        //FormLock(true);
        //Console.WriteLine();
    }
    private void PasswordChangeButton_Click (object sender, EventArgs e) {
        PasswordChange();
    }
    private void PasswordChange () {
        if (!Program.Client.tcpClient.Connected) return;

        string name = LoginTextField.Text.Trim();
        if (string.IsNullOrEmpty(name)) return;
        Config.config_nameV = name;

        string password = PasswordTextField.Text.Trim();
        if (!Config.isValidPassword(password)) return;
        Config.config_passwordV = password;

        string newPassword = NewPasswordTextField.Text.Trim();
        if (!Config.isValidPassword(newPassword)) return;
        Config.config_newPasswordV = newPassword;

        Program.Client.ChangePassword();

    }



    private void Connection_Accepted () {
        if (InvokeRequired) {
            Invoke(Connection_Accepted);
            return;
        }

        Console.WriteLine("Connection Accepted");
        OpenMain();
        Config.Save();
    }
    private void Connection_Refused () {
        if (InvokeRequired) {
            Invoke(Connection_Refused);
            return;
        }

        Console.WriteLine("Connection Refused");

        PasswordTextField.Text = string.Empty;
        NewPasswordTextField.Text = string.Empty;
        FormLock(false);
        ConnectionTryUpdate("Refused");
    }

    private void PasswordChange_Accepted () {
        if (InvokeRequired) {
            Invoke(PasswordChange_Accepted);
            return;
        }

        Console.WriteLine("Password changed");
        PasswordTextField.Text = NewPasswordTextField.Text;
        NewPasswordTextField.Text = string.Empty;
        Config.config_passwordV = Config.config_newPasswordV;
        Config.config_newPasswordV = string.Empty;
        Config.Save();
    }



    private void FormLock (bool locked) {
        if (locked) {
            LoginTextField.Enabled = false;
            PasswordTextField.Enabled = false;
            LoginButton.Enabled = false;
            NewPasswordTextField.Enabled = false;
            ConnectionTryUpdate($"Waiting {Server.NetServer.nameConsole} response...");
        } else {
            LoginTextField.Enabled = true;
            PasswordTextField.Enabled = true;
            LoginButton.Enabled = true;
            NewPasswordTextField.Enabled = true;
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
    private void NewPasswordTextField_TextChanged (object sender, EventArgs e) {
        ConnectionTryUpdate(string.Empty);

        if (string.IsNullOrEmpty(NewPasswordTextField.Text)) {
            ChangePasswordButton.Enabled = false;
        } else {
            ChangePasswordButton.Enabled = true;
        }
    }

}
