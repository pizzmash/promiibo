using System;
using System.IO;
using System.Linq;

internal static class Personalization
{
    static void Require(int rc)
    {
        if (rc!=0) throw new InvalidDataException("Tag operation incomplete. Check the tag and detailed log.");
    }

    static void Progress(int n) { Program.Log("personalization_step="+n+"/8"); }

    internal static void CheckBlank(byte[] image)
    {
        if (BlankTrial.CheckProfile(image)!="pass" ||
            !image.Skip(524).Take(8).SequenceEqual(new byte[]{4,0,0,255,0,5,0,0}))
            throw new InvalidDataException("Expected an unused NTAG215 matching the verified configuration profile.");
    }

    internal static int Run(Func<byte[],byte[]> exchange,string keyPath,string binPath,Func<bool> confirm,string root=null)
    {
        if (root==null) root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ProMiibo");
        Directory.CreateDirectory(root);
        using (File.Open(Path.Combine(root,"page06.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))
        {
            if (Directory.GetFiles(root,"*.pending").Length!=0) throw new InvalidDataException("Finish the pending diagnostic trial first.");
            var image=PageTrial.Read(exchange);
            byte[] source=null,keys=null;
            try
            {
                try { keys=AmiiboPlan.Input(keyPath,160,Files.Keys); source=AmiiboPlan.Input(binPath,540,Files.Image); }
                catch { throw new InvalidDataException("Unable to load selected inputs."); }
                string dir=Path.Combine(root,"tags",BitConverter.ToString(UserAreaTrial.Digest(image.Take(9).ToArray())).Replace("-",""));
                Func<string,bool> has=name=>File.Exists(Path.Combine(dir,name));
                var inputDigest=UserAreaTrial.Digest(source);
                if (!has("source"))
                {
                    CheckBlank(image);
                    AmiiboPlan.Compare(keys,source,image,packed=>{
                        if (!packed.Skip(10).Take(6).SequenceEqual(new byte[]{15,224,241,16,255,238}))
                            throw new InvalidDataException("Unsupported figure header.");
                    });
                }
                else
                {
                    if (!inputDigest.SequenceEqual(File.ReadAllBytes(Path.Combine(dir,"source"))))
                        throw new InvalidDataException("Use the original source image for this tag.");
                    var verified=AmiiboPlan.Transform(false,keys,source);
                    Array.Clear(verified,0,verified.Length);
                }
                if (has("configuration-2.verified"))
                {
                    Require(ConfigTrial.VerifyStep(exchange,dir,2));
                    Program.Log("personalization_verified full_readback_match=yes");
                    return 0;
                }
                if (!confirm()) { Program.Log("personalization_cancelled"); return 2; }
                Directory.CreateDirectory(dir);
                if (!has("source")) UserAreaTrial.Publish(Path.Combine(dir,"source"),inputDigest);
                Progress(1);
                if (!has("cc.completed"))
                {
                    if (!has("cc.pending"))
                        Require(CcTrial.Run(exchange,keyPath,binPath,false,dir,UserAreaTrial.Digest(image)));
                    Require(CcTrial.Run(exchange,keyPath,binPath,true,dir));
                }
                Progress(2);
                if (has("credential-console.pending") && !has("static.attempted"))
                {
                    var current=PageTrial.Read(exchange);
                    try
                    {
                        var record=File.ReadAllBytes(Path.Combine(dir,"credential-console.pending"));
                        if (!UserAreaTrial.Digest(current).SequenceEqual(record.Skip(32)))
                            Require(CcTrial.CredentialConsole(exchange,dir,keyPath,binPath,true));
                    }
                    finally { Array.Clear(current,0,current.Length); }
                }
                if (!has("credential-console.pending") && !has("static.completed"))
                {
                    if (!has("credential.attempted"))
                    {
                        try { Require(CcTrial.SetCredentials(exchange,dir)); }
                        catch (IOException) { if (!has("credential.attempted")) throw; }
                    }
                    Require(CcTrial.CompareReadModes(exchange,dir));
                    Progress(3);
                    Require(CcTrial.CredentialConsole(exchange,dir,keyPath,binPath,false));
                }
                foreach (bool dynamicLock in new[]{false,true})
                {
                    string label=dynamicLock ? "dynamic" : "static";
                    Progress(dynamicLock ? 5 : 4);
                    if (has(label+".completed")) continue;
                    if (!has(label+".attempted"))
                    {
                        try { Require(StaticTrial.Run(exchange,dir,true,dynamicLock)); }
                        catch (IOException) { if (!has(label+".attempted")) throw; }
                    }
                    if (!has(label+".completed")) Require(StaticTrial.Run(exchange,dir,false,dynamicLock));
                }
                for (int step=0;step<3;step++)
                {
                    Progress(6+step);
                    string label="configuration-"+step;
                    if (has(label+".verified")) continue;
                    if (has(label+".attempted")) Require(ConfigTrial.VerifyStep(exchange,dir,step));
                    else Require(ConfigTrial.Run(exchange,dir,step));
                }
                Program.Log("personalization_verified full_readback_match=yes");
                return 0;
            }
            finally
            {
                foreach (var bytes in new[]{image,keys,source}) if (bytes!=null) Array.Clear(bytes,0,bytes.Length);
            }
        }
    }
}
