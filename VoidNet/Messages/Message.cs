using System;
using System.Collections.Generic;
using System.Text;
using System.Net;
using System.Net.Sockets;

namespace VoidNet;


internal struct Message {
    internal static byte header;
    internal static byte[] body;
}
