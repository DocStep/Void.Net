using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace VoidNet;


internal static class Program {

    [STAThread]
    static void Main (string[] args) {
        CrashHandler.SetupCrashHandlers(true);

        try {
            NetConfig.Params(args);

            Client = new NetClient();

            ApplicationConfiguration.Initialize();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            Json.JsonSettings.Converters = new List<Newtonsoft.Json.JsonConverter>() { new ConverterColor() };
            Json.JsonSettingsPretty.Converters = new List<Newtonsoft.Json.JsonConverter>() { new ConverterColor() };

            Style = FormStyle.Init();

            FormLogin = new FormLogin();
            FormUsers = new FormUsers();
            FormChat = new FormChat();

            Application.Run(FormLogin);

        } catch (Exception ex) {
            string src = $"{nameof(Program)}.{nameof(Main)}";
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"Error: {src}");
            CrashHandlers.WriteCrashLog(ex, src);
            //Environment.FailFast("Error");
        } finally {
            /*if (Program.Client.tcpClient.Connected)
                Program.Client.tcpClient.Close();*/
        }
    }


    internal static NetClient Client;

    internal static FormStyle Style;

    internal static FormLogin FormLogin;
    internal static FormUsers FormUsers;
    internal static FormChat FormChat;

}