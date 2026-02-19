using System;
using System.Collections.Generic;
using System.Text;

namespace VoidNet;

internal class Message {
    public virtual string ToJson () {
        return Json.Packet_Json(this);
    }
}
