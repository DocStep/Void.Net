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



    internal static Message_ChatServer Get_Message_ChatServer (string json) {
        return JsonConvert.DeserializeObject<Message_ChatServer>(json, JsonSettings);
    }
    internal static ClientInfo Get_ClientInfo (string json) {
        return JsonConvert.DeserializeObject<ClientInfo>(json, JsonSettings);
    }

    internal static T Json_Obj<T> (string json) {
        return JsonConvert.DeserializeObject<T>(json, JsonSettings);
    }
    internal static string ToJson (object obj) {
        return JsonConvert.SerializeObject(obj, JsonSettings);
    }

}
