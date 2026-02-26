using System;
using System.Collections.Generic;
using System.Text;
using System.Net.Sockets;

namespace VoidNet;


internal class Room : Jsonable {
    [Newtonsoft.Json.JsonConstructor]
    internal Room (Guid guid) { this.chatGuid = guid; }
    internal Room () {
        chatGuid = NetConfig.guid;
    }


    internal Guid chatGuid;

    internal List<Guid> MemberGuids = new List<Guid>();

    internal List<Packet_Message_Server> Messages = new List<Packet_Message_Server>();


}
