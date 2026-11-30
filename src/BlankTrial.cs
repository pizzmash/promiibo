using System;
using System.IO;
using System.Linq;

internal enum TrialStep { Compare, Prepare, Stage }

internal static class BlankTrial
{
    // A conservative profile for the first experiment. Unrecognized contents
    // need review even on a tag sold as blank.
    internal static string CheckProfile(byte[] image)
    {
        if (!Files.Image(image)) return "image_structure";
        if (image[12] != 0xe1 || image[13] != 0x10 || image[14] != 0x3e || image[15] != 0)
            return "capability_container";
        if ((image[10] | image[11] | image[520] | image[521] | image[522]) != 0)
            return "lock_fields";
        if (image[527] != 0xff || image[528] != 0 || (image[524] & 0xc0) != 0)
            return "protection_or_mirror";
        bool emptyNdef = image[16] == 3 && image[17] == 0 && image[18] == 0xfe && image[19] == 0;
        int start = emptyNdef ? 20 : 16;
        for (int i = start; i < 520; i++)
            if (image[i] != 0) return "user_data_needs_review";
        return "pass";
    }

    internal static void ProbePreparation(Func<byte[],byte[]> exchange, byte[] detected, byte[] original)
    {
        if (!Discovery.HasTag(detected) || CheckProfile(original) != "pass")
            throw new InvalidDataException("Blank tag precondition failed.");
        ProbeBoundPage03(exchange,detected,original);
    }

    internal static void ProbeBoundPage03(Func<byte[],byte[]> exchange, byte[] detected, byte[] original,bool figureMode=false)
    {
        if (!Discovery.HasTag(detected)) throw new InvalidDataException("Tag required.");
        var uid = original.Take(3).Concat(original.Skip(4).Take(4)).ToArray();
        if (!uid.SequenceEqual(detected.Skip(17).Take(7)))
            throw new InvalidDataException("Tag changed before preparation.");
        // One range covering only page 03.
        byte[] descriptor = {1,0x91,0,6,0,19,0,0,0xd0,7,0,0,0,0,0,0,0,0,1,3,3,0,0,0,0,0,0};
        Array.Copy(uid,0,descriptor,10,7);
        descriptor[17]=(byte)(figureMode ? 1 : 0);
        Program.Log("command=nfc_uid_bound_page03");
        TagReader.Command(exchange,descriptor);
        TagReader.WaitForRead(exchange);
        byte[] reply = TagReader.Command(exchange,new byte[] {1,0x91,0,0x15,0,2,0,0,0,0});
        try
        {
            if (TagReader.ChunkLength(reply,64,0) != 64 || reply[11] != 4 || reply[18] != 7 ||
                !uid.SequenceEqual(reply.Skip(19).Take(7)) ||
                !descriptor.Skip(18).SequenceEqual(reply.Skip(62).Take(9)) ||
                !original.Skip(12).Take(4).SequenceEqual(reply.Skip(71).Take(4)))
                throw new InvalidDataException("Preparation reply does not match the baseline.");
            Program.Log("uid_bound_page03=match buffer_bytes=64");
        }
        finally { Array.Clear(reply,0,reply.Length); }
    }

    // Transfer a baseline-only record to the controller. No tag commit command.
    internal static void StageBaseline(Func<byte[],byte[]> exchange, byte[] image, bool testPattern = false, int length = 4)
    {
        if (CheckProfile(image) != "pass") throw new InvalidDataException("Expected blank trial profile.");
        const int targetPage = 6;
        if (length != 4 && length != 8) throw new ArgumentOutOfRangeException("length");
        var desired=(byte[])image.Clone();
        try
        {
            if (testPattern) Array.Copy(PageTrial.Marker,0,desired,targetPage*4,length);
            StageRange(exchange,image,desired,targetPage,length/4);
        }
        finally { Array.Clear(desired,0,desired.Length); }
    }

    internal static void StageRange(Func<byte[],byte[]> exchange, byte[] image, byte[] desired, int targetPage, int pages)
    {
        if (image.Length!=540 || desired.Length!=540 || !Protocol.UserPages(targetPage,pages) || pages>63)
            throw new InvalidDataException("Range outside user memory or record capacity.");
        StageRecord(exchange,image,desired,targetPage,pages);
    }

    internal static void StageCc(Func<byte[],byte[]> exchange, byte[] image, byte[] desired)
    {
        if (image.Length!=540 || desired.Length!=540 || AmiiboPlan.CcTransition(image,desired)!="set_only" ||
            !image.Take(12).SequenceEqual(desired.Take(12)) || !image.Skip(16).SequenceEqual(desired.Skip(16)))
            throw new InvalidDataException("Expected exactly one set-only CC transition.");
        StageRecord(exchange,image,desired,3,1);
    }

