using System.Runtime.InteropServices;

namespace VoidNet;


internal partial class FormUsers : NetForm {
    internal FormUsers () {
        InitializeComponent();
        ApplyTheme();
        //AcceptButton = SendButton;

        Text = Text + $" ({Config.config_nameV})";

        Program.Client.de_Server_Client_Connect += UserConnect;
        Program.Client.de_Server_Client_Connect_All += UserConnect_All;
        Program.Client.de_Server_Client_Disconnect += UserDisconnect;
    }
    /*new internal void Show () {
        base.Show();
    }
    new internal void Hide () {
        base.Hide();
    }*/

    private void FormUsers_FormClosing (object sender, FormClosingEventArgs e) {
        if (e.CloseReason == CloseReason.UserClosing) {
            e.Cancel = true;
            Hide();
        }
    }


    private void UserConnect (string name) {
        UsersList.Items.Add(name);
    }
    private void UserConnect_All (List<string> names) {
        UsersList.Items.AddRange(names.ToArray());
    }
    private void UserDisconnect (int idx) {
        UsersList.Items.RemoveAt(idx);
    }


}
