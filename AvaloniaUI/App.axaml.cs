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


    void StyleApply (VoidStyle style) {
        var res = Application.Current!.Resources;

        res["Color.Foreground"] = Color.Parse(style.Foreground);
        res["Color.Background"] = Color.Parse(style.Background);
        res["Color.BackgroundInner"] = Color.Parse(style.BackgroundInner);
        res["Color.Accent"] = Color.Parse(style.Accent);
        res["Color.AccentAlt"] = Color.Parse(style.AccentAlt);
        res["Color.Hover"] = Color.Parse(style.Hover);
        res["Color.Select"] = Color.Parse(style.Select);
        res["Color.Support"] = Color.Parse(style.Support);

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