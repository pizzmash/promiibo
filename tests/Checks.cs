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
    static void TestTagReader()
    {
        var padded = new byte[100];
        padded[9] = 89;
        Assert(TagReader.ChunkLength(padded,600,0) == 89,"variable USB chunk length");
        padded[8] = 1; padded[9] = 66;
        Assert(TagReader.ChunkLength(padded,66,534) == 66,"final chunk with transport padding");
        padded[9] = 90;
        try { TagReader.ChunkLength(padded,90,0); throw new Exception("Accepted truncated data"); }
        catch (InvalidDataException) { Assert(true,"truncated variable chunk rejected"); }
        var buffer = new byte[600];
        var detected = new byte[69];
        detected[8] = 9; detected[16] = 7; detected[17] = 4;
        buffer[0] = 4; buffer[7] = 7; buffer[8] = 4;
        byte[] ranges = {3,0,59,60,119,120,134,0,0};
        Array.Copy(ranges,0,buffer,51,ranges.Length);
        buffer[60] = 4; buffer[63] = 0x8c;
        byte[] cc = {0xe1,0x10,0x3e,0};
        Array.Copy(cc,0,buffer,72,cc.Length);
        Assert(TagReader.Summary(buffer,detected).Contains("cc_matches_215=True"),"full range and UID match");
        detected[18] = 1;
        try { TagReader.Summary(buffer,detected); throw new Exception("Tag swap accepted"); }
        catch (InvalidDataException) { Assert(true,"mismatched detected UID rejected"); }
        detected[18] = 0;
        foreach (ReadMode mode in new[] {ReadMode.Amiibo,ReadMode.Plain})
        {
            int offset = 0;
            TagReader.Inspect(delegate(byte[] request) {
                byte sub = request[3];
                if (sub == 6)
                {
                    Assert(request.Length == 27 && request.Skip(10).Take(7).All(b => b == 0) &&
                        request[17] == (mode == ReadMode.Plain ? 0 : 1) && request.Skip(18).SequenceEqual(ranges),"read descriptor " + mode);
                    return new byte[] {1,1,0,6,0,248,0,0};
                }
                if (sub == 5)
                {
                    var status = new byte[69];
                    status[0]=1; status[1]=1; status[3]=5; status[5]=248; status[8]=4;
                    return status;
                }
                if (sub != 21 || (request[8] | request[9] << 8) != offset)
                    throw new Exception("Unexpected read command or offset");
                int count = Math.Min(70,600-offset);
                var reply = new byte[11+count];
                reply[0]=1; reply[1]=1; reply[3]=21; reply[5]=248; reply[9]=(byte)count;
                Array.Copy(buffer,offset,reply,11,count);
                offset += count;
                reply[8]=(byte)(offset == 600 ? 1 : 0);
                return reply;
            }, detected, mode);
            Assert(offset == 600,"nine consecutive chunks including end marker");
        }
        var header = buffer.Take(76).ToArray();
        Array.Clear(header,51,9);
        header[51]=1; header[53]=3;
        Assert(TagReader.Summary(header,detected,true).Contains("read_bytes=16"),"four-page metadata and UID check");
    }
    static void TestReversibleTrial(bool twoPages)
    {
        byte[] image = new byte[540];
        image[0]=4; image[3]=0x8c; image[527]=255;
        Array.Copy(new byte[]{225,16,62,0,3,0,254,0},0,image,12,8);
        byte[] baseline=(byte[])image.Clone();
        byte[] operation=null;
        var staged=new System.Collections.Generic.List<byte>();
        byte state=0;
        int commits=0;
        bool interrupt=true;
        Func<byte[],byte[]> exchange = request => {
            byte cmd=request[3];
            byte[] reply={1,1,0,cmd,0,248,0,0};
            switch (cmd)
            {
                case 3: state=9; break;
                case 4: state=0; break;
                case 5:
                    Array.Resize(ref reply,69);
                    reply[8]=state; reply[16]=7;
                    Array.Copy(image,0,reply,17,3);
                    break;
                case 6:
                    bool full=request[18]==3;
                    operation=new byte[full ? 600 : 64];
                    operation[0]=4; operation[7]=7;
                    Array.Copy(image,0,operation,8,3);
                    Array.Copy(request,18,operation,51,9);
                    Array.Copy(image,full ? 0 : 12,operation,60,full ? 540 : 4);
                    state=4; break;
                case 0x15:
                    int offset=request[8] | request[9]<<8;
                    int length=Math.Min(89,operation.Length-offset);
                    Array.Resize(ref reply,100);
                    reply[8]=(byte)(offset+length==operation.Length ? 1 : 0);
                    reply[9]=(byte)length;
                    Array.Copy(operation,offset,reply,11,length);
                    break;
                case 0x14:
                    if (request[8]==0 && request[9]==0) staged.Clear();
                    staged.AddRange(request.Skip(12)); break;
                case 8:
                    if (staged.Count!=454 || staged[21]!=1 || staged[22]!=6 || staged[23]!=(twoPages ? 8 : 4) ||
                        !staged.Skip(13).Take(4).SequenceEqual(baseline.Skip(16).Take(4)) ||
                        !staged.Skip(17).Take(4).SequenceEqual(baseline.Skip(16).Take(4)))
                        throw new Exception("Unsafe trial record");
                    staged.CopyTo(24,image,24,interrupt ? 4 : staged[23]); commits++; state=5;
                    if (interrupt) { interrupt=false; throw new IOException("Injected lost commit acknowledgement"); }
                    break;
                default: throw new Exception("Unexpected trial command");
            }
            return reply;
        };
        string dir=Path.Combine(Path.GetTempPath(),"promiibo-test-"+Guid.NewGuid().ToString("N"));
        try
        {
            try { PageTrial.Run(exchange,dir,twoPages); throw new Exception("Lost ACK accepted"); }
            catch (IOException) { Assert(commits==1 && File.Exists(Path.Combine(dir,twoPages ? "pages06_07.pending" : "page06.pending")),
                "lost ACK preserves recovery record"); }
            image[1]^=1; image[3]^=1;
            try { PageTrial.Run(exchange,dir,twoPages); throw new Exception("Different tag accepted"); }
            catch (InvalidDataException) { Assert(commits==1,"different tag never written during recovery"); }
            image[1]^=1; image[3]^=1;
            Assert(PageTrial.Run(exchange,dir,twoPages)==0 && commits==2 && image.SequenceEqual(baseline),
                "recovery restores original full image");
            Assert(PageTrial.Run(exchange,dir,twoPages)==0 && commits==4 && image.SequenceEqual(baseline) &&
                !File.Exists(Path.Combine(dir,twoPages ? "pages06_07.pending" : "page06.pending")),"full trial and verified restoration");
            if (!twoPages)
            {
                Assert(PageTrial.Run(exchange,dir,false,true)==0 && commits==5 &&
                    File.Exists(Path.Combine(dir,"page06.pending")),"checkpoint survives closing the writer");
                Assert(PageTrial.Run(exchange,dir)==0 && commits==6 && image.SequenceEqual(baseline),
                    "reopened trial restores checkpoint");
            }
        }
        finally
        {
            foreach (string name in new[]{"page06.pending","pages06_07.pending","page06.lock"}) File.Delete(Path.Combine(dir,name));
            if (Directory.Exists(dir)) Directory.Delete(dir);
        }
    }
    static void TestPersonalization(byte[] keys,byte[] plain)
    {
        var tag=new byte[540];
        tag[0]=4; tag[3]=140; tag[12]=225; tag[13]=16; tag[14]=62;
        tag[523]=189; tag[524]=4; tag[527]=255; tag[529]=5;
        Array.Copy(new byte[]{15,224,241,16,255,238},0,plain,2,6);
        byte[] source=AmiiboPlan.Transform(true,keys,plain),operation=null;
        var staged=new System.Collections.Generic.List<byte>();
        byte state=0;
        bool credentials=false;
        int commits=0;
        Func<byte[],byte[]> exchange=req=>{
            byte cmd=req[3];
            byte[] reply={1,1,0,cmd,0,248,0,0};
            switch(cmd)
            {
                case 3: state=9; break;
                case 4: state=0; break;
                case 5:
                    Array.Resize(ref reply,69); reply[8]=state; reply[16]=7; reply[17]=4; break;
                case 6:
                    bool full=req[18]==3;
                    operation=new byte[full ? 600 : 64]; operation[0]=4; operation[7]=7; operation[8]=4;
                    Array.Copy(req,18,operation,51,9);
                    Array.Copy(tag,full ? 0 : 12,operation,60,full ? 540 : 4);
                    state=(byte)(req[17]==1 && !credentials ? 7 : 4); break;
                case 21:
                    int offset=req[8] | req[9]<<8, count=Math.Min(89,operation.Length-offset);
                    Array.Resize(ref reply,100); reply[8]=(byte)(offset+count==operation.Length ? 1 : 0);
                    reply[9]=(byte)count; Array.Copy(operation,offset,reply,11,count); break;
                case 20:
                    if (req[8]==0 && req[9]==0) staged.Clear();
                    staged.AddRange(req.Skip(12)); break;
                case 8:
                    commits++;
                    int page=staged[22];
                    if (page>=4 && tag[527]==4 && staged[9]!=1) throw new Exception("Unauthenticated protected write");
                    if (page==133) credentials=true;
                    else staged.CopyTo(24,tag,page*4,page==130 ? 3 : staged[23]);
                    state=(byte)(page==133 || page==130 ? 7 : 5); break;
                default: throw new Exception("Unexpected command");
            }
            return reply;
        };
        string dir=Path.Combine(Path.GetTempPath(),"promiibo-integration-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string k=Path.Combine(dir,"synthetic-key"),b=Path.Combine(dir,"synthetic-image");
            File.WriteAllBytes(k,keys); File.WriteAllBytes(b,source);
            Assert(Personalization.Run(exchange,k,b,()=>false,dir)==2 && commits==0,"cancel before any commit");
            Assert(Personalization.Run(exchange,k,b,()=>true,dir)==0 && tag[528]==95 && tag[527]==4 &&
                tag[10]==15 && tag[11]==224 && tag[520]==1 && tag[522]==15,"integrated synthetic personalization");
            int previous=commits;
            Assert(Personalization.Run(exchange,k,b,()=>{throw new Exception("Unexpected authorization");},dir)==0 &&
                previous==commits,"completed personalization reads back without rewriting");
        }
        finally { Directory.Delete(dir,true); }
    }
    static int Main(string[] args)
    {
        if (args.Length==1 && args[0]=="--amiitool")
        {
            var syntheticKeys = new byte[160];
            syntheticKeys[16]=65; syntheticKeys[96]=66; syntheticKeys[0]=1; syntheticKeys[80]=2;
            var plain = new byte[540];
            for (int i=0x30;i<0x1b4;i++) plain[i]=(byte)i;
            plain[0x1d4]=4; plain[0x1d7]=140;
            var packed=AmiiboPlan.Transform(true,syntheticKeys,plain);
            var target=new byte[540]; target[0]=4; target[1]=9; target[3]=133;
            target[12]=225; target[13]=16; target[14]=62; target[527]=255;
            Assert(AmiiboPlan.Compare(syntheticKeys,packed,target)>0,"prepare for a different UID and reauthenticate");
            packed[160]^=1;
            try { AmiiboPlan.Compare(syntheticKeys,packed,target); throw new Exception("Tamper accepted"); }
            catch (InvalidDataException) { Assert(true,"preparation rejects tampering"); }
            TestPersonalization(syntheticKeys,plain);
            return 0;
        }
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
        var ccBefore=new byte[16];
        var ccAfter=new byte[16];
        ccBefore[12]=ccAfter[12]=0xe1;
        Assert(AmiiboPlan.CcTransition(ccBefore,ccAfter)=="identical","unchanged CC");
        ccAfter[12]=0xf1;
        Assert(AmiiboPlan.CcTransition(ccBefore,ccAfter)=="set_only","one-way CC transition");
        ccAfter[15]=1; ccBefore[15]=2;
        Assert(AmiiboPlan.CcTransition(ccBefore,ccAfter)=="requires_bit_clear","incompatible CC transition");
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
        TestTagReader();
        TestReversibleTrial(false);
        TestReversibleTrial(true);
        var blank = new byte[540];
        blank[0] = 4; blank[3] = 0x8c; blank[527] = 255;
        Array.Copy(new byte[] {225,16,62,0,3,0,254,0},0,blank,12,8);
        Assert(BlankTrial.CheckProfile(blank) == "pass","empty NDEF trial tag");
        var selected = new byte[69];
        selected[8]=9; selected[16]=7; selected[17]=4;
        int probeCalls=0;
        BlankTrial.ProbePreparation(delegate(byte[] request) {
            probeCalls++;
            byte sub=request[3];
            if (sub==6 && probeCalls==1)
            {
                Assert(request.Length==27 && request[10]==4 && request[17]==0 &&
                    request.Skip(18).SequenceEqual(new byte[]{1,3,3,0,0,0,0,0,0}),"UID-bound page 03 descriptor");
                return new byte[]{1,1,0,6,0,248,0,0};
            }
            if (sub==5 && probeCalls==2)
            {
                var probeStatus=new byte[69]; probeStatus[0]=1; probeStatus[1]=1; probeStatus[3]=5; probeStatus[5]=248; probeStatus[8]=4;
                return probeStatus;
            }
            if (sub!=21 || probeCalls!=3) throw new Exception("Unexpected command in preparation probe");
            var reply=new byte[100];
            reply[0]=1; reply[1]=1; reply[3]=21; reply[5]=248; reply[8]=1; reply[9]=64;
            reply[11]=4; reply[18]=7; reply[19]=4; reply[62]=1; reply[63]=3; reply[64]=3;
            Array.Copy(blank,12,reply,71,4);
            return reply;
        },selected,blank);
        Assert(probeCalls==3,"preparation issues no staging or commit commands");
        var staged = new System.Collections.Generic.List<byte>();
        BlankTrial.StageBaseline(delegate(byte[] request) {
            if (request[3]!=0x14 || request.Length!=12+request[10] ||
                request[5]!=request.Length-8 || request[11]!=0 ||
                (request[8] | request[9]<<8)!=staged.Count)
                throw new Exception("Unexpected staging command");
            staged.AddRange(request.Skip(12));
            return new byte[]{1,1,0,0x14,0,248,0,0};
        },blank);
        Assert(staged.Count==454 && staged.Skip(2).Take(7).SequenceEqual(selected.Skip(17).Take(7)) &&
            staged.Skip(13).Take(4).SequenceEqual(blank.Skip(16).Take(4)) &&
            staged.Skip(17).Take(4).SequenceEqual(blank.Skip(16).Take(4)) &&
            staged.Skip(21).Take(3).SequenceEqual(new byte[]{1,6,4}) &&
            staged.Skip(24).Take(4).SequenceEqual(blank.Skip(24).Take(4)) &&
            staged.Skip(28).All(b=>b==0),"baseline-only staging preserves page 04 and page 06");
        var desired=(byte[])blank.Clone();
        desired[16]=42; desired[519]=63;
        byte[] record;
        using (var sha=System.Security.Cryptography.SHA256.Create())
            record=sha.ComputeHash(blank).Concat(sha.ComputeHash(desired)).ToArray();
        Assert(UserAreaTrial.Baseline(desired,record).SequenceEqual(blank),"recover empty NDEF baseline");
        var figure=(byte[])desired.Clone();
        Array.Copy(new byte[]{0xf1,0x10,0xff,0xee},0,figure,12,4);
        Assert(CcTrial.Original(figure,record).SequenceEqual(blank),"recover original identity after CC change");
        var wrong=(byte[])figure.Clone(); wrong[12]=0xf3;
        try { CcTrial.Original(wrong,record); throw new Exception("Unexpected CC accepted"); }
        catch (InvalidDataException) { Assert(true,"unknown CC stops recovery"); }
        wrong=(byte[])figure.Clone(); wrong[1]^=1; wrong[3]^=1;
        try { CcTrial.Original(wrong,record); throw new Exception("Wrong tag accepted"); }
        catch (InvalidDataException) { Assert(true,"CC recovery binds the original tag"); }
        try { CcTrial.CheckRestored(figure,record); throw new Exception("Unrestored tag accepted"); }
        catch (InvalidDataException) { Assert(true,"read comparison requires restored ordinary pages"); }
        var restored=(byte[])blank.Clone();
        Array.Copy(figure,12,restored,12,4);
        CcTrial.CheckRestored(restored,record);
        Assert(true,"restored CC tag eligible for read comparison");
        var fake=(byte[])blank.Clone();
        Array.Copy(new byte[]{4,1,2,0x8f,4,8,16,32,60},fake,9);
        var fakeRecord=UserAreaTrial.Digest(fake).Concat(new byte[32]).ToArray();
        Array.Copy(figure,12,fake,12,4);
        staged.Clear();
        BlankTrial.StageCredentials(request=>{
            staged.AddRange(request.Skip(12));
            return new byte[]{1,1,0,0x14,0,248,0,0};
        },fake,fakeRecord);
        Assert(staged.Count==454 && staged.Skip(21).Take(11).SequenceEqual(
            new byte[]{1,133,8,0xaf,0x5f,0xbe,0x7d,128,128,0,0}) &&
            staged.Skip(32).All(v=>v==0) && staged.Skip(13).Take(4).SequenceEqual(fake.Skip(16).Take(4)) &&
            staged.Skip(17).Take(4).SequenceEqual(fake.Skip(16).Take(4)),"synthetic UID credential record limited to pages 85h and 86h");
        staged.Clear();
        var preparedRecord=new byte[32].Concat(UserAreaTrial.Digest(figure)).ToArray();
        BlankTrial.StageStaticLock(request=>{
            staged.AddRange(request.Skip(12));
            return new byte[]{1,1,0,0x14,0,248,0,0};
        },figure,preparedRecord);
        Assert(staged.Count==454 && staged.Skip(21).Take(7).SequenceEqual(new byte[]{1,2,4,figure[8],figure[9],15,224}) &&
            staged.Skip(28).All(v=>v==0) && staged.Skip(13).Take(4).SequenceEqual(figure.Skip(16).Take(4)) &&
            staged.Skip(17).Take(4).SequenceEqual(figure.Skip(16).Take(4)),"static record preserves manufacturer bytes and page 04");
        var locked=(byte[])figure.Clone();
        locked[10]=15; locked[11]=224;
        Assert(StaticTrial.State(locked,preparedRecord)=="locked","static readback matches intended image");
        var prior=(byte[])figure.Clone();
        prior[523]=0xbd;
        var dynamicRecord=new byte[32].Concat(UserAreaTrial.Digest(prior)).ToArray();
        prior[10]=15; prior[11]=224;
        staged.Clear();
        BlankTrial.StageDynamicLock(request=>{
            staged.AddRange(request.Skip(12));
            return new byte[]{1,1,0,0x14,0,248,0,0};
        },prior,dynamicRecord);
        Assert(staged.Count==454 && staged.Skip(21).Take(7).SequenceEqual(new byte[]{1,130,4,1,0,15,0}) &&
            staged.Skip(28).All(v=>v==0) && staged.Skip(13).Take(4).SequenceEqual(prior.Skip(16).Take(4)) &&
            staged.Skip(17).Take(4).SequenceEqual(prior.Skip(16).Take(4)),"dynamic record sets only page 82 with reserved bits zero");
        prior[520]=1;
        Assert(StaticTrial.DynamicState(prior,dynamicRecord)=="unexpected","partial dynamic lock detected");
        prior[522]=15;
        Assert(StaticTrial.DynamicState(prior,dynamicRecord)=="locked","complete dynamic lock confirmed");
        var initialConfig=(byte[])prior.Clone();
        Array.Copy(new byte[]{4,0,0,255,0,5,0,0},0,initialConfig,524,8);
        var raw=(byte[])initialConfig.Clone();
        raw[10]=raw[11]=raw[520]=raw[522]=0;
        var configRecord=new byte[32].Concat(UserAreaTrial.Digest(raw)).ToArray();
        var config=initialConfig;
        for (int step=0;step<3;step++)
        {
            staged.Clear();
            BlankTrial.StageConfig(request=>{
                staged.AddRange(request.Skip(12));
                return new byte[]{1,1,0,0x14,0,248,0,0};
            },config,configRecord,step);
            var next=ConfigTrial.Next(config,configRecord,step);
            int page=step==2 ? 132 : 131;
            Assert(staged[9]==(step==0 ? 0 : 1) && staged[21]==1 && staged[22]==page && staged[23]==4 &&
                staged.Skip(24).Take(4).SequenceEqual(next.Skip(page*4).Take(4)) && staged.Skip(28).All(b=>b==0),
                "single bounded configuration record step "+step);
            config=next;
        }
        try { ConfigTrial.Next(initialConfig,configRecord,2); throw new Exception("Premature freeze"); }
        catch (InvalidDataException) { Assert(true,"freeze rejects unprotected baseline"); }
        prior[64]^=1;
        try { StaticTrial.DynamicState(prior,dynamicRecord); throw new Exception("Wrong frozen contents accepted"); }
        catch (InvalidDataException) { Assert(true,"unexpected page 10 contents rejected"); }
        locked[11]=0;
        Assert(StaticTrial.State(locked,preparedRecord)=="unexpected","partial lock detected");
        locked[52]^=1;
        try { StaticTrial.State(locked,preparedRecord); throw new Exception("Unexpected locked user data accepted"); }
        catch (InvalidDataException) { Assert(true,"wrong contents on page 0D rejected"); }
        staged.Clear();
        BlankTrial.StageCc(request=>{
            staged.AddRange(request.Skip(12));
            return new byte[]{1,1,0,0x14,0,248,0,0};
        },desired,figure);
        Assert(staged.Count==454 && staged.Skip(21).Take(3).SequenceEqual(new byte[]{1,3,4}) &&
            staged.Skip(24).Take(4).SequenceEqual(figure.Skip(12).Take(4)) &&
            staged.Skip(13).Take(4).SequenceEqual(desired.Skip(16).Take(4)) &&
            staged.Skip(17).Take(4).SequenceEqual(desired.Skip(16).Take(4)) && staged.Skip(28).All(v=>v==0),
            "single CC record preserves page 04");
        wrong=(byte[])figure.Clone(); wrong[520]^=1;
        try { BlankTrial.StageCc(null,desired,wrong); throw new Exception("Lock difference accepted"); }
        catch (InvalidDataException) { Assert(true,"CC operation rejects other changed pages"); }
        UserAreaTrial.CheckPartial(desired,blank,desired);
        var unexpected=(byte[])desired.Clone();
        unexpected[519]=99;
        try { UserAreaTrial.CheckPartial(unexpected,blank,desired); throw new Exception("Unexpected data accepted"); }
        catch (InvalidDataException) { Assert(true,"unknown partial data rejected"); }
        unexpected[520]=1;
        try { UserAreaTrial.Baseline(unexpected,record); throw new Exception("Changed locks accepted"); }
        catch (InvalidDataException) { Assert(true,"changed protected pages rejected before recovery"); }
        staged.Clear();
        BlankTrial.StageRange(request=>{
            staged.AddRange(request.Skip(12));
            return new byte[]{1,1,0,0x14,0,248,0,0};
        },blank,desired,4,1);
        Assert(staged[13]==3 && staged[17]==42 && staged[22]==4 && staged[23]==4 && staged[24]==42,
            "page 04 staging carries original and final data");
        try { BlankTrial.StageRange(null,blank,desired,129,2); throw new Exception("Protected write accepted"); }
        catch (InvalidDataException) { Assert(true,"staging forbids dynamic lock page"); }
        selected[17]=7;
        try { BlankTrial.ProbePreparation(cmd => {throw new Exception("Unexpected transfer");},selected,blank);
              throw new Exception("Tag swap accepted"); }
        catch (InvalidDataException) { Assert(true,"preparation rejects tag change before transmission"); }
        foreach (int index in new[] {15,10,11,520,521,522,527,528,519,24})
        {
            blank[index] ^= 1;
            Assert(BlankTrial.CheckProfile(blank) != "pass","trial rejected changed field " + index);
            blank[index] ^= 1;
        }
        blank[524] = 128;
        Assert(BlankTrial.CheckProfile(blank) != "pass","mirror rejected");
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
