using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace VoidNet;


internal static class Program {

    [STAThread]
    static void Main (string[] args) {
        CrashHandlers.SetupCrashHandlers();

        try {
            bool enableConsole = args.Contains("-console");
            if (enableConsole) libn.ConsoleStart();

            for (int i = 0; i < args.Length; i++) {
                if (args[i] == "-port" && i+1 < args.Length) {
                    if (int.TryParse(args[i+1], out int port))
                        NetConfig.port = port;
                }
                if (args[i] == "-portBroadcaster" && i+1 < args.Length) {
                    if (int.TryParse(args[i+1], out int port))
                        NetConfig.portBroadcaster = port;
                }
                if (enableConsole) NetConfig.debugClient = args.Contains("+client");
            }

            CreateNet();

            ApplicationConfiguration.Initialize();

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            //FormSwitcher = new FormSwitcher();
            FormLogin = new FormLogin();
            FormUsers = new FormUsers();
            FormChat = new FormChat();
            //FormSwitcher.Switch(FormLogin);
            Application.Run(FormLogin);
            /*if (FormLogin.ShowDialog() == DialogResult.OK) {
                Application.Run(new FormChat());
            }*/
            if (Program.Client.tcpClient.Connected)
                Program.Client.tcpClient.Close();
        } catch (Exception ex) {
            CrashHandlers.WriteCrashLog(ex, "Main.Catch");
        } finally {
            
        }
    }


    internal static NetClient Client;

    //internal static FormSwitcher FormSwitcher;
    internal static FormLogin FormLogin;
    internal static FormUsers FormUsers;
    internal static FormChat FormChat;


    internal static void CreateNet () {
        Client = new NetClient();

        Config.Load();
        if (Config.config != null) {
            Config.config.TryGetValue(Config.config_nameK, out Config.config_nameV);
            Config.config.TryGetValue(Config.config_passwordK, out Config.config_passwordV);
        }
    }

}