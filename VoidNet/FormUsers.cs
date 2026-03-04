using System.Runtime.InteropServices;

namespace VoidNet;


internal partial class FormUsers : NetForm {
    internal FormUsers () {
        InitializeComponent();
        ApplyTheme();
        //AcceptButton = SendButton;

        Text = Text + $" ({Program.Client.Config.config_nameV})";

        Program.Client.de_Server_Client_Connect += UserConnected;
        Program.Client.de_Server_Client_Connect_All += UserConnected_All;
        Program.Client.de_Server_Client_Disconnect += UserDisconnected;

        Program.Client.de_Rehost += Reset;

        ToolStripMenuItem startRoomItem = new ToolStripMenuItem(NetConfig.message_createRoom);
        startRoomItem.Click += RoomStart;
        userContextMenu.Items.Add(startRoomItem);

    }
    internal void Reset () {
        UsersList.Items.Clear();
    }

    new internal void Show () {
        base.Show();

        Text = Text + $" ({Program.Client.Config.config_nameV})";
    }
    new internal void Hide () {
        base.Hide();

        UsersList.SelectedIndex = -1;
    }

    private void FormUsers_FormClosing (object sender, FormClosingEventArgs e) {
        if (e.CloseReason == CloseReason.UserClosing) {
            e.Cancel = true;
            Hide();
        }
    }

    private void UserConnected (string name) {
        if (InvokeRequired) {
            Invoke(() => UserConnected(name));
            return;
        }

        UsersList.Items.Add(name);
    }
    private void UserConnected_All (List<string> names) {
        if (InvokeRequired) {
            Invoke(() => UserConnected_All(names));
            return;
        }

        UsersList.Items.AddRange(names.ToArray());
    }
    private void UserDisconnected (int idx) {
        if (InvokeRequired) {
            Invoke(() => UserDisconnected(idx));
            return;
        }

        UsersList.Items.RemoveAt(idx);
    }

    private ContextMenuStrip userContextMenu = new ContextMenuStrip();
    private void UsersList_MouseDown (object sender, MouseEventArgs e) {
        if (e.Button == MouseButtons.Right) {
            int idx = UsersList.IndexFromPoint(e.Location);
            if (idx != ListBox.NoMatches) UsersList.SelectedIndex = idx;
            else UsersList.SelectedIndex = -1;

            if (UsersList.SelectedIndex < 0) return;
            userContextMenu.Show(UsersList, e.Location);
        }
    }

    private async void RoomStart (object sender, EventArgs e) {
        Guid userGuid = Program.Client.UserNames.ElementAt(UsersList.SelectedIndex).Key;
        await Program.Client.SendMessage_Shared(Program.Client.tcpClient, PacketTypes.Room_Create, userGuid.ToString().ToPayload());

        Hide();
    }


}
