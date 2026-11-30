using System;
using System.IO;
using System.Linq;
using System.Threading;

internal enum ReadMode { Amiibo, AmiiboHeader, Plain }

internal static class TagReader
{
    // Request the three page ranges 00-3B, 3C-77 and 78-86 with the read selector (zero UID).
    static readonly byte[] BeginRead = {
        1,0x91,0,6,0,19,0,0, 0xd0,7, 0,0,0,0,0,0,0, 1,3,0,0x3b,0x3c,0x77,0x78,0x86,0,0
    };
    static readonly byte[] HeaderRead = {
        1,0x91,0,6,0,19,0,0, 0xd0,7, 0,0,0,0,0,0,0, 1,1,0,3,0,0,0,0,0,0
    };
    const int PrefixSize = 60;
    const int ImageSize = 540;

    internal static byte[] Command(Func<byte[],byte[]> exchange, byte[] request)
    {
        byte[] reply = exchange(request);
        if (reply.Length < 8 || reply[0] != 1 || reply[3] != request[3] || reply[2] != 0)
            throw new InvalidDataException("Missing NFC read reply.");
        Program.Log("rx header=" + BitConverter.ToString(reply,0,8) + " bytes=" + reply.Length + " payload=redacted");
        if (reply[5] != 0xf8 || (reply[1] != 1 && !(request[3] == 6 && reply[1] == 4)))
            throw new InvalidDataException("Unexpected NFC read acknowledgement.");
        return reply;
    }

    internal static string Summary(byte[] buffer, byte[] detected, bool headerOnly = false)
    {
        if (buffer.Length != PrefixSize + (headerOnly ? 16 : ImageSize) || detected.Length != 69 ||
            !Discovery.HasTag(detected) || buffer[0] != 4 || buffer[7] != 7 ||
            !detected.Skip(17).Take(7).SequenceEqual(buffer.Skip(8).Take(7)) ||
            !(headerOnly ? HeaderRead : BeginRead).Skip(18).SequenceEqual(buffer.Skip(51).Take(9)))
            throw new InvalidDataException("Read metadata does not match detected tag or requested ranges.");
        var image = buffer.Skip(PrefixSize).ToArray();
        try
        {
            if (!Files.ValidUid(image) || !image.Take(3).Concat(image.Skip(4).Take(4)).SequenceEqual(buffer.Skip(8).Take(7)))
                throw new InvalidDataException("UID or check bytes disagree with the returned pages.");
            bool cc = image[12] == 0xe1 && image[13] == 0x10 && image[14] == 0x3e;
            if (headerOnly)
                return "read_bytes=16 pages=4 uid_match=yes cc_matches_215=" + cc +
                    " chip_model=unconfirmed write_eligibility=unknown";
            return string.Format("read_bytes=540 pages=135 uid_match=yes cc_matches_215={0} " +
                "chip_model=unconfirmed static_lock_field_nonzero={1} dynamic_lock_field_nonzero={2} " +
                "auth0={3:X2} write_eligibility=unknown", cc, (image[10] | image[11]) != 0,
                (image[520] | image[521] | image[522]) != 0, image[527]);
        }
        finally { Array.Clear(image,0,image.Length); }
    }

    internal static int ChunkLength(byte[] reply, int remaining, int offset)
    {
        if (reply.Length < 11) throw new InvalidDataException("Truncated chunk header at offset " + offset);
        int count = reply[9] | (reply[10] << 8);
        int last = reply[8];
        Program.Log(string.Format("chunk offset={0} declared={1} last={2} received={3}",offset,count,last,reply.Length));
        if (count == 0 || count > remaining || count > reply.Length - 11 ||
            last != (count == remaining ? 1 : 0))
            throw new InvalidDataException("Invalid chunk length or final flag at offset " + offset);
        return count;
    }
    internal static void WaitForRead(Func<byte[],byte[]> exchange)
    {
        for (int attempt = 0; ; attempt++)
        {
            var status = Program.Query(exchange,true);
            if (status.Length != 69) throw new InvalidDataException("Incomplete operation status.");
            Program.Log("read_state=" + status[8].ToString("X2") + " detail=" + status[9].ToString("X2"));
            if (status[8] == 4 && status[9] == 0) break;
            if (status[8] == 7) throw new IOException("Controller ended read with detail " + status[9].ToString("X2"));
            if (attempt >= 19) throw new IOException("Read did not reach completion state.");
            Thread.Sleep(100);
        }
    }
    internal static void Inspect(Func<byte[],byte[]> exchange, byte[] detected, ReadMode mode = ReadMode.Amiibo, Action<byte[]> observeImage = null, bool bindUid=false)
    {
        bool headerOnly = mode == ReadMode.AmiiboHeader;
        byte[] descriptor = (byte[])(headerOnly ? HeaderRead : BeginRead).Clone();
        if (bindUid) Array.Copy(detected,17,descriptor,10,7);
        descriptor[17] = (byte)(mode == ReadMode.Plain ? 0 : 1);
        Program.Log("command=nfc_read_pages mode=" + mode);
        Command(exchange, descriptor);
        WaitForRead(exchange);
        var buffer = new byte[PrefixSize + (headerOnly ? 16 : ImageSize)];
        try
        {
            for (int offset = 0; offset < buffer.Length;)
            {
                byte[] request = {1,0x91,0,0x15,0,2,0,0,(byte)offset,(byte)(offset >> 8)};
                Program.Log("command=nfc_read_buffer offset=" + offset);
                byte[] reply = Command(exchange, request);
                try
                {
                    int count = ChunkLength(reply,buffer.Length - offset,offset);
                    Array.Copy(reply,11,buffer,offset,count);
                    offset += count;
                }
                finally { Array.Clear(reply,0,reply.Length); }
            }
            Program.Log(Summary(buffer,detected,headerOnly));
            if (observeImage != null)
            {
                byte[] image = buffer.Skip(PrefixSize).ToArray();
                try { observeImage(image); }
                finally { Array.Clear(image,0,image.Length); }
            }
        }
        finally { Array.Clear(buffer,0,buffer.Length); }
    }
}
