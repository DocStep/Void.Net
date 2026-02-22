using System;
using System.Collections.Generic;
using System.Text;

namespace VoidNet;


internal class NetForm : Form {

    protected void ApplyTheme () {
        libf.EnableDarkMode(Handle);

    }


    internal static void Exit () {
        Program.Client.Disconnect();
        Application.Exit();
    }

}
