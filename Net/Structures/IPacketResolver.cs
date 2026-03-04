namespace VoidNet;


internal interface IPacketResolver {
    internal static IPacketResolver res;

    internal async Task Execute (System.Net.Sockets.TcpClient tcpClient, PacketTypes type, byte[] payload) { }
}
