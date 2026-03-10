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
        Program.Client.de_Connecting += ServerStatus_Received;
        Program.Client.de_Connected += Connected;
        Program.Client.de_NoServerBroadcaster += ServerStatus_Received;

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

        if (!NetConfig.isValidPassword(PasswordTextField.Text)) {
            Log(NetConfig.message_invalidPassword);
            return;
        }

        if (!string.IsNullOrEmpty(NewPasswordTextField.Text)) {
            ChangePassword_Send();
        } else {
            LogIn_Send();
        }
    }
    private void LogIn_Send () {
        LockElement(false);
        Program.Client.Config.login = LoginTextField.Text;
        Program.Client.Config.password = PasswordTextField.Text;
        Program.Client.Config.autoLogin = AutoLoginCheckBox.Checked;
        Program.Client.Config.host = HostCheckBox.Checked;
        Program.Client.LoginRequest();
    }
    private void ChangePassword_Send () {
        if (!NetConfig.isValidPassword(NewPasswordTextField.Text)) {
            Log(NetConfig.message_invalidNewPassword);
            return;
        }

        LockElement(false);
        Program.Client.Config.login = LoginTextField.Text;
        Program.Client.Config.password = PasswordTextField.Text;
        Program.Client.Config.newPassword = NewPasswordTextField.Text;
        Program.Client.ChangePassword();
    }




    private void ConnectionAttempt (string message) {
        if (InvokeRequired) {
            /// <> <!> error disposed
            Invoke(() => {
                if (IsDisposed) return;
                ConnectionAttempt(message);
            });
            return;
        }

        if (!Program.Client.Config.autoLogin)
            LockElement(true);
        /*if (!Program.Client.Config.autoLogin) {
            StatusText.Text = message;
            LoginButton.Enabled = false;
        }*/
    }
    private void Connected (string message) {
        if (InvokeRequired) {
            Invoke(() => {
                if (IsDisposed) return;
                Connected(message);
            });
            return;
        }

        LockElement(false);
        if (Program.Client.Config.autoLogin) {
            LogIn_Send();
        } else {
            StatusText.Text = message;
            LoginButton.Enabled = true;
        }
    }

    private void ServerStatus_Received (string message) {
        if (InvokeRequired) {
            Invoke(() => {
                if (IsDisposed) return;
                ServerStatus_Received(message);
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

        LockElement(false);
        
        StatusText.Text = message;
    }

    private void PasswordChange_Accepted () {
        if (InvokeRequired) {
            Invoke(PasswordChange_Accepted);
            return;
        }

        Program.Client.Config.login = LoginTextField.Text;
        Program.Client.Config.password = NewPasswordTextField.Text;
        Program.Client.Config.newPassword = string.Empty;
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



    private void LockElement (bool locked) {
        //return;
        bool enabled = !locked;

        LoginTextField.Enabled = enabled;
        PasswordTextField.Enabled = enabled;
        NewPasswordTextField.Enabled = enabled;
        HostCheckBox.Enabled = enabled;
        AutoLoginCheckBox.Enabled = enabled;
        LoginButton.Enabled = enabled;

        if (enabled) {
            StatusText.Text = string.Empty;
            HostCheckBox.FlatStyle = FlatStyle.Flat;
            AutoLoginCheckBox.FlatStyle = FlatStyle.Flat;
        } else {
            HostCheckBox.FlatStyle = FlatStyle.System;
            AutoLoginCheckBox.FlatStyle = FlatStyle.System;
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
