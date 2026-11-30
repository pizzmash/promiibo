using System;
using System.IO;
using System.Linq;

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
        var uid = original.Take(3).Concat(original.Skip(4).Take(4)).ToArray();
        if (!uid.SequenceEqual(detected.Skip(17).Take(7)))
            throw new InvalidDataException("Tag changed before preparation.");
        // One range covering only page 03. The password-mode field stays zero.
        byte[] descriptor = {1,0x91,0,6,0,19,0,0,0xd0,7,0,0,0,0,0,0,0,0,1,3,3,0,0,0,0,0,0};
        Array.Copy(uid,0,descriptor,10,7);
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

    internal static int Check(Func<byte[],byte[]> exchange, bool probePreparation = false)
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
                if (probePreparation && pass == 1)
                {
                    result = Discovery.Run(exchange,onDetected: tag => ProbePreparation(exchange,tag,first));
                    if (result != 0) return result;
                }
            }
            Program.Log("blank_profile=pass matching_reads=2 candidate_page=06 changes=none");
            return 0;
        }
        finally { if (first != null) Array.Clear(first,0,first.Length); }
    }
}
