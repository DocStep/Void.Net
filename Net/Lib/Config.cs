using Newtonsoft.Json;

namespace VoidNet;


[JsonObject(MemberSerialization.Fields)]
internal class Config {
    [JsonConstructor]
    internal Config () { }

    [JsonIgnore] internal const bool doReshost = true;

    /// Permanent
    [JsonProperty("login")] internal string login = string.Empty;
    [JsonProperty("password")] internal string password = string.Empty;
    [JsonProperty("host")] internal bool host = true;
    [JsonProperty("autoLogin")] internal bool autoLogin = false;
    [JsonProperty("width")] internal int width = 900;
    [JsonProperty("height")] internal int height = 600;

    /// Temp
    [JsonIgnore] internal string newPassword = string.Empty;
    internal void ChangePassword () {
        password = newPassword;
        newPassword = string.Empty;
        Save();
    }

    [JsonIgnore] internal const string configFileFolder = @"/";
    [JsonIgnore] internal const string configFileName = "config.json";



    internal static Config Init () {
        Config config = Load();
        if (config is null) config = Create();
        return config;
    }
    internal static Config Create () {
        Config config = new Config();
        config.Save();
        return config;
    }
    internal static Config Load () {
        string path = Path.Combine(Directory.GetCurrentDirectory(), configFileName);
        if (File.Exists(path)) {
            string json = File.ReadAllText(path);
            Config config = Json.ToObj<Config>(json);
            Console.WriteLine($"Config loaded");
            return config;
        } else {
            Console.WriteLine($"No config");
        }
        return null;
    }
    internal void Save () {
        string path = Path.Combine(Directory.GetCurrentDirectory(), configFileName);
        File.WriteAllText(path, this.ToJson(pretty: true));
        Console.WriteLine("Config saved");
    }

}
