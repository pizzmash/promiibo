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

    internal static int Run(Func<byte[],byte[]> exchange,string dir,bool program)
    {
        using (File.Open(Path.Combine(dir,"page06.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))
        {
            byte[] record=File.ReadAllBytes(Path.Combine(dir,"cc.completed"));
            string pending=Path.Combine(dir,"credential-console.pending");
            string attempted=Path.Combine(dir,"static.attempted");
            string completed=Path.Combine(dir,"static.completed");
            if (!record.SequenceEqual(File.ReadAllBytes(Path.Combine(dir,"credential.attempted"))))
                throw new InvalidDataException("Credential trial identity mismatch.");
            if (program && (File.Exists(attempted) || File.Exists(completed) ||
                !record.SequenceEqual(File.ReadAllBytes(pending)))) throw new InvalidDataException("Static trial not armed.");
            if (!program && !record.SequenceEqual(File.ReadAllBytes(attempted)))
                throw new InvalidDataException("No matching static trial attempt.");
            var before=PageTrial.Read(exchange);
            try
            {
                if (program)
                {
                    if (State(before,record)!="ready") throw new InvalidDataException("Static trial precondition failed.");
                    int rc=Discovery.Run(exchange,onDetected:tag=>{
                        TagReader.Inspect(exchange,tag,ReadMode.Amiibo,image=>{
                            if (!image.SequenceEqual(before)) throw new InvalidDataException("Figure-mode readback mismatch.");
                        },true);
                    });
                    if (rc!=0) return rc;
                    rc=Discovery.Run(exchange,onDetected:tag=>{
                        BlankTrial.ProbeBoundPage03(exchange,tag,before);
                        BlankTrial.StageStaticLock(exchange,before,record);
                        UserAreaTrial.Publish(attempted,record);
                        Program.Log("command=commit_static_lock page=02h");
                        PageTrial.Commit(exchange);
                    });
                    if (rc!=0) return rc;
                }
                var observed=PageTrial.Read(exchange);
                try
                {
                    string state=State(observed,record);
                    Program.Log("static_lock_readback="+state+" surrounding_bytes_match=yes");
                    if (state!="locked") return 4;
                    if (!File.Exists(completed)) File.Move(pending,completed);
                    Program.Log("static_console_ready full_readback_match=yes");
                    return 0;
                }
                finally { Array.Clear(observed,0,observed.Length); }
            }
            finally { Array.Clear(before,0,before.Length); }
        }
    }
}
