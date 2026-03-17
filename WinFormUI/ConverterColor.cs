using Newtonsoft.Json;

namespace VoidNet;


internal class ConverterColor : JsonConverter {

    public override bool CanConvert (Type objectType) {
        return objectType == typeof(Color);
    }

    public override void WriteJson (JsonWriter writer, object value, JsonSerializer serializer) {
        Color v = (Color)value;
        writer.WriteValue(v.ToHex());
    }

    public override object ReadJson (JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer) {
        string hex = (string)reader.Value;
        Color color = FormConfig.Hex_ColorRGBA(hex);
        return color;
    }


}
