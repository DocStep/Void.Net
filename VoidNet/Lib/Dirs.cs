using System;
using System.Collections.Generic;
using System.Text;

namespace VoidNet;

internal static class Dirs {

    internal const string chatFileFolder = @"/";
    internal const string chatFileName = "ChatHistory.txt";

    internal static string chatFilePath => Path.Combine(Directory.GetCurrentDirectory(), chatFileName);

}
