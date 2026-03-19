using VoidNet;
using Avalonia.Media;
using System.IO;

namespace AvaloniaUI;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
public class VoidStyle {
    [Newtonsoft.Json.JsonConstructor]
    public VoidStyle () {
        instance = this;
    }
    public static VoidStyle instance;

    public Color ForeColor = Color.Parse("#C7C3A7FF");
    public Color BackColor = Color.Parse("#1C1C1CFF");
    public Color FormBackColor = Color.Parse("#101010FF");


    public static VoidStyle Init () {
        VoidStyle formStyle = Load();
        if (formStyle is null) formStyle = Create();
        formStyle.Save();
        return formStyle;
    }
    public static VoidStyle Load () {
        if (!File.Exists(filePath)) return null;

        string json = File.ReadAllText(filePath);
        VoidStyle formStyle = Json.ToObj<VoidStyle>(json);
        System.Console.WriteLine($"Style loaded");

        return formStyle;
    }
    public static VoidStyle Create () {
        VoidStyle formStyle = new VoidStyle();
        //formStyle.Save();
        return formStyle;
    }
    public VoidStyle Save () {
        string json = this.ToJson(pretty: true);
        File.WriteAllText(filePath, json);
        System.Console.WriteLine($"Style saved");
        return this;
    }


    [Newtonsoft.Json.JsonIgnore] 
    public const string fileName = "style.json";
    [Newtonsoft.Json.JsonIgnore]
    public static readonly string filePath =
        Path.Combine(Dirs.workingFolderPath, fileName);

}
