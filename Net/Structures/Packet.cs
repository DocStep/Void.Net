namespace VoidNet;


public static class Packet {

    /// byte Sizes
    public const int ID_Size = 1;
    public const int Length_Size = 4;
    public const int Header_Size = ID_Size + Length_Size;


    /// [ID] [Length]-[Payload]
    public static byte[] Build (PacketTypes type, byte[] payload) =>
        Build(type, payload, 0, payload?.Length ?? 0);

    /// [ID] [Length]-[Payload slice] — avoids copying a chunk into a right-sized buffer first.
    public static byte[] Build (PacketTypes type, byte[] payload, int offset, int count) {
        if (payload is null || offset < 0 || count < 0 || payload.Length - offset < count)
            throw new ArgumentException("Invalid payload slice");
        byte[] packet = new byte[Header_Size + count];
        packet[0] = (byte)type;

        /// Always write Little Endian explicitly
        byte[] length = BitConverter.GetBytes(count);
        if (!BitConverter.IsLittleEndian) Array.Reverse(length);

        Array.Copy(length, 0, packet, ID_Size, Length_Size);
        Array.Copy(payload, offset, packet, Header_Size, count);

        return packet;
    }

    /// [Length]-[Payload]
    public static byte[] BuildRaw (byte[] payload) {
        byte[] packet = new byte[Length_Size + payload.Length];

        /// Always write Little Endian explicitly
        byte[] length = BitConverter.GetBytes(payload.Length);
        if (!BitConverter.IsLittleEndian) Array.Reverse(length);

        Array.Copy(length, 0, packet, 0, Length_Size);
        Array.Copy(payload, 0, packet, Length_Size, payload.Length);

        return packet;
    }

    /// [ID] [Length]-[[Length]-[Meta] [Length]-[Payload]]
    public static async Task<byte[]> BuildFile (PacketTypes type, byte[] payloadMeta, byte[] payloadFile) {
        return Build(type, BuildFilePayload(payloadMeta, payloadFile));
    }

    /// [Length]-[Meta] [Length]-[Payload]
    public static byte[] BuildFilePayload (byte[] payloadMeta, byte[] payloadFile) {
        byte[] payload = new byte[Packet.Length_Size + payloadMeta.Length + Packet.Length_Size + payloadFile.Length];
        int offset = 0;

        WriteInt(payload, offset, payloadMeta.Length);
        offset += Packet.Length_Size;

        Buffer.BlockCopy(payloadMeta, 0, payload, offset, payloadMeta.Length);
        offset += payloadMeta.Length;

        WriteInt(payload, offset, payloadFile.Length);
        offset += Packet.Length_Size;

        Buffer.BlockCopy(payloadFile, 0, payload, offset, payloadFile.Length);
        return payload;
    }
    static void WriteInt (byte[] buffer, int offset, int value) {
        if (BitConverter.IsLittleEndian) {
            buffer[offset] = (byte)value;
            buffer[offset + 1] = (byte)(value >> 8);
            buffer[offset + 2] = (byte)(value >> 16);
            buffer[offset + 3] = (byte)(value >> 24);
        } else {
            buffer[offset] = (byte)(value >> 24);
            buffer[offset + 1] = (byte)(value >> 16);
            buffer[offset + 2] = (byte)(value >> 8);
            buffer[offset + 3] = (byte)value;
        }
    }


    public static void ParseFilePayload (byte[] payload, out byte[] payloadMeta, out byte[] payloadFile) {
        payloadMeta = Array.Empty<byte>();
        payloadFile = Array.Empty<byte>();
        if (payload is null || payload.Length < Length_Size * 2)
            throw new InvalidDataException("Invalid file payload");

        int offset = 0;

        /// read meta length
        int metaLength = ReadInt(payload, ref offset);

        /// bounds check (important)
        if (metaLength < 0 || payload.Length - offset < metaLength + Length_Size)
            throw new InvalidDataException($"Invalid meta length {metaLength}");

        payloadMeta = new byte[metaLength];
        payload.AsSpan(offset, metaLength).CopyTo(payloadMeta);
        offset += metaLength;

        /// read file length
        int fileLength = ReadInt(payload, ref offset);

        if (fileLength < 0 || payload.Length - offset != fileLength)
            throw new InvalidDataException($"Invalid file length {fileLength}");

        payloadFile = new byte[fileLength];
        payload.AsSpan(offset, fileLength).CopyTo(payloadFile);
    }
    static int ReadInt (byte[] buffer, ref int offset) {
        if (offset < 0 || buffer.Length - offset < Length_Size)
            throw new InvalidDataException("Truncated integer");

        int value;

        if (BitConverter.IsLittleEndian) {
            value = buffer[offset]
                  | (buffer[offset + 1] << 8)
                  | (buffer[offset + 2] << 16)
                  | (buffer[offset + 3] << 24);
        } else {
            value = (buffer[offset] << 24)
                  | (buffer[offset + 1] << 16)
                  | (buffer[offset + 2] << 8)
                  | buffer[offset + 3];
        }

        offset += Packet.Length_Size;
        return value;
    }


}
