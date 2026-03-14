using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace VoidNet;


internal static class Dirs {

    public const string workingFolderName = "_Data";
    public static string workingFolderPath {
        get {
            string path = Path.Combine(Directory.GetCurrentDirectory(), workingFolderName);
            DirectoryExists(path);
            return path;
        }
    }

    internal const string loginsFileName = "logins.dt";
    internal static readonly string loginsFilePath = Path.Combine(workingFolderPath, loginsFileName);


    internal const string roomsFolder = @"Chats";
    internal static readonly string roomsFolderPath = Path.Combine(workingFolderPath, roomsFolder);
    internal static string roomFolderPath (string guidString) => Path.Combine(roomsFolderPath, guidString.ToString());

    internal const string chatFileName = @"chat.dt";
    internal static string chatFilePath (string guidString) => Path.Combine(roomFolderPath(guidString), chatFileName);

    internal const string metaFileName = @"meta.dt";
    internal static string metaFilePath (string guidString) => Path.Combine(roomFolderPath(guidString), metaFileName);

    internal static bool isValidRoom (string guidString) {
        if (Path.Exists(metaFilePath(guidString))) return false;
        return true;
    }


    internal const string filesFolder = @"Files";
    //internal static string fileFolderPath => Path.Combine(WorkingDir, filesFolder);
    internal static string chatFileFolderPath (string guidString) => Path.Combine(roomFolderPath(guidString), filesFolder);


    internal static void Write (string path, string text, bool append) {
        if (append) File.AppendAllText(path, text);
        else File.WriteAllText(path, text);
    }
    internal static async void WriteAsync (string path, string text, bool append) {
        if (append) await File.AppendAllTextAsync(path, text);
        else await File.WriteAllTextAsync(path, text);
    }


    internal static void DirectoryExists (string path) {
        if (!Directory.Exists(path)) Directory.CreateDirectory(path);
    }

    internal static string FolderName (string path) {
        if (path == null) return null;
        return new DirectoryInfo(path).Name;
    }
    

}
