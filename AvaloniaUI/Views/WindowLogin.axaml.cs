using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia;
using Avalonia.Media;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using System;
using VoidNet;


namespace AvaloniaUI.Views;


public partial class WindowLogin : Window {
    /// Set when the chat window hands over to the login form (refused login /
    /// logout): never auto-login again from this window.
    public bool SuppressAutoLogin { get; set; }
    public string? InitialStatus { get; set; }

    public WindowLogin () {
        InitializeComponent();

        /// The whole login window drags, including while a login is pending,
        /// except interactive controls.
        AddHandler(PointerPressedEvent, Login_PointerPressed, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        Login_TextField.TextChanged += Login_TextField_TextChanged;

        Loaded += (s, e) => {
            this.Center();

            /// Re-shown after logout/refusal while the socket is still alive.
            if (NetClient.instance.IsConnectionReady) {
                LockElement(false);
                Login_Button.IsEnabled = true;
            }
        };

        //Login_Button.Button_Actions();

        ApplyConfig();

        Title = NetConfig.NameLogin;
        Status_Text.Text = InitialStatus ?? string.Empty;

        NetClient.instance.de_ConnectionAttempt += ConnectionAttempt;
        NetClient.instance.de_Connecting += ServerStatus_Received;
        NetClient.instance.de_Connected += Connected;
        NetClient.instance.de_NoServerBroadcaster += ServerStatus_Received;

        NetClient.instance.de_Login_Accepted += Login_Accepted;
        NetClient.instance.de_Server_Message_Status += Server_Message_Status_Refuse;
        NetClient.instance.de_PasswordChange_Accepted += PasswordChange_Accepted;
        NetClient.instance.de_Connection_Lost += Disconnected;
        NetClient.instance.de_Close += DisconnectClose;

        Closed += (_, _) => Unsubscribe();
    }


    private void Unsubscribe () {
        NetClient.instance.de_ConnectionAttempt -= ConnectionAttempt;
        NetClient.instance.de_Connecting -= ServerStatus_Received;
        NetClient.instance.de_Connected -= Connected;
        NetClient.instance.de_NoServerBroadcaster -= ServerStatus_Received;

        NetClient.instance.de_Login_Accepted -= Login_Accepted;
        NetClient.instance.de_Server_Message_Status -= Server_Message_Status_Refuse;
        NetClient.instance.de_PasswordChange_Accepted -= PasswordChange_Accepted;
        NetClient.instance.de_Connection_Lost -= Disconnected;
        NetClient.instance.de_Close -= DisconnectClose;
    }

    private void Login_PointerPressed (object? sender, PointerPressedEventArgs e) {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        if (IsInteractiveSource(e.Source)) return;

        BeginMoveDrag(e);
        e.Handled = true;
    }

    private static bool IsInteractiveSource (object? source) {
        if (source is not Visual visual) return false;

        for (Visual? current = visual; current is not null; current = current.GetVisualParent()) {
            /// Disabled inputs during a pending login do not consume clicks,
            /// so the window stays draggable even over the locked controls.
            if (current is Button or TextBox or ToggleButton or CheckBox) {
                if (current is InputElement { IsEffectivelyEnabled: true }) return true;
            }
        }
        return false;
    }

    private void OnKeyDown (object? sender, KeyEventArgs e) {
        if (e.Key == Key.Enter) {
            LogIn();
        }
    }


    private void ApplyConfig () {
        Login_TextField.Text = NetClient.instance.Config.login;
        string password = NetClient.instance.Config.password;
        if (string.IsNullOrEmpty(password) &&
            NetClient.instance.Config.TryGetSavedPassword(Login_TextField.Text, out string saved))
            password = saved;
        Password_TextField.Text = password;
        AutoLogin_CheckBox.IsChecked = NetClient.instance.Config.autoLogin;
        Host_CheckBox.IsChecked = NetClient.instance.Config.host;
    }

    private void Login_TextField_TextChanged (object? sender, TextChangedEventArgs e) {
        string login = Login_TextField.Text ?? string.Empty;
        if (string.IsNullOrWhiteSpace(login)) return;
        if (NetClient.instance.Config.TryGetSavedPassword(login, out string saved))
            Password_TextField.Text = saved;
    }
    internal static void Exit () {
        NetClient.instance.Disconnect();
        //Environment.Exit(0);
    }


    public void OnLoginClicked (object? sender, Avalonia.Interactivity.RoutedEventArgs e) {
        LogIn();
    }

    private async void LogIn () {
        if (!NetClient.instance.IsConnectionReady) return;

        string name = Login_TextField.Text!;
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
        NetClient.instance.Config.autoLogin = (bool)AutoLogin_CheckBox.IsChecked!;
        NetClient.instance.Config.host = (bool)Host_CheckBox.IsChecked!;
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
        RunOnUI(() => {
            if (!NetClient.instance.Config.autoLogin || SuppressAutoLogin)
                LockElement(true);
            /*if (!Program.Client.Config.autoLogin) {
                StatusText.Text = message;
                LoginButton.Enabled = false;
            }*/
        });
    }
    private void Connected (string message) {
        RunOnUI(() => {
            LockElement(false);
            if (NetClient.instance.Config.autoLogin && !SuppressAutoLogin &&
                !string.IsNullOrEmpty(Login_TextField.Text) &&
                NetConfig.isValidPassword(Password_TextField.Text)) {
                LogIn_Send();
            } else {
                Status_Text.Text = message;
                Login_Button.IsEnabled = true;
                if (string.IsNullOrEmpty(Login_TextField.Text)) Login_TextField.Focus();
                else Password_TextField.Focus();
            }
        });
    }

    private void ServerStatus_Received (string message) {
        RunOnUI(() => Status_Text.Text = message);
    }


    private void Login_Accepted () {
        RunOnUI(() => {
            Config_Update_Login();

            /// Hand over to the chat window; a later re-login (host failover)
            /// must not open a second one.
            Unsubscribe();

            Window window = new WindowChat();
            if (Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop)
                desktop.MainWindow = window;
            window.Show();

            Close();
        });
    }
    private void Config_Update_Login () {
        NetClient.instance.Config.login = Login_TextField.Text;
        NetClient.instance.Config.password = Password_TextField.Text;
        NetClient.instance.Config.autoLogin = AutoLogin_CheckBox.IsChecked == true;
        NetClient.instance.Config.host = Host_CheckBox.IsChecked == true;
        NetClient.instance.Config.RememberLogin(NetClient.instance.Config.login, NetClient.instance.Config.password);
        NetClient.instance.Config.Save();
    }
    private void Server_Message_Status_Refuse (string message) {
        RunOnUI(() => {
            LockElement(false);

            string login = Login_TextField.Text ?? string.Empty;
            if (message == NetConfig.message_notRegistered(login)) {
                Status_Text.Text = "Not registered. Repeat the password above to create the account.";
                NewPassword_TextField.Focus();
            } else {
                Status_Text.Text = message;
            }
        });
    }

    private void PasswordChange_Accepted () {
        RunOnUI(() => {
            LockElement(false);
            string login = Login_TextField.Text ?? string.Empty;
            string password = NewPassword_TextField.Text ?? string.Empty;
            NetClient.instance.Config.login = login;
            NetClient.instance.Config.password = password;
            NetClient.instance.Config.newPassword = string.Empty;
            NetClient.instance.Config.RememberLogin(login, password);
            NetClient.instance.Config.Save();

            Password_TextField.Text = NetClient.instance.Config.password;
            NewPassword_TextField.Text = string.Empty;

            Status_Text.Text = "Password changed";
        });
    }

    private void Disconnected () {
        RunOnUI(() => {
            Status_Text.Text = NetConfig.message_serverLost;
        });
    }

    private void DisconnectClose () {
        RunOnUI(Close);
    }


    private static void RunOnUI (Action action) {
        if (Dispatcher.UIThread.CheckAccess())
            action();
        else
            Dispatcher.UIThread.Post(action);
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