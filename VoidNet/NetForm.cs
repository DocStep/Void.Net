using System;
using System.Collections.Generic;
using System.Text;

namespace VoidNet;


internal class NetForm : Form {

    protected void ApplyTheme () {
        libf.EnableDarkMode(Handle);
        for (int c = 0; c < Controls.Count; c++) {
            Control ctrl = Controls[c];
            switch (ctrl) {
                case ListBox listBox: {
                        libf.Apply(listBox.Handle);
                        break;
                    }
                case TextBox textBox: {

                        break;
                    }
                case Button button: {

                        break;
                    }
            }
        }
    }


    internal static void Exit () {
        Program.Client.Disconnect();
        Application.Exit();
    }

}
