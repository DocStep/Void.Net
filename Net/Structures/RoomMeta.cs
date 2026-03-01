using System;
using System.Collections.Generic;
using System.Text;

namespace VoidNet;


internal class RoomMeta {
    [Newtonsoft.Json.JsonConstructor]
    protected RoomMeta () { }
    internal RoomMeta (Room room) {
        roomGuid = room.chatGuid;
        name = room.name;
        MemberGuids = room.MemberGuids;
    }

    public Guid roomGuid;
    public string name;

    public List<Guid> MemberGuids = new List<Guid>();

}
