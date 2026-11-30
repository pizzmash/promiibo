using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;

internal static class PageTrial
{
    internal static readonly byte[] Marker = {0x50,0x4d,0x30,0x36,0x50,0x4d,0x30,0x37};
    const int PageOffset = 6 * 4;

    internal static byte[] Read(Func<byte[],byte[]> exchange)
    {
        byte[] snapshot = null;
        int result = Discovery.Run(exchange, ReadMode.Plain, data => snapshot = (byte[])data.Clone());
        if (result != 0 || snapshot == null) throw new IOException("Tag unavailable during verification.");
        return snapshot;
    }

    internal static void Verify(byte[] actual, byte[] baseline, bool marker, int length)
    {
        if (actual.Length != 540 || baseline.Length != 540) throw new InvalidDataException("Incomplete snapshot.");
        for (int i = 0; i < actual.Length; i++)
        {
            byte expected = marker && i >= PageOffset && i < PageOffset+length ? Marker[i-PageOffset] : baseline[i];
            if (actual[i] != expected) throw new InvalidDataException("Readback differs at page " + (i/4).ToString("X2"));
        }
    }

    static void Write(Func<byte[],byte[]> exchange, byte[] baseline, bool marker, int length)
    {
        int result = Discovery.Run(exchange,onDetected: tag => {
            BlankTrial.ProbePreparation(exchange,tag,baseline);
            BlankTrial.StageBaseline(exchange,baseline,marker,length);
            Program.Log("command=commit_user_pages length=" + length + " pattern=" + marker);
            Commit(exchange);
        });
        if (result!=0) throw new IOException("Target not present for write.");
    }

    internal static void Commit(Func<byte[],byte[]> exchange)
    {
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
        throw new IOException("Write completion unknown; rerun the same trial to check recovery.");
    }

    internal static int Run(Func<byte[],byte[]> exchange, bool twoPages = false, bool pauseAfterMarker = false)
    {
        string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ProMiibo");
        return Run(exchange,dir,twoPages,pauseAfterMarker);
    }

    internal static int Run(Func<byte[],byte[]> exchange, string dir, bool twoPages = false, bool pauseAfterMarker = false)
    {
        Directory.CreateDirectory(dir);
        int length = twoPages ? 8 : 4;
        string label = twoPages ? "pages06_07" : "page06";
        string journal=Path.Combine(dir,label+".pending");
        using (File.Open(Path.Combine(dir,"page06.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))
        {
            if (File.Exists(Path.Combine(dir,"userarea.pending"))) throw new IOException("Resume the user-area trial first.");
            if (File.Exists(Path.Combine(dir,"cc.pending"))) throw new IOException("Recover the CC checkpoint first.");
            if (File.Exists(Path.Combine(dir,(twoPages ? "page06" : "pages06_07")+".pending")))
                throw new InvalidDataException("Another page trial is pending. Resume its original command first.");
            var initial=Read(exchange);
            var baseline=(byte[])initial.Clone();
            try
            {
                bool recovering=File.Exists(journal);
                if (pauseAfterMarker && (recovering || twoPages))
                    throw new InvalidDataException("Finish the pending trial before starting a recovery exercise.");
                if (recovering) Array.Clear(baseline,PageOffset,length);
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
                    for (int i=0; i<length; i++)
                    {
                        byte value=initial[PageOffset+i];
                        if (value!=baseline[PageOffset+i] && value!=Marker[i])
                            throw new InvalidDataException("Unexpected recovery data on the trial pages.");
                    }
                }
                else
                {
                    Verify(Read(exchange),baseline,false,length);
                    // Publish a durable baseline fingerprint before the first commit.
                    string temp=Path.Combine(dir,Guid.NewGuid().ToString("N")+".tmp");
                    try
                    {
                        using (var file=File.Open(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                        { file.Write(digest,0,digest.Length); file.Flush(true); }
                        File.Move(temp,journal);
                    }
                    finally { if (File.Exists(temp)) File.Delete(temp); }
                    Write(exchange,baseline,true,length);
                    Verify(Read(exchange),baseline,true,length);
                    Program.Log(label+"_marker_verified all_other_pages_match=yes");
                    if (pauseAfterMarker)
                    {
                        Program.Log("checkpoint_verified restore_pending=yes resume=test-page06");
                        return 0;
                    }
                }
                Write(exchange,baseline,false,length);
                Verify(Read(exchange),baseline,false,length);
                File.Delete(journal);
                Program.Log(label+"_restored full_readback_match=yes");
                return 0;
            }
            finally { Array.Clear(initial,0,initial.Length); Array.Clear(baseline,0,baseline.Length); }
        }
    }
}
