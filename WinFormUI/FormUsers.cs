using System.Runtime.InteropServices;
using System.Collections.ObjectModel;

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

        userContextMenu = libf.ContextMenuStripDark(ForeColor);

        ToolStripMenuItem item_startRoom = new ToolStripMenuItem(NetConfig.message_createRoom);
        item_startRoom.Click += RoomStart;
        userContextMenu.Items.Add(item_startRoom);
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



    private void UsersSync (ObservableCollection<ClientInfo> clientAllInfos) {
        if (InvokeRequired) {
            Invoke(() => UsersSync(clientAllInfos));
            return;
        }

        UsersAllList.Items.Clear();
        UsersAllList.Items.AddRange(clientAllInfos.ToArray());
    }

    private void UserConnected (ClientInfo info) {
        if (InvokeRequired) {
            Invoke(() => UserConnected(info));
            return;
        }

        UsersOnlineList.Items.Add(info);
    }
    private void UserConnected_All (ObservableCollection<ClientInfo> clientOnlineInfos) {
        if (InvokeRequired) {
            Invoke(() => UserConnected_All(clientOnlineInfos));
            return;
        }

        UsersOnlineList.Items.AddRange(clientOnlineInfos.ToArray());
    }
    private void UserDisconnected (int idx) {
        if (InvokeRequired) {
            Invoke(() => UserDisconnected(idx));
            return;
        }

        UsersOnlineList.Items.RemoveAt(idx);
    }

    private ContextMenuStrip userContextMenu;
    private void UsersOnlineList_MouseDown (object sender, MouseEventArgs e) {
        if (e.Button == MouseButtons.Right) {
            if (!listBoxClickOnItem(sender, e)) return;

            toUserOnline = true;
            userContextMenu.Show((Control)sender, e.Location);
        }
    }
    private void UsersAllList_MouseDown (object sender, MouseEventArgs e) {
        if (e.Button == MouseButtons.Right) {
            if (!listBoxClickOnItem(sender, e)) return;

            toUserOnline = false;
            userContextMenu.Show((Control)sender, e.Location);
        }
    }

    private void UsersOnlineList_SelectedIndexChanged (object sender, EventArgs e) {
        if (0 <= UsersOnlineList.SelectedIndex)
            UsersAllList.SelectedIndex = -1;
    }
    private void UsersAllList_SelectedIndexChanged (object sender, EventArgs e) {
        if (0 <= UsersAllList.SelectedIndex)
            UsersOnlineList.SelectedIndex = -1;
    }


    private bool toUserOnline;
    private async void RoomStart (object sender, EventArgs e) {
        Guid userGuid;
        if (toUserOnline) {
            userGuid = Program.Client.UsersOnline.ElementAt(UsersOnlineList.SelectedIndex).guid;
        } else {
            userGuid = Program.Client.UsersAll.ElementAt(UsersAllList.SelectedIndex).guid;
        }

        await Program.Client.SendMessage_Shared(Program.Client.tcpClient, PacketTypes.Room_Create, userGuid.ToString().ToPayload());

        Hide();
    }


    private void UsersOnlineList_DrawItem (object sender, DrawItemEventArgs e) {
        ListBox_ItemDraw(sender, e);
    }
    private void UsersOnlineList_MeasureItem (object sender, MeasureItemEventArgs e) {
        if (e.Index < 0) return;

        ListBox listBox = UsersOnlineList;
        string text = listBox.Items[e.Index].ToString();
        SizeF size = e.Graphics.MeasureString(text, listBox.Font, listBox.Width);
        e.ItemHeight = (int)Math.Ceiling(size.Height + libf.listItem_Message_Height_Add);
    }

    private void UsersAllList_DrawItem (object sender, DrawItemEventArgs e) {
        ListBox_ItemDraw(sender, e);
    }
    private void UsersAllList_MeasureItem (object sender, MeasureItemEventArgs e) {
        if (e.Index < 0) return;

        ListBox listBox = UsersAllList;
        string text = listBox.Items[e.Index].ToString();
        SizeF size = e.Graphics.MeasureString(text, listBox.Font, listBox.Width);
        e.ItemHeight = (int)Math.Ceiling(size.Height + libf.listItem_Message_Height_Add);
    }

}
