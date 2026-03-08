using System.Runtime.InteropServices;

namespace VoidNet;


internal partial class FormUsers : NetForm {
    internal FormUsers () {
        InitializeComponent();
        ApplyTheme();

        Program.Client.de_Server_Client_Connect += UserConnected;
        Program.Client.de_Server_Client_Connect_All += UserConnected_All;
        Program.Client.de_Server_Client_Disconnect += UserDisconnected;

        Program.Client.de_Sync_Login_All += UsersSync;

        Program.Client.de_Rehost += Reset;

        ToolStripMenuItem startRoomItem = new ToolStripMenuItem(NetConfig.message_createRoom);
        startRoomItem.Click += RoomStart;
        userContextMenu.Items.Add(startRoomItem);

    }
    internal void Reset () {
        UsersOnlineList.Items.Clear();
    }

    new internal void Show () {
        base.Show();

        Text = $"{NetConfig.NameUsers} ({Program.Client.Config.login})";
    }
    new internal void Hide () {
        base.Hide();

        UsersOnlineList.SelectedIndex = -1;
    }

    private void FormUsers_FormClosing (object sender, FormClosingEventArgs e) {
        if (e.CloseReason == CloseReason.UserClosing) {
            e.Cancel = true;
            Hide();
        }
    }



    private void UsersSync (List<ClientInfo> logins) {
        if (InvokeRequired) {
            Invoke(() => UsersSync(logins));
            return;
        }

        UsersAllList.Items.Clear();
        UsersAllList.Items.AddRange(logins.ToArray());
    }

    private void UserConnected (string name) {
        if (InvokeRequired) {
            Invoke(() => UserConnected(name));
            return;
        }

        UsersOnlineList.Items.Add(name);
    }
    private void UserConnected_All (List<string> names) {
        if (InvokeRequired) {
            Invoke(() => UserConnected_All(names));
            return;
        }

        UsersOnlineList.Items.AddRange(names.ToArray());
    }
    private void UserDisconnected (int idx) {
        if (InvokeRequired) {
            Invoke(() => UserDisconnected(idx));
            return;
        }

        UsersOnlineList.Items.RemoveAt(idx);
    }

    private ContextMenuStrip userContextMenu = new ContextMenuStrip();
    private void UsersOnlineList_MouseDown (object sender, MouseEventArgs e) {
        if (e.Button == MouseButtons.Right) {
            int idx = UsersOnlineList.IndexFromPoint(e.Location);
            if (idx != ListBox.NoMatches) UsersOnlineList.SelectedIndex = idx;
            else UsersOnlineList.SelectedIndex = -1;
            if (UsersOnlineList.SelectedIndex < 0) return;

            userContextMenu.Show(UsersOnlineList, e.Location);
        }
    }

    private async void RoomStart (object sender, EventArgs e) {
        Guid userGuid = Program.Client.UserNames.ElementAt(UsersOnlineList.SelectedIndex).Key;
        await Program.Client.SendMessage_Shared(Program.Client.tcpClient, PacketTypes.Room_Create, userGuid.ToString().ToPayload());

        Hide();
    }

}
