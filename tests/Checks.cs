using System;
using System.IO;
using System.Linq;
using System.ComponentModel;

internal static class Checks
{
    static int passed;
    static void Assert(bool result, string name)
    {
        if (!result) throw new Exception(name);
        Console.WriteLine("PASS " + name);
        passed++;
    }
    static void Reject(bool status, byte[] reply, string name)
    {
        try { Protocol.Parse(status,reply); }
        catch (InvalidDataException) { Assert(true,name); return; }
        throw new Exception(name);
    }
    static int Main()
    {
        Assert(BitConverter.ToString(Protocol.Request(false)) == "10-91-00-01-00-00-00-00","firmware request");
        Assert(BitConverter.ToString(Protocol.Request(true)) == "01-91-00-05-00-00-00-00","status request");
        var fw = new byte[] {16,1,0,1,0,248,0,0,2,3,4,2,0,0,0,0};
        Assert(Protocol.Parse(false,fw).Contains("2.3.4"),"firmware reply");
        Reject(false,fw.Take(10).ToArray(),"short firmware");
        fw[11] = 0;
        Reject(false,fw,"other controller type");
        var status = new byte[] {1,1,0,5,0,248,0,0,0};
        Assert(Protocol.Parse(true,status).Contains("tag_detection=unknown"),"opaque status does not establish tag presence");
        Reject(true,status.Take(8).ToArray(),"missing status body");
        status[5] = 0;
        Reject(true,status,"wrong acknowledgement");
        status[2] = 1;
        Reject(true,status,"wrong transport");
        Assert(Protocol.UserPages(4,126) && Protocol.UserPages(129,1),"complete user range");
        Assert(!Protocol.UserPages(3,2) && !Protocol.UserPages(129,2) &&
            !Protocol.UserPages(4,int.MaxValue) && !Protocol.UserPages(4,0),"protected range or overflow");
        for (int page=130; page<=134; page++) Assert(!Protocol.UserPages(page,1),"excluded page " + page);
        byte[] advert = {1,0,3,0x7e,5,0x69,0x20};
        Assert(Ble.Pro2(0x0553,advert),"Pro 2 advertisement");
        Assert(!Ble.Pro2(0x0553,new byte[6]) && !Ble.Pro2(0,advert),"truncated or foreign advertisement");
        advert[5] = 0x66;
        Assert(!Ble.Pro2(0x0553,advert),"other Switch 2 controller");
        var tagStatus = new byte[69];
        Assert(!Discovery.HasTag(tagStatus),"idle discovery status");
        tagStatus[8] = 9;
        tagStatus[16] = 7;
        Assert(Discovery.HasTag(tagStatus),"seven-byte UID discovery status");
        tagStatus[16] = 4;
        try { Discovery.HasTag(tagStatus); throw new Exception("Bad UID length accepted"); }
        catch (InvalidDataException) { Assert(true,"malformed UID length"); }
        var commands = new System.Collections.Generic.List<byte>();
        try
        {
            Discovery.Run(delegate(byte[] cmd) {
                commands.Add(cmd[3]);
                if (cmd[3] == 5) throw new IOException("Synthetic disconnect");
                return new byte[] {1,1,0,cmd[3],0,248,0,0};
            });
            throw new Exception("Failed poll accepted");
        }
        catch (IOException) { Assert(commands.SequenceEqual(new byte[] {4,3,5,4}),"stop attempted after failed poll"); }
        var keys = new byte[160];
        keys[16] = keys[96] = 1;
        Assert(Files.Keys(keys) && !Files.Keys(new byte[159]),"key records and length");
        keys[111]=17;
        Assert(!Files.Keys(keys),"invalid second record");
        var image = new byte[540];
        image[0]=4; image[3]=140;
        Assert(Files.Image(image) && !Files.Image(new byte[520]),"full dump layout");
        image[8]=1;
        Assert(!Files.Image(image),"corrupt UID check byte");
        foreach (int code in new int[] {121,1167})
        {
            var calls = 0;
            try { Program.Query(delegate(byte[] request) { calls++; throw new Win32Exception(code); }, true); }
            catch (Win32Exception e)
            {
                Assert(calls == 1 && Program.UsbError(e.NativeErrorCode) ==
                    (code == 121 ? "timeout" : "device_disconnected"),"transport failure " + code);
                continue;
            }
            throw new Exception("Transport error swallowed");
        }
        Console.WriteLine(passed + " checks passed");
        return 0;
    }
}
