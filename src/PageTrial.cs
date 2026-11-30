using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;

internal static class PageTrial
{
    internal static readonly byte[] Marker = {0x50,0x4d,0x30,0x36};
    const int PageOffset = 6 * 4;

    static byte[] Read(Func<byte[],byte[]> exchange)
    {
        byte[] snapshot = null;
        int result = Discovery.Run(exchange, ReadMode.Plain, data => snapshot = (byte[])data.Clone());
        if (result != 0 || snapshot == null) throw new IOException("Tag unavailable during verification.");
        return snapshot;
    }

    internal static void Verify(byte[] actual, byte[] baseline, bool marker)
    {
        if (actual.Length != 540 || baseline.Length != 540) throw new InvalidDataException("Incomplete snapshot.");
        for (int i = 0; i < actual.Length; i++)
        {
            byte expected = marker && i >= PageOffset && i < PageOffset+4 ? Marker[i-PageOffset] : baseline[i];
            if (actual[i] != expected) throw new InvalidDataException("Readback differs at page " + (i/4).ToString("X2"));
        }
    }

    static void Write(Func<byte[],byte[]> exchange, byte[] baseline, bool marker)
    {
        int result = Discovery.Run(exchange,onDetected: tag => {
            BlankTrial.ProbePreparation(exchange,tag,baseline);
            BlankTrial.StageBaseline(exchange,baseline,marker);
            Program.Log("command=commit_page06 pattern=" + marker);
            TagReader.Command(exchange,new byte[]{1,0x91,0,8,0,0,0,0});
            for (int i=0; i<30; i++)
            {
                var status=Program.Query(exchange,true);
                if (status.Length!=69) throw new InvalidDataException("Invalid write status.");
                Program.Log("write_state=" + status[8].ToString("X2") + " detail=" + status[9].ToString("X2"));
                if (status[8]==5 && status[9]==0) return;
                if (status[8]==7) throw new IOException("Controller reported write error.");
                Thread.Sleep(100);
            }
            throw new IOException("Write completion unknown; run test-page06 again to check recovery.");
        });
        if (result!=0) throw new IOException("Target not present for write.");
    }

    internal static int Run(Func<byte[],byte[]> exchange)
    {
        string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ProMiibo");
        return Run(exchange,dir);
    }

    internal static int Run(Func<byte[],byte[]> exchange, string dir)
    {
        Directory.CreateDirectory(dir);
        string journal=Path.Combine(dir,"page06.pending");
        using (File.Open(Path.Combine(dir,"page06.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))
        {
            var initial=Read(exchange);
            var baseline=(byte[])initial.Clone();
            try
            {
                bool recovering=File.Exists(journal);
                if (recovering) Array.Clear(baseline,PageOffset,4);
                if (BlankTrial.CheckProfile(baseline)!="pass") throw new InvalidDataException("Expected a verified blank trial tag.");
                byte[] digest;
                using (var sha=SHA256.Create()) digest=sha.ComputeHash(baseline);
                if (recovering)
                {
                    if (!File.ReadAllBytes(journal).SequenceEqual(digest))
                        throw new InvalidDataException("Recovery requires the original tag and unmodified surrounding pages.");
                    if (initial.SequenceEqual(baseline))
                    {
                        File.Delete(journal);
                        Program.Log("recovery_verified already_at_baseline=yes"); return 0;
                    }
                    Verify(initial,baseline,true);
                }
                else
                {
                    Verify(Read(exchange),baseline,false);
                    // Publish a durable baseline fingerprint before the first commit.
                    string temp=Path.Combine(dir,Guid.NewGuid().ToString("N")+".tmp");
                    try
                    {
                        using (var file=File.Open(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                        { file.Write(digest,0,digest.Length); file.Flush(true); }
                        File.Move(temp,journal);
                    }
                    finally { if (File.Exists(temp)) File.Delete(temp); }
                    Write(exchange,baseline,true);
                    Verify(Read(exchange),baseline,true);
                    Program.Log("page06_marker_verified all_other_pages_match=yes");
                }
                Write(exchange,baseline,false);
                Verify(Read(exchange),baseline,false);
                File.Delete(journal);
                Program.Log("page06_restored full_readback_match=yes");
                return 0;
            }
            finally { Array.Clear(initial,0,initial.Length); Array.Clear(baseline,0,baseline.Length); }
        }
    }
}
