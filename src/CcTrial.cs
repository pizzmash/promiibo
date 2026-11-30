using System;
using System.IO;
using System.Linq;

internal static class CcTrial
{
    static readonly byte[] Factory={0xe1,0x10,0x3e,0};
    static readonly byte[] Figure={0xf1,0x10,0xff,0xee};

    static bool HasCc(byte[] data, byte[] value)
    {
        return data.Skip(12).Take(4).SequenceEqual(value);
    }

    internal static byte[] Original(byte[] observed, byte[] journal)
    {
        if (journal==null) return UserAreaTrial.Baseline(observed,null);
        if (!HasCc(observed,Factory) && !HasCc(observed,Figure))
            throw new InvalidDataException("Unexpected CC. No retry or restoration issued.");
        var candidate=(byte[])observed.Clone();
        try
        {
            Array.Copy(Factory,0,candidate,12,4);
            return UserAreaTrial.Baseline(candidate,journal);
        }
        finally { Array.Clear(candidate,0,candidate.Length); }
    }

    internal static void CheckRestored(byte[] observed,byte[] record)
    {
        if (record.Length!=64 || !HasCc(observed,Figure)) throw new InvalidDataException("Expected restored CC trial tag.");
        var original=Original(observed,record);
        try
        {
            if (!observed.Skip(16).SequenceEqual(original.Skip(16)) || observed[528]!=0)
                throw new InvalidDataException("Expected restored ordinary pages and unrestricted authentication attempts.");
        }
        finally { Array.Clear(original,0,original.Length); }
    }

