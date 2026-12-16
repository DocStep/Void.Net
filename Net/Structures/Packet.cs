namespace VoidNet;


public static class Packet {

    /// byte Sizes
    public const int ID_Size = 1;
    public const int Length_Size = 4;
    public const int Header_Size = ID_Size + Length_Size;


    /// [ID] [Length]-[Payload]
    public static byte[] Build (PacketTypes type, byte[] payload) {
        byte[] packet = new byte[Header_Size + payload.Length];
        packet[0] = (byte)type;

        /// Always write Little Endian explicitly
        byte[] length = BitConverter.GetBytes(payload.Length);
        if (!BitConverter.IsLittleEndian) Array.Reverse(length);

        Array.Copy(length, 0, packet, ID_Size, Length_Size);
        Array.Copy(payload, 0, packet, Header_Size, payload.Length);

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
    public unsafe static Task<byte[]> BuildFile (PacketTypes type, byte[] payloadMeta, byte[] payloadFile) {
        return Task.FromResult(Build(type, BuildFilePayload(payloadMeta, payloadFile)));
    }

    /// <summary> [[Length]-[Meta] [Length]-[Payload]] (without the outer packet header) </summary>
    public unsafe static byte[] BuildFilePayload (byte[] payloadMeta, byte[] payloadFile) {
        int payloadSize = Packet.Length_Size + payloadMeta.Length + Packet.Length_Size + payloadFile.Length;
        byte[] payload = new byte[payloadSize];

        fixed (byte* pPayload = payload)
        fixed (byte* pMeta = payloadMeta)
        fixed (byte* pFile = payloadFile) {
            byte* ptr = pPayload;

            WriteInt(ptr, payloadMeta.Length);
            ptr += Packet.Length_Size;

            Buffer.MemoryCopy(pMeta, ptr, payloadMeta.Length, payloadMeta.Length);
            ptr += payloadMeta.Length;

            WriteInt(ptr, payloadFile.Length);
            ptr += Packet.Length_Size;

            Buffer.MemoryCopy(pFile, ptr, payloadFile.Length, payloadFile.Length);
        }

        return payload;
    }
    static unsafe void WriteInt (byte* ptr, int value) {
        if (BitConverter.IsLittleEndian) {
            ptr[0] = (byte)value;
            ptr[1] = (byte)(value >> 8);
            ptr[2] = (byte)(value >> 16);
            ptr[3] = (byte)(value >> 24);
        } else {
            ptr[0] = (byte)(value >> 24);
            ptr[1] = (byte)(value >> 16);
            ptr[2] = (byte)(value >> 8);
            ptr[3] = (byte)value;
        }
    }


    public static void ParseFilePayload (byte[] payload, out byte[] payloadMeta, out byte[] payloadFile) {
        if (!TryParseFilePayload(payload, out payloadMeta, out payloadFile))
            throw new InvalidDataException($"Invalid file payload {payload?.Length ?? 0}");
    }

    public static bool TryParseFilePayload (byte[] payload, out byte[] payloadMeta, out byte[] payloadFile) {
        payloadMeta = null;
        payloadFile = null;
        if (payload is null || payload.Length < Packet.Length_Size) return false;

        int offset = 0;

        /// read meta length
        int metaLength = ReadInt(payload, ref offset);

        /// bounds check (important)
        if (metaLength < 0 || payload.Length < offset + metaLength) {
            Console.WriteLine($"metaL: {metaLength}, payloadL: {payload.Length}, offsetL: {offset}");
            return false;
        }

        payloadMeta = new byte[metaLength];
        payload.AsSpan(offset, metaLength).CopyTo(payloadMeta);
        offset += metaLength;

        /// read file length
        if (payload.Length < offset + Packet.Length_Size) return false;
        int fileLength = ReadInt(payload, ref offset);

        if (fileLength < 0 || payload.Length < offset + fileLength) {
            Console.WriteLine($"metaL: {metaLength}, fileL: {fileLength}, totalL: {payload.Length}");
            return false;
        }

        payloadFile = new byte[fileLength];
        payload.AsSpan(offset, fileLength).CopyTo(payloadFile);
        return true;
    }
    static int ReadInt (byte[] buffer, ref int offset) {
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
