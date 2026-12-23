using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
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
    /// The id goes after the readable name: `name_<id>.<ext>`.
    public static string chatFileMessagePath (string roomGuidString, Guid messageGuid, string name) {
        string safe = SanitizeFileName(name);
        string extension = Path.GetExtension(safe);
        string stem = safe;
        if (string.IsNullOrEmpty(extension) || extension == safe) {
            extension = string.Empty;
        } else {
            stem = safe.Substring(0, safe.Length - extension.Length);
        }
        if (string.IsNullOrEmpty(stem)) stem = "file";
        return Path.Combine(chatFileFolderPath(roomGuidString),
            stem + "_" + messageGuid.ToString("N") + extension);
    }

    /// Old storage layout: `<id>_<name>`; kept so existing files still resolve.
    public static string chatFileMessagePathLegacy (string roomGuidString, Guid messageGuid, string name) =>
        Path.Combine(chatFileFolderPath(roomGuidString), messageGuid.ToString("N") + "_" + SanitizeFileName(name));

    /// Resolve the on-disk file for a file message. `storageGuid` is the message
    /// whose id the file is stored under (Empty = this message's own id);
    /// duplicate attachments share one physical file through it.
    public static string chatFileResolvePath (string roomGuidString, Guid messageGuid, Guid storageGuid, string name) {
        Guid storage = storageGuid == Guid.Empty ? messageGuid : storageGuid;
        string token = storage.ToString("N");
        string folder = chatFileFolderPath(roomGuidString);
        if (Directory.Exists(folder)) {
            string legacyPrefix = token + "_";
            string newSuffix = "_" + token;
            try {
                foreach (string path in Directory.EnumerateFiles(folder)) {
                    string fileName = Path.GetFileName(path);
                    if (fileName.EndsWith(".part", StringComparison.OrdinalIgnoreCase)) continue;
                    if (fileName.StartsWith(legacyPrefix, StringComparison.OrdinalIgnoreCase))
                        return path;
                    string extension = Path.GetExtension(fileName);
                    string stem = extension.Length > 0
                        ? fileName.Substring(0, fileName.Length - extension.Length)
                        : fileName;
                    if (stem.EndsWith(newSuffix, StringComparison.OrdinalIgnoreCase))
                        return path;
                }
            } catch { }
        }
        return chatFileMessagePath(roomGuidString, storage, name);
    }

    public static string FileHashSha256 (string path) {
        using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete, 64 * 1024, FileOptions.SequentialScan);
        using SHA256 sha = SHA256.Create();
        return Convert.ToHexString(sha.ComputeHash(stream)).ToLowerInvariant();
    }

    public static string FileHashSha256 (byte[] data) {
        using SHA256 sha = SHA256.Create();
        return Convert.ToHexString(sha.ComputeHash(data)).ToLowerInvariant();
    }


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
