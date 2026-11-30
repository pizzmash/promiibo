using System;
using System.IO;
using System.Linq;

internal static class StaticTrial
{
    internal static string State(byte[] image,byte[] record)
    {
        if (image.Length!=540 || record.Length!=64) throw new InvalidDataException("Invalid static trial input.");
        var normalized=(byte[])image.Clone();
        try
        {
            normalized[10]=normalized[11]=0;
            if (!UserAreaTrial.Digest(normalized).SequenceEqual(record.Skip(32)))
                throw new InvalidDataException("Tag or prepared contents differ from the previous console trial.");
            if (image[10]==0 && image[11]==0) return "ready";
            if (image[10]==0x0f && image[11]==0xe0) return "locked";
            return "unexpected";
        }
        finally { Array.Clear(normalized,0,normalized.Length); }
    }

    internal static string DynamicState(byte[] image,byte[] record)
    {
        if (image.Length!=540) throw new InvalidDataException("Incomplete dynamic-lock image.");
        var previous=(byte[])image.Clone();
        try
        {
            Array.Clear(previous,520,3);
            if (State(previous,record)!="locked") throw new InvalidDataException("Expected static-lock checkpoint.");
            if (image[520]==0 && image[521]==0 && image[522]==0) return "ready";
            if (image[520]==1 && image[521]==0 && image[522]==15) return "locked";
            return "unexpected";
        }
        finally { Array.Clear(previous,0,previous.Length); }
    }

    internal static int InspectConfiguration(Func<byte[],byte[]> exchange,string dir)
    {
        using (File.Open(Path.Combine(dir,"page06.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))
        {
            var record=File.ReadAllBytes(Path.Combine(dir,"dynamic.completed"));
            var plain=PageTrial.Read(exchange);
            try
            {
                if (DynamicState(plain,record)!="locked") throw new InvalidDataException("Expected verified dynamic lock profile.");
                return Discovery.Run(exchange,onDetected:tag=>TagReader.Inspect(exchange,tag,ReadMode.Amiibo,image=>{
                    if (!plain.SequenceEqual(image)) throw new InvalidDataException("Read modes disagree.");
                    Program.Log("configuration_preflight cfg0="+BitConverter.ToString(image,524,4)+
                        " cfg1="+BitConverter.ToString(image,528,4)+" figure_mode=verified tag_changes=none");
                },true));
            }
            finally { Array.Clear(plain,0,plain.Length); }
        }
    }

    internal static int Run(Func<byte[],byte[]> exchange,string dir,bool program,bool dynamicLock=false)
    {
        using (File.Open(Path.Combine(dir,"page06.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))
        {
            byte[] record=File.ReadAllBytes(Path.Combine(dir,"cc.completed"));
            string label=dynamicLock ? "dynamic" : "static";
            string pending=Path.Combine(dir,dynamicLock ? "static.completed" : "credential-console.pending");
            string attempted=Path.Combine(dir,label+".attempted");
            string completed=Path.Combine(dir,label+".completed");
            if (!record.SequenceEqual(File.ReadAllBytes(Path.Combine(dir,"credential.attempted"))))
                throw new InvalidDataException("Credential trial identity mismatch.");
            if (program && (File.Exists(attempted) || File.Exists(completed) ||
                !record.SequenceEqual(File.ReadAllBytes(pending)))) throw new InvalidDataException("Lock trial not armed: "+label);
            if (!program && !record.SequenceEqual(File.ReadAllBytes(attempted)))
                throw new InvalidDataException("No matching lock trial attempt: "+label);
            var before=PageTrial.Read(exchange);
            try
            {
                if (program)
                {
                    if ((dynamicLock ? DynamicState(before,record) : State(before,record))!="ready")
                        throw new InvalidDataException("Lock trial precondition failed.");
                    int rc=Discovery.Run(exchange,onDetected:tag=>{
                        TagReader.Inspect(exchange,tag,ReadMode.Amiibo,image=>{
                            if (!image.SequenceEqual(before)) throw new InvalidDataException("Figure-mode readback mismatch.");
                        },true);
                    });
                    if (rc!=0) return rc;
                    rc=Discovery.Run(exchange,onDetected:tag=>{
                        BlankTrial.ProbeBoundPage03(exchange,tag,before);
                        if (dynamicLock) BlankTrial.StageDynamicLock(exchange,before,record);
                        else BlankTrial.StageStaticLock(exchange,before,record);
                        UserAreaTrial.Publish(attempted,record);
                        Program.Log(dynamicLock ? "command=commit_dynamic_lock page=82h" : "command=commit_static_lock page=02h");
                        PageTrial.Commit(exchange);
                    });
                    if (rc!=0) return rc;
                }
                var observed=PageTrial.Read(exchange);
                try
                {
                    string state=dynamicLock ? DynamicState(observed,record) : State(observed,record);
                    Program.Log(label+"_lock_readback="+state+" surrounding_bytes_match=yes");
                    if (state!="locked") return 4;
                    if (!File.Exists(completed))
                    {
                        if (dynamicLock) UserAreaTrial.Publish(completed,record);
                        else File.Move(pending,completed);
                    }
                    Program.Log(label+"_console_ready full_readback_match=yes");
                    return 0;
                }
                finally { Array.Clear(observed,0,observed.Length); }
            }
            finally { Array.Clear(before,0,before.Length); }
        }
    }
}
