namespace VoidNet;


//[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
[Newtonsoft.Json.JsonObject(ItemTypeNameHandling = Newtonsoft.Json.TypeNameHandling.None)]
public class Packet_ServerMessage_Runtime : Chat_Message {
    [Newtonsoft.Json.JsonConstructor]
    public Packet_ServerMessage_Runtime () { }
    public Packet_ServerMessage_Runtime (string message, Guid chatGuid) {
        guid = NetConfig.guid;
        this.chatGuid = chatGuid;
        this.message = message;
        timestamp = NetConfig.currectTimeLong;
    }

    public string message;
    public override string Message => message;
    public override string SourceName => Server.NetServer.Name;
    public override string SourceNameFormated => NetConfig.NameFormatSystem(SourceName);

}
