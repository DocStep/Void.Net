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
    public static string chatFileFolderPath (string guidString) => Path.Combine(roomFolderPath(guidString), filesFolder);

    /// Strip any directory part and characters that are invalid in file names.
    public static string SanitizeFileName (string name) {
        if (string.IsNullOrWhiteSpace(name)) return "file";
        name = Path.GetFileName(name.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar));
        if (string.IsNullOrWhiteSpace(name) || name == "." || name == "..") return "file";

        char[] invalid = Path.GetInvalidFileNameChars();
        StringBuilder builder = new StringBuilder(name.Length);
        for (int i = 0; i < name.Length; i++) {
            char c = name[i];
            builder.Append(Array.IndexOf(invalid, c) >= 0 ? '_' : c);
        }
        string result = builder.ToString().Trim();
        if (result.Length == 0 || result == "." || result == "..") return "file";
        return result;
    }

    /// Files are stored per message id so same-named uploads don't overwrite each other.
    public static string chatFileMessagePath (string roomGuidString, Guid messageGuid, string name) =>
        Path.Combine(chatFileFolderPath(roomGuidString), messageGuid.ToString("N") + "_" + SanitizeFileName(name));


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
