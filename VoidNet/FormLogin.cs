using System.Runtime.InteropServices;

namespace VoidNet;


internal partial class FormLogin : NetForm {
    internal FormLogin () {
        InitializeComponent();
        ApplyTheme();

        ApplyConfig();


        Program.Client.de_Login_Accepted += Connection_Accepted;
        Program.Client.de_Server_Message_Status += Server_Message_Status_Refuse;
        Program.Client.de_PasswordChange_Accepted += PasswordChange_Accepted;
        Program.Client.de_Disconnected += Disconnected;
        Program.Client.de_Close += DisconnectClose;
    }
    private void ApplyConfig () {
        LoginTextField.Text = Config.config_nameV;
        PasswordTextField.Text = Config.config_passwordV;

        StatusText.Text = string.Empty;
    }

    private void FormLogin_FormClosing (object sender, FormClosingEventArgs e) {
        /*Program.Client.de_Login_Accepted -= Connection_Accepted;
        Program.Client.de_Server_Message_Status -= Server_Message_Status_Refuse;
        Program.Client.de_PasswordChange_Accepted -= PasswordChange_Accepted;
        Program.Client.de_Disconnected -= Disconnected;
        Program.Client.de_Close -= DisconnectClose;*/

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




    private void Server_Message (string message) {
        if (InvokeRequired) {
            Invoke(() => Server_Message(message));
            return;
        }

        StatusText.Text = message;
    }

    private void Connection_Accepted () {
        if (InvokeRequired) {
            Invoke(Connection_Accepted);
            return;
        }

        Config.Save();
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

        PasswordTextField.Text = NewPasswordTextField.Text;
        NewPasswordTextField.Text = string.Empty;
        Config.config_passwordV = Config.config_newPasswordV;
        Config.config_newPasswordV = string.Empty;
        Config.Save();

        StatusText.Text = "Password changed";
    }

    private void Disconnected () {
        if (InvokeRequired) {
            Invoke(Disconnected);
            return;
        }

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
        if (locked) {
            LoginTextField.Enabled = false;
            PasswordTextField.Enabled = false;
            LoginButton.Enabled = false;
            NewPasswordTextField.Enabled = false;
            StatusText.Text = $"Waiting {Server.NetServer.nameConsole} response...";
        } else {
            LoginTextField.Enabled = true;
            PasswordTextField.Enabled = true;
            LoginButton.Enabled = true;
            NewPasswordTextField.Enabled = true;
            StatusText.Text = string.Empty;
        }
    }







    private void LoginTextField_TextChanged (object sender, EventArgs e) {
        StatusText.Text = string.Empty;
    }
    private void PasswordTextField_TextChanged (object sender, EventArgs e) {
        StatusText.Text = string.Empty;
    }
    private void NewPasswordTextField_TextChanged (object sender, EventArgs e) {
        StatusText.Text = string.Empty;
    }



    internal void Log (string text) {
        StatusText.Text = text;
        Program.Client.Log(text);
    }

}
