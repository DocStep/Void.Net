using System.Runtime.InteropServices;

namespace VoidNet;


internal partial class FormLogin : NetForm {
    internal FormLogin () {
        InitializeComponent();
        ApplyTheme();

        ApplyConfig();

        Text = NetConfig.NameLogin;
        Status_Text.Text = string.Empty;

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
        Login_TextField.Text = Program.Client.Config.login;
        Password_TextField.Text = Program.Client.Config.password;
        Host_CheckBox.Checked = Program.Client.Config.host;
        AutoLogin_CheckBox.Checked = Program.Client.Config.autoLogin;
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
        if (!Program.Client.IsConnectionReady) return;

        string name = Login_TextField.Text;
        if (string.IsNullOrEmpty(name)) return;

        if (!NetConfig.isValidPassword(Password_TextField.Text)) {
            Log(NetConfig.message_invalidPassword);
            return;
        }

        if (!string.IsNullOrEmpty(NewPassword_TextField.Text)) {
            ChangePassword_Send();
        } else {
            LogIn_Send();
        }
    }
    private void LogIn_Send () {
        LockElement(true);
        Program.Client.Config.login = Login_TextField.Text;
        Program.Client.Config.password = Password_TextField.Text;
        Program.Client.Config.autoLogin = AutoLogin_CheckBox.Checked;
        Program.Client.Config.host = Host_CheckBox.Checked;
        Program.Client.LoginRequest();
    }
    private void ChangePassword_Send () {
        if (!NetConfig.isValidPassword(NewPassword_TextField.Text)) {
            Log(NetConfig.message_invalidNewPassword);
            return;
        }

        LockElement(true);
        Program.Client.Config.login = Login_TextField.Text;
        Program.Client.Config.password = Password_TextField.Text;
        Program.Client.Config.newPassword = NewPassword_TextField.Text;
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
        if (Program.Client.Config.autoLogin &&
            !string.IsNullOrEmpty(Login_TextField.Text) &&
            NetConfig.isValidPassword(Password_TextField.Text)) {
            LogIn_Send();
        } else {
            Status_Text.Text = message;
            Login_Button.Enabled = true;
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

        Status_Text.Text = message;
    }


    private void Login_Accepted () {
        if (InvokeRequired) {
            Invoke(Login_Accepted);
            return;
        }

        Program.Client.Config.login = Login_TextField.Text;
        Program.Client.Config.password = Password_TextField.Text;
        Program.Client.Config.host = Host_CheckBox.Checked;
        Program.Client.Config.autoLogin = AutoLogin_CheckBox.Checked;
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

        string login = Login_TextField.Text ?? string.Empty;
        if (message == NetConfig.message_notRegistered(login)) {
            Status_Text.Text = "Not registered. Repeat the password above to create the account.";
            NewPassword_TextField.Focus();
        } else {
            Status_Text.Text = message;
        }
    }

    private void PasswordChange_Accepted () {
        if (InvokeRequired) {
            Invoke(PasswordChange_Accepted);
            return;
        }

        LockElement(false);
        Program.Client.Config.login = Login_TextField.Text;
        Program.Client.Config.password = NewPassword_TextField.Text;
        Program.Client.Config.newPassword = string.Empty;
        Program.Client.Config.Save();

        Password_TextField.Text = Program.Client.Config.password;
        NewPassword_TextField.Text = string.Empty;

        Status_Text.Text = "Password changed";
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

        Login_TextField.Enabled = enabled;
        Password_TextField.Enabled = enabled;
        NewPassword_TextField.Enabled = enabled;
        Host_CheckBox.Enabled = enabled;
        AutoLogin_CheckBox.Enabled = enabled;
        Login_Button.Enabled = enabled;

        if (enabled) {
            Status_Text.Text = string.Empty;
            Host_CheckBox.FlatStyle = FlatStyle.Flat;
            AutoLogin_CheckBox.FlatStyle = FlatStyle.Flat;
        } else {
            Host_CheckBox.FlatStyle = FlatStyle.System;
            AutoLogin_CheckBox.FlatStyle = FlatStyle.System;
            Status_Text.Text = $"Waiting {Server.NetServer.Name} response...";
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
        Status_Text.Text = text;
        Program.Client.Log(text);
    }

}
