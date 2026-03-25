using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using Newtonsoft.Json;

namespace VoidNet;


public static class Json {

    public static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings {
        TypeNameHandling = TypeNameHandling.Auto,
        ReferenceLoopHandling = ReferenceLoopHandling.Ignore,
    };
    public static readonly JsonSerializerSettings JsonSettingsPretty = new JsonSerializerSettings {
        TypeNameHandling = TypeNameHandling.Auto,
        ReferenceLoopHandling = ReferenceLoopHandling.Ignore,
        Formatting = Formatting.Indented,
    };



    public static T ToObjLeight<T> (byte[] payload) {
        try {
            var options = new JsonSerializerOptions {
                IncludeFields = true
            };
            return System.Text.Json.JsonSerializer.Deserialize<T>(payload, options);
        } catch (Exception ex) {
            Console.WriteLine($"[JSON] Error in: {payload.ToPayloadString()}:\n");
            CrashHandlers.WriteLog(ex, "JSON");
            return default;
        }
    }

    public static T ToObj<T> (this byte[] payload) {
        try {
            using var ms = new MemoryStream(payload);
            using var sr = new StreamReader(ms);
            using var reader = new JsonTextReader(sr);
            T obj = Newtonsoft.Json.JsonSerializer.Create(JsonSettings).Deserialize<T>(reader);
            return obj;
        } catch (Exception ex) {
            Console.WriteLine($"[JSON] Error in: {payload.ToPayloadString()}:\n");
            CrashHandlers.WriteLog(ex, "JSON");
            return default;
        }
    }
    /*public static T ToObj<T> (byte[] data) {
        using var ms = new MemoryStream(data);
        using var reader = new JsonTextReader(new StreamReader(ms, Encoding.UTF8, false, 1024, true));
        return JsonSerializer.Create().Deserialize<T>(reader);
    }*/

    public static T ToObj<T> (this string json) {
        try {
            return JsonConvert.DeserializeObject<T>(json, JsonSettings);
        } catch (Exception ex) {
            Console.WriteLine($"[JSON] Error in: {json}:\n");
            CrashHandlers.WriteLog(ex, "JSON");
            return default;
        }
    }

    public static string ToJson (object obj, bool pretty = false) {
        try {
            return JsonConvert.SerializeObject(obj, pretty ? JsonSettingsPretty : JsonSettings);
        } catch (Exception ex) {
            Console.WriteLine($"[JSON] Error in: {obj}:\n");
            CrashHandlers.WriteLog(ex, "JSON");
            return default;
        }
    }

}