    internal static int SetCredentials(Func<byte[],byte[]> exchange,string dir)
    {
        using (File.Open(Path.Combine(dir,"page06.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))
        {
            string attempted=Path.Combine(dir,"credential.attempted");
            if (File.Exists(attempted)) throw new IOException("Credentials already attempted; use cc-read-modes.");
            if (new[]{"page06","pages06_07","userarea","cc"}.Any(name=>File.Exists(Path.Combine(dir,name+".pending"))))
                throw new IOException("Finish pending trials first.");
            byte[] record=File.ReadAllBytes(Path.Combine(dir,"cc.completed"));
            byte[] baseline=PageTrial.Read(exchange);
            try
            {
                CheckRestored(baseline,record);
                int rc=Discovery.Run(exchange,onDetected:tag=>{
                    BlankTrial.ProbeBoundPage03(exchange,tag,baseline);
                    BlankTrial.StageCredentials(exchange,baseline,record);
                    UserAreaTrial.Publish(attempted,record);
                    Program.Log("command=commit_credentials pages=85h-86h");
                    PageTrial.Commit(exchange);
                });
                if (rc!=0) return rc;
                UserAreaTrial.VerifyRead(exchange,baseline);
                Program.Log("credential_commit_acknowledged readable_image_match=yes");
            }
            finally { Array.Clear(baseline,0,baseline.Length); }
        }
        return CompareReadModes(exchange,dir);
    }

    internal static int CredentialConsole(Func<byte[],byte[]> exchange,string dir,string keyPath,string binPath,bool restore)
    {
        using (File.Open(Path.Combine(dir,"page06.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))
        {
            byte[] record=File.ReadAllBytes(Path.Combine(dir,"cc.completed"));
            if (!record.SequenceEqual(File.ReadAllBytes(Path.Combine(dir,"credential.attempted"))))
                throw new InvalidDataException("Credential checkpoint identity mismatch.");
            string path=Path.Combine(dir,"credential-console.pending");
            if (File.Exists(path)!=restore) throw new IOException(restore ? "No pending console trial." : "Restore the pending console trial first.");
            byte[] keys=null,source=null,current=null,original=null,prepared=null;
            try
            {
                try { keys=AmiiboPlan.Input(keyPath,160,Files.Keys); source=AmiiboPlan.Input(binPath,540,Files.Image); }
                catch { throw new InvalidDataException("Unable to load selected inputs."); }
                current=PageTrial.Read(exchange);
                if (!HasCc(current,Figure)) throw new InvalidDataException("Expected figure CC.");
                original=Original(current,record);
                prepared=(byte[])original.Clone();
                AmiiboPlan.Compare(keys,source,original,packed=>Array.Copy(packed,12,prepared,12,508));
                if (!UserAreaTrial.Digest(prepared).SequenceEqual(record.Skip(32)))
                    throw new InvalidDataException("The selected source differs from the previous CC trial.");
                Array.Copy(Figure,0,original,12,4);
                if (restore)
                {
                    if (!File.ReadAllBytes(path).SequenceEqual(record)) throw new InvalidDataException("Trial record mismatch.");
                    UserAreaTrial.CheckPartial(current,original,prepared);
                    UserAreaTrial.Transfer(exchange,original,current,original,true,true);
                    File.Delete(path);
                    Program.Log("credential_console_restored user_pages_match=yes cc=figure");
                }
                else
                {
                    CheckRestored(current,record);
                    int rc=Discovery.Run(exchange,onDetected:tag=>TagReader.Inspect(exchange,tag,ReadMode.Amiibo,
                        image=>{ if (!image.SequenceEqual(current)) throw new InvalidDataException("Figure-mode baseline mismatch."); },true));
                    if (rc!=0) return rc;
                    UserAreaTrial.Publish(path,record);
                    UserAreaTrial.Transfer(exchange,original,current,prepared,false,true);
                    Program.Log("credential_console_ready full_readback_match=yes");
                }
                return 0;
            }
            finally
            {
                foreach (var data in new[]{keys,source,current,original,prepared})
                    if (data!=null) Array.Clear(data,0,data.Length);
            }
        }
    }

    internal static int CompareReadModes(Func<byte[],byte[]> exchange,string dir)
    {
        using (File.Open(Path.Combine(dir,"page06.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))
        {
            var record=File.ReadAllBytes(Path.Combine(dir,"cc.completed"));
            byte[] first=null;
            try
            {
                int rc=Discovery.Run(exchange,onDetected:tag=>
                {
                    TagReader.Inspect(exchange,tag,ReadMode.Plain,image=>{
                        CheckRestored(image,record);
                        first=(byte[])image.Clone();
                    },true);
                    Program.Log("cc_mode_plain=verified");
                });
                if (rc!=0) return rc;
                return Discovery.Run(exchange,onDetected:tag=>
                {
                    if (!first.Take(3).Concat(first.Skip(4).Take(4)).SequenceEqual(tag.Skip(17).Take(7)))
                        throw new InvalidDataException("Tag changed between reads.");
                    Program.Log("cc_mode_figure=attempt");
                    TagReader.Inspect(exchange,tag,ReadMode.Amiibo,image=>{
                        if (!first.SequenceEqual(image)) throw new InvalidDataException("Read modes returned different images.");
                    },true);
                    Program.Log("cc_mode_figure=verified full_readback_match=yes");
                });
            }
            finally { if (first!=null) Array.Clear(first,0,first.Length); }
        }
    }

    internal static int Run(Func<byte[],byte[]> exchange,string keyPath,string binPath,bool recover,string dir=null,byte[] expectedBaseline=null)
    {
        if (dir==null) dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ProMiibo");
        Directory.CreateDirectory(dir);
        string path=Path.Combine(dir,"cc.pending"), completed=Path.Combine(dir,"cc.completed");
        using (File.Open(Path.Combine(dir,"page06.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))
        {
            if (File.Exists(completed)) throw new IOException("The single-tag CC trial has already finished.");
            if (new[]{"page06","pages06_07","userarea"}.Any(name=>File.Exists(Path.Combine(dir,name+".pending"))))
                throw new IOException("Finish the previous reversible trial first.");
            if (File.Exists(path)!=recover)
                throw new IOException(recover ? "No CC trial to recover." : "Use CC recovery; do not retry the commit.");
            byte[] keys=null,source=null,current=null,baseline=null,prepared=null,post=null;
            try
            {
                try { keys=AmiiboPlan.Input(keyPath,160,Files.Keys); source=AmiiboPlan.Input(binPath,540,Files.Image); }
                catch { throw new InvalidDataException("Unable to load selected inputs."); }
                var record=recover ? File.ReadAllBytes(path) : null;
                current=PageTrial.Read(exchange);
                if (expectedBaseline!=null && !UserAreaTrial.Digest(current).SequenceEqual(expectedBaseline))
                    throw new InvalidDataException("Tag changed after confirmation.");
                baseline=Original(current,record);
                prepared=(byte[])baseline.Clone();
                AmiiboPlan.Compare(keys,source,baseline,packed=>{
                    if (!HasCc(packed,Figure) || AmiiboPlan.CcTransition(baseline,packed)!="set_only")
                        throw new InvalidDataException("Source CC outside the supported figure profile.");
                    Array.Copy(packed,16,prepared,16,504);
                });
                post=(byte[])prepared.Clone();
                Array.Copy(Figure,0,post,12,4);
                var fingerprint=UserAreaTrial.Digest(baseline).Concat(UserAreaTrial.Digest(post)).ToArray();
                if (recover)
                {
                    if (!fingerprint.SequenceEqual(record)) throw new InvalidDataException("Original tag and source required.");
                    bool changed=HasCc(current,Figure);
                    if (changed) Array.Copy(Figure,0,baseline,12,4);
                    Program.Log("cc_observed="+(changed ? "figure" : "factory")+" commit_retry=none");
                    UserAreaTrial.CheckPartial(current,baseline,prepared);
                    UserAreaTrial.Transfer(exchange,baseline,current,baseline,true,changed);
                    File.Move(path,completed);
                    Program.Log("cc_trial_restored user_pages_match=yes cc="+(changed ? "figure" : "factory"));
                    return 0;
                }
                UserAreaTrial.VerifyRead(exchange,baseline);
                UserAreaTrial.Publish(path,fingerprint);
                UserAreaTrial.Transfer(exchange,baseline,current,prepared,false);
                int rc=Discovery.Run(exchange,onDetected:tag=>{
                    BlankTrial.ProbePreparation(exchange,tag,baseline);
                    BlankTrial.StageCc(exchange,current,post);
                    Program.Log("command=commit_cc page=03");
                    PageTrial.Commit(exchange);
                });
                if (rc!=0) throw new IOException("CC session interrupted. Use CC recovery.");
                UserAreaTrial.VerifyRead(exchange,post);
                Program.Log("cc_console_ready full_readback_match=yes restore_pending=yes");
                return 0;
            }
            finally
            {
                foreach (var data in new[]{keys,source,current,baseline,prepared,post})
                    if (data!=null) Array.Clear(data,0,data.Length);
            }
        }
    }
}
