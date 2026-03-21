using System.Linq;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Data.Core;
using Avalonia.Data.Core.Plugins;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using AvaloniaUI.ViewModels;
using AvaloniaUI.Views;
using VoidNet;

namespace AvaloniaUI;


public partial class App : Application {
    public override void Initialize () {
        AvaloniaXamlLoader.Load(this);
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