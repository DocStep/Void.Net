using System.Net;
using System.Net.Sockets;
using System.Text;

namespace VoidNet;

internal static class Config {

    internal const string configFileFolder = @"/";
    internal const string configFileName = "config.cfg";

    internal const string config_name = "name";
    internal const string config_ip = "ip";



    internal static bool IsValidIPv4 (string input) {
        if (!IPAddress.TryParse(input, out IPAddress address)) return false;
        return address.AddressFamily == AddressFamily.InterNetwork;
    }
    internal static bool IsValidIPv6 (string input) {
        if (!IPAddress.TryParse(input, out IPAddress address)) return false;
        return address.AddressFamily == AddressFamily.InterNetworkV6;
    }



    internal static Dictionary<string, string> ConfigLoad () {
        string path = Path.Combine(Directory.GetCurrentDirectory(), Config.configFileName);
        if (File.Exists(path)) {
            string[] lines = File.ReadAllLines(path);
            Dictionary<string, string> config = new Dictionary<string, string>();
            for (int i = 0; i < lines.Length; i++) {
                if (string.IsNullOrEmpty(lines[0])) return null;

                string[] parts = lines[i].Split(":");
                if (parts.Length < 2) return null;
                if (string.IsNullOrEmpty(parts[0])) return null;
                if (string.IsNullOrEmpty(parts[1])) return null;

                config.Add(parts[0], parts[1]);
            }
            Console.WriteLine($"Config loaded");
            return config;
        } else {
            Console.WriteLine($"No config");
        }
        return null;
    }
    internal static void ConfigSave (NetClient client) {
        Dictionary<string, string> config = new Dictionary<string, string>();
        config.Add(Config.config_name, client.nickname);
        config.Add(Config.config_ip, client.ip);

        string path = Path.Combine(Directory.GetCurrentDirectory(), Config.configFileName);
        string configS = string.Empty;
        foreach (var itemKV in config) {
            configS += $"{itemKV.Key}:{itemKV.Value}\n";
        }
        File.WriteAllText(path, configS);
        client.Log($"Config Saved");
    }


}