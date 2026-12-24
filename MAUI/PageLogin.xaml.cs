using VoidNet;

namespace MAUI;


public partial class PageLogin : ContentPage {
    public PageLogin () {
        InitializeComponent();
        
        Login_Button.Button_Actions();

        //ApplyTheme();

        ApplyConfig();

        //Text = NetConfig.NameLogin;
        Status_Text.Text = string.Empty;

        NetClient.instance.de_ConnectionAttempt += ConnectionAttempt;
        NetClient.instance.de_Connecting += ServerStatus_Received;
        NetClient.instance.de_Connected += Connected;
        NetClient.instance.de_NoServerBroadcaster += ServerStatus_Received;

        NetClient.instance.de_Login_Accepted += Login_Accepted;
        NetClient.instance.de_Server_Message_Status += Server_Message_Status_Refuse;
        NetClient.instance.de_PasswordChange_Accepted += PasswordChange_Accepted;
        NetClient.instance.de_Connection_Lost += Disconnected;
        NetClient.instance.de_Close += DisconnectClose;

    }


    private void ApplyConfig () {
        Login_TextField.Text = NetClient.instance.Config.login;
        Password_TextField.Text = NetClient.instance.Config.password;
        Host_CheckBox.IsChecked = NetClient.instance.Config.host;
        AutoLogin_CheckBox.IsChecked = NetClient.instance.Config.autoLogin;
    }
    internal static void Exit () {
        NetClient.instance.Disconnect();
        Environment.Exit(0);
    }

    private async void OnLoginClicked (object sender, EventArgs e) {
        LogIn();
    }




    private async void LogIn () {
        if (!NetClient.instance.IsConnectionReady) return;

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

        Config_Update_Login0();

        NetClient.instance.LoginRequest();
    }
    private void Config_Update_Login0 () {
        NetClient.instance.Config.login = Login_TextField.Text;
        NetClient.instance.Config.password = Password_TextField.Text;
        NetClient.instance.Config.autoLogin = AutoLogin_CheckBox.IsChecked;
        NetClient.instance.Config.host = Host_CheckBox.IsChecked;
    }

    private void ChangePassword_Send () {
        if (!NetConfig.isValidPassword(NewPassword_TextField.Text)) {
            Log(NetConfig.message_invalidNewPassword);
            return;
        }

        LockElement(true);
        NetClient.instance.Config.login = Login_TextField.Text;
        NetClient.instance.Config.password = Password_TextField.Text;
        NetClient.instance.Config.newPassword = NewPassword_TextField.Text;
        NetClient.instance.ChangePassword();
    }



    private void ConnectionAttempt (string message) {
        if (!NetClient.instance.Config.autoLogin)
            LockElement(true);
        /*if (!Program.Client.Config.autoLogin) {
            StatusText.Text = message;
            LoginButton.Enabled = false;
        }*/
    }
    private void Connected (string message) {
        LockElement(false);
        if (NetClient.instance.Config.autoLogin &&
            !string.IsNullOrEmpty(Login_TextField.Text) &&
            NetConfig.isValidPassword(Password_TextField.Text)) {
            LogIn_Send();
        } else {
            Status_Text.Text = message;
            Login_Button.IsEnabled = true;
        }
    }

    private void ServerStatus_Received (string message) {
        Status_Text.Text = message;
    }


    private void Login_Accepted () {
        Config_Update_Login();

        Window window = new Window(new PageChat())!;
        window.Title = "Void.Net";
        window.Resize(1200, 800).Center();

        Application.Current?.OpenWindow(window);
        Application.Current?.CloseWindow(Application.Current.Windows[0]);
    }
    private void Config_Update_Login() {
        NetClient.instance.Config.login = Login_TextField.Text;
        NetClient.instance.Config.password = Password_TextField.Text;
        NetClient.instance.Config.host = Host_CheckBox.IsChecked;
        NetClient.instance.Config.autoLogin = AutoLogin_CheckBox.IsChecked;
        NetClient.instance.Config.Save();
    }
    private void Server_Message_Status_Refuse (string message) {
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
        LockElement(false);
        NetClient.instance.Config.login = Login_TextField.Text;
        NetClient.instance.Config.password = NewPassword_TextField.Text;
        NetClient.instance.Config.newPassword = string.Empty;
        NetClient.instance.Config.Save();

        Password_TextField.Text = NetClient.instance.Config.password;
        NewPassword_TextField.Text = string.Empty;

        Status_Text.Text = "Password changed";
    }

    private void Disconnected () {
        //MauiProgram.FormChat.Hide();
        //Show();

        Console.WriteLine($"{{OPEN LOGIN}}");
    }

    private void DisconnectClose () {
        Environment.Exit(0);
    }



    private void LockElement (bool locked) {
        bool enabled = !locked;

        Login_TextField.IsEnabled = enabled;
        Password_TextField.IsEnabled = enabled;
        NewPassword_TextField.IsEnabled = enabled;
        Host_CheckBox.IsEnabled = enabled;
        AutoLogin_CheckBox.IsEnabled = enabled;
        Login_Button.IsEnabled = enabled;

        if (enabled) {
            Status_Text.Text = string.Empty;
        } else {
            Status_Text.Text = $"Waiting {VoidNet.Server.NetServer.Name} response...";
        }
    }



    internal void Log (string text) {
        Status_Text.Text = text;
        NetClient.instance.Log(text);
    }

}
