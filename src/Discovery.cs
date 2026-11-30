using System;
using System.IO;
using System.Threading;

internal static class Discovery
{
    static readonly byte[] Start = {1,0x91,0,3,0,5,0,0,0,0xe8,3,0x2c,1};
    static readonly byte[] Stop = {1,0x91,0,4,0,0,0,0};

    static void Control(Func<byte[],byte[]> exchange, byte[] command)
    {
        Program.Log(command[3] == 3 ? "command=nfc_scan_start" : "command=nfc_scan_stop");
        byte[] reply = exchange(command);
        if (reply.Length < 8 || reply[0] != 1 || reply[2] != 0 || reply[3] != command[3])
            throw new InvalidDataException("Missing scan control reply.");
        Program.Log("rx bytes=" + reply.Length + " header=" + BitConverter.ToString(reply,0,8));
        if ((reply[1] != 1 && reply[1] != 4) || reply[5] != 0xf8)
            throw new InvalidDataException("Unexpected scan control acknowledgement.");
    }

    internal static bool HasTag(byte[] reply)
    {
        if (reply.Length != 69) throw new InvalidDataException("Unexpected NFC status length.");
        if (reply[8] != 9) return false;
        if (reply[16] != 7) throw new InvalidDataException("Unexpected NFC UID length.");
        return true;
    }

    internal static int Run(Func<byte[],byte[]> exchange, ReadMode? mode = null, Action<byte[]> observeImage = null, Action<byte[]> onDetected = null)
    {
        Control(exchange,Stop);
        try
        {
            for (int cycle = 0; cycle < 4; cycle++)
            {
                if (cycle != 0) Control(exchange,Stop);
                Control(exchange,Start);
                for (int sample = 0; sample < 4; sample++)
                {
                    Thread.Sleep(200);
                    var reply = Program.Query(exchange,true);
                    if (HasTag(reply))
                    {
                        Program.Log("tag_detected uid_length=7 uid=redacted type=unknown");
                        if (onDetected != null) onDetected(reply);
                        if (mode.HasValue) TagReader.Inspect(exchange,reply,mode.Value,observeImage);
                        return 0;
                    }
                    Program.Log("reader_state=" + reply[8].ToString("X2"));
                }
            }
            Program.Log("tag_not_observed");
            return 3;
        }
        finally { Control(exchange,Stop); }
    }
}
