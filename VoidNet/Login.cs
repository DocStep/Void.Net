using System.Runtime.InteropServices;

namespace VoidNet;

public partial class Login : Form {
    public Login () {
        InitializeComponent();
        lib.EnableDarkMode(this.Handle);

        Dictionary<string, string> config = Config.ConfigLoad();
        string name = string.Empty;
        if (config != null) {
            config.TryGetValue(Config.config_name, out name);
        }

        LoginTextField.Text = name;

        WaitingServerText.Text = string.Empty;
    }


    private void LoginTextField_KeyDown (object sender, KeyEventArgs e) {
        if (e.KeyCode == Keys.Enter) {
            e.Handled = true;
            e.SuppressKeyPress = true;
            LoginMain();
        }
    }
    private void LoginButton_Click (object sender, EventArgs e) {
        LoginMain();
    }

    private async void LoginMain () {
        string name = LoginTextField.Text.Trim();
        if (string.IsNullOrEmpty(name)) return;

        Main main = new Main(name);
        //main.de_OnConnectionTry += ConnectionTryUpdate;

        LoginTextField.Enabled = false;
        LoginButton.Enabled = false;
        ConnectionTryUpdate($"Searching {Server.NetServer.nameConsole}...");

        bool res = await main.client.Start();

        if (!res) {
            LoginTextField.Enabled = true;
            LoginButton.Enabled = true;
            ConnectionTryUpdate(string.Empty);
            return;
        }

        Hide();
        main.Show();
        Console.WriteLine();
    }

    private void ConnectionTryUpdate (string text) {
        WaitingServerText.Text = text;
    }

}
