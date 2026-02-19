using System;
using System.Collections.Generic;
using System.Text;

namespace VoidNet;


internal class NetForm : Form {
    internal NetForm () {
        
    }

    protected void ApplyTheme () {
        lib.EnableDarkMode(this.Handle);

    }


    protected override void OnFormClosing (FormClosingEventArgs e) {
        base.OnFormClosing(e);
        Exit();
    }

    internal static void Exit () {
        Program.Client.Disconnect();
        Application.Exit();
    }

}
