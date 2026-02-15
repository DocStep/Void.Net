using System;
using System.Collections.Generic;
using System.Text;

namespace VoidNet;

internal class NetMember {
    internal NetMember (string name) {
        this.name = name;
    }
    internal readonly string name = string.Empty;


    private object block = new object();
    protected async void ChatHistorySave (string text) {
        //lock (block) {
        string path = Dirs.chatFilePath;
        File.AppendAllText(path, text + Environment.NewLine);
        //Log("Chat Saved: " + path);
        //}
    }

    /*internal virtual void Log (string text) {
        Console.WriteLine(lib.ToLineFormat(name, text));
    }*/
    internal virtual void Log (string text, string nickname = null) {
        Console.WriteLine(lib.ToLineFormat(nickname != null ? nickname : name, text));
    }

}
