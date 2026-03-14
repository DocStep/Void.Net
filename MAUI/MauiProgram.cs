using Microsoft.Extensions.Logging;
using VoidNet;

namespace MAUI;


public static class MauiProgram {
    public static MauiApp CreateMauiApp () {
        CrashHandler.SetupCrashHandlers(clean: true);

        //try {
            //NetConfig.Params(args);

            /// Net
            Client = new NetClient();
            NetConfig.console = true;
            NetConfig.consoleFull = true;
            NetConfig.consoleClient = true;
            libn.ConsoleStart();

            /// UI
            /// Style
            Style = FormStyle.Init();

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
        /*} catch (Exception ex) {
#if WINDOWS
            CrashHandler.WriteCrashLog(ex, $"{nameof(MauiProgram)}.{nameof(MauiApp)}");
#endif
            return null;
        }*/
    }

    internal static NetClient Client;
    internal static FormStyle Style;


}
