namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
public class FormStyle {
    [Newtonsoft.Json.JsonConstructor]
    public FormStyle () { }

    public Color ForeColor = FormConfig.Hex_ColorRGBA("#C7C3A7FF");
    public Color BackColor = FormConfig.Hex_ColorRGBA("#1C1C1CFF");
    public Color FormBackColor = FormConfig.Hex_ColorRGBA("#101010FF");


    public static FormStyle Init () {
        FormStyle formStyle = Load();
        if (formStyle is null) formStyle = Create();
        formStyle.Save();
        return formStyle;
    }
    public static FormStyle Load () {
        if (!File.Exists(filePath)) return null;

        string json = File.ReadAllText(filePath);
        FormStyle formStyle = Json.ToObj<FormStyle>(json);
        Console.WriteLine($"Style loaded");

        return formStyle;
    }
    public static FormStyle Create () {
        FormStyle formStyle = new FormStyle();
        //formStyle.Save();
        return formStyle;
    }
    public FormStyle Save () {
        string json = this.ToJson(pretty: true);
        File.WriteAllText(filePath, json);
        Console.WriteLine($"Style saved");
        return this;
    }


    [Newtonsoft.Json.JsonIgnore] 
    public const string fileName = "style.json";
    [Newtonsoft.Json.JsonIgnore]
    public static readonly string filePath =
        Path.Combine(Directory.GetCurrentDirectory(), fileName);

}
