using System;
using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json;

namespace VoidNet;


internal static class Json {



    internal static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings {
        TypeNameHandling = TypeNameHandling.Auto,
        ReferenceLoopHandling = ReferenceLoopHandling.Ignore,
    };
    internal static readonly JsonSerializerSettings JsonSettingsPretty = new JsonSerializerSettings {
        TypeNameHandling = TypeNameHandling.Auto,
        ReferenceLoopHandling = ReferenceLoopHandling.Ignore,
        Formatting = Formatting.Indented,
    };



    internal static Packet_Chat_Server Get_Message_ChatServer (string json) {
        return JsonConvert.DeserializeObject<Packet_Chat_Server>(json, JsonSettings);
    }
    internal static ClientInfo Get_ClientInfo (string json) {
        return JsonConvert.DeserializeObject<ClientInfo>(json, JsonSettings);
    }

    internal static T ToObj<T> (string json) where T : new() {
        try {
            return JsonConvert.DeserializeObject<T>(json, JsonSettings);
        } catch (Exception) {
            Console.WriteLine($"JSON ERROR ON: {json}:\n");
            return new T();
        }
    }
    internal static T ToObj<T> (byte[] payload) where T : new() {
        return ToObj<T>(payload.ToPayloadString());
    }

    internal static string ToJson (object obj, bool pretty = false) {
        return JsonConvert.SerializeObject(obj, pretty ? JsonSettingsPretty : JsonSettings);
    }

}
