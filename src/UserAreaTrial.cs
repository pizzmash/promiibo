using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

internal static class UserAreaTrial
{
    const int Offset=16, Length=504;

    internal static byte[] Digest(byte[] image)
    {
        using (var hash=SHA256.Create()) return hash.ComputeHash(image);
    }

    internal static byte[] Baseline(byte[] current, byte[] journal)
    {
        if (current.Length!=540 || (journal!=null && journal.Length!=64))
            throw new InvalidDataException("Invalid snapshot or recovery record.");
        byte[] baseline=(byte[])current.Clone();
        if (journal!=null)
        {
            Array.Clear(baseline,Offset,Length);
            if (!Digest(baseline).SequenceEqual(journal.Take(32)))
            {
                baseline[16]=3; baseline[18]=0xfe;
                if (!Digest(baseline).SequenceEqual(journal.Take(32)))
                    throw new InvalidDataException("Original tag and protected pages required for recovery.");
            }
        }
        if (BlankTrial.CheckProfile(baseline)!="pass") throw new InvalidDataException("Blank tag required.");
        return baseline;
    }

    internal static void CheckPartial(byte[] current, byte[] baseline, byte[] prepared)
    {
        for (int i=0;i<540;i++)
            if (current[i]!=baseline[i] && (i<Offset || i>=Offset+Length || current[i]!=prepared[i]))
                throw new InvalidDataException("Unexpected contents at page "+(i/4).ToString("X2"));
    }

    internal static void VerifyRead(Func<byte[],byte[]> exchange, byte[] expected)
    {
        var observed=PageTrial.Read(exchange);
        try
        {
            for (int i=0;i<540;i++) if (expected[i]!=observed[i])
                throw new InvalidDataException("Readback mismatch at page "+(i/4).ToString("X2"));
        }
        finally { Array.Clear(observed,0,observed.Length); }
    }

    internal static void Transfer(Func<byte[],byte[]> exchange, byte[] baseline, byte[] current, byte[] desired, bool restore, bool verifiedCcBaseline=false)
    {
        // Handle the duplicated page-04 header fields in a separate transaction.
        foreach (int first in restore ? new[]{4,5,65,125} : new[]{5,65,125,4})
        {
            int pages=first==4 ? 1 : Math.Min(60,130-first);
            int offset=4*first, length=4*pages;
            if (current.Skip(offset).Take(length).SequenceEqual(desired.Skip(offset).Take(length))) continue;
            VerifyRead(exchange,current);
            int rc=Discovery.Run(exchange,onDetected: tag=>{
                if (verifiedCcBaseline) BlankTrial.ProbeBoundPage03(exchange,tag,baseline);
                else BlankTrial.ProbePreparation(exchange,tag,baseline);
                BlankTrial.StageRange(exchange,current,desired,first,pages);
                Program.Log("command=commit_user_range first_page="+first+" pages="+pages+" restore="+restore);
                PageTrial.Commit(exchange);
            });
            if (rc!=0) throw new IOException("Tag unavailable for user-area trial.");
            Array.Copy(desired,offset,current,offset,length);
            VerifyRead(exchange,current);
            Program.Log("range_verified first_page="+first+" pages="+pages);
        }
        VerifyRead(exchange,desired);
    }

    internal static void Publish(string path, byte[] record)
    {
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using (var f=File.Open(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            { f.Write(record,0,record.Length); f.Flush(true); }
            File.Move(temp,path);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    internal static int Run(Func<byte[],byte[]> exchange,string keyPath,string binPath,bool checkpoint=false,bool restoreOnly=false)
    {
        string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ProMiibo");
        Directory.CreateDirectory(dir);
        using (File.Open(Path.Combine(dir,"page06.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))
        {
            if (File.Exists(Path.Combine(dir,"page06.pending")) || File.Exists(Path.Combine(dir,"pages06_07.pending")))
                throw new IOException("Finish the pending marker trial first.");
            if (File.Exists(Path.Combine(dir,"cc.pending"))) throw new IOException("Recover the CC checkpoint first.");
            string path=Path.Combine(dir,"userarea.pending");
            byte[] keys=null,source=null,current=null,baseline=null,prepared=null;
            try
            {
                try { keys=AmiiboPlan.Input(keyPath,160,Files.Keys); source=AmiiboPlan.Input(binPath,540,Files.Image); }
                catch { throw new InvalidDataException("Unable to load selected inputs."); }
                byte[] record=File.Exists(path) ? File.ReadAllBytes(path) : null;
                if (record==null && restoreOnly) throw new InvalidDataException("No pending user-area trial.");
                if (record!=null && checkpoint) throw new InvalidDataException("Restore the previous trial first.");
                current=PageTrial.Read(exchange);
                baseline=Baseline(current,record);
                prepared=(byte[])baseline.Clone();
                AmiiboPlan.Compare(keys,source,baseline,packed=>Array.Copy(packed,Offset,prepared,Offset,Length));
                byte[] fingerprints=Digest(baseline).Concat(Digest(prepared)).ToArray();
                if (record==null)
                {
                    VerifyRead(exchange,baseline);
                    Publish(path,fingerprints);
                    Transfer(exchange,baseline,current,prepared,false);
                    Program.Log("prepared_user_area_verified pages=126 protected_pages_match=yes");
                    if (checkpoint)
                    {
                        Program.Log("console_check_ready restore_pending=yes");
                        return 0;
                    }
                }
                else
                {
                    if (!record.SequenceEqual(fingerprints)) throw new InvalidDataException("Recovery requires the original inputs.");
                    CheckPartial(current,baseline,prepared);
                }
                Transfer(exchange,baseline,current,baseline,true);
                File.Delete(path);
                Program.Log("user_area_restored full_readback_match=yes");
                return 0;
            }
            finally
            {
                foreach (var data in new[]{keys,source,current,baseline,prepared})
                    if (data!=null) Array.Clear(data,0,data.Length);
            }
        }
    }
}
