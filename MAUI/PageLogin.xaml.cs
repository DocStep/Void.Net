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

        MauiProgram.Client.de_ConnectionAttempt += ConnectionAttempt;
        MauiProgram.Client.de_Connecting += ServerStatus_Received;
        MauiProgram.Client.de_Connected += Connected;
        MauiProgram.Client.de_NoServerBroadcaster += ServerStatus_Received;

        MauiProgram.Client.de_Login_Accepted += Login_Accepted;
        MauiProgram.Client.de_Server_Message_Status += Server_Message_Status_Refuse;
        MauiProgram.Client.de_PasswordChange_Accepted += PasswordChange_Accepted;
        MauiProgram.Client.de_Connection_Lost += Disconnected;
        MauiProgram.Client.de_Close += DisconnectClose;

    }
    private void ApplyConfig () {
        Login_TextField.Text = MauiProgram.Client.Config.login;
        Password_TextField.Text = MauiProgram.Client.Config.password;
        Host_CheckBox.IsChecked = MauiProgram.Client.Config.host;
        AutoLogin_CheckBox.IsChecked = MauiProgram.Client.Config.autoLogin;
    }
    internal static void Exit () {
        MauiProgram.Client.Disconnect();
        Environment.Exit(0);
    }

    private async void OnLoginClicked (object sender, EventArgs e) {
        LogIn();
    }




    private async void LogIn () {
        if (!MauiProgram.Client.tcpClient.Connected) return;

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
        LockElement(false);

        Config_Update_Login0();

        MauiProgram.Client.LoginRequest();
    }
    private void Config_Update_Login0 () {
        MauiProgram.Client.Config.login = Login_TextField.Text;
        MauiProgram.Client.Config.password = Password_TextField.Text;
        MauiProgram.Client.Config.autoLogin = AutoLogin_CheckBox.IsChecked;
        MauiProgram.Client.Config.host = Host_CheckBox.IsChecked;
    }

    private void ChangePassword_Send () {
        if (!NetConfig.isValidPassword(NewPassword_TextField.Text)) {
            Log(NetConfig.message_invalidNewPassword);
            return;
        }

        LockElement(false);
        MauiProgram.Client.Config.login = Login_TextField.Text;
        MauiProgram.Client.Config.password = Password_TextField.Text;
        MauiProgram.Client.Config.newPassword = NewPassword_TextField.Text;
        MauiProgram.Client.ChangePassword();
    }



    private void ConnectionAttempt (string message) {
        if (!MauiProgram.Client.Config.autoLogin)
            LockElement(true);
        /*if (!Program.Client.Config.autoLogin) {
            StatusText.Text = message;
            LoginButton.Enabled = false;
        }*/
    }
    private void Connected (string message) {
        LockElement(false);
        if (MauiProgram.Client.Config.autoLogin) {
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
        MauiProgram.Client.Config.login = Login_TextField.Text;
        MauiProgram.Client.Config.password = Password_TextField.Text;
        MauiProgram.Client.Config.host = Host_CheckBox.IsChecked;
        MauiProgram.Client.Config.autoLogin = AutoLogin_CheckBox.IsChecked;
        MauiProgram.Client.Config.Save();
    }
    private void Server_Message_Status_Refuse (string message) {
        LockElement(false);

        Status_Text.Text = message;
    }

    private void PasswordChange_Accepted () {
        MauiProgram.Client.Config.login = Login_TextField.Text;
        MauiProgram.Client.Config.password = NewPassword_TextField.Text;
        MauiProgram.Client.Config.newPassword = string.Empty;
        MauiProgram.Client.Config.Save();

        Password_TextField.Text = MauiProgram.Client.Config.password;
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
        MauiProgram.Client.Log(text);
    }

}
