using Newtonsoft.Json;

namespace VoidNet;


[JsonObject(MemberSerialization.Fields)]
public class Config {
    [JsonConstructor]
    public Config () { }

    [JsonIgnore] public const bool doReshost = true;

    /// Permanent
    [JsonProperty("login")] public string login = string.Empty;
    [JsonIgnore] public string name = string.Empty;
    [JsonIgnore] public Guid guid = default;
    [JsonProperty("password")] public string password = string.Empty;
    [JsonProperty("autoLogin")] public bool autoLogin = false;
    [JsonProperty("host")] public bool host = true;
    [JsonProperty("width")] public int width = 900;
    [JsonProperty("height")] public int height = 600;

    /// Temp
    [JsonIgnore] public string newPassword = string.Empty;
    public void ChangePassword () {
        password = newPassword;
        newPassword = string.Empty;
        Save();
    }

    [JsonIgnore] public const string configFileFolder = @"/";
    [JsonIgnore] public const string configFileName = "config.json";



    public static Config Init () {
        Config config = Load();
        if (config is null) config = Create();
        config.name = config.login;
        return config;
    }
    public static Config Create () {
        Config config = new Config();
        config.Save();
        return config;
    }
    public static Config Load () {
        string path = Path.Combine(Dirs.workingFolderPath, configFileName);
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
    public void Save () {
        string path = Path.Combine(Dirs.workingFolderPath, configFileName);
        File.WriteAllText(path, this.ToJson(pretty: true));
        Console.WriteLine("Config saved");
    }

}
