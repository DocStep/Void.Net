namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
internal class FormStyle {
    [Newtonsoft.Json.JsonConstructor]
    public FormStyle () { }

    internal Color ForeColor = FormConfig.Hex_ColorRGBA("#C7C3A7FF");
    internal Color BackColor = FormConfig.Hex_ColorRGBA("#1C1C1CFF");
    internal Color FormBackColor = FormConfig.Hex_ColorRGBA("#101010FF");


    internal static FormStyle Init () {
        FormStyle formStyle = Load();
        if (formStyle is null) formStyle = Create();
        formStyle.Save();
        return formStyle;
    }
    internal static FormStyle Load () {
        if (!File.Exists(filePath)) return null;

        string json = File.ReadAllText(filePath);
        FormStyle formStyle = Json.ToObj<FormStyle>(json);
        Console.WriteLine($"Style loaded");

        return formStyle;
    }
    internal static FormStyle Create () {
        FormStyle formStyle = new FormStyle();
        //formStyle.Save();
        return formStyle;
    }
    internal FormStyle Save () {
        string json = this.ToJson(pretty: true);
        File.WriteAllText(filePath, json);
        Console.WriteLine($"Style saved");
        return this;
    }


    [Newtonsoft.Json.JsonIgnore] internal const string fileName = "style.json";
    [Newtonsoft.Json.JsonIgnore]
    internal static readonly string filePath =
        Path.Combine(Directory.GetCurrentDirectory(), fileName);

}
