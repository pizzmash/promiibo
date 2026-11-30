using System;
using System.IO;
using System.Linq;

internal static class ConfigTrial
{
    // Four successive profiles on the bound trial tag. The middle transition
    // changes a readable protected byte before configuration is permanently frozen.
    static readonly byte[][] Profiles={
        new byte[]{4,0,0,255,0,5,0,0},
        new byte[]{4,0,0,4,0,5,0,0},
        new byte[]{0,0,0,4,0,5,0,0},
        new byte[]{0,0,0,4,95,0,0,0}
    };

    internal static byte[] Next(byte[] image,byte[] record,int step)
    {
        if (image.Length!=540 || step<0 || step>=3 || !image.Skip(524).Take(8).SequenceEqual(Profiles[step]))
            throw new InvalidDataException("Unexpected configuration input profile.");
        var copy=(byte[])image.Clone();
        try
        {
            Array.Copy(Profiles[0],0,copy,524,8);
            if (StaticTrial.DynamicState(copy,record)!="locked") throw new InvalidDataException("Lock checkpoint mismatch.");
            Array.Copy(Profiles[step+1],0,copy,524,8);
            return copy;
        }
        catch { Array.Clear(copy,0,copy.Length); throw; }
    }

    internal static int VerifyStep(Func<byte[],byte[]> exchange,string dir,int step)
    {
        byte[] record=File.ReadAllBytes(Path.Combine(dir,"dynamic.completed"));
        string prefix=Path.Combine(dir,"configuration-"+step);
        if (!record.SequenceEqual(File.ReadAllBytes(prefix+".attempted"))) throw new InvalidDataException("Configuration journal mismatch.");
        byte[] observed=PageTrial.Read(exchange),previous=(byte[])observed.Clone(),expected=null;
        try
        {
            Array.Copy(Profiles[step],0,previous,524,8);
            expected=Next(previous,record,step);
            if (!expected.SequenceEqual(observed)) throw new InvalidDataException("Configuration readback differs; commit not retried.");
            int rc=Discovery.Run(exchange,onDetected:tag=>TagReader.Inspect(exchange,tag,ReadMode.Amiibo,image=>{
                if (!image.SequenceEqual(expected)) throw new InvalidDataException("Figure-mode verification failed.");
            },true));
            if (rc==0 && !File.Exists(prefix+".verified")) UserAreaTrial.Publish(prefix+".verified",record);
            return rc;
        }
        finally
        {
            foreach (var bytes in new[]{observed,previous,expected}) if (bytes!=null) Array.Clear(bytes,0,bytes.Length);
        }
    }

    internal static int Run(Func<byte[],byte[]> exchange,string dir,int step)
    {
        using (File.Open(Path.Combine(dir,"page06.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))
        {
            var record=File.ReadAllBytes(Path.Combine(dir,"dynamic.completed"));
            string prefix=Path.Combine(dir,"configuration-");
            if (step>0 && !record.SequenceEqual(File.ReadAllBytes(prefix+(step-1)+".verified")))
                throw new InvalidDataException("Previous configuration checkpoint missing.");
            if (File.Exists(prefix+step+".attempted")) throw new InvalidDataException("Already attempted. Inspect before further action.");
            var before=PageTrial.Read(exchange);
            byte[] desired=null;
            try
            {
                desired=Next(before,record,step);
                int rc=Discovery.Run(exchange,onDetected:tag=>TagReader.Inspect(exchange,tag,ReadMode.Amiibo,image=>{
                    if (!image.SequenceEqual(before)) throw new InvalidDataException("Authenticated baseline mismatch.");
                },true));
                if (rc!=0) return rc;
                rc=Discovery.Run(exchange,onDetected:tag=>{
                    BlankTrial.ProbeBoundPage03(exchange,tag,before,step!=0);
                    BlankTrial.StageConfig(exchange,before,record,step);
                    UserAreaTrial.Publish(prefix+step+".attempted",record);
                    Program.Log("configuration_commit step="+step);
                    try { PageTrial.Commit(exchange); }
                    catch (IOException) { Program.Log("configuration_commit_unconfirmed readback_required=yes"); }
                });
                if (rc!=0) return rc;
                var observed=PageTrial.Read(exchange);
                try
                {
                    Program.Log("configuration_readback cfg0="+BitConverter.ToString(observed,524,4)+
                        " cfg1="+BitConverter.ToString(observed,528,4));
                    if (!observed.SequenceEqual(desired)) throw new InvalidDataException("Configuration or surrounding bytes differ. No next step.");
                }
                finally { Array.Clear(observed,0,observed.Length); }
                rc=Discovery.Run(exchange,onDetected:tag=>TagReader.Inspect(exchange,tag,ReadMode.Amiibo,image=>{
                    if (!image.SequenceEqual(desired)) throw new InvalidDataException("Figure-mode verification failed.");
                },true));
                if (rc!=0) return rc;
                UserAreaTrial.Publish(prefix+step+".verified",record);
                Program.Log("configuration_verified step="+step+" full_readback_match=yes");
                return 0;
            }
            finally
            {
                Array.Clear(before,0,before.Length);
                if (desired!=null) Array.Clear(desired,0,desired.Length);
            }
        }
    }
}
