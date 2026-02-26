using System;
using System.Collections.Generic;
using System.Text;

namespace VoidNet;


internal class Jsonable {
    public virtual string ToJson () {
        return Json.ToJson(this);
    }

}
