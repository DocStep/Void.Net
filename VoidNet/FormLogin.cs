using System.Runtime.InteropServices;

namespace VoidNet;


internal partial class FormLogin : NetForm {
    internal FormLogin () {
        InitializeComponent();
        ApplyTheme();

        ApplyConfig();

        Text = NetConfig.NameLogin;
        StatusText.Text = string.Empty;

        Program.Client.de_ConnectionAttempt += ConnectionAttempt;
        Program.Client.de_Connecting += StatusUpdate;
        Program.Client.de_Connected += Connected;
        Program.Client.de_NoServerBroadcaster += StatusUpdate;

        Program.Client.de_Login_Accepted += Login_Accepted;
        Program.Client.de_Server_Message_Status += Server_Message_Status_Refuse;
        Program.Client.de_PasswordChange_Accepted += PasswordChange_Accepted;
        Program.Client.de_Connection_Lost += Disconnected;
        Program.Client.de_Close += DisconnectClose;
    }
    private void ApplyConfig () {
        LoginTextField.Text = Program.Client.Config.login;
        PasswordTextField.Text = Program.Client.Config.password;
        HostCheckBox.Checked = Program.Client.Config.host;
        AutoLoginCheckBox.Checked = Program.Client.Config.autoLogin;
    }

    private void FormLogin_FormClosing (object sender, FormClosingEventArgs e) {
        Exit();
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
            FormLock(false);
            Program.Client.ChangePassword();
        } else {
            LogInSend();
        }
    }

    private void LogInSend () {
        FormLock(false);
        Program.Client.LoginRequest();
    }





    private void ConnectionAttempt (string message) {
        if (InvokeRequired) {
            Invoke(() => {
                if (IsDisposed) return;
                ConnectionAttempt(message);
            });
            return;
        }

        if (!Program.Client.Config.autoLogin) {
            StatusText.Text = message;
            LoginButton.Enabled = false;
        }
    }
    private void Connected (string message) {
        if (InvokeRequired) {
            Invoke(() => {
                if (IsDisposed) return;
                Connected(message);
            });
            return;
        }

        if (Program.Client.Config.autoLogin) {
            LogInSend();
        } else {
            StatusText.Text = message;
            LoginButton.Enabled = true;
        }
    }

    private void StatusUpdate (string message) {
        if (InvokeRequired) {
            Invoke(() => {
                if (IsDisposed) return;
                StatusUpdate(message);
            });
            return;
        }

        StatusText.Text = message;
    }


    private void Login_Accepted () {
        if (InvokeRequired) {
            Invoke(Login_Accepted);
            return;
        }

        Program.Client.Config.login = LoginTextField.Text;
        Program.Client.Config.password = PasswordTextField.Text;
        Program.Client.Config.host = HostCheckBox.Checked;
        Program.Client.Config.autoLogin = AutoLoginCheckBox.Checked;
        Program.Client.Config.Save();

        Hide();
        Program.FormChat.Show();
    }
    private void Server_Message_Status_Refuse (string message) {
        if (InvokeRequired) {
            Invoke(() => Server_Message_Status_Refuse(message));
            return;
        }

        FormLock(false);
        
        StatusText.Text = message;
    }

    private void PasswordChange_Accepted () {
        if (InvokeRequired) {
            Invoke(PasswordChange_Accepted);
            return;
        }

        Program.Client.Config.login = LoginTextField.Text;
        Program.Client.Config.password = NewPasswordTextField.Text;
        Program.Client.Config.config_newPassword = string.Empty;
        Program.Client.Config.Save();

        PasswordTextField.Text = Program.Client.Config.password;
        NewPasswordTextField.Text = string.Empty;

        StatusText.Text = "Password changed";
    }

    private void Disconnected () {
        if (InvokeRequired) {
            Invoke(Disconnected);
            return;
        }

        Program.FormChat.Hide();
        Show();
    }

    private void DisconnectClose () {
        if (InvokeRequired) {
            Invoke(DisconnectClose);
            return;
        }

        Application.Exit();
    }



    private void FormLock (bool locked) {
        bool enabled = !locked;

        LoginTextField.Enabled = enabled;
        PasswordTextField.Enabled = enabled;
        NewPasswordTextField.Enabled = enabled;
        AutoLoginCheckBox.Enabled = enabled;
        HostCheckBox.Enabled = enabled;
        LoginButton.Enabled = enabled;

        if (enabled) {
            StatusText.Text = string.Empty;
        } else {
            StatusText.Text = $"Waiting {Server.NetServer.Name} response...";
        }
    }




    /*private void LoginTextField_TextChanged (object sender, EventArgs e) {
        StatusText.Text = string.Empty;
    }*/
    //private void PasswordTextField_TextChanged (object sender, EventArgs e) {
    //    StatusText.Text = string.Empty;
    //}
    //private void NewPasswordTextField_TextChanged (object sender, EventArgs e) {
    //    StatusText.Text = string.Empty;
    //}



    internal void Log (string text) {
        StatusText.Text = text;
        Program.Client.Log(text);
    }

}
