using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace VoidNet;


internal static class Dirs {

    internal const string chatFileFolder = @"";

    //internal const string chatFileName = "chathistory.dt";
    //internal static string chatFilePath => Path.Combine(Directory.GetCurrentDirectory(), chatFileName);

    internal const string chatsFolder = @"Chats";
    internal static string chatsFolderPath => Path.Combine(Directory.GetCurrentDirectory(), chatsFolder);

    internal const string filesFolder = @"Files";
    internal static string fileFolderPath => Path.Combine(Directory.GetCurrentDirectory(), filesFolder);

    internal const string loginsFileName = "logins.dt";
    internal static string loginsFilePath => Path.Combine(Directory.GetCurrentDirectory(), loginsFileName);


    internal static void DirectoryExists (string path) {
        if (!Directory.Exists(path)) Directory.CreateDirectory(path);
    } 
}
