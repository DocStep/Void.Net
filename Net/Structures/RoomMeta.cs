using System;
using System.Collections.Generic;
using System.Text;

namespace VoidNet;


internal class RoomMeta : Jsonable {
    [Newtonsoft.Json.JsonConstructor]
    internal RoomMeta (Guid guid) { }

    public Guid chatGuid;
    public List<Guid> MemberGuids = new List<Guid>();

}
