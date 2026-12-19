using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using System.Threading.Tasks;
using VoidNet;

namespace AvaloniaUI;


/// Single-letter fallback avatar. Draws the glyph geometry centered by its
/// actual ink bounds so it stays optically centered across fonts/platforms.
sealed class AvatarLetter : Control {
    public string Initial = "?";
    public double LetterSize = 14;
    public IBrush Fill = Brushes.Black;

    public override void Render (DrawingContext context) {
        if (string.IsNullOrEmpty(Initial)) return;

        FormattedText text = new FormattedText(
            Initial,
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            new Typeface(FontFamily.Parse("Consolas"), FontStyle.Normal, FontWeight.Bold),
            LetterSize,
            Brushes.Black);
        Geometry? geometry = text.BuildGeometry(new Point(0, 0));
        if (geometry is null) return;

        Rect bounds = geometry.Bounds;
        if (bounds.Width <= 0 || bounds.Height <= 0) return;

        double x = Bounds.Width / 2.0 - (bounds.X + bounds.Width / 2.0);
        double y = Bounds.Height / 2.0 - (bounds.Y + bounds.Height / 2.0);
        using (context.PushTransform(Matrix.CreateTranslation(x, y)))
            context.DrawGeometry(Fill, null, geometry);
    }
}


/// Placeholder / image avatars and file-image decoding helpers.
public static class Avatar {
    static readonly Dictionary<string, Bitmap?> avatarCache = new();
    static readonly Dictionary<string, (long length, DateTime write, Bitmap? bitmap)> fileCache = new();
    static readonly object cacheLock = new();

    public static Bitmap? TryBitmap (string? base64) {
        if (string.IsNullOrWhiteSpace(base64)) return null;

        lock (cacheLock) {
            if (avatarCache.TryGetValue(base64, out Bitmap? cached)) return cached;
        }

        Bitmap? bitmap = null;
        try {
            string data = base64;
            if (data.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) {
                int comma = data.IndexOf(',');
                if (comma >= 0) data = data[(comma + 1)..];
            }
            byte[] bytes = Convert.FromBase64String(data);
            if (bytes.Length > 0)
                bitmap = new Bitmap(new MemoryStream(bytes));
        } catch {
            bitmap = null;
        }

        lock (cacheLock) {
            if (avatarCache.Count > 64) avatarCache.Clear();
            avatarCache[base64] = bitmap;
        }
        return bitmap;
    }

    public static Bitmap? TryFileBitmap (string path) {
        try {
            if (!File.Exists(path)) return null;
            FileInfo info = new FileInfo(path);
            lock (cacheLock) {
                if (fileCache.TryGetValue(path, out var cached) &&
                    cached.length == info.Length && cached.write == info.LastWriteTimeUtc)
                    return cached.bitmap;
            }

            Bitmap? bitmap = null;
            try {
                byte[] bytes = File.ReadAllBytes(path);
                if (bytes.Length > 0)
                    bitmap = new Bitmap(new MemoryStream(bytes));
            } catch {
                bitmap = null;
            }

            lock (cacheLock) {
                if (fileCache.Count > 32) fileCache.Clear();
                fileCache[path] = (info.Length, info.LastWriteTimeUtc, bitmap);
            }
            return bitmap;
        } catch {
            return null;
        }
    }

    /// Concrete bitmap for an avatar: the uploaded image, or a rendered PNG of
    /// the letter fallback. Used for clipboard copy and image encoders.
    public static Bitmap? CreateBitmap (ClientInfo? info, int fallbackSize = 256) {
        Bitmap? bitmap = TryBitmap(info?.avatar);
        if (bitmap is not null) return bitmap;
        if (!Dispatcher.UIThread.CheckAccess()) return null;

        Control preview = Create(info, fallbackSize, attachCopyMenu: false);
        preview.Measure(new Size(fallbackSize, fallbackSize));
        preview.Arrange(new Rect(0, 0, fallbackSize, fallbackSize));
        using RenderTargetBitmap rendered = new(
            new PixelSize(fallbackSize, fallbackSize), new Vector(96, 96));
        rendered.Render(preview);
        using MemoryStream stream = new();
        rendered.Save(stream);
        stream.Position = 0;
        return new Bitmap(stream);
    }

    public static async Task<bool> CopyToClipboardAsync (Control owner, ClientInfo? info) {
        if (string.IsNullOrEmpty(info?.avatar) && info is null) return false;
        try {
            TopLevel? top = TopLevel.GetTopLevel(owner);
            IClipboard? clipboard = top?.Clipboard;
            if (clipboard is null) return false;
            Bitmap? bitmap = CreateBitmap(info);
            if (bitmap is null) return false;
            await clipboard.SetBitmapAsync(bitmap);
            if (top is WindowChat chat) chat.SetStatus("Image copied");
            return true;
        } catch {
            return false;
        }
    }

    /// Circular avatar: uploaded image if present, otherwise a coloured
    /// circle with the first letter of the display name.
    public static Control Create (ClientInfo? info, double size, bool attachCopyMenu = true) {
        Grid grid = new Grid { Width = size, Height = size, ClipToBounds = true };

        if (attachCopyMenu) {
            MenuItem copyItem = new() { Header = "Copy image" };
            copyItem.Click += async (_, _) => await CopyToClipboardAsync(grid, info);
            MenuFlyout flyout = new();
            flyout.Items.Add(copyItem);
            grid.ContextFlyout = flyout;
        }

        Ellipse ellipse = new Ellipse {
            Width = size,
            Height = size,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };

        Bitmap? bitmap = TryBitmap(info?.avatar);
        if (bitmap is not null) {
            ellipse.Fill = new ImageBrush(bitmap) { Stretch = Stretch.UniformToFill };
            grid.Children.Add(ellipse);
            return grid;
        }

        Color fallback = VoidStyle.ParseColor(VoidStyle.instance?.Accent, Color.Parse("#9370DB"));
        ellipse.Fill = new SolidColorBrush(VoidStyle.ParseColor(UserColors.UserColor(info, fallback.ToString()), fallback));

        string name = info?.name ?? info?.login ?? "?";
        name = name.Trim();
        string initial = name.Length > 0 ? char.ToUpperInvariant(name[0]).ToString() : "?";

        AvatarLetter letter = new AvatarLetter {
            Initial = initial,
            LetterSize = Math.Max(10, size * 0.45),
            Fill = Brushes.Black,
            Width = size,
            Height = size,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
        };

        grid.Children.Add(ellipse);
        grid.Children.Add(letter);
        return grid;
    }

}
