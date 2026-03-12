using System;
using System.Collections.Generic;
using System.Text;
using System.Runtime.InteropServices;
using System.Net;
using System.Net.Sockets;

namespace VoidNet;


internal static class libf {

    internal const int listItem_Height_Add = 10;
    internal const int listItem_Message_Height_Add = -2;


    internal static ContextMenuStrip ContextMenuStripDark (Color color) {
        ContextMenuStrip roomContextMenu = new ContextMenuStrip();
        roomContextMenu.Renderer = new ToolStripProfessionalRenderer(new DarkColorTable());
        roomContextMenu.ForeColor = color;
        return roomContextMenu;

    }

}
