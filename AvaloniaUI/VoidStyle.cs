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
    public static VoidStyle instance = null;


    /// Colors ARGB
    public string Foreground = "#FFFFFF";
    public string Background = "#101010";
    public string BackgroundInner = "#181818";
    public string Accent = "#9370DB";
    public string AccentAlt = "#BA55D3";
    public string Hover = "#40444444";
    public string Select = "#40A0A0A0";
    public string Support = "#696969";



    public static VoidStyle Init () {
        VoidStyle? formStyle = Load();
        if (formStyle is null) formStyle = Create();
        formStyle.Save();
        return formStyle;
    }
    public static VoidStyle? Load () {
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
