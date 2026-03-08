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

            bool enableConsoleClient = args.Contains("-client");
            if (enableConsoleClient) {
                libn.ConsoleStart();
                NetConfig.debugClient = enableConsoleClient;
            }

            for (int i = 0; i < args.Length; i++) {
                if (args[i] == "-port" && i+1 < args.Length) {
                    if (int.TryParse(args[i+1], out int port))
                        NetConfig.port = port;
                }
                if (args[i] == "-portBroadcaster" && i+1 < args.Length) {
                    if (int.TryParse(args[i+1], out int port))
                        NetConfig.portBroadcaster = port;
                }
            }

            Client = new NetClient();

            
            ApplicationConfiguration.Initialize();

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            FormLogin = new FormLogin();
            FormUsers = new FormUsers();
            FormChat = new FormChat();
            Application.Run(FormLogin);

        } catch (Exception ex) {
            string src = $"{nameof(Program)}.{nameof(Main)}";
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"Error: {src}");
            CrashHandlers.WriteCrashLog(ex, src);
        } finally {
            if (Program.Client.tcpClient.Connected)
                Program.Client.tcpClient.Close();
        }

        Console.WriteLine($"Program End");

    }


    internal static NetClient Client;

    internal static FormLogin FormLogin;
    internal static FormUsers FormUsers;
    internal static FormChat FormChat;

}