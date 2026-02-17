using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace VoidNet;

internal static class Program {
    /// <summary>
    ///  The main entry point for the application.
    /// </summary>
    [STAThread]
    static async Task Main (string[] args) {
        bool enableConsole = args.Contains("-console");
        if (enableConsole) lib.ConsoleStart();

        for (int i = 0; i < args.Length; i++) {
            if (args[i] == "-port" && i + 1 < args.Length) {
                int port = int.Parse(args[i + 1]);
                NetConfig.port = port;
            }
        }

        CreateNet();

        ApplicationConfiguration.Initialize();
        Application.Run(new Login());
    }


    internal static NetClient Client;


    internal static void CreateNet () {
        Client = new NetClient();

        Config.Load();
        if (Config.config != null) {
            Config.config.TryGetValue(Config.config_nameK, out Config.config_nameV);
            Config.config.TryGetValue(Config.config_passwordK, out Config.config_passwordV);
        }

        //client.de_MessageReceived += AddMessage;
        //client.de_ScrollDown += ScrollDown;
        //client.de_Close += Exit;
    }


}