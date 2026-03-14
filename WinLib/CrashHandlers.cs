using System;
using System.Collections.Generic;
using System.Text;

namespace VoidNet;


public class CrashHandler {
    public static void SetupCrashHandlers (bool clean = true) {
        if (clean) 
            if (File.Exists(path)) File.Delete(path);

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


    private static readonly string path = Path.Combine(Directory.GetCurrentDirectory(), "_Data", "crash.log");

    private static readonly object _lock = new object();
    public static void WriteCrashLog (Exception ex, string source) {
        try {
            ConsoleColor tempColor = Console.ForegroundColor;
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"Error (Log): {source}");
            Console.ForegroundColor = tempColor;
            string log =
                "========== CRASH ==========\n" +
                $"Time: {DateTime.UtcNow:O}\n" +
                $"Source: {source}\n" +
                $"Message: {ex.Message}\n" +
                $"StackTrace:\n{ex.StackTrace}\n" +
                $"Inner:\n{ex.InnerException}\n\n";

            //string path = path;
            lock (_lock) {
                File.AppendAllText(path, log, Encoding.UTF8);
            }
        } catch {
            /// Don't throw
        }
        //Environment.FailFast("Error");
    }



}
