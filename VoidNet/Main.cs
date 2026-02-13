using System.Runtime.InteropServices;

namespace VoidNet;

public partial class Main : Form {
    public Main (string name) {
        InitializeComponent();

        //SetTitleBarColor(this.Handle); /// Win11
        EnableDarkMode(this.Handle);

        this.name = name;
    }

    string name;

    /// Win10
    const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute (IntPtr hwnd, int attr, ref int attrValue, int attrSize);
    void EnableDarkMode (IntPtr handle) {
        int useDark = 1;
        DwmSetWindowAttribute(handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDark, sizeof(int));
    }

    /// Win11
    const int DWMWA_CAPTION_COLOR = 35;
    void SetTitleBarColor (IntPtr handle) {
        int color = 0x000000; /// RGB black (0x00BBGGRR format not needed here)
        DwmSetWindowAttribute(handle, DWMWA_CAPTION_COLOR, ref color, sizeof(int));
    }

    private async void Send_Click (object sender, EventArgs e) {
        SendMessage();
    }

    private async void SendMessage () {
        string text = TextField.Text;
        if (string.IsNullOrEmpty(text)) return;
        await client.Send(text, port);
        TextField.Text = string.Empty;
    }


    internal bool AddMessage (string user, string text) {
        MessagesList.Items.Add(user + ": " + text);
        return true;
    }



    internal const int port = 5000;

    private NetServer server;
    private NetClient client;

    private async void Main_Load (object sender, EventArgs e) {
        client = new NetClient(name);
        server = new NetServer(this);
        server.OnMessage += msg => BeginInvoke(() => AddMessage("Server got: ", msg));

        _ = server.Start(port);


        /*server = new NetServer(this);
        client = new NetClient();*/
        //client.Send();
    }




    protected override void OnFormClosed (FormClosedEventArgs e) {
        base.OnFormClosed(e);
        Application.Exit();
    }

    private void TextField_KeyDown (object sender, KeyEventArgs e) {
        if (e.KeyCode == Keys.Enter) {
            e.Handled = true; // Mark the event as handled to potentially stop further processing
            e.SuppressKeyPress = true; // Prevents the system "ding" sound
            SendMessage();
        }
    }

}
