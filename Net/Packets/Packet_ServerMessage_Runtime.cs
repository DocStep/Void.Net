using Newtonsoft.Json;

namespace VoidNet;


//[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
[JsonObject(ItemTypeNameHandling = TypeNameHandling.None)]
public class Packet_ServerMessage_Runtime : Chat_Message {
    [JsonConstructor]
    public Packet_ServerMessage_Runtime () { }
    public Packet_ServerMessage_Runtime (string message, Guid chatGuid) {
        guid = NetConfig.guid;
        this.chatGuid = chatGuid;
        this.message = message;
        timestamp = NetConfig.currectTimeLong;
    }

    public string message;
    [JsonIgnore] public override string Message => message;
    [JsonIgnore] public override string SourceName => Server.NetServer.Name;
    [JsonIgnore] public override string SourceNameFormated => NetConfig.NameFormatSystem(SourceName);

}
