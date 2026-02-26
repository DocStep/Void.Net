using System;
using System.Collections.Generic;
using System.Text;

namespace VoidNet;


internal class RoomMeta : Jsonable {
    [Newtonsoft.Json.JsonConstructor]
    internal RoomMeta (Guid guid) { }

    internal Guid chatGuid;
    internal List<Guid> MemberGuids = new List<Guid>();

}
