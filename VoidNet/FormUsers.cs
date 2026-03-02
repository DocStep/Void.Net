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

        contextMenu = new ContextMenuStrip();
        startItem = new ToolStripMenuItem("Start");
        startItem.Click += RoomStart;
        contextMenu.Items.Add(startItem);
        UsersList.ContextMenuStrip = contextMenu;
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

    private ContextMenuStrip contextMenu;
    private ToolStripMenuItem startItem;
    private void UsersList_MouseDown (object sender, MouseEventArgs e) {
        if (e.Button == MouseButtons.Right) {
            if (UsersList.SelectedIndex < 0) return;
            UsersList.ContextMenuStrip.Show();
        }
    }

    private async void RoomStart (object sender, EventArgs e) {
        Console.WriteLine($"UsersList_Click {Program.Client.UserNames.Count} {UsersList.SelectedIndex}");

        Guid userGuid = Program.Client.UserNames.ElementAt(UsersList.SelectedIndex).Key;
        
        Console.WriteLine($"client userGuid: {userGuid.ToString()}");
        await Program.Client.SendMessage_Shared(Program.Client.tcpClient, PacketTypes.Room_Create, userGuid.ToString().ToPayload());
        Hide();
    }


}
