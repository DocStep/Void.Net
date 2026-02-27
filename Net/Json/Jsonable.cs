using System;
using System.Collections.Generic;
using System.Text;

namespace VoidNet;


internal class Jsonable {
    internal virtual string ToJson (bool pretty = false) {
        return Json.ToJson(this, pretty);
    }

}
