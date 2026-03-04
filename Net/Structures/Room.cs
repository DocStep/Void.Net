using System;
using System.Collections.Generic;
using System.Text;
using System.Net.Sockets;

namespace VoidNet;

internal enum RoomType {
    DM,
    Room,
}


internal class Room {
    [Newtonsoft.Json.JsonConstructor]
    protected Room (Guid chatGuid) { this.chatGuid = chatGuid; }
    internal Room (string name) {
        chatGuid = NetConfig.guid;
        this.name = name;
    }
    internal Room (RoomMeta meta) {
        chatGuid = meta.roomGuid;
        name = meta.name;
        MemberGuids = meta.MemberGuids;
    }

    [Newtonsoft.Json.JsonIgnore] internal const string nameDefault = "General";

    public Guid chatGuid;
    //public RoomType type = RoomType.DM;
    public string name;

    public List<Guid> MemberGuids = new List<Guid>();

    public List<Packet_Message_Server> Messages = new List<Packet_Message_Server>();
    [Newtonsoft.Json.JsonIgnore]
    internal List<ChatMessage_Runtime> Messages_Runtime = new List<ChatMessage_Runtime>();

}
