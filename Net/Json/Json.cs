using System;
using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json;

namespace VoidNet;


internal static class Json {



    public static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings {
        TypeNameHandling = TypeNameHandling.Auto,
        ReferenceLoopHandling = ReferenceLoopHandling.Ignore,
    };
    public static readonly JsonSerializerSettings JsonSettingsPretty = new JsonSerializerSettings {
        TypeNameHandling = TypeNameHandling.Auto,
        ReferenceLoopHandling = ReferenceLoopHandling.Ignore,
        Formatting = Formatting.Indented,
    };



    internal static Packet_Message_Server Get_Message_ChatServer (string json) {
        return JsonConvert.DeserializeObject<Packet_Message_Server>(json, JsonSettings);
    }
    internal static ClientInfo Get_ClientInfo (string json) {
        return JsonConvert.DeserializeObject<ClientInfo>(json, JsonSettings);
    }

    internal static T ToObj<T> (string json) {
        try {
            return JsonConvert.DeserializeObject<T>(json, JsonSettings);
        } catch (Exception) {
            Console.WriteLine($"JSON ERROR ON: {json}:\n");
            return JsonConvert.DeserializeObject<T>(json, JsonSettings);
        }
    }
    internal static T ToObj<T> (byte[] payload) {
        return ToObj<T>(payload.ToPayloadString());
    }

    internal static string ToJson (object obj, bool pretty = false) {
        return JsonConvert.SerializeObject(obj, pretty ? JsonSettingsPretty : JsonSettings);
    }

}
