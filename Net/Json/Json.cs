using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace VoidNet;


public static class Json {

    /// <summary>
    /// Only plain data types from the Net assembly may be materialized from
    /// wire/disk JSON. TypeNameHandling.Auto is still used so polymorphic
    /// Chat_Message entries keep working, but "$type" cannot name arbitrary
    /// types from loaded assemblies anymore.
    /// </summary>
    private static readonly HashSet<Type> AllowedTypes = new HashSet<Type> {
        typeof(Config),
        typeof(ClientInfo),
        typeof(ClientInfo_Client),
        typeof(Room),
        typeof(RoomMeta),
        typeof(Chat_Message_TimeStamp),
        typeof(Packet_Chat_Client),
        typeof(Packet_Chat_Delete),
        typeof(Packet_Chat_Edit),
        typeof(Packet_Chat_Server),
        typeof(Packet_File),
        typeof(Packet_File_Request),
        typeof(Packet_File_Server),
        typeof(Packet_Login_Refuse),
        typeof(Packet_Login_Request),
        typeof(Packet_PasswordChange_Request),
        typeof(Packet_Room_Messages),
        typeof(Packet_Room_Update),
        typeof(Packet_ServerMessage_Runtime),
        typeof(Packet_ServerMessage_Status),
        typeof(Packet_Sync_Data_Client),
        typeof(Packet_Sync_Finished),
    };

    private sealed class SafeSerializationBinder : ISerializationBinder {
        private static readonly Assembly netAssembly = typeof(Json).Assembly;

        public Type BindToType (string assemblyName, string typeName) {
            if (string.IsNullOrEmpty(typeName) || !typeName.StartsWith("VoidNet.", StringComparison.Ordinal))
                throw new JsonSerializationException("Type is not allowed");

            /// Resolve against the local Net assembly, ignoring the embedded
            /// assembly name, so renaming/versioning the assembly is harmless.
            Type type = netAssembly.GetType(typeName, throwOnError: false);
            if (type is null || !AllowedTypes.Contains(type))
                throw new JsonSerializationException("Type is not allowed");

            return type;
        }

        public void BindToName (Type serializedType, out string assemblyName, out string typeName) {
            assemblyName = netAssembly.GetName().Name;
            typeName = serializedType.FullName;
        }
    }

    public static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings {
        TypeNameHandling = TypeNameHandling.Auto,
        ReferenceLoopHandling = ReferenceLoopHandling.Ignore,
        SerializationBinder = new SafeSerializationBinder(),
        MaxDepth = 32,
    };
    public static readonly JsonSerializerSettings JsonSettingsPretty = new JsonSerializerSettings {
        TypeNameHandling = TypeNameHandling.Auto,
        ReferenceLoopHandling = ReferenceLoopHandling.Ignore,
        SerializationBinder = new SafeSerializationBinder(),
        MaxDepth = 32,
        Formatting = Formatting.Indented,
    };

    /// <summary>Log that something failed without echoing payload contents.</summary>
    private static void LogError (Exception ex, string context) {
        Console.WriteLine($"[JSON] Error ({context}): {ex.GetType().Name}");
        CrashHandlers.WriteLog(new Exception($"JSON {context} failed ({ex.GetType().Name})"), "JSON");
    }


    public static T ToObjLeight<T> (byte[] payload) {
        try {
            var options = new JsonSerializerOptions {
                IncludeFields = true
            };
            return System.Text.Json.JsonSerializer.Deserialize<T>(payload, options);
        } catch (Exception ex) {
            LogError(ex, $"light deserialize [{payload?.Length ?? 0} bytes]");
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
            LogError(ex, $"deserialize [{payload?.Length ?? 0} bytes]");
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
            LogError(ex, $"deserialize [{json?.Length ?? 0} chars]");
            return default;
        }
    }

    public static string ToJson (object obj, bool pretty = false) {
        try {
            return JsonConvert.SerializeObject(obj, pretty ? JsonSettingsPretty : JsonSettings);
        } catch (Exception ex) {
            LogError(ex, $"serialize {obj?.GetType().Name ?? "null"}");
            return default;
        }
    }

    /// Serialize with an explicit declared type so TypeNameHandling.Auto
    /// writes "$type" for derived types (used for polymorphic Chat_Message lines).
    public static string ToJsonTyped<T> (T obj, bool pretty = false) {
        try {
            return JsonConvert.SerializeObject(obj, typeof(T), pretty ? JsonSettingsPretty : JsonSettings);
        } catch (Exception ex) {
            LogError(ex, $"serialize {typeof(T).Name}");
            return default;
        }
    }

    /// Parse a persisted chat message line; new lines carry "$type",
    /// old lines are plain Packet_Chat_Server objects.
    public static Chat_Message ToChatMessage (string json) {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try {
            if (json.Contains("$type"))
                return JsonConvert.DeserializeObject<Chat_Message>(json, JsonSettings);
            return json.ToObj<Packet_Chat_Server>();
        } catch (Exception ex) {
            LogError(ex, $"chat message [{json.Length} chars]");
            return null;
        }
    }

}
