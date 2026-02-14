using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace VoidNet;

internal static class Program {
    /// <summary>
    ///  The main entry point for the application.
    /// </summary>
    [STAThread]
    static async Task Main () {
        //lib.AllocConsole();

        ApplicationConfiguration.Initialize();
        Application.Run(new Login());
    }

}