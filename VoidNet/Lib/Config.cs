using System.Net;
using System.Net.Sockets;
using System.Text;

namespace VoidNet;

internal static class Config {

    internal const string configFileFolder = @"/";
    internal const string configFileName = "config.cfg";

    internal static Dictionary<string, string> config;
    /// Permanent
    internal const string config_nameK = "name";
    internal static string config_nameV = string.Empty;
    internal const string config_passwordK = "password";
    internal static string config_passwordV = string.Empty;
    /// Temp
    internal static string config_newPasswordV = string.Empty;



    internal static bool isValidPassword (string input) {
        input = input.Trim();
        if (input.Length < 4) return false;

        return true;
    }


    internal static bool isValidIPv4 (string input) {
        if (!IPAddress.TryParse(input, out IPAddress address)) return false;
        return address.AddressFamily == AddressFamily.InterNetwork;
    }
    internal static bool isValidIPv6 (string input) {
        if (!IPAddress.TryParse(input, out IPAddress address)) return false;
        return address.AddressFamily == AddressFamily.InterNetworkV6;
    }



    internal static void Load () {
        string path = Path.Combine(Directory.GetCurrentDirectory(), configFileName);
        if (File.Exists(path)) {
            string[] lines = File.ReadAllLines(path);
            Dictionary<string, string> config = new Dictionary<string, string>();
            for (int i = 0; i < lines.Length; i++) {
                if (string.IsNullOrEmpty(lines[0])) continue;

                string[] parts = lines[i].Split(":");
                if (parts.Length < 2) {
                    Config.config = null;
                    return;
                }
                if (string.IsNullOrEmpty(parts[0])) continue;

                config.Add(parts[0], parts[1]);
            }
            Console.WriteLine($"Config loaded");
            Config.config = config;
            return;
        } else {
            Console.WriteLine($"No config");
        }
        Config.config = null;
    }
    internal static void Save () {
        Dictionary<string, string> config = new Dictionary<string, string>();

        config.Add(config_nameK, config_nameV);
        config.Add(config_passwordK, config_passwordV);

        string path = Path.Combine(Directory.GetCurrentDirectory(), configFileName);
        string configS = string.Empty;
        foreach (var itemKV in config) {
            configS += $"{itemKV.Key}:{itemKV.Value}\n";
        }
        File.WriteAllText(path, configS);
        Console.WriteLine("Config Saved");
    }


}