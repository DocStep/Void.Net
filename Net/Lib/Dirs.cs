using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace VoidNet;


public static class Dirs {

    public const string workingFolderName = "_Data";
    public static string workingFolderPath {
        get {
            string path = Path.Combine(Directory.GetCurrentDirectory(), workingFolderName);
            DirectoryExists(path);
            return path;
        }
    }

    public const string loginsFileName = "logins.dt";
    public static readonly string loginsFilePath = Path.Combine(workingFolderPath, loginsFileName);


    public const string roomsFolder = @"Chats";
    public static readonly string roomsFolderPath = Path.Combine(workingFolderPath, roomsFolder);
    public static string roomFolderPath (string guidString) => Path.Combine(roomsFolderPath, guidString.ToString());

    public const string chatFileName = @"chat.dt";
    public static string chatFilePath (string guidString) => Path.Combine(roomFolderPath(guidString), chatFileName);

    public const string metaFileName = @"meta.dt";
    public static string metaFilePath (string guidString) => Path.Combine(roomFolderPath(guidString), metaFileName);

    public static bool isValidRoom (string guidString) {
        if (Path.Exists(metaFilePath(guidString))) return false;
        return true;
    }


    public const string filesFolder = @"Files";
    //public static string fileFolderPath => Path.Combine(WorkingDir, filesFolder);
    public static string chatFileFolderPath (string guidString) => Path.Combine(roomFolderPath(guidString), filesFolder);


    public static void Write (string path, string text, bool append) {
        if (append) File.AppendAllText(path, text);
        else File.WriteAllText(path, text);
    }
    public static async void WriteAsync (string path, string text, bool append) {
        if (append) await File.AppendAllTextAsync(path, text);
        else await File.WriteAllTextAsync(path, text);
    }


    public static void DirectoryExists (string path) {
        if (!Directory.Exists(path)) Directory.CreateDirectory(path);
    }

    public static string FolderName (string path) {
        if (path == null) return null;
        return new DirectoryInfo(path).Name;
    }
    

}
