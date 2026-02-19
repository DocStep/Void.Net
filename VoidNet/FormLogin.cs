using System.Runtime.InteropServices;

namespace VoidNet;


internal partial class FormLogin : NetForm {
    public FormLogin () {
        InitializeComponent();
        ApplyTheme();

        ApplyConfig();

        Program.Client.de_Login_Accepted += Connection_Accepted;
        Program.Client.de_Login_Refused += Connection_Refused;
        Program.Client.de_PasswordChange_Accepted += PasswordChange_Accepted;
        Program.Client.de_Disconnected += Disconnected;
    }
    private void ApplyConfig () {
        LoginTextField.Text = Config.config_nameV;
        PasswordTextField.Text = Config.config_passwordV;

        LogText.Text = string.Empty;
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

        string name = LoginTextField.Text;
        if (string.IsNullOrEmpty(name)) return;

        string password = PasswordTextField.Text;
        if (!NetConfig.isValidPassword(password)) {
            Log("Invalid password");
            return;
        }

        string newPassword = NewPasswordTextField.Text;
        if (!string.IsNullOrEmpty(newPassword)) {
            if (!NetConfig.isValidPassword(newPassword)) {
                Log("Invalid new password");
                return;
            }
            //if (password == newPassword) return;

            Config.config_nameV = name;
            Config.config_passwordV = password;
            Config.config_newPasswordV = newPassword;

            FormLock(false);

            Program.Client.ChangePassword();
        } else {
            Config.config_nameV = name;
            Config.config_passwordV = password;

            FormLock(false);

            Program.Client.LoginRequest();
        }
    }




    private void Connection_Accepted () {
        if (InvokeRequired) {
            Invoke(Connection_Accepted);
            return;
        }

        OpenMain();
        Config.Save();
    }
    private void Connection_Refused () {
        if (InvokeRequired) {
            Invoke(Connection_Refused);
            return;
        }

        FormLock(false);
        ConnectionTryUpdate("Refused");
    }

    private void PasswordChange_Accepted () {
        if (InvokeRequired) {
            Invoke(PasswordChange_Accepted);
            return;
        }

        PasswordTextField.Text = NewPasswordTextField.Text;
        NewPasswordTextField.Text = string.Empty;
        Config.config_passwordV = Config.config_newPasswordV;
        Config.config_newPasswordV = string.Empty;
        Config.Save();
    }

    private void Disconnected () {
        if (InvokeRequired) {
            Invoke(Disconnected);
            return;
        }

        Show();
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
        /*if (Program.FormChat != null) {
            Program.FormChat.Dispose();
        }*/
        if (Program.FormChat == null) {
            Program.FormChat = new FormChat();
        }

        Hide();
        Program.FormChat.Show();
    }



    private void ConnectionTryUpdate (string text) {
        LogText.Text = text;
    }

    private void LoginTextField_TextChanged (object sender, EventArgs e) {
        ConnectionTryUpdate(string.Empty);
    }
    private void PasswordTextField_TextChanged (object sender, EventArgs e) {
        ConnectionTryUpdate(string.Empty);
    }
    private void NewPasswordTextField_TextChanged (object sender, EventArgs e) {
        ConnectionTryUpdate(string.Empty);
    }



    internal void Log (string text) {
        LogText.Text = text;
        Program.Client.Log(text);
    }

}
