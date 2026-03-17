using System;
using System.Collections.Generic;
using System.Text;

namespace VoidNet;


public static class Logger {

    private static readonly object _lock = new object();
    public static void Log (string text) {
        string path = Path.Combine(Dirs.workingFolderPath, "runtime.info");
        lock (_lock) {
            File.WriteAllText(path, text + Environment.NewLine, Encoding.UTF8);
        }
    }

}
