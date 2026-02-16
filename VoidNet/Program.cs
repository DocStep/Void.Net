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
                lib.port = port;
            }
        }


        ApplicationConfiguration.Initialize();
        Application.Run(new Login());
    }


    //internal static NetClient client;




}