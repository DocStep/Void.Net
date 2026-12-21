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
    [JsonIgnore] public string password = string.Empty;
    /// Serialized under the old "password" key; protected via SecretProtector.
    [JsonProperty("password")] private string passwordStored = string.Empty;
    [JsonProperty("autoLogin")] public bool autoLogin = false;
    [JsonProperty("host")] public bool host = true;
    [JsonProperty("width")] public int width = 900;
    [JsonProperty("height")] public int height = 600;
    [JsonProperty("showImagesOriginalSize")] public bool showImagesOriginalSize = true;
    /// Files up to this size are downloaded automatically when a file message arrives.
    /// Larger files wait for the user to click download.
    [JsonProperty("autoDownloadMaxFileSizeLimit")] public long autoDownloadMaxFileSizeLimit = 64L * 1024 * 1024;
    /// Shared media (images, videos and audio files) are downloaded automatically when a
    /// file message arrives, regardless of the size limit above. Other files still follow
    /// the limit. When false, media follow the limit as well.
    [JsonProperty("autoDownloadShareMedia")] public bool autoDownloadShareMedia = true;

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
            if (config is not null) {
                config.password = SecretProtector.Unprotect(config.passwordStored);
                config.passwordStored = string.Empty;
            }
            Console.WriteLine($"Config loaded");
            return config;
        } else {
            Console.WriteLine($"No config");
        }
        return null;
    }
    public void Save () {
        string path = Path.Combine(Dirs.workingFolderPath, configFileName);
        passwordStored = SecretProtector.Protect(password);
        File.WriteAllText(path, this.ToJson(pretty: true));
        Console.WriteLine("Config saved");
    }

}
