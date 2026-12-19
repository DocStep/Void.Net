using System.Linq;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Data.Core;
using Avalonia.Data.Core.Plugins;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Avalonia.Media;
using AvaloniaUI.ViewModels;
using AvaloniaUI.Views;
using System;
using VoidNet;

namespace AvaloniaUI;


public partial class App : Application {
    public override void Initialize () {
        AvaloniaXamlLoader.Load(this);
    }


    public void StyleApply (VoidStyle style) {
        var res = Application.Current!.Resources;

        res["Color.Foreground"] = VoidStyle.ParseColor(style.Foreground, Color.Parse("#FFFFFF"));
        res["Color.Background"] = VoidStyle.ParseColor(style.Background, Color.Parse("#101010"));
        res["Color.BackgroundInner"] = VoidStyle.ParseColor(style.BackgroundInner, Color.Parse("#181818"));
        res["Color.Accent"] = VoidStyle.ParseColor(style.Accent, Color.Parse("#9370DB"));
        res["Color.AccentAlt"] = VoidStyle.ParseColor(style.AccentAlt, Color.Parse("#BA55D3"));
        res["Color.Hover"] = VoidStyle.ParseColor(style.Hover, Color.Parse("#40444444"));
        res["Color.Select"] = VoidStyle.ParseColor(style.Select, Color.Parse("#40A0A0A0"));
        res["Color.Support"] = VoidStyle.ParseColor(style.Support, Color.Parse("#696969"));
        res["Color.MessageText"] = VoidStyle.ParseColor(style.MessageText, Color.Parse("#E0E0E0"));

        Color accentColor = VoidStyle.ParseColor(style.Accent, Color.Parse("#9370DB"));
        Color accentAltColor = VoidStyle.ParseColor(style.AccentAlt, Color.Parse("#BA55D3"));
        double luma = 0.299 * accentColor.R + 0.587 * accentColor.G + 0.114 * accentColor.B;
        byte Desat (byte channel) => (byte)Math.Clamp(Math.Round(channel * 0.5 + luma * 0.5), 0, 255);
        res["Color.TextSelection"] = Color.FromArgb(150, Desat(accentColor.R), Desat(accentColor.G), Desat(accentColor.B));

        /// Keep Fluent's accent-dependent resources on the app accent
        /// instead of the OS accent colour.
        byte Shade (byte channel, double factor) => (byte)Math.Clamp(Math.Round(channel * factor), 0, 255);
        res["SystemAccentColor"] = accentColor;
        res["SystemAccentColorLight1"] = accentAltColor;
        res["SystemAccentColorLight2"] = Color.FromRgb(Shade(accentAltColor.R, 1.15), Shade(accentAltColor.G, 1.15), Shade(accentAltColor.B, 1.15));
        res["SystemAccentColorLight3"] = Color.FromRgb(Shade(accentAltColor.R, 1.3), Shade(accentAltColor.G, 1.3), Shade(accentAltColor.B, 1.3));
        res["SystemAccentColorDark1"] = Color.FromRgb(Shade(accentColor.R, 0.82), Shade(accentColor.G, 0.82), Shade(accentColor.B, 0.82));
        res["SystemAccentColorDark2"] = Color.FromRgb(Shade(accentColor.R, 0.68), Shade(accentColor.G, 0.68), Shade(accentColor.B, 0.68));
        res["SystemAccentColorDark3"] = Color.FromRgb(Shade(accentColor.R, 0.54), Shade(accentColor.G, 0.54), Shade(accentColor.B, 0.54));

        double normalized = double.IsFinite(style.FontScale) && style.FontScale > 0
            ? Math.Clamp(style.FontScale, VoidStyle.FontScaleMin, VoidStyle.FontScaleMax)
            : VoidStyle.FontScaleDefault;
        double scale = normalized * VoidStyle.FontScaleBase;
        foreach (double baseSize in new double[] { 11, 12, 13, 14, 16, 17, 18, 19, 20, 22, 28, 30, 32 })
            res[$"FontSize.{baseSize:0}"] = Math.Round(baseSize * scale, 2);

        VoidStyle.NotifyChanged();
    }

    public static void RefreshStyle () {
        if (Application.Current is App app && VoidStyle.instance is not null)
            app.StyleApply(VoidStyle.instance);
    }


    public override void OnFrameworkInitializationCompleted () {
        CrashHandlers.CrashHandlersInit(clean: true);

        string[] args = System.Environment.GetCommandLineArgs();
        NetConfig.Params(args);

        /// Net
        NetClient Client = new NetClient();

        /// UI
        /// Style
        VoidStyle.Init();
        StyleApply(VoidStyle.instance);


        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop) {
            // Avoid duplicate validations from both Avalonia and the CommunityToolkit.
            // More info: https://docs.avaloniaui.net/docs/guides/development-guides/data-validation#manage-validationplugins
            DisableAvaloniaDataAnnotationValidation();

            /// Seamless login: an already logged-in account skips the login window.
            Config config = Client.Config;
            bool autoLogin = config.autoLogin &&
                !string.IsNullOrEmpty(config.login) &&
                NetConfig.isValidPassword(config.password);

            if (autoLogin)
                desktop.MainWindow = new WindowChat();
            else
                desktop.MainWindow = new WindowLogin {
                    DataContext = new WindowLogin_ViewModel(),
                };
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void DisableAvaloniaDataAnnotationValidation () {
        // Get an array of plugins to remove
        var dataValidationPluginsToRemove =
            BindingPlugins.DataValidators.OfType<DataAnnotationsValidationPlugin>().ToArray();

        // remove each entry found
        foreach (var plugin in dataValidationPluginsToRemove) {
            BindingPlugins.DataValidators.Remove(plugin);
        }
    }

}