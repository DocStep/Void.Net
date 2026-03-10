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

    /// Win10 Dark Frame
    const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute (IntPtr hwnd, int attr, ref int attrValue, int attrSize);
    internal static void EnableDarkMode (IntPtr handle) {
        int useDark = 1;
        /// 91, 0, 255
        DwmSetWindowAttribute(handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDark, sizeof(int));
    }

    /// Win11 Dark Frame
    const int DWMWA_CAPTION_COLOR = 35;
    internal static void SetTitleBarColor (IntPtr handle) {
        int color = 0x000000; /// RGB black (0x00BBGGRR format not needed here)
        DwmSetWindowAttribute(handle, DWMWA_CAPTION_COLOR, ref color, sizeof(int));
    }


    const int DWMWA_TEXT_COLOR = 36;
    internal static void SetTitleTextColor (IntPtr handle, Color color) {
        int value = color.ToArgb();
        DwmSetWindowAttribute(handle, DWMWA_TEXT_COLOR, ref value, sizeof(int));
    }
    internal static void SetTitleBarColors (IntPtr handle) {
        int caption = Color.Black.ToArgb();
        int text = Color.Red.ToArgb();

        DwmSetWindowAttribute(handle, DWMWA_CAPTION_COLOR, ref caption, sizeof(int));
        DwmSetWindowAttribute(handle, DWMWA_TEXT_COLOR, ref text, sizeof(int));
    }



    internal static ContextMenuStrip ContextMenuStripDark (Color color) {
        ContextMenuStrip roomContextMenu = new ContextMenuStrip();
        roomContextMenu.Renderer = new ToolStripProfessionalRenderer(new DarkColorTable());
        roomContextMenu.ForeColor = color;
        return roomContextMenu;

    }


    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme (IntPtr hWnd, string pszSubAppName, string pszSubIdList);

    internal static void Apply (IntPtr handle) {
        SetWindowTheme(handle, "DarkMode_Explorer", null);
    }


    internal static string ToHex (this Color color) {
        return $"#{color.R:X2}{color.G:X2}{color.B:X2}";
    }

    internal static Color Hex_Color (string hex) {
        return ColorTranslator.FromHtml(hex);
    }

}
