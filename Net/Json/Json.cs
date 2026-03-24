using System;
using System.Collections.Generic;
using System.Text;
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



    /*public static Packet_Chat_Server Get_Message_ChatServer (string json) {
        return JsonConvert.DeserializeObject<Packet_Chat_Server>(json, JsonSettings);
    }*/
    /*public static ClientInfo Get_ClientInfo (string json) {
        return JsonConvert.DeserializeObject<ClientInfo>(json, JsonSettings);
    }*/

    public static T ToObj<T> (this string json) where T : new() {
        try {
            return JsonConvert.DeserializeObject<T>(json, JsonSettings);
        } catch (Exception) {
            Console.WriteLine($"[JSON] Error in: {json}:\n");
            return new T();
        }
    }
    public static T ToObj<T> (byte[] payload) where T : new() {
        string json = payload.ToPayloadString();
        return json.ToObj<T>();
    }

    public static string ToJson (object obj, bool pretty = false) {
        return JsonConvert.SerializeObject(obj, pretty ? JsonSettingsPretty : JsonSettings);
    }

}
