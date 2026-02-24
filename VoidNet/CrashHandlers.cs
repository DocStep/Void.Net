using System;
using System.Collections.Generic;
using System.Text;

namespace VoidNet;

internal class CrashHandlers {
    internal static void SetupCrashHandlers () {

        /// WinForms UI thread
        Application.ThreadException += (sender, e) => {
            WriteCrashLog(e.Exception, "WinForms.ThreadException");
        };

        /// Non-UI threads
        AppDomain.CurrentDomain.UnhandledException += (sender, e) => {
            if (e.ExceptionObject is Exception ex)
                WriteCrashLog(ex, "AppDomain.UnhandledException");
        };

        /// Unobserved async Task exceptions
        TaskScheduler.UnobservedTaskException += (sender, e) => {
            WriteCrashLog(e.Exception, "TaskScheduler.UnobservedTaskException");
            e.SetObserved();
        };
    }


    private static readonly object _lock = new object();
    internal static void WriteCrashLog (Exception ex, string source) {

        try {

            string log =
                "========== CRASH ==========\n" +
                $"Time: {DateTime.UtcNow:O}\n" +
                $"Source: {source}\n" +
                $"Message: {ex.Message}\n" +
                $"StackTrace:\n{ex.StackTrace}\n" +
                $"Inner:\n{ex.InnerException}\n\n";

            string folder = Directory.GetCurrentDirectory();

            Directory.CreateDirectory(folder);

            lock (_lock) {
                File.AppendAllText(Path.Combine(folder, "crash.log"), log, Encoding.UTF8);
            }
        } catch {
            /// Never throw from crash handler
        }
    }

}
