using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using VoidNet;

namespace AvaloniaUI;


/// <summary>
/// Placeholder card shown while a file message is still uploading or
/// downloading: a blurred preview area with a progress bar on top.
/// </summary>
public sealed class FileTransferCard : Border {
    private readonly Guid fileGuid;
    private readonly ProgressBar progressBar;
    private readonly TextBlock statusText;
    private readonly TextBlock percentText;
    private bool subscribed;


    public FileTransferCard (Packet_File_Server file, bool isVideo, bool isImage) {
        fileGuid = file.guid;
        Tag = file.guid;

        bool preview = isVideo || isImage;
        Width = preview ? 340 : 300;
        CornerRadius = new CornerRadius(8);
        ClipToBounds = true;
        HorizontalAlignment = HorizontalAlignment.Left;
        Margin = new Thickness(0, 4, 0, 2);
        Background = new LinearGradientBrush {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
            GradientStops = {
                new GradientStop(Color.FromArgb(255, 42, 46, 58), 0),
                new GradientStop(Color.FromArgb(255, 28, 30, 40), 0.55),
                new GradientStop(Color.FromArgb(255, 58, 48, 72), 1),
            },
        };

        Grid root = new Grid();
        if (preview) root.Height = 190;

        /// Blurred placeholder glyph gives the card the soft "unloaded
        /// thumbnail" look without needing the file on disk yet.
        string glyph = isVideo ? "▶" : "🖼";
        TextBlock glyphBlock = new TextBlock {
            Text = glyph,
            FontSize = preview ? 64 : 30,
            Foreground = new SolidColorBrush(Color.FromArgb(120, 255, 255, 255)),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Effect = new BlurEffect { Radius = preview ? 7 : 4 },
            IsHitTestVisible = false,
        };
        if (!preview) {
            glyphBlock.HorizontalAlignment = HorizontalAlignment.Left;
            glyphBlock.Margin = new Thickness(12, 0, 0, 0);
        }
        root.Children.Add(glyphBlock);

        Border footer = new Border {
            Background = new SolidColorBrush(Color.FromArgb(170, 0, 0, 0)),
            Padding = new Thickness(10, 7, 10, 8),
            VerticalAlignment = VerticalAlignment.Bottom,
        };
        Grid.SetRow(footer, 0);
        Grid layout = new Grid {
            RowDefinitions = new RowDefinitions("Auto,Auto"),
            RowSpacing = 5,
        };
        statusText = new TextBlock {
            Text = file.name,
            Foreground = Brushes.White,
            FontSize = 12,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = preview ? 320 : 276,
        };
        layout.Children.Add(statusText);

        Grid progressRow = new Grid {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 8,
        };
        Grid.SetRow(progressRow, 1);
        progressBar = new ProgressBar {
            Minimum = 0,
            Maximum = 100,
            Value = 0,
            Height = 6,
            MinWidth = 180,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = new SolidColorBrush(Palette(c => c.Accent, "#9370DB")),
            Background = new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)),
            Tag = file.guid,
        };
        progressRow.Children.Add(progressBar);
        percentText = new TextBlock {
            Text = "0%",
            Foreground = Brushes.White,
            FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center,
            MinWidth = 34,
            TextAlignment = TextAlignment.Right,
        };
        Grid.SetColumn(percentText, 1);
        progressRow.Children.Add(percentText);
        layout.Children.Add(progressRow);

        footer.Child = layout;
        root.Children.Add(footer);
        if (preview) root.RowDefinitions = new RowDefinitions("*");
        Child = root;

        Apply(FileTransfers.Get(fileGuid));
        AttachedToVisualTree += (_, _) => Subscribe();
        DetachedFromVisualTree += (_, _) => Unsubscribe();
    }


    protected override void OnAttachedToVisualTree (VisualTreeAttachmentEventArgs e) {
        base.OnAttachedToVisualTree(e);
        Subscribe();
    }


    protected override void OnDetachedFromVisualTree (VisualTreeAttachmentEventArgs e) {
        base.OnDetachedFromVisualTree(e);
        Unsubscribe();
    }


    private void Subscribe () {
        if (subscribed) return;
        subscribed = true;
        FileTransfers.Changed += OnTransferChanged;
        Apply(FileTransfers.Get(fileGuid));
    }


    private void Unsubscribe () {
        if (!subscribed) return;
        subscribed = false;
        FileTransfers.Changed -= OnTransferChanged;
    }


    private void OnTransferChanged (Guid guid) {
        if (guid != fileGuid) return;
        if (Dispatcher.UIThread.CheckAccess()) Apply(FileTransfers.Get(fileGuid));
        else Dispatcher.UIThread.Post(() => Apply(FileTransfers.Get(fileGuid)));
    }


    private void Apply (FileTransfers.Snapshot? state) {
        if (state is null) return;

        bool upload = state.IsUpload;
        long done = Math.Max(0, state.Done);
        long total = Math.Max(0, state.Total);
        double percent = total > 0 ? Math.Clamp(done * 100.0 / total, 0, 100) : 0;

        progressBar.Value = percent;
        percentText.Text = $"{percent:0}%";
        string verb = upload ? "Uploading" : "Downloading";
        statusText.Text = total > 0
            ? $"{verb} • {MessagesStyles.FormatSize(done)} / {MessagesStyles.FormatSize(total)}"
            : verb + "...";
        ToolTip.SetTip(this, statusText.Text);
    }


    private static Color Palette (Func<VoidStyle, string?> pick, string fallback) {
        VoidStyle? style = VoidStyle.instance;
        return VoidStyle.ParseColor(style is null ? null : pick(style), Color.Parse(fallback));
    }
}
