using System;
using System.Collections.Generic;
using System.Text;

namespace VoidNet;


internal static class Logger {

    private static readonly object _lock = new object();
    internal static void Log (string text) {
        string path = Path.Combine(Directory.GetCurrentDirectory(), "runtime.info");
        lock (_lock) {
            File.WriteAllText(path, text + Environment.NewLine, Encoding.UTF8);
        }
    }

}
