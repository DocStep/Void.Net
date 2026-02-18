using System;
using System.Collections.Generic;
using System.Text;

namespace VoidNet;

internal class Message {
    public override string ToString () {
        return Json.Packet_Json(this);
    }
}
