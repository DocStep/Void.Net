using System.Text;
using System.Runtime.InteropServices;

namespace VoidNet;


public class libn {

    [DllImport("kernel32.dll")]
    static extern bool AllocConsole ();
    public static bool usesConsole = false;
    public static void ConsoleStart () {
        usesConsole = true;
        AllocConsole();
        Console.OutputEncoding = Encoding.UTF8;
        Console.InputEncoding = Encoding.UTF8;
    }
    public static void ConsoleTitle (string name) {
        if (!libn.usesConsole) return;
        Console.Title = name;
    }

}
