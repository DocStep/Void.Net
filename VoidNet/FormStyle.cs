namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
internal class FormStyle {
    [Newtonsoft.Json.JsonConstructor]
    public FormStyle () { }


    internal Color ForeColor = libf.Hex_Color("#C7C3A7");
    internal Color BackColor = libf.Hex_Color("#1C1C1C");
    internal Color FormBackColor = libf.Hex_Color("#121212");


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

        return formStyle;
    }
    internal static FormStyle Create () {
        FormStyle formStyle = new FormStyle();
        Color color = Color.FromArgb(255, 227, 208, 255);
        int argb = color.ToArgb();
        //formStyle.Save();
        return formStyle;
    }
    internal FormStyle Save () {
        string json = this.ToJson(pretty: true);
        File.WriteAllText(filePath, json);
        return this;
    }


    [Newtonsoft.Json.JsonIgnore] internal const string fileName = "style.json";
    [Newtonsoft.Json.JsonIgnore]
    internal static readonly string filePath =
        Path.Combine(Directory.GetCurrentDirectory(), fileName);

}
