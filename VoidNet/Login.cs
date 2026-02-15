using System.Runtime.InteropServices;

namespace VoidNet;

public partial class Login : Form {
    public Login () {
        InitializeComponent();
        lib.EnableDarkMode(this.Handle);

        Dictionary<string, string> config = Config.ConfigLoad();
        string name = string.Empty;
        string ip = string.Empty;
        if (config != null) {
            name = config[Config.config_name];
            ip = config[Config.config_ip];
        }

        LoginTextField.Text = name;
        IPTextField.Text = ip;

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

        string ip = IPTextField.Text;
        //if (!Config.IsValidIPv4(ip) && !Config.IsValidIPv6(ip)) return;

        Main main = new Main(name, ip);
        main.de_OnConnectionTry += ConnectionTryUpdate;

        LoginTextField.Enabled = false;
        LoginButton.Enabled = false;
        
        bool res = await main.Init();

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
