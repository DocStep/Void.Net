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



    internal static Message_ChatServer GetPacket (string json) {
        return JsonConvert.DeserializeObject<Message_ChatServer>(json, JsonSettings);
    }

    internal static T Json_Packet<T> (string json) {
        return JsonConvert.DeserializeObject<T>(json, JsonSettings);
    }
    internal static string Packet_Json (object obj) {
        return JsonConvert.SerializeObject(obj, JsonSettings);
    }

}
