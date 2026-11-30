using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading.Tasks;

internal static class AmiiboPlan
{
    internal static string Helper { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"amiitool","amiitool.exe"); } }

    internal static byte[] Input(string path, int length, Func<byte[],bool> validate)
    {
        using (var stream = File.OpenRead(path))
        using (var reader = new BinaryReader(stream))
        {
            if (stream.Length != length) throw new InvalidDataException("Invalid input length.");
            var data = reader.ReadBytes(length);
            if (data.Length == length && validate(data)) return data;
            Array.Clear(data,0,data.Length);
            throw new InvalidDataException("Invalid input structure.");
        }
    }

    static NamedPipeServerStream Pipe(string name, PipeDirection direction)
    {
        var acl = new PipeSecurity();
        using (var identity = WindowsIdentity.GetCurrent())
            acl.AddAccessRule(new PipeAccessRule(identity.User,PipeAccessRights.FullControl,AccessControlType.Allow));
        return new NamedPipeServerStream(name,direction,1,PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous,4096,4096,acl);
    }

    static async Task Send(NamedPipeServerStream pipe, byte[] data)
    {
        await Task.Factory.FromAsync(pipe.BeginWaitForConnection,pipe.EndWaitForConnection,null).ConfigureAwait(false);
        await pipe.WriteAsync(data,0,data.Length).ConfigureAwait(false);
        pipe.WaitForPipeDrain();
        pipe.Disconnect();
    }

    static async Task Receive(NamedPipeServerStream pipe, byte[] output)
    {
        await Task.Factory.FromAsync(pipe.BeginWaitForConnection,pipe.EndWaitForConnection,null).ConfigureAwait(false);
        int pos=0;
        while (pos<output.Length)
        {
            int count=await pipe.ReadAsync(output,pos,output.Length-pos).ConfigureAwait(false);
            if (count==0) throw new InvalidDataException("Short verifier output.");
            pos+=count;
        }
        if (pipe.ReadByte()!=-1) throw new InvalidDataException("Oversized verifier output.");
    }

    // Binary-mode filenames avoid CRT text conversion of stdin/stdout on Windows.
    internal static byte[] Transform(bool encrypt, byte[] keys, byte[] input)
    {
        string name="promiibo-"+Guid.NewGuid().ToString("N");
        string prefix=@"\\.\pipe\"+name;
        byte[] output=new byte[input.Length];
        using (var keyPipe=Pipe(name+"k",PipeDirection.Out))
        using (var inPipe=Pipe(name+"i",PipeDirection.Out))
        using (var outPipe=Pipe(name+"o",PipeDirection.In))
        {
            var args=(encrypt ? "-e" : "-d")+" -k "+prefix+"k -i "+prefix+"i -o "+prefix+"o";
            var options=new ProcessStartInfo(Helper,args) {UseShellExecute=false,CreateNoWindow=true,
                RedirectStandardError=true,RedirectStandardOutput=true};
            using (var process=new Process {StartInfo=options})
            {
                var transfers=Task.WhenAll(Send(keyPipe,keys),Send(inPipe,input),Receive(outPipe,output));
                try
                {
                    process.Start();
                    process.BeginErrorReadLine();
                    process.BeginOutputReadLine();
                    if (!process.WaitForExit(5000))
                    {
                        process.Kill();
                        process.WaitForExit();
                        throw new IOException("Verifier timed out.");
                    }
                    if (process.ExitCode!=0) throw new InvalidDataException("Verifier rejected the input.");
                    if (!transfers.Wait(2000)) throw new IOException("Incomplete verifier transfer.");
                    return output;
                }
                catch { Array.Clear(output,0,output.Length); throw; }
                finally
                {
                    keyPipe.Dispose(); inPipe.Dispose(); outPipe.Dispose();
                    try { transfers.Wait(2000); } catch (AggregateException) { }
                }
            }
        }
    }

    internal static int VerifyFiles(string keyPath, string binPath)
    {
        byte[] keys=null, image=null, plain=null;
        try
        {
            keys=Input(keyPath,160,Files.Keys);
            image=Input(binPath,540,Files.Image);
            try { plain=Transform(false,keys,image); }
            catch (InvalidDataException) { Program.Log("integrity_check_failed"); return 4; }
            Program.Log("integrity_verified");
            return 0;
        }
        catch (Exception e) { Program.Log("verification_error type="+e.GetType().Name); return 4; }
        finally
        {
            foreach (var bytes in new[]{keys,image,plain}) if (bytes!=null) Array.Clear(bytes,0,bytes.Length);
        }
    }

    internal static int Prepare(Func<byte[],byte[]> exchange, string keyPath, string binPath)
    {
        byte[] keys=null, source=null, target=null;
        try
        {
            try
            {
                keys=Input(keyPath,160,Files.Keys);
                source=Input(binPath,540,Files.Image);
            }
            catch (Exception e) { Program.Log("file_input_error type="+e.GetType().Name); return 4; }
            int rc=Discovery.Run(exchange,ReadMode.Plain,data=>target=(byte[])data.Clone());
            if (rc!=0) return rc;
            Program.Log("tag_scan_finished");
            int changed=Compare(keys,source,target,packed=>InspectCheckpoint(keys,target,packed));
            Program.Log("preparation_verified user_pages_differ="+changed+" tag_changes=none");
            return 0;
        }
        finally
        {
            foreach (var bytes in new[]{keys,source,target}) if (bytes!=null) Array.Clear(bytes,0,bytes.Length);
        }
    }

    internal static string CcTransition(byte[] target, byte[] packed)
    {
        bool different=false;
        for (int i=12;i<16;i++)
        {
            if ((target[i] & ~packed[i])!=0) return "requires_bit_clear";
            different |= target[i]!=packed[i];
        }
        return different ? "set_only" : "identical";
    }

    static void InspectCheckpoint(byte[] keys, byte[] target, byte[] packed)
    {
        // Reconstruct precisely the bytes visible during the console check.
        byte[] checkpoint=(byte[])target.Clone(), plain=null;
        try
        {
            Array.Copy(packed,16,checkpoint,16,504);
            string authentication;
            try { plain=Transform(false,keys,checkpoint); authentication="accepted"; }
            catch (InvalidDataException) { authentication="verifier_rejected"; }
            Program.Log("checkpoint_analysis authentication="+authentication+
                " cc_transition="+CcTransition(target,packed)+
                " static_lock_match="+(target[10]==packed[10] && target[11]==packed[11])+
                " tag_changes=none");
        }
        finally
        {
            Array.Clear(checkpoint,0,checkpoint.Length);
            if (plain!=null) Array.Clear(plain,0,plain.Length);
        }
    }

    // The working image carries only the authenticated 520-byte portion from
    // amiitool; trailer bytes in the working image are left at their baseline.
    internal static int Compare(byte[] keys, byte[] source, byte[] target, Action<byte[]> consume = null)
    {
        if (!Files.Keys(keys) || !Files.Image(source) || BlankTrial.CheckProfile(target)!="pass")
            throw new InvalidDataException("Inputs do not match the preparation profile.");
        byte[] plain=null, packed=null, verified=null;
        try
        {
            plain=Transform(false,keys,source);
            Array.Copy(target,0,plain,0x1d4,8);
            plain[0]=target[8];
            Array.Copy(target,520,plain,520,20);
            packed=Transform(true,keys,plain);
            verified=Transform(false,keys,packed);
            if (!packed.Take(9).SequenceEqual(target.Take(9)) ||
                !packed.Skip(520).SequenceEqual(target.Skip(520)))
                throw new InvalidDataException("Target identity or trailer mismatch.");
            for (int i=0;i<540;i++)
            {
                if ((i>=8 && i<40) || (i>=0x1b4 && i<0x1d4)) continue;
                if (plain[i]!=verified[i]) throw new InvalidDataException("Prepared plaintext mismatch.");
            }
            int changed=0;
            for (int page=4;page<=129;page++)
                if (!packed.Skip(page*4).Take(4).SequenceEqual(target.Skip(page*4).Take(4))) changed++;
            if (consume != null) consume(packed);
            return changed;
        }
        finally
        {
            foreach (var bytes in new[]{plain,packed,verified}) if (bytes!=null) Array.Clear(bytes,0,bytes.Length);
        }
    }
}
