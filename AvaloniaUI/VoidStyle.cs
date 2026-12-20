using System;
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
    public string MessageText = "#E0E0E0";
    public double FontScale = FontScaleDefault;
    /// Bumped when defaults change so old auto-saved files migrate once.
    public int FontScaleVersion = 0;

    /// FontScale is stored normalised: 1.0 (=100%) is the default look.
    /// FontScaleBase is the physical multiplier applied on top of it; 100%
    /// renders at 105% of the previous 0.9 base.
    public const double FontScaleDefault = 1.0;
    public const double FontScaleBase = 0.945;

    public const double FontScaleMin = 0.75;
    public const double FontScaleMax = 1.5;
    public const double FontScaleStep = 0.05;

    public static readonly VoidStyle Defaults = new VoidStyle(newDefault: true);

    VoidStyle (bool newDefault) { }

    public static event Action? StyleChanged;
    public static void NotifyChanged () => StyleChanged?.Invoke();

    public static Color ParseColor (string? value, Color fallback) {
        if (string.IsNullOrWhiteSpace(value)) return fallback;
        try {
            return Color.Parse(value.Trim());
        } catch {
            return fallback;
        }
    }
    public static bool IsValidColor (string? value) {
        if (string.IsNullOrWhiteSpace(value)) return false;
        try {
            Color.Parse(value.Trim());
            return true;
        } catch {
            return false;
        }
    }



    public static VoidStyle Init () {
        VoidStyle? formStyle = Load();
        if (formStyle is null) formStyle = Create();
        if (!double.IsFinite(formStyle.FontScale) || formStyle.FontScale <= 0)
            formStyle.FontScale = FontScaleDefault;
        if (formStyle.FontScaleVersion < 3) {
            /// v0-v2 stored the physical scale. v0/v1 could still hold the old
            /// untouched 1.0 default (which rendered at 0.9). Convert physical
            /// to the normalised scale where 1.0 = default (=0.9 physical).
            double physical = formStyle.FontScale;
            if (formStyle.FontScaleVersion < 2 && Math.Abs(physical - 1.0) < 0.0001)
                physical = FontScaleBase;
            double normalized = physical / FontScaleBase;
            normalized = Math.Round((normalized - FontScaleMin) / FontScaleStep) * FontScaleStep + FontScaleMin;
            formStyle.FontScale = Math.Clamp(Math.Round(normalized, 4), FontScaleMin, FontScaleMax);
            formStyle.FontScaleVersion = 3;
        }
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
        try {
            if (File.Exists(filePath) &&
                string.Equals(File.ReadAllText(filePath), json, StringComparison.Ordinal))
                return this;
        } catch {
            /// Fall through and rewrite the file.
        }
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
