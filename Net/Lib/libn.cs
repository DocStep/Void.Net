using System.Text;
using System.Runtime.InteropServices;

namespace VoidNet;


public static class libn {

    [DllImport("kernel32.dll")]
    private static extern bool AllocConsole ();
    internal static bool usesConsole = false;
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

    internal static int DictIdx<TKey, TValue> (IDictionary<TKey, TValue> dict, TKey key) {
        int i = 0;
        foreach (var k in dict.Keys) {
            if (EqualityComparer<TKey>.Default.Equals(k, key)) return i;
            i++;
        }
        return -1;
    }

}
