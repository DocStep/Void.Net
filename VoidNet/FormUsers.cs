using System.Runtime.InteropServices;

namespace VoidNet;


internal partial class FormUsers : NetForm {
    internal FormUsers () {
        InitializeComponent();
        ApplyTheme();
        //AcceptButton = SendButton;

        Text = Text + $" ({Program.Client.Config.config_nameV})";

        Program.Client.de_Server_Client_Connect += UserConnect;
        Program.Client.de_Server_Client_Connect_All += UserConnect_All;
        Program.Client.de_Server_Client_Disconnect += UserDisconnect;

        contextMenu = new ContextMenuStrip();
        startItem = new ToolStripMenuItem("Start");
        startItem.Click += RoomStart;
        contextMenu.Items.Add(startItem);
        //UsersList.ContextMenuStrip = contextMenu;

        Program.Client.de_Rehost += Reset;
    }
    void Reset () {
        UsersList.Items.Clear();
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
        if (InvokeRequired) {
            Invoke(() => UserConnect(name));
            return;
        }

        UsersList.Items.Add(name);
    }
    private void UserConnect_All (List<string> names) {
        if (InvokeRequired) {
            Invoke(() => UserConnect_All(names));
            return;
        }

        UsersList.Items.AddRange(names.ToArray());
    }
    private void UserDisconnect (int idx) {
        if (InvokeRequired) {
            Invoke(() => UserDisconnect(idx));
            return;
        }

        UsersList.Items.RemoveAt(idx);
    }

    private ContextMenuStrip contextMenu;
    private ToolStripMenuItem startItem;
    private void UsersList_MouseDown (object sender, MouseEventArgs e) {
        if (e.Button == MouseButtons.Right) {
            int idx = UsersList.IndexFromPoint(e.Location);
            if (idx != ListBox.NoMatches) UsersList.SelectedIndex = idx;
            else UsersList.SelectedIndex = -1;

            if (UsersList.SelectedIndex < 0) return;
            contextMenu.Show(UsersList, e.Location);
        }
    }

    private async void RoomStart (object sender, EventArgs e) {
        Guid userGuid = Program.Client.UserNames.ElementAt(UsersList.SelectedIndex).Key;
        await Program.Client.SendMessage_Shared(Program.Client.tcpClient, PacketTypes.Room_Create, userGuid.ToString().ToPayload());

        Hide();
    }


}
