using System;
using System.Collections.Generic;
using System.Text;
using System.Net.Sockets;

namespace VoidNet;


internal class Room : Jsonable {
    [Newtonsoft.Json.JsonConstructor]
    protected Room (Guid chatGuid) { this.chatGuid = chatGuid; }
    internal Room () {
        chatGuid = NetConfig.guid;
    }


    public Guid chatGuid;

    public List<Guid> MemberGuids = new List<Guid>();

    public List<Packet_Message_Server> Messages = new List<Packet_Message_Server>();


}
