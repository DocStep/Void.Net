using Microsoft.Extensions.Logging;
using VoidNet;

namespace MAUI;


public static class MauiProgram {
    public static MauiApp CreateMauiApp () {
        CrashHandlers.CrashHandlersInit(clean: true);

        string[] args = Environment.GetCommandLineArgs();
        NetConfig.Params(args);

        /// Net
        NetClient Client = new NetClient();

        /// UI
        /// Style
        VoidStyle.Init();

        var builder = MauiApp.CreateBuilder();
        /// <> <!> builder => builder!
        builder.UseMauiApp<App>()
            .ConfigureFonts(fonts => {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }

    //internal static NetClient Client;
    //internal static FormStyle Style;

}
