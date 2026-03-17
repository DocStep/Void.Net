namespace VoidNet;


public interface IPacketResolver {
    public static IPacketResolver res;

    public async Task Execute (System.Net.Sockets.TcpClient tcpClient, PacketTypes type, byte[] payload) { }
}
