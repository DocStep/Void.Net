using System.Net;
using System.Net.Sockets;
using System.Text;

namespace VoidNet;


internal class Config {
    internal Config () {
        Settings.Add(config_nameK, config_nameV);
        Settings.Add(config_passwordK, config_passwordV);
    }
    internal const string configFileFolder = @"/";
    internal const string configFileName = "config.cfg";

    internal Dictionary<string, string> Settings = new Dictionary<string, string>();
    /// Permanent
    internal const string config_nameK = "name";
    internal string config_nameV = string.Empty;
    internal const string config_passwordK = "password";
    internal string config_passwordV = string.Empty;
    /// Temp
    internal string config_newPasswordV = string.Empty;

    internal void ChangePassword () {
        config_passwordV = config_newPasswordV;
        config_newPasswordV = string.Empty;
    }



    internal static Config Init () {
        Config config = Load();
        if (config == null) config = new Config();

        config.Settings.TryGetValue(config_nameK, out config.config_nameV);
        config.Settings.TryGetValue(config_passwordK, out config.config_passwordV);
        Console.WriteLine($"config.config_nameV {config.config_nameV}");

        return config;
    }
    internal static Config Load () {
        string path = Path.Combine(Directory.GetCurrentDirectory(), configFileName);
        if (File.Exists(path)) {
            Config config = new Config();
            string[] lines = File.ReadAllLines(path);
            //Dictionary<string, string> Settings = new Dictionary<string, string>();
            for (int i = 0; i < lines.Length; i++) {
                if (string.IsNullOrEmpty(lines[0])) continue;

                string[] parts = lines[i].Split(":");
                if (parts.Length < 2) {
                    config.Settings = null;
                    return null;
                }
                if (string.IsNullOrEmpty(parts[0])) continue;

                config.Settings[parts[0]] = parts[1];
            }
            Console.WriteLine($"Config loaded");
            return config;
        } else {
            Console.WriteLine($"No config");
        }
        return null;
    }
    internal static Config Save (Config config) {
        config.Settings[config_nameK] = config.config_nameV;
        config.Settings[config_passwordK] = config.config_passwordV;

        string path = Path.Combine(Directory.GetCurrentDirectory(), configFileName);
        string configS = string.Empty;
        foreach (var itemKV in config.Settings) {
            configS += $"{itemKV.Key}:{itemKV.Value}\n";
        }
        File.WriteAllText(path, configS);
        Console.WriteLine("Config saved");
        return config;
    }


}