    internal static void StageDynamicLock(Func<byte[],byte[]> exchange,byte[] image,byte[] record)
    {
        if (StaticTrial.DynamicState(image,record)!="ready") throw new InvalidDataException("Expected unlocked dynamic fields.");
        var desired=(byte[])image.Clone();
        try
        {
            desired[520]=1; desired[521]=0; desired[522]=15;
            desired[523]=0; // RFUI is written as zero, not its readback value.
            StageRecord(exchange,image,desired,0x82,1);
        }
        finally { Array.Clear(desired,0,desired.Length); }
    }

    internal static void StageStaticLock(Func<byte[],byte[]> exchange,byte[] image,byte[] record)
    {
        if (StaticTrial.State(image,record)!="ready") throw new InvalidDataException("Expected unlocked prepared tag.");
        var desired=(byte[])image.Clone();
        try
        {
            desired[10]=0x0f; desired[11]=0xe0;
            StageRecord(exchange,image,desired,2,1);
        }
        finally { Array.Clear(desired,0,desired.Length); }
    }

    internal static void StageCredentials(Func<byte[],byte[]> exchange,byte[] image,byte[] ccRecord)
    {
        CcTrial.CheckRestored(image,ccRecord);
        var desired=(byte[])image.Clone();
        try
        {
            // Physical offsets skip BCC0 at byte 3.
            int[] offsets={1,2,4,5,6,7};
            for (int i=0;i<4;i++)
                desired[532+i]=(byte)(image[offsets[i]] ^ image[offsets[i+2]] ^ (i%2==0 ? 0xaa : 0x55));
            desired[536]=desired[537]=0x80;
            desired[538]=desired[539]=0;
            StageRecord(exchange,image,desired,0x85,2);
        }
        finally { Array.Clear(desired,0,desired.Length); }
    }

    internal static void StageConfig(Func<byte[],byte[]> exchange,byte[] image,byte[] record,int step)
    {
        var desired=ConfigTrial.Next(image,record,step);
        try { StageRecord(exchange,image,desired,step==2 ? 0x84 : 0x83,1,step!=0); }
        finally { Array.Clear(desired,0,desired.Length); }
    }

    static void StageRecord(Func<byte[],byte[]> exchange, byte[] image, byte[] desired, int targetPage,int pages,bool figureMode=false)
    {
        int length=pages*4;
        byte[] stage = new byte[454];
        stage[0] = 0xd0;
        stage[1] = 7;
        Array.Copy(image,0,stage,2,3);
        Array.Copy(image,4,stage,5,4);
        stage[9]=(byte)(figureMode ? 1 : 0);
        // Preserve page 04 except when the selected range updates it.
        stage[11] = 1;
        stage[12] = 4;
        Array.Copy(image,16,stage,13,4);
        Array.Copy(targetPage==4 ? desired : image,16,stage,17,4);
        stage[21] = 1;
        stage[22] = (byte)targetPage;
        stage[23] = (byte)length;
        Array.Copy(desired,targetPage*4,stage,24,length);
        try
        {
            for (int offset=0; offset<stage.Length;)
            {
                int count=Math.Min(76,stage.Length-offset);
                byte[] request=new byte[12+count];
                request[0]=1; request[1]=0x91; request[3]=0x14; request[5]=(byte)(4+count);
                request[8]=(byte)offset; request[9]=(byte)(offset >> 8);
                request[10]=(byte)count;
                Array.Copy(stage,offset,request,12,count);
                Program.Log("command=stage_record first_page="+targetPage+" offset=" + offset + " count=" + count);
                try { TagReader.Command(exchange,request); }
                finally { Array.Clear(request,0,request.Length); }
                offset+=count;
            }
        }
        finally { Array.Clear(stage,0,stage.Length); }
    }

    internal static int Check(Func<byte[],byte[]> exchange, TrialStep step = TrialStep.Compare)
    {
        byte[] first = null;
        try
        {
            for (int pass = 1; pass <= 2; pass++)
            {
                Program.Log("blank_check_read=" + pass);
                int result = Discovery.Run(exchange, ReadMode.Plain, delegate(byte[] image) {
                    string profile = CheckProfile(image);
                    Program.Log("blank_profile=" + profile);
                    if (profile != "pass") throw new InvalidDataException("Blank trial profile not confirmed.");
                    if (first == null) first = (byte[])image.Clone();
                    else if (!first.SequenceEqual(image)) throw new InvalidDataException("Tag or contents changed between scans.");
                });
                if (result != 0) return result;
                if (step != TrialStep.Compare && pass == 1)
                {
                    result = Discovery.Run(exchange,onDetected: tag => {
                        ProbePreparation(exchange,tag,first);
                        if (step == TrialStep.Stage) StageBaseline(exchange,first);
                    });
                    if (result != 0) return result;
                }
            }
            Program.Log("blank_profile=pass matching_reads=2 candidate_page=06 changes=none");
            return 0;
        }
        finally { if (first != null) Array.Clear(first,0,first.Length); }
    }
}
