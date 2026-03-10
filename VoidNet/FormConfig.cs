namespace VoidNet;


internal static class FormConfig {

    internal const int message_status_time = 5000;


    extension(Color color) {
        internal string ToHex () {
            return $"#{color.R:X2}{color.G:X2}{color.B:X2}{color.A:X2}";
        }
    }

    internal static Color Hex_ColorRGBA (string hex) {
        if (string.IsNullOrWhiteSpace(hex)) return Color.Empty;

        if (hex[0] == '#') hex = hex.Substring(1);

        byte r = Convert.ToByte(hex.Substring(0, 2), 16);
        byte g = Convert.ToByte(hex.Substring(2, 2), 16);
        byte b = Convert.ToByte(hex.Substring(4, 2), 16);
        byte a = 8 <= hex.Length ? Convert.ToByte(hex.Substring(6, 2), 16) : (byte)255;

        Color color = Color.FromArgb(r, g, b);

        return color;
    }


    internal static Color convert_argb_rgba (Color color) {
        return Color.FromArgb(color.A, color.R, color.G, color.B);
    }

}
