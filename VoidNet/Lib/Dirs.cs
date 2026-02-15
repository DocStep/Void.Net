using System;
using System.Collections.Generic;
using System.Text;

namespace VoidNet;

internal static class Dirs {

    internal const string chatFileFolder = @"/";
    internal const string chatFileName = "chathistory.dt";
    internal static string chatFilePath => Path.Combine(Directory.GetCurrentDirectory(), chatFileName);



    internal const string configFileFolder = @"/";
    internal const string configFileName = "config.cfg";

    internal const string config_name = "name";


}
