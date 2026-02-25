using System;
using System.Net.Sockets;

namespace VoidNet;


internal interface IPacketResolver {
    internal static IPacketResolver res;

    internal async Task Execute (TcpClient tcpClient, PacketTypes type, byte[] payload) { }
}
