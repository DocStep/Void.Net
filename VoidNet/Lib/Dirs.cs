using System;
using System.Collections.Generic;
using System.Text;

namespace VoidNet;

internal static class Dirs {

    internal const string chatFileFolder = @"/";
    internal const string chatFileName = "chathistory.dt";
    internal static string chatFilePath => Path.Combine(Directory.GetCurrentDirectory(), chatFileName);

    internal const string loginsFileName = "logins.dt";
    internal static string loginsFilePath => Path.Combine(Directory.GetCurrentDirectory(), loginsFileName);

}
