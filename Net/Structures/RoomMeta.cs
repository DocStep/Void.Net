using System;
using System.Collections.Generic;
using System.Text;

namespace VoidNet;


internal class RoomMeta {
    [Newtonsoft.Json.JsonConstructor]
    protected RoomMeta () { }
    internal RoomMeta (Guid chatGuid, string name, List<Guid> MemberGuids) {
        this.roomGuid = chatGuid;
        this.name = name;
        this.MemberGuids = MemberGuids;
    }
    internal RoomMeta (Room room) {
        roomGuid = room.chatGuid;
        name = room.name;
        MemberGuids = room.MemberGuids;
    }

    public Guid roomGuid;
    public string name;

    public List<Guid> MemberGuids = new List<Guid>();

}
