using System;
using System.IO;

internal static class Protocol
{
    public static byte[] Request(bool status)
    {
        return new byte[] { (byte)(status ? 1 : 16), 0x91, 0, (byte)(status ? 5 : 1), 0, 0, 0, 0 };
    }
    public static string Parse(bool status, byte[] reply)
    {
        var request = Request(status);
        if (reply.Length < 8 || reply[0] != request[0] || reply[1] != 1 ||
            reply[2] != 0 || reply[3] != request[3])
            throw new InvalidDataException("Incomplete or unrelated USB reply.");
        if (reply[5] != 0xf8) throw new InvalidDataException("Unrecognized USB acknowledgement.");
        if (status)
        {
            if (reply.Length == 8) throw new InvalidDataException("Missing NFC status payload.");
            return "nfc_status_reply tag_detection=unknown";
        }
        if (reply.Length < 16 || reply[11] != 2) throw new InvalidDataException("Unexpected firmware record or controller type.");
        return string.Format("firmware={0}.{1}.{2} controller_type=Pro2", reply[8], reply[9], reply[10]);
    }
    public static bool UserPages(int start, int count)
    {
        return start >= 4 && start <= 129 && count > 0 && count <= 130 - start;
    }
}
