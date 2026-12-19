using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using VoidNet;

namespace AvaloniaUI;


/// Colored chat icons: a single person for direct chats, a group glyph for rooms.
public static class RoomIcon {
    // Material-style 24x24 viewbox paths.
    const string singlePath =
        "M12 12c2.21 0 4-1.79 4-4s-1.79-4-4-4-4 1.79-4 4 1.79 4 4 4zm0 2c-2.67 0-8 1.34-8 4v2h16v-2c0-2.66-5.33-4-8-4z";
    const string groupPath =
        "M16 11c1.66 0 2.99-1.34 2.99-3S17.66 5 16 5c-1.66 0-3 1.34-3 3s1.34 3 3 3zm-8 0c1.66 0 2.99-1.34 2.99-3S9.66 5 8 5C6.34 5 5 6.34 5 8s1.34 3 3 3zm0 2c-2.33 0-7 1.17-7 3.5V19h14v-2.5c0-2.33-4.67-3.5-7-3.5zm8 0c-.29 0-.62.02-.97.05 1.16.84 1.97 1.97 1.97 3.45V19h6v-2.5c0-2.33-4.67-3.5-7-3.5z";

    public static bool IsGroup (Room? room) {
        if (room is null) return false;
        if (room.guid == Room.message_roomDefaultGuid) return true;
        return room.MemberGuids is { Count: > 2 };
    }

    /// Deterministic color so every chat gets its own distinguishable tint.
    public static Color ColorFor (Room room) {
        string key = room.guid == Room.message_roomDefaultGuid
            ? "default:" + (room.name ?? "General")
            : room.guid.ToString();

        uint hash = 2166136261;
        for (int i = 0; i < key.Length; i++) {
            hash ^= key[i];
            hash *= 16777619;
        }
        double hue = (hash % 360) / 360.0;
        double saturation = IsGroup(room) ? 0.62 : 0.52;
        double lightness = 0.50;
        return HslToRgb(hue, saturation, lightness);
    }

    static Color HslToRgb (double h, double s, double l) {
        if (s <= 0) {
            byte v = (byte)Math.Round(l * 255);
            return Color.FromRgb(v, v, v);
        }
        double q = l < 0.5 ? l * (1 + s) : l + s - l * s;
        double p = 2 * l - q;
        static double HueToRgb (double p, double q, double t) {
            if (t < 0) t += 1;
            if (t > 1) t -= 1;
            if (t < 1.0 / 6.0) return p + (q - p) * 6 * t;
            if (t < 1.0 / 2.0) return q;
            if (t < 2.0 / 3.0) return p + (q - p) * (2.0 / 3.0 - t) * 6;
            return p;
        }
        byte r = (byte)Math.Round(HueToRgb(p, q, h + 1.0 / 3.0) * 255);
        byte g = (byte)Math.Round(HueToRgb(p, q, h) * 255);
        byte b = (byte)Math.Round(HueToRgb(p, q, h - 1.0 / 3.0) * 255);
        return Color.FromRgb(r, g, b);
    }

    public static Control Create (Room? room, double size) {
        Color color = room is null
            ? VoidStyle.ParseColor(VoidStyle.instance?.Accent, Color.Parse("#9370DB"))
            : ColorFor(room);

        Grid grid = new Grid {
            Width = size,
            Height = size,
            ClipToBounds = true,
        };

        Border circle = new Border {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(size / 2),
            Background = new SolidColorBrush(color),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        grid.Children.Add(circle);

        double glyphSize = size * 0.66;
        /// Render the 24x24 Material viewbox inside a Viewbox so the glyph is
        /// centered by its intended frame (Path.Stretch top-aligns the ink).
        Canvas glyphCanvas = new Canvas {
            Width = 24,
            Height = 24,
            Background = Brushes.Transparent,
        };
        Path glyph = new Path {
            Data = StreamGeometry.Parse(IsGroup(room) ? groupPath : singlePath),
            Fill = Brushes.White,
            Stretch = Stretch.None,
        };
        glyphCanvas.Children.Add(glyph);

        Viewbox glyphHost = new Viewbox {
            Width = glyphSize,
            Height = glyphSize,
            Stretch = Stretch.Uniform,
            Child = glyphCanvas,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
        };
        grid.Children.Add(glyphHost);
        return grid;
    }
}
