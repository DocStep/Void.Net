using System;

namespace VoidNet;


internal static class PacketBuilder {
    internal const int HeaderSize = 5; /// 1 byte type + 4 bytes length

    internal static byte[] Build (MessageTypes type, byte[] payload) {
        byte[] packet = new byte[HeaderSize + payload.Length];

        packet[0] = (byte)type;

        /// Always write Little Endian explicitly
        byte[] length = BitConverter.GetBytes(payload.Length);
        if (!BitConverter.IsLittleEndian)
            Array.Reverse(length);

        Array.Copy(length, 0, packet, 1, 4);
        Array.Copy(payload, 0, packet, HeaderSize, payload.Length);

        return packet;
    }
}
